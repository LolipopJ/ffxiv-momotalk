using System.Text;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed class ConversationHistory
{
    private enum LoadPhase
    {
        Idle,
        InitialLoading,
        LoadingOlder,
        PollingUpdates,
    }

    private readonly MessageStore store;
    private readonly ulong owner;
    private readonly ConversationKey conversation;
    private readonly List<ChatMessage> messages = new();
    private readonly List<ChatMessage> bubbles = new();
    private readonly Dictionary<long, long[]> mergedBubbleIds = new();
    private readonly HashSet<long> loadedIds = new();
    private readonly List<long> arrivedIncomingIds = new();
    private const int MaxArrivedIncomingIds = 64;
    private Task<MessagePage>? page;
    private Task<IReadOnlyList<ChatMessage>>? updates;
    private LoadPhase phase;
    private bool pendingLoadOlder;
    private bool initialized;
    private bool updateFailed;
    private long historyRevision;
    private const long LoadingPlaceholderDelayMs = 150;
    private long initialLoadStartedAt;
    private long minLoadedId;
    private long latestId;
    private long rejectionRevision;

    public ConversationHistory(MessageStore store, ulong owner, ConversationKey conversation)
    {
        this.store = store;
        this.owner = owner;
        this.conversation = conversation;
        LoadPage();
    }

    public IReadOnlyList<ChatMessage> Messages => bubbles;

    public long Version { get; private set; }

    public bool HasOlder { get; private set; }

    public bool IsLoading => phase is LoadPhase.InitialLoading or LoadPhase.LoadingOlder;

    public bool ShowLoadingPlaceholder =>
        phase == LoadPhase.InitialLoading
        && Environment.TickCount64 - initialLoadStartedAt >= LoadingPlaceholderDelayMs;

    public bool ReadFailed { get; private set; }

    public bool RevealLatest { get; private set; }

    public bool AddedMessages { get; private set; }

    public bool AddedOutgoingMessages { get; private set; }

    public IReadOnlyList<long> ArrivedIncomingIds => arrivedIncomingIds;

    public long? PrependAnchor { get; private set; }

    public void LoadPage()
    {
        if (page is not null)
            return;

        if (updates is not null)
        {
            pendingLoadOlder = true;
            return;
        }

        pendingLoadOlder = false;
        ReadFailed = false;
        updateFailed = false;
        if (!initialized)
        {
            initialLoadStartedAt = Environment.TickCount64;
            historyRevision = store.Revision;
            rejectionRevision = store.RejectionRevision;
        }

        phase = initialized ? LoadPhase.LoadingOlder : LoadPhase.InitialLoading;
        MessageCursor? before = messages.Count > 0 ? messages[0].Cursor : null;
        page = ObserveFault(store.ReadPageAsync(owner, conversation, before));
    }

    public void Update()
    {
        if (page is { IsCompleted: true } loaded)
        {
            page = null;
            phase = LoadPhase.Idle;
            if (loaded.IsCompletedSuccessfully)
            {
                var result = loaded.Result;
                var added = result.Messages.Where(message => loadedIds.Add(message.Id)).ToList();
                if (messages.Count > 0 && added.Count > 0)
                    PrependAnchor = messages[0].Id;
                else if (!initialized && messages.Count == 0)
                    RevealLatest = true;

                if (added.Count > 0)
                {
                    foreach (var message in added)
                        TrackLoadedId(message.Id);
                    messages.InsertRange(0, added);
                    RebuildBubbles();
                }

                HasOlder = added.Count > 0 && result.HasOlder;

                if (!initialized && messages.Count > 0)
                    latestId = messages.Max(message => message.Id);

                initialized = true;
            }
            else
            {
                _ = loaded.Exception;
                ReadFailed = true;
            }
        }

        if (updates is { IsCompleted: true } refreshing)
        {
            updates = null;
            phase = LoadPhase.Idle;
            if (refreshing.IsCompletedSuccessfully)
            {
                ApplyUpdates(refreshing.Result);
            }
            else
            {
                _ = refreshing.Exception;
                updateFailed = true;
                ReadFailed = true;
            }
        }

        if (pendingLoadOlder && !ReadFailed && page is null && updates is null)
        {
            if (HasOlder)
                LoadPage();
            else
                pendingLoadOlder = false;
        }

        if (!ReadFailed && store.Revision != historyRevision && initialized && page is null && updates is null)
        {
            historyRevision = store.Revision;
            var currentRejectionRevision = store.RejectionRevision;
            var latestDisplayedId = bubbles.Count == 0 ? 0 : bubbles[^1].Id;
            long? rejectionMinId =
                currentRejectionRevision != rejectionRevision && messages.Count > 0 ? minLoadedId : null;
            phase = LoadPhase.PollingUpdates;
            updates = ObserveFault(
                store.ReadUpdatesAsync(owner, conversation, latestId, latestDisplayedId, rejectionMinId)
            );
            rejectionRevision = currentRejectionRevision;
        }
    }

    public void Retry()
    {
        pendingLoadOlder = false;
        if (updateFailed)
        {
            updateFailed = false;
            ReadFailed = false;
            historyRevision = -1;
            rejectionRevision = -1;
        }
        else
        {
            LoadPage();
        }
    }

    public void ClearScrollRequests()
    {
        RevealLatest = false;
        AddedMessages = false;
        AddedOutgoingMessages = false;
        arrivedIncomingIds.Clear();
        PrependAnchor = null;
    }

    public IReadOnlyList<long> GetBubbleMessageIds(long bubbleId) =>
        mergedBubbleIds.TryGetValue(bubbleId, out var ids) ? ids : [bubbleId];

    public void RemoveMessage(long messageId) => RemoveMessages([messageId]);

    public void RemoveMessages(IReadOnlyList<long> messageIds)
    {
        if (messageIds.Count == 0)
            return;

        var removed = false;
        var targets = messageIds.Count == 1 ? null : new HashSet<long>(messageIds);
        var singleId = messageIds[0];
        for (var i = messages.Count - 1; i >= 0; i--)
        {
            var id = messages[i].Id;
            if (targets is not null ? targets.Contains(id) : id == singleId)
            {
                messages.RemoveAt(i);
                loadedIds.Remove(id);
                removed = true;
            }
        }

        if (!removed)
            return;

        minLoadedId = messages.Count == 0 ? 0 : messages.Min(message => message.Id);
        RebuildBubbles();
    }

    private void ApplyUpdates(IReadOnlyList<ChatMessage> incoming)
    {
        MessageCursor? earliest = HasOlder && messages.Count > 0 ? messages[0].Cursor : null;
        var changed = false;
        foreach (var message in incoming)
        {
            latestId = Math.Max(latestId, message.Id);

            if (earliest is { } cutoff && message.Cursor.CompareTo(cutoff) < 0)
                continue;

            if (loadedIds.Add(message.Id))
            {
                TrackLoadedId(message.Id);
                messages.Add(message);
                if (message.Outgoing)
                    AddedOutgoingMessages = true;
                else if (!message.IsSystem && arrivedIncomingIds.Count < MaxArrivedIncomingIds)
                    arrivedIncomingIds.Add(message.Id);
            }
            else
            {
                var index = messages.FindIndex(existing => existing.Id == message.Id);
                if (index < 0 || messages[index] == message)
                    continue;

                messages[index] = message;
            }

            changed = true;
        }

        if (changed)
        {
            AddedMessages = true;
            messages.Sort((left, right) => left.Cursor.CompareTo(right.Cursor));
            RebuildBubbles();
        }
    }

    private void RebuildBubbles()
    {
        Version++;
        bubbles.Clear();
        mergedBubbleIds.Clear();
        for (var index = 0; index < messages.Count; index++)
        {
            var first = messages[index];
            StringBuilder? mergedBody = null;
            List<long>? constituentIds = null;
            if (first is { Outgoing: true, Rejection: null, Kind: MessageKind.Chat })
            {
                while (
                    index + 1 < messages.Count
                    && messages[index + 1] is { Outgoing: true, Rejection: null, Kind: MessageKind.Chat } next
                    && MessageStore.ShouldMergeInterval(messages[index].SentAt, next.SentAt)
                )
                {
                    mergedBody ??= new StringBuilder(first.Body);
                    mergedBody.Append('\n').Append(next.Body);
                    if (constituentIds is null)
                        constituentIds = [first.Id];
                    constituentIds.Add(next.Id);
                    if (PrependAnchor == next.Id)
                        PrependAnchor = first.Id;
                    index++;
                }
            }

            if (constituentIds is not null)
                mergedBubbleIds[first.Id] = constituentIds.ToArray();

            bubbles.Add(mergedBody is null ? first : first with { Body = mergedBody.ToString() });
        }
    }

    private static Task<T> ObserveFault<T>(Task<T> task)
    {
        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
        return task;
    }

    private void TrackLoadedId(long id) => minLoadedId = minLoadedId == 0 ? id : Math.Min(minLoadedId, id);
}
