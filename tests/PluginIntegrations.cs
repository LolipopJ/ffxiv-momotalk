#!/usr/bin/env dotnet
// dotnet run --file tests/PluginIntegrations.cs after building the plugin in Debug.
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3

using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using IntegrationTests;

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
var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;
var deserializeCurrent = configType.GetMethod("DeserializeCurrent", BindingFlags.Static | BindingFlags.NonPublic)!;

// Fresh configuration defaults
dynamic fresh = Activator.CreateInstance(configType)!;
dynamic freshInt = fresh.Integrations;
Check(fresh.Version == 2, "Configuration version must remain v2.");
Check(freshInt.IsAtDefaults(), "Fresh integration config must report IsAtDefaults() == true.");
Check(freshInt.EnableNativeContextMenu, "Native context menu master must default to enabled.");
Check(freshInt.NativeContextMenuFriendChat, "Native context menu friend chat must default to enabled.");
Check(freshInt.NativeContextMenuStaticGroup, "Native context menu static group must default to enabled.");
Check(freshInt.EnableLodestone, "Lodestone must default to enabled.");
Check(!freshInt.EnableFFLogsViewer, "FFLogsViewer must default to disabled.");
Check(!freshInt.EnableLifestream, "Lifestream master must default to disabled.");
Check(freshInt.LifestreamWorldTravel, "LifestreamWorldTravel child must default to enabled.");
Check(freshInt.LifestreamFriendHousing, "LifestreamFriendHousing child must default to enabled.");
Check(freshInt.LifestreamFcHouse, "LifestreamFcHouse child must default to enabled.");
Check(!freshInt.EnablePlayerTrack, "PlayerTrack master must default to disabled.");
Check(freshInt.PlayerTrackFallbackNotes, "PlayerTrackFallbackNotes child must default to enabled.");
Check(freshInt.PlayerTrackNameHistory, "PlayerTrackNameHistory child must default to enabled.");
Check(!freshInt.EnableTomestone, "Tomestone must default to disabled.");
Check(!freshInt.EnableDiscordWebhookSync, "Discord Webhook sync must default to disabled.");
Check(!freshInt.UseDiscordWebhookSync, "UseDiscordWebhookSync must default to disabled.");

// Deserialize existing v2 JSON without Integrations field
dynamic missing = Deserialize("""{"Version":2,"ShowSelfAvatar":true}""");
Check(missing.ShowSelfAvatar, "Existing v2 fields must be preserved.");
Check(missing.Integrations.IsAtDefaults(), "Missing Integrations section must populate defaults.");
Check(
    !missing.Integrations.EnableDiscordWebhookSync,
    "Missing Integrations section must default EnableDiscordWebhookSync to false."
);

// Deserialize v2 JSON with null Integrations field
dynamic nullSection = Deserialize("""{"Version":2,"Integrations":null}""");
Check(nullSection.Integrations.IsAtDefaults(), "Null Integrations section must populate defaults.");
Check(
    !nullSection.Integrations.EnableDiscordWebhookSync,
    "Null Integrations section must default EnableDiscordWebhookSync to false."
);

// Deserialize partial Integrations object
dynamic partial = Deserialize(
    """{"Version":2,"Integrations":{"EnableLifestream":true,"LifestreamFcHouse":false,"EnableTomestone":true,"EnableDiscordWebhookSync":true}}"""
);
dynamic partialInt = partial.Integrations;
Check(partialInt.EnableLifestream, "Partial EnableLifestream must be preserved.");
Check(partialInt.LifestreamWorldTravel, "Omitted LifestreamWorldTravel must default to true.");
Check(partialInt.LifestreamFriendHousing, "Omitted LifestreamFriendHousing must default to true.");
Check(!partialInt.LifestreamFcHouse, "Partial LifestreamFcHouse must be preserved.");
Check(partialInt.EnableTomestone, "Partial EnableTomestone must be preserved.");
Check(partialInt.EnableDiscordWebhookSync, "Partial EnableDiscordWebhookSync must be preserved.");
Check(partialInt.UseDiscordWebhookSync, "UseDiscordWebhookSync must reflect enabled state.");
Check(partialInt.EnableLodestone, "Omitted EnableLodestone must default to true.");
Check(!partialInt.IsAtDefaults(), "Modified config must report IsAtDefaults() == false.");
partialInt.EnableDiscordWebhookSync = false;
Check(!partialInt.UseDiscordWebhookSync, "UseDiscordWebhookSync must reflect disabled state.");
partialInt.EnableDiscordWebhookSync = true;
Check(partialInt.UseDiscordWebhookSync, "UseDiscordWebhookSync must reflect re-enabled state.");

// Master/child combination and preservation across master toggle off/on
partialInt.EnableNativeContextMenu = true;
partialInt.NativeContextMenuFriendChat = false;
partialInt.NativeContextMenuStaticGroup = true;
Check(!partialInt.UseNativeFriendChat, "Disabled friend chat child must suppress UseNativeFriendChat.");
Check(partialInt.UseNativeStaticGroup, "Enabled static group child must enable UseNativeStaticGroup.");
partialInt.EnableNativeContextMenu = false;
Check(!partialInt.UseNativeFriendChat, "Disabled master must suppress UseNativeFriendChat.");
Check(!partialInt.UseNativeStaticGroup, "Disabled master must suppress UseNativeStaticGroup.");
Check(!partialInt.NativeContextMenuFriendChat, "Disabling master must preserve false friend chat child.");
Check(partialInt.NativeContextMenuStaticGroup, "Disabling master must preserve true static group child.");
partialInt.EnableNativeContextMenu = true;
Check(!partialInt.UseNativeFriendChat, "Re-enabling master must restore false friend chat child.");
Check(partialInt.UseNativeStaticGroup, "Re-enabling master must restore true static group child.");

partialInt.EnableLifestream = false;
Check(!partialInt.UseLifestreamWorldTravel, "Disabled Lifestream master must suppress UseLifestreamWorldTravel.");
Check(!partialInt.UseLifestreamFriendHousing, "Disabled Lifestream master must suppress UseLifestreamFriendHousing.");
Check(!partialInt.UseLifestreamFcHouse, "Disabled Lifestream master must suppress UseLifestreamFcHouse.");
partialInt.EnableLifestream = true;
Check(partialInt.UseLifestreamWorldTravel, "Re-enabling Lifestream must restore LifestreamWorldTravel.");
Check(partialInt.UseLifestreamFriendHousing, "Re-enabling Lifestream must restore LifestreamFriendHousing.");
Check(!partialInt.UseLifestreamFcHouse, "Re-enabling Lifestream must preserve disabled LifestreamFcHouse.");

partialInt.PlayerTrackFallbackNotes = false;
partialInt.EnablePlayerTrack = false;
Check(!partialInt.UsePlayerTrackFallbackNotes, "Disabled PlayerTrack master must suppress fallback notes.");
Check(!partialInt.UsePlayerTrackNameHistory, "Disabled PlayerTrack master must suppress name history.");
partialInt.EnablePlayerTrack = true;
Check(!partialInt.UsePlayerTrackFallbackNotes, "Re-enabling PlayerTrack must preserve disabled fallback notes.");
Check(partialInt.UsePlayerTrackNameHistory, "Re-enabling PlayerTrack must restore enabled name history.");

// ResetToDefaults restores every field
partialInt.EnableLodestone = false;
partialInt.EnableFFLogsViewer = true;
partialInt.ResetToDefaults();
Check(partialInt.IsAtDefaults(), "ResetToDefaults() must restore IsAtDefaults() == true.");
Check(
    partialInt.EnableNativeContextMenu
        && partialInt.NativeContextMenuFriendChat
        && partialInt.NativeContextMenuStaticGroup,
    "ResetToDefaults() must enable native context menu and children."
);
Check(
    partialInt.EnableLodestone && !partialInt.EnableTomestone && !partialInt.EnableDiscordWebhookSync,
    "ResetToDefaults() must enable Lodestone and disable Tomestone and Discord Webhook sync."
);
Check(
    !partialInt.EnableFFLogsViewer && !partialInt.EnableLifestream && !partialInt.EnablePlayerTrack,
    "ResetToDefaults() must disable third-party masters."
);
Check(
    partialInt.LifestreamWorldTravel && partialInt.LifestreamFriendHousing && partialInt.LifestreamFcHouse,
    "ResetToDefaults() must enable Lifestream children."
);
Check(
    partialInt.PlayerTrackFallbackNotes && partialInt.PlayerTrackNameHistory,
    "ResetToDefaults() must enable PlayerTrack children."
);

Console.WriteLine("Plugin integration config checks passed.");

// Tomestone URL construction checks
var serviceType = plugin.GetType("FFXIVMomoTalk.Integrations.PluginIntegrationService", throwOnError: true)!;
var buildTomestoneUrl = serviceType.GetMethod("BuildTomestoneUrl", BindingFlags.Static | BindingFlags.NonPublic)!;
string? TomestoneUrl(string? name, string? world) => (string?)buildTomestoneUrl.Invoke(null, [name, world]);

Check(
    TomestoneUrl("Jane Doe", "Gilgamesh") == "https://tomestone.gg/character-name/Gilgamesh/Jane%20Doe",
    "Tomestone URL must URL-encode spaces in character names."
);
Check(
    TomestoneUrl(" G'raha Tia ", " Adamantoise ") == "https://tomestone.gg/character-name/Adamantoise/G%27raha%20Tia",
    "Tomestone URL must trim and escape apostrophes and spaces."
);
Check(TomestoneUrl("", "Gilgamesh") is null, "Tomestone URL must return null when character name is missing.");
Check(TomestoneUrl("Jane Doe", "   ") is null, "Tomestone URL must return null when world is missing.");

// PlayerTrack name/world history filtering and deduplication checks
var buildHistoryIndex = serviceType.GetMethod("BuildNameHistoryIndex", BindingFlags.Static | BindingFlags.NonPublic)!;
var worldLookup = new Dictionary<uint, string>
{
    [1] = "Alpha",
    [2] = "Beta",
    [3] = "Gamma",
};
Func<uint, string> resolveWorld = id => worldLookup.GetValueOrDefault(id, string.Empty);

var rawHistories = new ((string Name, uint WorldId), (string Name, uint WorldId)[])[]
{
    (
        ("Current Name", 1u),
        [
            ("current name", 1u), // identical -> excluded
            ("Current Name", 0u), // identical name, unknown world -> excluded
            ("Current Name", 2u), // world transfer -> kept
            ("Old Name", 1u), // rename -> kept
            ("old name", 1u), // duplicate rename -> deduplicated
            ("   ", 3u), // blank name -> excluded
            ("Older Name", 3u), // rename + transfer -> kept
        ]
    ),
    (("No History", 1u), []),
    (("", 1u), [("Ignored", 2u)]),
};
var historyIndex = (IDictionary)buildHistoryIndex.Invoke(null, [rawHistories, resolveWorld])!;
Check(historyIndex.Count == 1, "History index must skip blank keys and empty filtered histories.");
var entries = ((IEnumerable)historyIndex[("current name", 1u)]!).Cast<object>().ToArray();
Check(entries.Length == 3, "History index must exclude identical current entries and deduplicate repeats.");
string EntryText(object entry) => (string)entry.GetType().GetProperty("DisplayText")!.GetValue(entry)!;
Check(EntryText(entries[0]) == "Current Name @ Beta", "World transfer with same name must be preserved.");
Check(EntryText(entries[1]) == "Old Name @ Alpha", "Previous name must resolve world name.");
Check(EntryText(entries[2]) == "Older Name @ Gamma", "Earlier rename+transfer must preserve order.");

// Same-home-world friend check
var isSameHomeWorldFriend = serviceType.GetMethod(
    "IsSameHomeWorldFriend",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var playerIdentityType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerIdentity", throwOnError: true)!;
object MakePlayer(ulong cid, string name, uint worldId, string world) =>
    Activator.CreateInstance(playerIdentityType, cid, name, worldId, world)!;
bool SameHome(uint localWorld, ulong localCid, object target, bool isFriend) =>
    (bool)isSameHomeWorldFriend.Invoke(null, [localWorld, localCid, target, isFriend])!;

var localFriend = MakePlayer(20UL, "Alice Friend", 10u, "Alpha");
var crossWorldFriend = MakePlayer(21UL, "Bob Friend", 11u, "Beta");
var noWorldFriend = MakePlayer(22UL, "No World", 0u, "");
var selfPlayer = MakePlayer(1UL, "Local Self", 10u, "Alpha");

Check(SameHome(10u, 1UL, localFriend, true), "Same home world friend must be eligible for friend housing.");
Check(!SameHome(10u, 1UL, crossWorldFriend, true), "Cross-world friend must not be eligible for friend housing.");
Check(!SameHome(10u, 1UL, localFriend, false), "Non-friend on same home world must not be eligible.");
Check(!SameHome(10u, 1UL, selfPlayer, true), "Local player self must not be eligible for friend housing.");
Check(!SameHome(10u, 1UL, noWorldFriend, true), "Friend without valid home world ID must not be eligible.");

// Active party conversation check (FFLogsViewer party view gating)
var isActiveParty = serviceType.GetMethod("IsActivePartyConversation", BindingFlags.Static | BindingFlags.NonPublic)!;
var convKeyType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationKey", throwOnError: true)!;
var convKindType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationKind", throwOnError: true)!;
var convDescType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationDescriptor", throwOnError: true)!;
var snapshotType = plugin.GetType("FFXIVMomoTalk.Chat.SocialSnapshot", throwOnError: true)!;
var sessionType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerSession", throwOnError: true)!;
var activePartyType = plugin.GetType("FFXIVMomoTalk.Chat.ActiveParty", throwOnError: true)!;
var staticGroupType = plugin.GetType("FFXIVMomoTalk.Chat.StaticGroup", throwOnError: true)!;

var p1 = MakePlayer(1UL, "Player One", 10u, "Alpha");
var p2 = MakePlayer(2UL, "Player Two", 10u, "Alpha");
var p3 = MakePlayer(3UL, "Player Three", 10u, "Alpha");
var sess = Activator.CreateInstance(sessionType, 1UL, p1)!;
ulong[] ids12 = [1UL, 2UL];
ulong[] ids13 = [1UL, 3UL];
var rosterKey12 = (string)convKeyType.GetMethod("BuildStaticRosterKey")!.Invoke(null, [ids12])!;
var rosterKey13 = (string)convKeyType.GetMethod("BuildStaticRosterKey")!.Invoke(null, [ids13])!;
var typedPartyMembers = Array.CreateInstance(playerIdentityType, 2);
typedPartyMembers.SetValue(p1, 0);
typedPartyMembers.SetValue(p2, 1);
var party12 = Activator.CreateInstance(activePartyType, rosterKey12, typedPartyMembers)!;

var tempPartyKey = convKeyType.GetMethod("TempParty")!.Invoke(null, null)!;
var tempPartyDesc = Activator.CreateInstance(convDescType, tempPartyKey, "Party", 0u, "")!;
var endedTempPartyDesc = tempPartyDesc.GetType().GetMethod("<Clone>$")!.Invoke(tempPartyDesc, null)!;
endedTempPartyDesc.GetType().GetProperty("EndedAt")!.SetValue(endedTempPartyDesc, 123456L);
var tempAllianceKey = convKeyType.GetMethod("TempAlliance")!.Invoke(null, null)!;
var tempAllianceDesc = Activator.CreateInstance(convDescType, tempAllianceKey, "Alliance", 0u, "")!;
var static12 = Activator.CreateInstance(staticGroupType, rosterKey12, "Raid A", 100L, typedPartyMembers)!;
var static12Key = staticGroupType.GetProperty("Key")!.GetValue(static12)!;
var static12Desc = Activator.CreateInstance(convDescType, static12Key, "Raid A", 0u, "")!;
var static13Members = Array.CreateInstance(playerIdentityType, 2);
static13Members.SetValue(p1, 0);
static13Members.SetValue(p3, 1);
var static13 = Activator.CreateInstance(staticGroupType, rosterKey13, "Raid B", 100L, static13Members)!;
var static13Key = staticGroupType.GetProperty("Key")!.GetValue(static13)!;
var static13Desc = Activator.CreateInstance(convDescType, static13Key, "Raid B", 0u, "")!;

var emptySnap = snapshotType.GetMethod("Empty")!.Invoke(null, [sess])!;
var emptyStaticsDict = Activator.CreateInstance(
    typeof(Dictionary<,>).MakeGenericType(typeof(string), staticGroupType)
)!;
var matchedStaticsDict = Activator.CreateInstance(
    typeof(Dictionary<,>).MakeGenericType(typeof(string), staticGroupType)
)!;
matchedStaticsDict.GetType().GetMethod("Add")!.Invoke(matchedStaticsDict, [rosterKey12, static12]);
matchedStaticsDict.GetType().GetMethod("Add")!.Invoke(matchedStaticsDict, [rosterKey13, static13]);

object CloneSnap(object? party, object? statics, object? tempParty)
{
    var clone = emptySnap.GetType().GetMethod("<Clone>$")!.Invoke(emptySnap, null)!;
    clone.GetType().GetProperty("Party")!.SetValue(clone, party);
    clone.GetType().GetProperty("Statics")!.SetValue(clone, statics);
    clone.GetType().GetProperty("TempParty")!.SetValue(clone, tempParty);
    return clone;
}

bool ActiveParty(object snap, object conv) => (bool)isActiveParty.Invoke(null, [snap, conv])!;

var tempPartySnap = CloneSnap(party12, emptyStaticsDict, tempPartyDesc);
var matchedStaticSnap = CloneSnap(party12, matchedStaticsDict, null);
Check(ActiveParty(tempPartySnap, tempPartyDesc), "Ongoing temp party must show party FFLogs.");
Check(!ActiveParty(tempPartySnap, endedTempPartyDesc), "Ended temp party must not show party FFLogs.");
Check(!ActiveParty(tempPartySnap, tempAllianceDesc), "Temp alliance must not show party FFLogs.");
Check(ActiveParty(matchedStaticSnap, static12Desc), "Fully matched static must show party FFLogs.");
Check(!ActiveParty(matchedStaticSnap, static13Desc), "Unmatched static must not show party FFLogs.");

Console.WriteLine("Plugin integration service helper checks passed.");

const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
void Set(object target, string field, object? value) =>
    target.GetType().GetField(field, Instance)!.SetValue(target, value);
var parameters = serviceType.GetConstructors().Single().GetParameters();
object Mock(int index, Func<MethodInfo, object?[], object?> invoke) =>
    IntegrationProxy.Create(parameters[index].ParameterType, invoke);
var pluginList = parameters[0].ParameterType.GetProperty("InstalledPlugins")!.PropertyType;
var worldType = parameters[2].ParameterType.GetProperty("CurrentWorld")!.PropertyType;
var pluginEntry = pluginList.GenericTypeArguments.Single();
string[] names = ["FFLogsViewer", "Lifestream", "PlayerTrack"];
var installed = Array.CreateInstance(pluginEntry, names.Length);
var loaded = true;
foreach (var name in names)
{
    installed.SetValue(
        IntegrationProxy.Create(pluginEntry, (method, _) => method.Name == "get_IsLoaded" ? loaded : name),
        Array.IndexOf(names, name)
    );
}
var currentWorld = Activator.CreateInstance(worldType, null, 12u, null)!;
var playerState = Mock(2, (method, _) => method.Name == "get_IsLoaded" ? true : currentWorld);
var directory = RuntimeHelpers.GetUninitializedObject(parameters[3].ParameterType);
var worlds = new Dictionary<uint, string> { [10] = "Alpha", [11] = "Beta" };
Set(directory, "worldNamesById", worlds);
Set(directory, "publicWorldNamesById", worlds);
Set(directory, "current", matchedStaticSnap);

var busyThrows = true;
var crossDc = false;
var noteQueries = new List<(string Name, uint WorldId)>();
Func<string, uint, string?>? noteHandler = null;
var sent = new List<string>();
var api = Mock(0, (method, args) =>
{
    if (method.Name == "get_InstalledPlugins")
        return installed;
    var channel = (string)args[0]!;
    return IntegrationProxy.Create(method.ReturnType, (_, values) =>
    {
        switch (channel)
        {
            case "Lifestream.IsBusy":
                return busyThrows ? throw new InvalidOperationException() : false;
            case "Lifestream.CanVisitSameDC":
                return !crossDc && (string)values[0]! == "Alpha";
            case "Lifestream.CanVisitCrossDC":
                return true;
            case "Lifestream.HasFreeCompanyHouse":
                return true;
            case "PlayerTrack.GetPlayerNotes":
            {
                var qName = (string)values[0]!;
                var qWorld = (uint)values[1]!;
                noteQueries.Add((qName, qWorld));
                return noteHandler is not null ? noteHandler(qName, qWorld) : string.Empty;
            }
            default:
                sent.Add(channel == "Lifestream.ChangeWorldById" ? $"world {values[0]}" : channel);
                return true;
        }
    });
});
var warnings = new List<string>();
var log = Mock(6, (method, args) =>
{
    if (method.Name == "Warning")
        warnings.Add((string)args[0]!);
    return null;
});
var commands = Mock(1, (_, args) =>
{
    sent.Add((string)args[0]!);
    return false;
});
freshInt.EnableLifestream = freshInt.EnableFFLogsViewer = freshInt.EnablePlayerTrack = true;
var root = Directory.CreateTempSubdirectory("momotalk-note-import-");
try
{
    await using var cacheStore = (IAsyncDisposable)
        Activator.CreateInstance(plugin.GetType("FFXIVMomoTalk.Chat.CacheStore")!, root.FullName, null)!;
    var service = Activator.CreateInstance(
        serviceType,
        api,
        commands,
        playerState,
        directory,
        cacheStore,
        (object)fresh,
        log
    )!;
    object? Call(string name, params object[] args) => serviceType.GetMethod(name)!.Invoke(service, args);
    var house = Enum.Parse(plugin.GetType("FFXIVMomoTalk.Integrations.FriendHousingTarget")!, "PrivateHouse");
    Check(!(bool)Call("TryTravelToFriendHouse", localFriend, house)!, "Unknown busy state must block housing travel.");
    Check(!(bool)Call("TryTeleportToFreeCompanyHouse")!, "Unknown busy state must block FC travel.");
    string Travel(object player, bool confirmed = false) => Call("RequestWorldTravel", player, confirmed)!.ToString()!;
    Check(Travel(localFriend) == "Unavailable" && sent.Count == 0, "Unknown busy state must block world travel.");
    busyThrows = false;
    Check(
        (bool)Call("TryTravelToFriendHouse", localFriend, house)! && sent.Count == 1,
        "Housing travel should recover once idle."
    );
    sent.Clear();
    Check(
        Call("GetWorldTravelKind", localFriend)!.ToString() == "SameDataCenter",
        "Initial target should be reachable directly."
    );
    var moved = MakePlayer(20UL, "Alice Friend", 11u, "Beta");
    Check(Travel(moved) == "ConfirmationRequired" && sent.Count == 0, "A changed destination needs confirmation.");
    crossDc = true;
    Check(Travel(localFriend) == "ConfirmationRequired" && sent.Count == 0, "A changed route needs confirmation.");
    Check(
        Travel(moved, true) == "Requested" && sent.SequenceEqual(["world 11"]),
        "Only the confirmed world should be requested."
    );
    crossDc = false;
    Check(Travel(localFriend) == "Requested" && sent.Last() == "world 10", "Same-DC travel should remain direct.");

    sent.Clear();
    warnings.Clear();
    Set(directory, "current", emptySnap);
    Call("TryOpenFFLogsParty", static12Desc, rosterKey12);
    Check(sent.Count == 0, "A stale party menu must not run /fflogs party.");
    Set(directory, "current", tempPartySnap);
    Call("TryOpenFFLogsParty", tempPartyDesc, rosterKey13);
    Check(sent.Count == 0, "A temporary party can change roster without changing the conversation key.");
    Call("TryOpenFFLogsParty", tempPartyDesc, rosterKey12);
    Check(sent.SequenceEqual(["/fflogs party"]) && warnings.Count == 1, "Rejected commands must be logged.");
    loaded = false;
    Call("TryOpenFFLogsParty", tempPartyDesc, rosterKey12);
    Check(sent.Count == 1, "A plugin unloaded after menu open must not receive commands.");
    loaded = true;
    Call("RefreshPluginAvailability", true);

    // Ensure old render-path GetOrQueryPlayerTrackNote was removed.
    Check(
        serviceType.GetMethod("GetOrQueryPlayerTrackNote", Instance) is null,
        "GetOrQueryPlayerTrackNote render-path query must be removed."
    );

    // --- Task 1.4: PlayerTrackNoteSync auto-sync, lifecycle, race safety & persistence ---
    var syncType = plugin.GetType("FFXIVMomoTalk.Integrations.PlayerTrackNoteSync", throwOnError: true)!;
    var friendsDictType = typeof(Dictionary<,>).MakeGenericType(typeof(ulong), playerIdentityType);
    IDictionary MakeFriends(params object[] list)
    {
        var d = (IDictionary)Activator.CreateInstance(friendsDictType)!;
        foreach (var f in list)
            d[(ulong)playerIdentityType.GetProperty("ContentId")!.GetValue(f)!] = f;
        return d;
    }

    var syncDbReads = new List<(ulong Owner, TaskCompletionSource<Dictionary<ulong, string>> Tcs)>();
    var unavailable = false;
    Task writeResult = Task.CompletedTask;
    var syncDbSaves = new List<(ulong Owner, KeyValuePair<ulong, string?>[] Updates)>();
    var syncIpcCalls = new List<(string Name, uint WorldId)>();
    Func<string, uint, string?> syncIpcHandler = (_, _) => null;
    var resolveWorldCalls = 0;
    Func<object, uint> syncResolveWorld = f =>
    {
        resolveWorldCalls++;
        return (uint)playerIdentityType.GetProperty("WorldId")!.GetValue(f)!;
    };
    var syncWarnings = new List<string>();
    object syncObj = null!;
    syncObj = Activator.CreateInstance(
        syncType,
        (Func<string, uint, string?>)(
            (n, w) =>
            {
                syncIpcCalls.Add((n, w));
                return syncIpcHandler(n, w);
            }
        ),
        syncResolveWorld,
        (Func<ulong, Task<Dictionary<ulong, string>>>)(
            owner =>
            {
                var tcs = new TaskCompletionSource<Dictionary<ulong, string>>();
                syncDbReads.Add((owner, tcs));
                return tcs.Task;
            }
        ),
        (Func<ulong, IReadOnlyList<KeyValuePair<ulong, string?>>, Task>)(
            (owner, updates) =>
            {
                syncDbSaves.Add((owner, updates.ToArray()));
                return writeResult;
            }
        ),
        (Func<ulong, bool>)(_ => unavailable),
        (Action<string>)(_ => { }),
        (Action<string>)(m => syncWarnings.Add(m)),
        (Action<Exception, string>)((_, _) => { }),
        2 // maxAutoQueriesPerFrame = 2
    )!;
    object? SyncCall(string m, params object?[] args) => syncType.GetMethod(m)!.Invoke(syncObj, args);
    string? SyncCached(ulong cid) => (string?)SyncCall("GetCachedNote", cid);

    var f1 = MakePlayer(101UL, "Alice", 10u, "Alpha");
    var f2 = MakePlayer(102UL, "Bob", 10u, "Alpha");
    var f3 = MakePlayer(103UL, "Cara", 11u, "Beta");
    var f4 = MakePlayer(104UL, "Incomplete", 0u, "");
    var f1Renamed = MakePlayer(101UL, "Alice New", 11u, "Beta");

    // Disabled / unloaded => inactive
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), false);
    Check(syncIpcCalls.Count == 0 && syncDbReads.Count == 0, "Inactive sync must not read DB or query IPC.");

    // Delayed load with Friends == null starts DB read without queuing IPC yet
    SyncCall("Update", sess, null, true);
    Check(syncDbReads.Count == 1 && syncIpcCalls.Count == 0, "Friends == null must load DB without querying IPC.");
    syncDbReads[0].Tcs.SetResult(new Dictionary<ulong, string> { [101UL] = "cached-alice", [102UL] = "cached-bob" });
    SyncCall("Update", sess, null, true);
    Check(
        SyncCached(101UL) == "cached-alice" && SyncCached(102UL) == "cached-bob",
        "Initial cache read must populate friend notes before list finishes refreshing."
    );

    // Friends list arrives => frames limit auto queries to 2/frame, skipping incomplete f4
    syncIpcHandler = (n, _) =>
        n switch
        {
            "Alice" => "live-alice",
            "Bob" => throw new InvalidOperationException("secret-error-note"),
            "Cara" => "live-cara",
            _ => null,
        };
    SyncCall("Update", sess, MakeFriends(f1, f2, f3, f4), true);
    Check(syncIpcCalls.Count == 2, "Auto sync must cap queries per frame.");
    Check(SyncCached(101UL) == "live-alice", "Fresh IPC note must update memory.");
    Check(SyncCached(102UL) == "cached-bob", "IPC exception must retain last successful cached note.");
    Check(
        syncWarnings.Count == 1 && !syncWarnings[0].Contains("secret-error-note", StringComparison.Ordinal),
        "IPC warning must never log note text."
    );
    SyncCall("Update", sess, MakeFriends(f1, f2, f3, f4), true);
    Check(syncIpcCalls.Count == 3 && SyncCached(103UL) == "live-cara", "Second frame must finish remaining friend.");
    SyncCall("Update", sess, MakeFriends(f1, f2, f3, f4), true);
    Check(syncIpcCalls.Count == 3, "Idle frames with unchanged friends must not re-query.");

    // Temporary Friends == null does not clear cache
    SyncCall("Update", sess, null, true);
    Check(SyncCached(101UL) == "live-alice", "Friends == null must not clear cached notes.");

    // Rename/transfer re-queries only changed friend; incomplete friend waits until world resolved
    var f4Complete = MakePlayer(104UL, "Incomplete", 10u, "Alpha");
    var f5 = MakePlayer(105UL, "NewFriend", 10u, "Alpha");
    syncIpcHandler = (n, _) => n == "Alice New" ? "   " : $"note-{n}";
    SyncCall("Update", sess, MakeFriends(f1Renamed, f2, f3, f4Complete, f5), true);
    Check(syncIpcCalls.Count == 5, "Only renamed/new/completed friends should be queued.");
    SyncCall("Update", sess, MakeFriends(f1Renamed, f2, f3, f4Complete, f5), true);
    Check(syncIpcCalls.Count == 6, "Remaining newly-completed friend should sync next frame.");
    Check(SyncCached(101UL) is null, "Blank IPC return must delete friend's external note.");
    Check(
        syncDbSaves.SelectMany(s => s.Updates).Any(u => u.Key == 101UL && u.Value is null),
        "Blank IPC return during batch must schedule deletion."
    );

    // Removed friend stops displaying
    SyncCall("Update", sess, MakeFriends(f2, f3, f4Complete, f5), true);
    Check(SyncCached(103UL) == "live-cara" && SyncCached(105UL) == "note-NewFriend", "Remaining friends stay cached.");
    SyncCall("Update", sess, MakeFriends(f2, f4Complete, f5), true);
    Check(SyncCached(103UL) is null, "Removed friend must stop displaying external note.");

    // Delayed initial cache read completing AFTER live IPC update/delete must NOT overwrite/resurrect
    SyncCall("Deactivate");
    syncIpcCalls.Clear();
    syncDbReads.Clear();
    syncDbSaves.Clear();
    syncIpcHandler = (n, _) => n == "Alice" ? "fresh-alice" : "";
    SyncCall("Update", sess, MakeFriends(f1, f2), true);
    Check(syncDbReads.Count == 1, "Re-activation must initiate a new cache read.");
    Check(SyncCached(101UL) == "fresh-alice" && SyncCached(102UL) is null, "Live IPC ran before delayed DB read.");
    Check(
        syncDbSaves.SelectMany(s => s.Updates).Any(u => u.Key == 102UL && u.Value is null),
        "Blank IPC return in a multi-item frame batch must schedule deletion."
    );
    // Single blank result on its own frame persists null deletion via batch writer
    syncIpcHandler = (_, _) => "";
    SyncCall("RequestRefresh", f2);
    SyncCall("Update", sess, MakeFriends(f1, f2), true);
    Check(
        syncDbSaves[^1].Owner == 1UL
            && syncDbSaves[^1].Updates.Length == 1
            && syncDbSaves[^1].Updates[0].Key == 102UL
            && syncDbSaves[^1].Updates[0].Value is null,
        "Single blank result must persist null deletion via batch writer."
    );
    syncDbReads[0].Tcs.SetResult(new Dictionary<ulong, string> { [101UL] = "stale-alice", [102UL] = "stale-bob" });
    SyncCall("Update", sess, MakeFriends(f1, f2), true);
    Check(
        SyncCached(101UL) == "fresh-alice" && SyncCached(102UL) is null,
        "Late initial DB read must not overwrite live update or resurrect deleted note."
    );

    // Character switch discards stale cache read and isolates memory & DB owner
    var sess2 = Activator.CreateInstance(sessionType, 2UL, MakePlayer(2UL, "Alt", 10u, "Alpha"))!;
    SyncCall("Update", sess2, MakeFriends(f2), true);
    Check(SyncCached(101UL) is null && SyncCached(102UL) is null, "Switching character must clear memory view.");
    var staleRead = syncDbReads[^1].Tcs;
    SyncCall("Update", sess, MakeFriends(f1), true);
    staleRead.SetResult(new Dictionary<ulong, string> { [102UL] = "wrong-char-bob" });
    SyncCall("Update", sess, MakeFriends(f1), true);
    Check(SyncCached(102UL) is null, "Late DB read from previous character must be discarded.");

    // Priority click refresh: cancels unstarted auto query and re-queries even if cached/blank/repeated
    syncIpcCalls.Clear();
    SyncCall("Deactivate");
    syncIpcHandler = (n, _) => $"first-{n}";
    // Queue f1, f2, f3 -> auto limit 2 handles f1 & f2, leaving f3 unstarted in auto queue
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    Check(syncIpcCalls.Count == 2, "First frame queries 2 auto items.");
    syncIpcHandler = (n, _) => $"click-{n}";
    SyncCall("RequestRefresh", f3);
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    Check(
        syncIpcCalls.Count == 3 && syncIpcCalls[^1].Name == "Cara" && SyncCached(103UL) == "click-Cara",
        "Priority click must consume f3 once and cancel its unstarted auto-queue entry."
    );
    // Repeated click on already-cached f1 (even if identical or blank) still queries once each time
    syncIpcCalls.Clear();
    SyncCall("RequestRefresh", f1);
    SyncCall("RequestRefresh", f1); // multiple nav methods within one click coalesce to 1 query
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    Check(
        syncIpcCalls.Count == 1 && syncIpcCalls[0].Name == "Alice",
        "Same-tick duplicate refresh must coalesce to 1."
    );
    SyncCall("RequestRefresh", f1);
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    Check(syncIpcCalls.Count == 2 && syncIpcCalls[1].Name == "Alice", "Repeat click after consume must re-query.");

    // Same-value refresh must retry a failed write, including a failed deletion.
    syncDbSaves.Clear();
    void RefreshAlice()
    {
        SyncCall("RequestRefresh", f1);
        SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    }
    syncIpcHandler = (_, _) => "dirty";
    writeResult = Task.FromException(new IOException("write failure"));
    RefreshAlice();
    writeResult = Task.CompletedTask;
    RefreshAlice();
    Check(syncDbSaves.Count == 2 && syncDbSaves[^1].Updates.Single().Value == "dirty", "Retry unchanged note.");
    unavailable = true;
    syncIpcHandler = (_, _) => "while offline";
    RefreshAlice();
    Check(syncDbSaves.Count == 2, "Skip writes while unavailable.");
    unavailable = false;
    var delayedWrite = new TaskCompletionSource();
    writeResult = delayedWrite.Task;
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    Check(syncDbSaves.Count == 3 && syncDbSaves[^1].Updates.Single().Value == "while offline", "Flush after recovery.");
    syncIpcHandler = (_, _) => null;
    RefreshAlice();
    delayedWrite.SetResult();
    writeResult = Task.FromException(new IOException("delete failure"));
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    Check(
        syncDbSaves.Count == 4
            && syncDbSaves[^1].Updates.Single().Key == 101UL
            && syncDbSaves[^1].Updates.Single().Value is null,
        "Older write completion must not discard a newer deletion."
    );
    writeResult = Task.CompletedTask;
    RefreshAlice();
    Check(
        syncDbSaves.Count == 5
            && syncDbSaves[^1].Owner == 1UL
            && syncDbSaves[^1].Updates.Single().Key == 101UL
            && syncDbSaves[^1].Updates.Single().Value is null,
        "Retry failed deletion for original owner."
    );

    // Toggling off inside IPC callback must discard late result
    syncDbSaves.Clear();
    syncIpcHandler = (_, _) =>
    {
        SyncCall("Deactivate");
        return "should-be-discarded";
    };
    SyncCall("RequestRefresh", f2);
    SyncCall("Update", sess, MakeFriends(f1, f2, f3), true);
    Check(
        SyncCached(102UL) is null && syncDbSaves.Count == 0,
        "Result returned after deactivation during IPC must be discarded."
    );

    // Removing a friend clears resolvedInEpoch and dirtyNotes; IpcNotReadyError backs off without immediate retry.
    SyncCall("Deactivate");
    syncIpcCalls.Clear();
    syncDbSaves.Clear();
    unavailable = true;
    syncIpcHandler = (_, _) => "pending-dirty";
    SyncCall("Update", sess, MakeFriends(f1), true);
    SyncCall("Update", sess, MakeFriends(), true); // remove f1 before dirty flush
    unavailable = false;
    SyncCall("Update", sess, MakeFriends(), true);
    Check(syncDbSaves.Count == 0, "Removing a friend must drop pending dirty note writes.");
    var resolvedField = syncType.GetField("resolvedInEpoch", Instance)!;
    Check(
        !((HashSet<ulong>)resolvedField.GetValue(syncObj)!).Contains(101UL),
        "Removing a friend must clear resolvedInEpoch."
    );

    var ipcNotReadyType = parameters[0]
        .ParameterType.Assembly.GetType("Dalamud.Plugin.Ipc.Exceptions.IpcNotReadyError", throwOnError: true)!;
    var ipcNotReadyEx = (Exception)Activator.CreateInstance(ipcNotReadyType, ["not ready"])!;
    SyncCall("Deactivate");
    syncIpcCalls.Clear();
    syncIpcHandler = (_, _) => throw ipcNotReadyEx;
    SyncCall("Update", sess, MakeFriends(f1), true);
    Check(syncIpcCalls.Count == 1, "Initial IpcNotReadyError attempt should run once.");
    SyncCall("Update", sess, MakeFriends(f1), true);
    Check(syncIpcCalls.Count == 1, "IpcNotReadyError must back off and not retry on the immediately following frame.");
    var retryIdsField = syncType.GetField("ipcNotReadyRetryIds", Instance)!;
    Check(
        ((HashSet<ulong>)retryIdsField.GetValue(syncObj)!).Contains(101UL),
        "IpcNotReadyError must schedule the friend for deferred retry."
    );

    // Dropping an in-flight faulted cache read via Deactivate must observe the fault safely.
    var faultedReadTcs = new TaskCompletionSource<Dictionary<ulong, string>>();
    syncDbReads.Clear();
    var faultedSync = Activator.CreateInstance(
        syncType,
        (Func<string, uint, string?>)((_, _) => null),
        syncResolveWorld,
        (Func<ulong, Task<Dictionary<ulong, string>>>)(_ => faultedReadTcs.Task),
        (Func<ulong, IReadOnlyList<KeyValuePair<ulong, string?>>, Task>)((_, _) => Task.CompletedTask),
        (Func<ulong, bool>)(_ => false),
        (Action<string>)(_ => { }),
        (Action<string>)(_ => { }),
        (Action<Exception, string>)((_, _) => { }),
        2
    )!;
    syncType.GetMethod("Update")!.Invoke(faultedSync, [sess, null, true]);
    syncType.GetMethod("Deactivate")!.Invoke(faultedSync, null);
    faultedReadTcs.SetException(new IOException("dropped cache read"));
    Check(
        faultedReadTcs.Task.IsFaulted && !((bool)syncType.GetProperty("HasCacheReadFailed")!.GetValue(faultedSync)!),
        "Dropping an in-flight faulted cache read must not leak into deactivated state."
    );

    // Same friends dictionary reference short-circuits ReconcileFriends, and NotesRevision increments on change
    SyncCall("Deactivate");
    syncIpcCalls.Clear();
    var revBefore = (long)syncType.GetProperty("NotesRevision")!.GetValue(syncObj)!;
    var sharedFriends = MakeFriends(f1, f2);
    syncIpcHandler = (n, _) => n == "Alice" ? "rev-note" : null;
    SyncCall("Update", sess, sharedFriends, true);
    var revAfterSync = (long)syncType.GetProperty("NotesRevision")!.GetValue(syncObj)!;
    Check(revAfterSync > revBefore, "NotesRevision must increment when cached note is added.");
    var callsAfterFirst = resolveWorldCalls;
    SyncCall("Update", sess, sharedFriends, true);
    SyncCall("Update", sess, sharedFriends, true);
    Check(
        resolveWorldCalls == callsAfterFirst,
        "Repeated Update with same friends dictionary reference must short-circuit ReconcileFriends."
    );

    // End-to-end PluginIntegrationService test: real CacheStore persistence + sub-toggle independence + window entry points
    loaded = true;
    freshInt.EnablePlayerTrack = true;
    freshInt.PlayerTrackFallbackNotes = true;
    freshInt.PlayerTrackNameHistory = true;
    Call("RefreshPluginAvailability", true);
    noteQueries.Clear();
    noteHandler = (n, _) => n == "Alice Friend" ? "pilot\nline 2" : "";
    var friendsSnap = emptySnap.GetType().GetMethod("<Clone>$")!.Invoke(emptySnap, null)!;
    friendsSnap.GetType().GetProperty("Friends")!.SetValue(friendsSnap, MakeFriends(localFriend));
    Set(directory, "current", friendsSnap);
    Call("UpdatePlayerTrackNotes", friendsSnap);
    Check(
        noteQueries.Count == 1 && (string?)Call("GetCachedPlayerTrackNote", 20UL) == "pilot\nline 2",
        "PluginIntegrationService must auto-sync friend notes into memory."
    );
    // Toggling PlayerTrackNameHistory off must NOT clear PlayerTrack friend notes
    freshInt.PlayerTrackNameHistory = false;
    Call("RefreshPluginAvailability", true);
    Check(
        (string?)Call("GetCachedPlayerTrackNote", 20UL) == "pilot\nline 2",
        "Disabling PlayerTrackNameHistory must not clear PlayerTrack friend notes."
    );
    // Toggling PlayerTrackFallbackNotes off clears notes immediately
    freshInt.PlayerTrackFallbackNotes = false;
    Call("RefreshPluginAvailability", true);
    Check(
        Call("GetCachedPlayerTrackNote", 20UL) is null,
        "Disabling PlayerTrackFallbackNotes must clear active friend note view."
    );
    // Re-enable and wait for CacheStore write, then verify ResetToDefaults clears view
    freshInt.PlayerTrackFallbackNotes = true;
    Call("RefreshPluginAvailability", true);
    Call("UpdatePlayerTrackNotes", friendsSnap);
    Check((string?)Call("GetCachedPlayerTrackNote", 20UL) == "pilot\nline 2", "Re-enable must reload/resync notes.");

    // --- Tasks 1.5, 4.2, 4.3: Window click refresh, dual-source priority, multiline notes & AI isolation ---
    await using var store = (IAsyncDisposable)
        Activator.CreateInstance(plugin.GetType("FFXIVMomoTalk.Chat.NotesStore")!, root.FullName)!;
    await using var msgStore = (IAsyncDisposable)
        Activator.CreateInstance(plugin.GetType("FFXIVMomoTalk.Chat.MessageStore")!, root.FullName, null)!;
    Type WindowType(string name) => plugin.GetType($"FFXIVMomoTalk.Windows.{name}")!;
    var window = RuntimeHelpers.GetUninitializedObject(WindowType("MomoTalkWindow"));
    var state = Activator.CreateInstance(WindowType("WindowSessionState"), sess, 0L)!;
    var transProxy = IntegrationProxy.Create(
        plugin.GetType("FFXIVMomoTalk.Chat.IChatTranslationService", throwOnError: true)!,
        (m, _) => m.ReturnType == typeof(long) ? 0L : null
    );
    Set(window, "sessionState", state);
    Set(window, "notesStore", store);
    Set(window, "messages", msgStore);
    Set(window, "cache", cacheStore);
    Set(window, "directory", directory);
    Set(window, "integrations", service);
    Set(window, "chatTranslation", transProxy);
    Set(window, "completionPopup", Activator.CreateInstance(WindowType("ChatCompletionPopupState"))!);
    Set(window, "config", fresh);
    Set(window, "log", log);
    var hiddenSync = state.GetType().GetProperty("HiddenSync")!.GetValue(state)!;
    Set(hiddenSync, "loaded", true);
    Set(hiddenSync, "revision", 0L);
    object? WindowCall(string name, params object[] args) =>
        window.GetType().GetMethod(name, Instance)!.Invoke(window, args);
    var key = convKeyType.GetMethod("Tell")!.Invoke(null, [20UL])!;
    var groupKey = convKeyType.GetMethod("FreeCompany")!.Invoke(null, [99UL])!;
    var edits = (IDictionary)state.GetType().GetProperty("NoteEdits")!.GetValue(state)!;
    var notesDict = (IDictionary)state.GetType().GetProperty("Notes")!.GetValue(state)!;
    var sync = state.GetType().GetProperty("NotesSync")!.GetValue(state)!;
    Set(sync, "loaded", true);
    var noteType = WindowType("NoteEdit");

    // Hover/list/display note must NEVER trigger IPC
    noteQueries.Clear();
    Check(
        (string?)WindowCall("GetFriendDisplayNote", 20UL) == "pilot\nline 2" && noteQueries.Count == 0,
        "Search and list must use cached fallback only."
    );

    // Explicit window navigation triggers exactly one refresh per click (even when navigating OpenConversation -> SelectConversation)
    WindowCall("SelectInspectedFriend", localFriend, false);
    Call("UpdatePlayerTrackNotes", friendsSnap);
    Check(noteQueries.Count == 1, "SelectInspectedFriend must trigger one refresh.");
    WindowCall("SelectInspectedFriend", localFriend, false);
    Call("UpdatePlayerTrackNotes", friendsSnap);
    Check(noteQueries.Count == 2, "Repeated click on same inspected friend must refresh again.");
    var dmDesc = convDescType.GetMethod("FromFriend")!.Invoke(null, [localFriend])!;
    WindowCall("OpenConversation", dmDesc);
    Call("UpdatePlayerTrackNotes", friendsSnap);
    Check(noteQueries.Count == 3, "OpenConversation -> SelectConversation must refresh exactly once.");
    WindowCall("SelectConversation", dmDesc);
    Call("UpdatePlayerTrackNotes", friendsSnap);
    Check(noteQueries.Count == 4, "Re-clicking already selected DM must refresh again.");

    // Untouched external prefill on blur must NOT save; local note must not enter AI automatically
    var text = "First line\r\n\r\n" + new string('中', 40) + "\rThird [U+1F600]😀";
    var expectedLf = "First line\n\n" + new string('中', 40) + "\nThird [U+1F600]😀";
    object BeginEdit(object targetKey, string? saved, string? fallback)
    {
        var edit = Activator.CreateInstance(noteType, saved, fallback)!;
        var input = (string)noteType.GetField("Input")!.GetValue(edit)!;
        Check(
            !input.Any(char.IsSurrogate) && !input.Contains('\r'),
            "NoteEdit input must escape supplementary chars and normalize CRLF/CR to LF."
        );
        edits[targetKey] = edit;
        Set(state, "EditingNoteFor", targetKey);
        Check(
            (int)noteType.GetProperty("InputCapacity")!.GetValue(edit)! >= Encoding.UTF8.GetByteCount(input),
            "UTF-8 note must fit on import and reopen."
        );
        return edit;
    }

    var firstEdit = Activator.CreateInstance(noteType, "", null)!;
    var nextEdit = Activator.CreateInstance(noteType, "", null)!;
    foreach (var member in new[] { "Editor", "InputId" })
    {
        var property = noteType.GetProperty(member)!;
        Check(
            !Equals(property.GetValue(firstEdit), property.GetValue(nextEdit)),
            "Empty drafts must not share " + member
        );
    }
    var pasted = "😀[U+1F600]\r\n" + new string('a', 5000);
    var encoded = (string)noteType.GetMethod("EncodeInput")!.Invoke(nextEdit, [pasted])!;
    noteType.GetField("Input")!.SetValue(nextEdit, encoded);
    Check(
        !encoded.Any(char.IsSurrogate)
            && (int)noteType.GetProperty("InputCapacity")!.GetValue(nextEdit)! >= Encoding.UTF8.GetByteCount(encoded)
            && (string?)noteType.GetMethod("GetNote")!.Invoke(nextEdit, null) == pasted.Replace("\r\n", "\n"),
        "Preserve long Unicode paste."
    );

    BeginEdit(key, null, "pilot\nline 2");
    WindowCall("CommitActiveNote");
    Check(
        edits.Count == 0 && (long)store.GetType().GetProperty("Revision")!.GetValue(store)! == 0,
        "Leaving untouched fallback must not save."
    );

    // Local draft is untouched even when PlayerTrack note refreshes
    var openDraft = BeginEdit(key, null, "pilot\nline 2");
    noteHandler = (_, _) => "updated-external";
    Call("RequestPlayerTrackNoteRefresh", localFriend);
    Call("UpdatePlayerTrackNotes", friendsSnap);
    Check(
        (string)noteType.GetField("Input")!.GetValue(openDraft)! == "pilot\nline 2"
            && (string?)Call("GetCachedPlayerTrackNote", 20UL) == "updated-external",
        "External PlayerTrack refresh must not overwrite an active note draft."
    );
    edits.Clear();
    Set(state, "EditingNoteFor", null);

    // AI reply prompt must exclude external cache when local note is null
    var buildUserPrompt = plugin
        .GetType("FFXIVMomoTalk.Chat.AiReplyService", throwOnError: true)!
        .GetMethod("BuildUserPrompt", BindingFlags.Static | BindingFlags.NonPublic)!;
    var messageType = plugin.GetType("FFXIVMomoTalk.Chat.ChatMessage", throwOnError: true)!;
    var emptyMsgs = Array.CreateInstance(messageType, 0);
    var aiPromptNoLocal = (string)
        buildUserPrompt.Invoke(null, [sess, dmDesc, "Tell", emptyMsgs, notesDict[key], 1_700_000_000_000L, null])!;
    Check(
        !aiPromptNoLocal.Contains("updated-external", StringComparison.Ordinal)
            && !aiPromptNoLocal.Contains("User note:", StringComparison.Ordinal),
        "External PlayerTrack note must never enter AI reply context."
    );

    // Save multiline friend note -> overrides display & edit while preserving external cache
    var friendDraft = BeginEdit(key, null, text);
    Check(
        (string?)noteType.GetMethod("GetNote")!.Invoke(friendDraft, null) == expectedLf,
        "NoteEdit must preserve multiline LF text and supplementary Unicode."
    );
    WindowCall("SaveNote", key, friendDraft, true);
    await (Task)noteType.GetField("Write")!.GetValue(friendDraft)!;
    WindowCall("UpdateNotes");
    Check(
        (string?)WindowCall("GetFriendDisplayNote", 20UL) == expectedLf,
        "Saved local multiline note must override fallback display."
    );
    Check(
        (string?)Call("GetCachedPlayerTrackNote", 20UL) == "updated-external",
        "Saving local note must not overwrite PlayerTrack external cache."
    );
    var reopenLocal = Activator.CreateInstance(noteType, expectedLf, "updated-external")!;
    Check(
        ((string?)noteType.GetMethod("GetNote")!.Invoke(reopenLocal, null)) == expectedLf,
        "Opening edit when both local and external exist must prefill LOCAL note."
    );

    // Multiline group note round-trip
    var groupDraft = BeginEdit(groupKey, null, text);
    WindowCall("SaveNote", groupKey, groupDraft, true);
    await (Task)noteType.GetField("Write")!.GetValue(groupDraft)!;
    var read = (Task)store.GetType().GetMethod("ReadNotesAsync")!.Invoke(store, [1UL])!;
    await read;
    var persisted = (IDictionary)read.GetType().GetProperty("Result")!.GetValue(read)!;
    Check(
        (string?)persisted[key] == expectedLf && (string?)persisted[groupKey] == expectedLf,
        "SQLite NotesStore must preserve multiline + blank lines + Unicode for both friends and groups."
    );

    // Simulated write failure preserves full multiline draft for retry
    var failedDraft = BeginEdit(groupKey, expectedLf, null);
    noteType.GetField("Input")!.SetValue(failedDraft, "Retry line 1\n\nRetry line 2");
    noteType.GetField("Write")!.SetValue(failedDraft, Task.FromException(new IOException("disk full")));
    WindowCall("UpdateNotes");
    Check(
        (bool)noteType.GetField("Failed")!.GetValue(failedDraft)!
            && edits.Contains(groupKey)
            && (string)noteType.GetField("Input")!.GetValue(failedDraft)! == "Retry line 1\n\nRetry line 2",
        "Failed note write must retain full multiline draft for retry."
    );

    // Clearing local note restores PlayerTrack fallback
    edits.Clear();
    Set(state, "EditingNoteFor", null);
    var clearDraft = BeginEdit(key, expectedLf, "updated-external");
    noteType.GetField("Input")!.SetValue(clearDraft, "   ");
    WindowCall("SaveNote", key, clearDraft, true);
    await (Task)noteType.GetField("Write")!.GetValue(clearDraft)!;
    WindowCall("UpdateNotes");
    Check(
        (string?)WindowCall("GetFriendDisplayNote", 20UL) == "updated-external",
        "Clearing local note must restore PlayerTrack fallback."
    );

    // Visual line counting, cursor-aware paste, atomic Unicode escape editing, and single-line preview normalization
    var editorType = WindowType("WrappedPromptEditor");
    var applyPaste = editorType.GetMethod(
        "ApplyPasteCore",
        BindingFlags.Static | BindingFlags.NonPublic,
        [typeof(string), typeof(int), typeof(int), typeof(int), typeof(string), typeof(bool)]
    )!;
    var applyEdit = editorType.GetMethod(
        "ApplyEditCore",
        BindingFlags.Static | BindingFlags.NonPublic,
        [typeof(string), typeof(string), typeof(int), typeof(bool)]
    )!;
    (string Text, int Cursor) PasteAt(
        string current,
        int cursor,
        int selStart,
        int selEnd,
        string pastedText,
        bool atomic = false
    ) => ((string, int))applyPaste.Invoke(null, [current, cursor, selStart, selEnd, pastedText, atomic])!;
    (string Text, int Cursor) EditText(string current, string edited, int cursor, bool atomic = true) =>
        ((string, int))applyEdit.Invoke(null, [current, edited, cursor, atomic])!;

    // Regression #1: arrow-moved cursor with no selection must paste at cursor, not stale SelectionStart/End
    var movedPaste = PasteAt("ab", cursor: 1, selStart: 0, selEnd: 0, "X");
    Check(movedPaste.Text == "aXb" && movedPaste.Cursor == 2, "Paste with no selection must insert at cursor.");
    var selectedPaste = PasteAt("ab", cursor: 2, selStart: 0, selEnd: 2, "X");
    Check(selectedPaste.Text == "X" && selectedPaste.Cursor == 1, "Paste with selection must replace selected range.");
    var reverseSelectedPaste = PasteAt("abcd", cursor: 1, selStart: 3, selEnd: 1, "X");
    Check(
        reverseSelectedPaste.Text == "aXd" && reverseSelectedPaste.Cursor == 2,
        "Paste with reverse selection must replace normalized endpoints."
    );

    // Regression #2: paste -> backspace -> save must delete whole escaped code point and preserve literal [U+...]
    var emojiDraft = BeginEdit(groupKey, null, null);
    var encodedEmoji = (string)noteType.GetMethod("EncodeInput")!.Invoke(emojiDraft, ["😀"])!;
    var afterPaste = PasteAt("", 0, 0, 0, encodedEmoji, atomic: true);
    var truncatedEmoji = afterPaste.Text[..^1];
    var afterBackspace = EditText(afterPaste.Text, truncatedEmoji, Encoding.UTF8.GetByteCount(truncatedEmoji));
    Check(
        afterBackspace.Text == "" && afterBackspace.Cursor == 0,
        "Backspace on escaped supplementary marker must remove entire marker."
    );
    noteType.GetField("Input")!.SetValue(emojiDraft, afterBackspace.Text);
    Check(
        (string)noteType.GetMethod("GetNote")!.Invoke(emojiDraft, null)! == "",
        "Saving after paste -> backspace must not leave partial escape text."
    );
    WindowCall("SaveNote", groupKey, emojiDraft, true);
    if (noteType.GetField("Write")!.GetValue(emojiDraft) is Task emojiWrite)
        await emojiWrite;
    WindowCall("UpdateNotes");
    edits.Clear();
    Set(state, "EditingNoteFor", null);

    var mixedDraft = BeginEdit(groupKey, null, null);
    var mixedEncoded = (string)noteType.GetMethod("EncodeInput")!.Invoke(mixedDraft, ["a😀[U+1F600]"])!;
    var literalBackspace = EditText(mixedEncoded, mixedEncoded[..^1], Encoding.UTF8.GetByteCount(mixedEncoded[..^1]));
    noteType.GetField("Input")!.SetValue(mixedDraft, literalBackspace.Text);
    Check(
        (string)noteType.GetMethod("GetNote")!.Invoke(mixedDraft, null)! == "a😀[U+1F600",
        "Literal [U+1F600] must still edit character-by-character."
    );
    var emojiMarkerEnd = mixedEncoded.IndexOf("][U+", StringComparison.Ordinal) + 1;
    var emojiBackspaceEdited = mixedEncoded.Remove(emojiMarkerEnd - 1, 1);
    var emojiBackspace = EditText(
        mixedEncoded,
        emojiBackspaceEdited,
        Encoding.UTF8.GetByteCount(mixedEncoded[..(emojiMarkerEnd - 1)])
    );
    noteType.GetField("Input")!.SetValue(mixedDraft, emojiBackspace.Text);
    Check(
        (string)noteType.GetMethod("GetNote")!.Invoke(mixedDraft, null)! == "a[U+1F600]" && emojiBackspace.Cursor == 1,
        "Backspace right after escaped emoji must remove only the emoji and keep literal [U+1F600]."
    );
    var emojiDeleteEdited = mixedEncoded.Remove(1, 1);
    var emojiDelete = EditText(mixedEncoded, emojiDeleteEdited, 1);
    noteType.GetField("Input")!.SetValue(mixedDraft, emojiDelete.Text);
    Check(
        (string)noteType.GetMethod("GetNote")!.Invoke(mixedDraft, null)! == "a[U+1F600]" && emojiDelete.Cursor == 1,
        "Delete at start of escaped emoji must remove the entire marker."
    );
    var insideMarkerCursor = Encoding.UTF8.GetByteCount(mixedEncoded[..5]);
    var insidePaste = PasteAt(
        mixedEncoded,
        insideMarkerCursor,
        insideMarkerCursor,
        insideMarkerCursor,
        "Z",
        atomic: true
    );
    noteType.GetField("Input")!.SetValue(mixedDraft, insidePaste.Text);
    Check(
        (string)noteType.GetMethod("GetNote")!.Invoke(mixedDraft, null)! == "aZ[U+1F600]" && insidePaste.Cursor == 2,
        "Pasting inside an escaped marker must replace the entire marker atomically."
    );
    edits.Clear();
    Set(state, "EditingNoteFor", null);

    var countLines = editorType.GetMethod("CountVisualLinesCore", BindingFlags.Static | BindingFlags.NonPublic)!;
    Func<Rune, float> mono = _ => 10f;
    int Lines(string s, float w) => (int)countLines.Invoke(null, [s, w, mono])!;
    Check(Lines("", 100f) == 1, "Empty draft must measure as 1 line.");
    Check(Lines("abc", 100f) == 1, "Short single line must measure as 1 line.");
    Check(Lines("abc\n", 100f) == 2, "Trailing newline must reserve a blank line.");
    Check(Lines("a\n\nb", 100f) == 3, "Consecutive blank lines must all be counted.");
    Check(Lines("a\n\n", 100f) == 3, "Multiple trailing blank lines must all be counted.");
    Check(Lines("1234567890", 50f) == 2, "Wrapped long line must count wrapped visual rows.");

    var normalizeSingleLine = WindowType("ChatVisuals")
        .GetMethod("NormalizeSingleLine", BindingFlags.Static | BindingFlags.NonPublic)!;
    Check(
        (string)normalizeSingleLine.Invoke(null, ["Line 1\n\nLine 2\r\n  Line 3"])! == "Line 1 Line 2 Line 3",
        "Single-line preview must fold newlines into single spaces."
    );

    // ResetToDefaults clears active PlayerTrack cache
    freshInt.ResetToDefaults();
    Call("RefreshPluginAvailability", true);
    Check(
        Call("GetCachedPlayerTrackNote", 20UL) is null,
        "ResetToDefaults must disable PlayerTrack and clear active view."
    );

    // InstalledPlugins throwing during RefreshPluginAvailability must not wipe loaded state or cache.
    var throwOnInstalled = false;
    var flakyApi = Mock(0, (method, args) =>
    {
        if (method.Name == "get_InstalledPlugins")
            return throwOnInstalled ? throw new InvalidOperationException("plugin enumeration failed") : installed;
        var channel = (string)args[0]!;
        return IntegrationProxy.Create(method.ReturnType, (_, values) =>
            channel == "PlayerTrack.GetPlayerNotes" ? "keep-me" : true
        );
    });
    freshInt.EnablePlayerTrack = true;
    freshInt.PlayerTrackFallbackNotes = true;
    var flakyService = Activator.CreateInstance(
        serviceType,
        flakyApi,
        commands,
        playerState,
        directory,
        cacheStore,
        (object)fresh,
        log
    )!;
    loaded = true;
    serviceType.GetMethod("RefreshPluginAvailability")!.Invoke(flakyService, [true]);
    Check(
        (bool)serviceType.GetProperty("IsPlayerTrackLoaded")!.GetValue(flakyService)!,
        "Initial RefreshPluginAvailability must detect PlayerTrack."
    );
    serviceType.GetMethod("UpdatePlayerTrackNotes")!.Invoke(flakyService, [friendsSnap]);
    Check(
        (string?)serviceType.GetMethod("GetCachedPlayerTrackNote")!.Invoke(flakyService, [20UL]) == "keep-me",
        "Flaky service must cache PlayerTrack note."
    );
    throwOnInstalled = true;
    serviceType.GetMethod("RefreshPluginAvailability")!.Invoke(flakyService, [true]);
    Check(
        (bool)serviceType.GetProperty("IsPlayerTrackLoaded")!.GetValue(flakyService)!
            && (string?)serviceType.GetMethod("GetCachedPlayerTrackNote")!.Invoke(flakyService, [20UL]) == "keep-me",
        "Exception during InstalledPlugins scan must preserve IsPlayerTrackLoaded and cached notes."
    );
}
finally
{
    root.Delete(recursive: true);
}
Console.WriteLine(
    "Integration request, PlayerTrack sync, click refresh, dual-source and multiline note checks passed."
);

object Deserialize(string json)
{
    var jObjectType = AssemblyLoadContext
        .Default.LoadFromAssemblyName(new AssemblyName("Newtonsoft.Json"))
        .GetType("Newtonsoft.Json.Linq.JObject", throwOnError: true)!;
    var parsed = jObjectType.GetMethod("Parse", [typeof(string)])!.Invoke(null, [json])!;
    return deserializeCurrent.Invoke(null, [parsed])!;
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

namespace IntegrationTests
{
    public class IntegrationProxy : DispatchProxy
    {
        private Func<MethodInfo, object?[], object?> handler = null!;

        public static IntegrationProxy Create(Type type, Func<MethodInfo, object?[], object?> invoke)
        {
            var proxy = (IntegrationProxy)DispatchProxy.Create(type, typeof(IntegrationProxy));
            proxy.handler = invoke;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => handler(targetMethod!, args!);
    }
}
