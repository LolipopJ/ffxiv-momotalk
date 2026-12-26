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
        if (CurrentSession is null)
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
        if (chat.Key.IsTemporary && ChatVisuals.ContextMenuItem("##rename-temp", Loc.Text("RenameGroup"), width, scale))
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
        if (sessionState.ActiveModal is { IsBusy: false })
            sessionState.ActiveModal = null;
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
        }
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
        var headerHeight = 50f * scale;
        var padX = 22f * scale;
        var padTop = 16f * scale;
        var padBottom = 20f * scale;
        var renameHintFontSize = ImGui.GetFontSize() * 0.80f;
        var renameHintText = rename?.Temporary != null ? Loc.Text("TempRenameHint") : null;
        var desiredCardWidth = 380f * scale;
        if (renameHintText is not null)
            desiredCardWidth = MathF.Max(
                desiredCardWidth,
                ChatVisuals.CalcTextSize(renameHintText, renameHintFontSize).X + padX * 2f
            );
        var cardWidth = MathF.Min(desiredCardWidth, MathF.Max(270f * scale, winSize.X - 36f * scale));
        var innerW = MathF.Max(80f * scale, cardWidth - padX * 2f);

        var rosterListHeight = 0f;
        var rosterHeaderHeight = 0f;
        if (create is not null)
        {
            rosterHeaderHeight = ImGui.GetFontSize() * 0.92f + 8f * scale;
            var rowH = 30f * scale;
            var rowsCount = (create.Party.Members.Count + 1) / 2;
            rosterListHeight = MathF.Min(132f * scale, rowsCount * rowH + 8f * scale) + 12f * scale;
        }

        var historyText = create?.History.Info is { MessageCount: > 0 } hist
            ? Loc.Format("StaticHistoryReuseNotice", hist.DisplayName, hist.MessageCount)
            : null;
        ChatVisuals.BannerLayout? historyBanner = historyText is not null
            ? ChatVisuals.MeasureSystemBanner(historyText, innerW, scale)
            : null;
        var historyHeight = historyBanner is { } hb ? hb.Height + 6f * scale : 0f;

        var labelHeight = ImGui.GetFontSize() * 0.92f + 6f * scale;
        var inputHeight = 36f * scale;
        var renameHintGap = 6f * scale;
        var renameHintHeight = renameHintText is not null ? renameHintGap + renameHintFontSize : 0f;
        var errorText = modal.ActionFailed ? Loc.Text("SaveStaticFailed") : null;
        ChatVisuals.BannerLayout? errorBanner = errorText is not null
            ? ChatVisuals.MeasureSystemBanner(errorText, innerW, scale)
            : null;
        var errorHeight = errorBanner is { } eb ? eb.Height + 6f * scale : 0f;
        var buttonsHeight = 34f * scale;
        var buttonsTopGap = 16f * scale;

        var cardHeight =
            headerHeight
            + padTop
            + rosterHeaderHeight
            + rosterListHeight
            + historyHeight
            + labelHeight
            + inputHeight
            + renameHintHeight
            + errorHeight
            + buttonsTopGap
            + buttonsHeight
            + padBottom;
        cardHeight = MathF.Min(cardHeight, MathF.Max(220f * scale, winSize.Y - 28f * scale));

        var cardSize = new Vector2(cardWidth, cardHeight);
        var cardPos = winPos + (winSize - cardSize) * 0.5f;
        var title = isCreate ? Loc.Text("CreateStaticGroup") : Loc.Text("RenameGroup");
        if (!BeginStaticModalCard(draw, winPos, winSize, cardPos, cardSize, headerHeight, title, isSaving, scale))
            return;

        var cursorY = cardPos.Y + headerHeight + padTop;
        var leftX = cardPos.X + padX;
        var labelFontSize = ImGui.GetFontSize() * 0.92f;

        if (create is not null)
        {
            var party = create.Party;
            ChatVisuals.AddBoldText(
                draw,
                new Vector2(leftX, cursorY),
                labelFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                Loc.Format("PartyMembers", party.Members.Count),
                scale
            );
            cursorY += rosterHeaderHeight;

            var listBoxH = MathF.Max(34f * scale, rosterListHeight - 12f * scale);
            var listBoxPos = new Vector2(leftX, cursorY);
            draw.AddRectFilled(
                listBoxPos,
                listBoxPos + new Vector2(innerW, listBoxH),
                ChatVisuals.Color(ChatVisuals.ListBg),
                8f * scale
            );
            ImGui.SetCursorScreenPos(listBoxPos + new Vector2(8f * scale, 4f * scale));
            using (
                var rosterChild = ImRaii.Child(
                    "##static-modal-roster",
                    new Vector2(
                        MathF.Max(20f * scale, innerW - 16f * scale),
                        MathF.Max(20f * scale, listBoxH - 8f * scale)
                    ),
                    false
                )
            )
            {
                if (rosterChild)
                    DrawMemberGrid(party.Members, scale);
            }

            cursorY += rosterListHeight;
        }

        if (historyText is not null && historyBanner is { } histLayout)
        {
            ChatVisuals.DrawSystemBanner(
                draw,
                new Vector2(cardPos.X, cursorY),
                cardWidth,
                historyText,
                isAlert: false,
                scale,
                histLayout,
                bgOverride: ChatVisuals.PartyBannerBg,
                textOverride: ChatVisuals.BadgeText
            );
            cursorY += histLayout.Height + 6f * scale;
        }

        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            labelFontSize,
            ChatVisuals.Color(ChatVisuals.Ink),
            Loc.Text("GroupName"),
            scale
        );
        cursorY += labelHeight;

        var enter = create is not null
            ? DrawStaticNameInput(
                draw,
                leftX,
                cursorY,
                innerW,
                inputHeight,
                isSaving,
                scale,
                ref create.NameDraft,
                ref create.FocusNameInput,
                ref create.NameUserEdited
            )
            : DrawStaticNameInput(
                draw,
                leftX,
                cursorY,
                innerW,
                inputHeight,
                isSaving,
                scale,
                ref rename!.NameDraft,
                ref rename.FocusNameInput
            );
        cursorY += inputHeight;

        if (renameHintText is not null)
        {
            cursorY += renameHintGap;
            var visibleHint = ChatVisuals.TruncateSingleLine(renameHintText, renameHintFontSize, innerW);
            ChatVisuals.AddText(
                draw,
                new Vector2(leftX, cursorY),
                renameHintFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                visibleHint
            );
            if (
                visibleHint != renameHintText
                && ImGui.IsMouseHoveringRect(
                    new Vector2(leftX, cursorY),
                    new Vector2(leftX + innerW, cursorY + renameHintFontSize)
                )
            )
                ChatVisuals.SetTooltip(renameHintText);
            cursorY += renameHintFontSize;
        }

        if (errorText is not null && errorBanner is { } errLayout)
        {
            cursorY += 6f * scale;
            ChatVisuals.DrawSystemBanner(
                draw,
                new Vector2(cardPos.X, cursorY),
                cardWidth,
                errorText,
                isAlert: true,
                scale,
                errLayout
            );
            cursorY += errLayout.Height;
        }

        cursorY += buttonsTopGap;
        var btnGap = 10f * scale;
        var btnWidth = (innerW - btnGap) * 0.5f;
        var cancelPos = new Vector2(leftX, cursorY);
        var confirmPos = new Vector2(leftX + btnWidth + btnGap, cursorY);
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
                scale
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
            scale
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
                        ObserveStoreTask(
                            social.TempSessions.Rename(CurrentSession!.ContentId, current, rename.NameDraft),
                            "Failed to rename temporary chat."
                        );
                }
                CloseStaticModal();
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
        var cardWidth = MathF.Min(380f * scale, MathF.Max(270f * scale, winSize.X - 36f * scale));
        var headerHeight = 50f * scale;
        var padX = 22f * scale;
        var padTop = 16f * scale;
        var padBottom = 20f * scale;
        var innerW = MathF.Max(80f * scale, cardWidth - padX * 2f);

        var bodyFontSize = ImGui.GetFontSize() * 0.96f;
        var bodySize = ChatVisuals.CalcTextSize(bodyText, bodyFontSize, innerW);

        ChatVisuals.BannerLayout? errorBanner = errorText is not null
            ? ChatVisuals.MeasureSystemBanner(errorText, innerW, scale)
            : null;
        var errorHeight = errorBanner is { } eb ? eb.Height + 6f * scale : 0f;
        var buttonsHeight = 34f * scale;
        var buttonsTopGap = 16f * scale;

        var cardHeight = headerHeight + padTop + bodySize.Y + errorHeight + buttonsTopGap + buttonsHeight + padBottom;
        cardHeight = MathF.Min(cardHeight, MathF.Max(180f * scale, winSize.Y - 28f * scale));

        var cardSize = new Vector2(cardWidth, cardHeight);
        var cardPos = winPos + (winSize - cardSize) * 0.5f;
        if (!BeginStaticModalCard(draw, winPos, winSize, cardPos, cardSize, headerHeight, title, isBusy, scale))
            return false;

        var cursorY = cardPos.Y + headerHeight + padTop;
        var leftX = cardPos.X + padX;
        ChatVisuals.AddText(
            draw,
            new Vector2(leftX, cursorY),
            bodyFontSize,
            ChatVisuals.Color(ChatVisuals.Ink),
            bodyText,
            innerW
        );
        cursorY += bodySize.Y;

        if (errorText is not null && errorBanner is { } errLayout)
        {
            cursorY += 6f * scale;
            ChatVisuals.DrawSystemBanner(
                draw,
                new Vector2(cardPos.X, cursorY),
                cardWidth,
                errorText,
                isAlert: true,
                scale,
                errLayout
            );
            cursorY += errLayout.Height;
        }

        cursorY += buttonsTopGap;
        var btnGap = 10f * scale;
        var btnWidth = (innerW - btnGap) * 0.5f;
        var cancelPos = new Vector2(leftX, cursorY);
        var confirmPos = new Vector2(leftX + btnWidth + btnGap, cursorY);

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##static-modal-cancel",
                Loc.Text("Cancel"),
                cancelPos,
                new Vector2(btnWidth, buttonsHeight),
                primary: false,
                enabled: !isBusy,
                scale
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
                primary: true,
                enabled: !isBusy,
                scale,
                danger: dangerConfirm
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
        float scale
    )
    {
        draw.AddRectFilled(winPos, winPos + winSize, ChatVisuals.Color(ChatVisuals.ModalBackdrop), 10f * scale);

        var cardRounding = 11f * scale;
        draw.AddRectFilled(
            cardPos + new Vector2(0, 2f * scale),
            cardPos + cardSize + new Vector2(0, 2f * scale),
            ChatVisuals.Color(ChatVisuals.Shadow),
            cardRounding
        );
        draw.AddRectFilled(cardPos, cardPos + cardSize, ChatVisuals.Color(ChatVisuals.White), cardRounding);
        draw.AddRect(
            cardPos,
            cardPos + cardSize,
            ChatVisuals.Color(ChatVisuals.ModalDivider),
            cardRounding,
            ImDrawFlags.None,
            MathF.Max(1f, scale)
        );

        var closeSize = 28f * scale;
        var closeMargin = 14f * scale;
        var titleFontSize = ImGui.GetFontSize() * 1.18f;
        var maxTitleW = MathF.Max(60f * scale, cardSize.X - (closeMargin + closeSize + 8f * scale) * 2f);
        var visibleTitle = ChatVisuals.TruncateSingleLine(title, titleFontSize, maxTitleW);
        var titleSize = ChatVisuals.CalcTextSize(visibleTitle, titleFontSize);
        var titlePos = new Vector2(
            cardPos.X + (cardSize.X - titleSize.X) * 0.5f,
            cardPos.Y + (headerHeight - titleSize.Y) * 0.5f
        );
        ChatVisuals.AddBoldText(draw, titlePos, titleFontSize, ChatVisuals.Color(ChatVisuals.Ink), visibleTitle, scale);

        var closePos = new Vector2(
            cardPos.X + cardSize.X - closeMargin - closeSize,
            cardPos.Y + (headerHeight - closeSize) * 0.5f
        );
        ImGui.SetCursorScreenPos(closePos);
        bool closeClicked;
        using (ImRaii.Disabled(disableClose))
            closeClicked = ImGui.InvisibleButton("##static-modal-close", new Vector2(closeSize));
        if (closeClicked)
        {
            CloseStaticModal();
            return false;
        }

        var closeHovered = !disableClose && ImGui.IsItemHovered();
        if (closeHovered)
            draw.AddRectFilled(
                closePos,
                closePos + new Vector2(closeSize),
                ChatVisuals.Color(ChatVisuals.ListHover),
                6f * scale
            );
        ChatVisuals.DrawCloseIcon(
            draw,
            closePos + new Vector2(closeSize * 0.5f),
            14f * scale,
            ChatVisuals.Color(closeHovered ? ChatVisuals.Ink : ChatVisuals.Muted),
            MathF.Max(1.6f, 1.8f * scale)
        );

        var dividerY = cardPos.Y + headerHeight;
        draw.AddLine(
            new Vector2(cardPos.X, dividerY),
            new Vector2(cardPos.X + cardSize.X, dividerY),
            ChatVisuals.Color(ChatVisuals.ModalDivider),
            MathF.Max(1f, scale)
        );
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
