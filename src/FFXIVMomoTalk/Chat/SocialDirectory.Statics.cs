namespace FFXIVMomoTalk.Chat;

internal sealed partial class SocialDirectory
{
    private readonly record struct ConfirmedStaticChange(
        PlayerSession Owner,
        string StableKey,
        StaticGroup? Group,
        long Revision
    );

    public Task<StaticGroup?> CreateStaticAsync(PlayerSession owner, ActiveParty party, string rawName) =>
        CreateStaticAsync(owner, party.Members, rawName);

    public Task<StaticGroup?> CreateStaticAsync(
        PlayerSession owner,
        IReadOnlyList<PlayerIdentity> rawMembers,
        string rawName
    )
    {
        var trimmed = rawName.Trim();
        var snapshot = Current;
        if (trimmed.Length == 0 || !ReferenceEquals(snapshot.Session, owner) || owner.ContentId == 0)
            return Task.FromResult<StaticGroup?>(null);

        var membersByCid = new Dictionary<ulong, PlayerIdentity>();
        foreach (var member in rawMembers)
        {
            if (member.ContentId != 0)
                membersByCid.TryAdd(member.ContentId, member);
        }

        membersByCid[owner.ContentId] = owner.Player;
        if (membersByCid.Count is < 2 or > 8)
            return Task.FromResult<StaticGroup?>(null);

        var orderedMembers = membersByCid
            .Values.OrderBy(m => m.ContentId == owner.ContentId ? 0 : 1)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.ContentId)
            .ToList();

        var rosterKey = ConversationKey.BuildStaticRosterKey(membersByCid.Keys);
        if (snapshot.Statics?.GetValueOrDefault(rosterKey) is { } existing)
            return Task.FromResult<StaticGroup?>(existing);

        var group = new StaticGroup(rosterKey, trimmed, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), orderedMembers);
        var culture = Loc.Culture;

        return statics
            .CreateStaticAsync(owner.ContentId, group)
            .ContinueWith<StaticGroup?>(
                completed => ConfirmStaticCreate(owner, completed.GetAwaiter().GetResult(), culture),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
    }

    public Task<StaticGroup?> RenameStaticAsync(PlayerSession owner, string stableKey, string rawName)
    {
        var trimmed = rawName.Trim();
        var snapshot = Current;
        if (
            trimmed.Length == 0
            || !ReferenceEquals(snapshot.Session, owner)
            || snapshot.Statics?.GetValueOrDefault(stableKey) is not { } existing
        )
            return Task.FromResult<StaticGroup?>(null);

        var culture = Loc.Culture;
        var renameNotice = !StringComparer.Ordinal.Equals(existing.Name, trimmed)
            ? string.Format(culture, Loc.TextFor(culture, "StaticRenamed"), existing.Name, trimmed)
            : null;

        return statics
            .RenameStaticAsync(owner.ContentId, stableKey, trimmed)
            .ContinueWith(
                completed =>
                    completed.GetAwaiter().GetResult()
                        ? ConfirmStaticWrite(owner, existing with { Name = trimmed }, renameNotice)
                        : null,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
    }

    public Task<bool> DisbandStaticAsync(PlayerSession owner, string stableKey)
    {
        var snapshot = Current;
        if (
            !ReferenceEquals(snapshot.Session, owner)
            || snapshot.Statics?.GetValueOrDefault(stableKey) is not { } existing
        )
        {
            return Task.FromResult(false);
        }

        var culture = Loc.Culture;
        var disbandNotice = string.Format(culture, Loc.TextFor(culture, "StaticDisbanded"), existing.Name);

        return statics
            .DeleteStaticAsync(owner.ContentId, stableKey)
            .ContinueWith(
                completed =>
                {
                    if (!completed.GetAwaiter().GetResult())
                        return false;

                    confirmedStatics.Enqueue(new ConfirmedStaticChange(owner, stableKey, null, statics.Revision));
                    if (DiscordSyncStore is { } syncStore && !syncStore.IsIncompatibleFor(owner.ContentId))
                    {
                        ObserveTask(
                            syncStore.PauseIfBoundAsync(owner.ContentId, existing.Key),
                            "Failed to pause Discord sync binding for disbanded static."
                        );
                    }
                    ObserveTask(
                        messages.RecordExistingOnlyAsync(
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
                        ),
                        "Failed to record static disband notice."
                    );
                    return true;
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
    }

    private StaticGroup ConfirmStaticCreate(
        PlayerSession owner,
        StaticGroup group,
        System.Globalization.CultureInfo culture
    )
    {
        confirmedStatics.Enqueue(new ConfirmedStaticChange(owner, group.StableKey, group, statics.Revision));
        var reformNotice = string.Format(culture, Loc.TextFor(culture, "StaticReformed"), group.Name);
        ObserveTask(
            messages.RecordStaticReformedAsync(owner.ContentId, group.Key, group.Name, reformNotice, owner.Player),
            "Failed to update reformed static conversation."
        );
        return group;
    }

    private StaticGroup ConfirmStaticWrite(PlayerSession owner, StaticGroup group, string? renameNotice = null)
    {
        confirmedStatics.Enqueue(new ConfirmedStaticChange(owner, group.StableKey, group, statics.Revision));
        ObserveTask(
            messages.RenameConversationAsync(
                owner.ContentId,
                group.Key,
                group.Name,
                renameNotice,
                renameNotice is not null ? owner.Player : null
            ),
            "Failed to update static conversation name."
        );
        return group;
    }

    private void PollStatics(PlayerSession session)
    {
        if (staticsQuery is { IsCompleted: true } completed)
        {
            var owner = staticsQueryFor;
            staticsQuery = null;
            staticsQueryFor = null;

            if (ReferenceEquals(owner, session))
            {
                if (completed.IsCompletedSuccessfully && staticsRevision == statics.Revision)
                {
                    var loadedStatics = new Dictionary<string, StaticGroup>(
                        completed.Result.Count,
                        StringComparer.Ordinal
                    );
                    foreach (var group in completed.Result)
                        loadedStatics[group.StableKey] = group;

                    loadedStaticsRevision = staticsRevision;
                    staticsRetryAfter = 0;
                    Publish(Current with { Statics = loadedStatics });
                }
                else if (completed.Exception is { } exception)
                {
                    log.Error(exception, "Failed to read static groups.");
                    if (
                        Current.Statics is null
                        && !statics.IsIncompatibleFor(session.ContentId)
                        && !statics.HasMigrationFailure(session.ContentId)
                    )
                    {
                        staticsRevision = -1;
                        staticsRetryAfter =
                            System.Diagnostics.Stopwatch.GetTimestamp()
                            + (long)(TimeSpan.FromSeconds(5).TotalSeconds * System.Diagnostics.Stopwatch.Frequency);
                    }
                }
            }
        }

        if (Current.Statics is not null)
        {
            while (confirmedStatics.TryDequeue(out var confirmed))
            {
                if (!ReferenceEquals(confirmed.Owner, session) || confirmed.Revision <= loadedStaticsRevision)
                    continue;

                var snapshot = Current;
                var next = new Dictionary<string, StaticGroup>(snapshot.Statics!, StringComparer.Ordinal);
                if (confirmed.Group is { } group)
                {
                    next[group.StableKey] = next.TryGetValue(group.StableKey, out var currentGroup)
                        ? currentGroup with
                        {
                            Name = group.Name,
                        }
                        : group;
                }
                else
                {
                    next.Remove(confirmed.StableKey);
                }

                Publish(snapshot with { Statics = next });
            }
        }
        else
        {
            while (confirmedStatics.TryPeek(out var head) && !ReferenceEquals(head.Owner, session))
                confirmedStatics.TryDequeue(out _);
        }

        if (staticsReloadRequested)
        {
            staticsReloadRequested = false;
            staticsRevision = -1;
            staticsRetryAfter = 0;
        }

        if (
            staticsQuery is null
            && staticsRevision != statics.Revision
            && (staticsRetryAfter == 0 || System.Diagnostics.Stopwatch.GetTimestamp() >= staticsRetryAfter)
        )
        {
            staticsRetryAfter = 0;
            staticsRevision = statics.Revision;
            staticsQueryFor = session;
            staticsQuery = statics.ReadStaticsAsync(session.ContentId);
        }
    }
}
