using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private bool IsStaticModalOpen => sessionState.ActiveModal is not null;

    private bool HasPendingStaticModalTask => sessionState.ActiveModal?.IsBusy == true;

    public void OpenCreateStaticModal(ActiveParty party)
    {
        CommitActiveNote();
        CloseColorPicker();
        OpenImmediate();
        CloseSettings(immediate: true);
        SyncSession(directory.Current.Session);
        if (CurrentSession is null || HasPendingStaticModalTask)
            return;

        ResetCompletionState();
        sessionState.ClearComposerFocus();
        sessionState.ActiveModal = new CreateStaticFromPartyModal(party);
    }

    public void OpenStaticConversation(StaticGroup group)
    {
        CommitActiveNote();
        CloseColorPicker();
        OpenImmediate();
        CloseSettings(immediate: true);
        CloseStaticModal();
        SyncSession(directory.Current.Session);
        if (CurrentSession is null || HasPendingStaticModalTask)
            return;

        OpenConversation(group.ToDescriptor());
    }

    public void OpenDisbandStaticModal(StaticGroup group)
    {
        CommitActiveNote();
        CloseColorPicker();
        OpenImmediate();
        CloseSettings(immediate: true);
        SyncSession(directory.Current.Session);
        if (CurrentSession is null || HasPendingStaticModalTask)
            return;

        ResetCompletionState();
        sessionState.ClearComposerFocus();
        sessionState.ActiveModal = new DisbandStaticModal(group);
    }

    private void DrawTempRenameItem(ConversationDescriptor chat, float scale, float width)
    {
        if (
            chat.Key.IsTemporary
            && ChatVisuals.ContextMenuItem(
                "##rename-temp",
                Loc.Text("RenameGroup"),
                width,
                scale,
                icon: ContextMenuIcon.Rename
            )
        )
            OpenRenameStaticModal(chat.Key.StableKey, chat.IsCustomNamed ? chat.DisplayName : string.Empty, chat);
    }

    private void OpenRenameStaticModal(string stableKey, string currentName, ConversationDescriptor? temporary = null)
    {
        if (CurrentSession is null || HasPendingStaticModalTask)
            return;

        CommitActiveNote();
        CloseColorPicker();
        CloseSettings(immediate: true);
        ResetCompletionState();
        sessionState.ClearComposerFocus();
        sessionState.ActiveModal = new RenameStaticModal(stableKey, currentName) { Temporary = temporary };
    }

    private void CloseStaticModal()
    {
        if (sessionState.ActiveModal is { IsBusy: false } modal)
        {
            if (modal is DiscordSyncModal syncModal)
                syncModal.CancelTest();
            sessionState.ActiveModal = null;
        }
    }

    private void UpdateStaticModal(SocialSnapshot snapshot)
    {
        switch (sessionState.ActiveModal)
        {
            case CreateStaticFromPartyModal create when create.SaveTask is { IsCompleted: true } completed:
                create.SaveTask = null;
                if (completed.IsCompletedSuccessfully && completed.Result is { } savedFromParty)
                {
                    CloseStaticModal();
                    OpenConversation(savedFromParty.ToDescriptor());
                }
                else
                {
                    _ = completed.Exception;
                    create.ActionFailed = true;
                    create.FocusNameInput = true;
                }
                break;

            case RenameStaticModal rename when rename.SaveTask is { IsCompleted: true } completed:
                rename.SaveTask = null;
                if (completed.IsCompletedSuccessfully && completed.Result is not null)
                {
                    CloseStaticModal();
                }
                else
                {
                    _ = completed.Exception;
                    rename.ActionFailed = true;
                    rename.FocusNameInput = true;
                }
                break;

            case CreateStaticFromFriendsModal createFriends
                when createFriends.SaveTask is { IsCompleted: true } completed:
                createFriends.SaveTask = null;
                if (completed.IsCompletedSuccessfully && completed.Result is { } savedFromFriends)
                {
                    CloseStaticModal();
                    OpenConversation(savedFromFriends.ToDescriptor());
                }
                else
                {
                    _ = completed.Exception;
                    createFriends.ActionFailed = true;
                    createFriends.FocusNameInput = true;
                }
                break;

            case DisbandStaticModal disband when disband.DisbandTask is { IsCompleted: true } done:
                disband.DisbandTask = null;
                if (done.IsCompletedSuccessfully && done.Result)
                {
                    CloseStaticModal();
                }
                else
                {
                    _ = done.Exception;
                    disband.ActionFailed = true;
                }
                break;

            case DeleteChatModal delete when delete.DeleteTask is { IsCompleted: true } completed:
                delete.DeleteTask = null;
                if (completed.IsCompletedSuccessfully)
                {
                    var target = delete.Target;
                    CloseStaticModal();
                    CompletePermanentDeleteChat(snapshot, target);
                }
                else
                {
                    _ = completed.Exception;
                    delete.ActionFailed = true;
                }
                break;

            case DeleteMessageModal deleteMsg when deleteMsg.DeleteTask is { IsCompleted: true } completed:
                deleteMsg.DeleteTask = null;
                if (completed.IsCompletedSuccessfully)
                {
                    var convKey = deleteMsg.Conversation;
                    var messageIds = deleteMsg.MessageIds;
                    var conversationPruned = completed.Result.ConversationPruned;
                    CloseStaticModal();
                    CompleteDeleteMessage(snapshot, convKey, messageIds, conversationPruned);
                }
                else
                {
                    _ = completed.Exception;
                    deleteMsg.ActionFailed = true;
                }
                break;

            case DiscordSyncModal syncModal:
                UpdateDiscordSyncModal(syncModal);
                break;
        }
    }

    private void DrawStaticModalOverlay(SocialSnapshot snapshot, Vector2 winPos, Vector2 winSize, float scale)
    {
        switch (sessionState.ActiveModal)
        {
            case CreateStaticFromPartyModal create:
                DrawCreateOrRenameStaticModal(create, rename: null, winPos, winSize, scale);
                break;
            case RenameStaticModal rename:
                DrawCreateOrRenameStaticModal(create: null, rename, winPos, winSize, scale);
                break;
            case CreateStaticFromFriendsModal createFriends:
                DrawCreateStaticFromFriendsModal(createFriends, snapshot, winPos, winSize, scale);
                break;
            case DisbandStaticModal disband:
                DrawDisbandStaticModal(disband, winPos, winSize, scale);
                break;
            case DeleteChatModal delete:
                DrawDeleteChatModal(delete, snapshot, winPos, winSize, scale);
                break;
            case DeleteMessageModal deleteMsg:
                DrawDeleteMessageModal(deleteMsg, winPos, winSize, scale);
                break;
            case CrossDcTravelModal crossDc:
                DrawCrossDcTravelModal(crossDc, winPos, winSize, scale);
                break;
            case DiscordSyncModal syncModal:
                DrawDiscordSyncModal(syncModal, winPos, winSize, scale);
                break;
        }
    }

    private const float StaticModalTransitionDuration = 0.20f;

    private static float EvaluateStaticModalAnim(
        StaticModal modal,
        float scale,
        out float cardScale,
        out float cardOffsetY,
        out float uiScale
    )
    {
        var dt = MathF.Max(0.0001f, ImGui.GetIO().DeltaTime);
        modal.AnimProgress = MathF.Min(1f, modal.AnimProgress + dt / StaticModalTransitionDuration);
        var eased = modal.AnimProgress * modal.AnimProgress * (3f - 2f * modal.AnimProgress);
        cardScale = Lerp(0.96f, 1f, eased);
        cardOffsetY = Lerp(8f * scale, 0f, eased);
        uiScale = scale * cardScale;
        return eased;
    }

    private void DrawCreateOrRenameStaticModal(
        CreateStaticFromPartyModal? create,
        RenameStaticModal? rename,
        Vector2 winPos,
        Vector2 winSize,
        float scale
    )
    {
        var modal = (StaticModal)(create ?? (object)rename!);
        var justOpened = modal.OpenedThisFrame;
        modal.OpenedThisFrame = false;
        var isCreate = create is not null;
        var isSaving = modal.IsBusy;
        if (!isSaving && !justOpened && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            CloseStaticModal();
            return;
        }

        if (!isCreate && string.IsNullOrEmpty(rename!.StableKey))
        {
            CloseStaticModal();
            return;
        }

        if (isCreate)
            create!.History.Poll(
                messages,
                CurrentSession!.ContentId,
                create.Party.RosterKey,
                ref create.NameDraft,
                create.NameUserEdited
            );

        var eased = EvaluateStaticModalAnim(modal, scale, out var cardScale, out var cardOffsetY, out var uiScale);

        ImGui.SetCursorScreenPos(winPos);
        using var pad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var overlay = ImRaii.Child(
            "##static-modal-overlay",
            winSize,
            false,
            ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse
        );
        if (!overlay)
            return;

        var draw = ImGui.GetWindowDrawList();
        var headerHeight = 52f * uiScale;
        var footerHeight = 54f * uiScale;
        var outerPad = 12f * uiScale;
        var innerPadX = 14f * uiScale;
        var innerPadTop = 14f * uiScale;
        var innerPadBottom = 14f * uiScale;
        var renameHintFontSize = ImGui.GetFontSize() * 0.80f * cardScale;
        var renameHintText = rename?.Temporary != null ? Loc.Text("TempRenameHint") : null;
        var desiredCardWidth = 396f * scale;
        if (renameHintText is not null)
            desiredCardWidth = MathF.Max(
                desiredCardWidth,
                ChatVisuals.CalcTextSize(renameHintText, ImGui.GetFontSize() * 0.80f).X + (outerPad + innerPadX) * 2f
            );
        var cardWidth = MathF.Min(desiredCardWidth, MathF.Max(272f * scale, winSize.X - 32f * scale)) * cardScale;
        var sectionWidth = MathF.Max(80f * uiScale, cardWidth - outerPad * 2f);
        var innerW = MathF.Max(60f * uiScale, sectionWidth - innerPadX * 2f);

        var rosterListHeight = 0f;
        var rosterHeaderHeight = 0f;
        if (create is not null)
        {
            rosterHeaderHeight = ImGui.GetFontSize() * 0.92f * cardScale + 8f * uiScale;
            var rowH = 30f * uiScale;
            var rowsCount = (create.Party.Members.Count + 1) / 2;
            rosterListHeight = MathF.Min(132f * uiScale, rowsCount * rowH + 8f * uiScale) + 12f * uiScale;
        }

        var historyText = create?.History.Info is { MessageCount: > 0 } hist
            ? Loc.Format("StaticHistoryReuseNotice", hist.DisplayName, hist.MessageCount)
            : null;
        ChatVisuals.BannerLayout? historyBanner = historyText is not null
            ? ChatVisuals.MeasureSystemBanner(historyText, innerW, uiScale)
            : null;
        var historyHeight = historyBanner is { } hb ? hb.Height + 6f * uiScale : 0f;

        var labelHeight = ImGui.GetFontSize() * 0.92f * cardScale + 6f * uiScale;
        var inputHeight = 36f * uiScale;
        var renameHintGap = 6f * uiScale;
        var renameHintHeight = renameHintText is not null ? renameHintGap + renameHintFontSize : 0f;
        var errorText = modal.ActionFailed ? Loc.Text("SaveStaticFailed") : null;
        ChatVisuals.BannerLayout? errorBanner = errorText is not null
            ? ChatVisuals.MeasureSystemBanner(errorText, innerW, uiScale)
            : null;
        var errorHeight = errorBanner is { } eb ? eb.Height + 6f * uiScale : 0f;

        var innerContentHeight =
            innerPadTop
            + rosterHeaderHeight
            + rosterListHeight
            + historyHeight
            + labelHeight
            + inputHeight
            + renameHintHeight
            + errorHeight
            + innerPadBottom;
        var naturalBodyHeight = outerPad * 2f + innerContentHeight;
        var maxCardHeight = MathF.Max(190f * scale, winSize.Y - 28f * scale) * cardScale;
        var cardHeight = MathF.Min(headerHeight + naturalBodyHeight + footerHeight, maxCardHeight);

        var cardSize = new Vector2(cardWidth, cardHeight);
        var cardPos = winPos + (winSize - cardSize) * 0.5f + new Vector2(0f, cardOffsetY);
        var title = isCreate ? Loc.Text("CreateStaticGroup") : Loc.Text("RenameGroup");
        if (
            !BeginStaticModalCard(
                draw,
                winPos,
                winSize,
                cardPos,
                cardSize,
                headerHeight,
                title,
                isSaving,
                scale,
                uiScale,
                cardScale,
                eased
            )
        )
            return;

        var bodyPos = new Vector2(cardPos.X, cardPos.Y + headerHeight);
        var bodySize = new Vector2(cardWidth, MathF.Max(48f * uiScale, cardHeight - headerHeight - footerHeight));
        var enter = false;

        ImGui.SetCursorScreenPos(bodyPos);
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.Alpha, eased))
        using (var body = ImRaii.Child("##static-modal-body", bodySize, false, ImGuiWindowFlags.NoBackground))
        {
            if (body)
            {
                var bodyDraw = ImGui.GetWindowDrawList();
                var bodyOrigin = ImGui.GetCursorScreenPos();
                var scrollReserve = naturalBodyHeight > bodySize.Y + 0.5f ? ImGui.GetStyle().ScrollbarSize : 0f;
                var availW = MathF.Max(120f * uiScale, cardWidth - scrollReserve);
                var boxW = MathF.Max(80f * uiScale, availW - outerPad * 2f);
                var boxPos = new Vector2(bodyOrigin.X + outerPad, bodyOrigin.Y + outerPad);
                var boxSize = new Vector2(boxW, innerContentHeight);
                var effectiveInnerW = MathF.Max(60f * uiScale, boxW - innerPadX * 2f);

                bodyDraw.AddRectFilled(
                    boxPos,
                    boxPos + boxSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, eased)),
                    8f * uiScale
                );
                bodyDraw.AddRect(
                    boxPos,
                    boxPos + boxSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.InputBorder, eased)),
                    8f * uiScale,
                    ImDrawFlags.None,
                    MathF.Max(1f, uiScale)
                );

                var leftX = boxPos.X + innerPadX;
                var cursorY = boxPos.Y + innerPadTop;
                var labelFontSize = ImGui.GetFontSize() * 0.92f * cardScale;

                if (create is not null)
                {
                    var party = create.Party;
                    ChatVisuals.AddBoldText(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        labelFontSize,
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, eased)),
                        Loc.Format("PartyMembers", party.Members.Count),
                        uiScale
                    );
                    cursorY += rosterHeaderHeight;

                    var listBoxH = MathF.Max(34f * uiScale, rosterListHeight - 12f * uiScale);
                    var listBoxPos = new Vector2(leftX, cursorY);
                    bodyDraw.AddRectFilled(
                        listBoxPos,
                        listBoxPos + new Vector2(effectiveInnerW, listBoxH),
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ListBg, eased)),
                        8f * uiScale
                    );
                    ImGui.SetCursorScreenPos(listBoxPos + new Vector2(8f * uiScale, 4f * uiScale));
                    using (
                        var rosterChild = ImRaii.Child(
                            "##static-modal-roster",
                            new Vector2(
                                MathF.Max(20f * uiScale, effectiveInnerW - 16f * uiScale),
                                MathF.Max(20f * uiScale, listBoxH - 8f * uiScale)
                            ),
                            false
                        )
                    )
                    {
                        if (rosterChild)
                            DrawMemberGrid(party.Members, uiScale);
                    }

                    cursorY += rosterListHeight;
                }

                if (historyText is not null && historyBanner is { } histLayout)
                {
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(boxPos.X, cursorY),
                        boxW,
                        historyText,
                        isAlert: false,
                        uiScale,
                        histLayout,
                        eased,
                        bgOverride: ChatVisuals.OptionNoteBg,
                        textOverride: ChatVisuals.Ink
                    );
                    cursorY += histLayout.Height + 6f * uiScale;
                }

                ChatVisuals.AddBoldText(
                    bodyDraw,
                    new Vector2(leftX, cursorY),
                    labelFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                    Loc.Text("GroupName"),
                    uiScale
                );
                cursorY += labelHeight;

                enter = create is not null
                    ? DrawStaticNameInput(
                        bodyDraw,
                        leftX,
                        cursorY,
                        effectiveInnerW,
                        inputHeight,
                        isSaving,
                        uiScale,
                        ref create.NameDraft,
                        ref create.FocusNameInput,
                        ref create.NameUserEdited
                    )
                    : DrawStaticNameInput(
                        bodyDraw,
                        leftX,
                        cursorY,
                        effectiveInnerW,
                        inputHeight,
                        isSaving,
                        uiScale,
                        ref rename!.NameDraft,
                        ref rename.FocusNameInput
                    );
                cursorY += inputHeight;

                if (renameHintText is not null)
                {
                    cursorY += renameHintGap;
                    var visibleHint = ChatVisuals.TruncateSingleLine(
                        renameHintText,
                        renameHintFontSize,
                        effectiveInnerW
                    );
                    ChatVisuals.AddText(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        renameHintFontSize,
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, eased)),
                        visibleHint
                    );
                    if (
                        visibleHint != renameHintText
                        && ImGui.IsMouseHoveringRect(
                            new Vector2(leftX, cursorY),
                            new Vector2(leftX + effectiveInnerW, cursorY + renameHintFontSize)
                        )
                    )
                        ChatVisuals.SetTooltip(renameHintText);
                    cursorY += renameHintFontSize;
                }

                if (errorText is not null && errorBanner is { } errLayout)
                {
                    cursorY += 6f * uiScale;
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(boxPos.X, cursorY),
                        boxW,
                        errorText,
                        isAlert: true,
                        uiScale,
                        errLayout,
                        eased
                    );
                }

                ImGui.SetCursorScreenPos(bodyOrigin);
                ImGui.Dummy(new Vector2(availW, naturalBodyHeight));
            }
        }

        var footerPos = new Vector2(cardPos.X, cardPos.Y + cardHeight - footerHeight);
        var cardRounding = 11f * uiScale;
        ChatVisuals.DrawModalFooterBar(draw, footerPos, cardWidth, footerHeight, cardRounding, uiScale, eased);

        var btnPadX = 16f * uiScale;
        var btnGap = 10f * uiScale;
        var buttonsHeight = 34f * uiScale;
        var btnWidth = MathF.Max(60f * uiScale, (cardWidth - btnPadX * 2f - btnGap) * 0.5f);
        var btnY = footerPos.Y + (footerHeight - buttonsHeight) * 0.5f;
        var cancelPos = new Vector2(footerPos.X + btnPadX, btnY);
        var confirmPos = new Vector2(cancelPos.X + btnWidth + btnGap, btnY);
        var draft = create is not null ? create.NameDraft : rename!.NameDraft;
        var canSubmit = !isSaving && (rename?.Temporary != null || !string.IsNullOrWhiteSpace(draft));

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##static-modal-cancel",
                Loc.Text("Cancel"),
                cancelPos,
                new Vector2(btnWidth, buttonsHeight),
                primary: false,
                enabled: !isSaving,
                uiScale,
                alpha: eased
            )
        )
        {
            CloseStaticModal();
            return;
        }

        var confirmClicked = ChatVisuals.DrawModalButton(
            draw,
            "##static-modal-confirm",
            isSaving ? Loc.Text("Saving")
                : isCreate ? Loc.Text("Create")
                : Loc.Text("Save"),
            confirmPos,
            new Vector2(btnWidth, buttonsHeight),
            primary: true,
            enabled: canSubmit,
            uiScale,
            alpha: eased,
            loading: isSaving
        );

        if (canSubmit && (confirmClicked || enter))
        {
            modal.ActionFailed = false;
            if (create is not null)
            {
                create.SaveTask = directory.CreateStaticAsync(CurrentSession!, create.Party, create.NameDraft);
                ObserveStoreTask(create.SaveTask, "Failed to save static group.");
            }
            else if (rename?.Temporary is { } temp)
            {
                if (directory is SocialDirectory social)
                {
                    var snapshot = directory.Current;
                    var current =
                        snapshot.TempParty?.Key == temp.Key ? snapshot.TempParty
                        : snapshot.TempAlliance?.Key == temp.Key ? snapshot.TempAlliance
                        : social.TempSessions.DeferredChat?.Key == temp.Key ? social.TempSessions.DeferredChat
                        : sessionState.Summaries.FirstOrDefault(row => row.Conversation.Key == temp.Key)?.Conversation;
                    if (current is not null)
                    {
                        ObserveStoreTask(
                            social.TempSessions.Rename(CurrentSession!.ContentId, current, rename.NameDraft),
                            "Failed to rename temporary chat."
                        );
                        CloseStaticModal();
                    }
                    else
                    {
                        rename.ActionFailed = true;
                        rename.FocusNameInput = true;
                    }
                }
                else
                {
                    rename.ActionFailed = true;
                    rename.FocusNameInput = true;
                }
            }
            else
            {
                rename!.SaveTask = directory.RenameStaticAsync(CurrentSession!, rename.StableKey, rename.NameDraft);
                ObserveStoreTask(rename.SaveTask, "Failed to save static group.");
            }
            return;
        }

        var inCard = ImGui.IsMouseHoveringRect(cardPos, cardPos + cardSize);
        if (
            !isSaving
            && !justOpened
            && !inCard
            && ImGui.IsWindowHovered()
            && ImGui.IsMouseClicked(ImGuiMouseButton.Left)
        )
            CloseStaticModal();
    }

    private void DrawDisbandStaticModal(DisbandStaticModal modal, Vector2 winPos, Vector2 winSize, float scale)
    {
        var group = modal.Group;
        if (
            DrawDangerConfirmModal(
                modal,
                Loc.Text("DisbandStatic"),
                Loc.Format("DisbandStaticConfirm", group.Name),
                modal.ActionFailed ? Loc.Text("DisbandStaticFailed") : null,
                Loc.Text("Disband"),
                Loc.Text("Disbanding"),
                winPos,
                winSize,
                scale
            )
        )
        {
            modal.ActionFailed = false;
            modal.DisbandTask = directory.DisbandStaticAsync(CurrentSession!, group.StableKey);
            ObserveStoreTask(modal.DisbandTask, "Failed to disband static group.");
        }
    }

    private bool DrawDangerConfirmModal(
        StaticModal modal,
        string title,
        string bodyText,
        string? errorText,
        string confirmLabel,
        string busyLabel,
        Vector2 winPos,
        Vector2 winSize,
        float scale,
        bool dangerConfirm = true
    )
    {
        var justOpened = modal.OpenedThisFrame;
        modal.OpenedThisFrame = false;

        var isBusy = modal.IsBusy;
        if (!isBusy && !justOpened && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            CloseStaticModal();
            return false;
        }

        var eased = EvaluateStaticModalAnim(modal, scale, out var cardScale, out var cardOffsetY, out var uiScale);

        ImGui.SetCursorScreenPos(winPos);
        using var pad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var overlay = ImRaii.Child(
            "##static-modal-overlay",
            winSize,
            false,
            ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse
        );
        if (!overlay)
            return false;

        var draw = ImGui.GetWindowDrawList();
        var cardWidth = MathF.Min(396f * scale, MathF.Max(272f * scale, winSize.X - 32f * scale)) * cardScale;
        var headerHeight = 52f * uiScale;
        var footerHeight = 54f * uiScale;
        var outerPad = 12f * uiScale;
        var innerPadX = 14f * uiScale;
        var innerPadY = 14f * uiScale;
        var innerW = MathF.Max(60f * uiScale, cardWidth - (outerPad + innerPadX) * 2f);

        var bodyFontSize = ImGui.GetFontSize() * 0.96f * cardScale;
        var bodyTextSize = ChatVisuals.CalcTextSize(bodyText, bodyFontSize, innerW);

        ChatVisuals.BannerLayout? errorBanner = errorText is not null
            ? ChatVisuals.MeasureSystemBanner(errorText, innerW, uiScale)
            : null;
        var errorHeight = errorBanner is { } eb ? eb.Height + 6f * uiScale : 0f;
        var innerContentHeight = innerPadY * 2f + bodyTextSize.Y + errorHeight;
        var naturalBodyHeight = outerPad * 2f + innerContentHeight;

        var maxCardHeight = MathF.Max(180f * scale, winSize.Y - 28f * scale) * cardScale;
        var cardHeight = MathF.Min(headerHeight + naturalBodyHeight + footerHeight, maxCardHeight);

        var cardSize = new Vector2(cardWidth, cardHeight);
        var cardPos = winPos + (winSize - cardSize) * 0.5f + new Vector2(0f, cardOffsetY);
        if (
            !BeginStaticModalCard(
                draw,
                winPos,
                winSize,
                cardPos,
                cardSize,
                headerHeight,
                title,
                isBusy,
                scale,
                uiScale,
                cardScale,
                eased
            )
        )
            return false;

        var bodyPos = new Vector2(cardPos.X, cardPos.Y + headerHeight);
        var bodySize = new Vector2(cardWidth, MathF.Max(40f * uiScale, cardHeight - headerHeight - footerHeight));

        ImGui.SetCursorScreenPos(bodyPos);
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.Alpha, eased))
        using (var body = ImRaii.Child("##static-modal-body", bodySize, false, ImGuiWindowFlags.NoBackground))
        {
            if (body)
            {
                var bodyDraw = ImGui.GetWindowDrawList();
                var bodyOrigin = ImGui.GetCursorScreenPos();
                var scrollReserve = naturalBodyHeight > bodySize.Y + 0.5f ? ImGui.GetStyle().ScrollbarSize : 0f;
                var availW = MathF.Max(120f * uiScale, cardWidth - scrollReserve);
                var boxW = MathF.Max(80f * uiScale, availW - outerPad * 2f);
                var effectiveInnerW = MathF.Max(60f * uiScale, boxW - innerPadX * 2f);
                var boxTextSize = ChatVisuals.CalcTextSize(bodyText, bodyFontSize, effectiveInnerW);
                var boxH = innerPadY * 2f + boxTextSize.Y + errorHeight;
                var boxPos = new Vector2(bodyOrigin.X + outerPad, bodyOrigin.Y + outerPad);

                bodyDraw.AddRectFilled(
                    boxPos,
                    boxPos + new Vector2(boxW, boxH),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, eased)),
                    8f * uiScale
                );
                bodyDraw.AddRect(
                    boxPos,
                    boxPos + new Vector2(boxW, boxH),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.InputBorder, eased)),
                    8f * uiScale,
                    ImDrawFlags.None,
                    MathF.Max(1f, uiScale)
                );

                var leftX = boxPos.X + innerPadX;
                var cursorY = boxPos.Y + innerPadY;
                ChatVisuals.AddText(
                    bodyDraw,
                    new Vector2(leftX, cursorY),
                    bodyFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                    bodyText,
                    effectiveInnerW
                );
                cursorY += boxTextSize.Y;

                if (errorText is not null && errorBanner is { } errLayout)
                {
                    cursorY += 6f * uiScale;
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(boxPos.X, cursorY),
                        boxW,
                        errorText,
                        isAlert: true,
                        uiScale,
                        errLayout,
                        eased
                    );
                }

                ImGui.SetCursorScreenPos(bodyOrigin);
                ImGui.Dummy(new Vector2(availW, outerPad * 2f + boxH));
            }
        }

        var footerPos = new Vector2(cardPos.X, cardPos.Y + cardHeight - footerHeight);
        ChatVisuals.DrawModalFooterBar(draw, footerPos, cardWidth, footerHeight, 11f * uiScale, uiScale, eased);

        var btnPadX = 16f * uiScale;
        var btnGap = 10f * uiScale;
        var buttonsHeight = 34f * uiScale;
        var btnWidth = MathF.Max(60f * uiScale, (cardWidth - btnPadX * 2f - btnGap) * 0.5f);
        var btnY = footerPos.Y + (footerHeight - buttonsHeight) * 0.5f;
        var cancelPos = new Vector2(footerPos.X + btnPadX, btnY);
        var confirmPos = new Vector2(cancelPos.X + btnWidth + btnGap, btnY);

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##static-modal-cancel",
                Loc.Text("Cancel"),
                cancelPos,
                new Vector2(btnWidth, buttonsHeight),
                primary: false,
                enabled: !isBusy,
                uiScale,
                alpha: eased
            )
        )
        {
            CloseStaticModal();
            return false;
        }

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##static-modal-confirm",
                isBusy ? busyLabel : confirmLabel,
                confirmPos,
                new Vector2(btnWidth, buttonsHeight),
                primary: !dangerConfirm,
                enabled: !isBusy,
                uiScale,
                alpha: eased,
                danger: dangerConfirm,
                loading: isBusy
            )
        )
        {
            return true;
        }

        var inCard = ImGui.IsMouseHoveringRect(cardPos, cardPos + cardSize);
        if (!isBusy && !justOpened && !inCard && ImGui.IsWindowHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            CloseStaticModal();

        return false;
    }

    private bool BeginStaticModalCard(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        Vector2 cardPos,
        Vector2 cardSize,
        float headerHeight,
        string title,
        bool disableClose,
        float windowScale,
        float uiScale,
        float fontScale,
        float alpha
    )
    {
        ChatVisuals.DrawModalBackdrop(draw, winPos, winSize, 10f * windowScale, alpha);
        ChatVisuals.DrawModalCardShell(
            draw,
            cardPos,
            cardSize,
            11f * uiScale,
            uiScale,
            alpha,
            ChatVisuals.ModalInsetBg
        );
        ChatVisuals.DrawModalHeaderBand(
            draw,
            cardPos,
            cardSize.X,
            headerHeight,
            title,
            "##static-modal-close",
            closeEnabled: !disableClose,
            uiScale,
            fontScale,
            alpha,
            out _,
            out var closeClicked
        );
        if (closeClicked)
        {
            CloseStaticModal();
            return false;
        }

        return true;
    }

    private static bool DrawStaticNameInput(
        ImDrawListPtr draw,
        float leftX,
        float cursorY,
        float innerW,
        float inputHeight,
        bool disabled,
        float scale,
        ref string nameDraft,
        ref bool focusNameInput
    )
    {
        var unusedEdited = false;
        return DrawStaticNameInput(
            draw,
            leftX,
            cursorY,
            innerW,
            inputHeight,
            disabled,
            scale,
            ref nameDraft,
            ref focusNameInput,
            ref unusedEdited
        );
    }

    private static bool DrawStaticNameInput(
        ImDrawListPtr draw,
        float leftX,
        float cursorY,
        float innerW,
        float inputHeight,
        bool disabled,
        float scale,
        ref string nameDraft,
        ref bool focusNameInput,
        ref bool nameUserEdited
    )
    {
        var inputPos = new Vector2(leftX, cursorY);
        var inputSize = new Vector2(innerW, inputHeight);
        var inputRounding = 8f * scale;
        draw.AddRectFilled(inputPos, inputPos + inputSize, ChatVisuals.Color(ChatVisuals.White), inputRounding);

        var inputPadY = MathF.Max(2f, (inputHeight - ImGui.GetFontSize()) * 0.5f);
        ImGui.SetCursorScreenPos(new Vector2(inputPos.X + 10f * scale, inputPos.Y));
        bool enter;
        var previousDraft = nameDraft;
        using (ImRaii.Disabled(disabled))
        using (ImRaii.PushColor(ImGuiCol.FrameBg, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Vector4.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f))
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(2f * scale, inputPadY)))
        {
            if (focusNameInput)
            {
                ImGui.SetKeyboardFocusHere();
                focusNameInput = false;
            }

            ImGui.SetNextItemWidth(MathF.Max(40f * scale, innerW - 20f * scale));
            enter = ImGui.InputTextWithHint(
                "##static-name-input",
                Loc.Text("EnterGroupName"),
                ref nameDraft,
                64,
                ImGuiInputTextFlags.EnterReturnsTrue
            );
        }

        if (nameDraft != previousDraft)
            nameUserEdited = true;

        var inputActive = ImGui.IsItemActive();
        draw.AddRect(
            inputPos,
            inputPos + inputSize,
            ChatVisuals.Color(inputActive ? ChatVisuals.InputFocus : ChatVisuals.InputBorder),
            inputRounding,
            ImDrawFlags.None,
            MathF.Max(1.5f, 1.8f * scale)
        );
        return enter;
    }

    private void DrawMemberGrid(IReadOnlyList<PlayerIdentity> members, float scale)
    {
        var availW = ImGui.GetContentRegionAvail().X;
        var twoCols = availW >= 240f * scale;
        var colGap = 10f * scale;
        var colW = twoCols ? (availW - colGap) * 0.5f : availW;
        var rowH = 30f * scale;
        var avatarSize = 22f * scale;
        var fontSize = ImGui.GetFontSize() * 0.90f;
        var draw = ImGui.GetWindowDrawList();

        for (var i = 0; i < members.Count; i += twoCols ? 2 : 1)
        {
            var origin = ImGui.GetCursorScreenPos();
            var rowSize = new Vector2(availW, rowH);
            if (ImGui.IsRectVisible(origin, origin + rowSize))
            {
                DrawMemberCell(draw, members[i], origin, colW, rowH, avatarSize, fontSize, scale);
                if (twoCols && i + 1 < members.Count)
                    DrawMemberCell(
                        draw,
                        members[i + 1],
                        origin + new Vector2(colW + colGap, 0),
                        colW,
                        rowH,
                        avatarSize,
                        fontSize,
                        scale
                    );
            }

            ImGui.Dummy(rowSize);
        }
    }

    private void DrawMemberCell(
        ImDrawListPtr draw,
        PlayerIdentity member,
        Vector2 origin,
        float width,
        float height,
        float avatarSize,
        float fontSize,
        float scale
    )
    {
        var avatarPos = new Vector2(origin.X, origin.Y + (height - avatarSize) * 0.5f);
        ChatVisuals.Avatar(draw, avatars, member, avatarPos, avatarSize);

        var textX = avatarPos.X + avatarSize + 7f * scale;
        var maxTextW = MathF.Max(20f * scale, origin.X + width - textX);
        var label = ChatVisuals.TruncateSingleLine(member.Name, fontSize, maxTextW);
        var textSize = ChatVisuals.CalcTextSize(label, fontSize);
        var nameColor =
            member.ContentId != CurrentSession?.ContentId ? GetFriendNameColor(member.ContentId) : ChatVisuals.Ink;
        ChatVisuals.AddText(
            draw,
            new Vector2(textX, origin.Y + (height - textSize.Y) * 0.5f),
            fontSize,
            ChatVisuals.Color(nameColor),
            label
        );
    }
}
