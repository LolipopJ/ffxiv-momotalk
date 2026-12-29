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
var ownerHealthKindType = characterStoreType.GetNestedType("OwnerHealthKind", BindingFlags.NonPublic)!;
var ownerHealthType = characterStoreType.GetNestedType("OwnerHealth", BindingFlags.NonPublic)!;
var ownerHealthMapType = typeof(ConcurrentDictionary<,>).MakeGenericType(typeof(ulong), ownerHealthType);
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

// 6. StoreSync<T> regressions: Invalidate during in-flight failing query, no-op write after failure, sync throw in startQuery.
var storeSyncType = plugin
    .GetType("FFXIVMomoTalk.Windows.StoreSync`1", throwOnError: true)!
    .MakeGenericType(typeof(int));
var pollMethod = storeSyncType.GetMethod("Poll")!;
var invalidateMethod = storeSyncType.GetMethod("Invalidate")!;
var trackWriteMethod = storeSyncType.GetMethod("TrackWrite")!;

var inFlightFailSync = Activator.CreateInstance(storeSyncType)!;
var failTcs = new TaskCompletionSource<int>();
var pollCount = 0;
pollMethod.Invoke(
    inFlightFailSync,
    [
        1L,
        (Func<Task<int>>)(
            () =>
            {
                pollCount++;
                return pollCount == 1 ? failTcs.Task : Task.FromResult(42);
            }
        ),
        false,
        null,
    ]
);
invalidateMethod.Invoke(inFlightFailSync, null);
failTcs.SetException(new IOException("stale query failure"));
pollMethod.Invoke(
    inFlightFailSync,
    [
        1L,
        (Func<Task<int>>)(
            () =>
            {
                pollCount++;
                return Task.FromResult(42);
            }
        ),
        false,
        null,
    ]
);
Check(
    !(bool)GetProp(inFlightFailSync, "Failed")! && pollCount == 2,
    "Invalidate during an in-flight query must discard a stale failure and immediately start a fresh query."
);

var noopWriteSync = Activator.CreateInstance(storeSyncType)!;
var noopPolls = 0;
pollMethod.Invoke(
    noopWriteSync,
    [
        5L,
        (Func<Task<int>>)(
            () =>
            {
                noopPolls++;
                return noopPolls == 1 ? Task.FromException<int>(new IOException("read failed")) : Task.FromResult(9);
            }
        ),
        false,
        null,
    ]
);
pollMethod.Invoke(
    noopWriteSync,
    [
        5L,
        (Func<Task<int>>)(
            () =>
            {
                noopPolls++;
                return Task.FromResult(9);
            }
        ),
        false,
        null,
    ]
);
Check((bool)GetProp(noopWriteSync, "Failed")!, "Initial failing query must mark StoreSync as Failed.");
trackWriteMethod.Invoke(noopWriteSync, [Task.CompletedTask]);
pollMethod.Invoke(
    noopWriteSync,
    [
        5L,
        (Func<Task<int>>)(
            () =>
            {
                noopPolls++;
                return Task.FromResult(9);
            }
        ),
        false,
        null,
    ]
);
Check(
    !(bool)GetProp(noopWriteSync, "Failed")! && noopPolls == 2,
    "A no-op write completing after a failed query must reset revision and trigger a fresh query."
);

var syncThrowSync = Activator.CreateInstance(storeSyncType)!;
Exception? capturedStartError = null;
var startAttempts = 0;
pollMethod.Invoke(
    syncThrowSync,
    [
        3L,
        (Func<Task<int>>)(
            () =>
            {
                startAttempts++;
                if (startAttempts == 1)
                    throw new InvalidOperationException("sync start failure");
                return Task.FromResult(7);
            }
        ),
        false,
        (Action<Exception>)(ex => capturedStartError = ex),
    ]
);
Check(
    (bool)GetProp(syncThrowSync, "Failed")!
        && capturedStartError is InvalidOperationException
        && (long)GetField(syncThrowSync, "revision")! == -1,
    "Synchronous exception in startQuery must mark Failed, report error, and leave revision unlocked."
);
invalidateMethod.Invoke(syncThrowSync, null);
pollMethod.Invoke(
    syncThrowSync,
    [
        3L,
        (Func<Task<int>>)(
            () =>
            {
                startAttempts++;
                return Task.FromResult(7);
            }
        ),
        false,
        null,
    ]
);
Check(startAttempts == 2, "Invalidate after synchronous startQuery failure must allow retrying the same revision.");

// 7. CompleteDeleteMessage clears a pruned selected temporary chat without clearing Contacts NarrowShowingDetail.
var navTabType = windowType.GetNestedType("NavTab", BindingFlags.NonPublic)!;
var convKeyType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationKey", throwOnError: true)!;
var convDescType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationDescriptor", throwOnError: true)!;
var snapshotType = plugin.GetType("FFXIVMomoTalk.Chat.SocialSnapshot", throwOnError: true)!;
var aiReplyType = plugin.GetType("FFXIVMomoTalk.Chat.AiReplyService", throwOnError: true)!;
var chatTranslationType = plugin.GetType("FFXIVMomoTalk.Chat.ChatTranslationService", throwOnError: true)!;
var tempKey = convKeyType.GetMethod("TempParty")!.Invoke(null, null)!;
var tempDesc = Activator.CreateInstance(convDescType, tempKey, "Temp", 0U, string.Empty)!;
var tempEmptySnap = snapshotType.GetMethod("Empty")!.Invoke(null, [session])!;
var aiStub = RuntimeHelpers.GetUninitializedObject(aiReplyType);
#pragma warning disable CS9216
SetField(aiStub, "gate", new System.Threading.Lock());
#pragma warning restore CS9216
SetField(
    aiStub,
    "states",
    Activator.CreateInstance(
        typeof(Dictionary<,>).MakeGenericType(
            convKeyType,
            aiReplyType.GetNestedType("ConversationReplyState", BindingFlags.NonPublic)!
        )
    )!
);
var transStub = RuntimeHelpers.GetUninitializedObject(chatTranslationType);
#pragma warning disable CS9216
SetField(transStub, "gate", new System.Threading.Lock());
#pragma warning restore CS9216
SetField(
    transStub,
    "translationStates",
    Activator.CreateInstance(
        typeof(Dictionary<,>).MakeGenericType(
            convKeyType,
            chatTranslationType.GetNestedType("ConversationTranslationState", BindingFlags.NonPublic)!
        )
    )!
);
var delWindow = CreateWindow(storedMessages, CreateCapture(0), (IDictionary)Activator.CreateInstance(retryMapType)!);
SetField(delWindow, "aiReply", aiStub);
SetField(delWindow, "chatTranslation", transStub);
SetField(
    delWindow,
    "cache",
    RuntimeHelpers.GetUninitializedObject(plugin.GetType("FFXIVMomoTalk.Chat.CacheStore", throwOnError: true)!)
);
SetField(delWindow, "activeTab", Enum.Parse(navTabType, "Contacts"));
var delState = GetField(delWindow, "sessionState")!;
SetField(delState, "Selected", tempDesc);
SetField(delState, "NarrowShowingDetail", true);
var draftsDict = (IDictionary)GetProp(delState, "Drafts")!;
draftsDict.Add(tempKey, Activator.CreateInstance(plugin.GetType("FFXIVMomoTalk.Windows.Draft", throwOnError: true)!)!);
var delCacheStore = GetField(delWindow, "cache")!;
var delHealth = (IDictionary)Activator.CreateInstance(ownerHealthMapType)!;
delHealth.Add(
    ownerId,
    Activator.CreateInstance(ownerHealthType, Enum.Parse(ownerHealthKindType, "Incompatible"), "skip cache write")!
);
SetBaseField(delCacheStore, "ownerHealth", delHealth);
SetField(
    delWindow,
    "completionPopup",
    Activator.CreateInstance(plugin.GetType("FFXIVMomoTalk.Windows.ChatCompletionPopupState", throwOnError: true)!)!
);
long[] deletedIds = [1L];
Call(delWindow, "CompleteDeleteMessage", tempEmptySnap, tempKey, deletedIds, true);
Check(
    GetField(delState, "Selected") is null
        && !draftsDict.Contains(tempKey)
        && (bool)GetField(delState, "NarrowShowingDetail")!,
    "CompleteDeleteMessage must clear Selected when pruning a temp chat without clearing Contacts NarrowShowingDetail."
);

// 8. OwnerHealth kinds are mutually exclusive.
var migOnly = CreateStore(messageStoreType, failedOwner: ownerId, migrationError: "mig err");
Check(
    (bool)Call(migOnly, "HasMigrationFailure", ownerId)!
        && !(bool)Call(migOnly, "IsIncompatibleFor", ownerId)!
        && (bool)Call(migOnly, "CanRetryFor", ownerId)!,
    "MigrationFailed store must report HasMigrationFailure and CanRetryFor without IsIncompatibleFor."
);
var incompatOnly = CreateStore(messageStoreType, failedOwner: ownerId, incompatible: true);
Check(
    (bool)Call(incompatOnly, "IsIncompatibleFor", ownerId)!
        && !(bool)Call(incompatOnly, "HasMigrationFailure", ownerId)!
        && !(bool)Call(incompatOnly, "CanRetryFor", ownerId)!,
    "Incompatible store must report IsIncompatibleFor without HasMigrationFailure or CanRetryFor."
);
var transientOnly = CreateStore(messageStoreType, failedOwner: ownerId);
Check(
    (bool)Call(transientOnly, "IsFailedFor", ownerId)!
        && !(bool)Call(transientOnly, "HasMigrationFailure", ownerId)!
        && !(bool)Call(transientOnly, "IsIncompatibleFor", ownerId)!
        && (bool)Call(transientOnly, "CanRetryFor", ownerId)!,
    "TransientFailure store must report IsFailedFor and CanRetryFor only."
);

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
    var healthMap = (IDictionary)Activator.CreateInstance(ownerHealthMapType)!;
    if (failedOwner != 0)
    {
        var kindName =
            incompatible ? "Incompatible"
            : migrationError is not null ? "MigrationFailed"
            : "TransientFailure";
        var error = incompatible ? "incompatible schema" : migrationError;
        healthMap.Add(
            failedOwner,
            Activator.CreateInstance(ownerHealthType, Enum.Parse(ownerHealthKindType, kindName), error)!
        );
    }
    SetBaseField(store, "ownerHealth", healthMap);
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
    instance
        .GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
        .SetValue(instance, value);

static object? GetField(object instance, string name) =>
    instance
        .GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
        .GetValue(instance);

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
