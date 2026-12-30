using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void DrawConversationPane(
        ImDrawListPtr draw,
        SocialSnapshot snapshot,
        Vector2 pos,
        Vector2 size,
        bool narrow,
        float scale
    )
    {
        var bottomCorners = narrow ? ImDrawFlags.RoundCornersBottom : ImDrawFlags.RoundCornersBottomRight;
        var bottom = MathF.Min(pos.Y + size.Y, currentWindowBottom);
        if (bottom > pos.Y)
        {
            draw.AddRectFilled(
                pos,
                new Vector2(pos.X + size.X, bottom),
                ChatVisuals.Color(ChatVisuals.White),
                10f * scale,
                bottomCorners
            );
        }

        var state = sessionState;
        var subHeaderH = 42f * scale;
        if (state.Selected is not { } currentConv || state.Conversation is not { } view)
        {
            if (narrow)
            {
                var emptyTitle = activeTab == NavTab.HiddenChats ? Loc.Text("HiddenChats") : Loc.Text("Chats");
                DrawSubHeader(draw, pos, size.X, subHeaderH, emptyTitle, null, showBack: true, scale);
            }

            var emptyPos = narrow ? pos + new Vector2(0, subHeaderH) : pos;
            var emptySize = narrow ? new Vector2(size.X, MathF.Max(1f, size.Y - subHeaderH)) : size;
            var emptyBottom = MathF.Min(emptyPos.Y + emptySize.Y, currentWindowBottom);
            if (emptyBottom > emptyPos.Y)
                ChatVisuals.DrawEmptyCanvasBackdrop(
                    draw,
                    emptyPos,
                    new Vector2(emptySize.X, MathF.Max(0f, emptyBottom - emptyPos.Y)),
                    scale,
                    bottomCorners
                );
            var emptyPrompt = Loc.Text("ChooseConversation");
            var fontSize = ImGui.GetFontSize();
            var textSize = ChatVisuals.CalcTextSize(emptyPrompt, fontSize);
            ChatVisuals.AddText(
                draw,
                emptyPos + (emptySize - textSize) * 0.5f,
                fontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                emptyPrompt
            );
            return;
        }

        var subLabel =
            currentConv.Key.Kind == ConversationKind.Tell
                ? (string.IsNullOrEmpty(currentConv.WorldName) ? null : $"@ {currentConv.WorldName}")
                : FormatChannelTag(snapshot, currentConv);
        var isHiddenPreview = activeTab == NavTab.HiddenChats && state.Hidden.Contains(currentConv.Key);
        var syncStatus = GetDiscordSyncStatus(currentConv.Key);
        if (
            DrawSubHeader(
                draw,
                pos,
                size.X,
                subHeaderH,
                LocalizeChannelName(snapshot, currentConv).DisplayName,
                subLabel,
                showBack: narrow,
                scale,
                out var titleRightClicked,
                showRestore: isHiddenPreview,
                discordSyncStatus: syncStatus,
                out var discordSyncClicked
            )
        )
        {
            RestoreHiddenConversation(snapshot, currentConv, openInChats: false);
        }
        else if (discordSyncClicked)
        {
            OpenDiscordSyncModal(snapshot, currentConv);
        }

        if (titleRightClicked)
        {
            var showDiscordSync = CanShowDiscordSyncMenu(snapshot, currentConv);
            if (currentConv.ToTellPeer() is { } peer)
            {
                var friend = ResolvePlayerFriend(snapshot, peer);
                var effective = friend ?? peer;
                var menuInt = CapturePlayerMenuIntegrations(effective, isFriend: friend is not null, allowTravel: true);
                if (friend is not null || showDiscordSync || menuInt.HasAny)
                {
                    state.ContextSubHeaderPlayer = new PlayerContextMenuState(
                        ResolvedFriend: friend,
                        ShowOpenChat: false,
                        ShowViewProfile: friend is not null,
                        menuInt,
                        DiscordSyncTarget: showDiscordSync ? currentConv : null
                    );
                    state.ContextSubHeaderGroup = null;
                    ImGui.OpenPopup("##subheader-context-menu");
                }
            }
            else
            {
                var showViewProfile = CanInspectGroup(snapshot, currentConv);
                var groupInt = CaptureGroupMenuIntegrations(snapshot, currentConv);
                if (showViewProfile || showDiscordSync || groupInt.HasAny)
                {
                    state.ContextSubHeaderGroup = new GroupContextMenuState(
                        ShowViewProfile: showViewProfile,
                        groupInt,
                        DiscordSyncTarget: showDiscordSync ? currentConv : null
                    );
                    state.ContextSubHeaderPlayer = null;
                    ImGui.OpenPopup("##subheader-context-menu");
                }
            }
        }

        if (state.ContextSubHeaderPlayer is not null)
        {
            DrawPlayerContextMenuPopup("##subheader-context-menu", state.ContextSubHeaderPlayer, scale);
        }
        else
        {
            DrawGroupContextMenuPopup("##subheader-context-menu", state.ContextSubHeaderGroup, scale);
        }

        view.Update();

        var draft = state.Drafts[currentConv.Key];
        if (draft.Pending is { Submission.IsCompleted: true } pending)
        {
            if (
                pending.ClearDraftOnSuccess
                && pending.Submission.IsCompletedSuccessfully
                && pending.Submission.Result
                && draft.Revision == pending.Revision
            )
            {
                draft.Text = string.Empty;
                draft.AutoTranslateTokens.Clear();
                if (completionPopup.ActiveInputConversation == currentConv.Key)
                {
                    completionPopup.Close();
                    completionPopup.PendingEditConversation = currentConv.Key;
                    completionPopup.PendingTextReplacement = string.Empty;
                    completionPopup.PendingCursorBytePos = 0;
                    completionPopup.PendingCursorOnlyBytePos = 0;
                    completionPopup.LastCursorBytePos = 0;
                    completionPopup.PreviousCursorBytePos = 0;
                }
            }

            draft.Pending = null;
        }

        var sendTarget = snapshot.FindSendTarget(currentConv.Key, out var unavailableReason);
        var unavailable = unavailableReason is not null ? Loc.Reason(unavailableReason) : null;
        var isTempEnded = unavailableReason == "TempUnavailable";
        var needsNativeList =
            unavailableReason
            is "OpenFriendsToSendTell"
                or "FreeCompanyUnavailable"
                or "FreeCompanyLeft"
                or "LinkshellUnavailable"
                or "LinkshellLeft"
                or "CrossWorldLinkshellUnavailable"
                or "CrossWorldLinkshellLeft";
        var replyState = aiReply.IsConfigured ? aiReply.GetState(currentConv.Key) : AiReplySnapshot.Idle;
        var translateState = chatTranslation.GetTranslationState(currentConv.Key);
        var warning = draft.Warning is { AttachedToMessage: false } local ? local : state.UnassignedWarning;
        var warningText = warning is { AttachedToMessage: false } visible ? Loc.Reason(visible.Message) : null;
        var aiError = replyState.Status == AiReplyStatus.Error ? replyState.ErrorMessage?.Format() : null;
        var translateError =
            translateState.Status == TranslationStatus.Error ? translateState.ErrorMessage?.Format() : null;
        var errorStatus = warningText ?? aiError ?? translateError;
        var writeFailed = capture.FailedWriteOwner == CurrentSession!.ContentId;
        var showTyping =
            sendTarget is not null
            && state.InputFocused
            && state.InputFocusedConversation == currentConv.Key
            && !string.IsNullOrWhiteSpace(draft.Text);

        var bannerMaxWidth = MathF.Max(80f * scale, size.X - 36f * scale);
        ChatVisuals.BannerLayout? infoBanner =
            unavailable is not null && !isTempEnded
                ? ChatVisuals.MeasureSystemBanner(unavailable, bannerMaxWidth, scale, closable: false)
                : null;
        ChatVisuals.BannerLayout? errorBanner = errorStatus is not null
            ? ChatVisuals.MeasureSystemBanner(errorStatus, bannerMaxWidth, scale, closable: true)
            : null;
        var writeErrorText = Loc.Text("MessageSaveFailed");
        ChatVisuals.BannerLayout? writeErrorBanner = writeFailed
            ? ChatVisuals.MeasureSystemBanner(writeErrorText, bannerMaxWidth, scale, closable: true)
            : null;

        var nativeListHeight = needsNativeList ? (NativeListButtonHeight + 4f) * scale : 0f;
        var infoHeight = (infoBanner?.Height ?? 0f) + nativeListHeight;
        var errorHeight = errorBanner?.Height ?? 0f;
        var writeErrHeight = writeErrorBanner?.Height ?? 0f;
        var bannersHeight = infoHeight + errorHeight + writeErrHeight;
        var sendBarHeight = 52f * scale;
        var composerHeight = sendBarHeight + bannersHeight + (bannersHeight > 0 ? 4f * scale : 0f);
        var timelinePos = pos + new Vector2(0, subHeaderH);
        var timelineHeight = MathF.Max(1f, size.Y - subHeaderH - composerHeight);

        var timelineContentWidth = MathF.Max(1f, size.X - ImGui.GetStyle().ScrollbarSize);
        var hasReplyCard =
            replyState.Status == AiReplyStatus.Loading
            || (replyState.Status == AiReplyStatus.Ready && replyState.Options.Count > 0);
        var replyCardAppeared =
            hasReplyCard
            && (
                state.LastReplyStateConv != currentConv.Key
                || state.LastReplyStatus != replyState.Status
                || state.LastReplyGenerationId != replyState.GenerationId
            );
        var currentTranslationRevision = chatTranslation.TranslationRevision;
        var translationsUpdated = currentTranslationRevision != state.LastTranslationRevision;
        state.LastTranslationRevision = currentTranslationRevision;

        var atBottomBefore = state.LastTimelineConv == currentConv.Key && state.WasTimelineAtBottom;
        var animations = state.TimelineAnimations;
        animations.BeginFrame(
            ImGui.GetTime(),
            currentConv.Key,
            showTyping,
            snapHideTyping: view.AddedOutgoingMessages,
            canAnimateIncoming: atBottomBefore && !view.RevealLatest,
            view.ArrivedIncomingIds,
            scale
        );
        var renderTyping = animations.TypingVisual.IsVisible;
        var followLatest =
            view.RevealLatest
            || (
                atBottomBefore
                && (
                    (view.AddedMessages && view.PrependAnchor is null)
                    || (showTyping && !state.WasShowingTyping)
                    || animations.HasActiveLayoutAnimation
                    || replyCardAppeared
                    || translationsUpdated
                )
            );
        var hasTimelineItems = view.Messages.Count > 0 || renderTyping || hasReplyCard;

        var prependScrollApplied = false;
        using var convId = ImRaii.PushId(currentConv.Key.StorageId);
        ImGui.SetCursorScreenPos(timelinePos);
        if (followLatest)
        {
            if (hasTimelineItems)
            {
                var contentHeight = MeasureTimelineHeight(
                    snapshot,
                    view,
                    currentConv,
                    timelineContentWidth,
                    renderTyping,
                    replyState,
                    translateState,
                    scale,
                    prependAnchor: null,
                    out _
                );
                ImGui.SetNextWindowContentSize(new Vector2(0f, contentHeight));
                ImGuiP.SetNextWindowScroll(new Vector2(0f, MathF.Max(0f, contentHeight - timelineHeight)));
            }
            else if (view.RevealLatest)
            {
                ImGuiP.SetNextWindowScroll(Vector2.Zero);
            }
        }
        else if (view.PrependAnchor is { } prependAnchor && state.LastTimelineConv == currentConv.Key)
        {
            var contentHeight = MeasureTimelineHeight(
                snapshot,
                view,
                currentConv,
                timelineContentWidth,
                renderTyping,
                replyState,
                translateState,
                scale,
                prependAnchor,
                out var anchorY
            );
            if (anchorY is { } resolvedAnchorY)
            {
                var targetScrollY = MathF.Max(0f, state.LastTimelineScrollY + resolvedAnchorY - state.FirstMessageY);
                ImGui.SetNextWindowContentSize(new Vector2(0f, contentHeight));
                ImGuiP.SetNextWindowScroll(new Vector2(0f, targetScrollY));
                prependScrollApplied = true;
            }
        }

        string? selectedReplyOption = null;
        using (var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero))
        using (var timeline = ImRaii.Child("##messages", new Vector2(size.X, timelineHeight), false))
        {
            if (timeline)
                selectedReplyOption = DrawTimeline(
                    snapshot,
                    view,
                    currentConv,
                    timelineContentWidth,
                    timelineHeight,
                    followLatest,
                    prependScrollApplied,
                    renderTyping,
                    replyState,
                    translateState,
                    sendTarget is not null && draft.Pending is null,
                    scale
                );
        }

        state.WasShowingTyping = showTyping;
        state.LastReplyStateConv = currentConv.Key;
        state.LastReplyStatus = replyState.Status;
        state.LastReplyGenerationId = replyState.GenerationId;

        if (selectedReplyOption is not null && sendTarget is not null)
            SubmitReplyOption(sendTarget, draft, selectedReplyOption);

        var footerPos = timelinePos + new Vector2(0, timelineHeight);
        if (unavailable is not null && infoBanner is { } ib)
        {
            ChatVisuals.DrawSystemBanner(draw, footerPos, size.X, unavailable, isAlert: false, scale, ib);
            footerPos.Y += ib.Height;
            if (needsNativeList && snapshot.Session is { } owner)
            {
                var buttonPos = footerPos + new Vector2((size.X - ib.BannerSize.X) * 0.5f, 0);
                DrawNativeListButton(owner, currentConv.Key.Kind, buttonPos, ib.BannerSize.X, scale);
                footerPos.Y += nativeListHeight;
            }
        }

        if (errorStatus is not null && errorBanner is { } eb)
        {
            if (
                ChatVisuals.DrawSystemBanner(
                    draw,
                    footerPos,
                    size.X,
                    errorStatus,
                    isAlert: true,
                    scale,
                    eb,
                    closeButtonId: "##dismiss-chat-error"
                )
            )
            {
                if (warningText is not null)
                {
                    if (ReferenceEquals(draft.Warning, warning))
                        draft.Warning = null;
                    if (ReferenceEquals(state.UnassignedWarning, warning))
                        state.UnassignedWarning = null;
                }
                else if (aiError is not null)
                {
                    aiReply.Clear(currentConv.Key);
                }
                else
                {
                    chatTranslation.ClearTranslationState(currentConv.Key);
                }
            }

            footerPos.Y += eb.Height;
        }

        if (writeErrorBanner is { } wb)
        {
            if (
                ChatVisuals.DrawSystemBanner(
                    draw,
                    footerPos,
                    size.X,
                    writeErrorText,
                    isAlert: true,
                    scale,
                    wb,
                    closeButtonId: "##dismiss-write-error"
                )
            )
            {
                capture.ClearFailedWrite(CurrentSession!.ContentId);
            }

            footerPos.Y += wb.Height;
        }

        var sendBarPos = pos + new Vector2(0, size.Y - sendBarHeight);
        DrawSendBar(
            draw,
            snapshot,
            currentConv,
            view,
            sendTarget,
            draft,
            replyState,
            sendBarPos,
            new Vector2(size.X, sendBarHeight),
            bottomCorners,
            scale,
            disabledHint: isTempEnded ? unavailable : null
        );
    }

    private bool DrawSubHeader(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        string title,
        string? subtitle,
        bool showBack,
        float scale,
        bool showRestore = false
    ) => DrawSubHeader(draw, pos, width, height, title, subtitle, showBack, scale, out _, showRestore, default, out _);

    private bool DrawSubHeader(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        string title,
        string? subtitle,
        bool showBack,
        float scale,
        out bool titleRightClicked,
        bool showRestore,
        DiscordSyncStatusSnapshot discordSyncStatus,
        out bool discordSyncClicked
    )
    {
        var left = pos.X + 14f * scale;
        if (showBack)
        {
            var btnSize = 28f * scale;
            var btnPos = new Vector2(pos.X + 8f * scale, pos.Y + (height - btnSize) * 0.5f);
            ImGui.SetCursorScreenPos(btnPos);
            if (ImGui.InvisibleButton("##narrow-back", new Vector2(btnSize)))
            {
                CommitActiveNote();
                CloseColorPicker();
                ResetCompletionState();
                sessionState.ClearComposerFocus();
                sessionState.NarrowShowingDetail = false;
            }

            var backHovered = ImGui.IsItemHovered();
            var backActive = ImGui.IsItemActive();
            if (backHovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            var backVtxStart = draw.VtxBuffer.Size;
            var backHoverBlend = ChatVisuals.UpdateHoverBlend("##narrow-back", backHovered || backActive);
            if (backActive || backHoverBlend > 0.001f)
                draw.AddRectFilled(
                    btnPos,
                    btnPos + new Vector2(btnSize),
                    ChatVisuals.Color(
                        backActive
                            ? ChatVisuals.ModalButtonActive
                            : ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, backHoverBlend)
                    ),
                    6f * scale
                );

            ChatVisuals.DrawBackIcon(
                draw,
                btnPos + new Vector2(btnSize * 0.5f),
                14f * scale,
                ChatVisuals.Color(ChatVisuals.Ink),
                MathF.Max(1.6f, 1.8f * scale)
            );
            ChatVisuals.ApplyPressScale(
                draw,
                backVtxStart,
                btnPos + new Vector2(btnSize * 0.5f),
                ChatVisuals.UpdatePressScale("##narrow-back", enabled: true, backActive)
            );
            left = btnPos.X + btnSize + 8f * scale;
        }

        var restoreClicked = false;
        discordSyncClicked = false;
        var rightLimit = pos.X + width - 14f * scale;
        if (showRestore)
        {
            var restoreLabel = Loc.Text("RestoreChat");
            var btnW = ChatVisuals.MeasureCompactModalButton(
                restoreLabel,
                scale,
                MathF.Min(120f * scale, width * 0.36f)
            );
            var btnH = 26f * scale;
            var btnPos = new Vector2(rightLimit - btnW, pos.Y + (height - btnH) * 0.5f);
            restoreClicked = ChatVisuals.DrawCompactModalButton(
                draw,
                "##subheader-restore-chat",
                restoreLabel,
                btnPos,
                new Vector2(btnW, btnH),
                enabled: true,
                scale,
                alpha: 1f
            );
            rightLimit = btnPos.X - 8f * scale;
        }

        if (discordSyncStatus.IsBound)
        {
            var syncBtnSize = 26f * scale;
            var syncBtnPos = new Vector2(rightLimit - syncBtnSize, pos.Y + (height - syncBtnSize) * 0.5f);
            ImGui.SetCursorScreenPos(syncBtnPos);
            discordSyncClicked = ImGui.InvisibleButton("##subheader-discord-sync", new Vector2(syncBtnSize));
            var syncHovered = ImGui.IsItemHovered();
            var syncActive = ImGui.IsItemActive();
            if (syncHovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

            var syncVtxStart = draw.VtxBuffer.Size;
            var syncHoverBlend = ChatVisuals.UpdateHoverBlend("##subheader-discord-sync", syncHovered || syncActive);
            if (syncActive || syncHoverBlend > 0.001f)
            {
                draw.AddRectFilled(
                    syncBtnPos,
                    syncBtnPos + new Vector2(syncBtnSize),
                    ChatVisuals.Color(
                        syncActive
                            ? ChatVisuals.ModalButtonActive
                            : ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, syncHoverBlend)
                    ),
                    6f * scale
                );
            }

            var syncCenter = syncBtnPos + new Vector2(syncBtnSize * 0.5f);
            ChatVisuals.DrawDiscordSyncStatusBadgeIcon(draw, syncCenter, 18f * scale, discordSyncStatus.VisualState);
            ChatVisuals.ApplyPressScale(
                draw,
                syncVtxStart,
                syncCenter,
                ChatVisuals.UpdatePressScale("##subheader-discord-sync", enabled: true, syncActive)
            );
            if (syncHovered)
                ShowDiscordSyncSubheaderTooltip(discordSyncStatus);

            rightLimit = syncBtnPos.X - 8f * scale;
        }

        var avail = MathF.Max(30f * scale, rightLimit - left);
        var titleFontSize = ImGui.GetFontSize() * 1.06f;

        if (!string.IsNullOrEmpty(subtitle))
        {
            var subFontSize = ImGui.GetFontSize() * 0.90f;
            var subSize = ChatVisuals.CalcTextSize(subtitle, subFontSize);
            var titleMax = MathF.Max(30f * scale, avail - subSize.X - 8f * scale);
            var titleText = ChatVisuals.TruncateSingleLine(title, titleFontSize, titleMax);
            var titleSize = ChatVisuals.CalcTextSize(titleText, titleFontSize);
            var titleY = pos.Y + (height - titleSize.Y) * 0.5f;
            ChatVisuals.AddBoldText(
                draw,
                new Vector2(left, titleY),
                titleFontSize,
                ChatVisuals.Color(ChatVisuals.Ink),
                titleText,
                scale
            );

            var subX = left + titleSize.X + 8f * scale;
            var subY = pos.Y + (height - subSize.Y) * 0.5f;
            var clampedSub = ChatVisuals.TruncateSingleLine(subtitle, subFontSize, MathF.Max(0, rightLimit - subX));
            ChatVisuals.AddText(
                draw,
                new Vector2(subX, subY),
                subFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                clampedSub
            );
        }
        else
        {
            var titleText = ChatVisuals.TruncateSingleLine(title, titleFontSize, avail);
            var titleSize = ChatVisuals.CalcTextSize(titleText, titleFontSize);
            ChatVisuals.AddBoldText(
                draw,
                new Vector2(left, pos.Y + (height - titleSize.Y) * 0.5f),
                titleFontSize,
                ChatVisuals.Color(ChatVisuals.Ink),
                titleText,
                scale
            );
        }

        var lineY = pos.Y + height - 1f;
        draw.AddLine(
            new Vector2(pos.X, lineY),
            new Vector2(pos.X + width, lineY),
            ChatVisuals.Color(ChatVisuals.Divider),
            1f
        );
        titleRightClicked =
            ImGui.IsWindowHovered()
            && ImGui.IsMouseHoveringRect(new Vector2(left, pos.Y), new Vector2(rightLimit, pos.Y + height))
            && ImGui.IsMouseClicked(ImGuiMouseButton.Right);
        return restoreClicked;
    }

    private void DrawSendBar(
        ImDrawListPtr draw,
        SocialSnapshot snapshot,
        ConversationDescriptor currentConv,
        ConversationHistory view,
        SendTarget? target,
        Draft draft,
        AiReplySnapshot replyState,
        Vector2 pos,
        Vector2 size,
        ImDrawFlags bottomCorners,
        float scale,
        string? disabledHint = null
    )
    {
        draw.AddRectFilled(pos, pos + size, ChatVisuals.Color(ChatVisuals.SendBarBg), 10f * scale, bottomCorners);
        draw.AddLine(pos, pos + new Vector2(size.X, 0), ChatVisuals.Color(ChatVisuals.Divider), 1f);

        var padX = 12f * scale;
        var pillH = 34f * scale;
        var pillY = pos.Y + (size.Y - pillH) * 0.5f;
        var sendSize = 34f * scale;
        var sendGap = 8f * scale;
        var showAiButton = aiReply.IsConfigured;
        var aiSize = showAiButton ? sendSize : 0f;
        var aiGap = showAiButton ? 6f * scale : 0f;
        var pillWidth = MathF.Max(60f * scale, size.X - padX * 2f - sendSize - sendGap - aiSize - aiGap);
        var pillPos = new Vector2(pos.X + padX, pillY);
        var pillRounding = pillH * 0.5f;

        var inputDisabled = disabledHint is not null;
        draw.AddRectFilled(
            pillPos,
            pillPos + new Vector2(pillWidth, pillH),
            ChatVisuals.Color(inputDisabled ? ChatVisuals.ListBg : ChatVisuals.White),
            pillRounding
        );

        var hint = currentConv.Key.Kind switch
        {
            ConversationKind.Tell => Loc.Text("WriteTell"),
            ConversationKind.FreeCompany => Loc.Text("WriteFreeCompany"),
            ConversationKind.CrossWorldLinkshell => Loc.Text("WriteCrossWorldLinkshell"),
            ConversationKind.Linkshell => Loc.Text("WriteLinkshell"),
            ConversationKind.Static => Loc.Text("WriteStatic"),
            ConversationKind.TempParty => Loc.Text("WriteParty"),
            ConversationKind.TempAlliance => Loc.Text("WriteAlliance"),
            _ => Loc.Text("WriteMessage"),
        };

        var inputPadX = 14f * scale;
        var inputActive = false;
        if (inputDisabled)
        {
            if (completionPopup.ActiveInputConversation == currentConv.Key)
                ResetCompletionState();
            sessionState.InputFocused = false;
            sessionState.InputFocusedConversation = null;

            var textMaxWidth = MathF.Max(20f * scale, pillWidth - inputPadX * 2f);
            var fontSize = ImGui.GetFontSize();
            var displayHint = ChatVisuals.TruncateSingleLine(disabledHint!, fontSize, textMaxWidth);
            var textSize = ChatVisuals.CalcTextSize(displayHint, fontSize);
            var textPos = new Vector2(pillPos.X + inputPadX, pillPos.Y + (pillH - textSize.Y) * 0.5f);
            ChatVisuals.AddText(draw, textPos, fontSize, ChatVisuals.Color(ChatVisuals.Muted), displayHint);

            if (displayHint != disabledHint)
            {
                var cursorBackup = ImGui.GetCursorScreenPos();
                ImGui.SetCursorScreenPos(pillPos);
                ImGui.InvisibleButton("##chat-input-disabled", new Vector2(pillWidth, pillH));
                if (ImGui.IsItemHovered())
                    ChatVisuals.SetTooltip(disabledHint!);
                ImGui.SetCursorScreenPos(cursorBackup);
            }
        }
        else
        {
            var inputPadY = MathF.Max(2f, (pillH - ImGui.GetFontSize()) * 0.5f);
            var previousText = draft.Text;
            var enter = false;
            ImGui.SetCursorScreenPos(new Vector2(pillPos.X + inputPadX, pillPos.Y));
            using (ImRaii.PushColor(ImGuiCol.FrameBg, Vector4.Zero))
            using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Vector4.Zero))
            using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Vector4.Zero))
            using (ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f))
            using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(2f * scale, inputPadY)))
            {
                ImGui.SetNextItemWidth(MathF.Max(20f * scale, pillWidth - inputPadX * 2f));
                PrepareCompletionForInput(currentConv.Key, draft);
                if (completionPopup.RefocusInputNextFrame)
                {
                    ImGui.SetKeyboardFocusHere();
                    completionPopup.RefocusInputNextFrame = false;
                }

                var inputDraw = ImGui.GetWindowDrawList();
                var inputVtxStart = inputDraw.VtxBuffer.Size;
                enter = ImGui.InputTextWithHint(
                    "##chat-input",
                    GetComposerHint(hint),
                    ref draft.Text,
                    2048,
                    ImGuiInputTextFlags.EnterReturnsTrue
                        | ImGuiInputTextFlags.CallbackAlways
                        | ImGuiInputTextFlags.CallbackCompletion
                        | ImGuiInputTextFlags.CallbackHistory
                        | ImGuiInputTextFlags.CallbackCharFilter,
                    ChatInputCallback
                );
                ChatVisuals.RecolorSpecialSymbols(
                    inputDraw,
                    inputVtxStart,
                    inputDraw.VtxBuffer.Size,
                    ImGui.GetFont(),
                    draft.Text,
                    ImGui.GetColorU32(ImGuiCol.Text)
                );
            }

            if (draft.Text != previousText)
                draft.Revision++;

            inputActive = ImGui.IsItemActive();
            HandleCompletionAfterInput(currentConv.Key, draft, previousText, inputActive, ref enter);
            if (enter && target is not null && draft.Pending is null)
            {
                ResetCompletionState();
                SubmitDraft(target, draft);
                ImGui.SetKeyboardFocusHere(-1);
            }

            sessionState.InputFocused = inputActive;
            sessionState.InputFocusedConversation = inputActive ? currentConv.Key : null;
        }

        var borderCol =
            inputDisabled ? ChatVisuals.Divider
            : inputActive ? ChatVisuals.InputFocus
            : ChatVisuals.InputBorder;
        draw.AddRect(
            pillPos,
            pillPos + new Vector2(pillWidth, pillH),
            ChatVisuals.Color(borderCol),
            pillRounding,
            ImDrawFlags.None,
            MathF.Max(1.5f, 1.8f * scale)
        );

        var sendPos = new Vector2(pillPos.X + pillWidth + sendGap, pillY);
        if (showAiButton)
        {
            var aiPos = sendPos;
            sendPos = new Vector2(aiPos.X + aiSize + aiGap, pillY);
            var aiLoading = replyState.Status == AiReplyStatus.Loading;
            var canGenerate = target is not null && draft.Pending is null && !aiLoading;

            ImGui.SetCursorScreenPos(aiPos);
            bool aiClicked;
            using (ImRaii.Disabled(!canGenerate))
                aiClicked = ImGui.InvisibleButton("##ai-reply", new Vector2(aiSize));

            var aiHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
            var aiActive = canGenerate && ImGui.IsItemActive();
            if (canGenerate && aiHovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            var aiMenuOpen = ImGui.IsPopupOpen("##ai-reply-lang-menu");
            if (canGenerate && aiHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            {
                ImGui.OpenPopup("##ai-reply-lang-menu");
                aiMenuOpen = true;
            }

            var aiVtxStart = draw.VtxBuffer.Size;
            var aiHoverBlend = ChatVisuals.UpdateHoverBlend(
                "##ai-reply",
                canGenerate && (aiHovered || aiActive || aiMenuOpen)
            );
            if (canGenerate && (aiActive || aiHoverBlend > 0.001f))
            {
                var bg = aiActive
                    ? ChatVisuals.ModalButtonActive
                    : ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, aiHoverBlend);
                draw.AddRectFilled(aiPos, aiPos + new Vector2(aiSize), ChatVisuals.Color(bg), 6f * scale);
            }

            if (aiLoading)
            {
                ChatVisuals.DrawMiniSpinner(
                    draw,
                    aiPos + new Vector2(aiSize * 0.5f),
                    8f * scale,
                    ChatVisuals.Color(ChatVisuals.OutgoingBubble),
                    (float)ImGui.GetTime(),
                    MathF.Max(1.8f, 2f * scale)
                );
            }
            else
            {
                var aiIconCol = !canGenerate
                    ? ChatVisuals.SendIconIdle
                    : Vector4.Lerp(ChatVisuals.OutgoingBubble, ChatVisuals.RailBg, aiActive ? 1f : aiHoverBlend);
                ChatVisuals.DrawAiSparkleIcon(
                    draw,
                    aiPos + new Vector2(aiSize * 0.5f),
                    20f * scale,
                    ChatVisuals.Color(aiIconCol)
                );
            }

            ChatVisuals.ApplyPressScale(
                draw,
                aiVtxStart,
                aiPos + new Vector2(aiSize * 0.5f),
                ChatVisuals.UpdatePressScale("##ai-reply", canGenerate, aiActive)
            );

            if (aiHovered && !aiMenuOpen)
            {
                ChatVisuals.SetTooltip(
                    aiLoading ? Loc.Text("GeneratingReplies")
                    : !canGenerate ? Loc.Text("CannotGenerateReplies")
                    : Loc.Text("GenerateAiReplies")
                );
            }

            string? requestedLanguage = null;
            var triggerGenerate = aiClicked && canGenerate;
            using (var langMenu = ChatVisuals.BeginContextMenu("##ai-reply-lang-menu", scale))
            {
                if (langMenu.IsOpen)
                {
                    if (!canGenerate)
                    {
                        ImGui.CloseCurrentPopup();
                    }
                    else
                    {
                        var langMenuWidth = 132f * scale;
                        foreach (var (_, name) in Loc.Languages)
                            langMenuWidth = MeasureMenuLabelWidth(langMenuWidth, name, scale, hasIcon: true);
                        foreach (var (code, name) in Loc.Languages)
                        {
                            if (
                                ChatVisuals.ContextMenuItem(
                                    $"##ai-lang-{code}",
                                    name,
                                    langMenuWidth,
                                    scale,
                                    icon: ContextMenuIcon.Language
                                )
                            )
                            {
                                requestedLanguage = code;
                                triggerGenerate = true;
                            }
                        }
                    }
                }
            }

            if (triggerGenerate && target is not null && canGenerate)
            {
                if (
                    aiReply.TryGenerate(
                        CurrentSession!,
                        currentConv,
                        target,
                        snapshot.FormatChannelTag(currentConv),
                        view.Messages,
                        sessionState.Notes.GetValueOrDefault(currentConv.Key),
                        requestedLanguage
                    )
                )
                {
                    draft.Warning = null;
                    sessionState.UnassignedWarning = null;
                }
            }
        }

        ImGui.SetCursorScreenPos(sendPos);
        var canSend = target is not null && draft.Pending is null;
        var clicked = false;
        using (ImRaii.Disabled(!canSend))
            clicked = ImGui.InvisibleButton("##send", new Vector2(sendSize));

        var hasText = !string.IsNullOrWhiteSpace(draft.Text);
        var sendHovered = canSend && ImGui.IsItemHovered();
        var sendActive = canSend && hasText && ImGui.IsItemActive();
        if (canSend && hasText && sendHovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var sendVtxStart = draw.VtxBuffer.Size;
        if (draft.Pending is not null)
        {
            ChatVisuals.DrawMiniSpinner(
                draw,
                sendPos + new Vector2(sendSize * 0.5f),
                8f * scale,
                ChatVisuals.Color(ChatVisuals.OutgoingBubble),
                (float)ImGui.GetTime(),
                MathF.Max(1.8f, 2f * scale)
            );
        }
        else
        {
            var sendHoverBlend = ChatVisuals.UpdateHoverBlend(
                "##send",
                canSend && hasText && (sendHovered || sendActive)
            );
            var iconCol =
                !canSend || !hasText
                    ? ChatVisuals.SendIconIdle
                    : Vector4.Lerp(ChatVisuals.OutgoingBubble, ChatVisuals.RailBg, sendActive ? 1f : sendHoverBlend);
            ChatVisuals.DrawSendIcon(
                draw,
                sendPos + new Vector2(sendSize * 0.5f),
                20f * scale,
                ChatVisuals.Color(iconCol)
            );
        }

        ChatVisuals.ApplyPressScale(
            draw,
            sendVtxStart,
            sendPos + new Vector2(sendSize * 0.5f),
            ChatVisuals.UpdatePressScale("##send", canSend && hasText, sendActive)
        );

        if (clicked && target is not null)
        {
            ResetCompletionState();
            SubmitDraft(target, draft);
        }

        DrawCompletionPopup(draft, pillPos, pillWidth, inputActive, scale);
    }

    public void OpenFriendConversation(PlayerIdentity friend)
    {
        CommitActiveNote();
        CloseColorPicker();
        OpenImmediate();
        CloseSettings(immediate: true);
        CloseStaticModal();
        SyncSession(directory.Current.Session);
        if (CurrentSession is null)
            return;

        OpenConversation(ConversationDescriptor.FromFriend(friend));
    }

    private void OpenConversation(ConversationDescriptor conversationDesc)
    {
        activeTab = NavTab.Chats;
        UnhideConversation(conversationDesc.Key);
        SelectConversation(conversationDesc);
        Reorder(directory.Current);
    }

    private void UnhideConversation(ConversationKey key)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        if (state.HiddenSync.IsSynchronizedWith(cache.HiddenRevision) && !state.Hidden.Contains(key))
            return;

        state.Hidden.Remove(key);
        if (!cache.IsIncompatibleFor(active.ContentId))
        {
            state.HiddenTimes.Remove(key);
            var write =
                key.IsTemporary && directory is SocialDirectory social
                    ? social.TempSessions.SetHidden(active.ContentId, key, false)
                    : cache.UnhideConversationAsync(active.ContentId, key);
            ObserveStoreTask(write, "Failed to unhide conversation.");
            state.HiddenSync.TrackWrite(write);
        }
    }

    private void SelectConversation(ConversationDescriptor conversationDesc)
    {
        var state = sessionState;
        if (
            conversationDesc.ToTellPeer() is { } tellPeer
            && ResolvePlayerFriend(directory.Current, tellPeer) is { } tellFriend
        )
        {
            integrations.RequestPlayerTrackNoteRefresh(tellFriend);
        }

        state.NarrowShowingDetail = true;
        if (state.Selected?.Key == conversationDesc.Key)
        {
            state.Selected = conversationDesc;
            return;
        }

        state.Selected = conversationDesc;
        state.Conversation = new ConversationHistory(messages, state.Session!.ContentId, conversationDesc.Key);
        RerollAliceGarbleSeed();
        state.BubbleMeasurements.Clear();
        state.ContextMessage = null;
        state.LastTranslationRevision = chatTranslation.TranslationRevision;
        ResetCompletionState();
        state.ClearComposerFocus();
        state.ResetTimelineScrollState();
        state.Drafts.TryAdd(conversationDesc.Key, new Draft());
    }

    private void SubmitDraft(SendTarget target, Draft draft)
    {
        if (draft.Pending is null && SubmitText(target, draft, draft.Text, draft.AutoTranslateTokens) is { } submission)
            draft.Pending = new(draft.Revision, submission, ClearDraftOnSuccess: true);
    }

    private void SubmitReplyOption(SendTarget target, Draft draft, string replyText)
    {
        if (draft.Pending is null && SubmitText(target, draft, replyText, autoTranslateTokens: null) is { } submission)
            draft.Pending = new(draft.Revision, submission, ClearDraftOnSuccess: false);
    }

    private Task<bool>? SubmitText(
        SendTarget target,
        Draft draft,
        string text,
        IReadOnlyList<DraftAutoTranslateToken>? autoTranslateTokens
    )
    {
        var state = sessionState;
        if (
            !sender.TrySubmitDraft(state.Session!, target, text, autoTranslateTokens, out var submission, out var error)
        )
        {
            draft.Warning = new SendWarning(state.Session!, target.Key, error);
            return null;
        }

        aiReply.Clear(target.Key);
        draft.Warning = null;
        state.UnassignedWarning = null;
        return submission;
    }

    private void ApplySendWarnings()
    {
        var state = sessionState;
        while (sender.TakeWarning() is { } warning)
        {
            if (!ReferenceEquals(warning.Session, state.Session) || warning.AttachedToMessage)
                continue;

            if (warning.Conversation is { } key)
            {
                if (!state.Drafts.TryGetValue(key, out var draft))
                {
                    draft = new Draft();
                    state.Drafts.Add(key, draft);
                }

                draft.Warning = warning;
            }
            else
            {
                state.UnassignedWarning = warning;
            }
        }
    }
}
