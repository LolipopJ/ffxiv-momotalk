using System.Net.Http;
using System.Threading.Channels;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Chat;

internal sealed partial class DiscordSyncService : IDiscordSyncService, IAsyncDisposable
{
    internal const int DefaultMaxBucketQueueCapacity = 100;
    private const int DefaultMaxMergeWindowMs = 1500;
    private const int MaxRetries = 3;
    private static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DefaultRetryBaseDelay = TimeSpan.FromSeconds(1);

    private readonly Configuration config;
    private readonly ChatCapture capture;
    private readonly IAvatarProvider avatars;
    private readonly DiscordSyncStore store;
    private readonly IPluginLog log;
    private readonly TimeSpan mergeInterval;
    private readonly TimeSpan maxMergeWindow;
    private readonly int maxBucketQueueCapacity;
    private readonly TimeSpan retryBaseDelay;
    private readonly HttpClient httpClient;
    private readonly CancellationTokenSource shutdown = new();
    private readonly Lock gate = new();

    private readonly Dictionary<ConversationKey, DiscordSyncBinding> bindings = new();
    private readonly Dictionary<ConversationKey, RuntimeStatus> runtimeStatuses = new();
    private readonly Dictionary<MergeBatchKey, MergeBatch> mergeBatches = new();
    private readonly Dictionary<string, DeliveryBucket> buckets = new(StringComparer.Ordinal);
    private readonly List<Task> backgroundTasks = [];

    private PlayerSession? activeSession;
    private CancellationTokenSource epochCts = new();
    private long epochGeneration;
    private long revision;
    private bool storeFailed;
    private bool attached;
    private bool disposed;

    public DiscordSyncService(
        Configuration config,
        ChatCapture capture,
        IAvatarProvider avatars,
        DiscordSyncStore store,
        IPluginLog log,
        HttpMessageHandler? httpMessageHandler = null,
        TimeSpan? mergeInterval = null,
        TimeSpan? maxMergeWindow = null,
        int? maxBucketQueueCapacity = null,
        TimeSpan? retryBaseDelay = null
    )
    {
        this.config = config;
        this.capture = capture;
        this.avatars = avatars;
        this.store = store;
        this.log = log;
        this.mergeInterval = mergeInterval ?? TimeSpan.FromMilliseconds(MessageStore.MergeIntervalMs);
        this.maxMergeWindow = maxMergeWindow ?? TimeSpan.FromMilliseconds(DefaultMaxMergeWindowMs);
        this.maxBucketQueueCapacity = Math.Max(1, maxBucketQueueCapacity ?? DefaultMaxBucketQueueCapacity);
        this.retryBaseDelay = retryBaseDelay ?? DefaultRetryBaseDelay;

        var handler = httpMessageHandler
            ?? new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(3),
            };
        httpClient = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = DefaultRequestTimeout,
            MaxResponseContentBufferSize = 256 * 1024,
        };
    }

    public bool IsMasterEnabled => config.Integrations.UseDiscordWebhookSync;

    public long Revision => Interlocked.Read(ref revision);

    public bool IsStoreFailed => Volatile.Read(ref storeFailed);

    public void Attach()
    {
        lock (gate)
        {
            if (disposed || attached)
                return;

            capture.Captured += OnCaptured;
            capture.Rejected += OnRejected;
            store.BindingChanged += OnStoreBindingChanged;
            attached = true;
        }
    }

    public void Detach()
    {
        lock (gate)
        {
            if (!attached)
                return;

            capture.Captured -= OnCaptured;
            capture.Rejected -= OnRejected;
            store.BindingChanged -= OnStoreBindingChanged;
            attached = false;
        }
    }

    public DiscordSyncStatusSnapshot GetStatus(ConversationKey key)
    {
        lock (gate)
        {
            if (!bindings.TryGetValue(key, out var binding))
                return DiscordSyncStatusSnapshot.Unbound;

            runtimeStatuses.TryGetValue(key, out var runtime);
            var error = binding.AutoPausedReason ?? runtime?.ErrorSummary;
            var dropped = runtime?.DroppedCount ?? 0;
            var state =
                !string.IsNullOrEmpty(binding.AutoPausedReason) || !string.IsNullOrEmpty(error)
                    ? DiscordSyncVisualState.Error
                : binding.Enabled ? DiscordSyncVisualState.Active
                : DiscordSyncVisualState.Paused;
            return new DiscordSyncStatusSnapshot(true, binding.Enabled, state, error, dropped);
        }
    }

    public DiscordSyncBinding? GetBinding(ConversationKey key)
    {
        lock (gate)
            return bindings.GetValueOrDefault(key);
    }

    public IReadOnlyList<DiscordSyncBinding> GetAllBindings()
    {
        lock (gate)
        {
            if (bindings.Count == 0)
                return [];

            return bindings
                .Values.OrderBy(b => (int)b.Conversation.Kind)
                .ThenBy(b => b.Conversation.StableKey, StringComparer.Ordinal)
                .ToArray();
        }
    }

    public void SyncSession(PlayerSession? session)
    {
        CancellationTokenSource oldEpoch;
        List<DeliveryBucket> oldBuckets;
        long loadEpoch;
        bool shouldLoad;

        lock (gate)
        {
            if (disposed || ReferenceEquals(activeSession, session))
                return;

            activeSession = session;
            bindings.Clear();
            runtimeStatuses.Clear();
            storeFailed = false;
            ResetDeliveryStateLocked(out oldEpoch, out oldBuckets);
            loadEpoch = epochGeneration;
            shouldLoad = session is not null && session.ContentId != 0;
            Interlocked.Increment(ref revision);
        }

        TeardownDeliveryState(oldEpoch, oldBuckets);
        if (shouldLoad && session is not null)
            StartLoadBindings(session, loadEpoch);
    }

    public void OnMasterToggleChanged(bool enabled)
    {
        CancellationTokenSource? oldEpoch = null;
        List<DeliveryBucket>? oldBuckets = null;

        lock (gate)
        {
            if (disposed)
                return;

            if (!enabled)
            {
                ResetDeliveryStateLocked(out oldEpoch, out oldBuckets);
                runtimeStatuses.Clear();
            }

            Interlocked.Increment(ref revision);
        }

        TeardownDeliveryState(oldEpoch, oldBuckets);
    }

    public void ReloadBindings()
    {
        PlayerSession? session;
        long loadEpoch;
        lock (gate)
        {
            if (disposed || activeSession is null || activeSession.ContentId == 0)
                return;

            session = activeSession;
            loadEpoch = epochGeneration;
        }

        StartLoadBindings(session, loadEpoch);
    }

    public async Task<DiscordSyncBinding> SaveBindingAsync(
        ConversationKey key,
        string webhookUrl,
        bool enabled,
        bool includeSelf,
        bool includeSystem,
        string sourcePrefix
    )
    {
        var session = GetCurrentSessionOrThrow();
        if (!DiscordWebhookUrlValidator.TryValidate(webhookUrl, out var validUri, out var errorKey) || validUri is null)
            throw new ArgumentException(errorKey ?? "DiscordWebhookUrlInvalid", nameof(webhookUrl));

        var normalizedUrl = validUri.AbsoluteUri;
        var trimmedPrefix = sourcePrefix.Trim();
        var saved = await store
            .UpsertAsync(
                session.ContentId,
                key,
                normalizedUrl,
                enabled,
                includeSelf,
                includeSystem,
                trimmedPrefix,
                autoPausedReason: null
            )
            .ConfigureAwait(false);

        lock (gate)
        {
            if (ReferenceEquals(activeSession, session))
            {
                bindings[key] = saved;
                runtimeStatuses.Remove(key);
                storeFailed = false;
                if (!enabled)
                    CancelMergeBatchesLocked(key);
                Interlocked.Increment(ref revision);
            }
        }

        return saved;
    }

    public async Task<bool> SetBindingEnabledAsync(ConversationKey key, bool enabled)
    {
        var session = GetCurrentSessionOrThrow();
        var changed = await store
            .SetEnabledAsync(session.ContentId, key, enabled, clearAutoPausedReason: true)
            .ConfigureAwait(false);
        if (changed && !enabled)
        {
            lock (gate)
            {
                if (ReferenceEquals(activeSession, session))
                    CancelMergeBatchesLocked(key);
            }
        }

        return changed;
    }

    public async Task<bool> DeleteBindingAsync(ConversationKey key)
    {
        var session = GetCurrentSessionOrThrow();
        var deleted = await store.DeleteAsync(session.ContentId, key).ConfigureAwait(false);
        lock (gate)
        {
            if (ReferenceEquals(activeSession, session))
            {
                bindings.Remove(key);
                runtimeStatuses.Remove(key);
                CancelMergeBatchesLocked(key);
                Interlocked.Increment(ref revision);
            }
        }

        return deleted;
    }

    public async ValueTask DisposeAsync()
    {
        CancellationTokenSource oldEpoch;
        List<DeliveryBucket> oldBuckets;
        Task[] pending;

        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            activeSession = null;
            if (attached)
            {
                capture.Captured -= OnCaptured;
                capture.Rejected -= OnRejected;
                store.BindingChanged -= OnStoreBindingChanged;
                attached = false;
            }

            ResetDeliveryStateLocked(out oldEpoch, out oldBuckets);
            pending = backgroundTasks.ToArray();
            backgroundTasks.Clear();
        }

        TeardownDeliveryState(oldEpoch, oldBuckets);
        await shutdown.CancelAsync().ConfigureAwait(false);

        if (pending.Length > 0)
        {
            try
            {
                await Task.WhenAll(pending).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Background workers handle their own errors.
            }
        }

        httpClient.Dispose();
        shutdown.Dispose();
    }

    private PlayerSession GetCurrentSessionOrThrow()
    {
        lock (gate)
        {
            if (disposed || activeSession is null || activeSession.ContentId == 0)
                throw new InvalidOperationException("No active character session.");

            return activeSession;
        }
    }

    private void StartLoadBindings(PlayerSession session, long loadEpoch)
    {
        var expectedStoreRevision = store.Revision;
        TrackBackgroundTask(LoadBindingsAsync(session, loadEpoch, expectedStoreRevision));
    }

    private async Task LoadBindingsAsync(PlayerSession session, long loadEpoch, long expectedStoreRevision)
    {
        try
        {
            var loaded = await store.ReadAllAsync(session.ContentId).ConfigureAwait(false);
            var needsReload = false;
            lock (gate)
            {
                if (disposed || !ReferenceEquals(activeSession, session) || epochGeneration != loadEpoch)
                    return;

                if (store.Revision != expectedStoreRevision)
                {
                    needsReload = true;
                }
                else
                {
                    bindings.Clear();
                    foreach (var (key, binding) in loaded)
                        bindings[key] = binding;

                    storeFailed = false;
                    Interlocked.Increment(ref revision);
                }
            }

            if (needsReload)
                StartLoadBindings(session, loadEpoch);
        }
        catch (Exception exception)
        {
            lock (gate)
            {
                if (disposed || !ReferenceEquals(activeSession, session) || epochGeneration != loadEpoch)
                    return;

                storeFailed = true;
                Interlocked.Increment(ref revision);
            }

            log.Error("Unable to load Discord sync bindings ({FailureType}).", exception.GetType().Name);
        }
    }

    private void OnStoreBindingChanged(ulong owner, ConversationKey key, DiscordSyncBinding? updated)
    {
        lock (gate)
        {
            if (disposed || activeSession is null || activeSession.ContentId != owner)
                return;

            if (updated is null)
            {
                bindings.Remove(key);
                runtimeStatuses.Remove(key);
                CancelMergeBatchesLocked(key);
            }
            else
            {
                bindings[key] = updated;
                if (updated.AutoPausedReason is null)
                    runtimeStatuses.Remove(key);
                if (!updated.Enabled)
                    CancelMergeBatchesLocked(key);
            }

            Interlocked.Increment(ref revision);
        }
    }

    private void ResetDeliveryStateLocked(out CancellationTokenSource oldEpoch, out List<DeliveryBucket> oldBuckets)
    {
        epochGeneration++;
        oldEpoch = epochCts;
        epochCts = new CancellationTokenSource();

        foreach (var batch in mergeBatches.Values)
            batch.DisposeTimer();
        mergeBatches.Clear();

        oldBuckets = buckets.Values.ToList();
        buckets.Clear();
    }

    private static void TeardownDeliveryState(CancellationTokenSource? oldEpoch, List<DeliveryBucket>? oldBuckets)
    {
        if (oldBuckets is not null)
        {
            foreach (var bucket in oldBuckets)
                bucket.Channel.Writer.TryComplete();
        }

        if (oldEpoch is not null)
        {
            try
            {
                oldEpoch.Cancel();
            }
            catch (ObjectDisposedException) { }
            oldEpoch.Dispose();
        }
    }

    private void TrackBackgroundTask(Task task)
    {
        lock (gate)
        {
            backgroundTasks.RemoveAll(t => t.IsCompleted);
            backgroundTasks.Add(task);
        }
    }

    private sealed class RuntimeStatus
    {
        public string? ErrorSummary { get; set; }
        public int DroppedCount { get; set; }
        public long LastOverflowLogTick { get; set; }
    }

    private sealed class DeliveryBucket(string key, Channel<DeliveryWorkItem> channel, long epoch)
    {
        public string Key { get; } = key;
        public Channel<DeliveryWorkItem> Channel { get; } = channel;
        public long Epoch { get; } = epoch;
    }

    private sealed record DeliveryWorkItem(
        PlayerSession Session,
        long Epoch,
        ConversationKey Conversation,
        Uri WebhookUri,
        string BucketKey,
        string PayloadJson,
        CancellationToken EpochToken
    );
}
