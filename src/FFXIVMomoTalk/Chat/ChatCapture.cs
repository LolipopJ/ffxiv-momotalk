using System.Text;
using System.Text.RegularExpressions;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Chat;

internal sealed partial class ChatCapture(
    IChatGui chat,
    IFramework framework,
    SocialDirectory directory,
    MessageStore messages,
    CacheStore cache,
    IPluginLog log,
    Configuration? config = null,
    ISeStringEvaluator? evaluator = null
) : IChatWriteStatus, IDisposable
{
    private const int PendingLimit = 128;
    private static readonly PlayerIdentity SystemSender = new(0, string.Empty, 0, string.Empty);
    private readonly Queue<UnresolvedTell> waitingTells = new();
    private readonly Queue<UnresolvedPartyMessage> waitingParty = new();
    private volatile PlayerSession? owner;
    private ulong failedWriteOwner;
    private volatile bool disposed;

    public event Action<CapturedMessage, Task<long>?>? Captured;

    public event Action<PlayerSession, ConversationKey, CapturedMessage, string>? Rejected;

    public ulong FailedWriteOwner => Volatile.Read(ref failedWriteOwner);

    public void ClearFailedWrite(ulong contentId) => Interlocked.CompareExchange(ref failedWriteOwner, 0, contentId);

    public void RecordRejection(PlayerSession session, Task<long> echo, CapturedMessage original, string reason)
    {
        Rejected?.Invoke(session, original.Conversation.Key, original, reason);
        _ = ObserveWriteAsync(
            session.ContentId,
            messages.RecordRejectionAsync(session.ContentId, echo, original, reason)
        );
    }

    public bool RecordFailedTell(PlayerSession session, PlayerIdentity peer, long sentAt, string body, string reason)
    {
        if (ShouldFilterFailedTell(config, session, peer, body))
            return false;

        var attempt = new CapturedMessage(
            session,
            ConversationDescriptor.FromFriend(peer),
            session.Player,
            sentAt,
            true,
            body
        );
        _ = ObserveWriteAsync(session.ContentId, messages.RecordFailedTellAsync(attempt, reason));
        return true;
    }

    public void Attach()
    {
        chat.ChatMessage += OnChatMessageCaptureOriginals;
        chat.ChatMessageUnhandled += OnChatMessage;
        chat.LogMessage += OnLogMessage;
    }

    public void Dispose()
    {
        disposed = true;
        chat.ChatMessage -= OnChatMessageCaptureOriginals;
        chat.ChatMessageUnhandled -= OnChatMessage;
        chat.LogMessage -= OnLogMessage;
        waitingTells.Clear();
        waitingParty.Clear();
        ClearObservedLogs();
        ClearSystemTrackingState();
    }

    public void Update(SocialSnapshot snapshot)
    {
        if (!ReferenceEquals(owner, snapshot.Session))
        {
            owner = snapshot.Session;
            waitingTells.Clear();
            waitingParty.Clear();
            ClearObservedLogs();
            ClearSystemTrackingState();
        }

        TrackLastKnownState(snapshot);

        if (snapshot.Friends is not null)
        {
            while (waitingTells.TryDequeue(out var tell))
                ArchiveIfFriend(snapshot, tell);
        }

        if (snapshot.Statics is not null && snapshot.TempReady)
        {
            while (waitingParty.TryDequeue(out var partyMessage))
                ArchiveParty(snapshot, partyMessage);
        }

        FlushPendingSystemQueues(snapshot);
    }

    internal static TellPeer? ReadPeer(SeString sender)
    {
        if (sender.Payloads.OfType<PlayerPayload>().FirstOrDefault() is { } player)
        {
            return string.IsNullOrWhiteSpace(player.PlayerName)
                ? null
                : new TellPeer(player.PlayerName, player.World.RowId, null, HasPlayerPayload: true);
        }

        if (!TryReadVisiblePeer(sender, out var name, out var world))
            return null;

        return new TellPeer(name, 0, world, HasPlayerPayload: false);
    }

    internal static bool ShouldFilterMessage(Configuration? config, SeString sender, TellPeer? peer, string body)
    {
        if (config is null)
            return false;

        if (config.CompiledSenderFilterRegex is { } senderRegex)
        {
            var visibleSender = FormatVisibleSender(sender);
            if (
                IsRegexMatch(senderRegex, visibleSender)
                || (
                    peer is { } resolvedPeer
                    && !StringComparer.Ordinal.Equals(resolvedPeer.Name, visibleSender)
                    && IsRegexMatch(senderRegex, resolvedPeer.Name)
                )
            )
            {
                return true;
            }
        }

        return config.CompiledMessageFilterRegex is { } messageRegex && IsRegexMatch(messageRegex, body);
    }

    internal static bool ShouldFilterFailedTell(
        Configuration? config,
        PlayerSession session,
        PlayerIdentity peer,
        string body
    )
    {
        if (config is null)
            return false;

        if (config.CompiledSenderFilterRegex is { } senderRegex)
        {
            if (IsRegexMatch(senderRegex, peer.Name))
                return true;

            var crossWorld =
                !string.IsNullOrEmpty(peer.World)
                && (
                    peer.WorldId != 0 && session.Player.WorldId != 0
                        ? peer.WorldId != session.Player.WorldId
                        : !StringComparer.OrdinalIgnoreCase.Equals(peer.World, session.Player.World)
                );
            if (crossWorld && IsRegexMatch(senderRegex, $"{peer.Name}@{peer.World}"))
                return true;
        }

        return config.CompiledMessageFilterRegex is { } messageRegex && IsRegexMatch(messageRegex, body);
    }

    private static bool IsRegexMatch(Regex regex, string value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        try
        {
            return regex.IsMatch(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    internal static bool IsValidGlobalPlayerName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        var trimmed = name.AsSpan().Trim();
        if (trimmed.IsEmpty || !char.IsAsciiLetter(trimmed[0]))
            return false;

        return SocialSnapshot.TrySplitTwoPartName(trimmed, out var first, out var last)
            && IsValidNamePart(first)
            && IsValidNamePart(last);
    }

    private static bool IsValidNamePart(ReadOnlySpan<char> part)
    {
        if (part.Length < 2 || !char.IsAsciiLetter(part[0]))
            return false;

        if (part.Length == 2 && part[1] == '.')
            return true;

        foreach (var ch in part[1..])
        {
            if (!char.IsAsciiLetter(ch) && ch is not ('-' or '\''))
                return false;
        }

        return true;
    }

    private static bool TryReadVisiblePeer(SeString sender, out string name, out string? world)
    {
        var text = FormatVisibleSender(sender);
        if (text.Length == 0)
        {
            name = string.Empty;
            world = null;
            return false;
        }

        var separator = text.IndexOf('@');
        if (separator < 0)
        {
            name = text;
            world = null;
        }
        else
        {
            name = text.AsSpan(..separator).Trim().ToString();
            var trimmedWorld = text.AsSpan(separator + 1).Trim().ToString();
            world = trimmedWorld.Length > 0 ? trimmedWorld : null;
        }

        return name.Length > 0;
    }

    private static string FormatVisibleSender(SeString sender)
    {
        var builder = new StringBuilder();
        foreach (var payload in sender.Payloads)
        {
            switch (payload)
            {
                case IconPayload { Icon: BitmapFontIcon.CrossWorld }:
                    builder.Append('@');
                    break;
                case ITextProvider textProvider:
                    builder.Append(textProvider.Text.Replace((char)SeIconChar.CrossWorld, '@'));
                    break;
            }
        }

        return StripPrivateUse(builder.ToString()).Trim();
    }

    internal static bool BodyContainsPlayerName(string body, string fullName)
    {
        if (string.IsNullOrWhiteSpace(body) || string.IsNullOrWhiteSpace(fullName))
            return false;

        var trimmed = fullName.Trim();
        if (body.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            return true;

        if (!SocialSnapshot.TrySplitTwoPartName(trimmed, out var first, out var last))
            return false;

        return body.Contains($"{first} {last[0]}.", StringComparison.OrdinalIgnoreCase)
            || body.Contains($"{first[0]}. {last}", StringComparison.OrdinalIgnoreCase)
            || body.Contains($"{first[0]}. {last[0]}.", StringComparison.OrdinalIgnoreCase);
    }

    private static string StripPrivateUse(string value)
    {
        var hasPrivateUse = false;
        foreach (var ch in value)
        {
            if (ch is >= '\uE000' and <= '\uF8FF')
            {
                hasPrivateUse = true;
                break;
            }
        }

        if (!hasPrivateUse)
            return value;

        return string.Create(value.Length, value, static (span, src) =>
            {
                var len = 0;
                foreach (var ch in src)
                {
                    if (ch is not (>= '\uE000' and <= '\uF8FF'))
                        span[len++] = ch;
                }

                span[len..].Fill(' ');
            })
            .Trim();
    }

    private static bool TryMapChatType(XivChatType logKind, out ConversationKind kind, out int slot)
    {
        slot = 0;
        switch (logKind)
        {
            case XivChatType.TellIncoming or XivChatType.TellOutgoing:
                kind = ConversationKind.Tell;
                return true;
            case XivChatType.FreeCompany:
                kind = ConversationKind.FreeCompany;
                return true;
            case XivChatType.Ls1:
                kind = ConversationKind.Linkshell;
                slot = 1;
                return true;
            case XivChatType.Ls2:
                kind = ConversationKind.Linkshell;
                slot = 2;
                return true;
            case XivChatType.Ls3:
                kind = ConversationKind.Linkshell;
                slot = 3;
                return true;
            case XivChatType.Ls4:
                kind = ConversationKind.Linkshell;
                slot = 4;
                return true;
            case XivChatType.Ls5:
                kind = ConversationKind.Linkshell;
                slot = 5;
                return true;
            case XivChatType.Ls6:
                kind = ConversationKind.Linkshell;
                slot = 6;
                return true;
            case XivChatType.Ls7:
                kind = ConversationKind.Linkshell;
                slot = 7;
                return true;
            case XivChatType.Ls8:
                kind = ConversationKind.Linkshell;
                slot = 8;
                return true;
            case XivChatType.CrossLinkShell1:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 1;
                return true;
            case XivChatType.CrossLinkShell2:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 2;
                return true;
            case XivChatType.CrossLinkShell3:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 3;
                return true;
            case XivChatType.CrossLinkShell4:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 4;
                return true;
            case XivChatType.CrossLinkShell5:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 5;
                return true;
            case XivChatType.CrossLinkShell6:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 6;
                return true;
            case XivChatType.CrossLinkShell7:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 7;
                return true;
            case XivChatType.CrossLinkShell8:
                kind = ConversationKind.CrossWorldLinkshell;
                slot = 8;
                return true;
            case XivChatType.Alliance or XivChatType.Yell or XivChatType.Shout:
                kind = ConversationKind.TempAlliance;
                return true;
            case XivChatType.Party or XivChatType.CrossParty:
                kind = ConversationKind.Static;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    private static void OnChatMessageCaptureOriginals(IHandleableChatMessage message)
    {
        if (
            message.LogKind == XivChatType.StandardEmote
            || IsSystemLogChatType(message.LogKind)
            || TryMapChatType(message.LogKind, out _, out _)
        )
        {
            _ = message.OriginalSender;
            _ = message.OriginalMessage;
        }
    }

    private void OnChatMessage(IChatMessage message)
    {
        if (message.LogKind == XivChatType.StandardEmote)
        {
            var emoteBody = ChatTextExtractor.ExtractText(message.OriginalMessage, evaluator).Trim();
            if (string.IsNullOrWhiteSpace(emoteBody))
                return;

            if (
                !TryResolveObservedEmote(
                    message.OriginalSender,
                    message.OriginalMessage,
                    emoteBody,
                    directory.Current.Session?.Player,
                    out var emotePeer,
                    out var emoteOutgoing
                )
            )
            {
                return;
            }

            var senderSe = message.OriginalSender.IsEmpty
                ? SeString.Empty
                : SeString.Parse(message.OriginalSender.Data.Span);
            if (ShouldFilterMessage(config, senderSe, emotePeer, emoteBody))
                return;

            DispatchIncoming(
                new IncomingChat(
                    message.LogKind,
                    ConversationKind.Tell,
                    0,
                    emotePeer,
                    TellOutgoing: emoteOutgoing,
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    emoteBody,
                    MessageKind.System,
                    SystemCategory: SystemLogCategory.StandardEmote
                )
            );
            return;
        }

        if (TryHandleSystemLogMessage(message))
            return;

        if (!TryMapChatType(message.LogKind, out var kind, out var slot))
            return;

        var body = ChatTextExtractor.ExtractText(message.OriginalMessage, evaluator);
        if (string.IsNullOrWhiteSpace(body))
            return;

        var senderSeString = SeString.Parse(message.OriginalSender.Data.Span);
        var peer = ReadPeer(senderSeString);
        if (peer is null)
            return;

        var filtered = ShouldFilterMessage(config, senderSeString, peer, body);
        if (filtered && message.LogKind == XivChatType.TellIncoming)
            return;

        DispatchIncoming(
            new IncomingChat(
                message.LogKind,
                kind,
                slot,
                peer,
                message.LogKind == XivChatType.TellOutgoing,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                body,
                SkipPreDispatchReread: filtered,
                Filtered: filtered
            )
        );
    }

    private void DispatchIncoming(IncomingChat incoming)
    {
        var rereadFriends = !incoming.SkipPreDispatchReread && incoming.Kind == ConversationKind.Tell;
        var rereadSocial = !incoming.SkipPreDispatchReread && incoming.Kind != ConversationKind.Tell;
        if (framework.IsInFrameworkUpdateThread)
        {
            Receive(incoming, directory.Update(rereadFriends: rereadFriends, rereadSocial: rereadSocial));
        }
        else if (directory.Current.Session is { } observed)
        {
            _ = framework.RunOnFrameworkThread(() =>
            {
                if (disposed)
                    return;

                var snapshot = directory.Update(rereadFriends: rereadFriends, rereadSocial: rereadSocial);
                if (ReferenceEquals(observed, snapshot.Session))
                    Receive(incoming, snapshot);
            });
        }
    }

    private void Receive(IncomingChat incoming, SocialSnapshot snapshot)
    {
        Update(snapshot);
        if (snapshot.Session is not { } session)
            return;

        if (incoming.SystemCategory is { } systemCategory && systemCategory != SystemLogCategory.StandardEmote)
        {
            ReceiveSystemMessage(incoming, systemCategory, snapshot, session);
            return;
        }

        if (incoming.Kind == ConversationKind.Tell)
        {
            var tell = new UnresolvedTell(
                incoming.Peer!.Value,
                incoming.SentAt,
                incoming.TellOutgoing,
                incoming.Body,
                incoming.MessageKind,
                Filtered: incoming.Filtered
            );
            if (snapshot.Friends is not null)
            {
                ArchiveIfFriend(snapshot, tell);
                return;
            }

            if (waitingTells.Count == PendingLimit)
                waitingTells.Dequeue();

            waitingTells.Enqueue(tell);
            return;
        }

        if (
            incoming.Kind == ConversationKind.TempAlliance
            && (snapshot.Alliance == null || snapshot.TempAlliance == null)
        )
            return;

        if (
            directory.ResolveGroupSender(snapshot, incoming.ChatType, incoming.Kind, incoming.Peer, out var outgoing)
            is not { } sender
        )
        {
            return;
        }

        if (incoming.Filtered && !outgoing)
            return;

        switch (incoming.Kind)
        {
            case ConversationKind.FreeCompany:
                if (snapshot.FreeCompany is { } fc)
                    Archive(
                        new CapturedMessage(
                            session,
                            fc.ToDescriptor(),
                            sender,
                            incoming.SentAt,
                            outgoing,
                            incoming.Body
                        ),
                        fc.HasRealName,
                        filtered: incoming.Filtered
                    );
                break;

            case ConversationKind.Linkshell:
                if (snapshot.Linkshells.TryGetValue(incoming.Slot, out var ls))
                    Archive(
                        new CapturedMessage(
                            session,
                            ls.ToDescriptor(),
                            sender,
                            incoming.SentAt,
                            outgoing,
                            incoming.Body
                        ),
                        ls.HasRealName,
                        filtered: incoming.Filtered
                    );
                break;

            case ConversationKind.CrossWorldLinkshell:
                if (snapshot.CrossWorldLinkshells.TryGetValue(incoming.Slot, out var cwls))
                    Archive(
                        new CapturedMessage(
                            session,
                            cwls.ToDescriptor(),
                            sender,
                            incoming.SentAt,
                            outgoing,
                            incoming.Body
                        ),
                        cwls.HasRealName,
                        filtered: incoming.Filtered
                    );
                break;

            case ConversationKind.TempAlliance:
            {
                var areaChat = incoming.ChatType switch
                {
                    XivChatType.Yell => AreaChatKind.Yell,
                    XivChatType.Shout => AreaChatKind.Shout,
                    _ => AreaChatKind.None,
                };
                Archive(
                    new CapturedMessage(
                        session,
                        snapshot.TempAlliance!,
                        sender,
                        incoming.SentAt,
                        outgoing,
                        incoming.Body
                    )
                    {
                        IsAreaChat = areaChat != AreaChatKind.None,
                        AreaChat = areaChat,
                    },
                    updateDisplayName: false,
                    filtered: incoming.Filtered
                );
                break;
            }

            case ConversationKind.Static:
                if (!snapshot.TryGetConfirmedParty(out var party))
                    return;

                var partyMsg = new UnresolvedPartyMessage(
                    party.RosterKey,
                    sender,
                    incoming.SentAt,
                    outgoing,
                    incoming.Body,
                    Filtered: incoming.Filtered
                );
                if (snapshot.Statics is not null && snapshot.TempReady)
                {
                    ArchiveParty(snapshot, partyMsg);
                    return;
                }

                if (waitingParty.Count == PendingLimit)
                    waitingParty.Dequeue();

                waitingParty.Enqueue(partyMsg);
                break;
        }
    }

    private void ArchiveIfFriend(SocialSnapshot snapshot, UnresolvedTell tell)
    {
        if (snapshot.Session is not { } session || snapshot.ResolveTellPeer(tell.Peer) is not { } friend)
            return;

        var sender = tell.Outgoing ? session.Player : friend;
        var captured = new CapturedMessage(
            session,
            ConversationDescriptor.FromFriend(friend),
            sender,
            tell.SentAt,
            tell.Outgoing,
            tell.Body,
            tell.Kind,
            tell.Detail
        );
        Archive(captured, updateDisplayName: true, filtered: tell.Filtered);
    }

    private void ArchiveParty(SocialSnapshot snapshot, UnresolvedPartyMessage message)
    {
        if (snapshot.Session is not { } session || snapshot.Statics is null || !snapshot.TempReady)
            return;
        var target =
            snapshot.Statics.TryGetValue(message.RosterKey, out var group) ? group.ToDescriptor()
            : message.Kind == MessageKind.Chat
            && snapshot.TryGetConfirmedParty(out var currentParty)
            && StringComparer.Ordinal.Equals(currentParty.RosterKey, message.RosterKey)
                ? snapshot.TempParty
            : null;
        if (target is null)
            return;

        var captured = new CapturedMessage(
            session,
            target,
            message.Sender,
            message.SentAt,
            message.Outgoing,
            message.Body,
            message.Kind
        );
        Archive(captured, updateDisplayName: true, filtered: message.Filtered);
    }

    private void Archive(
        CapturedMessage captured,
        bool updateDisplayName,
        bool onlyIfConversationExists = false,
        bool filtered = false
    )
    {
        if (filtered)
        {
            if (captured.Outgoing)
                Captured?.Invoke(captured, null);
            return;
        }

        var write = onlyIfConversationExists
            ? messages.RecordExistingOnlyAsync(captured, updateDisplayName)
            : messages.RecordAsync(captured, updateDisplayName);
        _ = ObserveWriteAsync(captured.Session.ContentId, write);
        if (!captured.IsSilentSystem && !cache.IsIncompatibleFor(captured.Session.ContentId))
            _ = ObserveCacheAsync(cache.UnhideConversationAsync(captured.Session.ContentId, captured.Conversation.Key));
        Captured?.Invoke(captured, write);
    }

    private async Task ObserveWriteAsync(ulong contentId, Task write)
    {
        try
        {
            await write.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (owner is null || owner.ContentId == contentId)
                Volatile.Write(ref failedWriteOwner, contentId);
            log.Error(exception, "Unable to save a captured message.");
        }
    }

    private async Task ObserveCacheAsync(Task operation)
    {
        try
        {
            await operation.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            log.Error(exception, "Unable to unhide conversation in cache.");
        }
    }

    private sealed record IncomingChat(
        XivChatType ChatType,
        ConversationKind Kind,
        int Slot,
        TellPeer? Peer,
        bool TellOutgoing,
        long SentAt,
        string Body,
        MessageKind MessageKind = MessageKind.Chat,
        SystemLogCategory? SystemCategory = null,
        string? ChannelName = null,
        string? DedupKey = null,
        bool AllowLastKnown = false,
        bool QueueUntilResolved = false,
        bool ExistingConversationOnly = false,
        bool SkipPreDispatchReread = false,
        string? Detail = null,
        bool Filtered = false
    );

    private sealed record UnresolvedTell(
        TellPeer Peer,
        long SentAt,
        bool Outgoing,
        string Body,
        MessageKind Kind = MessageKind.Chat,
        string? Detail = null,
        bool Filtered = false
    );

    private sealed record UnresolvedPartyMessage(
        string RosterKey,
        PlayerIdentity Sender,
        long SentAt,
        bool Outgoing,
        string Body,
        MessageKind Kind = MessageKind.Chat,
        bool Filtered = false
    );
}
