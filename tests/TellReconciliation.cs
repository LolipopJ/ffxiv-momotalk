#!/usr/bin/env dotnet
// dotnet run --file tests/TellReconciliation.cs after building the plugin in Debug.
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3

using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;

var pluginPath = Path.GetFullPath("src/FFXIVMomoTalk/bin/Debug/FFXIVMomoTalk.dll");
var dalamudPath = Environment.GetEnvironmentVariable("DALAMUD_HOME")
    ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "XIVLauncher",
        "addon",
        "Hooks",
        "dev"
    );
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var path = Path.Combine(Path.GetDirectoryName(pluginPath)!, $"{name.Name}.dll");
    if (!File.Exists(path))
        path = Path.Combine(dalamudPath, $"{name.Name}.dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(Path.GetFullPath(path)) : null;
};

const string body = "Same text";
const string busy = "TellRecipientBusy";
const string timeout = "TellFailedCheckGameChat";
var plugin = Assembly.LoadFrom(pluginPath);
var directory = Directory.CreateTempSubdirectory("momotalk-tells-");
try
{
    await using var store = (IAsyncDisposable)New("MessageStore", directory.FullName, null);
    var owner = New("PlayerIdentity", 1UL, "Local Player", 1U, "World A");
    var session = New("PlayerSession", 1UL, owner);
    var peer = New("PlayerIdentity", 2UL, "Example Name", 1U, "World A");
    var conversation = TypeOf("ConversationDescriptor").GetMethod("FromFriend")!.Invoke(null, [peer])!;
    var key = Get(conversation, "Key");
    var target = New("SendTarget", key, "/tell Example Name@World A", peer);
    var capture = New("ChatCapture", null, null, null, store, null, null, null, null);
    var social = New("SocialDirectory", null, null, null, null, null, null, null, null, null);
    var snapshot = TypeOf("SocialSnapshot").GetMethod("Empty")!.Invoke(null, [session]);
    SetField(social, "current", snapshot);
    var sender = New("ChatSender", null, null, social, capture, null, null);
    var pending = (IList)
        sender.GetType().GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sender)!;
    var pendingType = sender.GetType().GetNestedType("PendingMessage", BindingFlags.NonPublic)!;

    // A public shout can share the alliance conversation and body without acknowledging /a.
    var allianceKey = TypeOf("ConversationKey").GetMethod("TempAlliance")!.Invoke(null, null)!;
    var allianceChat = New("ConversationDescriptor", allianceKey, "Raid", 0U, "");
    var allianceAttempt = Activator.CreateInstance(
        pendingType,
        session,
        New("SendTarget", allianceKey, "/a", null),
        body
    )!;
    pending.Add(allianceAttempt);
    var shout = New(
        "CapturedMessage",
        session,
        allianceChat,
        owner,
        1000L,
        true,
        body,
        Enum.ToObject(TypeOf("MessageKind"), 0),
        null
    );
    shout.GetType().GetProperty("IsAreaChat")!.SetValue(shout, true);
    Call(sender, "OnCaptured", shout, null);
    Check(!(bool)Get(allianceAttempt, "EchoObserved")!, "Shout must not confirm /a.");
    pending.Clear();

    var rejected = Submit();
    Call(sender, "Reject", rejected, busy);
    var retry = Submit();
    var outgoing = New(
        "CapturedMessage",
        session,
        conversation,
        owner,
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        true,
        body,
        Enum.ToObject(TypeOf("MessageKind"), 0),
        null
    );
    var echo = (Task<long>)Call(store, "RecordAsync", outgoing, true)!;
    Call(sender, "OnCaptured", outgoing, echo);
    Check(
        Get(retry, "Echo") == echo && Get(rejected, "Echo") is null,
        "The immediate outgoing echo must belong to the current submission."
    );
    SetField(sender, "submitting", null);
    Call(sender, "Update", session);
    var retryHistory = await ReadHistoryAsync();
    Check(
        retryHistory.Length == 2
            && retryHistory.Any(row => (string?)Get(row, "Rejection") == busy)
            && Get(retryHistory.Single(row => (long)Get(row, "Id")! == echo.Result), "Rejection") is null,
        "The failed first attempt and successful echo must both survive a history reload."
    );

    var expired = Submit();
    expired.GetType().GetProperty("StartedAt")!.SetValue(expired, Stopwatch.GetTimestamp() - 6 * Stopwatch.Frequency);
    SetField(sender, "submitting", null);
    Call(sender, "Update", session);
    Check(
        (await ReadHistoryAsync()).Count(row => (string?)Get(row, "Rejection") == timeout) == 1,
        "A submitted Tell that never echoes must be saved with a timeout reason."
    );

    var loadContext = (Task)Call(store, "ReadAiContextAsync", 1UL, key, 5)!;
    await loadContext;
    var aiContext = ((IEnumerable)Get(loadContext, "Result")!).Cast<object>().Single();
    Check((long)Get(aiContext, "Id")! == echo.Result, "AI context must skip failed Tell attempts.");

    pending.Clear();
    var active = Submit();
    var otherWorld = New("TellPeer", "Example Name", 0U, "World B", false);
    Call(sender, "HandleRejection", session, 50U, otherWorld, true, false, busy);
    Check(Get(active, "Rejection") is null, "A named rejection from another world must leave the active Tell alone.");
    var otherWorldId = New("TellPeer", "Example Name", 2U, null, true);
    Call(sender, "HandleRejection", session, 50U, otherWorldId, true, false, busy);
    Check(Get(active, "Rejection") is null, "A native world ID mismatch must leave the active Tell alone.");
    var rightWorld = New("TellPeer", "Example Name", 1U, null, true);
    Call(sender, "HandleRejection", session, 50U, rightWorld, true, false, busy);
    Check(Get(active, "Rejection") is not null, "A matching native world ID must still resolve a pending Tell.");
    SetField(sender, "submitting", null);

    // Filtered outgoing echo and filtered failed Tell must not save failed messages to disk.
    var filterConfig = Activator.CreateInstance(plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!)!;
    filterConfig.GetType().GetProperty("MessageFilterRegex")!.SetValue(filterConfig, "^private");
    var filteredCapture = New("ChatCapture", null, null, null, store, null, null, filterConfig, null);
    var filteredSender = New("ChatSender", null, null, social, filteredCapture, null, null);
    var filteredPending = (IList)
        filteredSender
            .GetType()
            .GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(filteredSender)!;
    var filteredAttempt = Activator.CreateInstance(pendingType, session, target, "private secret")!;
    filteredAttempt.GetType().GetProperty("StartedAt")!.SetValue(filteredAttempt, Stopwatch.GetTimestamp());
    filteredAttempt
        .GetType()
        .GetProperty("SentAt")!
        .SetValue(filteredAttempt, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    filteredPending.Add(filteredAttempt);
    var filteredOutgoing = New(
        "CapturedMessage",
        session,
        conversation,
        owner,
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        true,
        "private secret",
        Enum.ToObject(TypeOf("MessageKind"), 0),
        null
    );
    Call(filteredSender, "OnCaptured", filteredOutgoing, null);
    filteredAttempt
        .GetType()
        .GetProperty("StartedAt")!
        .SetValue(filteredAttempt, Stopwatch.GetTimestamp() - 6 * Stopwatch.Frequency);
    Call(filteredSender, "Update", session);
    Check(
        (await ReadHistoryAsync()).All(row => (string)Get(row, "Body")! != "private secret"),
        "Filtered outgoing echo must not fall back to saving a failed message."
    );
    var filteredUnacked = Activator.CreateInstance(pendingType, session, target, "private unacked")!;
    filteredUnacked
        .GetType()
        .GetProperty("StartedAt")!
        .SetValue(filteredUnacked, Stopwatch.GetTimestamp() - 6 * Stopwatch.Frequency);
    filteredUnacked
        .GetType()
        .GetProperty("SentAt")!
        .SetValue(filteredUnacked, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    filteredPending.Add(filteredUnacked);
    Call(filteredSender, "Update", session);
    Check(
        (await ReadHistoryAsync()).All(row => (string)Get(row, "Body")! != "private unacked"),
        "Filtered failed Tell without echo must not be persisted."
    );

    // Deleting a conversation must prevent delayed rejections from attaching to reused SQLite row IDs.
    var deleteOk = await (Task<bool>)Call(store, "DeleteConversationAsync", 1UL, key)!;
    Check(deleteOk, "DeleteConversationAsync should delete conversation.");
    var peer2 = New("PlayerIdentity", 3UL, "Other Friend", 1U, "World A");
    var conv2 = TypeOf("ConversationDescriptor").GetMethod("FromFriend")!.Invoke(null, [peer2])!;
    var key2 = Get(conv2, "Key")!;
    var incoming2 = New(
        "CapturedMessage",
        session,
        conv2,
        peer2,
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        false,
        "reused id",
        Enum.ToObject(TypeOf("MessageKind"), 0),
        null
    );
    var reusedId = await (Task<long>)Call(store, "RecordAsync", incoming2, true)!;
    Check(reusedId == 1L, "SQLite should reuse ID 1 after deleting the only conversation.");
    var staleTask = Task.FromResult(reusedId);
    var staleAttached = await (Task<bool>)Call(store, "RecordRejectionAsync", 1UL, staleTask, outgoing, busy)!;
    Check(!staleAttached, "Delayed rejection must not attach to a different conversation or incoming message.");
    var loadConv2 = (Task)Call(store, "ReadPageAsync", 1UL, key2, null)!;
    await loadConv2;
    var conv2Msgs = ((IEnumerable)Get(Get(loadConv2, "Result")!, "Messages")!).Cast<object>().ToArray();
    Check(Get(conv2Msgs.Single(), "Rejection") is null, "Reused message ID must remain unrejected.");

    // Incomplete party rosters must be treated as unresolved by SocialDirectory.ResolveActiveParty.
    var dictIdentityType = typeof(Dictionary<,>).MakeGenericType(typeof(ulong), TypeOf("PlayerIdentity"));
    var twoMembers = Activator.CreateInstance(dictIdentityType)!;
    Call(twoMembers, "Add", 1UL, owner);
    Call(twoMembers, "Add", 2UL, peer);
    var mainComplete = Activator.CreateInstance(TypeOf("SocialDirectory+PartyReadResult"), 2, twoMembers, false)!;
    var crossIncomplete = Activator.CreateInstance(TypeOf("SocialDirectory+PartyReadResult"), 3, null, true)!;
    var resolveParty = TypeOf("SocialDirectory")
        .GetMethod("ResolveActiveParty", BindingFlags.Static | BindingFlags.NonPublic)!;
    var resolvePartyArgs = new object?[] { session, mainComplete, crossIncomplete, false };
    var resolvedParty = resolveParty.Invoke(null, resolvePartyArgs);
    Check(
        resolvedParty is null && (bool)resolvePartyArgs[3]!,
        "Incomplete cross-realm roster must keep party unresolved even when main party has 2 members."
    );

    // Delayed rejection arriving before echo (outside submitting window) must match and attach without duplicating.
    pending.Clear();
    var asyncRejected = Submit();
    SetField(sender, "submitting", null);
    Call(sender, "Reject", asyncRejected, busy);
    var delayedEcho = (Task<long>)Call(store, "RecordAsync", outgoing, true)!;
    await delayedEcho;
    Call(sender, "OnCaptured", outgoing, delayedEcho);
    Check(
        pending.Count == 1
            && Get(asyncRejected, "Echo") == delayedEcho
            && (bool)Get(asyncRejected, "EchoObserved")!
            && (bool)
                Get(asyncRejected, "Rejection")!
                    .GetType()
                    .GetField("AttachedToMessage")!
                    .GetValue(Get(asyncRejected, "Rejection")!)!,
        "Async echo arriving after rejection with no unrejected retry must attach to the rejected attempt."
    );

    // Invalidated submitting request must not absorb rejections for other active requests.
    pending.Clear();
    var invalidatedAttempt = Submit();
    Call(invalidatedAttempt, "MarkInvalidated");
    var validPending = Activator.CreateInstance(pendingType, session, target, "Other text")!;
    validPending.GetType().GetProperty("StartedAt")!.SetValue(validPending, Stopwatch.GetTimestamp());
    validPending
        .GetType()
        .GetProperty("SentAt")!
        .SetValue(validPending, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    pending.Add(validPending);
    Call(sender, "HandleRejection", session, 50U, rightWorld, true, false, busy);
    Check(
        Get(invalidatedAttempt, "Rejection") is null && Get(validPending, "Rejection") is not null,
        "Invalidated submitting request must not absorb rejections meant for valid pending requests."
    );
    SetField(sender, "submitting", null);

    // RecordRejectionAsync must await an incomplete echo Task instead of dropping the rejection.
    var delayedTcs = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
    var lateMsgId = await (Task<long>)Call(store, "RecordAsync", outgoing, true)!;
    var attachTask = (Task<bool>)Call(store, "RecordRejectionAsync", 1UL, delayedTcs.Task, outgoing, busy)!;
    Check(!attachTask.IsCompleted, "RecordRejectionAsync should wait for an incomplete echo task.");
    delayedTcs.SetResult(lateMsgId);
    Check(await attachTask, "RecordRejectionAsync must attach rejection once the awaited echo task completes.");

    Console.WriteLine("Tell echo priority, failed-attempt history, and rejection world matching passed.");

    object Submit()
    {
        var attempt = Activator.CreateInstance(pendingType, session, target, body)!;
        attempt.GetType().GetProperty("StartedAt")!.SetValue(attempt, Stopwatch.GetTimestamp());
        attempt.GetType().GetProperty("SentAt")!.SetValue(attempt, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        pending.Add(attempt);
        SetField(sender, "submitting", attempt);
        return attempt;
    }

    async Task<object[]> ReadHistoryAsync()
    {
        var load = (Task)Call(store, "ReadPageAsync", 1UL, key, null)!;
        await load;
        return ((IEnumerable)Get(Get(load, "Result")!, "Messages")!).Cast<object>().ToArray();
    }
}
finally
{
    directory.Delete(recursive: true);
}

Type TypeOf(string name) => plugin.GetType($"FFXIVMomoTalk.Chat.{name}", throwOnError: true)!;
object New(string name, params object?[] arguments) => Activator.CreateInstance(TypeOf(name), arguments)!;

static object? Get(object instance, string property) => instance.GetType().GetProperty(property)!.GetValue(instance);

static void SetField(object instance, string name, object? value) =>
    instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

static object? Call(object instance, string name, params object?[] arguments) =>
    (
        instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public)
        ?? instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
    )!.Invoke(instance, arguments);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
