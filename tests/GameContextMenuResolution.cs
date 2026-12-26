#!/usr/bin/env dotnet
// dotnet run --file tests/GameContextMenuResolution.cs after building the plugin in Debug.
#:property PublishAot=false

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

var plugin = Assembly.LoadFrom(pluginPath);
var owner = New("PlayerIdentity", 1UL, "Local Player", 1U, "World A");
var session = New("PlayerSession", 1UL, owner);
var friendWorldA = New("PlayerIdentity", 2UL, "Example Name", 1U, "World A");
var friendWorldB = New("PlayerIdentity", 3UL, "Example Name", 2U, "World B");

var singleFriendSnapshot = CreateSnapshot(session, friendWorldA);

Check(
    Resolve(singleFriendSnapshot, 0UL, "Example Name", 0U) is null,
    "Context menu must not fall back to name-only matching when both ContentId and WorldId are missing."
);
Check(
    Resolve(singleFriendSnapshot, 0UL, "Example Name", 2U) is null,
    "Context menu must not match a same-name friend on a different world."
);
Check(
    Equals(Resolve(singleFriendSnapshot, 0UL, "Example Name", 1U), friendWorldA),
    "Context menu must match a friend when full name and known world both match."
);
Check(
    Resolve(singleFriendSnapshot, 0UL, "E. Name", 1U) is null,
    "Context menu must require the full character name rather than an abbreviation."
);

var crossWorldSameNameSnapshot = CreateSnapshot(session, friendWorldA, friendWorldB);

Check(
    Resolve(crossWorldSameNameSnapshot, 0UL, "Example Name", 0U) is null,
    "Cross-world same-name friends must not match when both ContentId and WorldId are missing."
);
Check(
    Equals(Resolve(crossWorldSameNameSnapshot, 0UL, "Example Name", 2U), friendWorldB),
    "Cross-world same-name lookup with known world must select the matching world's friend."
);
Check(
    Equals(Resolve(crossWorldSameNameSnapshot, 2UL, "", 0U), friendWorldA),
    "Known ContentId must resolve directly even without name or world."
);
Check(
    Resolve(crossWorldSameNameSnapshot, 999UL, "Example Name", 1U) is null,
    "Non-friend ContentId must not fall back to name/world matching."
);
Check(
    Resolve(crossWorldSameNameSnapshot, 1UL, "Local Player", 1U) is null,
    "Local player's own ContentId must never resolve as a friend."
);

Console.WriteLine("GameContextMenu cross-world friend resolution checks passed.");

var integrationConfigType = plugin.GetType("FFXIVMomoTalk.Integrations.IntegrationConfig", throwOnError: true)!;
var resolveEnabled = TypeOf("GameContextMenu")
    .GetMethod("ResolveEnabledMenuEntries", BindingFlags.Static | BindingFlags.NonPublic)!;
(bool FriendChat, bool StaticGroup) Enabled(object cfg, bool isPartyAddon, bool hasPlayerTarget) =>
    ((bool, bool))resolveEnabled.Invoke(null, [cfg, isPartyAddon, hasPlayerTarget])!;

dynamic intCfg = Activator.CreateInstance(integrationConfigType)!;
Check(
    Enabled(intCfg, isPartyAddon: true, hasPlayerTarget: true) == (true, true),
    "Default integration config must enable both native context menu entries."
);
Check(
    Enabled(intCfg, isPartyAddon: false, hasPlayerTarget: true) == (true, false),
    "Non-party player menu must only enable friend chat."
);
intCfg.EnableNativeContextMenu = false;
Check(
    Enabled(intCfg, isPartyAddon: true, hasPlayerTarget: true) == (false, false),
    "Disabling native context menu master switch must suppress both entries."
);
intCfg.EnableNativeContextMenu = true;
intCfg.NativeContextMenuFriendChat = false;
Check(
    Enabled(intCfg, isPartyAddon: true, hasPlayerTarget: true) == (false, true),
    "Disabling friend chat child must only suppress friend chat while keeping static group enabled."
);
intCfg.NativeContextMenuFriendChat = true;
intCfg.NativeContextMenuStaticGroup = false;
Check(
    Enabled(intCfg, isPartyAddon: true, hasPlayerTarget: true) == (true, false),
    "Disabling static group child must only suppress static group while keeping friend chat enabled."
);
intCfg.EnableNativeContextMenu = false;
intCfg.EnableNativeContextMenu = true;
Check(
    Enabled(intCfg, isPartyAddon: true, hasPlayerTarget: true) == (true, false),
    "Toggling native context menu master off and back on must preserve child switch states."
);

Console.WriteLine("GameContextMenu integration switch checks passed.");

Type TypeOf(string name) => plugin.GetType($"FFXIVMomoTalk.Chat.{name}", throwOnError: true)!;
object New(string name, params object?[] arguments) => Activator.CreateInstance(TypeOf(name), arguments)!;

object CreateSnapshot(object playerSession, params object[] friends)
{
    var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(ulong), TypeOf("PlayerIdentity"));
    var dict = Activator.CreateInstance(dictType)!;
    var add = dictType.GetMethod("Add")!;
    foreach (var friend in friends)
        add.Invoke(dict, [friend.GetType().GetProperty("ContentId")!.GetValue(friend)!, friend]);

    var empty = TypeOf("SocialSnapshot").GetMethod("Empty")!.Invoke(null, [playerSession])!;
    var clone = empty.GetType().GetMethod("<Clone>$")!.Invoke(empty, null)!;
    clone.GetType().GetProperty("Friends")!.SetValue(clone, dict);
    return clone;
}

object? Resolve(object snapshot, ulong contentId, string? name, uint worldId) =>
    TypeOf("GameContextMenu")
        .GetMethod("ResolveFriendIdentity", BindingFlags.Static | BindingFlags.NonPublic)!
        .Invoke(null, [snapshot, contentId, name, worldId]);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
