using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace FFXIVMomoTalk.Chat;

internal enum LogSourceSenderStatus
{
    Unavailable,
    Matched,
    Mismatched,
}

internal readonly record struct LogSourceCandidate(
    int LogMessageIndex,
    ulong ContentId,
    LogSourceSenderStatus SenderStatus
);

internal sealed unsafe partial class SocialDirectory
{
    private Dictionary<uint, string>? worldNamesById;
    private Dictionary<uint, string>? publicWorldNamesById;
    private Dictionary<string, (uint RowId, string Name)>? publicWorldsByName;

    // Must be called on the Dalamud framework thread.
    public PlayerIdentity? ResolveGroupSender(
        SocialSnapshot snapshot,
        XivChatType chatType,
        ConversationKind kind,
        TellPeer? peer,
        out bool outgoing
    )
    {
        outgoing = false;
        if (snapshot.Session is not { } session)
            return null;

        if (peer is not { } parsed)
            return null;

        var name = parsed.Name.Trim();
        if (name.Length == 0)
            return null;

        var worldId = parsed.WorldId;
        var worldName = ResolveWorldName(worldId);

        if (worldId == 0 && !string.IsNullOrWhiteSpace(parsed.World))
        {
            var trimmedWorld = parsed.World.Trim();
            if (TryFindWorldByName(trimmedWorld, out var matchedWorld))
            {
                worldId = matchedWorld.RowId;
                worldName = matchedWorld.Name;
            }
            else
            {
                worldName = trimmedWorld;
            }
        }

        // The game omits PlayerPayload for the local player's own chat lines and may abbreviate the display name.
        if (
            !parsed.HasPlayerPayload
            && SocialSnapshot.MatchesWorld(session.Player, parsed)
            && SocialSnapshot.MatchesCharacterName(session.Player.Name, name, allowAbbreviation: true)
        )
        {
            outgoing = true;
            return session.Player;
        }

        // Resolve roster members before assuming a home world for abbreviated names.
        var lookupPeer = new TellPeer(name, worldId, worldName.Length > 0 ? worldName : null, parsed.HasPlayerPayload);
        if (kind == ConversationKind.TempAlliance)
        {
            if (snapshot.Alliance?.Resolve(lookupPeer) is { } member)
            {
                outgoing = member.ContentId == session.ContentId;
                return member;
            }
            if (chatType is XivChatType.Shout or XivChatType.Yell)
                return null;
        }
        if (kind == ConversationKind.Static && snapshot.ResolvePartyMember(lookupPeer) is { } partyMember)
        {
            outgoing = partyMember.ContentId == session.ContentId;
            return outgoing ? session.Player : partyMember;
        }

        if (
            worldId == 0
            && (
                kind
                is ConversationKind.FreeCompany
                    or ConversationKind.Linkshell
                    or ConversationKind.Static
                    or ConversationKind.TempAlliance
            )
        )
        {
            worldId = session.Player.WorldId;
            worldName = session.Player.World;
            lookupPeer = new TellPeer(name, worldId, worldName, parsed.HasPlayerPayload);
        }

        if (
            SocialSnapshot.MatchesCharacterName(session.Player.Name, name, allowAbbreviation: !parsed.HasPlayerPayload)
            && (worldId == 0 || worldId == session.Player.WorldId)
        )
        {
            outgoing = true;
            return session.Player;
        }

        if (snapshot.ResolvePartyMember(lookupPeer) is { } activePartyMatch)
        {
            outgoing = activePartyMatch.ContentId == session.ContentId;
            return outgoing ? session.Player : activePartyMatch;
        }

        if (snapshot.ResolveTellPeer(lookupPeer) is { } friendMatch)
            return friendMatch;

        var proxyCid = LookupMemberProxyContentId(kind, name, worldId);
        if (proxyCid != 0)
            return ResolveIdentityByContentId(snapshot, session, proxyCid, name, worldId, worldName, out outgoing);

        var logCid = LookupLogSourceContentId(chatType, name, worldId);
        if (logCid != 0)
            return ResolveIdentityByContentId(snapshot, session, logCid, name, worldId, worldName, out outgoing);

        return new PlayerIdentity(0, name, worldId, worldName);
    }

    private static PlayerIdentity ResolveIdentityByContentId(
        SocialSnapshot snapshot,
        PlayerSession session,
        ulong contentId,
        string fallbackName,
        uint worldId,
        string worldName,
        out bool outgoing
    )
    {
        if (contentId == session.ContentId)
        {
            outgoing = true;
            return session.Player;
        }

        outgoing = false;
        if (snapshot.Party?.Members.FirstOrDefault(member => member.ContentId == contentId) is { } partyMember)
            return partyMember;

        if (snapshot.Friends is not null && snapshot.Friends.TryGetValue(contentId, out var friend))
            return friend;

        return new PlayerIdentity(contentId, fallbackName, worldId, worldName);
    }

    private static ulong LookupMemberProxyContentId(ConversationKind kind, string name, uint worldId)
    {
        InfoProxyCommonList* proxy = null;
        switch (kind)
        {
            case ConversationKind.FreeCompany:
                var fc = InfoProxyFreeCompanyMember.Instance();
                if (fc is not null)
                    proxy = &fc->InfoProxyCommonList;
                break;
            case ConversationKind.Linkshell:
                var ls = InfoProxyLinkshellMember.Instance();
                if (ls is not null)
                    proxy = &ls->InfoProxyCommonList;
                break;
            case ConversationKind.CrossWorldLinkshell:
                var cwls = InfoProxyCrossWorldLinkshellMember.Instance();
                if (cwls is not null)
                    proxy = &cwls->InfoProxyCommonList;
                break;
        }

        return QueryCommonList(proxy, name, (ushort)worldId);
    }

    private static ulong QueryCommonList(InfoProxyCommonList* proxy, string name, ushort worldId) =>
        proxy is null || proxy->EntryCount == 0 || proxy->CharData is null
            ? 0
            : QueryCommonListSpan(proxy->CharDataSpan, name, worldId);

    private static ulong QueryCommonListSpan(
        ReadOnlySpan<InfoProxyCommonList.CharacterData> span,
        string name,
        ushort worldId
    )
    {
        ulong matched = 0;
        foreach (ref readonly var entry in span)
        {
            if (entry.ContentId == 0)
                continue;

            if (worldId != 0 && entry.HomeWorld != worldId)
                continue;

            if (!StringComparer.OrdinalIgnoreCase.Equals(entry.NameString.Trim(), name))
                continue;

            if (matched != 0 && matched != entry.ContentId)
                return 0;

            matched = entry.ContentId;
        }

        return matched;
    }

    private static ulong LookupLogSourceContentId(XivChatType chatType, string senderName, uint worldId)
    {
        var logModule = RaptureLogModule.Instance();
        if (logModule is null || logModule->MsgSourceArray is null)
            return 0;

        var length = logModule->MsgSourceArrayLength;
        if (length is <= 0 or > 4096)
            return 0;

        var currentIndex = (int)logModule->GetCurrentLogIndex();
        var minIndex = Math.Max(0, currentIndex - 4);
        var candidates = new List<LogSourceCandidate>();

        for (var i = 0; i < length; i++)
        {
            var entry = logModule->MsgSourceArray[i];
            if (
                entry.ContentId == 0
                || entry.LogMessageIndex < minIndex
                || entry.LogMessageIndex > currentIndex + 1
                || entry.ChatType != (short)chatType
            )
            {
                continue;
            }

            if (worldId != 0 && entry.World > 0 && (uint)(ushort)entry.World != worldId)
                continue;

            // The just-arrived entry can be present in MsgSourceArray before its log detail is readable.
            // Keep such entries eligible as a fallback instead of dropping the sender's ContentId.
            var senderStatus = LogSourceSenderStatus.Unavailable;
            if (
                logModule->GetLogMessageDetail(
                    entry.LogMessageIndex,
                    out var rawSender,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _
                )
                && rawSender.Length > 0
            )
            {
                var parsed = ChatCapture.ReadPeer(SeString.Parse(rawSender));
                senderStatus =
                    parsed is not null
                    && SocialSnapshot.MatchesCharacterName(parsed.Value.Name, senderName, allowAbbreviation: true)
                        ? LogSourceSenderStatus.Matched
                        : LogSourceSenderStatus.Mismatched;
            }

            candidates.Add(new LogSourceCandidate(entry.LogMessageIndex, entry.ContentId, senderStatus));
        }

        return SelectLogSourceContentId(candidates);
    }

    internal static ulong SelectLogSourceContentId(IReadOnlyList<LogSourceCandidate> candidates)
    {
        var bestMatchedIndex = -1;
        ulong bestMatchedCid = 0;
        var bestUnavailableIndex = -1;
        ulong bestUnavailableCid = 0;
        foreach (var candidate in candidates)
        {
            if (candidate.SenderStatus == LogSourceSenderStatus.Matched)
            {
                if (candidate.LogMessageIndex >= bestMatchedIndex)
                {
                    bestMatchedIndex = candidate.LogMessageIndex;
                    bestMatchedCid = candidate.ContentId;
                }
            }
            else if (candidate.SenderStatus == LogSourceSenderStatus.Unavailable)
            {
                if (candidate.LogMessageIndex >= bestUnavailableIndex)
                {
                    bestUnavailableIndex = candidate.LogMessageIndex;
                    bestUnavailableCid = candidate.ContentId;
                }
            }
        }

        return bestMatchedCid != 0 ? bestMatchedCid : bestUnavailableCid;
    }

    private void EnsureWorldCache()
    {
        if (worldNamesById is not null)
            return;

        var worlds = data.GetExcelSheet<World>();
        var byId = new Dictionary<uint, string>();
        var publicById = new Dictionary<uint, string>();
        var publicByName = new Dictionary<string, (uint RowId, string Name)>(StringComparer.OrdinalIgnoreCase);
        foreach (var world in worlds)
        {
            var name = world.Name.ToString();
            if (name.Length == 0)
                continue;

            byId[world.RowId] = name;
            if (world.IsPublic)
            {
                publicById[world.RowId] = name;
                publicByName.TryAdd(name, (world.RowId, name));
            }
        }

        worldNamesById = byId;
        publicWorldNamesById = publicById;
        publicWorldsByName = publicByName;
    }

    private string ResolveWorldName(uint worldId)
    {
        if (worldId == 0)
            return string.Empty;

        EnsureWorldCache();
        return worldNamesById!.GetValueOrDefault(worldId, string.Empty);
    }

    public bool TryResolvePublicWorld(PlayerIdentity player, out uint worldId, out string worldName)
    {
        worldId = player.WorldId;
        if (TryGetPublicWorldName(worldId, out worldName))
            return true;

        if (!string.IsNullOrWhiteSpace(player.World) && TryFindWorldByName(player.World.Trim(), out var matched))
        {
            (worldId, worldName) = matched;
            return true;
        }

        worldId = 0;
        worldName = string.Empty;
        return false;
    }

    public bool TryGetPublicWorldName(uint worldId, out string worldName)
    {
        if (worldId == 0)
        {
            worldName = string.Empty;
            return false;
        }

        EnsureWorldCache();
        return publicWorldNamesById!.TryGetValue(worldId, out worldName!);
    }

    private bool TryFindWorldByName(string name, out (uint RowId, string Name) matched)
    {
        EnsureWorldCache();
        return publicWorldsByName!.TryGetValue(name, out matched);
    }
}
