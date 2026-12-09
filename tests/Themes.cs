#!/usr/bin/env dotnet
// dotnet run --file tests/Themes.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Numerics;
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
var visualsType = plugin.GetType("FFXIVMomoTalk.Windows.ChatVisuals", throwOnError: true)!;
var mascotType = plugin.GetType("FFXIVMomoTalk.Windows.ThemeMascotRenderer", throwOnError: true)!;
var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;

var normalize = visualsType.GetMethod("NormalizeThemeKey", BindingFlags.Static | BindingFlags.Public)!;
var setThemeByKey = visualsType.GetMethod("SetTheme", BindingFlags.Static | BindingFlags.Public, [typeof(string)])!;
var headerPinkProp = visualsType.GetProperty("HeaderPink", BindingFlags.Static | BindingFlags.Public)!;
var coverPinkProp = visualsType.GetProperty("CoverPink", BindingFlags.Static | BindingFlags.Public)!;
var railBgProp = visualsType.GetProperty("RailBg", BindingFlags.Static | BindingFlags.Public)!;
var outgoingProp = visualsType.GetProperty("OutgoingBubble", BindingFlags.Static | BindingFlags.Public)!;
var inputFocusProp = visualsType.GetProperty("InputFocus", BindingFlags.Static | BindingFlags.Public)!;
var evalScale = mascotType.GetMethod("EvaluatePopScale", BindingFlags.Static | BindingFlags.Public)!;
var smoothStep = mascotType.GetMethod("SmoothStep", BindingFlags.Static | BindingFlags.Public)!;

string Normalize(string? key) => (string)normalize.Invoke(null, [key])!;
Vector4 HeaderColor() => (Vector4)headerPinkProp.GetValue(null)!;
Vector4 CoverColor() => (Vector4)coverPinkProp.GetValue(null)!;
Vector4 RailColor() => (Vector4)railBgProp.GetValue(null)!;
Vector4 OutgoingColor() => (Vector4)outgoingProp.GetValue(null)!;
Vector4 FocusColor() => (Vector4)inputFocusProp.GetValue(null)!;
float PopScale(float t) => (float)evalScale.Invoke(null, [t])!;
float Smooth(float t) => (float)smoothStep.Invoke(null, [t])!;

Check(Normalize(null) == "momoi", "Null theme should default to momoi.");
Check(Normalize("unknown") == "momoi", "Unknown theme should fall back to momoi.");
Check(Normalize("KEI") == "kei", "Theme normalization should be case-insensitive.");
Check(Normalize("Yuuka") == "yuuka", "Yuuka theme should normalize cleanly.");

var expectedKeys = new[] { "momoi", "midori", "yuzu", "aris", "kei", "yuuka" };
var seenColors = new HashSet<Vector4>();
var seenRails = new HashSet<Vector4>();
var seenOutgoing = new HashSet<Vector4>();
foreach (var key in expectedKeys)
{
    setThemeByKey.Invoke(null, [key]);
    var color = HeaderColor();
    Check(CoverColor() == color, "Intro cover background should match theme accent color.");
    Check(seenRails.Add(RailColor()), "Each theme should define a distinct secondary rail/incoming color.");
    Check(seenOutgoing.Add(OutgoingColor()), "Each theme should define a distinct outgoing/accent color.");
    Check(FocusColor().W == 1f, "InputFocus should be opaque.");
    Check(seenColors.Add(color), $"Theme '{key}' should produce a distinct accent color.");

    var offRes = $"FFXIVMomoTalk.Assets.buttons.{key}-off.png";
    var onRes = $"FFXIVMomoTalk.Assets.buttons.{key}-on.png";
    Check(plugin.GetManifestResourceInfo(offRes) is not null, $"Missing embedded resource: {offRes}");
    Check(plugin.GetManifestResourceInfo(onRes) is not null, $"Missing embedded resource: {onRes}");
}

setThemeByKey.Invoke(null, ["momoi"]);

Check(PopScale(0f) == 0f, "PopScale(0) should be 0.");
Check(MathF.Abs(PopScale(1f) - 1f) < 0.001f, "PopScale(1) should settle at 1.");
Check(PopScale(0.6f) > 1f, "PopScale should overshoot slightly for a bouncy pop-in.");
Check(Smooth(0f) == 0f && Smooth(0.5f) == 0.5f && Smooth(1f) == 1f, "SmoothStep endpoints should match.");

dynamic cfg = Activator.CreateInstance(configType)!;
Check(cfg.Theme == "momoi", "Fresh Configuration should default to momoi theme.");
cfg.Theme = "Yuuka";
Check(cfg.Theme == "yuuka", "Configuration.Theme should normalize Yuuka.");
cfg.Theme = "invalid-theme";
Check(cfg.Theme == "momoi", "Configuration.Theme should fall back to momoi on invalid input.");

var eggsType = plugin.GetType("FFXIVMomoTalk.Windows.ThemeEasterEggs", throwOnError: true)!;
var allEggs = (System.Collections.IEnumerable)
    eggsType.GetField("All", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
var eggCount = 0;
var bonusResCount = 0;
foreach (var egg in allEggs)
{
    eggCount++;
    foreach (
        string res in (System.Collections.IEnumerable)egg.GetType().GetProperty("IconResourceNames")!.GetValue(egg)!
    )
    {
        Check(plugin.GetManifestResourceInfo(res) is not null, $"Missing embedded bonus resource: {res}");
        bonusResCount++;
    }
}
Check(eggCount == 6, "Expected 6 Easter egg definitions.");
Check(bonusResCount == 15, "Expected 15 embedded bonus sprites across all 6 Easter eggs.");

var nextDiff = eggsType.GetMethod("NextDifferentSpriteIndex", BindingFlags.Static | BindingFlags.Public)!;
var rng = new Random(42);
for (var cur = 0; cur < 5; cur++)
{
    var picked = (int)nextDiff.Invoke(null, [5, cur, rng])!;
    Check(picked != cur && picked >= 0 && picked < 5, "NextDifferentSpriteIndex must pick a different valid index.");
}

var roll = eggsType.GetMethod("RollForTheme", BindingFlags.Static | BindingFlags.Public)!;
var themeEnum = plugin.GetType("FFXIVMomoTalk.Windows.MomoThemeId", throwOnError: true)!;
var yuzuId = Enum.Parse(themeEnum, "Yuzu");
var momoiId = Enum.Parse(themeEnum, "Momoi");
Check(roll.Invoke(null, [yuzuId, 0.01, 0]) is null, "Roll >= 1% should not trigger Easter egg.");
Check(roll.Invoke(null, [yuzuId, 0.005, 0]) is not null, "Roll < 1% on Yuzu should trigger Easter egg.");
Check(roll.Invoke(null, [momoiId, 0.001, 0]) is null, "Momoi has no Easter eggs.");

var unlockMethod = configType.GetMethod("UnlockEasterEgg", BindingFlags.Instance | BindingFlags.NonPublic)!;
var isUnlockedMethod = configType.GetMethod("IsEasterEggUnlocked", BindingFlags.Instance | BindingFlags.NonPublic)!;
var clearMethod = configType.GetMethod("ClearUnlockedEasterEggs", BindingFlags.Instance | BindingFlags.NonPublic)!;
Check((bool)unlockMethod.Invoke((object)cfg, ["YuzuSoft"])!, "First unlock should return true.");
Check(!(bool)unlockMethod.Invoke((object)cfg, ["yuzusoft"])!, "Duplicate unlock should return false.");
Check((bool)isUnlockedMethod.Invoke((object)cfg, ["yuzusoft"])!, "Unlocked egg should report unlocked.");
cfg.ActiveEasterEgg = "yuzusoft";
cfg.DebugNextEasterEgg = "kei-np0269";
Check(
    cfg.ActiveEasterEgg == "yuzusoft" && cfg.DebugNextEasterEgg == "kei-np0269",
    "Easter egg config keys should normalize."
);
clearMethod.Invoke((object)cfg, null);
Check(
    !(bool)isUnlockedMethod.Invoke((object)cfg, ["yuzusoft"])! && cfg.ActiveEasterEgg is null,
    "Clear should reset unlocked eggs and active egg."
);

Console.WriteLine(
    "All 6 themes, 12 off/on sprites, 6 Easter eggs, 15 bonus assets, animations, and config normalization passed."
);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
