#!/usr/bin/env dotnet
// dotnet run --file tests/HiddenAndPinnedQueries.cs after building the plugin in Debug.
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3

using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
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

var plugin = Assembly.LoadFrom(pluginPath);
var directory = Directory.CreateTempSubdirectory("momotalk-hidden-pinned-");
try
{
    await VerifyConcurrentHiddenAndPinnedQueriesAsync(directory.FullName);
    Console.WriteLine("Hidden and pinned concurrent query completion checks passed.");
}
finally
{
    directory.Delete(recursive: true);
}

async Task VerifyConcurrentHiddenAndPinnedQueriesAsync(string root)
{
    const ulong owner = 0x4004UL;
    await using var cache = (IAsyncDisposable)New("CacheStore", root);

    var convKeyType = ChatType("ConversationKey");
    var tellMethod = convKeyType.GetMethod("Tell")!;
    var pinnedKey = tellMethod.Invoke(null, [201UL])!;
    var hiddenKey = tellMethod.Invoke(null, [202UL])!;
    var otherKey = tellMethod.Invoke(null, [203UL])!;

    var pinScopeType = ChatType("PinScope");
    var chatScope = Enum.Parse(pinScopeType, "Chat");
    var friendScope = Enum.Parse(pinScopeType, "Friend");
    var chatPin = New("PinKey", chatScope, pinnedKey);
    var friendPin = New("PinKey", friendScope, pinnedKey);

    await (Task)Call(cache, "PinItemAsync", owner, chatPin)!;
    await (Task)Call(cache, "PinItemAsync", owner, friendPin)!;
    await (Task)Call(cache, "HideConversationAsync", owner, hiddenKey)!;

    var localPlayer = New("PlayerIdentity", owner, "Local Player", 1U, "World A");
    var session = New("PlayerSession", owner, localPlayer);
    var friendPinned = New("PlayerIdentity", 201UL, "Pinned Friend", 1U, "World A");
    var friendHidden = New("PlayerIdentity", 202UL, "Hidden Friend", 1U, "World A");
    var friendOther = New("PlayerIdentity", 203UL, "Recent Friend", 1U, "World A");
    var snapshot = CreateSnapshot(session, friendPinned, friendHidden, friendOther);

    var fromFriend = ChatType("ConversationDescriptor").GetMethod("FromFriend")!;
    var summaryType = ChatType("ConversationSummary");
    var summaries = MakeTypedArray(
        summaryType,
        New("ConversationSummary", fromFriend.Invoke(null, [friendPinned])!, null, 1_000L),
        New("ConversationSummary", fromFriend.Invoke(null, [friendHidden])!, null, 2_000L),
        New("ConversationSummary", fromFriend.Invoke(null, [friendOther])!, null, 3_000L)
    );

    var windowType = plugin.GetType("FFXIVMomoTalk.Windows.MomoTalkWindow", throwOnError: true)!;
    var sessionStateType = plugin.GetType("FFXIVMomoTalk.Windows.WindowSessionState", throwOnError: true)!;
    var window = RuntimeHelpers.GetUninitializedObject(windowType);
    var sessionState = Activator.CreateInstance(sessionStateType, session, 0L)!;
    SetField(window, "cache", cache);
    SetField(window, "sessionState", sessionState);
    SetField(window, "sortByRecent", true);
    SetField(sessionState, "Summaries", summaries);

    var hiddenSync = GetProp(sessionState, "HiddenSync")!;
    var pinnedSync = GetProp(sessionState, "PinnedSync")!;

    // Frame 1: start both queries.
    Call(window, "UpdateHidden", snapshot);
    Call(window, "UpdatePinned", snapshot);

    var hiddenQuery = (Task?)GetField(hiddenSync, "query");
    var pinnedQuery = (Task?)GetField(pinnedSync, "query");
    Check(hiddenQuery is not null && pinnedQuery is not null, "Both hiddenQuery and pinnedQuery must be started.");

    // Wait until both queries have completed simultaneously.
    await Task.WhenAll(hiddenQuery!, pinnedQuery!);

    // Frame 2: UpdateHidden runs before UpdatePinned, matching MomoTalkWindow.Draw.
    Call(window, "UpdateHidden", snapshot);
    Call(window, "UpdatePinned", snapshot);

    var hiddenSet = ((IEnumerable)GetProp(sessionState, "Hidden")!).Cast<object>().ToHashSet();
    var pinnedSet = ((IEnumerable)GetProp(sessionState, "Pinned")!).Cast<object>().ToHashSet();
    Check((bool)GetProp(hiddenSync, "Loaded")!, "HiddenSync.Loaded must be true after UpdateHidden completes.");
    Check(hiddenSet.Count == 1 && hiddenSet.Contains(hiddenKey), "hidden must contain the hidden conversation.");
    Check(
        pinnedSet.Count == 2 && pinnedSet.Contains(chatPin) && pinnedSet.Contains(friendPin),
        "pinned must retain all pinned items when hiddenQuery and pinnedQuery complete together."
    );

    var rows = ((IEnumerable)GetField(sessionState, "Rows")!).Cast<object>().ToArray();
    var hiddenRows = ((IEnumerable)GetField(sessionState, "HiddenRows")!).Cast<object>().ToArray();
    Check(rows.Length == 2, "rows must contain the two visible conversations.");
    Check(
        Equals(RowKey(rows[0]), pinnedKey) && Equals(RowKey(rows[1]), otherKey),
        "Pinned conversation must sort ahead of newer unpinned conversation."
    );
    Check(hiddenRows.Length == 1 && Equals(RowKey(hiddenRows[0]), hiddenKey), "hiddenRows must contain hiddenKey.");

    // Subsequent hide reloads hiddenQuery while pinnedRevision stays unchanged.
    await (Task)Call(cache, "HideConversationAsync", owner, otherKey)!;
    Call(window, "UpdateHidden", snapshot);
    var hiddenReload = (Task?)GetField(hiddenSync, "query");
    Check(hiddenReload is not null, "UpdateHidden must start a reload after HideConversationAsync.");
    await hiddenReload!;

    // Optimistic unhide during an in-flight/just-completed stale query must not be clobbered.
    Call(window, "UnhideConversation", otherKey);
    Call(window, "UpdateHidden", snapshot);
    hiddenSet = ((IEnumerable)GetProp(sessionState, "Hidden")!).Cast<object>().ToHashSet();
    Check(
        hiddenSet.Count == 1 && hiddenSet.Contains(hiddenKey),
        "Stale query result must be discarded after an optimistic unhide mutation."
    );

    // Wait for the unhide write and subsequent fresh reload.
    var pendingWrites = ((IEnumerable)GetField(hiddenSync, "pendingWrites")!).Cast<Task>().ToArray();
    if (pendingWrites.Length > 0)
        await Task.WhenAll(pendingWrites);
    Call(window, "UpdateHidden", snapshot);
    var freshReload = (Task?)GetField(hiddenSync, "query");
    if (freshReload is not null)
    {
        await freshReload;
        Call(window, "UpdateHidden", snapshot);
    }

    hiddenSet = ((IEnumerable)GetProp(sessionState, "Hidden")!).Cast<object>().ToHashSet();
    pinnedSet = ((IEnumerable)GetProp(sessionState, "Pinned")!).Cast<object>().ToHashSet();
    Check(
        hiddenSet.Count == 1 && hiddenSet.Contains(hiddenKey),
        "hidden must reflect only hiddenKey after optimistic unhide and fresh reload."
    );
    Check(
        pinnedSet.Count == 2 && pinnedSet.Contains(chatPin) && pinnedSet.Contains(friendPin),
        "Completing a subsequent hiddenQuery must not clear existing pinned items."
    );

    rows = ((IEnumerable)GetField(sessionState, "Rows")!).Cast<object>().ToArray();
    Check(
        rows.Length == 2 && Equals(RowKey(rows[0]), pinnedKey) && Equals(RowKey(rows[1]), otherKey),
        "Both visible conversations must remain visible after optimistic unhide."
    );
}

Type ChatType(string name) => plugin.GetType($"FFXIVMomoTalk.Chat.{name}", throwOnError: true)!;
object New(string name, params object?[] arguments) => Activator.CreateInstance(ChatType(name), arguments)!;

object CreateSnapshot(object playerSession, params object[] friends)
{
    var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(ulong), ChatType("PlayerIdentity"));
    var dict = Activator.CreateInstance(dictType)!;
    var add = dictType.GetMethod("Add")!;
    foreach (var friend in friends)
        add.Invoke(dict, [friend.GetType().GetProperty("ContentId")!.GetValue(friend)!, friend]);

    var empty = ChatType("SocialSnapshot").GetMethod("Empty")!.Invoke(null, [playerSession])!;
    var clone = empty.GetType().GetMethod("<Clone>$")!.Invoke(empty, null)!;
    clone.GetType().GetProperty("Friends")!.SetValue(clone, dict);
    return clone;
}

Array MakeTypedArray(Type elementType, params object[] items)
{
    var arr = Array.CreateInstance(elementType, items.Length);
    for (var i = 0; i < items.Length; i++)
        arr.SetValue(items[i], i);
    return arr;
}

static object RowKey(object summary)
{
    var desc = summary.GetType().GetProperty("Conversation")!.GetValue(summary)!;
    return desc.GetType().GetProperty("Key")!.GetValue(desc)!;
}

static object? GetField(object instance, string name) =>
    instance
        .GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
        .GetValue(instance);

static object? GetProp(object instance, string name) =>
    instance
        .GetType()
        .GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
        .GetValue(instance);

static void SetField(object instance, string name, object? value) =>
    instance
        .GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
        .SetValue(instance, value);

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
