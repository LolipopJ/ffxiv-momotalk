using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace FFXIVMomoTalk.Chat;

internal sealed record SendWarning(PlayerSession Session, ConversationKey? Conversation, string Message)
{
    public volatile bool AttachedToMessage;
}

internal sealed class ChatSender(
    IFramework framework,
    IChatGui chat,
    SocialDirectory directory,
    ChatCapture capture,
    IPluginLog log,
    ISeStringEvaluator? evaluator = null
) : IChatSender, IDisposable
{
    internal const int MaxCommandBytes = 500;
    private const uint ErrorMessageLogKind = 60;
    private const string FallbackTellRejection = "TellFailedCheckGameChat";
    private const string FallbackGroupRejection = "MessageFailedCheckGameChat";
    private static readonly TimeSpan ReconciliationWindow = TimeSpan.FromSeconds(5);

    private readonly List<PendingMessage> pending = new();
    private readonly ConcurrentQueue<SendWarning> warnings = new();
    public IChatCompletionService? Completion { get; set; }

    private volatile PendingMessage? submitting;
    private volatile bool disposed;

    public void Attach()
    {
        capture.Captured += OnCaptured;
        chat.LogMessage += OnLogMessage;
        chat.ChatMessageUnhandled += OnChatMessage;
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        submitting = null;
        capture.Captured -= OnCaptured;
        chat.LogMessage -= OnLogMessage;
        chat.ChatMessageUnhandled -= OnChatMessage;
        foreach (var request in pending)
            SaveFailedTell(request);

        pending.Clear();
    }

    public bool TrySubmit(
        PlayerSession session,
        SendTarget target,
        string draft,
        out Task<bool> submission,
        out string error
    ) => TrySubmitDraft(session, target, draft, autoTranslateTokens: null, out submission, out error);

    public bool TrySubmitDraft(
        PlayerSession session,
        SendTarget target,
        string draft,
        IReadOnlyList<DraftAutoTranslateToken>? autoTranslateTokens,
        out Task<bool> submission,
        out string error
    )
    {
        if (
            !TryBuildEncodedCommand(
                target,
                draft,
                autoTranslateTokens,
                out var body,
                out var normalizedTokens,
                out _,
                out error
            )
        )
        {
            submission = Task.FromResult(false);
            return false;
        }

        submission = DispatchAsync(
            new PendingMessage(session, target, body) { AutoTranslateTokens = normalizedTokens }
        );
        return true;
    }

    public SendWarning? TakeWarning() => warnings.TryDequeue(out var warning) ? warning : null;

    public void InvalidateConversation(PlayerSession session, ConversationKey conversation)
    {
        if (disposed)
            return;

        if (framework.IsInFrameworkUpdateThread)
            RemovePendingConversation(session, conversation);
        else
            _ = framework.RunOnFrameworkThread(() => RemovePendingConversation(session, conversation));
    }

    public void Update(PlayerSession? session)
    {
        for (var index = pending.Count - 1; index >= 0; index--)
        {
            var request = pending[index];
            if (request.Invalidated)
            {
                pending.RemoveAt(index);
                continue;
            }

            var rejectedWithoutEcho = !request.EchoObserved && request.Rejection is not null;
            if (!rejectedWithoutEcho && IsActive(request, session))
                continue;

            if (
                !SaveFailedTell(request)
                && ReferenceEquals(request.Session, session)
                && !request.EchoObserved
                && request.Rejection is null
            )
            {
                Warn(request, FallbackRejection(request.Conversation.Kind));
            }

            pending.RemoveAt(index);
        }
    }

    internal static bool TryBuildCommand(
        SendTarget target,
        string draft,
        out string body,
        out string command,
        out string error
    )
    {
        command = string.Empty;
        if (!TryNormalizeBody(draft, out body, out error))
            return false;

        command = $"{target.CommandPrefix} {body}";
        if (Encoding.UTF8.GetByteCount(command) > MaxCommandBytes)
        {
            error = "MessageTooLong";
            return false;
        }

        return true;
    }

    internal bool TryBuildEncodedCommand(
        SendTarget target,
        string draft,
        IReadOnlyList<DraftAutoTranslateToken>? autoTranslateTokens,
        out string body,
        out IReadOnlyList<DraftAutoTranslateToken> normalizedTokens,
        out byte[] encodedCommand,
        out string error
    )
    {
        normalizedTokens = [];
        encodedCommand = [];
        if (!TryNormalizeBody(draft, out body, out error))
            return false;

        normalizedTokens = ChatCompletionService.RebaseTokensForTrimmedBody(draft, body, autoTranslateTokens);
        if (Completion is not null && body.Contains((char)SeIconChar.AutoTranslateOpen))
            return Completion.TryEncodeCommand(
                target.CommandPrefix,
                body,
                normalizedTokens,
                out encodedCommand,
                out error
            );

        var command = $"{target.CommandPrefix} {body}";
        var bytes = Encoding.UTF8.GetBytes(command);
        if (bytes.Length > MaxCommandBytes)
        {
            error = "MessageTooLong";
            return false;
        }

        encodedCommand = bytes;
        return true;
    }

    private static bool TryNormalizeBody(string draft, out string body, out string error)
    {
        body = string.Empty;
        if (draft.Any(character => char.IsControl(character) || character is '\u2028' or '\u2029'))
        {
            error = "MessageMustBeSingleLine";
            return false;
        }

        if (string.IsNullOrWhiteSpace(draft))
        {
            error = "EnterMessageBeforeSending";
            return false;
        }

        body = NormalizeBody(draft);
        error = string.Empty;
        return true;
    }

    private async Task<bool> DispatchAsync(PendingMessage request)
    {
        try
        {
            await framework.RunOnFrameworkThread(() => Dispatch(request)).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            log.Error(exception, "The native chat submission failed.");
            Warn(request, FallbackRejection(request.Conversation.Kind));
        }

        return request.StartedAt != 0;
    }

    private unsafe void Dispatch(PendingMessage request)
    {
        if (disposed)
            return;

        var isTell = request.Conversation.Kind == ConversationKind.Tell;
        var snapshot = directory.Update(rereadFriends: isTell, rereadSocial: !isTell);
        if (!ReferenceEquals(request.Session, snapshot.Session))
            return;

        if (!directory.IsPlayerReady(request.Session))
        {
            Warn(request, "GameChatUnavailable");
            return;
        }

        if (snapshot.FindSendTarget(request.Conversation, out var unavailable) is not { } target)
        {
            Warn(request, unavailable!);
            return;
        }

        request.Target = target;
        if (
            !TryBuildEncodedCommand(
                target,
                request.Body,
                request.AutoTranslateTokens,
                out _,
                out _,
                out var encodedCommand,
                out var error
            )
        )
        {
            Warn(request, error);
            return;
        }

        var ui = UIModule.Instance();
        if (ui is null)
        {
            Warn(request, "GameChatUnavailable");
            return;
        }

        Utf8String input = default;
        fixed (byte* bytesPtr = encodedCommand)
            input.Ctor_FromSequence(bytesPtr, (nuint)encodedCommand.Length);

        var submitted = false;
        try
        {
            if (input.StringPtr.Value is null)
            {
                Warn(request, "GameCouldNotPrepareMessage");
                return;
            }

            // Match the native chat input filter before submitting the original bytes.
            input.SanitizeString((AllowedEntities)0x27F);
            if (!input.AsSpan().SequenceEqual(encodedCommand))
            {
                Warn(request, "GameCannotSendText");
                return;
            }

            pending.Add(request);
            submitting = request;
            request.StartedAt = Stopwatch.GetTimestamp();
            request.SentAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            ui->ProcessChatBoxEntry(&input);
            submitted = true;
        }
        catch
        {
            if (!submitted && !request.EchoObserved)
            {
                pending.Remove(request);
                request.StartedAt = 0;
                request.SentAt = 0;
            }

            throw;
        }
        finally
        {
            submitting = null;
            input.Dtor();
        }
    }

    private void OnCaptured(CapturedMessage captured, Task<long>? archive)
    {
        if (!captured.Outgoing || captured.IsAreaChat || captured.Kind != MessageKind.Chat)
            return;

        var body = NormalizeBody(captured.Body);
        var request =
            submitting is { } current && MatchesEcho(current)
                ? current
                : pending.FirstOrDefault(candidate => MatchesEcho(candidate) && candidate.Rejection is null)
                    ?? pending.FirstOrDefault(MatchesEcho);
        if (request is null)
        {
            // Track Tells sent directly from the native in-game chat box so server rejections still attach.
            if (archive is not null && captured.Conversation.ToTellPeer() is { } tellPeer)
            {
                var target = new SendTarget(
                    captured.Conversation.Key,
                    $"/tell {tellPeer.Name}@{tellPeer.World}",
                    tellPeer
                );
                pending.Add(
                    new PendingMessage(captured.Session, target, body)
                    {
                        EchoObserved = true,
                        Echo = archive,
                        EchoMessage = captured,
                        StartedAt = Stopwatch.GetTimestamp(),
                    }
                );
            }

            return;
        }

        request.MarkEchoObserved(archive, captured);
        AttachRejection(request);

        bool MatchesEcho(PendingMessage candidate) =>
            !candidate.Invalidated
            && !candidate.EchoObserved
            && IsActive(candidate, captured.Session)
            && candidate.Conversation == captured.Conversation.Key
            && candidate.Body == body;
    }

    private void OnChatMessage(IChatMessage message)
    {
        if (framework is not null && !framework.IsInFrameworkUpdateThread)
            return;

        if (submitting is not { Invalidated: false, Rejection: null } current)
            return;

        if (message.LogKind is XivChatType.ErrorMessage or XivChatType.SystemError)
        {
            var reason = current.Conversation.IsGroup
                ? ExtractErrorReason(
                    ChatTextExtractor.ExtractText(message.OriginalMessage, evaluator),
                    current.Conversation.Kind
                )
                : FallbackTellRejection;
            Reject(current, reason);
        }
    }

    private void OnLogMessage(ILogMessage message)
    {
        var id = message.LogMessageId;
        var isKnown = ClassifyTellLogMessage(id, out var hasRecipient, out var nativeCallOnly);
        var isSyncError =
            submitting is not null && message.GameData.ValueNullable?.LogKind.RowId == ErrorMessageLogKind;
        if (!isKnown && !isSyncError)
            return;

        if (!isKnown)
            nativeCallOnly = true;

        var snapshot = directory.Current;
        if (snapshot.Session is not { } session)
            return;

        if (!hasRecipient && submitting is { Invalidated: false, Conversation.IsGroup: true } activeGroup)
        {
            var groupReason = ReadGroupLogRejection(id);
            if (framework.IsInFrameworkUpdateThread)
                Reject(activeGroup, groupReason);
            return;
        }

        TellPeer? recipient = null;
        if (hasRecipient && message.TryGetStringParameter(0, out var parameter))
            recipient = ChatCapture.ReadPeer(SeString.Parse(parameter.Data.Span));

        if (
            recipient is null or { WorldId: 0, World: null }
            && message.TargetEntity is { IsPlayer: true, HomeWorldId: > 0 } target
        )
        {
            var name = target.Name.ExtractText();
            if (
                recipient is not { } observed
                || SocialSnapshot.MatchesCharacterName(name, observed.Name, allowAbbreviation: true)
            )
                recipient = new TellPeer(name, target.HomeWorldId, null);
        }

        var reason = ReadTellRejection(id);
        if (framework.IsInFrameworkUpdateThread)
            HandleRejection(session, id, recipient, hasRecipient, nativeCallOnly, reason);
        else if (!nativeCallOnly)
            _ = framework.RunOnFrameworkThread(() =>
                HandleRejection(session, id, recipient, hasRecipient, false, reason)
            );
    }

    private void HandleRejection(
        PlayerSession session,
        uint logMessageId,
        TellPeer? recipient,
        bool hasRecipient,
        bool nativeCallOnly,
        string reason
    )
    {
        var snapshot = directory.Current;
        if (disposed || !ReferenceEquals(snapshot.Session, session))
            return;

        var peerKey = ResolveRejectionConversation(snapshot, session, recipient);
        if (peerKey is null && (hasRecipient || recipient is not null))
            return;

        if (submitting is { Invalidated: false } current && (peerKey is null || current.Conversation == peerKey))
        {
            Reject(current, reason);
            return;
        }

        if (nativeCallOnly)
            return;

        var mayBeGroupRejection = peerKey is null && IsGroupRejectionLogMessage(logMessageId);
        var candidates = pending
            .Where(request =>
                !request.Invalidated
                && request.Rejection is null
                && IsActive(request, session)
                && (request.Conversation.Kind == ConversationKind.Tell || mayBeGroupRejection)
                && (peerKey is null || request.Conversation == peerKey)
            )
            .ToArray();
        if (candidates.Length == 1)
        {
            var target = candidates[0];
            Reject(target, target.Conversation.IsGroup ? ReadGroupLogRejection(logMessageId) : reason);
        }
        else if (candidates.Length > 0)
        {
            var firstConversation = candidates[0].Conversation;
            ConversationKey? conversation = candidates.All(request => request.Conversation == firstConversation)
                ? firstConversation
                : null;
            var warning = mayBeGroupRejection ? ReadGroupLogRejection(logMessageId) : reason;
            warnings.Enqueue(new SendWarning(session, conversation, warning));
        }
        else if (peerKey is { } rejectedKey)
        {
            warnings.Enqueue(new SendWarning(session, rejectedKey, reason));
        }
    }

    private ConversationKey? ResolveRejectionConversation(
        SocialSnapshot snapshot,
        PlayerSession session,
        TellPeer? recipient
    )
    {
        if (recipient is not { } target)
            return null;

        if (snapshot.ResolveTellPeer(target) is { } resolved)
            return ConversationKey.Tell(resolved.ContentId);

        var mayHaveUnseparatedWorld = target.WorldId == 0 && target.World is null;
        ConversationKey? matched = null;
        foreach (var request in pending)
        {
            if (
                request.Invalidated
                || request.Rejection is not null
                || !IsActive(request, session)
                || request.Target.TellPeer is not { } candidate
                || !SocialSnapshot.MatchesWorld(candidate, target)
            )
            {
                continue;
            }

            if (
                !SocialSnapshot.MatchesCharacterName(
                    candidate.Name,
                    target.Name,
                    allowAbbreviation: !target.HasPlayerPayload
                )
                && !(
                    mayHaveUnseparatedWorld
                    && StringComparer.OrdinalIgnoreCase.Equals(target.Name, candidate.Name + candidate.World)
                )
            )
            {
                continue;
            }

            if (matched is { } existing && existing != request.Conversation)
                return null;

            matched = request.Conversation;
        }

        return matched;
    }

    private static bool IsGroupRejectionLogMessage(uint id) => id is 484 or 749 or 3831 or 3876 or 7382;

    private static bool ClassifyTellLogMessage(uint id, out bool hasRecipient, out bool nativeCallOnly)
    {
        hasRecipient = id is 49 or 50 or 1642 or 7485;
        nativeCallOnly = id is 483 or 484 or 3875 or 3877;
        return hasRecipient
            || nativeCallOnly
            || id
                is 51
                    or 55
                    or 690
                    or 691
                    or 749
                    or 1641
                    or 1643
                    or 3831
                    or 3832
                    or 3872
                    or 3873
                    or 3874
                    or 3876
                    or 3881
                    or 5655
                    or 7382
                    or 7486
                    or 7489
                    or 9743;
    }

    private static string ReadGroupLogRejection(uint logMessageId) =>
        logMessageId switch
        {
            484 => "MessageDisallowedText",
            749 => "MessageRateLimited",
            3831 => "ChatUnavailableNow",
            3876 => "MessageParticipationDisabled",
            7382 => "MessageChatRestricted",
            _ => FallbackGroupRejection,
        };

    private static string ReadTellRejection(uint logMessageId) =>
        logMessageId switch
        {
            49 => "TellRecipientBusy",
            50 or 7485 => "TellRecipientMayBeOffline",
            51 => "TellRecipientNotFound",
            55 => "TellRecipientBlacklisted",
            483 => "TellFailed",
            484 => "TellDisallowedText",
            690 => "TellUnavailableInDuty",
            691 => "TellRecipientInDuty",
            749 => "TellRateLimited",
            1641 => "TellUnavailableInPvP",
            1642 => "TellRecipientInPvP",
            1643 => "TellUnavailableInCustomPvP",
            3831 => "ChatUnavailableNow",
            3832 => "TellRecipientInRestrictedArea",
            3872 => "TellRecipientInDifferentDuty",
            3873 => "TellCommandUnavailableInDuty",
            3874 => "TellCannotReplyOutsideDuty",
            3875 => "TellCommandUnavailableNow",
            3876 => "TellParticipationDisabled",
            3877 => "TellRecipientWorldInvalid",
            3881 => "TellRefreshFriendList",
            5655 => "TellRecipientOffline",
            7382 => "TellChatRestricted",
            7486 => "TellRecruitmentEnded",
            7489 => "TellRecipientInDifferentDataCenter",
            9743 => "TellRecipientMutedOrBlocked",
            _ => FallbackTellRejection,
        };

    private static string ExtractErrorReason(string rawText, ConversationKind kind)
    {
        var trimmed = rawText.Trim();
        return trimmed.Length > 0 ? trimmed : FallbackRejection(kind);
    }

    private static string FallbackRejection(ConversationKind kind) =>
        kind == ConversationKind.Tell ? FallbackTellRejection : FallbackGroupRejection;

    private void Reject(PendingMessage request, string reason)
    {
        if (request.Invalidated || request.Rejection is not null)
            return;

        var rejection = new SendWarning(request.Session, request.Conversation, reason);
        request.MarkRejected(rejection);
        if (request.Echo is null)
            warnings.Enqueue(rejection);
        else
            AttachRejection(request);
    }

    private void AttachRejection(PendingMessage request)
    {
        if (
            request.Invalidated
            || request.Echo is not { } echo
            || request.EchoMessage is not { } echoMessage
            || request.Rejection is not { } rejection
        )
        {
            return;
        }

        capture.RecordRejection(request.Session, echo, echoMessage, rejection.Message);
        rejection.AttachedToMessage = true;
    }

    private bool SaveFailedTell(PendingMessage request)
    {
        if (request.Invalidated || request.EchoObserved || request.Target.TellPeer is not { } peer)
            return false;

        var rejection = request.Rejection;
        if (
            !capture.RecordFailedTell(
                request.Session,
                peer,
                request.SentAt,
                request.Body,
                rejection?.Message ?? FallbackTellRejection
            )
        )
        {
            return false;
        }

        rejection?.AttachedToMessage = true;
        return true;
    }

    private void RemovePendingConversation(PlayerSession session, ConversationKey conversation)
    {
        if (disposed)
            return;

        if (submitting is { } active && ReferenceEquals(active.Session, session) && active.Conversation == conversation)
        {
            active.MarkInvalidated();
        }

        for (var index = pending.Count - 1; index >= 0; index--)
        {
            var request = pending[index];
            if (ReferenceEquals(request.Session, session) && request.Conversation == conversation)
            {
                request.MarkInvalidated();
                pending.RemoveAt(index);
            }
        }
    }

    private void Warn(PendingMessage request, string reason) =>
        warnings.Enqueue(new SendWarning(request.Session, request.Conversation, reason));

    private static bool IsActive(PendingMessage request, PlayerSession? session) =>
        ReferenceEquals(request.Session, session) && Stopwatch.GetElapsedTime(request.StartedAt) < ReconciliationWindow;

    private static string NormalizeBody(string text) => text.Trim().Normalize(NormalizationForm.FormC);

    private enum PendingMessagePhase
    {
        Queued,
        InFlight,
        EchoObserved,
        RejectedWithoutEcho,
        EchoAndRejected,
        Invalidated,
    }

    private sealed class PendingMessage(PlayerSession session, SendTarget target, string body)
    {
        public PlayerSession Session { get; } = session;

        public ConversationKey Conversation => Target.Key;

        public SendTarget Target { get; set; } = target;

        public string Body { get; } = body;

        public IReadOnlyList<DraftAutoTranslateToken> AutoTranslateTokens { get; init; } = [];

        public Task<long>? Echo { get; set; }

        public CapturedMessage? EchoMessage { get; set; }

        public bool EchoObserved { get; set; }

        public bool Invalidated { get; set; }

        public SendWarning? Rejection { get; set; }

        public long StartedAt { get; set; }

        public long SentAt { get; set; }

        public PendingMessagePhase Phase =>
            Invalidated ? PendingMessagePhase.Invalidated
            : EchoObserved && Rejection is not null ? PendingMessagePhase.EchoAndRejected
            : EchoObserved ? PendingMessagePhase.EchoObserved
            : Rejection is not null ? PendingMessagePhase.RejectedWithoutEcho
            : StartedAt != 0 ? PendingMessagePhase.InFlight
            : PendingMessagePhase.Queued;

        public void MarkEchoObserved(Task<long>? echo, CapturedMessage message)
        {
            EchoObserved = true;
            Echo = echo;
            EchoMessage = message;
        }

        public void MarkRejected(SendWarning rejection) => Rejection = rejection;

        public void MarkInvalidated() => Invalidated = true;
    }
}
