using System.Globalization;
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

        var font = (nint)ImGui.GetFont().Handle;
        var fontSize = ImGui.GetFontSize();
        if (font != bubbleFont || fontSize != bubbleFontSize)
        {
            bubbleFont = font;
            bubbleFontSize = fontSize;
            sessionState.BubbleMeasurements.Clear();
            sessionState.TimelineLayout = null;
        }

        var layoutCache = EnsureTimelineLayout(
            snapshot,
            view,
            currentConv,
            availWidth,
            font,
            fontSize,
            scale,
            translateState
        );
        var animations = sessionState.TimelineAnimations;
        var typingVisual = animations.TypingVisual;
        var hasAnimatedMessages = animations.HasActiveMessageAnimations;
        if (hasAnimatedMessages)
        {
            UpdateAnimatedTimelineOffsets(layoutCache, animations, scale);
            totalHeight += layoutCache.AnimTotalHeight;
        }
        else
        {
            totalHeight += layoutCache.BaseTotalHeight;
        }

        if (
            prependAnchor is { } targetAnchorId
            && layoutCache.IndexByMessageId.TryGetValue(targetAnchorId, out var anchorIndex)
        )
        {
            var anchorOffset = hasAnimatedMessages
                ? layoutCache.AnimAnchorY[anchorIndex]
                : layoutCache.Items[anchorIndex].BaseAnchorY;
            anchorY =
                totalHeight
                - (hasAnimatedMessages ? layoutCache.AnimTotalHeight : layoutCache.BaseTotalHeight)
                + anchorOffset;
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
                layoutCache.LastSpeaker is null
                || !layoutCache.LastSpeaker.Value.Outgoing
                || layoutCache.LastHadRejection
                || hasReplyCard;
            if (typingGroupStart && layoutCache.Items.Length > 0 && !hasReplyCard)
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
        var font = (nint)ImGui.GetFont().Handle;
        var fontSize = ImGui.GetFontSize();
        if (font != bubbleFont || fontSize != bubbleFontSize)
        {
            bubbleFont = font;
            bubbleFontSize = fontSize;
            state.BubbleMeasurements.Clear();
            state.TimelineLayout = null;
        }

        var layoutCache = EnsureTimelineLayout(
            snapshot,
            view,
            currentConv,
            availWidth,
            font,
            fontSize,
            scale,
            translateState
        );
        var items = layoutCache.Items;
        var animations = state.TimelineAnimations;
        var typingVisual = animations.TypingVisual;
        var hasAnimatedMessages = animations.HasActiveMessageAnimations;
        if (hasAnimatedMessages)
            UpdateAnimatedTimelineOffsets(layoutCache, animations, scale);

        var totalMessagesHeight = hasAnimatedMessages ? layoutCache.AnimTotalHeight : layoutCache.BaseTotalHeight;
        var listOriginY = ImGui.GetCursorPosY();
        if (items.Length > 0)
        {
            state.FirstMessageY =
                listOriginY + (hasAnimatedMessages ? layoutCache.AnimAnchorY[0] : items[0].BaseAnchorY);
            if (
                !prependScrollApplied
                && view.PrependAnchor is { } prependAnchorId
                && layoutCache.IndexByMessageId.TryGetValue(prependAnchorId, out var anchorIndex)
            )
            {
                var anchorY =
                    listOriginY
                    + (hasAnimatedMessages ? layoutCache.AnimAnchorY[anchorIndex] : items[anchorIndex].BaseAnchorY);
                ImGui.SetScrollY(MathF.Max(0f, ImGui.GetScrollY() + anchorY - previousFirstY));
            }

            var overscan = 48f * scale;
            var currentScroll = ImGui.GetScrollY();
            var visibleMin = currentScroll - listOriginY - overscan;
            var visibleMax = currentScroll + timelineHeight - listOriginY + overscan;
            var (firstIdx, endIdx) = FindVisibleTimelineRange(layoutCache, hasAnimatedMessages, visibleMin, visibleMax);

            if (firstIdx >= endIdx)
            {
                if (totalMessagesHeight > 0f)
                    ImGui.Dummy(new Vector2(availWidth, totalMessagesHeight));
            }
            else
            {
                var topSpacer = hasAnimatedMessages ? layoutCache.AnimTopY[firstIdx] : items[firstIdx].BaseTopY;
                if (topSpacer > 0f)
                    ImGui.Dummy(new Vector2(availWidth, topSpacer));

                for (var i = firstIdx; i < endIdx; i++)
                {
                    ref readonly var item = ref items[i];
                    var message = item.Message;
                    var msgVisual = TimelineAnimations.BubblePopVisual.Full;
                    var hasMsgAnim =
                        hasAnimatedMessages
                        && !message.IsSystem
                        && animations.TryGetMessageVisual(message.Id, scale, out msgVisual);
                    var heightFactor = hasMsgAnim ? msgVisual.HeightFactor : 1f;

                    if (item.ShowTimeDivider && item.DividerLabel is { } dividerLabel)
                    {
                        var divider = item.DividerLayout;
                        var origin = ImGui.GetCursorScreenPos();
                        if (
                            (!hasMsgAnim || msgVisual.IsVisible)
                            && ImGui.IsRectVisible(origin, origin + new Vector2(availWidth, divider.Height))
                        )
                        {
                            var draw = ImGui.GetWindowDrawList();
                            var vtxStart = draw.VtxBuffer.Size;
                            ChatVisuals.DrawTimeDivider(draw, origin, availWidth, dividerLabel, scale, divider);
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
                        DrawSystemMessageRow(message, item.DisplayBody, item.SystemLayout, availWidth, scale);
                        continue;
                    }

                    if (!item.ShowTimeDivider && item.IsGroupStart)
                        ImGui.Dummy(new Vector2(availWidth, SnapHeight(6f * scale * heightFactor)));

                    DrawMessageBubble(
                        snapshot,
                        message,
                        item.Author,
                        currentConv.Key.IsGroup,
                        item.IsGroupStart,
                        item.BubbleLayout,
                        availWidth,
                        fontSize,
                        scale,
                        hasMsgAnim ? msgVisual : null
                    );

                    if (item.RejectionText is { } rejectionText)
                        DrawTimelineBanner(rejectionText, isAlert: true, item.RejectionLayout, availWidth, scale);
                }

                var lastBottom = hasAnimatedMessages
                    ? layoutCache.AnimBottomY[endIdx - 1]
                    : items[endIdx - 1].BaseBottomY;
                var bottomSpacer = totalMessagesHeight - lastBottom;
                if (bottomSpacer > 0f)
                    ImGui.Dummy(new Vector2(availWidth, bottomSpacer));
            }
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
                layoutCache.LastSpeaker is null
                || !layoutCache.LastSpeaker.Value.Outgoing
                || layoutCache.LastHadRejection
                || hasReplyCard;
            if (typingGroupStart && items.Length > 0 && !hasReplyCard)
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
            || IsSettingsVisible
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
                if (state.Selected?.Key == conversationKey)
                {
                    ClearConversationSelection();
                    ResetCompletionState();
                }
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

    private void DrawSystemMessageRow(
        ChatMessage message,
        string displayBody,
        ChatVisuals.BannerLayout layout,
        float availWidth,
        float scale
    )
    {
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
        DrawTimelineBanner(text, isAlert, layout, availWidth, scale);
    }

    private static void DrawTimelineBanner(
        string text,
        bool isAlert,
        ChatVisuals.BannerLayout layout,
        float availWidth,
        float scale
    )
    {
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
        var fontPtr = ImGui.GetFont();
        if (
            !measurements.TryGetValue(message.Id, out var measured)
            || measured.WrapWidth != maxBody
            || measured.Body != displayBody
            || measured.Footer != footerText
        )
        {
            var wrappedBody = ChatVisuals.WrapText(displayBody, fontPtr, fontSize, maxBody);
            var bodyMeasured = string.IsNullOrEmpty(wrappedBody)
                ? new Vector2(0f, fontSize)
                : ImGui.CalcTextSizeA(fontPtr, fontSize, float.MaxValue, 0f, wrappedBody, out _);
            string? wrappedFooter = null;
            var footerMeasured = Vector2.Zero;
            if (!string.IsNullOrEmpty(footerText))
            {
                var footerFontSize = ChatVisuals.TranslationFontSize(fontSize);
                wrappedFooter = ChatVisuals.WrapText(footerText, fontPtr, footerFontSize, maxBody);
                footerMeasured = ImGui.CalcTextSizeA(fontPtr, footerFontSize, float.MaxValue, 0f, wrappedFooter, out _);
            }

            measured = new BubbleMeasurement(
                displayBody,
                wrappedBody,
                footerText,
                wrappedFooter,
                maxBody,
                bodyMeasured,
                footerMeasured
            );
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
            measured.WrappedBody,
            textSize,
            footerText,
            measured.WrappedFooter,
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
                layout.WrappedBody,
                fontSize,
                layout.Padding,
                layout.MaxBody,
                message.Outgoing,
                isGroupStart,
                scale,
                layout.TextSize,
                layout.WrappedFooter,
                layout.TranslationPending,
                textAlreadyWrapped: true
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

    private TimelineLayoutCache EnsureTimelineLayout(
        SocialSnapshot snapshot,
        ConversationHistory view,
        ConversationDescriptor currentConv,
        float availWidth,
        nint font,
        float fontSize,
        float scale,
        TranslationSnapshot translateState
    )
    {
        var tellPeer = currentConv.ToTellPeer();
        var staticGroup =
            currentConv.Key.Kind == ConversationKind.Static
            && snapshot.Statics is not null
            && snapshot.Statics.TryGetValue(currentConv.Key.StableKey, out var foundStatic)
                ? foundStatic
                : null;
        var loadingAnchorId =
            translateState.Status == TranslationStatus.Loading ? translateState.AnchorMessageId : null;
        var isAliceActive = IsAliceTalkActive();
        var key = new TimelineLayoutCacheKey(
            currentConv.Key,
            view,
            view.Version,
            availWidth,
            font,
            fontSize,
            scale,
            config.ShowSelfAvatar,
            Loc.Culture,
            DateOnly.FromDateTime(DateTime.Now),
            chatTranslation.TranslationRevision,
            loadingAnchorId,
            tellPeer,
            staticGroup,
            isAliceActive,
            isAliceActive ? aliceSan : 0,
            isAliceActive ? aliceGarbleSeed : 0
        );

        if (sessionState.TimelineLayout is TimelineLayoutCache cached && cached.Key == key)
            return cached;

        var messages = view.Messages;
        var count = messages.Count;
        var items = count == 0 ? [] : new TimelineItemLayout[count];
        var indexById = new Dictionary<long, int>(count);
        var maxBannerWidth = MathF.Max(80f * scale, availWidth - 44f * scale);
        long? previousSentAt = null;
        SenderGroupKey? previousSpeaker = null;
        var previousHadRejection = false;
        var baseY = 0f;

        for (var i = 0; i < count; i++)
        {
            var message = messages[i];
            indexById[message.Id] = i;
            var baseTopY = baseY;
            var showTimeDivider = ChatVisuals.ShouldInsertTimeDivider(previousSentAt, message.SentAt);
            string? dividerLabel = null;
            ChatVisuals.TimeDividerLayout dividerLayout = default;
            if (showTimeDivider)
            {
                dividerLabel = GetDisplayTimeDivider(ChatVisuals.FormatTimeDivider(message.SentAt), message.SentAt);
                dividerLayout = ChatVisuals.MeasureTimeDivider(dividerLabel, scale);
                baseY += SnapHeight(dividerLayout.Height);
            }

            if (message.IsSystem)
            {
                var baseAnchorY = baseY;
                var displayBody = GetDisplayMessageBody(message);
                var systemLayout = ChatVisuals.MeasureSystemMessage(displayBody, maxBannerWidth, scale);
                baseY += SnapHeight(systemLayout.Height);
                items[i] = new TimelineItemLayout(
                    message,
                    showTimeDivider,
                    dividerLabel,
                    dividerLayout,
                    displayBody,
                    systemLayout,
                    Author: new PlayerIdentity(0, string.Empty, 0, string.Empty),
                    IsGroupStart: false,
                    BubbleLayout: default,
                    RejectionText: null,
                    RejectionLayout: default,
                    baseTopY,
                    baseY,
                    baseAnchorY
                );
                previousSentAt = message.SentAt;
                previousSpeaker = null;
                previousHadRejection = false;
                continue;
            }

            var author = message.Outgoing
                ? sessionState.Session!.Player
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
                baseY += SnapHeight(6f * scale);

            var bubbleLayout = ComputeMessageBubbleLayout(
                message,
                isGroupStart,
                translateState,
                availWidth,
                fontSize,
                scale
            );
            var anchorY = baseY + bubbleLayout.Header.NameOffset;
            baseY += SnapHeight(bubbleLayout.TotalHeight);

            string? rejectionText = null;
            ChatVisuals.BannerLayout rejectionLayout = default;
            if (message.Rejection is { } rejection)
            {
                rejectionText = Loc.Reason(rejection);
                rejectionLayout = ChatVisuals.MeasureSystemBanner(rejectionText, maxBannerWidth, scale);
                baseY += SnapHeight(rejectionLayout.Height);
            }

            items[i] = new TimelineItemLayout(
                message,
                showTimeDivider,
                dividerLabel,
                dividerLayout,
                DisplayBody: string.Empty,
                SystemLayout: default,
                author,
                isGroupStart,
                bubbleLayout,
                rejectionText,
                rejectionLayout,
                baseTopY,
                baseY,
                anchorY
            );

            previousSentAt = message.SentAt;
            previousSpeaker = speaker;
            previousHadRejection = message.Rejection is not null;
        }

        var next = new TimelineLayoutCache(key, items, indexById, baseY, previousSpeaker, previousHadRejection);
        sessionState.TimelineLayout = next;
        return next;
    }

    private static void UpdateAnimatedTimelineOffsets(
        TimelineLayoutCache cache,
        TimelineAnimations animations,
        float scale
    )
    {
        var frameCount = ImGui.GetFrameCount();
        if (cache.AnimFrame == frameCount)
            return;

        cache.AnimFrame = frameCount;
        var items = cache.Items;
        var count = items.Length;
        if (cache.AnimTopY.Length < count)
        {
            cache.AnimTopY = new float[count];
            cache.AnimBottomY = new float[count];
            cache.AnimAnchorY = new float[count];
        }

        var y = 0f;
        for (var i = 0; i < count; i++)
        {
            ref readonly var item = ref items[i];
            var message = item.Message;
            var msgVisual = TimelineAnimations.BubblePopVisual.Full;
            var hasAnim = !message.IsSystem && animations.TryGetMessageVisual(message.Id, scale, out msgVisual);
            var heightFactor = hasAnim ? msgVisual.HeightFactor : 1f;
            cache.AnimTopY[i] = y;

            if (item.ShowTimeDivider)
                y += SnapHeight(item.DividerLayout.Height * heightFactor);

            if (message.IsSystem)
            {
                cache.AnimAnchorY[i] = y;
                y += SnapHeight(item.SystemLayout.Height);
            }
            else
            {
                if (!item.ShowTimeDivider && item.IsGroupStart)
                    y += SnapHeight(6f * scale * heightFactor);

                cache.AnimAnchorY[i] = y + item.BubbleLayout.Header.NameOffset;
                y += SnapHeight(item.BubbleLayout.TotalHeight * heightFactor);

                if (item.RejectionText is not null)
                    y += SnapHeight(item.RejectionLayout.Height);
            }

            cache.AnimBottomY[i] = y;
        }

        cache.AnimTotalHeight = y;
    }

    private static (int First, int End) FindVisibleTimelineRange(
        TimelineLayoutCache cache,
        bool animated,
        float visibleMin,
        float visibleMax
    )
    {
        var items = cache.Items;
        var count = items.Length;
        if (count == 0)
            return (0, 0);

        var low = 0;
        var high = count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            var bottom = animated ? cache.AnimBottomY[mid] : items[mid].BaseBottomY;
            if (bottom < visibleMin)
                low = mid + 1;
            else
                high = mid;
        }

        var first = low;
        var end = first;
        while (end < count)
        {
            var top = animated ? cache.AnimTopY[end] : items[end].BaseTopY;
            if (top > visibleMax)
                break;

            end++;
        }

        return (first, end);
    }

    private readonly record struct TimelineLayoutCacheKey(
        ConversationKey Conversation,
        ConversationHistory View,
        long ViewVersion,
        float AvailWidth,
        nint Font,
        float FontSize,
        float Scale,
        bool ShowSelfAvatar,
        CultureInfo Culture,
        DateOnly Today,
        long TranslationRevision,
        long? LoadingAnchorId,
        PlayerIdentity? TellPeer,
        StaticGroup? StaticGroup,
        bool IsAliceActive,
        int AliceSan,
        int AliceGarbleSeed
    );

    private readonly record struct TimelineItemLayout(
        ChatMessage Message,
        bool ShowTimeDivider,
        string? DividerLabel,
        ChatVisuals.TimeDividerLayout DividerLayout,
        string DisplayBody,
        ChatVisuals.BannerLayout SystemLayout,
        PlayerIdentity Author,
        bool IsGroupStart,
        MessageBubbleLayout BubbleLayout,
        string? RejectionText,
        ChatVisuals.BannerLayout RejectionLayout,
        float BaseTopY,
        float BaseBottomY,
        float BaseAnchorY
    );

    private sealed class TimelineLayoutCache(
        TimelineLayoutCacheKey key,
        TimelineItemLayout[] items,
        Dictionary<long, int> indexByMessageId,
        float baseTotalHeight,
        SenderGroupKey? lastSpeaker,
        bool lastHadRejection
    )
    {
        public TimelineLayoutCacheKey Key { get; } = key;
        public TimelineItemLayout[] Items { get; } = items;
        public Dictionary<long, int> IndexByMessageId { get; } = indexByMessageId;
        public float BaseTotalHeight { get; } = baseTotalHeight;
        public SenderGroupKey? LastSpeaker { get; } = lastSpeaker;
        public bool LastHadRejection { get; } = lastHadRejection;
        public int AnimFrame = -1;
        public float AnimTotalHeight;
        public float[] AnimTopY = [];
        public float[] AnimBottomY = [];
        public float[] AnimAnchorY = [];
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
        string WrappedBody,
        Vector2 TextSize,
        string? FooterText,
        string? WrappedFooter,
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
