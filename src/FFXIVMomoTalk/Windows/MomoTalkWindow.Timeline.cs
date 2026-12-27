using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const float MinAutoLoadOlderThreshold = 80f;
    private const float MaxAutoLoadOlderThreshold = 180f;
    private const float AutoLoadOlderViewportRatio = 0.35f;

    internal static float ComputeAutoLoadOlderThreshold(float timelineHeight, float scale) =>
        Math.Clamp(
            timelineHeight * AutoLoadOlderViewportRatio,
            MinAutoLoadOlderThreshold * scale,
            MaxAutoLoadOlderThreshold * scale
        );

    internal static bool ShouldAutoLoadOlder(
        bool hasOlder,
        bool isLoading,
        bool readFailed,
        int messageCount,
        bool followLatest,
        bool hasPrependAnchor,
        bool sameConversation,
        bool interactionBlocked,
        float scrollY,
        float timelineHeight,
        float scale
    ) =>
        hasOlder
        && !isLoading
        && !readFailed
        && messageCount > 0
        && !followLatest
        && !hasPrependAnchor
        && sameConversation
        && !interactionBlocked
        && scrollY <= ComputeAutoLoadOlderThreshold(timelineHeight, scale);

    private static float SnapHeight(float height) => MathF.Ceiling(height);

    private unsafe float MeasureTimelineHeight(
        SocialSnapshot snapshot,
        ConversationHistory view,
        ConversationDescriptor currentConv,
        float availWidth,
        bool showTyping,
        AiReplySnapshot replyState,
        TranslationSnapshot translateState,
        float scale,
        long? prependAnchor,
        out float? anchorY
    )
    {
        anchorY = null;
        var hasReplyCard =
            replyState.Status == AiReplyStatus.Loading
            || (replyState.Status == AiReplyStatus.Ready && replyState.Options.Count > 0);
        var totalHeight = SnapHeight(6f * scale);

        if (view.ReadFailed)
        {
            var maxWidth = MathF.Max(80f * scale, availWidth - 44f * scale);
            totalHeight += SnapHeight(
                ChatVisuals.MeasureSystemBanner(Loc.Text("ReadHistoryFailed"), maxWidth, scale).Height
            );
            totalHeight += MeasureCenteredPillButtonHeight(Loc.Text("Retry"), scale);
        }
        else if (view.HasOlder)
        {
            totalHeight += MeasureCenteredPillButtonHeight(
                view.IsLoading ? Loc.Text("LoadingEarlierMessages") : Loc.Text("LoadEarlierMessages"),
                scale
            );
        }
        else if (
            view.Messages.Count == 0
            && !showTyping
            && !hasReplyCard
            && (!view.IsLoading || view.ShowLoadingPlaceholder)
        )
        {
            var label = view.IsLoading ? Loc.Text("LoadingHistory") : Loc.Text("NoMessages");
            var textSize = ChatVisuals.CalcTextSize(label, ImGui.GetFontSize());
            totalHeight += SnapHeight(textSize.Y + 24f * scale);
        }

        long? previousSentAt = null;
        SenderGroupKey? previousSpeaker = null;
        var previousHadRejection = false;
        var tellPeer = currentConv.ToTellPeer();
        var staticGroup =
            currentConv.Key.Kind == ConversationKind.Static
            && snapshot.Statics is not null
            && snapshot.Statics.TryGetValue(currentConv.Key.StableKey, out var foundStatic)
                ? foundStatic
                : null;
        var font = (nint)ImGui.GetFont().Handle;
        var fontSize = ImGui.GetFontSize();
        if (font != bubbleFont || fontSize != bubbleFontSize)
        {
            bubbleFont = font;
            bubbleFontSize = fontSize;
            sessionState.BubbleMeasurements.Clear();
        }

        var animations = sessionState.TimelineAnimations;
        var typingVisual = animations.TypingVisual;

        foreach (var message in view.Messages)
        {
            var msgVisual = TimelineAnimations.BubblePopVisual.Full;
            var hasMsgAnim = !message.IsSystem && animations.TryGetMessageVisual(message.Id, scale, out msgVisual);
            var heightFactor = hasMsgAnim ? msgVisual.HeightFactor : 1f;
            var showTimeDivider = ChatVisuals.ShouldInsertTimeDivider(previousSentAt, message.SentAt);
            if (showTimeDivider)
            {
                var label = GetDisplayTimeDivider(ChatVisuals.FormatTimeDivider(message.SentAt), message.SentAt);
                totalHeight += SnapHeight(ChatVisuals.MeasureTimeDivider(label, scale).Height * heightFactor);
            }

            if (message.IsSystem)
            {
                if (prependAnchor == message.Id)
                    anchorY = totalHeight;

                var maxWidth = MathF.Max(80f * scale, availWidth - 44f * scale);
                totalHeight += SnapHeight(
                    ChatVisuals.MeasureSystemMessage(GetDisplayMessageBody(message), maxWidth, scale).Height
                );
                previousSentAt = message.SentAt;
                previousSpeaker = null;
                previousHadRejection = false;
                continue;
            }

            var author = message.Outgoing
                ? CurrentSession!.Player
                : tellPeer
                    ?? (
                        staticGroup is not null && message.Sender.ContentId != 0
                            ? staticGroup.Members.FirstOrDefault(member => member.ContentId == message.Sender.ContentId)
                                ?? message.Sender
                            : message.Sender
                    );
            var speaker = SenderGroupKey.From(message.Outgoing, author);
            var isGroupStart =
                previousSpeaker is null
                || !previousSpeaker.Value.Equals(speaker)
                || showTimeDivider
                || previousHadRejection;

            if (!showTimeDivider && isGroupStart)
                totalHeight += SnapHeight(6f * scale * heightFactor);

            var layout = ComputeMessageBubbleLayout(message, isGroupStart, translateState, availWidth, fontSize, scale);
            if (prependAnchor == message.Id)
                anchorY = totalHeight + layout.Header.NameOffset;

            totalHeight += SnapHeight(layout.TotalHeight * heightFactor);

            if (message.Rejection is { } rejection)
            {
                var maxWidth = MathF.Max(80f * scale, availWidth - 44f * scale);
                totalHeight += SnapHeight(
                    ChatVisuals.MeasureSystemBanner(Loc.Reason(rejection), maxWidth, scale).Height
                );
            }

            previousSentAt = message.SentAt;
            previousSpeaker = speaker;
            previousHadRejection = message.Rejection is not null;
        }

        if (replyState.Status == AiReplyStatus.Loading)
        {
            var maxCardWidth = MathF.Max(120f * scale, availWidth - 32f * scale);
            totalHeight += SnapHeight(ChatVisuals.MeasureReplyLoadingCardHeight(maxCardWidth, scale));
        }
        else if (replyState.Status == AiReplyStatus.Ready && replyState.Options.Count > 0)
        {
            var maxCardWidth = MathF.Max(120f * scale, availWidth - 32f * scale);
            totalHeight += SnapHeight(ChatVisuals.MeasureReplyCardHeight(maxCardWidth, replyState.Options, scale));
        }

        if (showTyping)
        {
            var typingGroupStart =
                previousSpeaker is null || !previousSpeaker.Value.Outgoing || previousHadRejection || hasReplyCard;
            if (typingGroupStart && view.Messages.Count > 0 && !hasReplyCard)
                totalHeight += SnapHeight(6f * scale * typingVisual.HeightFactor);

            totalHeight += SnapHeight(
                ComputeTypingBubbleLayout(typingGroupStart, fontSize, scale).TotalHeight * typingVisual.HeightFactor
            );
        }

        if (ShouldShowPhantomTyping())
            totalHeight += MeasurePhantomTypingHeight(fontSize, scale);

        totalHeight += SnapHeight(8f * scale);
        return totalHeight;
    }

    private unsafe string? DrawTimeline(
        SocialSnapshot snapshot,
        ConversationHistory view,
        ConversationDescriptor currentConv,
        float contentWidth,
        float timelineHeight,
        bool followLatest,
        bool prependScrollApplied,
        bool showTyping,
        AiReplySnapshot replyState,
        TranslationSnapshot translateState,
        bool canSend,
        float scale
    )
    {
        var hasReplyCard =
            replyState.Status == AiReplyStatus.Loading
            || (replyState.Status == AiReplyStatus.Ready && replyState.Options.Count > 0);

        ImGui.Dummy(new Vector2(0, SnapHeight(6f * scale)));
        var availWidth = MathF.Min(ImGui.GetContentRegionAvail().X, contentWidth);

        if (view.ReadFailed)
        {
            DrawTimelineBanner(Loc.Text("ReadHistoryFailed"), isAlert: true, availWidth, scale);
            var retrying = IsRetryingMigration(messages);
            DrawCenteredPillButton(
                Loc.Text("Retry"),
                "##retry-history",
                availWidth,
                scale,
                () =>
                {
                    if (messages.HasMigrationFailure(CurrentSession!.ContentId))
                        StartStoreMigrationRetry(messages, CurrentSession.ContentId);
                    else
                        view.Retry();
                },
                enabled: !retrying,
                loading: retrying
            );
        }
        else if (view.HasOlder)
        {
            DrawCenteredPillButton(
                view.IsLoading ? Loc.Text("LoadingEarlierMessages") : Loc.Text("LoadEarlierMessages"),
                "##load-older",
                availWidth,
                scale,
                view.LoadPage,
                enabled: !view.IsLoading,
                loading: view.IsLoading
            );
        }
        else if (
            view.Messages.Count == 0
            && !showTyping
            && !hasReplyCard
            && (!view.IsLoading || view.ShowLoadingPlaceholder)
        )
        {
            var label = view.IsLoading ? Loc.Text("LoadingHistory") : Loc.Text("NoMessages");
            var placeholderFontSize = ImGui.GetFontSize();
            var textSize = ChatVisuals.CalcTextSize(label, placeholderFontSize);
            var origin = ImGui.GetCursorScreenPos();
            ChatVisuals.AddText(
                ImGui.GetWindowDrawList(),
                origin + new Vector2((availWidth - textSize.X) * 0.5f, 12f * scale),
                placeholderFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                label
            );
            ImGui.Dummy(new Vector2(availWidth, SnapHeight(textSize.Y + 24f * scale)));
        }

        var state = sessionState;
        var previousFirstY = state.FirstMessageY;
        var first = true;
        long? previousSentAt = null;
        SenderGroupKey? previousSpeaker = null;
        var previousHadRejection = false;
        var tellPeer = currentConv.ToTellPeer();
        var staticGroup =
            currentConv.Key.Kind == ConversationKind.Static
            && snapshot.Statics is not null
            && snapshot.Statics.TryGetValue(currentConv.Key.StableKey, out var foundStatic)
                ? foundStatic
                : null;
        var font = (nint)ImGui.GetFont().Handle;
        var fontSize = ImGui.GetFontSize();
        if (font != bubbleFont || fontSize != bubbleFontSize)
        {
            bubbleFont = font;
            bubbleFontSize = fontSize;
            state.BubbleMeasurements.Clear();
        }

        var animations = state.TimelineAnimations;
        var typingVisual = animations.TypingVisual;

        foreach (var message in view.Messages)
        {
            var msgVisual = TimelineAnimations.BubblePopVisual.Full;
            var hasMsgAnim = !message.IsSystem && animations.TryGetMessageVisual(message.Id, scale, out msgVisual);
            var heightFactor = hasMsgAnim ? msgVisual.HeightFactor : 1f;
            var showTimeDivider = ChatVisuals.ShouldInsertTimeDivider(previousSentAt, message.SentAt);
            if (showTimeDivider)
            {
                var label = GetDisplayTimeDivider(ChatVisuals.FormatTimeDivider(message.SentAt), message.SentAt);
                var divider = ChatVisuals.MeasureTimeDivider(label, scale);
                var origin = ImGui.GetCursorScreenPos();
                if (
                    (!hasMsgAnim || msgVisual.IsVisible)
                    && ImGui.IsRectVisible(origin, origin + new Vector2(availWidth, divider.Height))
                )
                {
                    var draw = ImGui.GetWindowDrawList();
                    var vtxStart = draw.VtxBuffer.Size;
                    ChatVisuals.DrawTimeDivider(draw, origin, availWidth, label, scale, divider);
                    if (hasMsgAnim && msgVisual.NeedsTransform)
                    {
                        ChatVisuals.TransformDrawVertices(
                            draw,
                            vtxStart,
                            origin,
                            new Vector2(0f, msgVisual.SlideY),
                            1f,
                            msgVisual.Alpha
                        );
                    }
                }

                ImGui.Dummy(new Vector2(availWidth, SnapHeight(divider.Height * heightFactor)));
            }

            if (message.IsSystem)
            {
                var sysY = ImGui.GetCursorPosY();
                if (first)
                {
                    state.FirstMessageY = sysY;
                    first = false;
                }

                if (!prependScrollApplied && view.PrependAnchor == message.Id)
                    ImGui.SetScrollY(MathF.Max(0f, ImGui.GetScrollY() + sysY - previousFirstY));

                DrawSystemMessageRow(message, availWidth, scale);
                previousSentAt = message.SentAt;
                previousSpeaker = null;
                previousHadRejection = false;
                continue;
            }

            var author = message.Outgoing
                ? state.Session!.Player
                : tellPeer
                    ?? (
                        staticGroup is not null && message.Sender.ContentId != 0
                            ? staticGroup.Members.FirstOrDefault(member => member.ContentId == message.Sender.ContentId)
                                ?? message.Sender
                            : message.Sender
                    );
            var speaker = SenderGroupKey.From(message.Outgoing, author);
            var isGroupStart =
                previousSpeaker is null
                || !previousSpeaker.Value.Equals(speaker)
                || showTimeDivider
                || previousHadRejection;

            if (!showTimeDivider && isGroupStart)
                ImGui.Dummy(new Vector2(availWidth, SnapHeight(6f * scale * heightFactor)));

            var layout = ComputeMessageBubbleLayout(message, isGroupStart, translateState, availWidth, fontSize, scale);
            var y = ImGui.GetCursorPosY() + layout.Header.NameOffset;
            if (first)
            {
                state.FirstMessageY = y;
                first = false;
            }

            if (!prependScrollApplied && view.PrependAnchor == message.Id)
                ImGui.SetScrollY(MathF.Max(0f, ImGui.GetScrollY() + y - previousFirstY));

            DrawMessageBubble(
                snapshot,
                message,
                author,
                currentConv.Key.IsGroup,
                isGroupStart,
                layout,
                availWidth,
                fontSize,
                scale,
                hasMsgAnim ? msgVisual : null
            );

            if (message.Rejection is { } rejection)
                DrawTimelineBanner(Loc.Reason(rejection), isAlert: true, availWidth, scale);

            previousSentAt = message.SentAt;
            previousSpeaker = speaker;
            previousHadRejection = message.Rejection is not null;
        }

        string? selectedReplyOption = null;
        if (replyState.Status == AiReplyStatus.Loading)
        {
            var maxCardWidth = MathF.Max(120f * scale, availWidth - 32f * scale);
            var loadingHeight = ChatVisuals.DrawReplyLoadingCard(
                ImGui.GetWindowDrawList(),
                ImGui.GetCursorScreenPos(),
                availWidth,
                maxCardWidth,
                (float)ImGui.GetTime(),
                scale
            );
            ImGui.Dummy(new Vector2(availWidth, SnapHeight(loadingHeight)));
        }
        else if (replyState.Status == AiReplyStatus.Ready && replyState.Options.Count > 0)
        {
            var maxCardWidth = MathF.Max(120f * scale, availWidth - 32f * scale);
            var clickedIndex = ChatVisuals.DrawReplyCard(
                ImGui.GetWindowDrawList(),
                ImGui.GetCursorScreenPos(),
                availWidth,
                maxCardWidth,
                replyState.Options,
                canSend,
                scale,
                out var cardHeight
            );
            if (clickedIndex >= 0 && clickedIndex < replyState.Options.Count)
                selectedReplyOption = replyState.Options[clickedIndex].Text;

            ImGui.Dummy(new Vector2(availWidth, SnapHeight(cardHeight)));
        }

        if (showTyping)
        {
            var typingGroupStart =
                previousSpeaker is null || !previousSpeaker.Value.Outgoing || previousHadRejection || hasReplyCard;
            if (typingGroupStart && view.Messages.Count > 0 && !hasReplyCard)
                ImGui.Dummy(new Vector2(availWidth, SnapHeight(6f * scale * typingVisual.HeightFactor)));

            DrawTypingBubbleRow(state.Session!.Player, typingGroupStart, availWidth, scale, typingVisual);
        }

        if (ShouldShowPhantomTyping())
            DrawPhantomTypingRow(availWidth, fontSize, scale);

        ImGui.Dummy(new Vector2(0, SnapHeight(8f * scale)));
        var userScrolledUp = ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows) && ImGui.GetIO().MouseWheel > 0f;
        if (followLatest && !userScrolledUp && (view.Messages.Count > 0 || showTyping || hasReplyCard))
        {
            var expectedBottom = MathF.Max(0f, ImGui.GetCursorPosY() - timelineHeight);
            if (ImGui.GetScrollY() < expectedBottom - 0.5f)
                ImGui.SetScrollHereY(1f);
        }

        var currentScrollY = ImGui.GetScrollY();
        var interactionBlocked =
            playingIntro
            || collapseTransitionActive
            || settingsOpen
            || IsStaticModalOpen
            || (ImGui.IsMouseDown(ImGuiMouseButton.Left) && ImGui.IsAnyItemActive());
        if (
            ShouldAutoLoadOlder(
                view.HasOlder,
                view.IsLoading,
                view.ReadFailed,
                view.Messages.Count,
                followLatest,
                hasPrependAnchor: view.PrependAnchor is not null,
                sameConversation: state.LastTimelineConv == currentConv.Key,
                interactionBlocked,
                currentScrollY,
                timelineHeight,
                scale
            )
        )
        {
            view.LoadPage();
        }

        state.LastTimelineConv = currentConv.Key;
        state.LastTimelineScrollY = currentScrollY;
        state.WasTimelineAtBottom =
            (!userScrolledUp && followLatest) || currentScrollY >= ImGui.GetScrollMaxY() - 2f * scale;
        view.ClearScrollRequests();

        using var msgMenu = ChatVisuals.BeginContextMenu("##message-context-menu", scale);
        if (msgMenu.IsOpen && state.ContextMessage is { } menuMessage)
        {
            var cachedTranslation =
                !menuMessage.IsSystem && state.Session is not null
                    ? chatTranslation.GetTranslation(state.Session.ContentId, menuMessage)
                    : null;
            var traditionalProvider = GetConfiguredTraditionalProvider(config.TraditionalTranslationEngine);
            var showTraditionalTranslate = !menuMessage.IsSystem && traditionalProvider is not null;
            var showAiTranslate = !menuMessage.IsSystem && aiReply.IsConfigured && config.EnableAiTranslation;
            var isTranslating = translateState.Status == TranslationStatus.Loading;
            var copyLabel = Loc.Text("CopyText");
            var copyDetailsLabel = menuMessage.Detail is { Length: > 0 } ? Loc.Text("CopyDetails") : null;
            var copyTransLabel = cachedTranslation is { Length: > 0 } ? Loc.Text("CopyTranslation") : null;
            var traditionalTranslateLabel = showTraditionalTranslate
                ? (
                    isTranslating
                        ? Loc.Text("Translating")
                        : Loc.Format("TranslateWithEngine", GetTraditionalEngineDisplayName(traditionalProvider!.Value))
                )
                : null;
            var aiTranslateLabel = showAiTranslate
                ? (isTranslating ? Loc.Text("Translating") : Loc.Text("TranslateWithAi"))
                : null;
            var deleteLabel = menuMessage.Id > 0 ? Loc.Text("DeleteMessage") : null;

            var menuWidth = MeasureMenuLabelWidth(140f * scale, copyLabel, scale, hasIcon: true);
            if (copyDetailsLabel is not null)
                menuWidth = MeasureMenuLabelWidth(menuWidth, copyDetailsLabel, scale, hasIcon: true);
            if (copyTransLabel is not null)
                menuWidth = MeasureMenuLabelWidth(menuWidth, copyTransLabel, scale, hasIcon: true);
            if (traditionalTranslateLabel is not null)
                menuWidth = MeasureMenuLabelWidth(menuWidth, traditionalTranslateLabel, scale, hasIcon: true);
            if (aiTranslateLabel is not null)
                menuWidth = MeasureMenuLabelWidth(menuWidth, aiTranslateLabel, scale, hasIcon: true);
            if (deleteLabel is not null)
                menuWidth = MeasureMenuLabelWidth(menuWidth, deleteLabel, scale, hasIcon: true);

            if (ChatVisuals.ContextMenuItem("##ctx-copy-text", copyLabel, menuWidth, scale, icon: ContextMenuIcon.Copy))
                ImGui.SetClipboardText(menuMessage.Body);

            if (
                copyDetailsLabel is not null
                && menuMessage.Detail is { Length: > 0 } copyDetail
                && ChatVisuals.ContextMenuItem(
                    "##ctx-copy-details",
                    copyDetailsLabel,
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.CopyDetails
                )
            )
            {
                ImGui.SetClipboardText(copyDetail);
            }

            if (
                copyTransLabel is not null
                && cachedTranslation is not null
                && ChatVisuals.ContextMenuItem(
                    "##ctx-copy-translation",
                    copyTransLabel,
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.CopyTranslation
                )
            )
            {
                ImGui.SetClipboardText(cachedTranslation);
            }

            if (
                traditionalTranslateLabel is not null
                && traditionalProvider is { } traditionalKind
                && ChatVisuals.ContextMenuItem(
                    "##ctx-translate-traditional",
                    traditionalTranslateLabel,
                    menuWidth,
                    scale,
                    enabled: !isTranslating,
                    icon: ContextMenuIcon.Translate
                )
            )
            {
                chatTranslation.TryTranslateMessages(
                    state.Session!,
                    currentConv,
                    snapshot.FormatChannelTag(currentConv),
                    view.Messages,
                    menuMessage.Id,
                    traditionalKind
                );
            }

            if (
                aiTranslateLabel is not null
                && ChatVisuals.ContextMenuItem(
                    "##ctx-translate-ai",
                    aiTranslateLabel,
                    menuWidth,
                    scale,
                    enabled: !isTranslating,
                    icon: ContextMenuIcon.AiTranslate
                )
            )
            {
                chatTranslation.TryTranslateMessages(
                    state.Session!,
                    currentConv,
                    snapshot.FormatChannelTag(currentConv),
                    view.Messages,
                    menuMessage.Id,
                    TranslationProviderKind.Ai
                );
            }

            if (
                deleteLabel is not null
                && ChatVisuals.ContextMenuItem(
                    "##ctx-delete-message",
                    deleteLabel,
                    menuWidth,
                    scale,
                    danger: true,
                    icon: ContextMenuIcon.Delete
                )
            )
            {
                OpenDeleteMessageModal(currentConv.Key, menuMessage);
            }
        }

        DrawPlayerContextMenuPopup("##timeline-player-menu", state.ContextTimelinePlayer, scale);

        return selectedReplyOption;
    }

    private static TranslationProviderKind? GetConfiguredTraditionalProvider(string engine) =>
        engine switch
        {
            Configuration.TraditionalEngineGoogle => TranslationProviderKind.Google,
            Configuration.TraditionalEngineBing => TranslationProviderKind.Bing,
            Configuration.TraditionalEngineDeepL => TranslationProviderKind.DeepL,
            _ => null,
        };

    private static string GetTraditionalEngineDisplayName(TranslationProviderKind kind) =>
        kind switch
        {
            TranslationProviderKind.Google => "Google",
            TranslationProviderKind.Bing => "Bing",
            TranslationProviderKind.DeepL => "DeepL",
            _ => string.Empty,
        };

    private void OpenDeleteMessageModal(ConversationKey conversationKey, ChatMessage message)
    {
        if (CurrentSession is null || HasPendingStaticModalTask || message.Id <= 0)
            return;

        CommitActiveNote();
        CloseColorPicker();
        CloseSettings(immediate: true);
        ResetCompletionState();
        sessionState.ClearComposerFocus();
        var messageIds = sessionState.Conversation?.GetBubbleMessageIds(message.Id) ?? [message.Id];
        sessionState.ActiveModal = new DeleteMessageModal(conversationKey, message, messageIds);
    }

    private void DrawDeleteMessageModal(DeleteMessageModal modal, Vector2 winPos, Vector2 winSize, float scale)
    {
        if (
            DrawDangerConfirmModal(
                modal,
                Loc.Text("DeleteMessage"),
                Loc.Text("DeleteMessageConfirm"),
                modal.ActionFailed ? Loc.Text("DeleteMessageFailed") : null,
                Loc.Text("Delete"),
                Loc.Text("Deleting"),
                winPos,
                winSize,
                scale
            )
        )
        {
            modal.ActionFailed = false;
            var active = CurrentSession!;
            modal.DeleteTask = messages.DeleteMessagesAsync(active.ContentId, modal.Conversation, modal.MessageIds);
            ObserveStoreTask(modal.DeleteTask, "Failed to delete message.");
        }
    }

    private void CompleteDeleteMessage(
        SocialSnapshot snapshot,
        ConversationKey conversationKey,
        IReadOnlyList<long> messageIds,
        bool conversationPruned
    )
    {
        var state = sessionState;
        if (state.ContextMessage is { } contextMessage && messageIds.Contains(contextMessage.Id))
            state.ContextMessage = null;

        if (state.Selected?.Key == conversationKey)
        {
            state.Conversation?.RemoveMessages(messageIds);
            foreach (var messageId in messageIds)
                state.TimelineAnimations.RemoveMessage(messageId);
        }

        if (conversationPruned && conversationKey.IsTemporary && state.Session is { } active)
        {
            var social = directory as SocialDirectory;
            var isLive =
                snapshot.TempParty?.Key == conversationKey
                || snapshot.TempAlliance?.Key == conversationKey
                || social?.TempSessions.DeferredChat?.Key == conversationKey;
            if (!isLive)
            {
                CleanupTempConversationMetadata(active.ContentId, conversationKey, social);
                aiReply.Clear(conversationKey);
                chatTranslation.ClearTranslationState(conversationKey);
                state.Drafts.Remove(conversationKey);
            }
        }

        state.SummariesSync.MarkLocalMutation();
        Reorder(snapshot);
    }

    private static float MeasureCenteredPillButtonHeight(string label, float scale)
    {
        var fontSize = ImGui.GetFontSize() * 0.88f;
        var textSize = ChatVisuals.CalcTextSize(label, fontSize);
        return SnapHeight(textSize.Y + 20f * scale);
    }

    private static void DrawCenteredPillButton(
        string label,
        string id,
        float availWidth,
        float scale,
        Action onClick,
        bool enabled = true,
        bool loading = false
    )
    {
        var fontSize = ImGui.GetFontSize() * 0.88f;
        var textSize = ChatVisuals.CalcTextSize(label, fontSize);
        var spinnerRadius = MathF.Min(5f * scale, textSize.Y * 0.42f);
        var spinnerGap = 6f * scale;
        var spinnerExtra = loading ? spinnerRadius * 2f + spinnerGap : 0f;
        var btnSize = new Vector2(textSize.X + spinnerExtra + 22f * scale, textSize.Y + 10f * scale);
        var origin = ImGui.GetCursorScreenPos();
        var btnPos = new Vector2(origin.X + (availWidth - btnSize.X) * 0.5f, origin.Y + 4f * scale);

        var clicked = false;
        var hovered = false;
        var active = false;
        ImGui.SetCursorScreenPos(btnPos);
        using (ImRaii.Disabled(!enabled))
        {
            clicked = ImGui.InvisibleButton(id, btnSize);
            hovered = enabled && ImGui.IsItemHovered();
            active = enabled && ImGui.IsItemActive();
        }

        if (clicked && enabled)
            onClick();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var draw = ImGui.GetWindowDrawList();
        var vtxStart = draw.VtxBuffer.Size;
        var fill =
            !enabled ? ChatVisuals.ListBg
            : active ? ChatVisuals.ModalButtonActive
            : hovered ? ChatVisuals.MenuHoverBg
            : ChatVisuals.ModalButtonBg;
        var border =
            !enabled ? ChatVisuals.ModalDivider
            : hovered || active ? ChatVisuals.ModalButtonHoverBorder
            : ChatVisuals.ModalButtonBorder;
        var fg = ChatVisuals.Color(enabled ? ChatVisuals.Ink : ChatVisuals.Muted);
        draw.AddRectFilled(btnPos, btnPos + btnSize, ChatVisuals.Color(fill), btnSize.Y * 0.5f);
        draw.AddRect(
            btnPos,
            btnPos + btnSize,
            ChatVisuals.Color(border),
            btnSize.Y * 0.5f,
            ImDrawFlags.None,
            MathF.Max(1f, scale)
        );

        var contentStartX = btnPos.X + (btnSize.X - (spinnerExtra + textSize.X)) * 0.5f;
        var centerY = btnPos.Y + btnSize.Y * 0.5f;
        if (loading)
        {
            ChatVisuals.DrawMiniSpinner(
                draw,
                new Vector2(contentStartX + spinnerRadius, centerY),
                spinnerRadius,
                fg,
                (float)ImGui.GetTime(),
                MathF.Max(1.4f, 1.6f * scale)
            );
            contentStartX += spinnerExtra;
        }

        ChatVisuals.AddText(draw, new Vector2(contentStartX, centerY - textSize.Y * 0.5f), fontSize, fg, label);
        ChatVisuals.ApplyPressScale(
            draw,
            vtxStart,
            btnPos + btnSize * 0.5f,
            ChatVisuals.UpdatePressScale(id, enabled, active)
        );

        ImGui.SetCursorScreenPos(origin);
        ImGui.Dummy(new Vector2(availWidth, SnapHeight(btnSize.Y + 10f * scale)));
    }

    private void DrawSystemMessageRow(ChatMessage message, float availWidth, float scale)
    {
        var displayBody = GetDisplayMessageBody(message);
        var maxWidth = MathF.Max(80f * scale, availWidth - 44f * scale);
        var layout = ChatVisuals.MeasureSystemMessage(displayBody, maxWidth, scale);
        var origin = ImGui.GetCursorScreenPos();
        if (ImGui.IsRectVisible(origin, origin + new Vector2(availWidth, layout.Height)))
        {
            ChatVisuals.DrawSystemMessage(
                ImGui.GetWindowDrawList(),
                origin,
                availWidth,
                displayBody,
                scale,
                layout,
                out var pillPos,
                out var pillSize
            );
            if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(pillPos, pillPos + pillSize))
            {
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                {
                    sessionState.ContextMessage = message;
                    ImGui.OpenPopup("##message-context-menu");
                }
                else if (!ImGui.IsPopupOpen("##message-context-menu"))
                {
                    if (!string.IsNullOrWhiteSpace(message.Detail))
                    {
                        using var tooltip = ChatVisuals.BeginTooltip();
                        var wrapped = ChatVisuals.WrapText(
                            message.Detail,
                            ImGui.GetFont(),
                            ImGui.GetFontSize(),
                            360f * scale
                        );
                        ImGui.TextUnformatted(wrapped);
                        ImGui.Separator();
                        ImGui.TextDisabled(ChatVisuals.FormatFullTime(message.SentAt));
                    }
                    else
                    {
                        ChatVisuals.SetTooltip(ChatVisuals.FormatFullTime(message.SentAt));
                    }
                }
            }
        }

        ImGui.Dummy(new Vector2(availWidth, SnapHeight(layout.Height)));
    }

    private static void DrawTimelineBanner(string text, bool isAlert, float availWidth, float scale)
    {
        var maxWidth = MathF.Max(80f * scale, availWidth - 44f * scale);
        var layout = ChatVisuals.MeasureSystemBanner(text, maxWidth, scale);
        var origin = ImGui.GetCursorScreenPos();
        if (ImGui.IsRectVisible(origin, origin + new Vector2(availWidth, layout.Height)))
            ChatVisuals.DrawSystemBanner(ImGui.GetWindowDrawList(), origin, availWidth, text, isAlert, scale, layout);

        ImGui.Dummy(new Vector2(availWidth, SnapHeight(layout.Height)));
    }

    private BubbleHeader ComputeBubbleHeader(bool outgoing, bool isGroupStart, float fontSize, float scale)
    {
        var sideMargin = 16f * scale;
        var nameFontSize = fontSize * 0.88f;
        var nameTopInset = MathF.Round(nameFontSize * 0.14f);
        var groupNameOffset = nameFontSize - nameTopInset + 4f * scale;
        var singleLineBubbleHeight = fontSize + 14f * scale;
        var avatarSize = groupNameOffset + singleLineBubbleHeight;
        var showAvatarSlot = !outgoing || config.ShowSelfAvatar;
        var avatarOffset = showAvatarSlot ? avatarSize + 11f * scale : 0f;
        var showName = isGroupStart && showAvatarSlot;
        var nameOffset = showName ? groupNameOffset : 0f;
        return new BubbleHeader(
            sideMargin,
            nameFontSize,
            nameTopInset,
            avatarSize,
            avatarOffset,
            showName,
            nameOffset,
            singleLineBubbleHeight
        );
    }

    private MessageBubbleLayout ComputeMessageBubbleLayout(
        ChatMessage message,
        bool isGroupStart,
        TranslationSnapshot translateState,
        float availWidth,
        float fontSize,
        float scale
    )
    {
        var header = ComputeBubbleHeader(message.Outgoing, isGroupStart, fontSize, scale);
        var padding = new Vector2(11f, 7f) * scale;
        var innerWidth = MathF.Max(80f * scale, availWidth - header.SideMargin * 2f);
        var maxBody = MathF.Max(
            36f * scale,
            MathF.Min(420f * scale, innerWidth * 0.78f - header.AvatarOffset - padding.X * 2f)
        );
        var measurements = sessionState.BubbleMeasurements;
        var cachedTranslation = chatTranslation.GetTranslation(CurrentSession!.ContentId, message);
        var translationPending =
            translateState.Status == TranslationStatus.Loading && translateState.AnchorMessageId == message.Id;
        var displayBody = GetDisplayMessageBody(message);
        var footerText = translationPending ? Loc.Text("Translating") : cachedTranslation;
        if (
            !measurements.TryGetValue(message.Id, out var measured)
            || measured.WrapWidth != maxBody
            || measured.Body != displayBody
            || measured.Footer != footerText
        )
        {
            var bodyMeasured = ChatVisuals.CalcTextSize(displayBody, fontSize, maxBody);
            var footerMeasured = string.IsNullOrEmpty(footerText)
                ? Vector2.Zero
                : ChatVisuals.CalcTextSize(footerText, ChatVisuals.TranslationFontSize(fontSize), maxBody);
            measured = (displayBody, footerText, maxBody, bodyMeasured, footerMeasured);
            measurements[message.Id] = measured;
        }

        var textSize = measured.TextSize;
        var hasFooter = !string.IsNullOrEmpty(footerText);
        var bubbleContentWidth = hasFooter ? MathF.Max(textSize.X, measured.FooterSize.X) : textSize.X;
        var bubbleContentHeight = hasFooter
            ? textSize.Y
                + ChatVisuals.TranslationDividerGap(scale) * 2f
                + ChatVisuals.TranslationDividerThickness(scale)
                + measured.FooterSize.Y
            : textSize.Y;
        var bubbleSize = new Vector2(
            MathF.Min(maxBody, bubbleContentWidth) + padding.X * 2f,
            bubbleContentHeight + padding.Y * 2f
        );
        var totalHeight = header.TotalRowHeight(bubbleSize.Y, scale);
        return new MessageBubbleLayout(
            header,
            padding,
            innerWidth,
            maxBody,
            textSize,
            footerText,
            translationPending,
            bubbleSize,
            totalHeight
        );
    }

    private void DrawMessageBubble(
        SocialSnapshot snapshot,
        ChatMessage message,
        PlayerIdentity author,
        bool isGroup,
        bool isGroupStart,
        MessageBubbleLayout layout,
        float availWidth,
        float fontSize,
        float scale,
        TimelineAnimations.BubblePopVisual? popVisual = null
    )
    {
        var origin = ImGui.GetCursorScreenPos();
        var header = layout.Header;
        var bubbleTop = origin.Y + header.NameOffset;
        var heightFactor = popVisual is { } pv ? pv.HeightFactor : 1f;
        var allocatedHeight = SnapHeight(layout.TotalHeight * heightFactor);

        if (
            popVisual is not { IsVisible: false }
            && ImGui.IsRectVisible(origin, origin + new Vector2(availWidth, layout.TotalHeight))
        )
        {
            var draw = ImGui.GetWindowDrawList();
            var animate = popVisual is { NeedsTransform: true };
            var anim = popVisual ?? TimelineAnimations.BubblePopVisual.Full;
            var slideOffset = animate ? new Vector2(0f, anim.SlideY) : Vector2.Zero;
            var bubbleX = message.Outgoing
                ? origin.X + availWidth - header.SideMargin - header.AvatarOffset - layout.BubbleSize.X
                : origin.X + header.SideMargin + header.AvatarOffset;
            var horrorOffset = GetBubbleHorrorStyle(message.Id, scale, out var hasBloodShadow);
            var bubblePos = new Vector2(bubbleX, bubbleTop) + horrorOffset;

            if (header.ShowName)
            {
                var avatarX = message.Outgoing
                    ? origin.X + availWidth - header.SideMargin - header.AvatarSize
                    : origin.X + header.SideMargin;
                var avatarPos = new Vector2(avatarX, origin.Y);
                var avatarVtxStart = draw.VtxBuffer.Size;
                ChatVisuals.Avatar(draw, avatars, author, avatarPos, header.AvatarSize);
                if (animate)
                {
                    ChatVisuals.TransformDrawVertices(
                        draw,
                        avatarVtxStart,
                        avatarPos + new Vector2(header.AvatarSize * 0.5f),
                        slideOffset,
                        anim.AvatarScale,
                        anim.Alpha
                    );
                }

                var displayName = message.Outgoing ? Loc.Text("You") : author.Name;
                var nameText = ChatVisuals.TruncateSingleLine(
                    displayName,
                    header.NameFontSize,
                    MathF.Max(40f * scale, layout.InnerWidth - header.AvatarOffset)
                );
                var nameTextSize = ChatVisuals.CalcTextSize(nameText, header.NameFontSize);
                var nameX = message.Outgoing
                    ? origin.X + availWidth - header.SideMargin - header.AvatarOffset - nameTextSize.X
                    : bubbleX;
                var nameColor =
                    !message.Outgoing && isGroup ? GetGroupSpeakerNameColor(snapshot, author) : ChatVisuals.Ink;
                var namePos = new Vector2(nameX, origin.Y - header.NameTopInset);
                var nameVtxStart = draw.VtxBuffer.Size;
                ChatVisuals.AddText(draw, namePos, header.NameFontSize, ChatVisuals.Color(nameColor), nameText);
                if (animate)
                    ChatVisuals.TransformDrawVertices(draw, nameVtxStart, namePos, slideOffset, 1f, anim.Alpha);

                var avatarHitMin = avatarPos + slideOffset;
                var avatarHitMax = avatarHitMin + new Vector2(header.AvatarSize);
                var nameHitMin = namePos + slideOffset;
                var nameHitMax =
                    nameHitMin
                    + new Vector2(
                        MathF.Max(1f, nameTextSize.X),
                        MathF.Max(1f, MathF.Max(nameTextSize.Y, header.NameFontSize))
                    );
                if (
                    ImGui.IsWindowHovered()
                    && (
                        ImGui.IsMouseHoveringRect(avatarHitMin, avatarHitMax)
                        || ImGui.IsMouseHoveringRect(nameHitMin, nameHitMax)
                    )
                    && ImGui.IsMouseClicked(ImGuiMouseButton.Right)
                )
                {
                    var isSelf = message.Outgoing;
                    var resolvedFriend = isSelf ? null : ResolvePlayerFriend(snapshot, author);
                    var effectivePlayer = resolvedFriend ?? author;
                    var showOpenChat = !isSelf && resolvedFriend is not null && isGroup;
                    var showViewProfile = !isSelf && resolvedFriend is not null;
                    var menuIntegrations = CapturePlayerMenuIntegrations(
                        effectivePlayer,
                        isFriend: resolvedFriend is not null,
                        allowTravel: !isSelf
                    );
                    if (showOpenChat || showViewProfile || menuIntegrations.HasAny)
                    {
                        sessionState.ContextTimelinePlayer = new PlayerContextMenuState(
                            resolvedFriend,
                            showOpenChat,
                            showViewProfile,
                            menuIntegrations
                        );
                        ImGui.OpenPopup("##timeline-player-menu");
                    }
                }
            }

            var bubbleVtxStart = draw.VtxBuffer.Size;
            if (hasBloodShadow)
                DrawBubbleHorrorBacking(draw, bubblePos, layout.BubbleSize, scale);

            ChatVisuals.DrawBubble(
                draw,
                bubblePos,
                layout.BubbleSize,
                message.Outgoing ? ChatVisuals.OutgoingBubble : ChatVisuals.IncomingBubble,
                GetDisplayMessageBody(message),
                fontSize,
                layout.Padding,
                layout.MaxBody,
                message.Outgoing,
                isGroupStart,
                scale,
                layout.TextSize,
                layout.FooterText,
                layout.TranslationPending
            );
            if (animate)
            {
                var anchorX = message.Outgoing ? bubblePos.X + layout.BubbleSize.X : bubblePos.X;
                var anchorY = bubblePos.Y + MathF.Min(18f * scale, layout.BubbleSize.Y * 0.5f);
                ChatVisuals.TransformDrawVertices(
                    draw,
                    bubbleVtxStart,
                    new Vector2(anchorX, anchorY),
                    slideOffset,
                    anim.BubbleScale,
                    anim.Alpha
                );
            }

            if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(bubblePos, bubblePos + layout.BubbleSize))
            {
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                {
                    sessionState.ContextMessage = message;
                    ImGui.OpenPopup("##message-context-menu");
                }
                else if (!ImGui.IsPopupOpen("##message-context-menu"))
                {
                    ChatVisuals.SetTooltip(ChatVisuals.FormatFullTime(message.SentAt));
                }
            }
        }

        ImGui.Dummy(new Vector2(availWidth, allocatedHeight));
    }

    private TypingBubbleLayout ComputeTypingBubbleLayout(bool isGroupStart, float fontSize, float scale)
    {
        var header = ComputeBubbleHeader(outgoing: true, isGroupStart, fontSize, scale);
        var bubbleSize = new Vector2(62f * scale, header.SingleLineBubbleHeight);
        return new TypingBubbleLayout(header, bubbleSize, header.TotalRowHeight(bubbleSize.Y, scale));
    }

    private void DrawTypingBubbleRow(
        PlayerIdentity self,
        bool isGroupStart,
        float availWidth,
        float scale,
        TimelineAnimations.BubblePopVisual typingVisual
    )
    {
        var origin = ImGui.GetCursorScreenPos();
        var layout = ComputeTypingBubbleLayout(isGroupStart, ImGui.GetFontSize(), scale);
        var header = layout.Header;
        var bubbleTop = origin.Y + header.NameOffset;
        var allocatedHeight = SnapHeight(layout.TotalHeight * typingVisual.HeightFactor);

        if (typingVisual.IsVisible && ImGui.IsRectVisible(origin, origin + new Vector2(availWidth, layout.TotalHeight)))
        {
            var draw = ImGui.GetWindowDrawList();
            var animate = typingVisual.NeedsTransform;
            var slideOffset = animate ? new Vector2(0f, typingVisual.SlideY) : Vector2.Zero;
            if (header.ShowName)
            {
                var avatarX = origin.X + availWidth - header.SideMargin - header.AvatarSize;
                var avatarPos = new Vector2(avatarX, origin.Y);
                var avatarVtxStart = draw.VtxBuffer.Size;
                ChatVisuals.Avatar(draw, avatars, self, avatarPos, header.AvatarSize);
                if (animate)
                {
                    ChatVisuals.TransformDrawVertices(
                        draw,
                        avatarVtxStart,
                        avatarPos + new Vector2(header.AvatarSize * 0.5f),
                        slideOffset,
                        typingVisual.AvatarScale,
                        typingVisual.Alpha
                    );
                }

                var nameX =
                    origin.X
                    + availWidth
                    - header.SideMargin
                    - header.AvatarOffset
                    - ChatVisuals.CalcTextSize(Loc.Text("You"), header.NameFontSize).X;
                var namePos = new Vector2(nameX, origin.Y - header.NameTopInset);
                var nameVtxStart = draw.VtxBuffer.Size;
                ChatVisuals.AddText(
                    draw,
                    namePos,
                    header.NameFontSize,
                    ChatVisuals.Color(ChatVisuals.Ink),
                    Loc.Text("You")
                );
                if (animate)
                    ChatVisuals.TransformDrawVertices(draw, nameVtxStart, namePos, slideOffset, 1f, typingVisual.Alpha);
            }

            var bubbleX = origin.X + availWidth - header.SideMargin - header.AvatarOffset - layout.BubbleSize.X;
            var bubblePos = new Vector2(bubbleX, bubbleTop);
            var bubbleVtxStart = draw.VtxBuffer.Size;
            ChatVisuals.DrawTypingBubble(
                draw,
                bubblePos,
                layout.BubbleSize,
                (float)ImGui.GetTime(),
                isGroupStart,
                scale
            );
            if (animate)
            {
                var anchor = new Vector2(bubblePos.X + layout.BubbleSize.X, bubblePos.Y + layout.BubbleSize.Y * 0.5f);
                ChatVisuals.TransformDrawVertices(
                    draw,
                    bubbleVtxStart,
                    anchor,
                    slideOffset,
                    typingVisual.BubbleScale,
                    typingVisual.Alpha
                );
            }
        }

        ImGui.Dummy(new Vector2(availWidth, allocatedHeight));
    }

    private readonly record struct BubbleHeader(
        float SideMargin,
        float NameFontSize,
        float NameTopInset,
        float AvatarSize,
        float AvatarOffset,
        bool ShowName,
        float NameOffset,
        float SingleLineBubbleHeight
    )
    {
        public float TotalRowHeight(float bubbleHeight, float scale) =>
            (ShowName ? MathF.Max(AvatarSize, NameOffset + bubbleHeight) : NameOffset + bubbleHeight) + 4f * scale;
    }

    private readonly record struct MessageBubbleLayout(
        BubbleHeader Header,
        Vector2 Padding,
        float InnerWidth,
        float MaxBody,
        Vector2 TextSize,
        string? FooterText,
        bool TranslationPending,
        Vector2 BubbleSize,
        float TotalHeight
    );

    private readonly record struct TypingBubbleLayout(BubbleHeader Header, Vector2 BubbleSize, float TotalHeight);

    private readonly record struct SenderGroupKey(bool Outgoing, ulong ContentId, uint WorldId, string Name)
    {
        public static SenderGroupKey From(bool outgoing, PlayerIdentity author) =>
            outgoing ? new SenderGroupKey(true, 0, 0, string.Empty)
            : author.ContentId != 0 ? new SenderGroupKey(false, author.ContentId, 0, string.Empty)
            : new SenderGroupKey(false, 0, author.WorldId, author.Name.Trim().ToLowerInvariant());
    }
}
