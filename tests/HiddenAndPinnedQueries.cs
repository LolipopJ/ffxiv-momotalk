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
    var window = RuntimeHelpers.GetUninitializedObject(windowType);
    SetField(window, "cache", cache);
    SetField(window, "session", session);
    SetField(window, "hidden", Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(convKeyType))!);
    SetField(window, "pinned", Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(ChatType("PinKey")))!);
    SetField(window, "summaries", summaries);
    SetField(window, "rows", Array.CreateInstance(summaryType, 0));
    SetField(window, "hiddenRows", Array.CreateInstance(summaryType, 0));
    SetField(window, "sortByRecent", true);
    SetField(window, "hiddenRevision", -1L);
    SetField(window, "pinnedRevision", -1L);

    // Frame 1: start both queries.
    Call(window, "UpdateHidden", snapshot);
    Call(window, "UpdatePinned", snapshot);

    var hiddenQuery = (Task?)GetField(window, "hiddenQuery");
    var pinnedQuery = (Task?)GetField(window, "pinnedQuery");
    Check(hiddenQuery is not null && pinnedQuery is not null, "Both hiddenQuery and pinnedQuery must be started.");

    // Wait until both queries have completed simultaneously.
    await Task.WhenAll(hiddenQuery!, pinnedQuery!);

    // Frame 2: UpdateHidden runs before UpdatePinned, matching MomoTalkWindow.Draw.
    Call(window, "UpdateHidden", snapshot);
    Call(window, "UpdatePinned", snapshot);

    var hiddenSet = ((IEnumerable)GetField(window, "hidden")!).Cast<object>().ToHashSet();
    var pinnedSet = ((IEnumerable)GetField(window, "pinned")!).Cast<object>().ToHashSet();
    Check((bool)GetField(window, "hiddenLoaded")!, "hiddenLoaded must be true after UpdateHidden completes.");
    Check(hiddenSet.Count == 1 && hiddenSet.Contains(hiddenKey), "hidden must contain the hidden conversation.");
    Check(
        pinnedSet.Count == 2 && pinnedSet.Contains(chatPin) && pinnedSet.Contains(friendPin),
        "pinned must retain all pinned items when hiddenQuery and pinnedQuery complete together."
    );

    var rows = ((IEnumerable)GetField(window, "rows")!).Cast<object>().ToArray();
    var hiddenRows = ((IEnumerable)GetField(window, "hiddenRows")!).Cast<object>().ToArray();
    Check(rows.Length == 2, "rows must contain the two visible conversations.");
    Check(
        Equals(RowKey(rows[0]), pinnedKey) && Equals(RowKey(rows[1]), otherKey),
        "Pinned conversation must sort ahead of newer unpinned conversation."
    );
    Check(hiddenRows.Length == 1 && Equals(RowKey(hiddenRows[0]), hiddenKey), "hiddenRows must contain hiddenKey.");

    // Subsequent hide reloads hiddenQuery while pinnedRevision stays unchanged.
    await (Task)Call(cache, "HideConversationAsync", owner, otherKey)!;
    Call(window, "UpdateHidden", snapshot);
    var hiddenReload = (Task?)GetField(window, "hiddenQuery");
    Check(hiddenReload is not null, "UpdateHidden must start a reload after HideConversationAsync.");
    await hiddenReload!;

    Call(window, "UpdateHidden", snapshot);
    Call(window, "UpdatePinned", snapshot);

    hiddenSet = ((IEnumerable)GetField(window, "hidden")!).Cast<object>().ToHashSet();
    pinnedSet = ((IEnumerable)GetField(window, "pinned")!).Cast<object>().ToHashSet();
    Check(
        hiddenSet.Count == 2 && hiddenSet.Contains(hiddenKey) && hiddenSet.Contains(otherKey),
        "hidden must include the newly hidden conversation."
    );
    Check(
        pinnedSet.Count == 2 && pinnedSet.Contains(chatPin) && pinnedSet.Contains(friendPin),
        "Completing a subsequent hiddenQuery must not clear existing pinned items."
    );

    rows = ((IEnumerable)GetField(window, "rows")!).Cast<object>().ToArray();
    Check(
        rows.Length == 1 && Equals(RowKey(rows[0]), pinnedKey),
        "Only the pinned visible conversation should remain."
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
    instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance);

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
