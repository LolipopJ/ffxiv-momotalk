#if DEBUG
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Debug;

internal sealed class ShowcaseSocialDirectory(
    SocialSnapshot initialSnapshot,
    StaticStore statics,
    MessageStore messages
) : ISocialDirectory
{
    private readonly Lock staticGate = new();
    private SocialSnapshot current = initialSnapshot;
    private long staticMutationGeneration;

    public SocialSnapshot Current => Volatile.Read(ref current);

    public void OpenNativeList(PlayerSession owner, ConversationKind kind)
    {
        _ = owner;
        _ = kind;
    }

    // Showcase rosters come directly from the seeded dataset.
    public void ReloadCachedLists() { }

    public void ReloadStatics()
    {
        var snapshot = Current;
        if (snapshot.Session is not { } owner)
            return;

        var expectedGen = Volatile.Read(ref staticMutationGeneration);
        _ = statics
            .ReadStaticsAsync(owner.ContentId)
            .ContinueWith(
                completed =>
                {
                    if (!completed.IsCompletedSuccessfully)
                        return;

                    lock (staticGate)
                    {
                        var latest = Current;
                        if (!ReferenceEquals(latest.Session, owner) || staticMutationGeneration != expectedGen)
                            return;

                        var map = completed.Result.ToDictionary(g => g.StableKey, StringComparer.Ordinal);
                        Volatile.Write(ref current, latest with { Statics = map });
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
    }

    public Task<StaticGroup?> CreateStaticAsync(PlayerSession owner, ActiveParty party, string rawName) =>
        CreateStaticAsync(owner, party.Members, rawName);

    public async Task<StaticGroup?> CreateStaticAsync(
        PlayerSession owner,
        IReadOnlyList<PlayerIdentity> rawMembers,
        string rawName
    )
    {
        var trimmed = rawName.Trim();
        var snapshot = Current;
        if (trimmed.Length == 0 || !ReferenceEquals(snapshot.Session, owner) || owner.ContentId == 0)
            return null;

        var membersByCid = new Dictionary<ulong, PlayerIdentity>();
        foreach (var member in rawMembers)
        {
            if (member.ContentId != 0)
                membersByCid.TryAdd(member.ContentId, member);
        }

        membersByCid[owner.ContentId] = owner.Player;
        if (membersByCid.Count is < 2 or > 8)
            return null;

        var orderedMembers = membersByCid
            .Values.OrderBy(m => m.ContentId == owner.ContentId ? 0 : 1)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.ContentId)
            .ToList();

        var rosterKey = ConversationKey.BuildStaticRosterKey(membersByCid.Keys);
        if (snapshot.Statics?.GetValueOrDefault(rosterKey) is { } existing)
            return existing;

        var group = new StaticGroup(rosterKey, trimmed, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), orderedMembers);
        var created = await statics.CreateStaticAsync(owner.ContentId, group).ConfigureAwait(false);
        var reformNotice = Loc.Format("StaticReformed", created.Name);
        await messages
            .RecordStaticReformedAsync(owner.ContentId, created.Key, created.Name, reformNotice, owner.Player)
            .ConfigureAwait(false);

        lock (staticGate)
        {
            staticMutationGeneration++;
            var latest = Current;
            if (ReferenceEquals(latest.Session, owner))
            {
                var nextStatics = latest.Statics is not null
                    ? new Dictionary<string, StaticGroup>(latest.Statics, StringComparer.Ordinal)
                    : new Dictionary<string, StaticGroup>(StringComparer.Ordinal);
                nextStatics[created.StableKey] = created;
                Volatile.Write(ref current, latest with { Statics = nextStatics });
            }
        }

        return created;
    }

    public async Task<StaticGroup?> RenameStaticAsync(PlayerSession owner, string stableKey, string rawName)
    {
        var trimmed = rawName.Trim();
        var snapshot = Current;
        if (
            trimmed.Length == 0
            || !ReferenceEquals(snapshot.Session, owner)
            || snapshot.Statics?.GetValueOrDefault(stableKey) is not { } existing
        )
            return null;

        if (!await statics.RenameStaticAsync(owner.ContentId, stableKey, trimmed).ConfigureAwait(false))
            return null;

        var renamed = existing with { Name = trimmed };
        var renameNotice = !StringComparer.Ordinal.Equals(existing.Name, trimmed)
            ? Loc.Format("StaticRenamed", existing.Name, trimmed)
            : null;
        await messages
            .RenameConversationAsync(
                owner.ContentId,
                renamed.Key,
                renamed.Name,
                renameNotice,
                renameNotice is not null ? owner.Player : null
            )
            .ConfigureAwait(false);

        lock (staticGate)
        {
            staticMutationGeneration++;
            var latest = Current;
            if (
                ReferenceEquals(latest.Session, owner)
                && latest.Statics is not null
                && latest.Statics.ContainsKey(stableKey)
            )
            {
                var nextStatics = new Dictionary<string, StaticGroup>(latest.Statics, StringComparer.Ordinal)
                {
                    [stableKey] = renamed,
                };
                Volatile.Write(ref current, latest with { Statics = nextStatics });
            }
        }

        return renamed;
    }

    public async Task<bool> DisbandStaticAsync(PlayerSession owner, string stableKey)
    {
        var snapshot = Current;
        if (
            !ReferenceEquals(snapshot.Session, owner)
            || snapshot.Statics?.GetValueOrDefault(stableKey) is not { } existing
        )
            return false;

        if (!await statics.DeleteStaticAsync(owner.ContentId, stableKey).ConfigureAwait(false))
            return false;

        var disbandNotice = Loc.Format("StaticDisbanded", existing.Name);
        await messages
            .RecordExistingOnlyAsync(
                new CapturedMessage(
                    owner,
                    existing.ToDescriptor(),
                    owner.Player,
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    Outgoing: true,
                    disbandNotice,
                    MessageKind.SilentSystem
                ),
                updateDisplayName: false
            )
            .ConfigureAwait(false);

        lock (staticGate)
        {
            staticMutationGeneration++;
            var latest = Current;
            if (ReferenceEquals(latest.Session, owner) && latest.Statics is not null)
            {
                var nextStatics = new Dictionary<string, StaticGroup>(latest.Statics, StringComparer.Ordinal);
                nextStatics.Remove(stableKey);
                Volatile.Write(ref current, latest with { Statics = nextStatics });
            }
        }

        return true;
    }
}
#endif
