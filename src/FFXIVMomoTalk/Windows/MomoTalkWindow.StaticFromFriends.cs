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
        CommitPendingColor();
        OpenImmediate();
        CloseSettings(immediate: true);
        SyncSession(directory.Current.Session);
        if (session is null || HasPendingStaticModalTask)
            return;

        ClearComposerFocus();

        staticModalMode = StaticModalMode.CreateFromFriends;
        createStaticParty = null;
        renameStaticKey = null;
        disbandStaticGroup = null;
        deleteChatTarget = null;
        staticNameDraft = string.Empty;
        staticFriendSelection.Clear();
        staticFriendSearch = string.Empty;
        staticHistoryQueryKey = null;
        staticHistoryQuery = null;
        staticHistoryInfo = null;
        staticNameUserEdited = false;
        staticSaveFailed = false;
        staticModalOpenedThisFrame = true;
        focusStaticNameInput = false;
    }

    private void DrawCreateStaticFromFriendsModal(SocialSnapshot snapshot, Vector2 winPos, Vector2 winSize, float scale)
    {
        var justOpened = staticModalOpenedThisFrame;
        staticModalOpenedThisFrame = false;
        if (staticSave is { IsCompleted: true } completed)
        {
            staticSave = null;
            if (completed.IsCompletedSuccessfully && completed.Result is { } saved)
            {
                CloseStaticModal();
                OpenConversation(saved.ToDescriptor());
                return;
            }

            staticSaveFailed = true;
            focusStaticNameInput = true;
        }

        var isSaving = staticSave is not null;
        if (!isSaving && !justOpened && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            CloseStaticModal();
            return;
        }

        if (snapshot.Friends is not null && staticFriendSelection.Count > 0)
            staticFriendSelection.RemoveWhere(id => !snapshot.Friends.ContainsKey(id));

        var rosterKey =
            staticFriendSelection.Count >= 1 && snapshot.Friends is not null
                ? ConversationKey.BuildStaticRosterKey(staticFriendSelection.Append(session!.ContentId))
                : null;
        StaticGroup? existingStatic =
            rosterKey is not null && snapshot.Statics is not null
                ? snapshot.Statics.GetValueOrDefault(rosterKey)
                : null;
        PollStaticHistoryInfo(existingStatic is null ? rosterKey : null);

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
        var cardWidth = MathF.Min(410f * scale, MathF.Max(270f * scale, winSize.X - 36f * scale));
        var headerHeight = 50f * scale;
        var padX = 22f * scale;
        var padTop = 14f * scale;
        var padBottom = 18f * scale;
        var innerW = MathF.Max(80f * scale, cardWidth - padX * 2f);

        var hintText = Loc.Format(
            "SelectStaticFriendsHint",
            staticFriendSelection.Count,
            staticFriendSelection.Count + 1
        );
        var hintFontSize = ImGui.GetFontSize() * 0.90f;
        var hintSize = ChatVisuals.CalcTextSize(hintText, hintFontSize, innerW);
        var hintGap = 8f * scale;

        var searchHeight = 32f * scale;
        var searchGap = 8f * scale;
        var listBottomGap = 10f * scale;

        string? statusText = null;
        var statusIsAlert = false;
        if (existingStatic is not null)
        {
            statusText = Loc.Format("StaticAlreadyExists", existingStatic.Name);
            statusIsAlert = true;
        }
        else if (staticHistoryInfo is { MessageCount: > 0 } hist)
        {
            statusText = Loc.Format("StaticHistoryReuseNotice", hist.DisplayName, hist.MessageCount);
        }

        ChatVisuals.BannerLayout? statusBanner = statusText is not null
            ? ChatVisuals.MeasureSystemBanner(statusText, innerW, scale)
            : null;
        var statusHeight = statusBanner is { } sb ? sb.Height + 6f * scale : 0f;

        var labelHeight = ImGui.GetFontSize() * 0.92f + 6f * scale;
        var inputHeight = 36f * scale;
        var errorText = staticSaveFailed ? Loc.Text("SaveStaticFailed") : null;
        ChatVisuals.BannerLayout? errorBanner = errorText is not null
            ? ChatVisuals.MeasureSystemBanner(errorText, innerW, scale)
            : null;
        var errorHeight = errorBanner is { } eb ? eb.Height + 6f * scale : 0f;
        var buttonsHeight = 34f * scale;
        var buttonsTopGap = 14f * scale;

        var maxCardHeight = MathF.Max(220f * scale, winSize.Y - 28f * scale);
        var fixedHeight =
            headerHeight
            + padTop
            + hintSize.Y
            + hintGap
            + searchHeight
            + searchGap
            + listBottomGap
            + statusHeight
            + labelHeight
            + inputHeight
            + errorHeight
            + buttonsTopGap
            + buttonsHeight
            + padBottom;
        var listBoxHeight = MathF.Min(216f * scale, MathF.Max(36f * scale, maxCardHeight - fixedHeight));
        var cardHeight = MathF.Min(maxCardHeight, fixedHeight + listBoxHeight);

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
                Loc.Text("CreateStaticFromFriends"),
                isSaving,
                scale
            )
        )
        {
            return;
        }

        var cursorY = cardPos.Y + headerHeight + padTop;
        var leftX = cardPos.X + padX;

        ChatVisuals.AddText(
            draw,
            new Vector2(leftX, cursorY),
            hintFontSize,
            ChatVisuals.Color(ChatVisuals.Muted),
            hintText,
            innerW
        );
        cursorY += hintSize.Y + hintGap;

        using (ImRaii.Disabled(isSaving))
        {
            DrawSearchPill(
                draw,
                "##static-friend-search",
                Loc.Text("SearchFriends"),
                ref staticFriendSearch,
                new Vector2(leftX, cursorY),
                new Vector2(innerW, searchHeight),
                scale
            );
        }

        cursorY += searchHeight + searchGap;

        var listBoxPos = new Vector2(leftX, cursorY);
        draw.AddRectFilled(
            listBoxPos,
            listBoxPos + new Vector2(innerW, listBoxHeight),
            ChatVisuals.Color(ChatVisuals.ListBg),
            8f * scale
        );
        ImGui.SetCursorScreenPos(listBoxPos + new Vector2(6f * scale, 4f * scale));
        using (
            var pickerChild = ImRaii.Child(
                "##static-friends-picker",
                new Vector2(
                    MathF.Max(20f * scale, innerW - 12f * scale),
                    MathF.Max(20f * scale, listBoxHeight - 8f * scale)
                ),
                false
            )
        )
        {
            if (pickerChild)
                DrawStaticFriendPickerRows(snapshot, isSaving, scale);
        }

        cursorY += listBoxHeight + listBottomGap;

        if (statusText is not null && statusBanner is { } statusLayout)
        {
            ChatVisuals.DrawSystemBanner(
                draw,
                new Vector2(cardPos.X, cursorY),
                cardWidth,
                statusText,
                isAlert: statusIsAlert,
                scale,
                statusLayout,
                bgOverride: statusIsAlert ? null : ChatVisuals.PartyBannerBg,
                textOverride: statusIsAlert ? null : ChatVisuals.BadgeText
            );
            cursorY += statusLayout.Height + 6f * scale;
        }

        var labelFontSize = ImGui.GetFontSize() * 0.92f;
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            labelFontSize,
            ChatVisuals.Color(ChatVisuals.Ink),
            Loc.Text("GroupName"),
            scale
        );
        cursorY += labelHeight;

        var enter = DrawStaticNameInput(draw, leftX, cursorY, innerW, inputHeight, isSaving, scale);
        cursorY += inputHeight;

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
        var canSubmit =
            !isSaving
            && staticFriendSelection.Count >= 1
            && existingStatic is null
            && !string.IsNullOrWhiteSpace(staticNameDraft)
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
            isSaving ? Loc.Text("Saving") : Loc.Text("Create"),
            confirmPos,
            new Vector2(btnWidth, buttonsHeight),
            primary: true,
            enabled: canSubmit,
            scale
        );

        if (canSubmit && (confirmClicked || enter))
        {
            List<PlayerIdentity> members = [session!.Player];
            foreach (var friendId in staticFriendSelection)
            {
                if (snapshot.Friends!.TryGetValue(friendId, out var friend))
                    members.Add(friend);
            }

            staticSaveFailed = false;
            staticSave = directory.CreateStaticAsync(session, members, staticNameDraft);
            ObserveStoreTask(staticSave, "Failed to save static group.");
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

    private void DrawStaticFriendPickerRows(SocialSnapshot snapshot, bool isSaving, float scale)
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
                session!,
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
                    staticFriendSearch,
                    notes.GetValueOrDefault(ConversationKey.Tell(friend.ContentId)),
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
        var boxSize = 14f * scale;
        var avatarSize = 24f * scale;
        var nameFontSize = ImGui.GetFontSize() * 0.94f;
        var worldFontSize = ImGui.GetFontSize() * 0.82f;
        var selectionFull = staticFriendSelection.Count >= 7;

        foreach (var friend in filtered)
        {
            var isSelected = staticFriendSelection.Contains(friend.ContentId);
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
                        ChatVisuals.Color(ChatVisuals.ListHover),
                        6f * scale
                    );
                }
                else if (isSelected)
                {
                    listDraw.AddRectFilled(
                        rowOrigin,
                        rowOrigin + rowSize,
                        ChatVisuals.Color(ChatVisuals.WithAlpha(ChatVisuals.HeaderPink, 0.10f)),
                        6f * scale
                    );
                }

                var boxPos = new Vector2(rowOrigin.X + 6f * scale, rowOrigin.Y + (rowH - boxSize) * 0.5f);
                var boxBg = isSelected
                    ? (rowDisabled ? ChatVisuals.WithAlpha(ChatVisuals.HeaderPink, 0.55f) : ChatVisuals.HeaderPink)
                    : (rowDisabled ? ChatVisuals.ListBg : ChatVisuals.White);
                var boxBorder = isSelected
                    ? (rowDisabled ? ChatVisuals.WithAlpha(ChatVisuals.HeaderPink, 0.55f) : ChatVisuals.HeaderPink)
                    : ChatVisuals.BadgeBorder;
                listDraw.AddRectFilled(boxPos, boxPos + new Vector2(boxSize), ChatVisuals.Color(boxBg), 3.5f * scale);
                listDraw.AddRect(
                    boxPos,
                    boxPos + new Vector2(boxSize),
                    ChatVisuals.Color(boxBorder),
                    3.5f * scale,
                    ImDrawFlags.None,
                    1.3f
                );

                if (isSelected)
                {
                    var p1 = boxPos + new Vector2(boxSize * 0.22f, boxSize * 0.54f);
                    var p2 = boxPos + new Vector2(boxSize * 0.44f, boxSize * 0.74f);
                    var p3 = boxPos + new Vector2(boxSize * 0.78f, boxSize * 0.28f);
                    var tickCol = ChatVisuals.Color(ChatVisuals.White);
                    var tickWidth = MathF.Max(1.6f, 1.8f * scale);
                    listDraw.AddLine(p1, p2, tickCol, tickWidth);
                    listDraw.AddLine(p2, p3, tickCol, tickWidth);
                }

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
                if (!staticFriendSelection.Add(friend.ContentId))
                    staticFriendSelection.Remove(friend.ContentId);
            }
        }
    }
}
