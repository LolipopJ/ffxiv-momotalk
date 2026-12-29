#!/usr/bin/env dotnet
// dotnet run --file tests/LiveMergedMessage.cs
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3
#:include ../src/FFXIVMomoTalk/Chat/ChatModels.cs
#:include ../src/FFXIVMomoTalk/Chat/CharacterSqliteStore.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V1ToV2.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V2ToV3.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V3ToV4.cs
#:include ../src/FFXIVMomoTalk/Chat/MessageStore.cs
#:include ../src/FFXIVMomoTalk/Windows/ConversationHistory.cs

using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Windows;

var directory = Directory.CreateTempSubdirectory("momotalk-history-");
try
{
    await using var store = new MessageStore(directory.FullName);
    var owner = new PlayerSession(1, new PlayerIdentity(1, "Owner", 1, "World"));
    var peer = new PlayerIdentity(2, "Friend", 1, "World");
    var conversation = ConversationDescriptor.FromFriend(peer);

    var latestId = await store.RecordAsync(new(owner, conversation, peer, 1_000, false, "Latest"));
    await store.RecordAsync(new(owner, conversation, peer, 0, false, "Earlier"));

    var history = new ConversationHistory(store, owner.ContentId, conversation.Key);
    // This read completes after the history's page request on the same database worker.
    await store.ReadPageAsync(owner.ContentId, conversation.Key);
    history.Update();

    await store.RecordAsync(new(owner, conversation, peer, 1_400, false, "Merged line"));
    history.Update();
    await store.ReadPageAsync(owner.ContentId, conversation.Key);
    history.Update();

    if (
        history.Messages.Count != 2
        || history.Messages[^1] is not { SentAt: 1_000, Body: "Latest\nMerged line" } latest
        || latest.Id != latestId
    )
    {
        throw new InvalidOperationException("Live history missed the merged line in its lower-ID latest bubble.");
    }

    var out1 = await store.RecordAsync(new(owner, conversation, owner.Player, 2_000, true, "Out 1"));
    var out2 = await store.RecordAsync(new(owner, conversation, owner.Player, 2_300, true, "Out 2"));
    history.Update();
    await store.ReadPageAsync(owner.ContentId, conversation.Key);
    history.Update();

    var mergedIds = history.GetBubbleMessageIds(out1);
    if (mergedIds.Count != 2 || mergedIds[0] != out1 || mergedIds[1] != out2)
        throw new InvalidOperationException("Merged outgoing bubble did not track all constituent message IDs.");

    history.RemoveMessages(mergedIds);
    if (history.Messages.Count != 2)
        throw new InvalidOperationException("Removing a merged outgoing bubble left constituent rows behind.");

    // Calling LoadPage() while an incremental update poll is in flight queues an older-page load instead of dropping it.
    var olderPageTcs = new TaskCompletionSource<IReadOnlyList<ChatMessage>>();
    var updatesField = typeof(ConversationHistory).GetField(
        "updates",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    )!;
    var hasOlderProp = typeof(ConversationHistory).GetProperty("HasOlder")!;
    hasOlderProp.SetValue(history, true);
    updatesField.SetValue(history, olderPageTcs.Task);
    history.LoadPage();
    if (history.IsLoading)
        throw new InvalidOperationException("LoadPage must wait for in-flight updates before starting page load.");
    olderPageTcs.SetResult([]);
    history.Update();
    if (!history.IsLoading)
        throw new InvalidOperationException("Queued LoadPage must start automatically once updates complete.");
    await store.ReadPageAsync(owner.ContentId, conversation.Key);
    history.Update();

    Console.WriteLine("Live history refreshed the lower-ID bubble after an out-of-order write.");
}
finally
{
    directory.Delete(recursive: true);
}
