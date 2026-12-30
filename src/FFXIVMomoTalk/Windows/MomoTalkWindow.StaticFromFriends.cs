using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    public void OpenCreateStaticFromFriendsModal()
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
        sessionState.ActiveModal = new CreateStaticFromFriendsModal();
    }

    private void DrawCreateStaticFromFriendsModal(
        CreateStaticFromFriendsModal modal,
        SocialSnapshot snapshot,
        Vector2 winPos,
        Vector2 winSize,
        float scale
    )
    {
        var justOpened = modal.OpenedThisFrame;
        modal.OpenedThisFrame = false;
        var isSaving = modal.IsBusy;
        if (!isSaving && !justOpened && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            CloseStaticModal();
            return;
        }

        if (snapshot.Friends is not null && modal.SelectedFriends.Count > 0)
            modal.SelectedFriends.RemoveWhere(id => !snapshot.Friends.ContainsKey(id));

        var rosterKey =
            modal.SelectedFriends.Count >= 1 && snapshot.Friends is not null
                ? ConversationKey.BuildStaticRosterKey(modal.SelectedFriends.Append(CurrentSession!.ContentId))
                : null;
        StaticGroup? existingStatic =
            rosterKey is not null && snapshot.Statics is not null
                ? snapshot.Statics.GetValueOrDefault(rosterKey)
                : null;
        modal.History.Poll(
            messages,
            CurrentSession!.ContentId,
            existingStatic is null ? rosterKey : null,
            ref modal.NameDraft,
            modal.NameUserEdited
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
        var cardWidth = MathF.Min(426f * scale, MathF.Max(272f * scale, winSize.X - 32f * scale)) * cardScale;
        var headerHeight = 52f * uiScale;
        var footerHeight = 54f * uiScale;
        var outerPad = 12f * uiScale;
        var innerPadX = 14f * uiScale;
        var innerPadY = 12f * uiScale;
        var innerW = MathF.Max(60f * uiScale, cardWidth - (outerPad + innerPadX) * 2f);

        var hintText = Loc.Format(
            "SelectStaticFriendsHint",
            modal.SelectedFriends.Count,
            modal.SelectedFriends.Count + 1
        );
        var hintFontSize = ImGui.GetFontSize() * 0.90f * cardScale;
        var hintSize = ChatVisuals.CalcTextSize(hintText, hintFontSize, innerW);
        var hintGap = 8f * uiScale;

        var searchHeight = 32f * uiScale;
        var searchGap = 8f * uiScale;
        var listBottomGap = 10f * uiScale;

        string? statusText = null;
        var statusIsAlert = false;
        if (existingStatic is not null)
        {
            statusText = Loc.Format("StaticAlreadyExists", existingStatic.Name);
            statusIsAlert = true;
        }
        else if (modal.History.Info is { MessageCount: > 0 } hist)
        {
            statusText = Loc.Format("StaticHistoryReuseNotice", hist.DisplayName, hist.MessageCount);
        }

        ChatVisuals.BannerLayout? statusBanner = statusText is not null
            ? ChatVisuals.MeasureSystemBanner(statusText, innerW, uiScale)
            : null;
        var statusHeight = statusBanner is { } sb ? sb.Height + 6f * uiScale : 0f;

        var labelHeight = ImGui.GetFontSize() * 0.92f * cardScale + 6f * uiScale;
        var inputHeight = 36f * uiScale;
        var errorText = modal.ActionFailed ? Loc.Text("SaveStaticFailed") : null;
        ChatVisuals.BannerLayout? errorBanner = errorText is not null
            ? ChatVisuals.MeasureSystemBanner(errorText, innerW, uiScale)
            : null;
        var errorHeight = errorBanner is { } eb ? eb.Height + 6f * uiScale : 0f;

        var maxCardHeight = MathF.Max(220f * scale, winSize.Y - 28f * scale) * cardScale;
        var fixedContentHeight =
            innerPadY * 2f
            + hintSize.Y
            + hintGap
            + searchHeight
            + searchGap
            + listBottomGap
            + statusHeight
            + labelHeight
            + inputHeight
            + errorHeight;
        var fixedTotalHeight = headerHeight + footerHeight + outerPad * 2f + fixedContentHeight;
        var listBoxHeight = Math.Clamp(maxCardHeight - fixedTotalHeight, 108f * uiScale, 204f * uiScale);
        var innerContentHeight = fixedContentHeight + listBoxHeight;
        var naturalBodyHeight = outerPad * 2f + innerContentHeight;
        var cardHeight = MathF.Min(maxCardHeight, headerHeight + naturalBodyHeight + footerHeight);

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
                Loc.Text("CreateStaticFromFriends"),
                isSaving,
                scale,
                uiScale,
                cardScale,
                eased
            )
        )
        {
            return;
        }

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
                var effectiveInnerW = MathF.Max(60f * uiScale, boxW - innerPadX * 2f);
                var boxPos = new Vector2(bodyOrigin.X + outerPad, bodyOrigin.Y + outerPad);

                bodyDraw.AddRectFilled(
                    boxPos,
                    boxPos + new Vector2(boxW, innerContentHeight),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, eased)),
                    8f * uiScale
                );
                bodyDraw.AddRect(
                    boxPos,
                    boxPos + new Vector2(boxW, innerContentHeight),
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
                    hintFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, eased)),
                    hintText,
                    effectiveInnerW
                );
                cursorY += hintSize.Y + hintGap;

                using (ImRaii.Disabled(isSaving))
                {
                    DrawSearchPill(
                        bodyDraw,
                        "##static-friend-search",
                        Loc.Text("SearchFriends"),
                        ref modal.FriendSearch,
                        new Vector2(leftX, cursorY),
                        new Vector2(effectiveInnerW, searchHeight),
                        uiScale
                    );
                }

                cursorY += searchHeight + searchGap;

                var listBoxPos = new Vector2(leftX, cursorY);
                bodyDraw.AddRectFilled(
                    listBoxPos,
                    listBoxPos + new Vector2(effectiveInnerW, listBoxHeight),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ListBg, eased)),
                    8f * uiScale
                );
                ImGui.SetCursorScreenPos(listBoxPos + new Vector2(6f * uiScale, 4f * uiScale));
                using (
                    var pickerChild = ImRaii.Child(
                        "##static-friends-picker",
                        new Vector2(
                            MathF.Max(20f * uiScale, effectiveInnerW - 12f * uiScale),
                            MathF.Max(20f * uiScale, listBoxHeight - 8f * uiScale)
                        ),
                        false
                    )
                )
                {
                    if (pickerChild)
                        DrawStaticFriendPickerRows(modal, snapshot, isSaving, uiScale);
                }

                cursorY += listBoxHeight + listBottomGap;

                if (statusText is not null && statusBanner is { } statusLayout)
                {
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(boxPos.X, cursorY),
                        boxW,
                        statusText,
                        isAlert: statusIsAlert,
                        uiScale,
                        statusLayout,
                        eased,
                        bgOverride: statusIsAlert ? null : ChatVisuals.OptionNoteBg,
                        textOverride: statusIsAlert ? null : ChatVisuals.Ink
                    );
                    cursorY += statusLayout.Height + 6f * uiScale;
                }

                var labelFontSize = ImGui.GetFontSize() * 0.92f * cardScale;
                ChatVisuals.AddBoldText(
                    bodyDraw,
                    new Vector2(leftX, cursorY),
                    labelFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                    Loc.Text("GroupName"),
                    uiScale
                );
                cursorY += labelHeight;

                enter = DrawStaticNameInput(
                    bodyDraw,
                    leftX,
                    cursorY,
                    effectiveInnerW,
                    inputHeight,
                    isSaving,
                    uiScale,
                    ref modal.NameDraft,
                    ref modal.FocusNameInput,
                    ref modal.NameUserEdited
                );
                cursorY += inputHeight;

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
        ChatVisuals.DrawModalFooterBar(draw, footerPos, cardWidth, footerHeight, 11f * uiScale, uiScale, eased);

        var btnPadX = 16f * uiScale;
        var btnGap = 10f * uiScale;
        var buttonsHeight = 34f * uiScale;
        var btnWidth = MathF.Max(60f * uiScale, (cardWidth - btnPadX * 2f - btnGap) * 0.5f);
        var btnY = footerPos.Y + (footerHeight - buttonsHeight) * 0.5f;
        var cancelPos = new Vector2(footerPos.X + btnPadX, btnY);
        var confirmPos = new Vector2(cancelPos.X + btnWidth + btnGap, btnY);
        var canSubmit =
            !isSaving
            && modal.SelectedFriends.Count >= 1
            && existingStatic is null
            && !string.IsNullOrWhiteSpace(modal.NameDraft)
            && snapshot.Friends is not null;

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
            isSaving ? Loc.Text("Saving") : Loc.Text("Create"),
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
            List<PlayerIdentity> members = [CurrentSession!.Player];
            foreach (var friendId in modal.SelectedFriends)
            {
                if (snapshot.Friends!.TryGetValue(friendId, out var friend))
                    members.Add(friend);
            }

            modal.ActionFailed = false;
            modal.SaveTask = directory.CreateStaticAsync(CurrentSession, members, modal.NameDraft);
            ObserveStoreTask(modal.SaveTask, "Failed to save static group.");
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

    private void DrawStaticFriendPickerRows(
        CreateStaticFromFriendsModal modal,
        SocialSnapshot snapshot,
        bool isSaving,
        float scale
    )
    {
        if (snapshot.Friends is null)
        {
            var pad = 10f * scale;
            var msg = Loc.Text("LoadFriends");
            var msgFontSize = ImGui.GetFontSize() * 0.92f;
            var wrapW = MathF.Max(40f * scale, ImGui.GetContentRegionAvail().X - pad * 2f);
            var msgSize = ChatVisuals.CalcTextSize(msg, msgFontSize, wrapW);
            var origin = ImGui.GetCursorScreenPos();
            ChatVisuals.AddText(
                ImGui.GetWindowDrawList(),
                origin + new Vector2(pad, pad),
                msgFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                msg,
                wrapW
            );
            DrawNativeListButton(
                CurrentSession!,
                ConversationKind.Tell,
                new Vector2(origin.X + pad, origin.Y + pad + msgSize.Y + 8f * scale),
                wrapW,
                scale
            );
            return;
        }

        if (snapshot.Friends.Count == 0)
        {
            DrawListNotice(Loc.Text("FriendsEmpty"), scale);
            return;
        }

        var filtered = snapshot
            .Friends.Values.Where(friend =>
                MatchesFriendSearch(
                    friend,
                    modal.FriendSearch,
                    GetFriendDisplayNote(friend.ContentId),
                    GetFriendTags(friend.ContentId)
                )
            )
            .OrderBy(friend => friend.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(friend => friend.World, StringComparer.OrdinalIgnoreCase)
            .ThenBy(friend => friend.WorldId)
            .ThenBy(friend => friend.ContentId)
            .ToArray();

        if (filtered.Length == 0)
        {
            DrawListNotice(Loc.Text("NoMatchingFriends"), scale);
            return;
        }

        var listDraw = ImGui.GetWindowDrawList();
        var availW = ImGui.GetContentRegionAvail().X;
        var rowH = 36f * scale;
        var boxSize = 16f * scale;
        var avatarSize = 24f * scale;
        var nameFontSize = ImGui.GetFontSize() * 0.94f;
        var worldFontSize = ImGui.GetFontSize() * 0.82f;
        var selectionFull = modal.SelectedFriends.Count >= 7;

        foreach (var friend in filtered)
        {
            var isSelected = modal.SelectedFriends.Contains(friend.ContentId);
            var rowDisabled = isSaving || (!isSelected && selectionFull);
            var rowOrigin = ImGui.GetCursorScreenPos();
            var rowSize = new Vector2(availW, rowH);

            bool clicked;
            using (ImRaii.Disabled(rowDisabled))
                clicked = ImGui.InvisibleButton($"##static-friend-{friend.ContentId:X16}", rowSize);

            var hovered = !rowDisabled && ImGui.IsItemHovered();
            if (ImGui.IsRectVisible(rowOrigin, rowOrigin + rowSize))
            {
                if (hovered)
                {
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                    listDraw.AddRectFilled(
                        rowOrigin,
                        rowOrigin + rowSize,
                        ChatVisuals.Color(isSelected ? ChatVisuals.ThemeSelectedRowBg() : ChatVisuals.MenuHoverBg),
                        6f * scale
                    );
                }
                else if (isSelected)
                {
                    listDraw.AddRectFilled(
                        rowOrigin,
                        rowOrigin + rowSize,
                        ChatVisuals.Color(ChatVisuals.ThemeSelectedRowBg()),
                        6f * scale
                    );
                }

                var hoverBlend = ChatVisuals.UpdateHoverBlend(
                    $"##static-friend-row-{friend.ContentId:X16}",
                    hovered && !rowDisabled,
                    ChatVisuals.MenuHoverTransitionDurationSeconds
                );
                var boxPos = new Vector2(rowOrigin.X + 6f * scale, rowOrigin.Y + (rowH - boxSize) * 0.5f);
                ChatVisuals.DrawCheckbox(listDraw, boxPos, boxSize, isSelected, hoverBlend, rowDisabled, scale);

                var avatarPos = new Vector2(boxPos.X + boxSize + 8f * scale, rowOrigin.Y + (rowH - avatarSize) * 0.5f);
                ChatVisuals.Avatar(listDraw, avatars, friend, avatarPos, avatarSize);

                var worldLabel = string.IsNullOrEmpty(friend.World) ? string.Empty : $"@ {friend.World}";
                var maxWorldW = MathF.Min(96f * scale, availW * 0.32f);
                var worldText = ChatVisuals.TruncateSingleLine(worldLabel, worldFontSize, maxWorldW);
                var worldSize =
                    worldText.Length > 0 ? ChatVisuals.CalcTextSize(worldText, worldFontSize) : Vector2.Zero;
                var worldX = rowOrigin.X + availW - 8f * scale - worldSize.X;
                if (worldText.Length > 0)
                {
                    ChatVisuals.AddText(
                        listDraw,
                        new Vector2(worldX, rowOrigin.Y + (rowH - worldSize.Y) * 0.5f),
                        worldFontSize,
                        ChatVisuals.Color(ChatVisuals.Muted),
                        worldText
                    );
                }

                var nameX = avatarPos.X + avatarSize + 8f * scale;
                var nameRightEdge = worldText.Length > 0 ? worldX - 8f * scale : rowOrigin.X + availW - 8f * scale;
                var maxNameW = MathF.Max(20f * scale, nameRightEdge - nameX);
                var nameText = ChatVisuals.TruncateSingleLine(friend.Name, nameFontSize, maxNameW);
                var nameSize = ChatVisuals.CalcTextSize(nameText, nameFontSize);
                var nameColor = rowDisabled && !isSelected ? ChatVisuals.Muted : GetFriendNameColor(friend.ContentId);
                ChatVisuals.AddText(
                    listDraw,
                    new Vector2(nameX, rowOrigin.Y + (rowH - nameSize.Y) * 0.5f),
                    nameFontSize,
                    ChatVisuals.Color(nameColor),
                    nameText
                );
            }

            if (clicked)
            {
                if (!modal.SelectedFriends.Add(friend.ContentId))
                    modal.SelectedFriends.Remove(friend.ContentId);
            }
        }
    }
}
