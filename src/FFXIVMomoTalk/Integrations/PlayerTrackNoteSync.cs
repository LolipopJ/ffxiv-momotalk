using Dalamud.Plugin.Ipc.Exceptions;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Integrations;

internal sealed class PlayerTrackNoteSync(
    Func<string, uint, string?> queryNote,
    Func<PlayerIdentity, uint> resolvePublicWorldId,
    Func<ulong, Task<Dictionary<ulong, string>>> readCacheAsync,
    Func<ulong, IReadOnlyList<KeyValuePair<ulong, string?>>, Task> saveCacheBatchAsync,
    Func<ulong, bool> isCacheUnavailable,
    Action<string> onDebug,
    Action<string> onWarning,
    Action<Exception, string> onError,
    int maxAutoQueriesPerFrame = 4
)
{
    private readonly int maxAutoQueriesPerFrame = Math.Max(1, maxAutoQueriesPerFrame);
    private readonly HashSet<ulong> knownFriendIds = [];
    private readonly Dictionary<ulong, string> notes = new();
    private readonly HashSet<ulong> resolvedInEpoch = [];
    private readonly Dictionary<ulong, (string Name, uint WorldId)> syncedIdentities = new();
    private readonly Dictionary<ulong, PlayerIdentity> queuedPayloads = new();
    private readonly Queue<ulong> autoQueue = new();
    private readonly HashSet<ulong> autoQueuedIds = [];
    private readonly Queue<ulong> priorityQueue = new();
    private readonly HashSet<ulong> priorityQueuedIds = [];

    private enum CacheReadPhase
    {
        NotStarted,
        Reading,
        Completed,
        Failed,
    }

    private readonly Dictionary<ulong, string?> dirtyNotes = [];
    private (long Generation, ulong Owner, Task<bool> Task, KeyValuePair<ulong, string?>[] Batch)? pendingWrite;
    private long retryAfter;
    private readonly HashSet<ulong> ipcNotReadyRetryIds = [];
    private long ipcNotReadyRetryAfter;

    private long generation;
    private long notesRevision;
    private bool active;
    private ulong activeOwner;
    private bool hasFriendList;
    private IReadOnlyDictionary<ulong, PlayerIdentity>? lastReconciledFriends;
    private (long Generation, ulong Owner, Task<Dictionary<ulong, string>> Task)? pendingCacheRead;
    private CacheReadPhase cacheReadPhase;

    public bool IsActive => active;

    public bool HasCacheReadFailed => cacheReadPhase == CacheReadPhase.Failed;

    public long NotesRevision => Interlocked.Read(ref notesRevision);

    public string? GetCachedNote(ulong contentId)
    {
        if (!active || contentId == 0 || (hasFriendList && !knownFriendIds.Contains(contentId)))
            return null;

        return notes.GetValueOrDefault(contentId);
    }

    public void Deactivate()
    {
        generation++;
        active = false;
        activeOwner = 0;
        hasFriendList = false;
        lastReconciledFriends = null;
        pendingCacheRead = null;
        cacheReadPhase = CacheReadPhase.NotStarted;
        dirtyNotes.Clear();
        pendingWrite = null;
        retryAfter = 0;
        ipcNotReadyRetryIds.Clear();
        ipcNotReadyRetryAfter = 0;
        knownFriendIds.Clear();
        if (notes.Count > 0)
        {
            notes.Clear();
            Interlocked.Increment(ref notesRevision);
        }
        resolvedInEpoch.Clear();
        syncedIdentities.Clear();
        queuedPayloads.Clear();
        autoQueue.Clear();
        autoQueuedIds.Clear();
        priorityQueue.Clear();
        priorityQueuedIds.Clear();
    }

    public void ReloadCache()
    {
        if (!active || activeOwner == 0)
            return;

        cacheReadPhase = CacheReadPhase.NotStarted;
        pendingCacheRead = null;
        retryAfter = 0;
    }

    public void RequestRefresh(PlayerIdentity friend)
    {
        if (!active || friend.ContentId == 0)
            return;

        if (hasFriendList && !knownFriendIds.Contains(friend.ContentId))
            return;

        queuedPayloads[friend.ContentId] = friend;
        autoQueuedIds.Remove(friend.ContentId);
        if (priorityQueuedIds.Add(friend.ContentId))
            priorityQueue.Enqueue(friend.ContentId);
    }

    public void Update(
        PlayerSession? session,
        IReadOnlyDictionary<ulong, PlayerIdentity>? friends,
        bool enabledAndLoaded
    )
    {
        var shouldBeActive = enabledAndLoaded && session is { ContentId: > 0 };
        if (!shouldBeActive)
        {
            if (active)
                Deactivate();
            return;
        }

        var owner = session!.ContentId;
        if (!active || activeOwner != owner)
        {
            Deactivate();
            active = true;
            activeOwner = owner;
        }

        if (cacheReadPhase == CacheReadPhase.NotStarted && !isCacheUnavailable(activeOwner))
        {
            cacheReadPhase = CacheReadPhase.Reading;
            try
            {
                var readTask = readCacheAsync(activeOwner);
                ObserveFault(readTask);
                pendingCacheRead = (generation, activeOwner, readTask);
            }
            catch (Exception ex)
            {
                cacheReadPhase = CacheReadPhase.Failed;
                onError(ex, "Failed to start PlayerTrack notes cache read.");
            }
        }

        PollPendingCacheRead();
        ReconcileFriends(friends);
        ProcessQueues(friends);
    }

    private void PollPendingCacheRead()
    {
        if (pendingCacheRead is not { Task.IsCompleted: true } completed)
            return;

        pendingCacheRead = null;
        if (!active || completed.Generation != generation || completed.Owner != activeOwner)
            return;

        if (completed.Task.IsCompletedSuccessfully)
        {
            cacheReadPhase = CacheReadPhase.Completed;
            var changed = false;
            foreach (var (contentId, raw) in completed.Task.Result)
            {
                var normalized = NormalizeNote(raw);
                if (normalized is null)
                    continue;
                if (resolvedInEpoch.Contains(contentId))
                    continue;
                if (hasFriendList && !knownFriendIds.Contains(contentId))
                    continue;

                if (
                    !notes.TryGetValue(contentId, out var existing)
                    || !StringComparer.Ordinal.Equals(existing, normalized)
                )
                {
                    notes[contentId] = normalized;
                    changed = true;
                }
            }

            if (changed)
                Interlocked.Increment(ref notesRevision);
        }
        else if (completed.Task.Exception is { } ex)
        {
            cacheReadPhase = CacheReadPhase.Failed;
            onError(ex, "Failed to read PlayerTrack notes cache.");
        }
    }

    private void ReconcileFriends(IReadOnlyDictionary<ulong, PlayerIdentity>? friends)
    {
        if (friends is null || ReferenceEquals(friends, lastReconciledFriends))
            return;

        lastReconciledFriends = friends;
        hasFriendList = true;
        if (knownFriendIds.Count > 0)
        {
            List<ulong>? removed = null;
            foreach (var id in knownFriendIds)
            {
                if (!friends.ContainsKey(id))
                    (removed ??= []).Add(id);
            }

            if (removed is not null)
            {
                var notesRemoved = false;
                foreach (var id in removed)
                {
                    knownFriendIds.Remove(id);
                    notesRemoved |= notes.Remove(id);
                    syncedIdentities.Remove(id);
                    autoQueuedIds.Remove(id);
                    priorityQueuedIds.Remove(id);
                    queuedPayloads.Remove(id);
                    resolvedInEpoch.Remove(id);
                    dirtyNotes.Remove(id);
                    ipcNotReadyRetryIds.Remove(id);
                }

                if (notesRemoved)
                    Interlocked.Increment(ref notesRevision);
            }
        }

        foreach (var friend in friends.Values)
        {
            if (friend.ContentId == 0)
                continue;

            knownFriendIds.Add(friend.ContentId);
            var name = friend.Name?.Trim() ?? string.Empty;
            var worldId = resolvePublicWorldId(friend);
            if (name.Length == 0 || worldId == 0)
                continue;

            var identity = (Name: name, WorldId: worldId);
            if (
                !syncedIdentities.TryGetValue(friend.ContentId, out var previous)
                || !StringComparer.Ordinal.Equals(previous.Name, identity.Name)
                || previous.WorldId != identity.WorldId
            )
            {
                syncedIdentities[friend.ContentId] = identity;
                queuedPayloads[friend.ContentId] = friend;
                if (!priorityQueuedIds.Contains(friend.ContentId) && autoQueuedIds.Add(friend.ContentId))
                    autoQueue.Enqueue(friend.ContentId);
            }
            else if (queuedPayloads.ContainsKey(friend.ContentId))
            {
                queuedPayloads[friend.ContentId] = friend;
            }
        }
    }

    private void ProcessQueues(IReadOnlyDictionary<ulong, PlayerIdentity>? friends)
    {
        var opOwner = activeOwner;
        var opGen = generation;
        PollPendingWrite();

        if (ipcNotReadyRetryIds.Count > 0 && Environment.TickCount64 >= ipcNotReadyRetryAfter)
        {
            foreach (var id in ipcNotReadyRetryIds)
            {
                if (knownFriendIds.Contains(id) && !priorityQueuedIds.Contains(id) && autoQueuedIds.Add(id))
                    autoQueue.Enqueue(id);
            }

            ipcNotReadyRetryIds.Clear();
            ipcNotReadyRetryAfter = 0;
        }

        while (priorityQueue.Count > 0)
        {
            var contentId = priorityQueue.Dequeue();
            if (!priorityQueuedIds.Remove(contentId))
                continue;

            if (!ProcessSingleQuery(opOwner, opGen, contentId, friends))
                return;
        }

        var autoProcessed = 0;
        while (autoProcessed < maxAutoQueriesPerFrame && autoQueue.Count > 0)
        {
            var contentId = autoQueue.Dequeue();
            if (!autoQueuedIds.Remove(contentId))
                continue;

            autoProcessed++;
            if (!ProcessSingleQuery(opOwner, opGen, contentId, friends))
                return;
        }

        FlushDirtyNotes();
    }

    private bool ProcessSingleQuery(
        ulong opOwner,
        long opGen,
        ulong contentId,
        IReadOnlyDictionary<ulong, PlayerIdentity>? friends
    )
    {
        if (!active || generation != opGen || activeOwner != opOwner)
            return false;

        if (hasFriendList && !knownFriendIds.Contains(contentId))
            return true;

        PlayerIdentity target;
        if (friends is not null && friends.TryGetValue(contentId, out var live))
            target = live;
        else if (queuedPayloads.TryGetValue(contentId, out var queued))
            target = queued;
        else
            return true;

        if (!priorityQueuedIds.Contains(contentId) && !autoQueuedIds.Contains(contentId))
            queuedPayloads.Remove(contentId);

        var name = target.Name?.Trim() ?? string.Empty;
        var worldId = resolvePublicWorldId(target);
        if (name.Length == 0 || worldId == 0)
            return true;

        string? raw;
        try
        {
            raw = queryNote(name, worldId);
        }
        catch (IpcNotReadyError)
        {
            onDebug("PlayerTrack.GetPlayerNotes IPC is not ready.");
            ipcNotReadyRetryIds.Add(contentId);
            ipcNotReadyRetryAfter = Environment.TickCount64 + 5000;
            return true;
        }
        catch (Exception ex)
        {
            onWarning($"PlayerTrack.GetPlayerNotes failed ({ex.GetType().Name}).");
            return true;
        }

        if (!active || generation != opGen || activeOwner != opOwner)
            return false;

        if (hasFriendList && !knownFriendIds.Contains(contentId))
            return true;

        var normalized = NormalizeNote(raw);
        resolvedInEpoch.Add(contentId);
        if (dirtyNotes.ContainsKey(contentId))
            retryAfter = 0;
        if (normalized is null)
        {
            if (notes.Remove(contentId))
                Interlocked.Increment(ref notesRevision);
            dirtyNotes[contentId] = null;
        }
        else if (
            !notes.TryGetValue(contentId, out var existing) || !StringComparer.Ordinal.Equals(existing, normalized)
        )
        {
            notes[contentId] = normalized;
            dirtyNotes[contentId] = normalized;
            Interlocked.Increment(ref notesRevision);
        }

        return true;
    }

    private void PollPendingWrite()
    {
        if (pendingWrite is not { Task.IsCompleted: true } write)
            return;

        pendingWrite = null;
        if (!active || write.Generation != generation || write.Owner != activeOwner)
            return;

        if (!write.Task.Result)
        {
            retryAfter = Environment.TickCount64 + 5000;
            return;
        }

        // A refresh may have queued a newer value or deletion during the write.
        foreach (var (id, value) in write.Batch)
            if (dirtyNotes.TryGetValue(id, out var latest) && latest == value)
                dirtyNotes.Remove(id);
    }

    private void FlushDirtyNotes()
    {
        if (
            pendingWrite is not null
            || dirtyNotes.Count == 0
            || isCacheUnavailable(activeOwner)
            || Environment.TickCount64 < retryAfter
        )
            return;

        var batch = dirtyNotes.ToArray();
        pendingWrite = (generation, activeOwner, WriteBatchAsync(activeOwner, batch), batch);
    }

    private static void ObserveFault(Task task) =>
        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );

    private async Task<bool> WriteBatchAsync(ulong owner, KeyValuePair<ulong, string?>[] batch)
    {
        try
        {
            await saveCacheBatchAsync(owner, batch).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            onError(ex, "Failed to persist PlayerTrack notes cache.");
            return false;
        }
    }

    internal static string? NormalizeNote(string? raw) => CacheStore.NormalizePlayerTrackNote(raw);
}
