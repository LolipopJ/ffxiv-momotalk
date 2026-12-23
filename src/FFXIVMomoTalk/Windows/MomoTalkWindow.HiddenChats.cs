using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void DrawHiddenChatsList(SocialSnapshot snapshot, float scale)
    {
        var state = sessionState;
        DrawSummaryError(scale);

        if (state.HiddenRows.Length == 0)
        {
            if (state.SummariesSync.Failed)
                return;
            var loading = state.SummariesSync.IsQuerying || (!state.HiddenSync.Loaded && state.HiddenSync.IsQuerying);
            DrawListNotice(loading ? Loc.Text("LoadingConversations") : Loc.Text("HiddenChatsEmpty"), scale);
            return;
        }

        var anyMatch = false;
        foreach (var row in state.HiddenRows)
        {
            var conversationDesc = snapshot.RefreshDescriptor(row.Conversation);
            var display = LocalizeChannelName(snapshot, conversationDesc);
            var tag = FormatChannelTag(snapshot, conversationDesc);
            var note = state.Notes.GetValueOrDefault(conversationDesc.Key);
            if (!MatchesChatSearch(snapshot, display, tag, state.HiddenChatsSearch, note))
                continue;

            anyMatch = true;
            var isSelected = state.Selected?.Key == conversationDesc.Key;
            var preview = row.Latest is { } latest
                ? FormatPreview(conversationDesc.Key, latest)
                : Loc.Text("NoMessagesPreview");
            var expiry = TempSessionCoordinator.Expiry(
                conversationDesc,
                state.HiddenTimes.GetValueOrDefault(conversationDesc.Key),
                config.TempConversationRetentionDays
            );
            var expiryText = expiry is { } time
                ? Loc.Format("TempExpiry", DateTimeOffset.FromUnixTimeMilliseconds(time).LocalDateTime)
                : null;
            var nameColor = conversationDesc.Key.TryGetTellContentId(out var tellCid)
                ? GetFriendNameColor(tellCid)
                : GetGroupNameColor(conversationDesc.Key);
            DrawHiddenChatRow(
                display,
                preview,
                tag,
                isSelected,
                conversationDesc.Key.StorageId,
                out var clicked,
                out var restoreClicked,
                out var rightClicked,
                scale,
                nameColor,
                expiryText
            );

            if (restoreClicked)
            {
                RestoreHiddenConversation(snapshot, conversationDesc, openInChats: false);
                continue;
            }

            if (rightClicked)
            {
                state.ContextHiddenConversation = conversationDesc;
                ImGui.OpenPopup("##hidden-chat-row-menu");
            }
            else if (clicked)
            {
                PreviewHiddenConversation(conversationDesc);
            }
        }

        if (!anyMatch)
            DrawListNotice(Loc.Text("NoMatchingChats"), scale);

        using var hiddenMenu = ChatVisuals.BeginContextMenu("##hidden-chat-row-menu", scale);
        if (hiddenMenu.IsOpen && state.ContextHiddenConversation is { } menuConv)
        {
            DrawTempRenameItem(menuConv, scale);
            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-hidden-restore-open",
                    Loc.Text("RestoreAndOpen"),
                    156f * scale,
                    scale
                )
            )
                RestoreHiddenConversation(snapshot, menuConv, openInChats: true);

            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-hidden-delete",
                    Loc.Text("PermanentlyDeleteChat"),
                    156f * scale,
                    scale,
                    danger: true
                )
            )
                OpenDeleteChatModal(menuConv);
        }
    }

    private void DrawHiddenChatRow(
        ConversationDescriptor conversationDesc,
        string? subtitle,
        string trailingTag,
        bool isSelected,
        string storageId,
        out bool clicked,
        out bool restoreClicked,
        out bool rightClicked,
        float scale,
        Vector4? nameColor,
        string? expiryText = null
    )
    {
        var origin = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var rowHeight = 60f * scale;
        var size = new Vector2(width, rowHeight);
        var padX = 12f * scale;
        var restoreSize = 26f * scale;
        var restoreGap = 6f * scale;
        var rowBtnWidth = MathF.Max(1f, width - padX - restoreSize - restoreGap);

        clicked = ImGui.InvisibleButton($"##hidden-chat-{storageId}", new Vector2(rowBtnWidth, rowHeight));
        var rowHovered = ImGui.IsItemHovered();
        var rowRightClicked = rowHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right);

        var restorePos = new Vector2(
            origin.X + width - padX - restoreSize,
            origin.Y + (rowHeight - restoreSize) * 0.5f
        );
        ImGui.SetCursorScreenPos(restorePos);
        restoreClicked = ImGui.InvisibleButton($"##restore-hidden-{storageId}", new Vector2(restoreSize));
        var restoreHovered = ImGui.IsItemHovered();
        var restoreActive = ImGui.IsItemActive();
        var restoreRightClicked = restoreHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right);

        rightClicked = rowRightClicked || restoreRightClicked;

        ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + rowHeight));
        ImGui.Dummy(Vector2.Zero);

        if (restoreHovered)
            ChatVisuals.SetTooltip(Loc.Text("RestoreToChats"));

        if (!ImGui.IsRectVisible(origin, origin + size))
            return;

        var draw = ImGui.GetWindowDrawList();
        if (isSelected || rowHovered || restoreHovered)
            draw.AddRectFilled(origin, origin + size, ChatVisuals.Color(ChatVisuals.ListHover));

        draw.AddLine(
            new Vector2(origin.X, origin.Y + rowHeight - 1f),
            new Vector2(origin.X + width, origin.Y + rowHeight - 1f),
            ChatVisuals.Color(ChatVisuals.Divider),
            1f
        );

        draw.PushClipRect(origin, origin + size, true);

        var avatarSize = 40f * scale;
        var avatarPos = origin + new Vector2(padX, (rowHeight - avatarSize) * 0.5f);
        if (conversationDesc.ToTellPeer() is { } peer)
            ChatVisuals.Avatar(draw, avatars, peer, avatarPos, avatarSize);
        else
        {
            var avatarBg = GetGroupAvatarColor(conversationDesc.Key, conversationDesc.DisplayName);
            ChatVisuals.GroupAvatar(
                draw,
                conversationDesc.Key.Kind,
                avatarPos,
                avatarSize,
                avatarBg,
                icon: GetGroupAvatarIcon(conversationDesc.Key),
                iconColor: GetGroupAvatarIconColor(conversationDesc.Key)
            );
        }

        var restoreBg =
            restoreActive ? ChatVisuals.ModalButtonActive
            : restoreHovered ? ChatVisuals.ModalButtonHover
            : ChatVisuals.White;
        draw.AddRectFilled(restorePos, restorePos + new Vector2(restoreSize), ChatVisuals.Color(restoreBg), 6f * scale);
        if (restoreHovered || restoreActive)
        {
            draw.AddRect(
                restorePos,
                restorePos + new Vector2(restoreSize),
                ChatVisuals.Color(ChatVisuals.ModalButtonBorder),
                6f * scale,
                ImDrawFlags.None,
                MathF.Max(1f, scale)
            );
        }

        var restoreIconCol = restoreHovered || restoreActive ? ChatVisuals.Ink : ChatVisuals.SystemText;
        ChatVisuals.DrawRestoreIcon(
            draw,
            restorePos + new Vector2(restoreSize * 0.5f),
            14f * scale,
            ChatVisuals.Color(restoreIconCol),
            MathF.Max(1.4f, 1.5f * scale)
        );

        var tagFontSize = ImGui.GetFontSize() * 0.84f;
        var maxTagWidth = MathF.Min(78f * scale, width * 0.24f);
        var tagText = ChatVisuals.TruncateSingleLine(trailingTag, tagFontSize, maxTagWidth);
        var tagSize = ChatVisuals.CalcTextSize(tagText, tagFontSize);
        var tagX = restorePos.X - restoreGap - tagSize.X;
        var tagY = origin.Y + (rowHeight - tagSize.Y) * 0.5f;
        if (tagText.Length > 0)
            ChatVisuals.AddText(
                draw,
                new Vector2(tagX, tagY),
                tagFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                tagText
            );

        var textLeft = avatarPos.X + avatarSize + 10f * scale;
        var rightEdge = tagText.Length > 0 ? tagX - 8f * scale : restorePos.X - restoreGap;
        var textWidth = MathF.Max(20f * scale, rightEdge - textLeft);
        var nameFontSize = ImGui.GetFontSize() * 1.04f;
        var nameText = ChatVisuals.TruncateSingleLine(conversationDesc.DisplayName, nameFontSize, textWidth);
        var nameSize = ChatVisuals.CalcTextSize(nameText, nameFontSize);

        var titleColor = ChatVisuals.Color(nameColor ?? ChatVisuals.Ink);
        if (!string.IsNullOrEmpty(subtitle))
        {
            var subFontSize = ImGui.GetFontSize() * 0.88f;
            var subText = ChatVisuals.TruncateSingleLine(subtitle, subFontSize, textWidth);
            if (!string.IsNullOrEmpty(expiryText) && rowHovered)
            {
                using var tooltip = ChatVisuals.BeginTooltip();
                ImGui.TextUnformatted(subtitle);
                ImGui.TextUnformatted(string.Empty);
                ImGui.TextColored(ChatVisuals.AlertText, expiryText);
            }
            var subSize = ChatVisuals.CalcTextSize(subText, subFontSize);
            var lineGap = 3f * scale;
            var blockY = origin.Y + (rowHeight - nameSize.Y - subSize.Y - lineGap) * 0.5f;
            ChatVisuals.AddBoldText(draw, new Vector2(textLeft, blockY), nameFontSize, titleColor, nameText, scale);
            ChatVisuals.AddText(
                draw,
                new Vector2(textLeft, blockY + nameSize.Y + lineGap),
                subFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                subText
            );
        }
        else
        {
            var nameY = origin.Y + (rowHeight - nameSize.Y) * 0.5f;
            ChatVisuals.AddBoldText(draw, new Vector2(textLeft, nameY), nameFontSize, titleColor, nameText, scale);
        }

        draw.PopClipRect();
    }

    private void PreviewHiddenConversation(ConversationDescriptor conversationDesc)
    {
        activeTab = NavTab.HiddenChats;
        SelectConversation(conversationDesc);
    }

    private void RestoreHiddenConversation(
        SocialSnapshot snapshot,
        ConversationDescriptor conversationDesc,
        bool openInChats
    )
    {
        var state = sessionState;
        if (state.Session is null)
            return;

        if (openInChats)
        {
            OpenConversation(conversationDesc);
            return;
        }

        UnhideConversation(conversationDesc.Key);
        if (state.Selected?.Key == conversationDesc.Key)
        {
            state.ClearConversationSelection();
            ResetCompletionState();
        }

        Reorder(snapshot);
    }

    private void OpenDeleteChatModal(ConversationDescriptor conversationDesc)
    {
        if (CurrentSession is null || HasPendingStaticModalTask)
            return;

        CommitActiveNote();
        CloseColorPicker();
        CloseSettings(immediate: true);
        ResetCompletionState();
        sessionState.ClearComposerFocus();
        sessionState.ActiveModal = new DeleteChatModal(conversationDesc);
    }

    private void DrawDeleteChatModal(
        DeleteChatModal modal,
        SocialSnapshot snapshot,
        Vector2 winPos,
        Vector2 winSize,
        float scale
    )
    {
        var justOpened = modal.OpenedThisFrame;
        modal.OpenedThisFrame = false;

        var isDeleting = modal.IsBusy;
        if (!isDeleting && !justOpened && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            CloseStaticModal();
            return;
        }

        var conv = modal.Target;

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
        var cardWidth = MathF.Min(380f * scale, MathF.Max(270f * scale, winSize.X - 36f * scale));
        var headerHeight = 50f * scale;
        var padX = 22f * scale;
        var padTop = 16f * scale;
        var padBottom = 20f * scale;
        var innerW = MathF.Max(80f * scale, cardWidth - padX * 2f);

        var displayName = LocalizeChannelName(snapshot, snapshot.RefreshDescriptor(conv)).DisplayName;
        var bodyText = Loc.Format("PermanentlyDeleteChatConfirm", displayName);
        var bodyFontSize = ImGui.GetFontSize() * 0.96f;
        var bodySize = ChatVisuals.CalcTextSize(bodyText, bodyFontSize, innerW);

        var errorText = modal.ActionFailed ? Loc.Text("PermanentlyDeleteChatFailed") : null;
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
        if (
            !BeginStaticModalCard(
                draw,
                winPos,
                winSize,
                cardPos,
                cardSize,
                headerHeight,
                Loc.Text("PermanentlyDeleteChat"),
                isDeleting,
                scale
            )
        )
            return;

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
                enabled: !isDeleting,
                scale
            )
        )
        {
            CloseStaticModal();
            return;
        }

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##static-modal-confirm",
                isDeleting ? Loc.Text("Deleting") : Loc.Text("Delete"),
                confirmPos,
                new Vector2(btnWidth, buttonsHeight),
                primary: true,
                enabled: !isDeleting,
                scale,
                danger: true
            )
        )
        {
            modal.ActionFailed = false;
            var active = CurrentSession!;
            sender.InvalidateConversation(active, conv.Key);
            modal.DeleteTask = messages.DeleteConversationAsync(active.ContentId, conv.Key);
            ObserveStoreTask(modal.DeleteTask, "Failed to delete conversation.");
            return;
        }

        var inCard = ImGui.IsMouseHoveringRect(cardPos, cardPos + cardSize);
        if (
            !isDeleting
            && !justOpened
            && !inCard
            && ImGui.IsWindowHovered()
            && ImGui.IsMouseClicked(ImGuiMouseButton.Left)
        )
            CloseStaticModal();
    }

    private void CompletePermanentDeleteChat(SocialSnapshot snapshot, ConversationDescriptor conversationDesc)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        sender.InvalidateConversation(active, conversationDesc.Key);
        UnhideConversation(conversationDesc.Key);

        aiReply.Clear(conversationDesc.Key);
        chatTranslation.ClearTranslationState(conversationDesc.Key);
        state.Drafts.Remove(conversationDesc.Key);
        if (state.Selected?.Key == conversationDesc.Key)
        {
            state.ClearConversationSelection();
            ResetCompletionState();
        }

        state.Summaries = state.Summaries.Where(row => row.Conversation.Key != conversationDesc.Key).ToArray();
        state.SummariesSync.MarkLocalMutation();
        Reorder(snapshot);
    }
}
