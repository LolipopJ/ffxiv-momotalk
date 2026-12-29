using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void DrawContactProfile(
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

        var contentPos = pos;
        var contentSize = size;
        if (narrow)
        {
            var subHeaderH = 42f * scale;
            DrawSubHeader(
                draw,
                pos,
                size.X,
                subHeaderH,
                sessionState.InspectedFriend?.Name ?? Loc.Text("Friends"),
                null,
                showBack: true,
                scale
            );
            contentPos = pos + new Vector2(0, subHeaderH);
            contentSize = new Vector2(size.X, MathF.Max(1f, size.Y - subHeaderH));
        }

        if (sessionState.InspectedFriend is not { } friend)
        {
            var emptyBottom = MathF.Min(contentPos.Y + contentSize.Y, currentWindowBottom);
            if (emptyBottom > contentPos.Y)
                ChatVisuals.DrawEmptyCanvasBackdrop(
                    draw,
                    contentPos,
                    new Vector2(contentSize.X, MathF.Max(0f, emptyBottom - contentPos.Y)),
                    scale,
                    bottomCorners
                );
            var prompt = snapshot.Friends is null ? Loc.Text("LoadFriends") : Loc.Text("SelectFriend");
            var fontSize = ImGui.GetFontSize();
            var maxW = MathF.Max(60f * scale, contentSize.X - 48f * scale);
            var textSize = ChatVisuals.CalcTextSize(prompt, fontSize, maxW);
            ChatVisuals.AddText(
                draw,
                contentPos + (contentSize - textSize) * 0.5f,
                fontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                prompt,
                maxW
            );
            return;
        }

        var avatarSize = MathF.Min(112f * scale, MathF.Min(contentSize.X * 0.42f, contentSize.Y * 0.34f));
        avatarSize = MathF.Max(64f * scale, avatarSize);

        var maxCardTextWidth = MathF.Max(60f * scale, contentSize.X - 36f * scale);
        var nameFontSize = ImGui.GetFontSize() * 1.28f;
        var nameText = ChatVisuals.TruncateSingleLine(friend.Name, nameFontSize, maxCardTextWidth);
        var nameSize = ChatVisuals.CalcTextSize(nameText, nameFontSize);

        var worldFontSize = ImGui.GetFontSize() * 0.90f;
        var worldText = ChatVisuals.TruncateSingleLine($"@ {friend.World}", worldFontSize, maxCardTextWidth);
        var worldSize = ChatVisuals.CalcTextSize(worldText, worldFontSize);

        var friendKey = ConversationKey.Tell(friend.ContentId);
        var maxEditHeight = Math.Clamp(contentSize.Y * 0.42f, 68f * scale, 220f * scale);
        var noteLayout = MeasureProfileNote(friendKey, maxCardTextWidth, maxEditHeight, scale, friend);

        long? addedAt =
            snapshot.FriendAddedAt is not null
            && snapshot.FriendAddedAt.TryGetValue(friend.ContentId, out var rawAddedAt)
            && rawAddedAt > 0
                ? rawAddedAt
                : null;
        var badgeFlow = MeasureFriendBadgeFlow(friend.ContentId, addedAt, maxCardTextWidth, scale);

        var totalHeight =
            avatarSize
            + 16f * scale
            + nameSize.Y
            + 4f * scale
            + worldSize.Y
            + 10f * scale
            + noteLayout.Height
            + 12f * scale
            + badgeFlow.TotalHeight;

        ImGui.SetCursorScreenPos(contentPos);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var profileChild = ImRaii.Child("##contact-profile-body", contentSize, false);
        if (!profileChild)
            return;

        var scrollDraw = ImGui.GetWindowDrawList();
        var childOrigin = ImGui.GetCursorScreenPos();
        var startY = childOrigin.Y + MathF.Max(20f * scale, (contentSize.Y - totalHeight) * 0.42f);
        var centerX = childOrigin.X + contentSize.X * 0.5f;

        var avatarPos = new Vector2(centerX - avatarSize * 0.5f, startY);
        ChatVisuals.Avatar(scrollDraw, avatars, friend, avatarPos, avatarSize, dropShadow: true);

        var actionRadius = MathF.Max(15f * scale, avatarSize * 0.19f);
        var actionCenter = avatarPos + new Vector2(avatarSize * 0.84f, avatarSize * 0.84f);
        if (ChatVisuals.DrawProfileChatButton(scrollDraw, "##profile-start-chat", actionCenter, actionRadius, scale))
        {
            CommitActiveNote();
            CloseColorPicker();
            OpenConversation(ConversationDescriptor.FromFriend(friend));
        }

        var chatBtnHovered = ImGui.IsItemHovered();
        if (chatBtnHovered)
            ChatVisuals.SetTooltip(Loc.Text("OpenChat"));

        var avatarRadius = avatarSize * 0.5f;
        var avatarCenter = avatarPos + new Vector2(avatarRadius);
        var inAvatarCircle =
            Vector2.DistanceSquared(ImGui.GetIO().MousePos, avatarCenter) <= avatarRadius * avatarRadius;
        void OpenProfileMenu()
        {
            var menuInt = CapturePlayerMenuIntegrations(friend, isFriend: true, allowTravel: true);
            sessionState.ContextProfilePlayer = new PlayerContextMenuState(
                ResolvedFriend: friend,
                ShowOpenChat: true,
                ShowViewProfile: false,
                menuInt
            );
            ImGui.OpenPopup("##contact-profile-menu");
        }

        if (
            ImGui.IsWindowHovered()
            && inAvatarCircle
            && !chatBtnHovered
            && ImGui.IsMouseClicked(ImGuiMouseButton.Right)
        )
        {
            OpenProfileMenu();
        }

        var namePos = new Vector2(centerX - nameSize.X * 0.5f, startY + avatarSize + 16f * scale);
        DrawInteractiveFriendName(
            scrollDraw,
            friend.ContentId,
            nameText,
            nameFontSize,
            namePos,
            nameSize,
            maxCardTextWidth,
            scale,
            extraTooltip: () => FormatPlayerTrackNameHistoryTooltip(friend),
            onRightClick: OpenProfileMenu
        );

        var worldPos = new Vector2(centerX - worldSize.X * 0.5f, namePos.Y + nameSize.Y + 4f * scale);
        ChatVisuals.AddText(scrollDraw, worldPos, worldFontSize, ChatVisuals.Color(ChatVisuals.Muted), worldText);

        var notePos = new Vector2(centerX - noteLayout.BoxSize.X * 0.5f, worldPos.Y + worldSize.Y + 10f * scale);
        DrawProfileNote(scrollDraw, friendKey, notePos, noteLayout, scale);

        var flowTop = notePos.Y + noteLayout.Height + 12f * scale;
        DrawFriendBadgeFlow(scrollDraw, friend.ContentId, centerX, flowTop, badgeFlow, scale);

        ImGui.SetCursorScreenPos(new Vector2(childOrigin.X, flowTop + badgeFlow.TotalHeight + 20f * scale));
        ImGui.Dummy(new Vector2(MathF.Max(1f, contentSize.X - 16f * scale), 1f));

        DrawAddTagPopup(friend.ContentId, scale);
        DrawFriendTagContextMenu(friend.ContentId, scale);
        DrawFriendColorPopup(friend.ContentId, scale);
        DrawFriendProfileContextMenu(snapshot, scale);
    }

    private void DrawGroupDetail(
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

        var contentPos = pos;
        var contentSize = size;
        if (narrow)
        {
            var subHeaderH = 42f * scale;
            var title = sessionState.InspectedGroup is { } inspected
                ? LocalizeChannelName(snapshot, inspected).DisplayName
                : Loc.Text("Groups");
            DrawSubHeader(draw, pos, size.X, subHeaderH, title, null, showBack: true, scale);
            contentPos = pos + new Vector2(0, subHeaderH);
            contentSize = new Vector2(size.X, MathF.Max(1f, size.Y - subHeaderH));
        }

        if (sessionState.InspectedGroup is not { } group)
        {
            var emptyBottom = MathF.Min(contentPos.Y + contentSize.Y, currentWindowBottom);
            if (emptyBottom > contentPos.Y)
                ChatVisuals.DrawEmptyCanvasBackdrop(
                    draw,
                    contentPos,
                    new Vector2(contentSize.X, MathF.Max(0f, emptyBottom - contentPos.Y)),
                    scale,
                    bottomCorners
                );
            var prompt = Loc.Text("SelectGroup");
            var fontSize = ImGui.GetFontSize();
            var maxW = MathF.Max(60f * scale, contentSize.X - 48f * scale);
            var textSize = ChatVisuals.CalcTextSize(prompt, fontSize, maxW);
            ChatVisuals.AddText(
                draw,
                contentPos + (contentSize - textSize) * 0.5f,
                fontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                prompt,
                maxW
            );
            return;
        }

        StaticGroup? staticInfo = null;
        if (group.Key.Kind == ConversationKind.Static && snapshot.Statics is not null)
            snapshot.Statics.TryGetValue(group.Key.StableKey, out staticInfo);

        if (staticInfo is not null)
        {
            DrawStaticDetailBody(snapshot, group, staticInfo, contentPos, contentSize, scale);
            return;
        }

        var displayName = LocalizeChannelName(snapshot, group).DisplayName;
        ImGui.SetCursorScreenPos(contentPos);
        using var groupPad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        using var groupSpacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var groupBody = ImRaii.Child("##group-detail-body", contentSize, false);
        if (!groupBody)
            return;

        var bodyDraw = ImGui.GetWindowDrawList();
        var bodyOrigin = ImGui.GetCursorScreenPos();
        var bodyAvailW = MathF.Max(1f, ImGui.GetContentRegionAvail().X);
        var avatarSize = Math.Clamp(MathF.Min(bodyAvailW * 0.42f, contentSize.Y * 0.36f), 64f * scale, 112f * scale);

        var maxCardTextWidth = MathF.Max(60f * scale, bodyAvailW - 36f * scale);
        var nameFontSize = ImGui.GetFontSize() * 1.24f;
        var nameText = ChatVisuals.TruncateSingleLine(displayName, nameFontSize, maxCardTextWidth);
        var nameSize = ChatVisuals.CalcTextSize(nameText, nameFontSize);

        var maxEditHeight = Math.Clamp(contentSize.Y * 0.42f, 68f * scale, 220f * scale);
        var noteLayout = MeasureProfileNote(group.Key, maxCardTextWidth, maxEditHeight, scale);

        var badgeFontSize = ImGui.GetFontSize() * 0.94f;
        var badgePad = new Vector2(14f, 5f) * scale;
        var badgeLabel = group.Key.Kind switch
        {
            ConversationKind.FreeCompany => Loc.Text("FreeCompany"),
            ConversationKind.CrossWorldLinkshell => snapshot.FindActiveSlot(group.Key) is { } cwSlot
                ? Loc.Format("ChannelSlot", Loc.Text("CrossWorldLinkshell"), cwSlot)
                : Loc.Text("CrossWorldLinkshell"),
            ConversationKind.Linkshell => snapshot.FindActiveSlot(group.Key) is { } lsSlot
                ? Loc.Format("ChannelSlot", Loc.Text("Linkshell"), lsSlot)
                : Loc.Text("Linkshell"),
            ConversationKind.Static => Loc.Text("Static"),
            ConversationKind.TempParty => Loc.Text("TempParty"),
            ConversationKind.TempAlliance => Loc.Text("TempAlliance"),
            _ => string.Empty,
        };
        badgeLabel = ChatVisuals.TruncateSingleLine(
            badgeLabel,
            badgeFontSize,
            MathF.Max(40f * scale, maxCardTextWidth - badgePad.X * 2f)
        );
        var badgeTextSize = ChatVisuals.CalcTextSize(badgeLabel, badgeFontSize);
        var badgeSize = badgeTextSize + badgePad * 2f;

        var nameGap = 18f * scale;
        var noteGap = 10f * scale;
        var badgeGap = 14f * scale;
        var bottomPad = 24f * scale;
        var totalHeight = avatarSize + nameGap + nameSize.Y + noteGap + noteLayout.Height + badgeGap + badgeSize.Y;
        var topOffset = MathF.Max(24f * scale, (contentSize.Y - totalHeight) * 0.44f);
        var startY = bodyOrigin.Y + topOffset;
        var centerX = bodyOrigin.X + bodyAvailW * 0.5f;

        Action? onFcRightClick =
            group.Key.Kind == ConversationKind.FreeCompany
                ? () =>
                {
                    var groupInt = CaptureGroupMenuIntegrations(snapshot, group);
                    if (groupInt.HasAny)
                    {
                        sessionState.ContextDetailGroupIntegrations = groupInt;
                        ImGui.OpenPopup("##group-detail-menu");
                    }
                }
                : null;

        var avatarPos = new Vector2(centerX - avatarSize * 0.5f, startY);
        DrawInteractiveGroupAvatar(bodyDraw, group, displayName, avatarPos, avatarSize, scale, onFcRightClick);

        var namePos = new Vector2(centerX - nameSize.X * 0.5f, startY + avatarSize + nameGap);
        DrawInteractiveGroupName(
            bodyDraw,
            group.Key,
            nameText,
            nameFontSize,
            namePos,
            nameSize,
            maxCardTextWidth,
            scale,
            onFcRightClick
        );

        var notePos = new Vector2(centerX - noteLayout.BoxSize.X * 0.5f, namePos.Y + nameSize.Y + noteGap);
        DrawProfileNote(bodyDraw, group.Key, notePos, noteLayout, scale);

        var badgePos = new Vector2(centerX - badgeSize.X * 0.5f, notePos.Y + noteLayout.Height + badgeGap);
        bodyDraw.AddRect(
            badgePos,
            badgePos + badgeSize,
            ChatVisuals.Color(ChatVisuals.BadgeBorder),
            badgeSize.Y * 0.5f,
            ImDrawFlags.None,
            MathF.Max(1.5f, 1.6f * scale)
        );
        ChatVisuals.AddText(
            bodyDraw,
            badgePos + badgePad,
            badgeFontSize,
            ChatVisuals.Color(ChatVisuals.BadgeText),
            badgeLabel
        );

        ImGui.SetCursorScreenPos(bodyOrigin);
        ImGui.Dummy(new Vector2(bodyAvailW, topOffset + totalHeight + bottomPad));

        DrawGroupColorPopup(group.Key, displayName, scale);

        DrawGroupIntegrationPopup("##group-detail-menu", sessionState.ContextDetailGroupIntegrations, scale);
    }

    private void DrawFriendProfileContextMenu(SocialSnapshot snapshot, float scale)
    {
        using var menu = ChatVisuals.BeginContextMenu("##contact-profile-menu", scale);
        if (!menu.IsOpen || sessionState.ContextProfilePlayer is not { } context)
            return;

        var friend = context.Integrations.Player;
        var friendKey = ConversationKey.Tell(friend.ContentId);
        var isPinned = IsItemPinned(PinScope.Friend, friendKey);
        var pinLabel = isPinned ? Loc.Text("UnpinFromTop") : Loc.Text("PinToTop");
        var menuWidth = MeasureMenuLabelWidth(156f * scale, Loc.Text("OpenChat"), scale, hasIcon: true);
        menuWidth = MeasureMenuLabelWidth(menuWidth, pinLabel, scale, hasIcon: true);
        menuWidth = MeasurePlayerIntegrationMenuWidth(context.Integrations, menuWidth, scale);

        if (
            ChatVisuals.ContextMenuItem(
                "##ctx-pf-open-chat",
                Loc.Text("OpenChat"),
                menuWidth,
                scale,
                icon: ContextMenuIcon.OpenChat
            )
        )
        {
            CommitActiveNote();
            CloseColorPicker();
            OpenConversation(ConversationDescriptor.FromFriend(friend));
        }

        if (
            ChatVisuals.ContextMenuItem(
                "##ctx-pf-pin",
                pinLabel,
                menuWidth,
                scale,
                icon: isPinned ? ContextMenuIcon.Unpin : ContextMenuIcon.Pin
            )
        )
            TogglePin(snapshot, PinScope.Friend, friendKey);

        DrawPlayerIntegrationMenuSections(context.Integrations, hasPreviousSection: true, menuWidth, scale);
    }

    private string? FormatPlayerTrackNameHistoryTooltip(PlayerIdentity friend)
    {
        var history = integrations.GetPlayerTrackNameHistory(friend);
        if (history.Count == 0)
            return null;

        return $"{Loc.Text("PlayerTrackPreviousNames")}\n{string.Join("\n", history.Select(entry => entry.DisplayText))}";
    }

    private void SelectInspectedFriend(PlayerIdentity friend, bool switchToContacts = false)
    {
        var state = sessionState;
        if (switchToContacts)
        {
            CommitActiveNote();
            CloseColorPicker();
            activeTab = NavTab.Contacts;
        }
        else if (state.InspectedFriend?.ContentId != friend.ContentId)
        {
            CommitActiveNote();
            CloseColorPicker();
        }

        state.InspectedFriend = friend;
        state.NarrowShowingDetail = true;
        if (state.TagEditor.PopupFriendId != friend.ContentId)
        {
            state.TagEditor.PopupFriendId = null;
            state.TagEditor.FocusInput = false;
        }
        if (state.ContextTagFriendId != friend.ContentId)
        {
            state.ContextTagFriendId = null;
            state.ContextTagValue = null;
        }
        integrations.RequestPlayerTrackNoteRefresh(friend);
    }

    private static bool CanInspectGroup(SocialSnapshot snapshot, ConversationDescriptor conversation) =>
        conversation.Key.Kind switch
        {
            ConversationKind.FreeCompany => snapshot.FreeCompany?.Key == conversation.Key,
            ConversationKind.Linkshell => snapshot.FindActiveSlot(conversation.Key) is not null,
            ConversationKind.CrossWorldLinkshell => snapshot.FindActiveSlot(conversation.Key) is not null,
            ConversationKind.Static => snapshot.Statics is not null
                && snapshot.Statics.ContainsKey(conversation.Key.StableKey),
            _ => false,
        };

    private void SelectInspectedGroup(ConversationDescriptor group, bool switchToGroups = false)
    {
        var state = sessionState;
        if (switchToGroups)
        {
            CommitActiveNote();
            CloseColorPicker();
            activeTab = NavTab.Groups;
        }
        else if (state.InspectedGroup?.Key != group.Key)
        {
            CommitActiveNote();
            CloseColorPicker();
        }

        state.InspectedGroup = group;
        state.NarrowShowingDetail = true;
    }

    private static void DrawPlayerTrackNoteTooltip(string externalNote, float scale, string? leadingError = null)
    {
        using var tooltip = ChatVisuals.BeginTooltip();
        if (!string.IsNullOrEmpty(leadingError))
        {
            ImGui.TextColored(ChatVisuals.AlertText, leadingError);
            ImGui.Separator();
        }

        ImGui.TextDisabled(Loc.Text("IntegrationPlayerTrack"));
        var wrapped = ChatVisuals.WrapText(externalNote, ImGui.GetFont(), ImGui.GetFontSize(), 320f * scale);
        ImGui.TextUnformatted(wrapped);
    }

    private ProfileNoteLayout MeasureProfileNote(
        ConversationKey key,
        float maxCardTextWidth,
        float maxEditHeight,
        float scale,
        PlayerIdentity? friend = null
    )
    {
        var state = sessionState;
        var noteFontSize = ImGui.GetFontSize() * 0.98f;
        var maxNoteWidth = MathF.Min(280f * scale, maxCardTextWidth);
        var notePad = new Vector2(12f, 6f) * scale;
        var wrapWidth = MathF.Max(40f * scale, maxNoteWidth - notePad.X * 2f);
        if (!state.NotesSync.Loaded || state.NotesSync.Failed)
        {
            var loadFailed = state.NotesSync.Failed;
            var loadingOrError = loadFailed ? Loc.Text("ReadNotesFailed") : Loc.Text("LoadingNotes");
            var loadingTextSize = ChatVisuals.CalcTextSize(loadingOrError, noteFontSize, wrapWidth);
            var loadingBoxSize = new Vector2(
                MathF.Min(maxNoteWidth, loadingTextSize.X + notePad.X * 2f),
                loadingTextSize.Y + notePad.Y * 2f
            );
            var retryButtonSize = Vector2.Zero;
            var retryGap = 0f;
            if (loadFailed)
            {
                var retryFontSize = ImGui.GetFontSize() * 0.86f;
                var retryTextSize = ChatVisuals.CalcTextSize(Loc.Text("Retry"), retryFontSize);
                retryButtonSize = retryTextSize + new Vector2(18f, 6f) * scale;
                retryGap = 4f * scale;
            }

            var loadingHeight = loadingBoxSize.Y + (loadFailed ? retryGap + retryButtonSize.Y : 0f);
            return new ProfileNoteLayout(
                null,
                null,
                IsPlayerTrackFallback: false,
                loadingOrError,
                noteFontSize,
                wrapWidth,
                loadingTextSize,
                loadingBoxSize,
                IsEditing: false,
                CanEdit: false,
                LoadFailed: loadFailed,
                Status: null,
                RetryButtonSize: retryButtonSize,
                RetryGap: retryGap,
                Height: loadingHeight
            );
        }

        if (state.EditingNoteFor is { } editingKey && !state.NoteEdits.ContainsKey(editingKey))
            state.EditingNoteFor = null;
        var note = state.Notes.GetValueOrDefault(key);
        var externalNote = friend is not null ? integrations.GetCachedPlayerTrackNote(friend.ContentId) : null;
        var isFallback = string.IsNullOrEmpty(note) && !string.IsNullOrEmpty(externalNote);
        var isEditing = state.EditingNoteFor == key;
        var displayNote =
            !string.IsNullOrEmpty(note) ? note
            : isFallback ? externalNote!
            : Loc.Text("AddNote");
        var noteTextSize = ChatVisuals.CalcTextSize(displayNote, noteFontSize, wrapWidth);
        Vector2 noteBoxSize;
        if (isEditing && state.NoteEdits.TryGetValue(key, out var editingDraft))
        {
            var editBoxWidth = MathF.Min(260f * scale, maxCardTextWidth);
            var editPadX = 8f * scale;
            var editPadY = 6f * scale;
            var innerEditorW = MathF.Max(40f * scale, editBoxWidth - editPadX * 2f);
            var lineCount = WrappedPromptEditor.MeasureVisualLineCount(
                editingDraft.Input,
                ImGui.GetFont(),
                ImGui.GetFontSize(),
                innerEditorW
            );
            var lineH = ImGui.GetTextLineHeight();
            var minBoxH = MathF.Max(32f * scale, lineH + editPadY * 2f);
            var naturalBoxH = MathF.Max(minBoxH, lineCount * lineH + editPadY * 2f);
            var clampedBoxH = MathF.Min(naturalBoxH, MathF.Max(minBoxH, maxEditHeight));
            noteBoxSize = new Vector2(editBoxWidth, clampedBoxH);
        }
        else
        {
            noteBoxSize = new Vector2(
                MathF.Min(maxNoteWidth, noteTextSize.X + notePad.X * 2f),
                noteTextSize.Y + notePad.Y * 2f
            );
        }

        var edit = state.NoteEdits.GetValueOrDefault(key);
        var status =
            edit?.Write is not null ? Loc.Text("Saving")
            : edit?.Failed == true ? Loc.Text("SaveFailed")
            : null;
        var height = noteBoxSize.Y + (status is null ? 0f : noteFontSize + 2f * scale);
        return new ProfileNoteLayout(
            note,
            externalNote,
            isFallback,
            displayNote,
            noteFontSize,
            wrapWidth,
            noteTextSize,
            noteBoxSize,
            isEditing,
            CanEdit: true,
            LoadFailed: false,
            status,
            Vector2.Zero,
            0f,
            height
        );
    }

    private void DrawProfileNote(
        ImDrawListPtr draw,
        ConversationKey key,
        Vector2 notePos,
        ProfileNoteLayout layout,
        float scale
    )
    {
        var state = sessionState;
        var noteBoxSize = layout.BoxSize;
        var edit = state.NoteEdits.GetValueOrDefault(key);
        if (layout.Status is { } status)
        {
            var statusSize = ChatVisuals.CalcTextSize(status, layout.FontSize);
            var statusPos = notePos + new Vector2((noteBoxSize.X - statusSize.X) * 0.5f, noteBoxSize.Y + 2f * scale);
            var color = edit?.Failed == true ? ChatVisuals.AlertText : ChatVisuals.Muted;
            ChatVisuals.AddText(draw, statusPos, layout.FontSize, ChatVisuals.Color(color), status);
        }

        if (layout.IsEditing && state.NoteEdits.TryGetValue(key, out var activeEdit))
        {
            var saving = activeEdit.Write is not null;
            var inputRounding = 8f * scale;
            draw.AddRectFilled(notePos, notePos + noteBoxSize, ChatVisuals.Color(ChatVisuals.White), inputRounding);
            var editPadX = 8f * scale;
            var editPadY = 6f * scale;
            var lineH = ImGui.GetTextLineHeight();
            var innerW = MathF.Max(40f * scale, noteBoxSize.X - editPadX * 2f);
            var topPad =
                noteBoxSize.Y <= MathF.Max(32f * scale, lineH + editPadY * 2f) + 0.5f
                    ? MathF.Max(2f, (noteBoxSize.Y - lineH) * 0.5f)
                    : editPadY;
            var editorSize = new Vector2(innerW, MathF.Max(lineH, noteBoxSize.Y - topPad - editPadY));
            var editorPos = new Vector2(notePos.X + editPadX, notePos.Y + topPad);
            ImGui.SetCursorScreenPos(editorPos);
            var enter = false;
            var escapePressed = false;
            var inputActive = false;
            var deactivated = false;
            using (ImRaii.PushColor(ImGuiCol.FrameBg, Vector4.Zero))
            using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Vector4.Zero))
            using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Vector4.Zero))
            using (ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f))
            using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, Vector2.Zero))
            {
                if (state.FocusNoteInput)
                {
                    ImGui.SetKeyboardFocusHere();
                    state.FocusNoteInput = false;
                }

                var noteDraw = ImGui.GetWindowDrawList();
                var noteVtxStart = noteDraw.VtxBuffer.Size;
                activeEdit.Editor.Draw(
                    activeEdit.InputId,
                    ref activeEdit.Input,
                    editorSize,
                    readOnly: saving,
                    submitOnEnter: true,
                    out enter,
                    out escapePressed,
                    out inputActive,
                    out deactivated,
                    note: activeEdit
                );
                ChatVisuals.RecolorSpecialSymbols(
                    noteDraw,
                    noteVtxStart,
                    noteDraw.VtxBuffer.Size,
                    ImGui.GetFont(),
                    activeEdit.Input,
                    ImGui.GetColorU32(ImGuiCol.Text)
                );
            }

            if (string.IsNullOrEmpty(activeEdit.Input))
            {
                ChatVisuals.AddText(
                    draw,
                    editorPos,
                    ImGui.GetFontSize(),
                    ChatVisuals.Color(ChatVisuals.Placeholder),
                    Loc.Text("AddNote")
                );
            }

            draw.AddRect(
                notePos,
                notePos + noteBoxSize,
                ChatVisuals.Color(inputActive ? ChatVisuals.InputFocus : ChatVisuals.InputBorder),
                inputRounding,
                ImDrawFlags.None,
                MathF.Max(1.5f, 1.8f * scale)
            );

            if (activeEdit.Failed && ImGui.IsItemHovered())
                ChatVisuals.SetTooltip(Loc.Text("RetryNoteWithEnter"));

            if (!saving && escapePressed)
            {
                state.NoteEdits.Remove(key);
                state.EditingNoteFor = null;
            }
            else if (!saving && (enter || (deactivated && !activeEdit.Failed)))
            {
                SaveNote(key, activeEdit, confirmed: enter);
            }

            return;
        }

        if (!layout.CanEdit)
        {
            var statusOrigin = new Vector2(
                notePos.X + (noteBoxSize.X - layout.TextSize.X) * 0.5f,
                notePos.Y + (noteBoxSize.Y - layout.TextSize.Y) * 0.5f
            );
            ChatVisuals.AddText(
                draw,
                statusOrigin,
                layout.FontSize,
                ChatVisuals.Color(layout.LoadFailed ? ChatVisuals.AlertText : ChatVisuals.Placeholder),
                layout.DisplayNote,
                layout.WrapWidth
            );

            if (layout.LoadFailed)
            {
                var retryLabel = Loc.Text("Retry");
                var retryFontSize = ImGui.GetFontSize() * 0.86f;
                var retrySize = layout.RetryButtonSize;
                var retryPos = new Vector2(
                    notePos.X + (noteBoxSize.X - retrySize.X) * 0.5f,
                    notePos.Y + noteBoxSize.Y + layout.RetryGap
                );
                var retryingNotes = IsRetryingMigration(notesStore);
                ImGui.SetCursorScreenPos(retryPos);
                using (ImRaii.Disabled(retryingNotes))
                {
                    if (ImGui.InvisibleButton($"##note-retry-{key.StorageId}", retrySize))
                        RetryNotesLoad();
                }

                var hovered = !retryingNotes && ImGui.IsItemHovered();
                var active = !retryingNotes && ImGui.IsItemActive();
                if (hovered)
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

                var bg =
                    active ? ChatVisuals.BadgeBorder
                    : hovered ? ChatVisuals.InputBorder
                    : ChatVisuals.SystemBg;
                draw.AddRectFilled(retryPos, retryPos + retrySize, ChatVisuals.Color(bg), retrySize.Y * 0.5f);
                var retryTextSize = ChatVisuals.CalcTextSize(retryLabel, retryFontSize);
                ChatVisuals.AddText(
                    draw,
                    retryPos + (retrySize - retryTextSize) * 0.5f,
                    retryFontSize,
                    ChatVisuals.Color(retryingNotes ? ChatVisuals.Muted : ChatVisuals.SystemText),
                    retryLabel
                );
            }

            return;
        }

        ImGui.SetCursorScreenPos(notePos);
        if (ImGui.InvisibleButton($"##note-btn-{key.StorageId}", noteBoxSize))
        {
            CommitActiveNote();
            state.NoteEdits.TryAdd(key, new NoteEdit(layout.Note, layout.ExternalNote));
            state.EditingNoteFor = key;
            state.FocusNoteInput = true;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            draw.AddRectFilled(notePos, notePos + noteBoxSize, ChatVisuals.Color(ChatVisuals.ListBg), 8f * scale);
            if (edit?.Failed == true)
            {
                if (!string.IsNullOrEmpty(layout.ExternalNote))
                    DrawPlayerTrackNoteTooltip(layout.ExternalNote, scale, leadingError: Loc.Text("RetryNoteByClick"));
                else
                    ChatVisuals.SetTooltip(Loc.Text("RetryNoteByClick"));
            }
            else if (!string.IsNullOrEmpty(layout.ExternalNote))
            {
                DrawPlayerTrackNoteTooltip(layout.ExternalNote, scale);
            }
        }

        var noteColor =
            string.IsNullOrEmpty(layout.Note) && !layout.IsPlayerTrackFallback
                ? ChatVisuals.Placeholder
                : ChatVisuals.Muted;
        var textOrigin = new Vector2(
            notePos.X + (noteBoxSize.X - layout.TextSize.X) * 0.5f,
            notePos.Y + (noteBoxSize.Y - layout.TextSize.Y) * 0.5f
        );
        ChatVisuals.AddText(
            draw,
            textOrigin,
            layout.FontSize,
            ChatVisuals.Color(noteColor),
            layout.DisplayNote,
            layout.WrapWidth
        );
    }

    private void UpdateNotes()
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        var anyPendingWrite = false;
        var anyWriteSucceeded = false;
        List<ConversationKey>? completedNoteKeys = null;
        foreach (var (key, edit) in state.NoteEdits)
        {
            if (edit.Write is null)
                continue;

            if (!edit.Write.IsCompleted)
            {
                anyPendingWrite = true;
                continue;
            }

            var write = edit.Write;
            edit.Write = null;
            if (!write.IsCompletedSuccessfully)
            {
                _ = write.Exception;
                edit.Failed = true;
                if (state.EditingNoteFor == key)
                    state.FocusNoteInput = true;
                continue;
            }

            anyWriteSucceeded = true;
            var saved = edit.GetNote();
            if (saved.Length == 0)
                state.Notes.Remove(key);
            else
                state.Notes[key] = saved;
            state.NotesVersion++;

            (completedNoteKeys ??= []).Add(key);
            if (state.EditingNoteFor == key)
                state.EditingNoteFor = null;
        }

        if (completedNoteKeys is not null)
        {
            foreach (var key in completedNoteKeys)
                state.NoteEdits.Remove(key);
        }

        if (state.EditingNoteFor is { } editingKey && !state.NoteEdits.ContainsKey(editingKey))
            state.EditingNoteFor = null;

        if (anyWriteSucceeded && state.NotesSync.Failed)
            state.NotesSync.Invalidate();

        var result = state.NotesSync.Poll(
            notesStore.Revision,
            () => notesStore.ReadNotesAsync(active.ContentId),
            pauseQuery: anyPendingWrite,
            onQueryError: exception => log.Error(exception, "Failed to read notes.")
        );
        if (result.HasValue)
        {
            state.Notes.Clear();
            foreach (var (key, value) in result.Value!)
                state.Notes[key] = value;
            state.NotesVersion++;
        }
    }

    private void RetryNotesLoad()
    {
        var state = sessionState;
        if (state.Session is not { } active || state.NotesSync.IsQuerying)
            return;

        if (notesStore.HasMigrationFailure(active.ContentId))
        {
            StartStoreMigrationRetry(notesStore, active.ContentId);
            return;
        }

        state.NotesSync.Invalidate();
    }

    private void CommitActiveNote()
    {
        var state = sessionState;
        if (state.EditingNoteFor is not { } noteKey)
            return;

        if (!state.NotesSync.Loaded)
        {
            state.EditingNoteFor = null;
            return;
        }

        if (state.NoteEdits.TryGetValue(noteKey, out var edit) && !edit.Failed)
            SaveNote(noteKey, edit, confirmed: false);
        state.EditingNoteFor = null;
    }

    private void SaveNote(ConversationKey key, NoteEdit edit, bool confirmed)
    {
        var state = sessionState;
        if (state.Session is not { } active || !state.NotesSync.Loaded || edit.Write is not null)
            return;

        var text = edit.GetNote();
        if (!edit.ShouldSave(text, state.Notes.GetValueOrDefault(key), confirmed))
        {
            state.NoteEdits.Remove(key);
            if (state.EditingNoteFor == key)
                state.EditingNoteFor = null;
            return;
        }

        edit.Failed = false;
        state.NotesSync.MarkLocalMutation();
        edit.Write = notesStore.SaveNoteAsync(active.ContentId, key, text);
        ObserveStoreTask(edit.Write, "Failed to save note.");
    }

    private readonly record struct ProfileNoteLayout(
        string? Note,
        string? ExternalNote,
        bool IsPlayerTrackFallback,
        string DisplayNote,
        float FontSize,
        float WrapWidth,
        Vector2 TextSize,
        Vector2 BoxSize,
        bool IsEditing,
        bool CanEdit,
        bool LoadFailed,
        string? Status,
        Vector2 RetryButtonSize,
        float RetryGap,
        float Height
    );
}
