#!/usr/bin/env dotnet
// dotnet run --file tests/MigrationRetryRecovery.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Collections;
using System.Collections.Concurrent;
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

const ulong ownerId = 0x9001UL;
var windowType = plugin.GetType("FFXIVMomoTalk.Windows.MomoTalkWindow", throwOnError: true)!;
var sessionStateType = plugin.GetType("FFXIVMomoTalk.Windows.WindowSessionState", throwOnError: true)!;
var characterStoreType = plugin.GetType("FFXIVMomoTalk.Chat.CharacterSqliteStore", throwOnError: true)!;
var messageStoreType = plugin.GetType("FFXIVMomoTalk.Chat.MessageStore", throwOnError: true)!;
var notesStoreType = plugin.GetType("FFXIVMomoTalk.Chat.NotesStore", throwOnError: true)!;
var chatCaptureType = plugin.GetType("FFXIVMomoTalk.Chat.ChatCapture", throwOnError: true)!;
var identityType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerIdentity", throwOnError: true)!;
var sessionType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerSession", throwOnError: true)!;

var owner = Activator.CreateInstance(identityType, ownerId, "Local Player", 1U, "World A")!;
var session = Activator.CreateInstance(sessionType, ownerId, owner)!;
var failedMigrationsType = typeof(ConcurrentDictionary<,>).MakeGenericType(typeof(ulong), typeof(string));
var ownerSetType = typeof(ConcurrentDictionary<,>).MakeGenericType(typeof(ulong), typeof(byte));
var retryMapType = typeof(Dictionary<,>).MakeGenericType(characterStoreType, typeof(Task));

// 1. Successful retry clears the stale write-failure banner and summary failure state.
var storedMessages = CreateStore(messageStoreType);
var capture = CreateCapture(ownerId);
var retries = CreateRetries(storedMessages, Task.CompletedTask);
var window = CreateWindow(storedMessages, capture, retries);
var sessionState = GetField(window, "sessionState")!;
var summariesSync = GetProp(sessionState, "SummariesSync")!;
var windowRetries = (IDictionary)GetProp(sessionState, "MigrationRetries")!;
Call(window, "UpdateMigrationRetry");
Check(
    (ulong)GetProp(capture, "FailedWriteOwner")! == 0
        && !(bool)GetProp(summariesSync, "Failed")!
        && (long)GetField(summariesSync, "revision")! == -1
        && windowRetries.Count == 0,
    "Successful messages migration retry must clear failed-write state and reset summary state."
);

// 2. A store that failed again after the retry task completed must not be treated as healthy.
var stillFailedStore = CreateStore(messageStoreType, failedOwner: ownerId);
var stillFailedCapture = CreateCapture(ownerId);
var stillFailedRetries = CreateRetries(stillFailedStore, Task.CompletedTask);
var stillFailedWindow = CreateWindow(stillFailedStore, stillFailedCapture, stillFailedRetries);
var stillFailedState = GetField(stillFailedWindow, "sessionState")!;
var stillFailedSync = GetProp(stillFailedState, "SummariesSync")!;
var stillFailedWindowRetries = (IDictionary)GetProp(stillFailedState, "MigrationRetries")!;
Call(stillFailedWindow, "UpdateMigrationRetry");
Check(
    (ulong)GetProp(stillFailedCapture, "FailedWriteOwner")! == ownerId
        && (bool)GetProp(stillFailedSync, "Failed")!
        && (long)GetField(stillFailedSync, "revision")! == 7L
        && stillFailedWindowRetries.Count == 0,
    "Migration retry must not clear failure UI when the store is still failed."
);

// 3. RetryNotesLoad with a migration failure queues migration retry without immediately starting a read query.
var failedNotesStore = CreateStore(notesStoreType, failedOwner: ownerId, migrationError: "migration failed");
var notesRetries = (IDictionary)Activator.CreateInstance(retryMapType)!;
var notesWindow = CreateWindow(storedMessages, CreateCapture(0), notesRetries, notesStore: failedNotesStore);
var notesState = GetField(notesWindow, "sessionState")!;
var notesSync = GetProp(notesState, "NotesSync")!;
var notesWindowRetries = (IDictionary)GetProp(notesState, "MigrationRetries")!;
SetField(notesSync, "failed", true);
SetField(notesSync, "revision", 3L);
Call(notesWindow, "RetryNotesLoad");
Check(
    notesWindowRetries.Contains(failedNotesStore)
        && !((Task)notesWindowRetries[failedNotesStore]!).IsCompleted
        && !(bool)GetProp(notesSync, "IsQuerying")!
        && (bool)GetProp(notesSync, "Failed")!,
    "RetryNotesLoad must queue migration retry and defer notes query until migration completes."
);

// 4. Transient non-migration store failure exposes Retry and queues a store retry task.
var transientStore = CreateStore(messageStoreType, failedOwner: ownerId, withRequests: true);
var transientWindow = CreateWindow(
    transientStore,
    CreateCapture(0),
    (IDictionary)Activator.CreateInstance(retryMapType)!
);
var transientState = GetField(transientWindow, "sessionState")!;
var transientRetries = (IDictionary)GetProp(transientState, "MigrationRetries")!;
var transientArgs = new object?[] { ownerId, false };
var transientNames = (string?)Call(transientWindow, "GetUnavailableStores", transientArgs);
Check(
    transientNames == "messages.sqlite3" && (bool)transientArgs[1]!,
    "Transient non-migration store failure must expose Retry."
);
Call(transientWindow, "StartMigrationRetry", ownerId);
Check(
    transientRetries.Contains(transientStore) && !((Task)transientRetries[transientStore]!).IsCompleted,
    "StartMigrationRetry must queue retry for transient non-migration store failure."
);

// 5. Incompatible schema version hides Retry and refuses to queue a retry task.
var incompatibleStore = CreateStore(messageStoreType, failedOwner: ownerId, incompatible: true, withRequests: true);
var incompatibleWindow = CreateWindow(
    incompatibleStore,
    CreateCapture(0),
    (IDictionary)Activator.CreateInstance(retryMapType)!
);
var incompatibleState = GetField(incompatibleWindow, "sessionState")!;
var incompatibleRetries = (IDictionary)GetProp(incompatibleState, "MigrationRetries")!;
var incompatibleArgs = new object?[] { ownerId, false };
var incompatibleNames = (string?)Call(incompatibleWindow, "GetUnavailableStores", incompatibleArgs);
Check(
    incompatibleNames == "messages.sqlite3" && !(bool)incompatibleArgs[1]!,
    "Incompatible schema store must not expose Retry."
);
Call(incompatibleWindow, "StartMigrationRetry", ownerId);
Check(incompatibleRetries.Count == 0, "StartMigrationRetry must not queue retry for incompatible schema store.");

Console.WriteLine("Migration retry recovery clears stale write failures and respects store health.");

object CreateStore(
    Type storeType,
    ulong failedOwner = 0,
    string? migrationError = null,
    bool incompatible = false,
    bool withRequests = false
)
{
    var store = RuntimeHelpers.GetUninitializedObject(storeType);
    var failedMigrations = (IDictionary)Activator.CreateInstance(failedMigrationsType)!;
    if (migrationError is not null && failedOwner != 0)
        failedMigrations.Add(failedOwner, migrationError);
    SetBaseField(store, "failedMigrations", failedMigrations);
    var failedOwners = (IDictionary)Activator.CreateInstance(ownerSetType)!;
    if (failedOwner != 0 && !incompatible)
        failedOwners.Add(failedOwner, (byte)0);
    SetBaseField(store, "failedOwners", failedOwners);
    var incompatibleErrors = (IDictionary)Activator.CreateInstance(failedMigrationsType)!;
    if (incompatible && failedOwner != 0)
        incompatibleErrors.Add(failedOwner, "incompatible schema");
    SetBaseField(store, "incompatibleErrors", incompatibleErrors);
    SetBaseField(store, "fileName", storeType == notesStoreType ? "notes.sqlite3" : "messages.sqlite3");
    if (migrationError is not null || withRequests)
    {
        var channelType = typeof(System.Threading.Channels.Channel);
        var createUnbounded = channelType
            .GetMethods(BindingFlags.Static | BindingFlags.Public)
            .First(m => m.Name == "CreateUnbounded" && m.GetParameters().Length == 0)
            .MakeGenericMethod(typeof(Action));
        SetBaseField(store, "requests", createUnbounded.Invoke(null, null)!);
    }
    return store;
}

object CreateCapture(ulong failedWriteOwner)
{
    var captureInstance = RuntimeHelpers.GetUninitializedObject(chatCaptureType);
    SetField(captureInstance, "failedWriteOwner", failedWriteOwner);
    return captureInstance;
}

IDictionary CreateRetries(object store, Task task)
{
    var retriesMap = (IDictionary)Activator.CreateInstance(retryMapType)!;
    retriesMap.Add(store, task);
    return retriesMap;
}

object CreateWindow(object store, object captureInstance, IDictionary retriesMap, object? notesStore = null)
{
    var windowInstance = RuntimeHelpers.GetUninitializedObject(windowType);
    var stateInstance = Activator.CreateInstance(sessionStateType, session, 0L)!;
    var stores = Array.CreateInstance(characterStoreType, 1);
    stores.SetValue(store, 0);
    SetField(windowInstance, "stores", stores);
    SetField(windowInstance, "messages", store);
    if (notesStore is not null)
        SetField(windowInstance, "notesStore", notesStore);
    SetField(windowInstance, "capture", captureInstance);
    SetField(windowInstance, "sessionState", stateInstance);
    var sync = GetProp(stateInstance, "SummariesSync")!;
    SetField(sync, "failed", true);
    SetField(sync, "revision", 7L);
    var retriesField = stateInstance.GetType().GetProperty("MigrationRetries")!.GetValue(stateInstance)!;
    var addMethod = retriesField.GetType().GetMethod("Add")!;
    foreach (DictionaryEntry entry in retriesMap)
        addMethod.Invoke(retriesField, [entry.Key, entry.Value]);
    return windowInstance;
}

void SetBaseField(object instance, string name, object? value) =>
    characterStoreType.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

static void SetField(object instance, string name, object? value) =>
    instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

static object? GetField(object instance, string name) =>
    instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance);

static object? GetProp(object instance, string name) => instance.GetType().GetProperty(name)!.GetValue(instance);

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
