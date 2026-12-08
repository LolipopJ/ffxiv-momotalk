using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Chat;

internal sealed class GameContextMenu(
    IContextMenu contextMenu,
    SocialDirectory directory,
    Action<PlayerIdentity> onOpenFriend,
    Action<ActiveParty> onCreateStatic,
    Action<StaticGroup> onOpenStatic) : IDisposable
{
    public void Attach() => contextMenu.OnMenuOpened += OnMenuOpened;

    public void Dispose() => contextMenu.OnMenuOpened -= OnMenuOpened;

    private void OnMenuOpened(IMenuOpenedArgs args)
    {
        if (args.MenuType != ContextMenuType.Default)
            return;

        var isPartyAddon = args.AddonName is "_PartyList" or "PartyMemberList" or "SocialList";
        var hasPlayerTarget = IsPotentialPlayerTarget(args.Target);
        if (!isPartyAddon && !hasPlayerTarget)
            return;

        var snapshot = directory.Update(rereadFriends: hasPlayerTarget, rereadSocial: isPartyAddon);
        if (snapshot.Session is null)
            return;

        if (hasPlayerTarget && ResolveFriend(snapshot, args.Target) is { } friend)
        {
            args.AddMenuItem(new MenuItem
            {
                Name = Loc.Text("OpenMomoTalkChat"),
                UseDefaultPrefix = true,
                OnClicked = _ => onOpenFriend(friend),
            });
        }

        if (!isPartyAddon || snapshot.Party is not { } party || snapshot.Statics is null)
            return;

        if (args.AddonName == "SocialList" && !IsTargetInParty(args.Target, party))
            return;

        if (snapshot.FindMatchedStatic() is { } matched)
        {
            args.AddMenuItem(new MenuItem
            {
                Name = Loc.Text("OpenStaticGroup"),
                UseDefaultPrefix = true,
                OnClicked = _ => onOpenStatic(matched),
            });
            return;
        }

        args.AddMenuItem(new MenuItem
        {
            Name = Loc.Text("CreateStaticGroup"),
            UseDefaultPrefix = true,
            OnClicked = _ => onCreateStatic(party),
        });
    }

    private static bool IsPotentialPlayerTarget(MenuTarget target) =>
        target is MenuTargetDefault playerTarget
        && playerTarget.TargetObject is null or IPlayerCharacter
        && (playerTarget.TargetContentId != 0 || !string.IsNullOrWhiteSpace(playerTarget.TargetName));

    private static PlayerIdentity? ResolveFriend(SocialSnapshot snapshot, MenuTarget target)
    {
        if (snapshot.Session is not { } session || snapshot.Friends is not { Count: > 0 } friends)
            return null;

        if (target is not MenuTargetDefault playerTarget)
            return null;

        if (playerTarget.TargetObject is not null and not IPlayerCharacter)
            return null;

        if (playerTarget.TargetContentId != 0)
        {
            return playerTarget.TargetContentId == session.ContentId
                ? null
                : friends.GetValueOrDefault(playerTarget.TargetContentId);
        }

        if (string.IsNullOrWhiteSpace(playerTarget.TargetName))
            return null;

        var targetName = playerTarget.TargetName.Trim();
        var targetWorldId = ResolveTargetWorldId(playerTarget);
        var matched = snapshot.ResolveTellPeer(new TellPeer(targetName, targetWorldId, null, HasPlayerPayload: true));
        return matched is not null && matched.ContentId != session.ContentId ? matched : null;
    }

    private static uint ResolveTargetWorldId(MenuTargetDefault target)
    {
        if (target.TargetHomeWorld.RowId != 0 && target.TargetHomeWorld.IsValid && target.TargetHomeWorld.Value.IsPublic)
            return target.TargetHomeWorld.RowId;

        if (target.TargetObject is IPlayerCharacter player
            && player.HomeWorld.RowId != 0
            && player.HomeWorld.IsValid
            && player.HomeWorld.Value.IsPublic)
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
            && (targetWorldId == 0 || member.WorldId == targetWorldId));
    }
}
