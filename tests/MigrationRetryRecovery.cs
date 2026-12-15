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
var characterStoreType = plugin.GetType("FFXIVMomoTalk.Chat.CharacterSqliteStore", throwOnError: true)!;
var messageStoreType = plugin.GetType("FFXIVMomoTalk.Chat.MessageStore", throwOnError: true)!;
var chatCaptureType = plugin.GetType("FFXIVMomoTalk.Chat.ChatCapture", throwOnError: true)!;
var identityType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerIdentity", throwOnError: true)!;
var sessionType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerSession", throwOnError: true)!;

var owner = Activator.CreateInstance(identityType, ownerId, "Local Player", 1U, "World A")!;
var session = Activator.CreateInstance(sessionType, ownerId, owner)!;
var failedMigrationsType = typeof(ConcurrentDictionary<,>).MakeGenericType(typeof(ulong), typeof(string));
var ownerSetType = typeof(ConcurrentDictionary<,>).MakeGenericType(typeof(ulong), typeof(byte));
var retryMapType = typeof(Dictionary<,>).MakeGenericType(characterStoreType, typeof(Task));

// 1. Successful retry clears the stale write-failure banner and summary failure state.
var storedMessages = CreateMessageStore();
var capture = CreateCapture(ownerId);
var retries = CreateRetries(storedMessages, Task.CompletedTask);
var window = CreateWindow(storedMessages, capture, retries);
Call(window, "UpdateMigrationRetry");
Check(
    (ulong)GetProp(capture, "FailedWriteOwner")! == 0
        && !(bool)GetField(window, "summaryFailed")!
        && (long)GetField(window, "summaryRevision")! == -1
        && retries.Count == 0,
    "Successful messages migration retry must clear failed-write state and reset summary state."
);

// 2. A store that failed again after the retry task completed must not be treated as healthy.
var stillFailedStore = CreateMessageStore(ownerId);
var stillFailedCapture = CreateCapture(ownerId);
var stillFailedRetries = CreateRetries(stillFailedStore, Task.CompletedTask);
var stillFailedWindow = CreateWindow(stillFailedStore, stillFailedCapture, stillFailedRetries);
Call(stillFailedWindow, "UpdateMigrationRetry");
Check(
    (ulong)GetProp(stillFailedCapture, "FailedWriteOwner")! == ownerId
        && (bool)GetField(stillFailedWindow, "summaryFailed")!
        && (long)GetField(stillFailedWindow, "summaryRevision")! == 7L
        && stillFailedRetries.Count == 0,
    "Migration retry must not clear failure UI when the store is still failed."
);

Console.WriteLine("Migration retry recovery clears stale write failures and respects store health.");

object CreateMessageStore(ulong failedOwner = 0)
{
    var store = RuntimeHelpers.GetUninitializedObject(messageStoreType);
    SetBaseField(store, "failedMigrations", Activator.CreateInstance(failedMigrationsType)!);
    var failedOwners = (IDictionary)Activator.CreateInstance(ownerSetType)!;
    if (failedOwner != 0)
        failedOwners.Add(failedOwner, (byte)0);
    SetBaseField(store, "failedOwners", failedOwners);
    SetBaseField(store, "incompatibleOwners", Activator.CreateInstance(ownerSetType)!);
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

object CreateWindow(object store, object captureInstance, IDictionary retriesMap)
{
    var windowInstance = RuntimeHelpers.GetUninitializedObject(windowType);
    var stores = Array.CreateInstance(characterStoreType, 1);
    stores.SetValue(store, 0);
    SetField(windowInstance, "stores", stores);
    SetField(windowInstance, "messages", store);
    SetField(windowInstance, "session", session);
    SetField(windowInstance, "capture", captureInstance);
    SetField(windowInstance, "summaryFailed", true);
    SetField(windowInstance, "summaryRevision", 7L);
    SetField(windowInstance, "migrationRetries", retriesMap);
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
