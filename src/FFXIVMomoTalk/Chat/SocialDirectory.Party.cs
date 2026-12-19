using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace FFXIVMomoTalk.Chat;

internal sealed unsafe partial class SocialDirectory
{
    internal readonly record struct PartyReadResult(
        int ReportedCount,
        IReadOnlyDictionary<ulong, PlayerIdentity>? Members,
        bool IsUnresolved
    );

    private ActiveAlliance? ReadAlliance(PlayerSession session)
    {
        var manager = GroupManager.Instance();
        var group = manager == null ? null : manager->GetGroup();
        var proxy = InfoProxyCrossRealm.Instance();
        var mainAlliance = group != null && (group->IsAlliance || group->IsSmallGroupAlliance);
        var crossAlliance = proxy != null && (proxy->IsInAllianceRaid || proxy->GroupCount > 1);
        if (!mainAlliance && !crossAlliance)
            return null;

        var worlds = data.GetExcelSheet<World>();
        var local = new List<PlayerIdentity>();
        var cross = new List<PlayerIdentity>();
        void Add(List<PlayerIdentity> list, ulong id, string name, uint world)
        {
            if (!string.IsNullOrWhiteSpace(name))
                list.Add(
                    id == session.ContentId
                        ? session.Player
                        : new(id, name.Trim(), world, ResolveWorldName(worlds, world))
                );
        }
        if (mainAlliance)
        {
            foreach (
                ref var member in group->PartyMembers[..Math.Min((int)group->MemberCount, group->PartyMembers.Length)]
            )
                Add(local, member.ContentId, member.NameString, member.HomeWorld);
            foreach (ref var member in group->AllianceMembers)
                Add(local, member.ContentId, member.NameString, member.HomeWorld);
        }
        if (crossAlliance)
        {
            foreach (
                ref var team in proxy->CrossRealmGroups[
                    ..Math.Min((int)proxy->GroupCount, proxy->CrossRealmGroups.Length)
                ]
            )
            foreach (
                ref var member in team.GroupMembers[..Math.Min((int)team.GroupMemberCount, team.GroupMembers.Length)]
            )
                Add(cross, member.ContentId, member.NameString, (uint)Math.Max(0, (int)member.HomeWorld));
        }
        return ActiveAlliance.Merge(local, cross);
    }

    private ActiveParty? ReadActiveParty(PlayerSession session, out bool unresolved)
    {
        var worlds = data.GetExcelSheet<World>();
        var main = ReadMainGroupParty(session, worlds);
        PartyReadResult? cross = InfoProxyCrossRealm.IsCrossRealmParty() ? ReadCrossRealmParty(session, worlds) : null;
        return ResolveActiveParty(session, main, cross, out unresolved);
    }

    internal static ActiveParty? ResolveActiveParty(
        PlayerSession session,
        PartyReadResult main,
        PartyReadResult? cross,
        out bool unresolved
    )
    {
        if (main.IsUnresolved || cross is { IsUnresolved: true })
        {
            unresolved = true;
            return null;
        }

        IReadOnlyDictionary<ulong, PlayerIdentity>? selected;
        if (cross is { ReportedCount: > 0 } crossParty)
        {
            if (main.ReportedCount > crossParty.ReportedCount)
            {
                selected = main.Members;
            }
            else if (crossParty.ReportedCount > main.ReportedCount)
            {
                selected = crossParty.Members;
            }
            else if (
                main.Members is { } mainMembers
                && crossParty.Members is { } crossMembers
                && !HasSameMemberIds(mainMembers, crossMembers)
            )
            {
                unresolved = true;
                return null;
            }
            else
            {
                selected = crossParty.Members ?? main.Members;
            }
        }
        else
        {
            selected = main.Members;
        }

        unresolved = false;
        if (selected is null || selected.Count < 2 || !selected.ContainsKey(session.ContentId))
            return null;

        var ordered = selected
            .Values.OrderBy(m => m.ContentId == session.ContentId ? 0 : 1)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.ContentId)
            .ToArray();
        return new ActiveParty(ConversationKey.BuildStaticRosterKey(selected.Keys), ordered);
    }

    private static bool HasSameMemberIds(
        IReadOnlyDictionary<ulong, PlayerIdentity> left,
        IReadOnlyDictionary<ulong, PlayerIdentity> right
    )
    {
        if (left.Count != right.Count)
            return false;

        foreach (var id in left.Keys)
        {
            if (!right.ContainsKey(id))
                return false;
        }

        return true;
    }

    private static PartyReadResult ReadMainGroupParty(PlayerSession session, ExcelSheet<World> worlds)
    {
        var groupManager = GroupManager.Instance();
        if (groupManager is null)
            return new PartyReadResult(0, null, IsUnresolved: false);

        var group = groupManager->GetGroup();
        if (group is null || group->MemberCount == 0)
            return new PartyReadResult(0, null, IsUnresolved: false);

        var reportedCount = (int)group->MemberCount;
        if (reportedCount > group->PartyMembers.Length)
            return new PartyReadResult(reportedCount, null, IsUnresolved: true);

        var members = new Dictionary<ulong, PlayerIdentity>(reportedCount);
        for (var i = 0; i < reportedCount; i++)
        {
            ref var member = ref group->PartyMembers[i];
            if (member.ContentId == 0)
                return new PartyReadResult(reportedCount, null, IsUnresolved: true);

            if (member.ContentId == session.ContentId)
            {
                if (!members.TryAdd(session.ContentId, session.Player))
                    return new PartyReadResult(reportedCount, null, IsUnresolved: true);
                continue;
            }

            var name = member.NameString.Trim();
            if (name.Length == 0)
                return new PartyReadResult(reportedCount, null, IsUnresolved: true);

            var worldId = (uint)member.HomeWorld;
            var identity = new PlayerIdentity(member.ContentId, name, worldId, ResolveWorldName(worlds, worldId));
            if (!members.TryAdd(member.ContentId, identity))
                return new PartyReadResult(reportedCount, null, IsUnresolved: true);
        }

        if (reportedCount >= 2 && !members.ContainsKey(session.ContentId))
            return new PartyReadResult(reportedCount, null, IsUnresolved: true);

        return new PartyReadResult(reportedCount, members, IsUnresolved: false);
    }

    private static PartyReadResult ReadCrossRealmParty(PlayerSession session, ExcelSheet<World> worlds)
    {
        var crossRealm = InfoProxyCrossRealm.Instance();
        if (crossRealm is null)
            return new PartyReadResult(0, null, IsUnresolved: true);

        var groupIndex = crossRealm->LocalPlayerGroupIndex;
        if (groupIndex >= crossRealm->CrossRealmGroups.Length)
            return new PartyReadResult(0, null, IsUnresolved: true);

        ref var group = ref crossRealm->CrossRealmGroups[groupIndex];
        var reportedCount = (int)group.GroupMemberCount;
        if (reportedCount == 0 || reportedCount > group.GroupMembers.Length)
            return new PartyReadResult(reportedCount, null, IsUnresolved: true);

        var members = new Dictionary<ulong, PlayerIdentity>(reportedCount);
        for (var i = 0; i < reportedCount; i++)
        {
            ref var member = ref group.GroupMembers[i];
            if (member.ContentId == 0)
                return new PartyReadResult(reportedCount, null, IsUnresolved: true);

            if (member.ContentId == session.ContentId)
            {
                if (!members.TryAdd(session.ContentId, session.Player))
                    return new PartyReadResult(reportedCount, null, IsUnresolved: true);
                continue;
            }

            var name = member.NameString.Trim();
            if (name.Length == 0)
                return new PartyReadResult(reportedCount, null, IsUnresolved: true);

            var worldId = member.HomeWorld > 0 ? (uint)(ushort)member.HomeWorld : 0u;
            var identity = new PlayerIdentity(member.ContentId, name, worldId, ResolveWorldName(worlds, worldId));
            if (!members.TryAdd(member.ContentId, identity))
                return new PartyReadResult(reportedCount, null, IsUnresolved: true);
        }

        if (reportedCount >= 2 && !members.ContainsKey(session.ContentId))
            return new PartyReadResult(reportedCount, null, IsUnresolved: true);

        return new PartyReadResult(reportedCount, members, IsUnresolved: false);
    }

    private void SyncPartyMembers(PlayerSession owner, ActiveParty party)
    {
        List<PlayerIdentity>? changed = null;
        foreach (var member in party.Members)
        {
            if (syncedPartyMembers.TryGetValue(member.ContentId, out var prev) && prev == member)
                continue;

            syncedPartyMembers[member.ContentId] = member;
            changed ??= [];
            changed.Add(member);
        }

        if (changed is null || statics.IsIncompatibleFor(owner.ContentId))
            return;

        ObserveTask(statics.SyncMemberIdentitiesAsync(owner.ContentId, changed), "Failed to sync static member names.");
    }

    private static bool AllianceChanged(ActiveAlliance? previous, ActiveAlliance? next)
    {
        if (previous is null && next is null)
            return false;
        if (previous is null || next is null || previous.Members.Count != next.Members.Count)
            return true;

        for (var i = 0; i < previous.Members.Count; i++)
        {
            if (previous.Members[i] != next.Members[i])
                return true;
        }

        return false;
    }

    private static bool PartyChanged(ActiveParty? previous, ActiveParty? next)
    {
        if (previous is null && next is null)
            return false;
        if (previous is null || next is null)
            return true;
        if (
            !StringComparer.Ordinal.Equals(previous.RosterKey, next.RosterKey)
            || previous.Members.Count != next.Members.Count
        )
            return true;

        for (var i = 0; i < previous.Members.Count; i++)
        {
            if (previous.Members[i] != next.Members[i])
                return true;
        }

        return false;
    }
}
