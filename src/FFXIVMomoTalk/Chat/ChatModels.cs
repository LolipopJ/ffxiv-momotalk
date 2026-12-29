using System.Globalization;

namespace FFXIVMomoTalk.Chat;

internal enum ConversationKind
{
    Tell = 0,
    FreeCompany = 1,
    Linkshell = 2,
    CrossWorldLinkshell = 3,
    Static = 4,
    TempParty = 5,
    TempAlliance = 6,
}

internal enum MessageKind
{
    Chat = 0,
    System = 1,
    SilentSystem = 2,
}

internal enum PinScope
{
    Friend = 0,
    Group = 1,
    Chat = 2,
}

internal readonly record struct PinKey(PinScope Scope, ConversationKey Conversation);

internal readonly record struct ConversationKey(ConversationKind Kind, string StableKey)
{
    public bool IsTemporary => Kind is ConversationKind.TempParty or ConversationKind.TempAlliance;

    public static ConversationKey TempParty() => new(ConversationKind.TempParty, Guid.NewGuid().ToString("N"));

    public static ConversationKey TempAlliance() => new(ConversationKind.TempAlliance, Guid.NewGuid().ToString("N"));

    public bool IsGroup => Kind != ConversationKind.Tell;

    public string StorageId => $"{(int)Kind}:{StableKey}";

    public static ConversationKey Tell(ulong peerContentId) =>
        new(ConversationKind.Tell, peerContentId.ToString("X16", CultureInfo.InvariantCulture));

    public static ConversationKey FreeCompany(ulong freeCompanyId) =>
        new(ConversationKind.FreeCompany, freeCompanyId.ToString("X16", CultureInfo.InvariantCulture));

    public static ConversationKey Linkshell(ulong linkshellId) =>
        new(ConversationKind.Linkshell, linkshellId.ToString("X16", CultureInfo.InvariantCulture));

    public static ConversationKey CrossWorldLinkshell(uint foundationTime) =>
        new(ConversationKind.CrossWorldLinkshell, foundationTime.ToString(CultureInfo.InvariantCulture));

    public static ConversationKey Static(string rosterKey) => new(ConversationKind.Static, rosterKey);

    public bool TryGetTellContentId(out ulong contentId)
    {
        if (
            Kind == ConversationKind.Tell
            && ulong.TryParse(StableKey, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out contentId)
        )
        {
            return true;
        }

        contentId = 0;
        return false;
    }

    public static string BuildStaticRosterKey(IEnumerable<ulong> contentIds) =>
        string.Join('-', contentIds.Distinct().Order().Select(id => id.ToString("X16", CultureInfo.InvariantCulture)));
}

internal sealed record PlayerIdentity(ulong ContentId, string Name, uint WorldId, string World)
{
    public string DisplayName => string.IsNullOrEmpty(World) ? Name : $"{Name} @ {World}";
}

internal sealed record CachedFriend(PlayerIdentity Player, long AddedAt);

internal sealed record FriendCustomizations(
    IReadOnlyDictionary<ulong, IReadOnlyList<string>> Tags,
    IReadOnlyDictionary<ulong, uint> NameColors
);

internal enum GroupAvatarIcon
{
    Shield,
    CrossWorld,
    Linkshell,
    Groups,
    Home,
    Chat,
    Crown,
    Trophy,
    Flag,
    Star,
    Sparkle,
    Diamond,
    Sword,
    Axe,
    Bow,
    Skull,
    Potion,
    Crystal,
    Gear,
    Hammer,
    Pickaxe,
    Palette,
    Rocket,
    Envelope,
    Compass,
    Anchor,
    Key,
    Book,
    Hourglass,
    Lantern,
    Sun,
    Moon,
    Cloud,
    Lightning,
    Flame,
    Droplet,
    Snowflake,
    Umbrella,
    Leaf,
    Clover,
    Flower,
    Feather,
    Paw,
    Fish,
    Heart,
    Ribbon,
    Gift,
    Cake,
    Coffee,
    Music,
    Camera,
    Gamepad,
    Dice,
    Bell,
}

internal sealed record GroupCustomizations(
    IReadOnlyDictionary<ConversationKey, uint> NameColors,
    IReadOnlyDictionary<ConversationKey, uint> AvatarColors,
    IReadOnlyDictionary<ConversationKey, GroupAvatarIcon> AvatarIcons,
    IReadOnlyDictionary<ConversationKey, uint> AvatarIconColors
);

internal sealed class PlayerSession(ulong contentId, PlayerIdentity player)
{
    public ulong ContentId { get; } = contentId;

    public PlayerIdentity Player { get; } = player;
}

internal sealed record ConversationDescriptor(
    ConversationKey Key,
    string DisplayName,
    uint WorldId = 0,
    string WorldName = ""
)
{
    public bool IsCustomNamed { get; init; }
    public long StartedAt { get; init; }
    public long EndedAt { get; init; }

    public static ConversationDescriptor FromFriend(PlayerIdentity peer) =>
        new(ConversationKey.Tell(peer.ContentId), peer.Name, peer.WorldId, peer.World);

    public PlayerIdentity? ToTellPeer() =>
        Key.TryGetTellContentId(out var contentId)
            ? new PlayerIdentity(contentId, DisplayName, WorldId, WorldName)
            : null;
}

internal sealed record ChannelInfo(ConversationKey Key, string Name, int? Slot = null, bool HasRealName = true)
{
    public ConversationDescriptor ToDescriptor() => new(Key, Name);
}

internal sealed record CachedChannels(
    bool HasFreeCompany,
    ChannelInfo? FreeCompany,
    bool HasLinkshells,
    IReadOnlyDictionary<int, ChannelInfo> Linkshells,
    bool HasCrossWorldLinkshells,
    IReadOnlyDictionary<int, ChannelInfo> CrossWorldLinkshells
);

internal readonly record struct ChannelReconcileResult(
    IReadOnlyDictionary<int, ChannelInfo> Channels,
    bool IsLive,
    bool ShouldPersist
);

internal static class ChannelReconciliation
{
    public static ChannelReconcileResult ReconcileLive(
        IReadOnlyDictionary<int, ChannelInfo> current,
        IReadOnlyDictionary<int, ChannelInfo>? live,
        bool forceConfirm,
        bool emptyConfirmed,
        bool cachedInStore
    )
    {
        if (live is null)
            return new ChannelReconcileResult(current, IsLive: false, ShouldPersist: false);

        if (live.Count == 0 && !forceConfirm && !(emptyConfirmed && current.Count == 0))
            return new ChannelReconcileResult(current, IsLive: false, ShouldPersist: false);

        var next = MergeNames(live, current);
        var shouldPersist = ChannelsChanged(current, next) || !cachedInStore;
        return new ChannelReconcileResult(next, IsLive: true, ShouldPersist: shouldPersist);
    }

    public static Dictionary<int, ChannelInfo> MergeNames(
        IReadOnlyDictionary<int, ChannelInfo> live,
        IReadOnlyDictionary<int, ChannelInfo> existing
    )
    {
        Dictionary<ConversationKey, ChannelInfo>? existingByKey = null;
        var merged = new Dictionary<int, ChannelInfo>(live.Count);
        foreach (var (slot, channel) in live)
        {
            var resolved = channel;
            if (!channel.HasRealName && existing.Count > 0)
            {
                if (existingByKey is null)
                {
                    existingByKey = new Dictionary<ConversationKey, ChannelInfo>(existing.Count);
                    foreach (var item in existing.Values)
                    {
                        if (item.HasRealName)
                            existingByKey.TryAdd(item.Key, item);
                    }
                }

                if (existingByKey.TryGetValue(channel.Key, out var cached))
                    resolved = channel with { Name = cached.Name, HasRealName = true };
            }

            merged[slot] = resolved;
        }

        return merged;
    }

    public static bool ChannelsChanged(
        IReadOnlyDictionary<int, ChannelInfo> previous,
        IReadOnlyDictionary<int, ChannelInfo> next
    )
    {
        if (previous.Count != next.Count)
            return true;

        foreach (var (slot, channel) in next)
        {
            if (!previous.TryGetValue(slot, out var old) || old != channel)
                return true;
        }

        return false;
    }
}

internal sealed record StaticGroup(string StableKey, string Name, long CreatedAt, IReadOnlyList<PlayerIdentity> Members)
{
    public ConversationKey Key => ConversationKey.Static(StableKey);

    public ConversationDescriptor ToDescriptor() => new(Key, Name);
}

internal readonly record struct StaticHistoryInfo(string DisplayName, int MessageCount);

internal readonly record struct StaticPartyMatchState(
    int PresentCount,
    int TotalCount,
    int ExtraCount,
    bool IsFullMatch
)
{
    public bool HasMultiplePresent => PresentCount >= 2;
}

internal sealed record ActiveAlliance(IReadOnlyList<PlayerIdentity> Members)
{
    public static ActiveAlliance? Merge(IEnumerable<PlayerIdentity> local, IEnumerable<PlayerIdentity> cross)
    {
        var members = new List<PlayerIdentity>();
        foreach (var player in local.Concat(cross))
        {
            var index = FindMergeIndex(members, player);
            if (index < 0)
                members.Add(player);
            else
                members[index] = MergeIdentity(members[index], player);
        }
        return members.Count == 0 ? null : new(members);
    }

    private static int FindMergeIndex(List<PlayerIdentity> members, PlayerIdentity player)
    {
        if (player.ContentId != 0)
        {
            for (var i = 0; i < members.Count; i++)
            {
                if (members[i].ContentId == player.ContentId)
                    return i;
            }
        }

        var candidate = -1;
        for (var i = 0; i < members.Count; i++)
        {
            var existing = members[i];
            if (existing.ContentId != 0 && player.ContentId != 0)
                continue;

            if (!StringComparer.OrdinalIgnoreCase.Equals(existing.Name, player.Name))
                continue;

            var worldsCompatible =
                existing.WorldId != 0 && player.WorldId != 0
                    ? existing.WorldId == player.WorldId
                    : string.IsNullOrEmpty(existing.World)
                        || string.IsNullOrEmpty(player.World)
                        || StringComparer.OrdinalIgnoreCase.Equals(existing.World, player.World);
            if (!worldsCompatible)
                continue;

            if (existing.WorldId != 0 && player.WorldId != 0)
                return i;

            if (candidate >= 0)
                return -1;
            candidate = i;
        }

        return candidate;
    }

    private static PlayerIdentity MergeIdentity(PlayerIdentity existing, PlayerIdentity incoming) =>
        new(
            incoming.ContentId != 0 ? incoming.ContentId : existing.ContentId,
            !string.IsNullOrWhiteSpace(incoming.Name) ? incoming.Name : existing.Name,
            incoming.WorldId != 0 ? incoming.WorldId : existing.WorldId,
            !string.IsNullOrWhiteSpace(incoming.World) ? incoming.World : existing.World
        );

    public PlayerIdentity? Resolve(TellPeer peer) => SocialSnapshot.MatchPlayer(Members, peer);
}

internal sealed class ActiveParty(string rosterKey, IReadOnlyList<PlayerIdentity> members)
{
    public string RosterKey { get; } = rosterKey;
    public IReadOnlyList<PlayerIdentity> Members { get; } = members;
    public bool HasConfirmedRoster { get; } = IsConfirmed(rosterKey, members);

    private static bool IsConfirmed(string key, IReadOnlyList<PlayerIdentity> players)
    {
        if (players.Count < 2)
            return false;

        var seen = new HashSet<ulong>(players.Count);
        foreach (var member in players)
        {
            if (member.ContentId == 0 || string.IsNullOrWhiteSpace(member.Name) || !seen.Add(member.ContentId))
                return false;
        }

        return StringComparer.Ordinal.Equals(key, ConversationKey.BuildStaticRosterKey(seen));
    }
}

internal sealed record SendTarget(ConversationKey Key, string CommandPrefix, PlayerIdentity? TellPeer = null);

[Flags]
internal enum ChannelAvailability
{
    None = 0,
    FreeCompany = 1 << 0,
    Linkshells = 1 << 1,
    CrossWorldLinkshells = 1 << 2,
}

internal sealed record SocialSnapshot(
    PlayerSession? Session,
    IReadOnlyDictionary<ulong, PlayerIdentity>? Friends,
    ChannelInfo? FreeCompany,
    IReadOnlyDictionary<int, ChannelInfo> Linkshells,
    IReadOnlyDictionary<int, ChannelInfo> CrossWorldLinkshells,
    IReadOnlyDictionary<string, StaticGroup>? Statics,
    ActiveParty? Party,
    ChannelAvailability LiveChannels = ChannelAvailability.None,
    IReadOnlyDictionary<ulong, long>? FriendAddedAt = null,
    bool PartyUnresolved = false
)
{
    public static SocialSnapshot Empty(PlayerSession? session) =>
        new(session, null, null, new Dictionary<int, ChannelInfo>(), new Dictionary<int, ChannelInfo>(), null, null);

    public PlayerIdentity? FindTellRecipient(ulong contentId, out string? unavailable)
    {
        if (Friends is null)
        {
            unavailable = "OpenFriendsToSendTell";
            return null;
        }

        var friend = Friends.GetValueOrDefault(contentId);
        unavailable = friend is null ? "FriendRemoved" : null;
        return friend;
    }

    public ActiveAlliance? Alliance { get; init; }
    public ConversationDescriptor? TempParty { get; init; }
    public ConversationDescriptor? TempAlliance { get; init; }
    public bool TempReady { get; init; } = true;

    public SendTarget? FindSendTarget(ConversationKey key, out string? unavailable)
    {
        switch (key.Kind)
        {
            case ConversationKind.Tell:
                if (!key.TryGetTellContentId(out var cid))
                {
                    unavailable = "TellRecipientUnavailable";
                    return null;
                }

                var friend = FindTellRecipient(cid, out unavailable);
                return friend is null ? null : new SendTarget(key, $"/tell {friend.Name}@{friend.World}", friend);

            case ConversationKind.FreeCompany:
                if (FreeCompany?.Key == key)
                {
                    unavailable = null;
                    return new SendTarget(key, "/fc");
                }

                unavailable = LiveChannels.HasFlag(ChannelAvailability.FreeCompany)
                    ? "FreeCompanyLeft"
                    : "FreeCompanyUnavailable";
                return null;

            case ConversationKind.Linkshell:
                if (FindActiveSlot(key) is int lsSlot and >= 1 and <= 8)
                {
                    unavailable = null;
                    return new SendTarget(key, $"/l{lsSlot}");
                }

                unavailable = LiveChannels.HasFlag(ChannelAvailability.Linkshells)
                    ? "LinkshellLeft"
                    : "LinkshellUnavailable";
                return null;

            case ConversationKind.CrossWorldLinkshell:
                if (FindActiveSlot(key) is int cwSlot and >= 1 and <= 8)
                {
                    unavailable = null;
                    return new SendTarget(key, $"/cwl{cwSlot}");
                }

                unavailable = LiveChannels.HasFlag(ChannelAvailability.CrossWorldLinkshells)
                    ? "CrossWorldLinkshellLeft"
                    : "CrossWorldLinkshellUnavailable";
                return null;

            case ConversationKind.TempParty:
            case ConversationKind.TempAlliance:
                var active =
                    key.Kind == ConversationKind.TempParty
                        ? TempParty?.Key == key
                            && TryGetConfirmedParty(out _)
                            && Statics != null
                            && FindMatchedStatic() == null
                        : TempAlliance?.Key == key && Alliance != null;
                unavailable = active ? null : "TempUnavailable";
                return active ? new SendTarget(key, key.Kind == ConversationKind.TempParty ? "/p" : "/a") : null;

            case ConversationKind.Static:
                if (Statics is null)
                {
                    unavailable = "StaticUnavailable";
                    return null;
                }

                if (!Statics.TryGetValue(key.StableKey, out var group))
                {
                    unavailable = "StaticDisbandedNotice";
                    return null;
                }

                if (
                    !TryGetConfirmedParty(out var party)
                    || !StringComparer.Ordinal.Equals(party.RosterKey, group.StableKey)
                )
                {
                    unavailable = "StaticNeedsFullParty";
                    return null;
                }

                unavailable = null;
                return new SendTarget(key, "/p");

            default:
                unavailable = "UnsupportedConversation";
                return null;
        }
    }

    public int? FindActiveSlot(ConversationKey key)
    {
        switch (key.Kind)
        {
            case ConversationKind.Linkshell:
                foreach (var ls in Linkshells.Values)
                {
                    if (ls.Key == key)
                        return ls.Slot;
                }

                return null;

            case ConversationKind.CrossWorldLinkshell:
                foreach (var cwls in CrossWorldLinkshells.Values)
                {
                    if (cwls.Key == key)
                        return cwls.Slot;
                }

                return null;

            default:
                return null;
        }
    }

    public bool TryGetConfirmedParty([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ActiveParty? party)
    {
        if (!PartyUnresolved && Party is { HasConfirmedRoster: true } confirmed)
        {
            party = confirmed;
            return true;
        }

        party = null;
        return false;
    }

    public StaticGroup? FindMatchedStatic() =>
        TryGetConfirmedParty(out var party)
        && Statics is not null
        && Statics.TryGetValue(party.RosterKey, out var group)
            ? group
            : null;

    public bool IsMemberInCurrentParty(ulong contentId) =>
        contentId != 0 && Party is { } party && party.Members.Any(m => m.ContentId == contentId);

    public StaticPartyMatchState EvaluateStaticParty(StaticGroup group)
    {
        var totalCount = group.Members.Count;
        if (!TryGetConfirmedParty(out var party))
            return new StaticPartyMatchState(0, totalCount, 0, false);

        var presentCount = 0;
        foreach (var member in group.Members)
        {
            if (member.ContentId == 0)
                continue;

            foreach (var partyMember in party.Members)
            {
                if (partyMember.ContentId == member.ContentId)
                {
                    presentCount++;
                    break;
                }
            }
        }

        var extraCount = Math.Max(0, party.Members.Count - presentCount);
        var isFullMatch = StringComparer.Ordinal.Equals(party.RosterKey, group.StableKey);
        return new StaticPartyMatchState(presentCount, totalCount, extraCount, isFullMatch);
    }

    public string FormatChannelTag(ConversationDescriptor conversation) =>
        conversation.Key.Kind switch
        {
            ConversationKind.Tell => conversation.WorldName,
            ConversationKind.FreeCompany => "FC",
            ConversationKind.CrossWorldLinkshell => FindActiveSlot(conversation.Key) is { } cwSlot
                ? $"CWLS {cwSlot}"
                : "CWLS",
            ConversationKind.Linkshell => FindActiveSlot(conversation.Key) is { } lsSlot ? $"LS {lsSlot}" : "LS",
            ConversationKind.Static => "Static",
            ConversationKind.TempParty => "Party",
            ConversationKind.TempAlliance => "Alliance",
            _ => string.Empty,
        };

    public ConversationDescriptor RefreshDescriptor(ConversationDescriptor conversation)
    {
        switch (conversation.Key.Kind)
        {
            case ConversationKind.TempParty when TempParty?.Key == conversation.Key:
                return TempParty;
            case ConversationKind.TempAlliance when TempAlliance?.Key == conversation.Key:
                return TempAlliance;
            case ConversationKind.Tell:
                if (
                    Friends is not null
                    && conversation.Key.TryGetTellContentId(out var cid)
                    && Friends.TryGetValue(cid, out var friend)
                )
                {
                    return ConversationDescriptor.FromFriend(friend);
                }

                return conversation;

            case ConversationKind.FreeCompany:
                return FreeCompany is { HasRealName: true } fc && fc.Key == conversation.Key
                    ? conversation with
                    {
                        DisplayName = fc.Name,
                    }
                    : conversation;

            case ConversationKind.Linkshell:
                foreach (var ls in Linkshells.Values)
                {
                    if (ls.HasRealName && ls.Key == conversation.Key)
                        return conversation with { DisplayName = ls.Name };
                }

                return conversation;

            case ConversationKind.CrossWorldLinkshell:
                foreach (var cwls in CrossWorldLinkshells.Values)
                {
                    if (cwls.HasRealName && cwls.Key == conversation.Key)
                        return conversation with { DisplayName = cwls.Name };
                }

                return conversation;

            case ConversationKind.Static:
                return Statics is not null && Statics.TryGetValue(conversation.Key.StableKey, out var group)
                    ? conversation with
                    {
                        DisplayName = group.Name,
                    }
                    : conversation;

            default:
                return conversation;
        }
    }

    public PlayerIdentity? ResolveTellPeer(TellPeer peer)
    {
        if (Friends is null)
            return null;

        return MatchPlayer(Friends.Values, peer);
    }

    public PlayerIdentity? ResolvePartyMember(TellPeer peer) => Party is null ? null : MatchPlayer(Party.Members, peer);

    internal static bool MatchesCharacterName(string fullName, string observedName, bool allowAbbreviation)
    {
        var target = observedName.AsSpan().Trim();
        var candidate = fullName.AsSpan().Trim();
        if (target.IsEmpty || candidate.IsEmpty)
            return false;

        if (candidate.Equals(target, StringComparison.OrdinalIgnoreCase))
            return true;

        if (!allowAbbreviation)
            return false;

        return TrySplitTwoPartName(candidate, out var candFirst, out var candLast)
            && TrySplitTwoPartName(target, out var obsFirst, out var obsLast)
            && MatchesNameToken(candFirst, obsFirst)
            && MatchesNameToken(candLast, obsLast);
    }

    internal static bool TrySplitTwoPartName(
        ReadOnlySpan<char> value,
        out ReadOnlySpan<char> first,
        out ReadOnlySpan<char> last
    )
    {
        first = default;
        last = default;
        var space = value.IndexOf(' ');
        if (space > 0)
        {
            first = value[..space].Trim();
            last = value[(space + 1)..].Trim();
            return !first.IsEmpty && !last.IsEmpty && !last.Contains(' ');
        }

        if (value.Length >= 3 && value[1] == '.')
        {
            first = value[..2];
            last = value[2..].Trim();
            return !last.IsEmpty && !last.Contains(' ');
        }

        return false;
    }

    private static bool MatchesNameToken(ReadOnlySpan<char> fullToken, ReadOnlySpan<char> observedToken) =>
        fullToken.Equals(observedToken, StringComparison.OrdinalIgnoreCase)
        || (
            observedToken.Length == 2
            && observedToken[1] == '.'
            && !fullToken.IsEmpty
            && char.ToUpperInvariant(fullToken[0]) == char.ToUpperInvariant(observedToken[0])
        );

    internal static bool MatchesWorld(PlayerIdentity candidate, TellPeer peer) =>
        peer.WorldId != 0
            ? candidate.WorldId == peer.WorldId
            : peer.World is null || StringComparer.OrdinalIgnoreCase.Equals(peer.World, candidate.World);

    internal static PlayerIdentity? MatchPlayer(IEnumerable<PlayerIdentity> candidates, TellPeer peer) =>
        MatchPlayerCore(candidates, peer, allowAbbreviation: false)
        ?? (!peer.HasPlayerPayload ? MatchPlayerCore(candidates, peer, allowAbbreviation: true) : null);

    private static PlayerIdentity? MatchPlayerCore(
        IEnumerable<PlayerIdentity> candidates,
        TellPeer peer,
        bool allowAbbreviation
    )
    {
        var targetName = peer.Name.Trim();
        PlayerIdentity? match = null;
        foreach (var candidate in candidates)
        {
            if (!MatchesCharacterName(candidate.Name, targetName, allowAbbreviation) || !MatchesWorld(candidate, peer))
                continue;

            if (match is not null)
                return null;

            match = candidate;
        }

        return match;
    }
}

internal readonly record struct TellPeer(string Name, uint WorldId, string? World, bool HasPlayerPayload = false);

internal enum AreaChatKind
{
    None = 0,
    Yell = 1,
    Shout = 2,
}

internal sealed record CapturedMessage(
    PlayerSession Session,
    ConversationDescriptor Conversation,
    PlayerIdentity Sender,
    long SentAt,
    bool Outgoing,
    string Body,
    MessageKind Kind = MessageKind.Chat,
    string? Detail = null
)
{
    public bool IsAreaChat { get; init; }
    public AreaChatKind AreaChat { get; init; }
    public bool IsSilentSystem => Kind == MessageKind.SilentSystem;
}

internal readonly record struct MessageCursor(long SentAt, long Id) : IComparable<MessageCursor>
{
    public int CompareTo(MessageCursor other)
    {
        var timeOrder = SentAt.CompareTo(other.SentAt);
        return timeOrder == 0 ? Id.CompareTo(other.Id) : timeOrder;
    }
}

internal sealed record ChatMessage(
    long Id,
    long SentAt,
    bool Outgoing,
    PlayerIdentity Sender,
    string Body,
    string? Rejection,
    MessageKind Kind = MessageKind.Chat,
    string? Detail = null
)
{
    public MessageCursor Cursor => new(SentAt, Id);

    public bool IsSystem => Kind != MessageKind.Chat;

    public bool IsSilentSystem => Kind == MessageKind.SilentSystem;

    public bool IncludeInAiContext => Kind is MessageKind.Chat or MessageKind.System;
}

internal sealed record ConversationSummary(ConversationDescriptor Conversation, ChatMessage? Latest, long? LastSentAt);

internal sealed record MessagePage(IReadOnlyList<ChatMessage> Messages, bool HasOlder);
