using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Utility;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Integrations;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private PlayerIdentity? ResolvePlayerFriend(SocialSnapshot snapshot, PlayerIdentity player)
    {
        if (snapshot.Friends is null)
            return null;

        if (player.ContentId != 0 && player.ContentId == CurrentSession?.ContentId)
            return null;

        if (player.ContentId != 0)
            return snapshot.Friends.GetValueOrDefault(player.ContentId);

        if (string.IsNullOrWhiteSpace(player.Name))
            return null;

        if (player.WorldId == 0 && string.IsNullOrWhiteSpace(player.World))
            return null;

        return snapshot.ResolveTellPeer(
            new TellPeer(player.Name, player.WorldId, string.IsNullOrEmpty(player.World) ? null : player.World)
        );
    }

    private double nextMenuRefresh;
    private bool liveMenuLifestreamBusy;

    private void RefreshMenuAvailability()
    {
        integrations.RefreshPluginAvailability(force: true);
        nextMenuRefresh = ImGui.GetTime() + 0.5;
    }

    private PlayerMenuIntegrationState CapturePlayerMenuIntegrations(
        PlayerIdentity player,
        bool isFriend,
        bool allowTravel
    )
    {
        RefreshMenuAvailability();

        var showLodestone = config.Integrations.UseLodestone && !string.IsNullOrWhiteSpace(player.Name);
        var showTomestone = config.Integrations.UseTomestone && integrations.BuildTomestoneUrl(player) is not null;
        var showFFLogs = integrations.CanFetchFFLogsCharacter(player);

        var worldTravel = WorldTravelKind.None;
        var travelWorldName = string.Empty;
        var showFriendHousing = false;
        if (allowTravel)
        {
            worldTravel = integrations.GetWorldTravelKind(player);
            if (worldTravel != WorldTravelKind.None)
            {
                travelWorldName = integrations.TryResolvePublicWorld(player, out _, out var resolvedWorld)
                    ? resolvedWorld
                    : player.World;
            }

            showFriendHousing = integrations.IsSameHomeWorldFriend(CurrentSession, player, isFriend);
        }

        var lifestreamBusy =
            (worldTravel != WorldTravelKind.None || showFriendHousing) && integrations.IsLifestreamBusy();
        liveMenuLifestreamBusy = lifestreamBusy;
        return new PlayerMenuIntegrationState(
            player,
            allowTravel,
            showLodestone,
            showTomestone,
            showFFLogs,
            worldTravel,
            travelWorldName,
            showFriendHousing,
            lifestreamBusy
        );
    }

    private GroupMenuIntegrationState CaptureGroupMenuIntegrations(
        SocialSnapshot snapshot,
        ConversationDescriptor conversation
    )
    {
        RefreshMenuAvailability();

        var showFFLogsParty =
            config.Integrations.UseFFLogsViewer
            && integrations.IsFFLogsViewerLoaded
            && PluginIntegrationService.IsActivePartyConversation(snapshot, conversation);
        var showFcHouse =
            conversation.Key.Kind == ConversationKind.FreeCompany
            && snapshot.FreeCompany?.Key == conversation.Key
            && integrations.HasFreeCompanyHouse();
        var lifestreamBusy = showFcHouse && integrations.IsLifestreamBusy();
        liveMenuLifestreamBusy = lifestreamBusy;
        return new GroupMenuIntegrationState(
            conversation,
            showFFLogsParty ? snapshot.Party?.RosterKey : null,
            showFcHouse,
            lifestreamBusy
        );
    }

    private static float MeasureMenuLabelWidth(
        float currentWidth,
        string label,
        float scale,
        bool hasIcon = true,
        bool hasSubMenu = false
    )
    {
        var fontSize = ImGui.GetFontSize() * 0.96f;
        return MathF.Max(
            currentWidth,
            ChatVisuals.CalcTextSize(label, fontSize).X
                + ChatVisuals.ContextMenuItemExtraWidth(scale, hasIcon, hasSubMenu)
        );
    }

    private static float MeasurePlayerIntegrationMenuWidth(
        in PlayerMenuIntegrationState state,
        float baseWidth,
        float scale
    )
    {
        var width = baseWidth;
        if (state.ShowLodestone)
            width = MeasureMenuLabelWidth(width, Loc.Text("OpenLodestone"), scale, hasIcon: true);
        if (state.ShowTomestone)
            width = MeasureMenuLabelWidth(width, Loc.Text("OpenTomestone"), scale, hasIcon: true);
        if (state.ShowFFLogs)
            width = MeasureMenuLabelWidth(width, Loc.Text("ViewFFLogs"), scale, hasIcon: true);
        if (state.WorldTravel == WorldTravelKind.SameDataCenter)
            width = MeasureMenuLabelWidth(
                width,
                Loc.Format("LifestreamTravelToWorld", state.TravelWorldName),
                scale,
                hasIcon: true
            );
        else if (state.WorldTravel == WorldTravelKind.CrossDataCenter)
            width = MeasureMenuLabelWidth(
                width,
                Loc.Format("LifestreamTravelToWorldCrossDc", state.TravelWorldName),
                scale,
                hasIcon: true
            );
        if (state.ShowFriendHousing)
            width = MeasureMenuLabelWidth(
                width,
                Loc.Text("LifestreamVisitFriendHouse"),
                scale,
                hasIcon: true,
                hasSubMenu: true
            );
        return width;
    }

    private static float MeasureGroupIntegrationMenuWidth(
        in GroupMenuIntegrationState state,
        float baseWidth,
        float scale
    )
    {
        var width = baseWidth;
        if (state.ShowFFLogsParty)
            width = MeasureMenuLabelWidth(width, Loc.Text("ViewFFLogs"), scale, hasIcon: true);
        if (state.ShowFcHouse)
            width = MeasureMenuLabelWidth(width, Loc.Text("LifestreamTeleportFcHouse"), scale, hasIcon: true);
        return width;
    }

    private bool ValidatePlayerMenuState(
        in PlayerMenuIntegrationState state,
        out PlayerIdentity? liveFriend,
        out bool lifestreamBusy
    )
    {
        var player = state.Player;
        liveFriend = ResolvePlayerFriend(directory.Current, player);
        if ((liveFriend is not null && liveFriend != player) || (state.ShowFriendHousing && liveFriend is null))
        {
            lifestreamBusy = state.LifestreamBusy;
            return false;
        }

        if (ImGui.GetTime() >= nextMenuRefresh)
        {
            var refreshed = CapturePlayerMenuIntegrations(player, liveFriend is not null, state.AllowTravel);
            if ((refreshed with { LifestreamBusy = state.LifestreamBusy }) != state)
            {
                lifestreamBusy = refreshed.LifestreamBusy;
                return false;
            }

            liveMenuLifestreamBusy = refreshed.LifestreamBusy;
        }

        lifestreamBusy = liveMenuLifestreamBusy;
        return true;
    }

    private bool ValidateGroupMenuState(in GroupMenuIntegrationState state, out bool lifestreamBusy)
    {
        var snapshot = directory.Current;
        if (
            state.ShowFFLogsParty
            && (
                snapshot.Party?.RosterKey != state.PartyRosterKey
                || !PluginIntegrationService.IsActivePartyConversation(snapshot, state.Conversation)
            )
        )
        {
            lifestreamBusy = state.LifestreamBusy;
            return false;
        }

        if (ImGui.GetTime() >= nextMenuRefresh)
        {
            var refreshed = CaptureGroupMenuIntegrations(snapshot, state.Conversation);
            if ((refreshed with { LifestreamBusy = state.LifestreamBusy }) != state)
            {
                lifestreamBusy = refreshed.LifestreamBusy;
                return false;
            }

            liveMenuLifestreamBusy = refreshed.LifestreamBusy;
        }

        lifestreamBusy = liveMenuLifestreamBusy;
        return true;
    }

    private void DrawPlayerIntegrationMenuSections(
        in PlayerMenuIntegrationState state,
        bool hasPreviousSection,
        float menuWidth,
        float scale
    )
    {
        if (!ValidatePlayerMenuState(state, out _, out var lifestreamBusy))
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        DrawValidatedPlayerIntegrationMenuSections(state, hasPreviousSection, menuWidth, scale, lifestreamBusy);
    }

    private void DrawValidatedPlayerIntegrationMenuSections(
        in PlayerMenuIntegrationState state,
        bool hasPreviousSection,
        float menuWidth,
        float scale,
        bool lifestreamBusy
    )
    {
        var player = state.Player;

        if (state.HasInfoSection)
        {
            if (hasPreviousSection)
                ChatVisuals.ContextMenuSeparator(menuWidth, scale);

            if (
                state.ShowLodestone
                && ChatVisuals.ContextMenuItem(
                    "##ctx-int-lodestone",
                    Loc.Text("OpenLodestone"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.Lodestone
                )
            )
            {
                Util.OpenLink(avatars.GetLodestoneUrl(player));
            }

            if (
                state.ShowTomestone
                && ChatVisuals.ContextMenuItem(
                    "##ctx-int-tomestone",
                    Loc.Text("OpenTomestone"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.Tomestone
                )
            )
            {
                integrations.TryOpenTomestone(player);
            }

            if (
                state.ShowFFLogs
                && ChatVisuals.ContextMenuItem(
                    "##ctx-int-fflogs",
                    Loc.Text("ViewFFLogs"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.FFLogs
                )
            )
            {
                integrations.TryFetchFFLogsCharacter(player);
            }

            hasPreviousSection = true;
        }

        if (!state.HasTravelSection)
            return;

        if (hasPreviousSection)
            ChatVisuals.ContextMenuSeparator(menuWidth, scale);

        var busyTooltip = lifestreamBusy ? Loc.Text("LifestreamBusyTooltip") : null;
        if (state.WorldTravel == WorldTravelKind.SameDataCenter)
        {
            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-int-travel-world",
                    Loc.Format("LifestreamTravelToWorld", state.TravelWorldName),
                    menuWidth,
                    scale,
                    enabled: !lifestreamBusy,
                    disabledTooltip: busyTooltip,
                    icon: ContextMenuIcon.WorldTravel
                )
            )
            {
                if (
                    integrations.RequestWorldTravel(player, crossDcConfirmed: false)
                    == WorldTravelResult.ConfirmationRequired
                )
                    OpenCrossDcTravelModal(player, state.TravelWorldName);
            }
        }
        else if (state.WorldTravel == WorldTravelKind.CrossDataCenter)
        {
            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-int-travel-crossdc",
                    Loc.Format("LifestreamTravelToWorldCrossDc", state.TravelWorldName),
                    menuWidth,
                    scale,
                    enabled: !lifestreamBusy,
                    disabledTooltip: busyTooltip,
                    icon: ContextMenuIcon.WorldTravel
                )
            )
            {
                OpenCrossDcTravelModal(player, state.TravelWorldName);
            }
        }

        if (state.ShowFriendHousing)
        {
            var closeParent = false;
            using (
                var houseSub = ChatVisuals.BeginContextSubMenu(
                    "##ctx-int-friend-housing",
                    Loc.Text("LifestreamVisitFriendHouse"),
                    menuWidth,
                    scale,
                    enabled: !lifestreamBusy,
                    disabledTooltip: busyTooltip,
                    icon: ContextMenuIcon.House
                )
            )
            {
                if (houseSub.IsOpen)
                {
                    var privateLabel = Loc.Text("LifestreamFriendPrivateHouse");
                    var apartmentLabel = Loc.Text("LifestreamFriendApartment");
                    var fcLabel = Loc.Text("LifestreamFriendFcHouse");
                    var subWidth = 140f * scale;
                    subWidth = MeasureMenuLabelWidth(subWidth, privateLabel, scale, hasIcon: true);
                    subWidth = MeasureMenuLabelWidth(subWidth, apartmentLabel, scale, hasIcon: true);
                    subWidth = MeasureMenuLabelWidth(subWidth, fcLabel, scale, hasIcon: true);

                    if (
                        ChatVisuals.ContextMenuItem(
                            "##ctx-int-fh-private",
                            privateLabel,
                            subWidth,
                            scale,
                            icon: ContextMenuIcon.House
                        )
                    )
                    {
                        integrations.TryTravelToFriendHouse(player, FriendHousingTarget.PrivateHouse);
                        closeParent = true;
                    }

                    if (
                        ChatVisuals.ContextMenuItem(
                            "##ctx-int-fh-apartment",
                            apartmentLabel,
                            subWidth,
                            scale,
                            icon: ContextMenuIcon.Apartment
                        )
                    )
                    {
                        integrations.TryTravelToFriendHouse(player, FriendHousingTarget.Apartment);
                        closeParent = true;
                    }

                    if (
                        ChatVisuals.ContextMenuItem(
                            "##ctx-int-fh-fc",
                            fcLabel,
                            subWidth,
                            scale,
                            icon: ContextMenuIcon.FreeCompany
                        )
                    )
                    {
                        integrations.TryTravelToFriendHouse(player, FriendHousingTarget.FreeCompanyHouse);
                        closeParent = true;
                    }
                }
            }

            if (closeParent)
                ImGui.CloseCurrentPopup();
        }
    }

    private void DrawGroupIntegrationPopup(string popupId, in GroupMenuIntegrationState state, float scale)
    {
        using var menu = ChatVisuals.BeginContextMenu(popupId, scale);
        if (!menu.IsOpen || !state.HasAny)
            return;

        var width = MeasureGroupIntegrationMenuWidth(state, 156f * scale, scale);
        DrawGroupIntegrationMenuSections(state, hasPreviousSection: false, width, scale);
    }

    private void DrawGroupIntegrationMenuSections(
        in GroupMenuIntegrationState state,
        bool hasPreviousSection,
        float menuWidth,
        float scale
    )
    {
        if (!ValidateGroupMenuState(state, out var lifestreamBusy))
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        if (state.PartyRosterKey is { } rosterKey)
        {
            if (hasPreviousSection)
                ChatVisuals.ContextMenuSeparator(menuWidth, scale);

            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-int-fflogs-party",
                    Loc.Text("ViewFFLogs"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.FFLogs
                )
            )
                integrations.TryOpenFFLogsParty(state.Conversation, rosterKey);

            hasPreviousSection = true;
        }

        if (!state.ShowFcHouse)
            return;

        if (hasPreviousSection)
            ChatVisuals.ContextMenuSeparator(menuWidth, scale);

        var busyTooltip = lifestreamBusy ? Loc.Text("LifestreamBusyTooltip") : null;
        if (
            ChatVisuals.ContextMenuItem(
                "##ctx-int-fc-house",
                Loc.Text("LifestreamTeleportFcHouse"),
                menuWidth,
                scale,
                enabled: !lifestreamBusy,
                disabledTooltip: busyTooltip,
                icon: ContextMenuIcon.FreeCompany
            )
        )
        {
            integrations.TryTeleportToFreeCompanyHouse();
        }
    }

    private void DrawPlayerContextMenuPopup(string popupId, PlayerContextMenuState? state, float scale)
    {
        using var menu = ChatVisuals.BeginContextMenu(popupId, scale);
        if (!menu.IsOpen || state is not { } context)
            return;

        if (!ValidatePlayerMenuState(context.Integrations, out var liveFriend, out var lifestreamBusy))
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        var showDiscordSync =
            context.DiscordSyncTarget is { } syncTarget && CanShowDiscordSyncMenu(directory.Current, syncTarget);
        var menuWidth = 156f * scale;
        if (context.ShowOpenChat)
            menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("OpenChat"), scale, hasIcon: true);
        if (context.ShowViewProfile)
            menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("ViewFriendProfile"), scale, hasIcon: true);
        if (showDiscordSync)
            menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("DiscordSyncMenu"), scale, hasIcon: true);
        menuWidth = MeasurePlayerIntegrationMenuWidth(context.Integrations, menuWidth, scale);

        var hasOwnSection = false;
        if (context.ShowOpenChat && liveFriend is { } chatFriend)
        {
            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-pl-open-chat",
                    Loc.Text("OpenChat"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.OpenChat
                )
            )
            {
                CommitActiveNote();
                CloseColorPicker();
                OpenConversation(ConversationDescriptor.FromFriend(chatFriend));
            }

            hasOwnSection = true;
        }

        if (context.ShowViewProfile && liveFriend is { } profileFriend)
        {
            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-pl-view-profile",
                    Loc.Text("ViewFriendProfile"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.ViewProfile
                )
            )
            {
                SelectInspectedFriend(profileFriend, switchToContacts: true);
            }

            hasOwnSection = true;
        }

        if (
            showDiscordSync
            && ChatVisuals.ContextMenuItem(
                "##ctx-pl-discord-sync",
                Loc.Text("DiscordSyncMenu"),
                menuWidth,
                scale,
                icon: ContextMenuIcon.DiscordSync
            )
        )
        {
            OpenDiscordSyncModal(directory.Current, context.DiscordSyncTarget!);
            hasOwnSection = true;
        }
        else if (showDiscordSync)
        {
            hasOwnSection = true;
        }

        DrawValidatedPlayerIntegrationMenuSections(
            context.Integrations,
            hasOwnSection,
            menuWidth,
            scale,
            lifestreamBusy
        );
    }

    private void DrawGroupContextMenuPopup(string popupId, GroupContextMenuState? state, float scale)
    {
        using var menu = ChatVisuals.BeginContextMenu(popupId, scale);
        if (!menu.IsOpen || state is not { } context)
            return;

        var snapshot = directory.Current;
        if (context.ShowViewProfile && !CanInspectGroup(snapshot, context.Integrations.Conversation))
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        var showDiscordSync =
            context.DiscordSyncTarget is { } syncTarget && CanShowDiscordSyncMenu(snapshot, syncTarget);
        var menuWidth = 156f * scale;
        if (context.ShowViewProfile)
            menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("ViewGroupProfile"), scale, hasIcon: true);
        if (showDiscordSync)
            menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("DiscordSyncMenu"), scale, hasIcon: true);
        menuWidth = MeasureGroupIntegrationMenuWidth(context.Integrations, menuWidth, scale);

        var hasOwnSection = false;
        if (context.ShowViewProfile)
        {
            if (
                ChatVisuals.ContextMenuItem(
                    "##ctx-grp-view-profile",
                    Loc.Text("ViewGroupProfile"),
                    menuWidth,
                    scale,
                    icon: ContextMenuIcon.ViewGroupProfile
                )
            )
            {
                SelectInspectedGroup(
                    snapshot.RefreshDescriptor(context.Integrations.Conversation),
                    switchToGroups: true
                );
            }

            hasOwnSection = true;
        }

        if (
            showDiscordSync
            && ChatVisuals.ContextMenuItem(
                "##ctx-grp-discord-sync",
                Loc.Text("DiscordSyncMenu"),
                menuWidth,
                scale,
                icon: ContextMenuIcon.DiscordSync
            )
        )
        {
            OpenDiscordSyncModal(snapshot, context.DiscordSyncTarget!);
            hasOwnSection = true;
        }
        else if (showDiscordSync)
        {
            hasOwnSection = true;
        }

        DrawGroupIntegrationMenuSections(context.Integrations, hasOwnSection, menuWidth, scale);
    }

    private void OpenCrossDcTravelModal(PlayerIdentity target, string worldName)
    {
        if (CurrentSession is null || HasPendingStaticModalTask)
            return;

        CommitActiveNote();
        CloseColorPicker();
        CloseSettings(immediate: true);
        ResetCompletionState();
        sessionState.ClearComposerFocus();
        sessionState.ActiveModal = new CrossDcTravelModal(target, worldName);
    }

    private void DrawCrossDcTravelModal(CrossDcTravelModal modal, Vector2 winPos, Vector2 winSize, float scale)
    {
        if (
            DrawDangerConfirmModal(
                modal,
                Loc.Text("CrossDcTravelTitle"),
                Loc.Format("CrossDcTravelConfirm", modal.WorldName),
                errorText: null,
                Loc.Text("CrossDcTravelAction"),
                Loc.Text("CrossDcTravelAction"),
                winPos,
                winSize,
                scale,
                dangerConfirm: false
            )
        )
        {
            var target = modal.Target;
            CloseStaticModal();
            integrations.RequestWorldTravel(target, crossDcConfirmed: true);
        }
    }
}
