using System.Text.Json;

namespace FFXIVMomoTalk.Chat;

internal sealed class TempSessionCoordinator(
    MessageStore messages,
    CacheStore cache,
    NotesStore notes,
    GroupProfileStore profiles,
    Func<ConversationDescriptor, string> defaultName,
    Action<Exception> report,
    DiscordSyncStore? discordSync = null
)
{
    private sealed record SavedTempSlot(
        string StableKey,
        long StartedAt,
        string DisplayName,
        bool IsCustomNamed,
        ulong[] MemberIds,
        string[] MemberNames,
        long SavedAt
    );

    private sealed record SavedTempState(SavedTempSlot? Party, SavedTempSlot? Alliance);

    private enum TempResumePhase
    {
        Idle,
        Loading,
        AwaitingResolution,
        Ready,
        Suspended,
    }

    private readonly Lock queueGate = new();
    private ulong owner;
    private ConversationDescriptor? party;
    private ConversationDescriptor? alliance;
    private IReadOnlyList<PlayerIdentity>? partyMembers;
    private IReadOnlyList<PlayerIdentity>? allianceMembers;
    private ConversationKey? viewed;
    private (ulong Owner, ConversationDescriptor Chat)? deferred;
    private Task<SavedTempState?>? resumeTask;
    private TempResumePhase resumePhase;
    private SavedTempSlot? pendingPartyResume;
    private SavedTempSlot? pendingAllianceResume;
    private long nextScan;
    private int days;
    private Task pending = Task.CompletedTask;
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public ConversationDescriptor? DeferredChat => deferred?.Chat;

    public Task ReadyAsync() => resumeTask ?? Task.CompletedTask;

    public SocialSnapshot Update(SocialSnapshot snapshot, int retentionDays)
    {
        var id = snapshot.Session?.ContentId ?? 0;
        var retentionChanged = owner == id && days != retentionDays;
        days = retentionDays;
        if (owner != id)
        {
            EndAll();
            owner = id;
            nextScan = 0;
            pendingPartyResume = null;
            pendingAllianceResume = null;
            if (id == 0)
            {
                resumePhase = TempResumePhase.Idle;
                resumeTask = null;
            }
            else
            {
                resumePhase = TempResumePhase.Loading;
                resumeTask = LoadResumeStateAsync(id);
            }
        }
        if (id == 0)
            return snapshot;

        var now = Now;

        if (resumePhase == TempResumePhase.Loading)
        {
            if (resumeTask is not { IsCompleted: true })
                return snapshot.TempReady ? snapshot with { TempReady = false } : snapshot;

            var saved = resumeTask.Status == TaskStatus.RanToCompletion ? resumeTask.Result : null;
            pendingPartyResume = saved?.Party;
            pendingAllianceResume = saved?.Alliance;
            resumePhase =
                pendingPartyResume is null && pendingAllianceResume is null
                    ? TempResumePhase.Ready
                    : TempResumePhase.AwaitingResolution;
        }

        var stateChanged = false;

        if (!snapshot.PartyUnresolved)
        {
            if (pendingAllianceResume is { } savedAlliance)
            {
                pendingAllianceResume = null;
                if (
                    snapshot.Alliance is { } currentAlliance
                    && MatchesRoster(savedAlliance, currentAlliance.Members, id)
                )
                {
                    alliance = Restore(ConversationKind.TempAlliance, savedAlliance);
                    allianceMembers = currentAlliance.Members;
                    stateChanged = true;
                }
                else
                {
                    ArchiveStale(id, ConversationKind.TempAlliance, savedAlliance, now, retentionDays);
                    stateChanged = true;
                }
            }

            if (snapshot.Alliance != null)
            {
                if (alliance == null)
                {
                    alliance = Start(ConversationKey.TempAlliance(), now);
                    stateChanged = true;
                }
                else if (HasRosterChanged(allianceMembers, snapshot.Alliance.Members, id))
                {
                    stateChanged = true;
                }
                allianceMembers = snapshot.Alliance.Members;
            }
            else
            {
                if (alliance != null)
                    stateChanged = true;
                allianceMembers = null;
                End(ref alliance);
            }

            if (snapshot.Statics != null)
            {
                var matchedStatic = snapshot.FindMatchedStatic();
                if (pendingPartyResume is { } savedParty)
                {
                    pendingPartyResume = null;
                    if (
                        snapshot.Party is { } currentParty
                        && matchedStatic == null
                        && MatchesRoster(savedParty, currentParty.Members, id)
                    )
                    {
                        party = Restore(ConversationKind.TempParty, savedParty);
                        partyMembers = currentParty.Members;
                        stateChanged = true;
                    }
                    else
                    {
                        ArchiveStale(id, ConversationKind.TempParty, savedParty, now, retentionDays);
                        stateChanged = true;
                    }
                }

                if (snapshot.Party is null || matchedStatic != null)
                {
                    if (party != null)
                        stateChanged = true;
                    partyMembers = null;
                    End(ref party);
                }
                else
                {
                    if (party == null)
                    {
                        party = Start(ConversationKey.TempParty(), now);
                        stateChanged = true;
                    }
                    else if (HasRosterChanged(partyMembers, snapshot.Party.Members, id))
                    {
                        stateChanged = true;
                    }
                    partyMembers = snapshot.Party.Members;
                }
            }
        }
        else if (snapshot.Alliance != null)
        {
            if (alliance != null && HasRosterChanged(allianceMembers, snapshot.Alliance.Members, id))
                stateChanged = true;
            allianceMembers = snapshot.Alliance.Members;
        }

        if (
            resumePhase == TempResumePhase.AwaitingResolution
            && pendingPartyResume is null
            && pendingAllianceResume is null
        )
        {
            resumePhase = TempResumePhase.Ready;
        }

        if (stateChanged)
            PersistResumeState(id, now);

        if (retentionChanged || now >= nextScan)
        {
            nextScan = now + 600_000;
            var liveKeys = CaptureLiveTempKeys();
            Queue(() => ScanAsync(id, now, retentionDays, liveKeys));
        }

        var tempReady = resumePhase == TempResumePhase.Ready;
        return snapshot.TempParty == party && snapshot.TempAlliance == alliance && snapshot.TempReady == tempReady
            ? snapshot
            : snapshot with
            {
                TempParty = party,
                TempAlliance = alliance,
                TempReady = tempReady,
            };
    }

    private ConversationDescriptor Start(ConversationKey key, long now)
    {
        var chat = new ConversationDescriptor(key, "") { StartedAt = now };
        return chat with { DisplayName = defaultName(chat) };
    }

    private ConversationDescriptor Restore(ConversationKind kind, SavedTempSlot saved)
    {
        var chat = new ConversationDescriptor(new(kind, saved.StableKey), saved.DisplayName)
        {
            StartedAt = saved.StartedAt,
            IsCustomNamed = saved.IsCustomNamed,
        };
        return chat.IsCustomNamed ? chat : chat with { DisplayName = defaultName(chat) };
    }

    private void ArchiveStale(ulong id, ConversationKind kind, SavedTempSlot saved, long now, int retention)
    {
        var endedAt = saved.SavedAt > 0 ? saved.SavedAt : now;
        var chat = Restore(kind, saved) with { EndedAt = endedAt };
        ArchiveEnded(id, chat, retention);
    }

    public Task SetViewed(ConversationKey? key)
    {
        viewed = key;
        if (deferred is { } item && item.Chat.Key != key)
        {
            deferred = null;
            return ArchiveEnded(item.Owner, item.Chat, days);
        }
        return Task.CompletedTask;
    }

    public Task SuspendAll()
    {
        if (deferred is { } item)
        {
            deferred = null;
            ArchiveEnded(item.Owner, item.Chat, days);
        }
        if (owner != 0 && resumePhase is TempResumePhase.AwaitingResolution or TempResumePhase.Ready)
            PersistResumeState(owner, Now);
        party = null;
        alliance = null;
        partyMembers = null;
        allianceMembers = null;
        pendingPartyResume = null;
        pendingAllianceResume = null;
        resumePhase = TempResumePhase.Suspended;
        lock (queueGate)
            return pending;
    }

    public Task EndAll()
    {
        var savedParty = pendingPartyResume;
        var savedAlliance = pendingAllianceResume;
        pendingPartyResume = null;
        pendingAllianceResume = null;
        var hadActive = party != null || alliance != null || savedParty != null || savedAlliance != null;
        var now = Now;
        End(ref party, immediate: true);
        End(ref alliance, immediate: true);
        partyMembers = null;
        allianceMembers = null;
        if (savedParty is not null && owner != 0)
            ArchiveStale(owner, ConversationKind.TempParty, savedParty, now, days);
        if (savedAlliance is not null && owner != 0)
            ArchiveStale(owner, ConversationKind.TempAlliance, savedAlliance, now, days);
        if (deferred is { } item)
        {
            deferred = null;
            ArchiveEnded(item.Owner, item.Chat, days);
        }
        if (hadActive && owner != 0)
            PersistResumeState(owner, now);
        lock (queueGate)
            return pending;
    }

    private void End(ref ConversationDescriptor? current, bool immediate = false)
    {
        if (current == null)
            return;
        var chat = current with { EndedAt = Now };
        current = null;
        var id = owner;
        var retention = days;
        if (!immediate && viewed == chat.Key)
        {
            if (deferred is { } previous)
                ArchiveEnded(previous.Owner, previous.Chat, retention);
            deferred = (id, chat);
            Queue(() => messages.EndTempAsync(id, chat, defaultName(chat)));
            return;
        }
        ArchiveEnded(id, chat, retention);
    }

    private Task ArchiveEnded(ulong id, ConversationDescriptor chat, int retention) =>
        Queue(async () =>
        {
            var result = await messages.EndTempAsync(id, chat, defaultName(chat)).ConfigureAwait(false);
            if (!result.Exists)
                await DeleteMetadataAsync(id, chat.Key).ConfigureAwait(false);
            else if (!result.HasMessages || (!result.Named && retention == 0))
                await DeleteAsync(id, chat.Key).ConfigureAwait(false);
            else
                await cache.HideConversationAsync(id, chat.Key).ConfigureAwait(false);
        });

    public Task Rename(ulong id, ConversationDescriptor chat, string name)
    {
        if (chat.EndedAt == 0 && party?.Key != chat.Key && alliance?.Key != chat.Key)
            return Task.CompletedTask;
        name = name.Trim();
        var renamed = chat with
        {
            IsCustomNamed = name.Length != 0,
            DisplayName = name.Length == 0 ? defaultName(chat) : name,
        };
        var activeRenamed = false;
        if (party?.Key == chat.Key)
        {
            party = renamed;
            activeRenamed = true;
        }
        if (alliance?.Key == chat.Key)
        {
            alliance = renamed;
            activeRenamed = true;
        }
        if (deferred is { } item && item.Chat.Key == chat.Key)
            deferred = (item.Owner, renamed);
        if (activeRenamed && owner == id)
            PersistResumeState(id, Now);
        var retention = days;
        var liveKeys = CaptureLiveTempKeys();
        return Queue(async () =>
        {
            await messages.RenameTempAsync(id, renamed).ConfigureAwait(false);
            if (!renamed.IsCustomNamed && renamed.EndedAt > 0)
                await ScanAsync(id, Now, retention, liveKeys).ConfigureAwait(false);
        });
    }

    public Task SetHidden(ulong id, ConversationKey key, bool hidden)
    {
        if (hidden && deferred is { } item && item.Chat.Key == key)
        {
            deferred = null;
            return ArchiveEnded(item.Owner, item.Chat, days);
        }
        var retention = days;
        var liveKeys = CaptureLiveTempKeys();
        return Queue(async () =>
        {
            if (!hidden)
                await cache.UnhideConversationAsync(id, key).ConfigureAwait(false);
            else
            {
                await cache.HideConversationAsync(id, key).ConfigureAwait(false);
                if (retention == 0)
                    await ScanAsync(id, Now, retention, liveKeys).ConfigureAwait(false);
            }
        });
    }

    public static long? Expiry(ConversationDescriptor chat, long hiddenAt, int retention) =>
        chat.Key.IsTemporary && !chat.IsCustomNamed && chat.EndedAt > 0 && hiddenAt > 0
            ? hiddenAt + retention * 86_400_000L
            : null;

    private async Task<SavedTempState?> LoadResumeStateAsync(ulong id)
    {
        try
        {
            var json = await cache.ReadActiveTempSessionsAsync(id).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            var parsed = JsonSerializer.Deserialize<SavedTempState>(json);
            if (parsed is null)
                return null;

            return new SavedTempState(NormalizeSavedSlot(parsed.Party), NormalizeSavedSlot(parsed.Alliance));
        }
        catch (Exception error)
        {
            report(error);
            return null;
        }
    }

    private static SavedTempSlot? NormalizeSavedSlot(SavedTempSlot? slot) =>
        slot is null || string.IsNullOrWhiteSpace(slot.StableKey)
            ? null
            : slot with
            {
                DisplayName = slot.DisplayName ?? string.Empty,
                MemberIds = slot.MemberIds ?? [],
                MemberNames = slot.MemberNames ?? [],
            };

    private void PersistResumeState(ulong id, long now)
    {
        var partySlot = BuildSavedSlot(party, partyMembers, id, now) ?? pendingPartyResume;
        var allianceSlot = BuildSavedSlot(alliance, allianceMembers, id, now) ?? pendingAllianceResume;
        var json =
            partySlot is null && allianceSlot is null
                ? null
                : JsonSerializer.Serialize(new SavedTempState(partySlot, allianceSlot));
        Queue(() => cache.SaveActiveTempSessionsAsync(id, json));
    }

    private static SavedTempSlot? BuildSavedSlot(
        ConversationDescriptor? chat,
        IReadOnlyList<PlayerIdentity>? members,
        ulong ownerId,
        long now
    )
    {
        if (chat is null)
            return null;
        var ids = new List<ulong>();
        var names = new List<string>();
        if (members is not null)
        {
            foreach (var member in members)
            {
                if (member.ContentId == ownerId)
                    continue;
                if (member.ContentId != 0)
                    ids.Add(member.ContentId);
                else if (!string.IsNullOrWhiteSpace(member.Name))
                    names.Add($"{member.WorldId}:{member.Name.Trim()}");
            }
        }
        return new SavedTempSlot(
            chat.Key.StableKey,
            chat.StartedAt,
            chat.DisplayName,
            chat.IsCustomNamed,
            [.. ids],
            [.. names],
            now
        );
    }

    private static bool HasRosterChanged(
        IReadOnlyList<PlayerIdentity>? previous,
        IReadOnlyList<PlayerIdentity>? next,
        ulong ownerId
    )
    {
        if (ReferenceEquals(previous, next))
            return false;

        if (previous is not null && next is not null && previous.Count == next.Count)
        {
            var sameOrdered = true;
            for (var i = 0; i < previous.Count; i++)
            {
                var a = previous[i];
                var b = next[i];
                if (
                    a.ContentId != b.ContentId
                    || (
                        a.ContentId == 0
                        && (a.WorldId != b.WorldId || !StringComparer.OrdinalIgnoreCase.Equals(a.Name, b.Name))
                    )
                )
                {
                    sameOrdered = false;
                    break;
                }
            }

            if (sameOrdered)
                return false;
        }

        var prevIds = new HashSet<ulong>();
        var prevNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectRosterKeys(previous, ownerId, prevIds, prevNames);
        var nextIds = new HashSet<ulong>();
        var nextNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectRosterKeys(next, ownerId, nextIds, nextNames);
        return !prevIds.SetEquals(nextIds) || !prevNames.SetEquals(nextNames);
    }

    private static void CollectRosterKeys(
        IReadOnlyList<PlayerIdentity>? members,
        ulong ownerId,
        HashSet<ulong> ids,
        HashSet<string> names
    )
    {
        if (members is null)
            return;

        foreach (var member in members)
        {
            if (member.ContentId == ownerId)
                continue;
            if (member.ContentId != 0)
                ids.Add(member.ContentId);
            else if (!string.IsNullOrWhiteSpace(member.Name))
                names.Add($"{member.WorldId}:{member.Name.Trim()}");
        }
    }

    private static bool MatchesRoster(SavedTempSlot saved, IReadOnlyList<PlayerIdentity> members, ulong ownerId)
    {
        foreach (var member in members)
        {
            if (member.ContentId == ownerId)
                continue;
            if (member.ContentId != 0 && Array.IndexOf(saved.MemberIds, member.ContentId) >= 0)
                return true;
            if (
                member.ContentId == 0
                && !string.IsNullOrWhiteSpace(member.Name)
                && saved.MemberNames.Any(n =>
                    StringComparer.OrdinalIgnoreCase.Equals(n, $"{member.WorldId}:{member.Name.Trim()}")
                )
            )
                return true;
        }
        return false;
    }

    public Task DeleteMetadata(ulong id, ConversationKey key) => Queue(() => DeleteMetadataAsync(id, key));

    private HashSet<ConversationKey> CaptureLiveTempKeys()
    {
        var liveKeys = new HashSet<ConversationKey>();
        if (party is not null)
            liveKeys.Add(party.Key);
        if (alliance is not null)
            liveKeys.Add(alliance.Key);
        if (deferred is { } item)
            liveKeys.Add(item.Chat.Key);
        if (pendingPartyResume is not null)
            liveKeys.Add(new ConversationKey(ConversationKind.TempParty, pendingPartyResume.StableKey));
        if (pendingAllianceResume is not null)
            liveKeys.Add(new ConversationKey(ConversationKind.TempAlliance, pendingAllianceResume.StableKey));
        return liveKeys;
    }

    private async Task ScanAsync(ulong id, long now, int retention, HashSet<ConversationKey> liveKeys)
    {
        var hidden = await cache.ReadHiddenConversationsAsync(id).ConfigureAwait(false);
        if (!hidden.Keys.Any(k => k.IsTemporary))
            return;
        var existing = new HashSet<ConversationKey>();
        foreach (var row in await messages.ReadConversationsAsync(id).ConfigureAwait(false))
        {
            var chat = row.Conversation;
            existing.Add(chat.Key);
            if (Expiry(chat, hidden.GetValueOrDefault(chat.Key), retention) <= now)
            {
                try
                {
                    await DeleteAsync(id, chat.Key).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    report(error);
                }
            }
        }

        foreach (var key in hidden.Keys)
        {
            if (!key.IsTemporary || existing.Contains(key) || liveKeys.Contains(key))
                continue;
            try
            {
                await DeleteAsync(id, key).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                report(error);
            }
        }
    }

    private async Task DeleteAsync(ulong id, ConversationKey key)
    {
        await messages.DeleteConversationAsync(id, key).ConfigureAwait(false);
        await DeleteMetadataAsync(id, key).ConfigureAwait(false);
    }

    private Task DeleteMetadataAsync(ulong id, ConversationKey key) =>
        Task.WhenAll(
            cache.UnhideConversationAsync(id, key),
            cache.UnpinItemAsync(id, new(PinScope.Chat, key)),
            notes.SaveNoteAsync(id, key, ""),
            profiles.DeleteAsync(id, key),
            DeleteDiscordSyncSafeAsync(id, key)
        );

    private async Task DeleteDiscordSyncSafeAsync(ulong id, ConversationKey key)
    {
        if (discordSync is null || discordSync.IsIncompatibleFor(id))
            return;

        try
        {
            await discordSync.DeleteAsync(id, key).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            report(error);
        }
    }

    // Serialized queue protecting cross-DB ordering even if called off the framework thread.
    private Task Queue(Func<Task> operation)
    {
        lock (queueGate)
        {
            var previous = pending;
            return pending = Task.Run(async () =>
            {
                await previous.ConfigureAwait(false);
                try
                {
                    await operation().ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    report(error);
                }
            });
        }
    }
}
