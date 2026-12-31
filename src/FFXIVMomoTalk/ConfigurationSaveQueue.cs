using System.Diagnostics;
using System.Threading.Channels;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk;

internal sealed class ConfigurationSaveQueue : IAsyncDisposable
{
    public static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(500);

    private readonly Configuration config;
    private readonly string configPath;
    private readonly IReliableFileStorage storage;
    private readonly IPluginLog log;
    private readonly long debounceTicks;
    private readonly Channel<string> writes = Channel.CreateBounded<string>(
        new BoundedChannelOptions(1) { SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest }
    );
    private readonly Task writerTask;

    private string? lastEnqueuedJson;
    private string? lastWrittenJson;
    private long flushAtTimestamp;
    private bool dirty;
    private bool loggedPreserveSaveSkipped;
    private int disposed;

    public ConfigurationSaveQueue(
        Configuration config,
        string configPath,
        IReliableFileStorage storage,
        IPluginLog log,
        TimeSpan? debounceDelay = null
    )
    {
        this.config = config;
        this.configPath = configPath;
        this.storage = storage;
        this.log = log;
        var delay = debounceDelay ?? DefaultDebounceDelay;
        debounceTicks = Math.Max(1L, (long)(delay.TotalSeconds * Stopwatch.Frequency));
        writerTask = Task.Run(ProcessWritesAsync);
    }

    public void SaveImmediate()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        if (!CanSave())
            return;

        dirty = false;
        flushAtTimestamp = 0;
        EnqueueSnapshot();
    }

    public void SaveDebounced()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        if (!CanSave())
            return;

        dirty = true;
        flushAtTimestamp = Stopwatch.GetTimestamp() + debounceTicks;
    }

    public void FlushPending()
    {
        if (Volatile.Read(ref disposed) != 0 || !dirty)
            return;

        dirty = false;
        flushAtTimestamp = 0;
        if (!CanSave())
            return;

        EnqueueSnapshot();
    }

    public void Tick()
    {
        if (dirty && Stopwatch.GetTimestamp() >= flushAtTimestamp)
            FlushPending();
    }

    public void MarkSynced(string writtenJson)
    {
        loggedPreserveSaveSkipped = false;
        dirty = false;
        flushAtTimestamp = 0;
        Interlocked.Exchange(ref lastEnqueuedJson, writtenJson);
    }

    public void PrepareDispose()
    {
        FlushPending();
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        writes.Writer.TryComplete();
    }

    public async ValueTask DisposeAsync()
    {
        PrepareDispose();
        await writerTask.ConfigureAwait(false);
    }

    private bool CanSave()
    {
        if (!config.PreserveExistingFile)
            return true;

        if (!loggedPreserveSaveSkipped)
        {
            loggedPreserveSaveSkipped = true;
            log.Warning(
                "Configuration file is in read-only preservation mode; changes are applied in memory only and will not overwrite the existing file."
            );
        }

        return false;
    }

    private void EnqueueSnapshot()
    {
        var json = config.SerializeToJson();
        if (string.Equals(json, Volatile.Read(ref lastEnqueuedJson), StringComparison.Ordinal))
            return;

        Volatile.Write(ref lastEnqueuedJson, json);
        writes.Writer.TryWrite(json);
    }

    private async Task ProcessWritesAsync()
    {
        await foreach (var json in writes.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            if (string.Equals(json, lastWrittenJson, StringComparison.Ordinal))
                continue;

            try
            {
                await storage.WriteAllTextAsync(configPath, json).ConfigureAwait(false);
                lastWrittenJson = json;
            }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref lastEnqueuedJson, null, json);
                log.Error(exception, "Failed to save plugin configuration ({ErrorType}).", exception.GetType().Name);
            }
        }
    }
}
