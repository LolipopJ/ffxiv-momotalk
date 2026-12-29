namespace FFXIVMomoTalk.Windows;

internal readonly record struct StorePollResult<T>(bool HasValue, T? Value, bool QueryFailed);

internal sealed class StoreSync<T>
{
    private Task<T>? query;
    private readonly List<Task> pendingWrites = [];
    private long revision = -1;
    private long queryWriteGeneration;
    private long writeGeneration;
    private bool loaded;
    private bool failed;

    public bool Loaded => loaded;

    public bool Failed => failed;

    public bool IsQuerying => query is not null;

    public bool IsSynchronizedWith(long currentRevision) =>
        loaded && !failed && query is null && pendingWrites.Count == 0 && revision == currentRevision;

    public void TrackWrite(Task write)
    {
        writeGeneration++;
        ObserveFault(write);
        pendingWrites.Add(write);
    }

    public void MarkLocalMutation() => writeGeneration++;

    public void Invalidate()
    {
        writeGeneration++;
        failed = false;
        revision = -1;
    }

    public StorePollResult<T> Poll(
        long currentRevision,
        Func<Task<T>> startQuery,
        bool pauseQuery = false,
        Action<Exception>? onQueryError = null
    )
    {
        var writeFailed = false;
        var hadWrites = pendingWrites.Count > 0;
        for (var i = 0; i < pendingWrites.Count; )
        {
            var write = pendingWrites[i];
            if (!write.IsCompleted)
            {
                i++;
                continue;
            }

            pendingWrites.RemoveAt(i);
            if (!write.IsCompletedSuccessfully)
            {
                _ = write.Exception;
                writeFailed = true;
            }
        }

        if (writeFailed)
        {
            failed = false;
            revision = -1;
        }
        else if (hadWrites && pendingWrites.Count == 0)
        {
            if (failed)
                revision = -1;
            failed = false;
        }

        var hasValue = false;
        T? value = default;
        var queryFailed = false;

        if (query is { IsCompleted: true } completedQuery)
        {
            query = null;
            var stale = pendingWrites.Count > 0 || queryWriteGeneration != writeGeneration;
            if (stale)
            {
                _ = completedQuery.Exception;
                revision = -1;
            }
            else if (completedQuery.IsCompletedSuccessfully)
            {
                loaded = true;
                failed = false;
                hasValue = true;
                value = completedQuery.Result;
            }
            else
            {
                if (completedQuery.Exception is { } exception)
                    onQueryError?.Invoke(exception);

                failed = true;
                queryFailed = true;
            }
        }

        if (query is null && pendingWrites.Count == 0 && !pauseQuery && !failed && revision != currentRevision)
        {
            Task<T> started;
            try
            {
                started = startQuery();
            }
            catch (Exception exception)
            {
                onQueryError?.Invoke(exception);
                failed = true;
                queryFailed = true;
                return new StorePollResult<T>(hasValue, value, queryFailed);
            }

            revision = currentRevision;
            queryWriteGeneration = writeGeneration;
            query = started;
            ObserveFault(query);
        }

        return new StorePollResult<T>(hasValue, value, queryFailed);
    }

    private static void ObserveFault(Task task) =>
        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
}
