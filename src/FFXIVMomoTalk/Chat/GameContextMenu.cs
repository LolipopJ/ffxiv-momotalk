using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Integrations;
using Lumina.Excel.Sheets;

namespace FFXIVMomoTalk.Chat;

internal sealed class GameContextMenu(
    IContextMenu contextMenu,
    IDataManager data,
    SocialDirectory directory,
    Configuration config,
    Action<PlayerIdentity> onOpenFriend,
    Action<ActiveParty> onCreateStatic,
    Action<StaticGroup> onOpenStatic
) : IDisposable
{
    private const byte PinkR = 0xFC;
    private const byte PinkG = 0x96;
    private const byte PinkB = 0xAB;

    private ushort prefixColor;

    public void Attach()
    {
        prefixColor = ResolvePinkPrefixColor();
        contextMenu.OnMenuOpened += OnMenuOpened;
    }

    public void Dispose() => contextMenu.OnMenuOpened -= OnMenuOpened;

    internal static (bool FriendChat, bool StaticGroup) ResolveEnabledMenuEntries(
        IntegrationConfig integrations,
        bool isPartyAddon,
        bool hasPlayerTarget
    ) => (integrations.UseNativeFriendChat && hasPlayerTarget, integrations.UseNativeStaticGroup && isPartyAddon);

    private void OnMenuOpened(IMenuOpenedArgs args)
    {
        if (args.MenuType != ContextMenuType.Default)
            return;

        var isPartyAddon = args.AddonName is "_PartyList" or "PartyMemberList" or "SocialList";
        var hasPlayerTarget = IsPotentialPlayerTarget(args.Target);
        var (allowFriendChat, allowStaticGroup) = ResolveEnabledMenuEntries(
            config.Integrations,
            isPartyAddon,
            hasPlayerTarget
        );
        if (!allowFriendChat && !allowStaticGroup)
            return;

        var snapshot = directory.Update(rereadFriends: allowFriendChat, rereadSocial: allowStaticGroup);
        if (snapshot.Session is null)
            return;

        if (allowFriendChat && ResolveFriend(snapshot, args.Target) is { } friend)
            args.AddMenuItem(CreateMenuItem(Loc.Text("OpenMomoTalkChat"), _ => onOpenFriend(friend)));

        if (!allowStaticGroup || !snapshot.TryGetConfirmedParty(out var party) || snapshot.Statics is null)
            return;

        if (args.AddonName == "SocialList" && !IsTargetInParty(args.Target, party))
            return;

        if (snapshot.FindMatchedStatic() is { } matched)
        {
            args.AddMenuItem(CreateMenuItem(Loc.Text("OpenStaticGroup"), _ => onOpenStatic(matched)));
            return;
        }

        args.AddMenuItem(CreateMenuItem(Loc.Text("CreateStaticGroup"), _ => onCreateStatic(party)));
    }

    private MenuItem CreateMenuItem(string name, Action<IMenuItemClickedArgs> onClicked) =>
        new()
        {
            Name = name,
            PrefixChar = 'M',
            PrefixColor = prefixColor,
            OnClicked = onClicked,
        };

    private ushort ResolvePinkPrefixColor()
    {
        var bestRow = IMenuItem.DalamudDefaultPrefixColor;
        var bestDistance = int.MaxValue;
        foreach (var row in data.GetExcelSheet<UIColor>())
        {
            if (row.RowId is 0 or > ushort.MaxValue || (row.Dark & 0xFF) != 0xFF)
                continue;

            var r = (int)((row.Dark >> 24) & 0xFF);
            var g = (int)((row.Dark >> 16) & 0xFF);
            var b = (int)((row.Dark >> 8) & 0xFF);
            var dr = r - PinkR;
            var dg = g - PinkG;
            var db = b - PinkB;
            var distance = (dr * dr) + (dg * dg) + (db * db);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestRow = (ushort)row.RowId;
            }
        }

        return bestRow;
    }

    private static bool IsPotentialPlayerTarget(MenuTarget target) =>
        target is MenuTargetDefault playerTarget
        && playerTarget.TargetObject is null or IPlayerCharacter
        && (playerTarget.TargetContentId != 0 || !string.IsNullOrWhiteSpace(playerTarget.TargetName));

    private static PlayerIdentity? ResolveFriend(SocialSnapshot snapshot, MenuTarget target)
    {
        if (target is not MenuTargetDefault playerTarget)
            return null;

        if (playerTarget.TargetObject is not null and not IPlayerCharacter)
            return null;

        return ResolveFriendIdentity(
            snapshot,
            playerTarget.TargetContentId,
            playerTarget.TargetName,
            ResolveTargetWorldId(playerTarget)
        );
    }

    internal static PlayerIdentity? ResolveFriendIdentity(
        SocialSnapshot snapshot,
        ulong targetContentId,
        string? targetName,
        uint targetWorldId
    )
    {
        if (snapshot.Session is not { } session || snapshot.Friends is not { Count: > 0 } friends)
            return null;

        if (targetContentId != 0)
        {
            return targetContentId == session.ContentId ? null : friends.GetValueOrDefault(targetContentId);
        }

        if (targetWorldId == 0 || string.IsNullOrWhiteSpace(targetName))
            return null;

        var matched = snapshot.ResolveTellPeer(
            new TellPeer(targetName.Trim(), targetWorldId, null, HasPlayerPayload: true)
        );
        return matched is not null && matched.ContentId != session.ContentId ? matched : null;
    }

    private static uint ResolveTargetWorldId(MenuTargetDefault target)
    {
        if (
            target.TargetHomeWorld.RowId != 0
            && target.TargetHomeWorld.IsValid
            && target.TargetHomeWorld.Value.IsPublic
        )
            return target.TargetHomeWorld.RowId;

        if (
            target.TargetObject is IPlayerCharacter player
            && player.HomeWorld.RowId != 0
            && player.HomeWorld.IsValid
            && player.HomeWorld.Value.IsPublic
        )
        {
            return player.HomeWorld.RowId;
        }

        return 0;
    }

    private static bool IsTargetInParty(MenuTarget target, ActiveParty party)
    {
        if (target is not MenuTargetDefault playerTarget)
            return false;

        if (playerTarget.TargetContentId != 0)
            return party.Members.Any(member => member.ContentId == playerTarget.TargetContentId);

        if (string.IsNullOrWhiteSpace(playerTarget.TargetName))
            return false;

        var targetName = playerTarget.TargetName.Trim();
        var targetWorldId = ResolveTargetWorldId(playerTarget);
        return party.Members.Any(member =>
            StringComparer.OrdinalIgnoreCase.Equals(member.Name.Trim(), targetName)
            && (targetWorldId == 0 || member.WorldId == targetWorldId)
        );
    }
}
