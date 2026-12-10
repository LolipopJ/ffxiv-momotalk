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
Check(eggCount == 10, "Expected 10 Easter egg definitions.");
Check(bonusResCount == 31, "Expected 31 embedded bonus sprites across all 10 Easter eggs.");

var findEgg = eggsType.GetMethod("Find", BindingFlags.Static | BindingFlags.Public)!;
var aronaEgg = findEgg.Invoke(null, ["arona"])!;
var planaEgg = findEgg.Invoke(null, ["plana"])!;
var phrenapatesEgg = findEgg.Invoke(null, ["phrenapates"])!;
var priestsEgg = findEgg.Invoke(null, ["nameless-priests"])!;

var customPaletteProp = aronaEgg.GetType().GetProperty("CustomPalette")!;
var aronaPalette = customPaletteProp.GetValue(aronaEgg)!;
var planaPalette = customPaletteProp.GetValue(planaEgg)!;
var phrenapatesPalette = customPaletteProp.GetValue(phrenapatesEgg)!;
var priestsPalette = customPaletteProp.GetValue(priestsEgg)!;
Check(ReferenceEquals(planaPalette, phrenapatesPalette), "Plana and Phrenapates should share the same palette.");
Check(!Equals(aronaPalette, planaPalette), "Arona palette should differ from Plana/Phrenapates.");
Check(!Equals(priestsPalette, planaPalette), "Nameless Priests palette should differ from Plana/Phrenapates.");

var setPaletteOverride = visualsType.GetMethod("SetPaletteOverride", BindingFlags.Static | BindingFlags.Public)!;
foreach (var palette in new[] { aronaPalette, planaPalette, priestsPalette })
{
    setPaletteOverride.Invoke(null, [palette]);
    Check(seenColors.Add(HeaderColor()), "Standalone Easter egg palette should define a distinct accent color.");
}
setPaletteOverride.Invoke(null, [null]);

var nextDiff = eggsType.GetMethod("NextDifferentSpriteIndex", BindingFlags.Static | BindingFlags.Public)!;
var rng = new Random(42);
for (var cur = 0; cur < 5; cur++)
{
    var picked = (int)nextDiff.Invoke(null, [5, cur, rng])!;
    Check(picked != cur && picked >= 0 && picked < 5, "NextDifferentSpriteIndex must pick a different valid index.");
}

var getChance = eggsType.GetMethod("GetTriggerChance", BindingFlags.Static | BindingFlags.Public)!;
double Chance(double? seconds) => (double)getChance.Invoke(null, [seconds])!;
Check(Math.Abs(Chance(null) - 0.01) < 1e-9, "First open should use max 1% trigger chance.");
Check(Math.Abs(Chance(0.0) - 0.0001) < 1e-9, "0s since last open should use min 0.01% trigger chance.");
Check(Math.Abs(Chance(1.0) - 0.0002) < 1e-9, "1s since last open should increase by 0.01% to 0.02%.");
Check(Math.Abs(Chance(50.0) - 0.0051) < 1e-9, "50s since last open should reach 0.51%.");
Check(Math.Abs(Chance(99.0) - 0.01) < 1e-9, "99s since last open should reach max 1%.");
Check(Math.Abs(Chance(250.0) - 0.01) < 1e-9, ">99s since last open should cap at max 1%.");

var roll = eggsType.GetMethod("RollForTheme", BindingFlags.Static | BindingFlags.Public)!;
var rollOnOpen = eggsType.GetMethod("RollOnOpen", BindingFlags.Static | BindingFlags.Public)!;
var themeEnum = plugin.GetType("FFXIVMomoTalk.Windows.MomoThemeId", throwOnError: true)!;
var yuzuId = Enum.Parse(themeEnum, "Yuzu");
var momoiId = Enum.Parse(themeEnum, "Momoi");
Check(roll.Invoke(null, [yuzuId, 0.001, 0, 0.001]) is null, "Roll >= 0.1% should not trigger at min chance.");
Check(roll.Invoke(null, [yuzuId, 0.0005, 0, 0.001]) is not null, "Roll < 0.1% on Yuzu should trigger at min chance.");
Check(roll.Invoke(null, [yuzuId, 0.01, 0, 0.01]) is null, "Roll >= 1% should not trigger at max chance.");
Check(roll.Invoke(null, [yuzuId, 0.005, 0, 0.01]) is not null, "Roll < 1% on Yuzu should trigger at max chance.");
Check(roll.Invoke(null, [momoiId, 0.0005, 0, 0.01]) is null, "Momoi has no theme-specific Easter eggs.");

string? EggKey(object? egg) => egg?.GetType().GetProperty("Key")?.GetValue(egg) as string;
Check(
    EggKey(rollOnOpen.Invoke(null, [momoiId, 0.0005, 0, 0.001])) == "arona",
    "Momoi [0, 0.1%) should roll Arona at 0s."
);
Check(
    EggKey(rollOnOpen.Invoke(null, [momoiId, 0.0015, 0, 0.001])) == "plana",
    "Momoi [0.1%, 0.2%) should roll Plana at 0s."
);
Check(rollOnOpen.Invoke(null, [momoiId, 0.002, 0, 0.001]) is null, "Momoi >= 0.2% should not roll at 0s.");
Check(
    EggKey(rollOnOpen.Invoke(null, [yuzuId, 0.005, 0, 0.01])) == "yuzusoft",
    "Yuzu [0, 1%) should roll YuzuSoft at 100s."
);
Check(EggKey(rollOnOpen.Invoke(null, [yuzuId, 0.015, 0, 0.01])) == "arona", "Yuzu [1%, 2%) should roll Arona at 100s.");
Check(EggKey(rollOnOpen.Invoke(null, [yuzuId, 0.025, 0, 0.01])) == "plana", "Yuzu [2%, 3%) should roll Plana at 100s.");
Check(rollOnOpen.Invoke(null, [yuzuId, 0.03, 0, 0.01]) is null, "Yuzu >= 3% should not roll at 100s.");
var unlockMethod = configType.GetMethod("UnlockEasterEgg", BindingFlags.Instance | BindingFlags.NonPublic)!;
var isUnlockedMethod = configType.GetMethod("IsEasterEggUnlocked", BindingFlags.Instance | BindingFlags.NonPublic)!;
var clearMethod = configType.GetMethod("ClearUnlockedEasterEggs", BindingFlags.Instance | BindingFlags.NonPublic)!;
Check((bool)unlockMethod.Invoke((object)cfg, ["YuzuSoft"])!, "First unlock should return true.");
Check(!(bool)unlockMethod.Invoke((object)cfg, ["yuzusoft"])!, "Duplicate unlock should return false.");
Check((bool)isUnlockedMethod.Invoke((object)cfg, ["yuzusoft"])!, "Unlocked egg should report unlocked.");
Check((bool)unlockMethod.Invoke((object)cfg, ["phrenapates"])!, "Unlocking Phrenapates should succeed.");
Check(
    (bool)isUnlockedMethod.Invoke((object)cfg, ["nameless-priests"])!,
    "Unlocking Phrenapates should also unlock Nameless Priests."
);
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
    "All 6 themes, 12 off/on sprites, 10 Easter eggs, 31 bonus assets, palettes, animations, and config normalization passed."
);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
