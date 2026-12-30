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

        var hiddenKey = new ChatsListCacheKey(
            state.HiddenRows,
            snapshot,
            state.HiddenChatsSearch,
            state.NotesVersion,
            state.FriendTagsVersion,
            Loc.Culture,
            DiscordSyncEnabled: false,
            DiscordSyncRevision: 0L
        );
        if (state.HiddenChatsListCache is not { } hiddenCache || hiddenCache.Key != hiddenKey)
        {
            var filteredHidden = new List<CachedChatRow>(state.HiddenRows.Length);
            foreach (var row in state.HiddenRows)
            {
                var conversationDesc = snapshot.RefreshDescriptor(row.Conversation);
                var display = LocalizeChannelName(snapshot, conversationDesc);
                var tag = FormatChannelTag(snapshot, conversationDesc);
                var note = state.Notes.GetValueOrDefault(conversationDesc.Key);
                if (!MatchesChatSearch(snapshot, display, tag, state.HiddenChatsSearch, note))
                    continue;

                var preview = row.Latest is { } latest
                    ? FormatPreview(conversationDesc.Key, latest)
                    : Loc.Text("NoMessagesPreview");
                filteredHidden.Add(new CachedChatRow(conversationDesc, display, tag, preview));
            }

            hiddenCache = new ChatsListCache(hiddenKey, filteredHidden.ToArray());
            state.HiddenChatsListCache = hiddenCache;
        }

        var visibleHidden = hiddenCache.FilteredRows;
        if (visibleHidden.Length == 0)
        {
            DrawListNotice(Loc.Text("NoMatchingChats"), scale);
        }
        else
        {
            var rowHeight = ListRowHeight(scale);
            var (start, end) = ComputeVisibleRowRange(visibleHidden.Length, rowHeight);
            var hiddenMenuOpen = ImGui.IsPopupOpen("##hidden-chat-row-menu");
            if (start > 0)
                ImGui.Dummy(new Vector2(0f, start * rowHeight));

            for (var i = start; i < end; i++)
            {
                var cached = visibleHidden[i];
                var conversationDesc = cached.ConversationDesc;
                var isSelected = state.Selected?.Key == conversationDesc.Key;
                var isContextTarget = hiddenMenuOpen && state.ContextHiddenConversation?.Key == conversationDesc.Key;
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
                    cached.Display,
                    cached.Subtitle,
                    cached.Tag,
                    isSelected,
                    conversationDesc.Key.StorageId,
                    out var clicked,
                    out var restoreClicked,
                    out var rightClicked,
                    scale,
                    nameColor,
                    expiryText,
                    contextMenuOpen: isContextTarget
                );

                if (restoreClicked)
                {
                    RestoreHiddenConversation(snapshot, conversationDesc, openInChats: false);
                    continue;
                }

                if (rightClicked)
                {
                    state.ContextHiddenConversation = conversationDesc;
                    if (conversationDesc.ToTellPeer() is { } peer)
                    {
                        var peerFriend = ResolvePlayerFriend(snapshot, peer);
                        state.ContextHiddenPlayerIntegrations = CapturePlayerMenuIntegrations(
                            peerFriend ?? peer,
                            isFriend: peerFriend is not null,
                            allowTravel: false
                        );
                    }
                    else
                    {
                        state.ContextHiddenPlayerIntegrations = default;
                    }

                    ImGui.OpenPopup("##hidden-chat-row-menu");
                }
                else if (clicked)
                {
                    PreviewHiddenConversation(conversationDesc);
                }
            }

            if (end < visibleHidden.Length)
                ImGui.Dummy(new Vector2(0f, (visibleHidden.Length - end) * rowHeight));
        }

        using var hiddenMenu = ChatVisuals.BeginContextMenu("##hidden-chat-row-menu", scale);
        if (hiddenMenu.IsOpen && state.ContextHiddenConversation is { } menuConv)
        {
            var tellPeer = state.ContextHiddenPlayerIntegrations.Player;
            var menuWidth = 156f * scale;
            if (menuConv.Key.IsTemporary)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("RenameGroup"), scale, hasIcon: true);
            menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("RestoreAndOpen"), scale, hasIcon: true);
            menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("PermanentlyDeleteChat"), scale, hasIcon: true);
            if (tellPeer is not null)
                menuWidth = MeasurePlayerIntegrationMenuWidth(state.ContextHiddenPlayerIntegrations, menuWidth, scale);

            DrawTempRenameItem(menuConv, scale, menuWidth);
            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-hidden-restore-open",
                    Loc.Text("RestoreAndOpen"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.Restore
                )
            )
                RestoreHiddenConversation(snapshot, menuConv, openInChats: true);

            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-hidden-delete",
                    Loc.Text("PermanentlyDeleteChat"),
                    menuWidth,
                    scale,
                    danger: true,
                    icon: ContextMenuIcon.Delete
                )
            )
                OpenDeleteChatModal(menuConv);

            if (tellPeer is not null)
            {
                DrawPlayerIntegrationMenuSections(
                    state.ContextHiddenPlayerIntegrations,
                    hasPreviousSection: true,
                    menuWidth,
                    scale
                );
            }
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
        string? expiryText = null,
        bool contextMenuOpen = false
    )
    {
        var origin = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var rowHeight = ListRowHeight(scale);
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
        if (rowHovered || restoreHovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        rightClicked = rowRightClicked || restoreRightClicked;

        ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + rowHeight));
        ImGui.Dummy(Vector2.Zero);

        if (restoreHovered)
            ChatVisuals.SetTooltip(Loc.Text("RestoreToChats"));

        if (!ImGui.IsRectVisible(origin, origin + size))
            return;

        var draw = ImGui.GetWindowDrawList();
        var highlight = ChatVisuals.UpdateRowHighlight(
            $"##hidden-chat-{storageId}",
            isSelected || contextMenuOpen,
            rowHovered || restoreHovered
        );
        if (highlight > 0.001f)
        {
            var bg = Vector4.Lerp(ChatVisuals.ListBg, ChatVisuals.ListHover, highlight);
            draw.AddRectFilled(origin, origin + size, ChatVisuals.Color(bg));
        }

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

        var restoreVtxStart = draw.VtxBuffer.Size;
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
        ChatVisuals.ApplyPressScale(
            draw,
            restoreVtxStart,
            restorePos + new Vector2(restoreSize * 0.5f),
            ChatVisuals.UpdatePressScale($"##restore-hidden-{storageId}", enabled: true, restoreActive)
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
            ClearConversationSelection();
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
        var conv = modal.Target;
        var displayName = LocalizeChannelName(snapshot, snapshot.RefreshDescriptor(conv)).DisplayName;
        if (
            DrawDangerConfirmModal(
                modal,
                Loc.Text("PermanentlyDeleteChat"),
                Loc.Format("PermanentlyDeleteChatConfirm", displayName),
                modal.ActionFailed ? Loc.Text("PermanentlyDeleteChatFailed") : null,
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
            sender.InvalidateConversation(active, conv.Key);
            modal.DeleteTask = messages.DeleteConversationAsync(active.ContentId, conv.Key);
            ObserveStoreTask(modal.DeleteTask, "Failed to delete conversation.");
        }
    }

    private void CompletePermanentDeleteChat(SocialSnapshot snapshot, ConversationDescriptor conversationDesc)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        sender.InvalidateConversation(active, conversationDesc.Key);
        if (conversationDesc.Key.IsTemporary)
        {
            CleanupTempConversationMetadata(active.ContentId, conversationDesc.Key, directory as SocialDirectory);
        }
        else
        {
            UnhideConversation(conversationDesc.Key);
            DeleteDiscordSyncBinding(active.ContentId, conversationDesc.Key);
        }

        aiReply.Clear(conversationDesc.Key);
        chatTranslation.ClearTranslationState(conversationDesc.Key);
        state.Drafts.Remove(conversationDesc.Key);
        if (state.Selected?.Key == conversationDesc.Key)
        {
            ClearConversationSelection();
            ResetCompletionState();
        }

        state.Summaries = state.Summaries.Where(row => row.Conversation.Key != conversationDesc.Key).ToArray();
        state.SummariesSync.MarkLocalMutation();
        Reorder(snapshot);
    }

    private void CleanupTempConversationMetadata(ulong owner, ConversationKey key, SocialDirectory? social)
    {
        if (social is null)
        {
            UnhideConversation(key);
            DeleteDiscordSyncBinding(owner, key);
            return;
        }

        var state = sessionState;
        state.Hidden.Remove(key);
        state.HiddenTimes.Remove(key);
        if (state.Pinned.Remove(new PinKey(PinScope.Chat, key)))
            state.PinnedVersion++;
        var write = social.TempSessions.DeleteMetadata(owner, key);
        ObserveStoreTask(write, "Failed to clean up temporary conversation metadata.");
        state.HiddenSync.TrackWrite(write);
        state.PinnedSync.TrackWrite(write);
    }

    private void DeleteDiscordSyncBinding(ulong owner, ConversationKey key)
    {
        if (discordSyncStore is null || discordSyncStore.IsIncompatibleFor(owner))
            return;

        ObserveStoreTask(
            discordSyncStore.DeleteAsync(owner, key),
            "Failed to delete Discord sync binding for deleted conversation."
        );
    }
}
