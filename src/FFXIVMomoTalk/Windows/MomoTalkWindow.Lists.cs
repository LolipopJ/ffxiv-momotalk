using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void DrawListPane(
        ImDrawListPtr draw,
        SocialSnapshot snapshot,
        Vector2 pos,
        Vector2 size,
        float scale,
        bool roundBottomCorners = false
    )
    {
        var bottom = MathF.Min(pos.Y + size.Y, currentWindowBottom);
        if (bottom > pos.Y)
        {
            draw.AddRectFilled(
                pos,
                new Vector2(pos.X + size.X, bottom),
                ChatVisuals.Color(ChatVisuals.ListBg),
                roundBottomCorners ? 10f * scale : 0f,
                roundBottomCorners ? ImDrawFlags.RoundCornersBottom : ImDrawFlags.None
            );
        }

        var headerHeight = 52f * scale;
        DrawListToolbar(draw, snapshot, pos, new Vector2(size.X, headerHeight), scale);

        var bodyTop = pos.Y + headerHeight;
        if (activeTab == NavTab.Contacts && sessionState.ActiveTagFilters.Count > 0)
            bodyTop += DrawContactsTagFilterBar(draw, new Vector2(pos.X, bodyTop), size.X, scale);

        var bodyPos = new Vector2(pos.X, bodyTop);
        var bodySize = new Vector2(size.X, MathF.Max(1f, pos.Y + size.Y - bodyTop));
        ImGui.SetCursorScreenPos(bodyPos);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var body = ImRaii.Child("##list-body", bodySize, false);
        if (!body)
            return;

        switch (activeTab)
        {
            case NavTab.Contacts:
                DrawContactsList(snapshot, scale);
                break;
            case NavTab.Groups:
                DrawGroupsList(snapshot, scale);
                break;
            case NavTab.HiddenChats:
                DrawHiddenChatsList(snapshot, scale);
                break;
            default:
                DrawChatsList(snapshot, scale);
                break;
        }
    }

    private void DrawListToolbar(ImDrawListPtr draw, SocialSnapshot snapshot, Vector2 pos, Vector2 size, float scale)
    {
        var padX = 10f * scale;
        var controlH = 32f * scale;
        var controlY = pos.Y + (size.Y - controlH) * 0.5f;

        var showSort = activeTab == NavTab.Chats;
        var showFilter = activeTab == NavTab.Contacts;
        var showNewStatic = activeTab == NavTab.Groups;
        var newStaticLabel = showNewStatic ? Loc.Text("NewStatic") : string.Empty;
        var newStaticWidth = showNewStatic ? 74f * scale : 0f;
        var sortWidth = showSort ? 74f * scale : 0f;
        var dirWidth = showSort ? 42f * scale : 0f;
        var filterWidth = showFilter ? 74f * scale : 0f;
        var gap = showSort || showFilter || showNewStatic ? 8f * scale : 0f;
        var dirGap = showSort ? 5f * scale : 0f;
        var searchWidth = MathF.Max(
            60f * scale,
            size.X - padX * 2f - sortWidth - dirWidth - filterWidth - newStaticWidth - gap - dirGap
        );

        var state = sessionState;
        switch (activeTab)
        {
            case NavTab.Contacts:
                DrawSearchPill(
                    draw,
                    "##contacts-search",
                    Loc.Text("SearchFriends"),
                    ref state.ContactsSearch,
                    new Vector2(pos.X + padX, controlY),
                    new Vector2(searchWidth, controlH),
                    scale
                );
                break;
            case NavTab.Groups:
                DrawSearchPill(
                    draw,
                    "##groups-search",
                    Loc.Text("SearchGroups"),
                    ref state.GroupsSearch,
                    new Vector2(pos.X + padX, controlY),
                    new Vector2(searchWidth, controlH),
                    scale
                );
                break;
            case NavTab.HiddenChats:
                DrawSearchPill(
                    draw,
                    "##hidden-chats-search",
                    Loc.Text("SearchHiddenChats"),
                    ref state.HiddenChatsSearch,
                    new Vector2(pos.X + padX, controlY),
                    new Vector2(searchWidth, controlH),
                    scale
                );
                break;
            default:
                DrawSearchPill(
                    draw,
                    "##chats-search",
                    Loc.Text("SearchChats"),
                    ref state.ChatsSearch,
                    new Vector2(pos.X + padX, controlY),
                    new Vector2(searchWidth, controlH),
                    scale
                );
                break;
        }

        if (showNewStatic)
        {
            var newStaticPos = new Vector2(pos.X + padX + searchWidth + gap, controlY + 1f * scale);
            var newStaticSize = new Vector2(newStaticWidth, controlH - 2f * scale);
            if (
                ChatVisuals.SkewButton(
                    draw,
                    "##groups-new-static",
                    newStaticLabel,
                    newStaticPos,
                    newStaticSize,
                    scale,
                    cornerIndicator: false
                )
            )
                OpenCreateStaticFromFriendsModal();

            if (ImGui.IsItemHovered())
                ChatVisuals.SetTooltip(Loc.Text("CreateStaticFromFriends"));
        }

        if (showFilter)
        {
            var filterPos = new Vector2(pos.X + padX + searchWidth + gap, controlY + 1f * scale);
            var filterSize = new Vector2(filterWidth, controlH - 2f * scale);
            var activeFilterCount = state.ActiveTagFilters.Count;
            var filterLabel =
                activeFilterCount > 0 ? $"{Loc.Text("Filter")} ({activeFilterCount})" : Loc.Text("Filter");
            if (
                ChatVisuals.SkewButton(
                    draw,
                    "##contacts-tag-filter",
                    filterLabel,
                    filterPos,
                    filterSize,
                    scale,
                    cornerIndicator: activeFilterCount > 0
                )
            )
            {
                state.FilterPopupAnchor = new Vector2(filterPos.X, filterPos.Y + filterSize.Y + 4f * scale);
                ImGui.OpenPopup("##contacts-tag-filter-popup");
            }

            if (ImGui.IsItemHovered())
                ChatVisuals.SetTooltip(Loc.Text("FilterByTags"));

            DrawContactsTagFilterPopup(snapshot, scale);
        }

        if (showSort)
        {
            var sortPos = new Vector2(pos.X + padX + searchWidth + gap, controlY + 1f * scale);
            var sortSize = new Vector2(sortWidth, controlH - 2f * scale);
            if (
                ChatVisuals.SkewButton(
                    draw,
                    "##sort-toggle",
                    sortByRecent ? Loc.Text("SortRecent") : Loc.Text("SortName"),
                    sortPos,
                    sortSize,
                    scale
                )
            )
            {
                sortByRecent = !sortByRecent;
                Reorder(snapshot);
            }

            if (ImGui.IsItemHovered())
                ChatVisuals.SetTooltip(sortByRecent ? Loc.Text("SortRecentHint") : Loc.Text("SortNameHint"));

            var dirPos = new Vector2(sortPos.X + sortWidth + dirGap, sortPos.Y);
            var dirSize = new Vector2(dirWidth, sortSize.Y);
            if (ChatVisuals.SkewSortOrderButton(draw, "##sort-order", sortAscending, dirPos, dirSize, scale))
            {
                sortAscending = !sortAscending;
                Reorder(snapshot);
            }

            if (ImGui.IsItemHovered())
                ChatVisuals.SetTooltip(sortAscending ? Loc.Text("SortAscendingHint") : Loc.Text("SortDescendingHint"));
        }

        var lineY = pos.Y + size.Y - MathF.Max(1f, scale);
        draw.AddLine(
            new Vector2(pos.X, lineY),
            new Vector2(pos.X + size.X, lineY),
            ChatVisuals.Color(ChatVisuals.Divider),
            MathF.Max(1.5f, 1.8f * scale)
        );
    }

    private static void DrawSearchPill(
        ImDrawListPtr draw,
        string id,
        string hint,
        ref string query,
        Vector2 pos,
        Vector2 size,
        float scale
    )
    {
        var rounding = size.Y * 0.5f;
        draw.AddRectFilled(pos, pos + size, ChatVisuals.Color(ChatVisuals.White), rounding);

        var iconCenter = new Vector2(pos.X + 15f * scale, pos.Y + size.Y * 0.5f);
        ChatVisuals.DrawSearchIcon(
            draw,
            iconCenter,
            13f * scale,
            ChatVisuals.Color(ChatVisuals.Placeholder),
            MathF.Max(1.4f, 1.5f * scale)
        );

        var inputLeft = pos.X + 26f * scale;
        var inputWidth = MathF.Max(20f * scale, size.X - 36f * scale);
        var padY = MathF.Max(2f, (size.Y - ImGui.GetFontSize()) * 0.5f);

        ImGui.SetCursorScreenPos(new Vector2(inputLeft, pos.Y));
        using (ImRaii.PushColor(ImGuiCol.FrameBg, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Vector4.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f))
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(4f * scale, padY)))
        {
            ImGui.SetNextItemWidth(inputWidth);
            var searchDraw = ImGui.GetWindowDrawList();
            var searchVtxStart = searchDraw.VtxBuffer.Size;
            ImGui.InputTextWithHint(id, hint, ref query, 128);
            ChatVisuals.RecolorSpecialSymbols(
                searchDraw,
                searchVtxStart,
                searchDraw.VtxBuffer.Size,
                ImGui.GetFont(),
                query,
                ImGui.GetColorU32(ImGuiCol.Text)
            );
        }

        var borderCol = ImGui.IsItemActive() ? ChatVisuals.InputFocus : ChatVisuals.InputBorder;
        draw.AddRect(
            pos,
            pos + size,
            ChatVisuals.Color(borderCol),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1.5f, 1.8f * scale)
        );
    }

    private void DrawContactsList(SocialSnapshot snapshot, float scale)
    {
        if (snapshot.Friends is null)
        {
            DrawListNotice(Loc.Text("LoadFriends"), scale);
            DrawListSyncButtons(snapshot.Session, scale, [ConversationKind.Tell]);
            return;
        }

        if (snapshot.Friends.Count == 0)
        {
            DrawListNotice(Loc.Text("FriendsEmpty"), scale);
            return;
        }

        var state = sessionState;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var contactsKey = new ContactsListCacheKey(
            snapshot.Friends,
            snapshot.FriendAddedAt,
            state.ContactsSearch,
            state.TagFiltersVersion,
            state.FriendTagsVersion,
            state.NotesVersion,
            state.PinnedVersion,
            config.ShowFriendAnniversaries,
            integrations.IsPlayerTrackLoaded,
            config.Integrations.UsePlayerTrackFallbackNotes,
            integrations.PlayerTrackNotesRevision,
            today,
            discordSync.IsMasterEnabled,
            discordSync.Revision
        );
        if (state.ContactsListCache is not { } contactsCache || contactsCache.Key != contactsKey)
        {
            var filtered = snapshot
                .Friends.Values.Where(friend =>
                    MatchesFriendTagFilter(friend.ContentId)
                    && MatchesFriendSearch(
                        friend,
                        state.ContactsSearch,
                        GetFriendDisplayNote(friend.ContentId),
                        GetFriendTags(friend.ContentId)
                    )
                )
                .OrderByDescending(friend => IsItemPinned(PinScope.Friend, ConversationKey.Tell(friend.ContentId)))
                .ThenBy(friend => friend.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(friend => friend.World, StringComparer.OrdinalIgnoreCase)
                .ThenBy(friend => friend.WorldId)
                .ThenBy(friend => friend.ContentId)
                .ToArray();

            var anniversaries =
                config.ShowFriendAnniversaries && filtered.Length > 0
                    ? CollectUpcomingAnniversaries(snapshot, filtered, today).ToArray()
                    : [];
            PlayerIdentity[] regularFriends;
            if (anniversaries.Length == 0)
            {
                regularFriends = filtered;
            }
            else
            {
                var annivIds = new HashSet<ulong>(anniversaries.Length);
                foreach (var entry in anniversaries)
                    annivIds.Add(entry.Friend.ContentId);

                var regularList = new List<PlayerIdentity>(Math.Max(0, filtered.Length - anniversaries.Length));
                foreach (var friend in filtered)
                {
                    if (!annivIds.Contains(friend.ContentId))
                        regularList.Add(friend);
                }

                regularFriends = regularList.ToArray();
            }

            contactsCache = new ContactsListCache(contactsKey, anniversaries, regularFriends);
            state.ContactsListCache = contactsCache;
        }

        if (contactsCache.Anniversaries.Length == 0 && contactsCache.RegularFriends.Length == 0)
        {
            DrawListNotice(Loc.Text("NoMatchingFriends"), scale);
            return;
        }

        if (contactsCache.Anniversaries.Length > 0)
            DrawFriendAnniversariesSection(contactsCache.Anniversaries, scale);

        var rowHeight = ListRowHeight(scale);
        var regular = contactsCache.RegularFriends;
        var (start, end) = ComputeVisibleRowRange(regular.Length, rowHeight);
        var contactMenuOpen = ImGui.IsPopupOpen("##contact-row-menu");
        if (start > 0)
            ImGui.Dummy(new Vector2(0f, start * rowHeight));

        for (var i = start; i < end; i++)
        {
            var friend = regular[i];
            var friendKey = ConversationKey.Tell(friend.ContentId);
            var isSelected = state.InspectedFriend?.ContentId == friend.ContentId;
            var isContextTarget =
                contactMenuOpen && state.ContextFriendIntegrations.Player?.ContentId == friend.ContentId;
            var note = GetFriendDisplayNote(friend.ContentId);
            DrawListRow(
                ConversationDescriptor.FromFriend(friend),
                note,
                friend.World,
                isSelected,
                $"##contact-{friend.ContentId:X16}",
                out var clicked,
                out var doubleClicked,
                out var rightClicked,
                scale,
                nameColor: GetFriendNameColor(friend.ContentId),
                isPinned: IsItemPinned(PinScope.Friend, friendKey),
                externalNoteTooltip: integrations.GetCachedPlayerTrackNote(friend.ContentId),
                discordSyncStatus: GetDiscordSyncStatus(friendKey),
                contextMenuOpen: isContextTarget
            );
            HandleFriendRowInteraction(friend, clicked, doubleClicked, rightClicked);
        }

        if (end < regular.Length)
            ImGui.Dummy(new Vector2(0f, (regular.Length - end) * rowHeight));

        using var contactMenu = ChatVisuals.BeginContextMenu("##contact-row-menu", scale);
        if (contactMenu.IsOpen && state.ContextFriendIntegrations.Player is { } menuPeer)
        {
            var friendKey = ConversationKey.Tell(menuPeer.ContentId);
            var friendDesc = ConversationDescriptor.FromFriend(menuPeer);
            var isPinned = IsItemPinned(PinScope.Friend, friendKey);
            var pinLabel = isPinned ? Loc.Text("UnpinFromTop") : Loc.Text("PinToTop");
            var showDiscordSync = CanShowDiscordSyncMenu(snapshot, friendDesc);
            var menuWidth = MeasureMenuLabelWidth(156f * scale, pinLabel, scale, hasIcon: true);
            if (showDiscordSync)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("DiscordSyncMenu"), scale, hasIcon: true);
            menuWidth = MeasurePlayerIntegrationMenuWidth(state.ContextFriendIntegrations, menuWidth, scale);

            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-contact-pin",
                    pinLabel,
                    menuWidth,
                    scale,
                    icon: isPinned ? ContextMenuIcon.Unpin : ContextMenuIcon.Pin
                )
            )
                TogglePin(snapshot, PinScope.Friend, friendKey);

            if (
                showDiscordSync
                && ChatVisuals.ContextMenuItem(
                    "##ctx-contact-discord-sync",
                    Loc.Text("DiscordSyncMenu"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.DiscordSync
                )
            )
                OpenDiscordSyncModal(snapshot, friendDesc);

            DrawPlayerIntegrationMenuSections(
                state.ContextFriendIntegrations,
                hasPreviousSection: true,
                menuWidth,
                scale
            );
        }
    }

    private string? GetFriendDisplayNote(ulong contentId)
    {
        var local = sessionState.Notes.GetValueOrDefault(ConversationKey.Tell(contentId));
        return string.IsNullOrEmpty(local) ? integrations.GetCachedPlayerTrackNote(contentId) : local;
    }

    private void HandleFriendRowInteraction(PlayerIdentity friend, bool clicked, bool doubleClicked, bool rightClicked)
    {
        var state = sessionState;
        if (rightClicked)
        {
            state.ContextFriendIntegrations = CapturePlayerMenuIntegrations(friend, isFriend: true, allowTravel: true);
            ImGui.OpenPopup("##contact-row-menu");
        }
        else if (doubleClicked)
        {
            CommitActiveNote();
            CloseColorPicker();
            OpenConversation(ConversationDescriptor.FromFriend(friend));
        }
        else if (clicked)
        {
            SelectInspectedFriend(friend);
        }
    }

    private void DrawGroupsList(SocialSnapshot snapshot, float scale)
    {
        if (
            snapshot.Party is { } activeParty
            && snapshot.Statics is not null
            && !snapshot.Statics.ContainsKey(activeParty.RosterKey)
        )
            DrawCurrentPartyBanner(snapshot, activeParty, scale);
        DrawGroupIntegrationPopup("##current-party-menu", sessionState.ContextPartyBannerIntegrations, scale);

        var state = sessionState;
        var groupsKey = new GroupsListCacheKey(
            snapshot,
            state.GroupsSearch,
            state.NotesVersion,
            state.PinnedVersion,
            Loc.Culture,
            discordSync.IsMasterEnabled,
            discordSync.Revision
        );
        if (state.GroupsListCache is not { } groupsCache || groupsCache.Key != groupsKey)
        {
            var items = BuildActiveGroupItems(snapshot)
                .OrderByDescending(item => item.IsMatched)
                .ThenByDescending(item => IsItemPinned(PinScope.Group, item.Conversation.Key))
                .ToList();
            var filteredGroups = new List<CachedGroupRow>(items.Count);
            foreach (var item in items)
            {
                var display = LocalizeChannelName(snapshot, item.Conversation);
                var note = state.Notes.GetValueOrDefault(item.Conversation.Key);
                if (!MatchesGroupSearch(item, display.DisplayName, state.GroupsSearch, note))
                    continue;

                var subtitle = string.IsNullOrEmpty(note) ? item.Subtitle : note;
                filteredGroups.Add(new CachedGroupRow(item, display, subtitle));
            }

            groupsCache = new GroupsListCache(groupsKey, items.Count > 0, filteredGroups.ToArray());
            state.GroupsListCache = groupsCache;
        }

        if (!groupsCache.HasAnyGroups)
        {
            DrawListNotice(Loc.Text("GroupsEmpty"), scale);
            DrawListSyncButtons(
                snapshot.Session,
                scale,
                [ConversationKind.FreeCompany, ConversationKind.Linkshell, ConversationKind.CrossWorldLinkshell]
            );
            return;
        }

        var visibleGroups = groupsCache.FilteredItems;
        if (visibleGroups.Length == 0)
        {
            DrawListNotice(Loc.Text("NoMatchingGroups"), scale);
        }
        else
        {
            var rowHeight = ListRowHeight(scale);
            var (start, end) = ComputeVisibleRowRange(visibleGroups.Length, rowHeight);
            var groupMenuOpen = ImGui.IsPopupOpen("##group-row-menu");
            if (start > 0)
                ImGui.Dummy(new Vector2(0f, start * rowHeight));

            for (var i = start; i < end; i++)
            {
                var cached = visibleGroups[i];
                var item = cached.Item;
                var isSelected = state.InspectedGroup?.Key == item.Conversation.Key;
                var isContextTarget =
                    groupMenuOpen && state.ContextGroupIntegrations.Conversation?.Key == item.Conversation.Key;
                DrawListRow(
                    cached.Display,
                    cached.Subtitle,
                    item.Tag,
                    isSelected,
                    $"##group-{item.Conversation.Key.StorageId}",
                    out var clicked,
                    out var doubleClicked,
                    out var rightClicked,
                    scale,
                    nameColor: GetGroupNameColor(item.Conversation.Key),
                    tagColor: item.IsMatched ? ChatVisuals.MatchSuccessText : null,
                    leftAccent: item.IsMatched ? ChatVisuals.MatchSuccessText : null,
                    rowBgOverride: item.IsMatched ? ChatVisuals.MatchSuccessBg : null,
                    isPinned: IsItemPinned(PinScope.Group, item.Conversation.Key),
                    discordSyncStatus: GetDiscordSyncStatus(item.Conversation.Key),
                    contextMenuOpen: isContextTarget
                );

                if (rightClicked)
                {
                    state.ContextStatic = item.Static;
                    state.ContextGroupIntegrations = CaptureGroupMenuIntegrations(snapshot, item.Conversation);
                    ImGui.OpenPopup("##group-row-menu");
                }
                else if (doubleClicked)
                {
                    CommitActiveNote();
                    CloseColorPicker();
                    OpenConversation(item.Conversation);
                }
                else if (clicked)
                {
                    SelectInspectedGroup(item.Conversation);
                }
            }

            if (end < visibleGroups.Length)
                ImGui.Dummy(new Vector2(0f, (visibleGroups.Length - end) * rowHeight));
        }

        using var groupMenu = ChatVisuals.BeginContextMenu("##group-row-menu", scale);
        if (groupMenu.IsOpen && state.ContextGroupIntegrations.Conversation is { } menuGroup)
        {
            var isPinned = IsItemPinned(PinScope.Group, menuGroup.Key);
            var pinLabel = isPinned ? Loc.Text("UnpinFromTop") : Loc.Text("PinToTop");
            var showDiscordSync = CanShowDiscordSyncMenu(snapshot, menuGroup);
            var menuWidth = MeasureMenuLabelWidth(156f * scale, pinLabel, scale, hasIcon: true);
            if (showDiscordSync)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("DiscordSyncMenu"), scale, hasIcon: true);
            if (state.ContextStatic is not null)
            {
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("RenameGroup"), scale, hasIcon: true);
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("DisbandStatic"), scale, hasIcon: true);
            }
            menuWidth = MeasureGroupIntegrationMenuWidth(state.ContextGroupIntegrations, menuWidth, scale);

            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-group-pin",
                    pinLabel,
                    menuWidth,
                    scale,
                    icon: isPinned ? ContextMenuIcon.Unpin : ContextMenuIcon.Pin
                )
            )
                TogglePin(snapshot, PinScope.Group, menuGroup.Key);

            if (
                showDiscordSync
                && ChatVisuals.ContextMenuItem(
                    "##ctx-group-discord-sync",
                    Loc.Text("DiscordSyncMenu"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.DiscordSync
                )
            )
                OpenDiscordSyncModal(snapshot, menuGroup);

            if (state.ContextStatic is { } menuStatic)
            {
                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-group-rename",
                        Loc.Text("RenameGroup"),
                        menuWidth,
                        scale,
                        icon: ContextMenuIcon.Rename
                    )
                )
                    OpenRenameStaticModal(menuStatic.StableKey, menuStatic.Name);

                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-group-disband",
                        Loc.Text("DisbandStatic"),
                        menuWidth,
                        scale,
                        danger: true,
                        icon: ContextMenuIcon.Delete
                    )
                )
                    OpenDisbandStaticModal(menuStatic);
            }

            DrawGroupIntegrationMenuSections(
                state.ContextGroupIntegrations,
                hasPreviousSection: true,
                menuWidth,
                scale
            );
        }
    }

    private void DrawCurrentPartyBanner(SocialSnapshot snapshot, ActiveParty activeParty, float scale)
    {
        var origin = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var padX = 12f * scale;
        var padY = 10f * scale;
        var accentW = 3f * scale;
        var btnLabel = Loc.Text("Create");
        var btnFontSize = ImGui.GetFontSize() * 0.96f;
        var btnH = 28f * scale;
        var btnGap = 10f * scale;
        var btnW = Math.Clamp(
            ChatVisuals.CalcTextSize(btnLabel, btnFontSize).X + 24f * scale,
            56f * scale,
            MathF.Max(56f * scale, width * 0.34f)
        );

        var textLeft = origin.X + padX;
        var textWidth = MathF.Max(40f * scale, origin.X + width - padX - btnW - btnGap - textLeft);
        var titleText = Loc.Format("CurrentPartyBanner", activeParty.Members.Count);
        var hintText = Loc.Text("SaveCurrentPartyHint");
        var titleFontSize = ImGui.GetFontSize() * 0.94f;
        var hintFontSize = ImGui.GetFontSize() * 0.84f;
        var titleSize = ChatVisuals.CalcTextSize(titleText, titleFontSize, textWidth);
        var hintSize = ChatVisuals.CalcTextSize(hintText, hintFontSize, textWidth);
        var lineGap = 3f * scale;
        var textBlockH = titleSize.Y + lineGap + hintSize.Y;
        var bannerH = MathF.Max(btnH, textBlockH) + padY * 2f;
        var bannerSize = new Vector2(width, bannerH);

        var draw = ImGui.GetWindowDrawList();
        if (ImGui.IsRectVisible(origin, origin + bannerSize))
        {
            draw.AddRectFilled(origin, origin + bannerSize, ChatVisuals.Color(ChatVisuals.PartyBannerBg));
            draw.AddRectFilled(
                origin,
                new Vector2(origin.X + accentW, origin.Y + bannerH),
                ChatVisuals.Color(ChatVisuals.OutgoingBubble)
            );
            draw.AddLine(
                new Vector2(origin.X, origin.Y + bannerH - 1f),
                new Vector2(origin.X + width, origin.Y + bannerH - 1f),
                ChatVisuals.Color(ChatVisuals.PartyBannerDivider),
                MathF.Max(1f, scale)
            );

            var textTop = origin.Y + (bannerH - textBlockH) * 0.5f;
            var titlePos = new Vector2(textLeft, textTop);
            var titleCol = ChatVisuals.Color(ChatVisuals.Ink);
            var boldOffset = MathF.Max(0.55f, 0.6f * scale);
            ChatVisuals.AddText(draw, titlePos, titleFontSize, titleCol, titleText, textWidth);
            ChatVisuals.AddText(
                draw,
                titlePos + new Vector2(boldOffset, 0),
                titleFontSize,
                titleCol,
                titleText,
                textWidth
            );
            ChatVisuals.AddText(
                draw,
                new Vector2(textLeft, textTop + titleSize.Y + lineGap),
                hintFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                hintText,
                textWidth
            );
        }

        var visibleBtnLabel = ChatVisuals.TruncateSingleLine(
            btnLabel,
            btnFontSize,
            MathF.Max(16f * scale, btnW - 10f * scale)
        );
        var btnPos = new Vector2(origin.X + width - padX - btnW, origin.Y + (bannerH - btnH) * 0.5f);
        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##current-party-create-static",
                visibleBtnLabel,
                btnPos,
                new Vector2(btnW, btnH),
                primary: true,
                enabled: true,
                scale
            )
        )
        {
            OpenCreateStaticModal(activeParty);
        }
        else if (visibleBtnLabel != btnLabel && ImGui.IsItemHovered())
        {
            ChatVisuals.SetTooltip(btnLabel);
        }

        if (
            snapshot.TempParty is { } party
            && ImGui.IsWindowHovered()
            && ImGui.IsMouseHoveringRect(origin, origin + bannerSize)
            && ImGui.IsMouseClicked(ImGuiMouseButton.Right)
        )
        {
            var menu = CaptureGroupMenuIntegrations(snapshot, party);
            if (menu.HasAny)
            {
                sessionState.ContextPartyBannerIntegrations = menu;
                ImGui.OpenPopup("##current-party-menu");
            }
        }

        ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + bannerH));
        ImGui.Dummy(Vector2.Zero);
    }

    private void DrawSummaryError(float scale)
    {
        var state = sessionState;
        if (!state.SummariesSync.Failed)
            return;

        ImGui.SetCursorPos(new Vector2(12f * scale, 10f * scale));
        ImGui.TextColored(ChatVisuals.AlertText, Loc.Text("ReadConversationsFailed"));
        var retrying = IsRetryingMigration(messages);
        var label = Loc.Text("Retry");
        var availW = MathF.Max(60f * scale, ImGui.GetContentRegionAvail().X - 24f * scale);
        var btnW =
            ChatVisuals.MeasureCompactModalButton(label, scale, MathF.Min(120f * scale, availW))
            + (retrying ? 16f * scale : 0f);
        var btnH = 26f * scale;
        var btnPos = ImGui.GetCursorScreenPos() + new Vector2(12f * scale, 2f * scale);
        if (
            ChatVisuals.DrawCompactModalButton(
                ImGui.GetWindowDrawList(),
                "##retry-conversations",
                label,
                btnPos,
                new Vector2(btnW, btnH),
                enabled: !retrying,
                scale,
                alpha: 1f,
                loading: retrying
            )
        )
        {
            if (messages.HasMigrationFailure(CurrentSession!.ContentId))
                StartStoreMigrationRetry(messages, CurrentSession.ContentId);
            else
                state.SummariesSync.Invalidate();
        }

        ImGui.SetCursorScreenPos(new Vector2(btnPos.X - 12f * scale, btnPos.Y + btnH + 6f * scale));
        ImGui.Dummy(Vector2.Zero);
    }

    private void DrawChatsList(SocialSnapshot snapshot, float scale)
    {
        var state = sessionState;
        DrawSummaryError(scale);
        if (state.Rows.Length == 0)
        {
            if (state.SummariesSync.Failed)
                return;
            var loading = state.SummariesSync.IsQuerying || (!state.HiddenSync.Loaded && state.HiddenSync.IsQuerying);
            DrawListNotice(loading ? Loc.Text("LoadingConversations") : Loc.Text("ChatsEmpty"), scale);
            return;
        }

        var chatsKey = new ChatsListCacheKey(
            state.Rows,
            snapshot,
            state.ChatsSearch,
            state.NotesVersion,
            state.FriendTagsVersion,
            Loc.Culture,
            discordSync.IsMasterEnabled,
            discordSync.Revision
        );
        if (state.ChatsListCache is not { } chatsCache || chatsCache.Key != chatsKey)
        {
            var filteredChats = new List<CachedChatRow>(state.Rows.Length);
            foreach (var row in state.Rows)
            {
                var conversationDesc = snapshot.RefreshDescriptor(row.Conversation);
                var display = LocalizeChannelName(snapshot, conversationDesc);
                var tag = FormatChannelTag(snapshot, conversationDesc);
                var note = state.Notes.GetValueOrDefault(conversationDesc.Key);
                if (!MatchesChatSearch(snapshot, display, tag, state.ChatsSearch, note))
                    continue;

                var subtitle = row.Latest is { } latest
                    ? FormatPreview(conversationDesc.Key, latest)
                    : Loc.Text("NoMessagesPreview");
                filteredChats.Add(new CachedChatRow(conversationDesc, display, tag, subtitle));
            }

            chatsCache = new ChatsListCache(chatsKey, filteredChats.ToArray());
            state.ChatsListCache = chatsCache;
        }

        var visibleChats = chatsCache.FilteredRows;
        if (visibleChats.Length == 0)
        {
            DrawListNotice(Loc.Text("NoMatchingChats"), scale);
        }
        else
        {
            var rowHeight = ListRowHeight(scale);
            var (start, end) = ComputeVisibleRowRange(visibleChats.Length, rowHeight);
            var chatMenuOpen = ImGui.IsPopupOpen("##chat-row-menu");
            if (start > 0)
                ImGui.Dummy(new Vector2(0f, start * rowHeight));

            for (var i = start; i < end; i++)
            {
                var cached = visibleChats[i];
                var conversationDesc = cached.ConversationDesc;
                var isSelected = state.Selected?.Key == conversationDesc.Key;
                var isContextTarget = chatMenuOpen && state.ContextConversation?.Key == conversationDesc.Key;
                var nameColor = conversationDesc.Key.TryGetTellContentId(out var tellCid)
                    ? GetFriendNameColor(tellCid)
                    : GetGroupNameColor(conversationDesc.Key);
                DrawListRow(
                    cached.Display,
                    cached.Subtitle,
                    cached.Tag,
                    isSelected,
                    $"##chat-{conversationDesc.Key.StorageId}",
                    out var clicked,
                    out _,
                    out var rightClicked,
                    scale,
                    nameColor,
                    isPinned: IsItemPinned(PinScope.Chat, conversationDesc.Key),
                    discordSyncStatus: GetDiscordSyncStatus(conversationDesc.Key),
                    contextMenuOpen: isContextTarget
                );
                if (rightClicked)
                {
                    state.ContextConversation = conversationDesc;
                    if (conversationDesc.ToTellPeer() is { } peer)
                    {
                        var peerFriend = ResolvePlayerFriend(snapshot, peer);
                        state.ContextConversationPlayerIntegrations = CapturePlayerMenuIntegrations(
                            peerFriend ?? peer,
                            isFriend: peerFriend is not null,
                            allowTravel: true
                        );
                        state.ContextConversationGroupIntegrations = default;
                    }
                    else
                    {
                        state.ContextConversationPlayerIntegrations = default;
                        state.ContextConversationGroupIntegrations = CaptureGroupMenuIntegrations(
                            snapshot,
                            conversationDesc
                        );
                    }

                    ImGui.OpenPopup("##chat-row-menu");
                }
                else if (clicked)
                {
                    OpenConversation(conversationDesc);
                }
            }

            if (end < visibleChats.Length)
                ImGui.Dummy(new Vector2(0f, (visibleChats.Length - end) * rowHeight));
        }

        using var chatMenu = ChatVisuals.BeginContextMenu("##chat-row-menu", scale);
        if (chatMenu.IsOpen && state.ContextConversation is { } menuConv)
        {
            var isPinned = IsItemPinned(PinScope.Chat, menuConv.Key);
            var pinLabel = isPinned ? Loc.Text("UnpinFromTop") : Loc.Text("PinToTop");
            var isExistingStatic =
                menuConv.Key.Kind == ConversationKind.Static
                && snapshot.Statics is not null
                && snapshot.Statics.ContainsKey(menuConv.Key.StableKey);
            var canHide =
                (!menuConv.Key.IsTemporary || menuConv.EndedAt != 0)
                && state.Summaries.Any(row => row.Conversation.Key == menuConv.Key);
            var tellPeer = state.ContextConversationPlayerIntegrations.Player;
            var menuFriend = tellPeer is not null ? ResolvePlayerFriend(snapshot, tellPeer) : null;
            var canInspectGroup = tellPeer is null && CanInspectGroup(snapshot, menuConv);
            var showDiscordSync = CanShowDiscordSyncMenu(snapshot, menuConv);

            var menuWidth = MeasureMenuLabelWidth(156f * scale, pinLabel, scale, hasIcon: true);
            if (menuFriend is not null)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("ViewFriendProfile"), scale, hasIcon: true);
            else if (canInspectGroup)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("ViewGroupProfile"), scale, hasIcon: true);
            if (showDiscordSync)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("DiscordSyncMenu"), scale, hasIcon: true);
            if (menuConv.Key.IsTemporary || isExistingStatic)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("RenameGroup"), scale, hasIcon: true);
            if (canHide)
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("HideChat"), scale, hasIcon: true);
            menuWidth = tellPeer is not null
                ? MeasurePlayerIntegrationMenuWidth(state.ContextConversationPlayerIntegrations, menuWidth, scale)
                : MeasureGroupIntegrationMenuWidth(state.ContextConversationGroupIntegrations, menuWidth, scale);

            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-chat-pin",
                    pinLabel,
                    menuWidth,
                    scale,
                    icon: isPinned ? ContextMenuIcon.Unpin : ContextMenuIcon.Pin
                )
            )
                TogglePin(snapshot, PinScope.Chat, menuConv.Key);

            if (menuFriend is not null)
            {
                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-chat-view-friend-profile",
                        Loc.Text("ViewFriendProfile"),
                        menuWidth,
                        scale,
                        icon: ContextMenuIcon.ViewProfile
                    )
                )
                    SelectInspectedFriend(menuFriend, switchToContacts: true);
            }
            else if (canInspectGroup)
            {
                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-chat-view-group-profile",
                        Loc.Text("ViewGroupProfile"),
                        menuWidth,
                        scale,
                        icon: ContextMenuIcon.ViewGroupProfile
                    )
                )
                    SelectInspectedGroup(snapshot.RefreshDescriptor(menuConv), switchToGroups: true);
            }

            if (
                showDiscordSync
                && ChatVisuals.ContextMenuItem(
                    "##ctx-chat-discord-sync",
                    Loc.Text("DiscordSyncMenu"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.DiscordSync
                )
            )
                OpenDiscordSyncModal(snapshot, menuConv);

            DrawTempRenameItem(menuConv, scale, menuWidth);
            if (isExistingStatic)
            {
                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-chat-rename",
                        Loc.Text("RenameGroup"),
                        menuWidth,
                        scale,
                        icon: ContextMenuIcon.Rename
                    )
                )
                    OpenRenameStaticModal(menuConv.Key.StableKey, menuConv.DisplayName);
            }

            if (
                canHide
                && ChatVisuals.ContextMenuItem(
                    "##ctx-chat-hide",
                    Loc.Text("HideChat"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.Archive
                )
            )
                HideChatFromList(snapshot, menuConv);

            if (tellPeer is not null)
            {
                DrawPlayerIntegrationMenuSections(
                    state.ContextConversationPlayerIntegrations,
                    hasPreviousSection: true,
                    menuWidth,
                    scale
                );
            }
            else
            {
                DrawGroupIntegrationMenuSections(
                    state.ContextConversationGroupIntegrations,
                    hasPreviousSection: true,
                    menuWidth,
                    scale
                );
            }
        }
    }

    private static void DrawListNotice(string message, float scale)
    {
        var pad = 16f * scale;
        ImGui.SetCursorPos(new Vector2(pad, ImGui.GetCursorPosY() + pad));
        var wrapWidth = MathF.Max(40f * scale, ImGui.GetContentRegionAvail().X - pad);
        var wrapped = ChatVisuals.WrapText(message, ImGui.GetFont(), ImGui.GetFontSize(), wrapWidth);
        ImGui.TextColored(ChatVisuals.Muted, wrapped);
    }

    private void DrawListSyncButtons(PlayerSession? owner, float scale, ReadOnlySpan<ConversationKind> kinds)
    {
        if (owner is null)
            return;

        var pad = 16f * scale;
        var gap = 4f * scale;
        ImGui.SetCursorPosX(pad);
        var maxWidth = (ImGui.GetContentRegionAvail().X - pad - gap * (kinds.Length - 1)) / kinds.Length;
        for (var index = 0; index < kinds.Length; index++)
        {
            if (index > 0)
                ImGui.SameLine(0f, gap);
            DrawNativeListButton(owner, kinds[index], ImGui.GetCursorScreenPos(), maxWidth, scale);
        }
    }

    private void DrawNativeListButton(
        PlayerSession owner,
        ConversationKind kind,
        Vector2 pos,
        float maxWidth,
        float scale
    )
    {
        var label = Loc.Text(
            kind switch
            {
                ConversationKind.Tell => "FriendList",
                ConversationKind.FreeCompany => "FreeCompanyTag",
                ConversationKind.Linkshell => "LinkshellTag",
                ConversationKind.CrossWorldLinkshell => "CrossWorldLinkshellTag",
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            }
        );
        var width = ChatVisuals.MeasureCompactModalButton(label, scale, maxWidth);
        var size = new Vector2(width, NativeListButtonHeight * scale);
        if (
            ChatVisuals.DrawCompactModalButton(
                ImGui.GetWindowDrawList(),
                $"##open-native-{kind}",
                label,
                pos,
                size,
                enabled: true,
                scale,
                alpha: 1f
            )
        )
        {
            _ = Plugin.Framework.RunOnFrameworkThread(() => directory.OpenNativeList(owner, kind));
        }
    }

    private void DrawListRow(
        ConversationDescriptor conversationDesc,
        string? subtitle,
        string trailingTag,
        bool isSelected,
        string id,
        out bool clicked,
        out bool doubleClicked,
        out bool rightClicked,
        float scale,
        Vector4? nameColor = null,
        Vector4? tagColor = null,
        Vector4? leftAccent = null,
        Vector4? rowBgOverride = null,
        bool isPinned = false,
        string? externalNoteTooltip = null,
        DiscordSyncStatusSnapshot discordSyncStatus = default,
        bool contextMenuOpen = false
    )
    {
        var origin = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var rowHeight = ListRowHeight(scale);
        var size = new Vector2(width, rowHeight);

        clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        doubleClicked = hovered && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left);
        rightClicked = hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right);

        if (!ImGui.IsRectVisible(origin, origin + size))
            return;

        var draw = ImGui.GetWindowDrawList();
        var isRowHighlighted = isSelected || contextMenuOpen;
        var highlight = ChatVisuals.UpdateRowHighlight(id, isRowHighlighted, hovered);
        var usePinnedStyle = isPinned && rowBgOverride is null;
        Vector4 actualRowBg;
        if (usePinnedStyle)
        {
            actualRowBg = isRowHighlighted
                ? ChatVisuals.AnniversaryRowHover
                : Vector4.Lerp(ChatVisuals.PinnedRowBg, ChatVisuals.PinnedRowHover, highlight);
            draw.AddRectFilled(origin, origin + size, ChatVisuals.Color(actualRowBg));
        }
        else if (rowBgOverride is { } bgOverride)
        {
            actualRowBg = isRowHighlighted
                ? Vector4.Lerp(bgOverride, ChatVisuals.MatchSuccessText, 0.12f)
                : Vector4.Lerp(bgOverride, Vector4.Lerp(bgOverride, ChatVisuals.White, 0.22f), highlight);
            draw.AddRectFilled(origin, origin + size, ChatVisuals.Color(actualRowBg));
        }
        else
        {
            actualRowBg =
                highlight > 0.001f
                    ? Vector4.Lerp(ChatVisuals.ListBg, ChatVisuals.ListHover, highlight)
                    : ChatVisuals.ListBg;
            if (highlight > 0.001f)
                draw.AddRectFilled(origin, origin + size, ChatVisuals.Color(actualRowBg));
        }

        if (leftAccent is { } accent)
            draw.AddRectFilled(
                origin,
                new Vector2(origin.X + 3f * scale, origin.Y + rowHeight),
                ChatVisuals.Color(accent)
            );

        draw.AddLine(
            new Vector2(origin.X, origin.Y + rowHeight - 1f),
            new Vector2(origin.X + width, origin.Y + rowHeight - 1f),
            ChatVisuals.Color(usePinnedStyle ? ChatVisuals.AnniversaryDivider : ChatVisuals.Divider),
            1f
        );

        draw.PushClipRect(origin, origin + size, true);

        var padX = 12f * scale;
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

        ChatVisuals.DrawListAvatarCornerBadges(
            draw,
            avatarPos,
            actualRowBg,
            isPinned,
            discordSyncStatus,
            scale,
            out var syncBadgeCenter,
            out var syncBadgeRadius
        );
        if (
            hovered
            && syncBadgeRadius > 0f
            && !ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup)
            && Vector2.DistanceSquared(ImGui.GetIO().MousePos, syncBadgeCenter) <= syncBadgeRadius * syncBadgeRadius
        )
        {
            ShowDiscordSyncBadgeTooltip(discordSyncStatus);
        }

        ApplyPeripheralRowGlitch(conversationDesc.Key, isSelected, hovered, ref subtitle, ref trailingTag);
        var tagFontSize = ImGui.GetFontSize() * 0.84f;
        var maxTagWidth = MathF.Min(96f * scale, width * 0.30f);
        var tagText = ChatVisuals.TruncateSingleLine(trailingTag, tagFontSize, maxTagWidth);
        var tagSize = ChatVisuals.CalcTextSize(tagText, tagFontSize);
        var tagX = origin.X + width - padX - tagSize.X;
        var tagY = origin.Y + (rowHeight - tagSize.Y) * 0.5f;
        if (tagText.Length > 0)
            ChatVisuals.AddText(
                draw,
                new Vector2(tagX, tagY),
                tagFontSize,
                ChatVisuals.Color(tagColor ?? ChatVisuals.Muted),
                tagText
            );

        var textLeft = avatarPos.X + avatarSize + 10f * scale;
        var rightEdge = tagText.Length > 0 ? tagX - 10f * scale : origin.X + width - padX;
        var textWidth = MathF.Max(20f * scale, rightEdge - textLeft);
        var nameFontSize = ImGui.GetFontSize() * 1.04f;
        var nameText = ChatVisuals.TruncateSingleLine(conversationDesc.DisplayName, nameFontSize, textWidth);
        var nameSize = ChatVisuals.CalcTextSize(nameText, nameFontSize);

        var titleColor = ChatVisuals.Color(nameColor ?? ChatVisuals.Ink);
        if (!string.IsNullOrEmpty(subtitle))
        {
            var subFontSize = ImGui.GetFontSize() * 0.88f;
            var subText = ChatVisuals.TruncateSingleLine(subtitle, subFontSize, textWidth);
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
            if (
                hovered
                && !string.IsNullOrEmpty(externalNoteTooltip)
                && !ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup)
                && ImGui.IsMouseHoveringRect(
                    new Vector2(textLeft, blockY + nameSize.Y),
                    new Vector2(rightEdge, origin.Y + rowHeight)
                )
            )
            {
                DrawPlayerTrackNoteTooltip(externalNoteTooltip, scale);
            }
        }
        else
        {
            var nameY = origin.Y + (rowHeight - nameSize.Y) * 0.5f;
            ChatVisuals.AddBoldText(draw, new Vector2(textLeft, nameY), nameFontSize, titleColor, nameText, scale);
        }

        draw.PopClipRect();
    }

    private void Reorder(SocialSnapshot snapshot)
    {
        var state = sessionState;
        if (!state.HiddenSync.Loaded && !state.HiddenSync.Failed)
        {
            state.Rows = state.Selected is { } activeSelected
                ? [new ConversationSummary(snapshot.RefreshDescriptor(activeSelected), null, null)]
                : [];
            state.HiddenRows = [];
            return;
        }

        IEnumerable<ConversationSummary> rows = state.Summaries;
        if (snapshot.TempParty is { } tempParty && !state.Summaries.Any(row => row.Conversation.Key == tempParty.Key))
            rows = rows.Append(new(tempParty, null, tempParty.StartedAt));
        if (
            snapshot.TempAlliance is { } tempAlliance
            && !state.Summaries.Any(row => row.Conversation.Key == tempAlliance.Key)
        )
            rows = rows.Append(new(tempAlliance, null, tempAlliance.StartedAt));
        IEnumerable<ConversationSummary> visible = rows.Where(row => !state.Hidden.Contains(row.Conversation.Key))
            .Select(row => row with { Conversation = snapshot.RefreshDescriptor(row.Conversation) });
        if (
            state.Selected is { } current
            && !state.Hidden.Contains(current.Key)
            && !visible.Any(row => row.Conversation.Key == current.Key)
        )
            visible = visible.Append(new ConversationSummary(current, null, null));

        var pinnedFirst = visible.OrderByDescending(row => IsItemPinned(PinScope.Chat, row.Conversation.Key));
        IOrderedEnumerable<ConversationSummary> ranked;
        if (sortByRecent)
        {
            ranked = sortAscending
                ? pinnedFirst
                    .ThenBy(row => row.LastSentAt is null ? 1 : 0)
                    .ThenBy(row => row.LastSentAt)
                    .ThenBy(row => row.Latest?.Id)
                    .ThenBy(
                        row => LocalizeChannelName(snapshot, row.Conversation).DisplayName,
                        StringComparer.OrdinalIgnoreCase
                    )
                : pinnedFirst
                    .ThenByDescending(row => row.LastSentAt)
                    .ThenByDescending(row => row.Latest?.Id)
                    .ThenBy(
                        row => LocalizeChannelName(snapshot, row.Conversation).DisplayName,
                        StringComparer.OrdinalIgnoreCase
                    );
        }
        else
        {
            ranked = sortAscending
                ? pinnedFirst.ThenBy(
                    row => LocalizeChannelName(snapshot, row.Conversation).DisplayName,
                    StringComparer.OrdinalIgnoreCase
                )
                : pinnedFirst.ThenByDescending(
                    row => LocalizeChannelName(snapshot, row.Conversation).DisplayName,
                    StringComparer.OrdinalIgnoreCase
                );
        }

        state.Rows = ranked
            .ThenBy(row => row.Conversation.WorldName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Conversation.Key.StorageId, StringComparer.Ordinal)
            .ToArray();

        state.HiddenRows = state
            .Summaries.Where(row => state.Hidden.Contains(row.Conversation.Key))
            .Select(row => row with { Conversation = snapshot.RefreshDescriptor(row.Conversation) })
            .OrderByDescending(row => row.LastSentAt)
            .ThenByDescending(row => row.Latest?.Id)
            .ThenBy(
                row => LocalizeChannelName(snapshot, row.Conversation).DisplayName,
                StringComparer.OrdinalIgnoreCase
            )
            .ThenBy(row => row.Conversation.WorldName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Conversation.Key.StorageId, StringComparer.Ordinal)
            .ToArray();
    }

    private static List<GroupListItem> BuildActiveGroupItems(SocialSnapshot snapshot)
    {
        var items = new List<GroupListItem>();
        var matchedStatic = snapshot.FindMatchedStatic();
        if (matchedStatic is not null)
        {
            items.Add(
                new GroupListItem(
                    matchedStatic.ToDescriptor(),
                    Loc.Format("MatchedMemberCount", matchedStatic.Members.Count),
                    Loc.Text("StaticMatchedBadge"),
                    matchedStatic,
                    IsMatched: true
                )
            );
        }

        if (snapshot.FreeCompany is { } fc)
            items.Add(new GroupListItem(fc.ToDescriptor(), Loc.Text("FreeCompany"), Loc.Text("FreeCompanyTag"), null));

        foreach (var (slot, cwls) in snapshot.CrossWorldLinkshells.OrderBy(pair => pair.Key))
            items.Add(
                new GroupListItem(
                    cwls.ToDescriptor(),
                    Loc.Text("CrossWorldLinkshell"),
                    $"{Loc.Text("CrossWorldLinkshellTag")} {slot}",
                    null
                )
            );

        foreach (var (slot, ls) in snapshot.Linkshells.OrderBy(pair => pair.Key))
            items.Add(
                new GroupListItem(ls.ToDescriptor(), Loc.Text("Linkshell"), $"{Loc.Text("LinkshellTag")} {slot}", null)
            );

        if (snapshot.Statics is not null)
        {
            foreach (
                var group in snapshot
                    .Statics.Values.Where(s =>
                        matchedStatic is null || !StringComparer.Ordinal.Equals(s.StableKey, matchedStatic.StableKey)
                    )
                    .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(s => s.CreatedAt)
            )
            {
                var match = snapshot.EvaluateStaticParty(group);
                var subtitle = match.HasMultiplePresent
                    ? (
                        match.ExtraCount > 0
                            ? Loc.Format(
                                "StaticPartyPartialWithExtra",
                                match.PresentCount,
                                match.TotalCount,
                                match.ExtraCount
                            )
                            : Loc.Format("StaticPartyPartial", match.PresentCount, match.TotalCount)
                    )
                    : Loc.Format("MemberCount", group.Members.Count);
                items.Add(new GroupListItem(group.ToDescriptor(), subtitle, Loc.Text("Static"), group));
            }
        }

        return items;
    }

    private static string FormatPreview(ConversationKey key, ChatMessage latest)
    {
        if (latest.IsSystem)
            return latest.Body;

        if (latest.Outgoing)
            return Loc.Format("OutgoingPreview", latest.Body);

        return key.IsGroup && !string.IsNullOrWhiteSpace(latest.Sender.Name)
            ? $"{latest.Sender.Name}: {latest.Body}"
            : latest.Body;
    }

    private static bool MatchesFriendSearch(
        PlayerIdentity peer,
        string query,
        string? note = null,
        IReadOnlyList<string>? tags = null
    )
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
            return true;

        if (
            peer.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || peer.World.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || MatchesNoteQuery(note, trimmed)
        )
        {
            return true;
        }

        if (tags is not null)
        {
            foreach (var tag in tags)
            {
                if (tag.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    private static bool MatchesGroupSearch(GroupListItem item, string displayName, string query, string? note)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
            return true;

        if (
            displayName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || item.Tag.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || item.Subtitle.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || MatchesNoteQuery(note, trimmed)
        )
        {
            return true;
        }

        return item.Static is { } group
            && group.Members.Any(member => member.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    private bool MatchesChatSearch(
        SocialSnapshot snapshot,
        ConversationDescriptor conversationDesc,
        string tag,
        string query,
        string? note = null
    )
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
            return true;

        if (conversationDesc.ToTellPeer() is { } peer)
            return MatchesFriendSearch(peer, trimmed, note, GetFriendTags(peer.ContentId));

        if (
            conversationDesc.DisplayName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || conversationDesc.WorldName.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || tag.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || MatchesNoteQuery(note, trimmed)
        )
        {
            return true;
        }

        return conversationDesc.Key.Kind == ConversationKind.Static
            && snapshot.Statics is not null
            && snapshot.Statics.TryGetValue(conversationDesc.Key.StableKey, out var group)
            && group.Members.Any(member => member.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    internal static float ListRowHeight(float scale) => SnapHeight(60f * scale);

    private static (int Start, int End) ComputeVisibleRowRange(int totalCount, float rowHeight) =>
        ComputeVisibleRowRange(
            totalCount,
            rowHeight,
            ImGui.GetCursorPosY(),
            ImGui.GetScrollY(),
            ImGui.GetWindowHeight()
        );

    internal static (int Start, int End) ComputeVisibleRowRange(
        int totalCount,
        float rowHeight,
        float listTopY,
        float scrollY,
        float windowHeight
    )
    {
        if (totalCount <= 0 || rowHeight <= 0f)
            return (0, 0);

        var viewHeight = MathF.Max(rowHeight, windowHeight);
        var relTop = scrollY - listTopY;
        var relBottom = relTop + viewHeight;
        var start = Math.Clamp((int)MathF.Floor(relTop / rowHeight) - 1, 0, totalCount);
        var end = Math.Clamp((int)MathF.Ceiling(relBottom / rowHeight) + 1, start, totalCount);
        return (start, end);
    }

    private static bool MatchesNoteQuery(string? note, string trimmedQuery) =>
        !string.IsNullOrEmpty(note)
        && (
            note.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase)
            || (
                note.Contains('\n', StringComparison.Ordinal)
                && ChatVisuals.NormalizeSingleLine(note).Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase)
            )
        );
}
