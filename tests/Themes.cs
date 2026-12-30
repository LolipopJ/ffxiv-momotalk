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
Check(cfg.ActiveEasterEgg is null, "Fresh Configuration should not pre-activate an Easter egg.");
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
        string res in (System.Collections.IEnumerable)egg.GetType().GetProperty("AllIconResourceNames")!.GetValue(egg)!
    )
    {
        Check(plugin.GetManifestResourceInfo(res) is not null, $"Missing embedded bonus resource: {res}");
        bonusResCount++;
    }
}
Check(eggCount == 13, "Expected 13 Easter egg definitions.");
Check(bonusResCount == 48, "Expected 48 embedded bonus sprites across all 13 Easter eggs.");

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

var getRandomUnlockable = eggsType.GetMethod("GetRandomUnlockable", BindingFlags.Static | BindingFlags.Public)!;
var rollOnOpen = eggsType.GetMethod("RollOnOpen", BindingFlags.Static | BindingFlags.Public)!;
var themeEnum = plugin.GetType("FFXIVMomoTalk.Windows.MomoThemeId", throwOnError: true)!;
var momoiId = Enum.Parse(themeEnum, "Momoi");
var midoriId = Enum.Parse(themeEnum, "Midori");
var getForTheme = eggsType.GetMethod("GetForTheme", BindingFlags.Static | BindingFlags.Public)!;

string? EggKey(object? egg) => egg?.GetType().GetProperty("Key")?.GetValue(egg) as string;
var expectedRandomUnlockable = new[]
{
    "doro",
    "elizabeth",
    "phoebe",
    "yuzusoft",
    "yuuka-100kg",
    "kei-np0241",
    "kei-np0269",
    "arona",
    "plana",
};
var unlockableAll = ((System.Collections.IEnumerable)getRandomUnlockable.Invoke(null, [null])!)
    .Cast<object>()
    .Select(EggKey)
    .ToArray();
Check(
    unlockableAll.SequenceEqual(expectedRandomUnlockable),
    "GetRandomUnlockable(null) should list all 9 probability-unlockable themes and exclude always-unlocked/special-action eggs."
);

var unlockedSet = new HashSet<string>(StringComparer.Ordinal);
Func<string, bool> isEggUnlocked = key => unlockedSet.Contains(key);
Check(
    rollOnOpen.Invoke(null, [isEggUnlocked, -0.001, 0, 0.01]) is null
        && rollOnOpen.Invoke(null, [isEggUnlocked, 0.01, 0, 0.01]) is null
        && rollOnOpen.Invoke(null, [isEggUnlocked, 0.0, 0, 0.0]) is null,
    "RollOnOpen should return null outside [0, triggerChance)."
);
for (var idx = 0; idx < expectedRandomUnlockable.Length; idx++)
{
    Check(
        EggKey(rollOnOpen.Invoke(null, [isEggUnlocked, 0.005, idx, 0.01])) == expectedRandomUnlockable[idx],
        $"RollOnOpen pickIndex {idx} should select {expectedRandomUnlockable[idx]} regardless of base theme."
    );
}

var momoiEggs = ((System.Collections.IEnumerable)getForTheme.Invoke(null, [momoiId])!)
    .Cast<object>()
    .Select(EggKey)
    .ToArray();
var midoriEggs = ((System.Collections.IEnumerable)getForTheme.Invoke(null, [midoriId])!)
    .Cast<object>()
    .Select(EggKey)
    .ToArray();
Check(
    momoiEggs.SequenceEqual(["doro", "elizabeth", "phoebe"])
        && midoriEggs.SequenceEqual(["doro", "elizabeth", "phoebe"]),
    "Momoi and Midori should share doro, elizabeth, and phoebe Easter eggs."
);
var greetingsType = plugin.GetType("FFXIVMomoTalk.Windows.ThemeEasterEggGreetings", throwOnError: true)!;
var resolveStaticTag = greetingsType.GetMethod("ResolveStaticTag", BindingFlags.Static | BindingFlags.Public)!;
Check(
    (string)resolveStaticTag.Invoke(null, ["phoebe", null])! == "菲比啾比",
    "PhoebeTalk tag should display 菲比啾比."
);

unlockedSet.Add("doro");
Check(
    EggKey(rollOnOpen.Invoke(null, [isEggUnlocked, 0.005, 0, 0.01])) == "elizabeth",
    "Unlocking doro should remove it from RollOnOpen candidates."
);
foreach (var key in expectedRandomUnlockable)
    unlockedSet.Add(key);
Check(
    rollOnOpen.Invoke(null, [isEggUnlocked, 0.0001, 0, 0.01]) is null,
    "RollOnOpen should return null once all 9 probability-unlockable themes are unlocked, even while special-action themes remain locked."
);
var unlockMethod = configType.GetMethod("UnlockEasterEgg", BindingFlags.Instance | BindingFlags.NonPublic)!;
var isUnlockedMethod = configType.GetMethod("IsEasterEggUnlocked", BindingFlags.Instance | BindingFlags.NonPublic)!;
var isUnseenMethod = configType.GetMethod("IsEasterEggUnseen", BindingFlags.Instance | BindingFlags.NonPublic)!;
var markSeenMethod = configType.GetMethod("MarkEasterEggSeen", BindingFlags.Instance | BindingFlags.NonPublic)!;
var clearMethod = configType.GetMethod("ClearUnlockedEasterEggs", BindingFlags.Instance | BindingFlags.NonPublic)!;
Check((bool)unlockMethod.Invoke((object)cfg, ["YuzuSoft"])!, "First unlock should return true.");
Check((bool)isUnseenMethod.Invoke((object)cfg, ["yuzusoft"])!, "First unlock should mark egg unseen.");
Check(!(bool)unlockMethod.Invoke((object)cfg, ["yuzusoft"])!, "Duplicate unlock should return false.");
Check((bool)isUnlockedMethod.Invoke((object)cfg, ["yuzusoft"])!, "Unlocked egg should report unlocked.");
Check((bool)unlockMethod.Invoke((object)cfg, ["phrenapates"])!, "Unlocking Phrenapates should succeed.");
Check(
    (bool)isUnlockedMethod.Invoke((object)cfg, ["nameless-priests"])!,
    "Unlocking Phrenapates should also unlock Nameless Priests."
);
Check(
    (bool)isUnseenMethod.Invoke((object)cfg, ["phrenapates"])!
        && (bool)isUnseenMethod.Invoke((object)cfg, ["nameless-priests"])!,
    "Unlocking Phrenapates should mark both Phrenapates and Nameless Priests unseen."
);
Check(
    !(bool)isUnseenMethod.Invoke((object)cfg, ["aemeath"])!
        && !(bool)isUnseenMethod.Invoke((object)cfg, ["my-dearest-one"])!,
    "Always-unlocked themes must never report unseen."
);
Check((bool)markSeenMethod.Invoke((object)cfg, ["YuzuSoft"])!, "Marking unseen egg seen should return true.");
Check(!(bool)isUnseenMethod.Invoke((object)cfg, ["yuzusoft"])!, "Seen egg should no longer report unseen.");
Check(
    (bool)isUnseenMethod.Invoke((object)cfg, ["phrenapates"])!,
    "Marking one egg seen should not clear other unseen eggs."
);
Check(!(bool)unlockMethod.Invoke((object)cfg, ["yuzusoft"])!, "Duplicate unlock should still return false.");
Check(
    !(bool)isUnseenMethod.Invoke((object)cfg, ["yuzusoft"])!,
    "Duplicate unlock must not mark a seen egg unseen again."
);
cfg.ActiveEasterEgg = "yuzusoft";
Check(cfg.ActiveEasterEgg == "yuzusoft", "Easter egg config keys should normalize.");
Check(
    configType.GetProperty("DebugNextEasterEgg") is null && configType.GetProperty("DebugForceAliceTrueEnding") is null,
    "Debug-only settings must not be stored on Configuration."
);
var debugDir = Directory.CreateTempSubdirectory("momotalk-debug-settings-");
try
{
    var debugSettingsType = plugin.GetType("FFXIVMomoTalk.Debug.DebugSettings", throwOnError: true)!;
    var loadDebug = debugSettingsType.GetMethod("Load", BindingFlags.Static | BindingFlags.Public)!;
    var saveDebug = debugSettingsType.GetMethod("Save", BindingFlags.Instance | BindingFlags.Public)!;
    var nextEggProp = debugSettingsType.GetProperty("NextEasterEgg", BindingFlags.Instance | BindingFlags.Public)!;
    var forceAliceProp = debugSettingsType.GetProperty(
        "ForceAliceTrueEnding",
        BindingFlags.Instance | BindingFlags.Public
    )!;
    var logType = loadDebug.GetParameters()[1].ParameterType;
    var debugLog = ThemesTests.ThemesLogProxy.Create(logType, (_, _) => null);
    var debugCfg = loadDebug.Invoke(null, [debugDir.FullName, debugLog])!;
    nextEggProp.SetValue(debugCfg, "KEI-NP0269");
    forceAliceProp.SetValue(debugCfg, true);
    Check(
        (string?)nextEggProp.GetValue(debugCfg) == "kei-np0269" && (bool)forceAliceProp.GetValue(debugCfg)!,
        "DebugSettings should normalize NextEasterEgg and retain ForceAliceTrueEnding."
    );
    saveDebug.Invoke(debugCfg, null);
    var debugReloaded = loadDebug.Invoke(null, [debugDir.FullName, debugLog])!;
    Check(
        (string?)nextEggProp.GetValue(debugReloaded) == "kei-np0269" && (bool)forceAliceProp.GetValue(debugReloaded)!,
        "DebugSettings should persist to debug.json independently of Configuration."
    );
}
finally
{
    debugDir.Delete(recursive: true);
}
clearMethod.Invoke((object)cfg, null);
Check(
    !(bool)isUnlockedMethod.Invoke((object)cfg, ["yuzusoft"])!
        && !(bool)isUnseenMethod.Invoke((object)cfg, ["phrenapates"])!
        && cfg.UnseenEasterEggs.Count == 0
        && cfg.ActiveEasterEgg is null,
    "Clear should reset unlocked eggs, unseen eggs, and active egg."
);
Check((bool)unlockMethod.Invoke((object)cfg, ["yuzusoft"])!, "Re-unlock after clear should succeed.");
Check((bool)isUnseenMethod.Invoke((object)cfg, ["yuzusoft"])!, "Re-unlock after clear should mark egg unseen again.");
clearMethod.Invoke((object)cfg, null);

var deserializeCurrent = configType.GetMethod("DeserializeCurrent", BindingFlags.Static | BindingFlags.NonPublic)!;
var legacyV2Json = System
    .Text.Json.Nodes.JsonNode.Parse("""{"Version":2,"Theme":"momoi","UnlockedEasterEggs":["arona"]}""")!
    .AsObject();
dynamic cfgLegacy = deserializeCurrent.Invoke(null, [legacyV2Json])!;
Check(
    cfgLegacy.UnseenEasterEggs.Count == 0 && !(bool)isUnseenMethod.Invoke((object)cfgLegacy, ["arona"])!,
    "Legacy v2 config without UnseenEasterEggs should default to no unseen eggs."
);
var mixedUnseenJson = System
    .Text.Json.Nodes.JsonNode.Parse(
        """{"Version":2,"UnseenEasterEggs":["Doro","aemeath","my-dearest-one","plana"],"UnlockedEasterEggs":["doro"]}"""
    )!
    .AsObject();
dynamic cfgMixedUnseen = deserializeCurrent.Invoke(null, [mixedUnseenJson])!;
Check(
    cfgMixedUnseen.UnseenEasterEggs.Count == 1
        && cfgMixedUnseen.UnseenEasterEggs[0] == "doro"
        && (bool)isUnseenMethod.Invoke((object)cfgMixedUnseen, ["doro"])!
        && !(bool)isUnseenMethod.Invoke((object)cfgMixedUnseen, ["plana"])!,
    "DeserializeCurrent should prune locked or always-unlocked keys from UnseenEasterEggs regardless of JSON property order."
);

var aliceEgg = findEgg.Invoke(null, ["my-dearest-one"])!;
Check(
    (bool)aliceEgg.GetType().GetProperty("StartWithFirstIcon")!.GetValue(aliceEgg)!,
    "AliceTalk should start with its first icon."
);
var alicePrimary = (System.Collections.IList)aliceEgg.GetType().GetProperty("IconResourceNames")!.GetValue(aliceEgg)!;
var aliceSecondary = (System.Collections.IList)
    aliceEgg.GetType().GetProperty("SecondaryIconResourceNames")!.GetValue(aliceEgg)!;
Check(
    alicePrimary.Count == 10 && (string)alicePrimary[0]! == "FFXIVMomoTalk.Assets.bonus.my-dearest-one.png",
    "AliceTalk primary icons should start with my-dearest-one.png plus 9 my-dearest-alice sprites."
);
Check(aliceSecondary.Count == 5, "AliceTalk should define 5 where-is-my-alice secondary sprites.");
var shakenCornerRes = (string)
    eggsType.GetField("AliceShakenCornerResourceName", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
Check(
    plugin.GetManifestResourceInfo(shakenCornerRes) is not null,
    $"Missing embedded Shaken corner resource: {shakenCornerRes}"
);
var extraAliceRes = (System.Collections.IList)
    eggsType.GetField("AliceExtraResourceNames", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
Check(extraAliceRes.Count == 8, "AliceTalk should define 8 extra cinematic scene resources.");
foreach (string res in extraAliceRes)
{
    Check(plugin.GetManifestResourceInfo(res) is not null, $"Missing embedded Alice scene resource: {res}");
    Check(!aliceSecondary.Contains(res), $"Scene resource {res} must not be in the 0..-99 rotation pool.");
}

var aliceThemeType = plugin.GetType("FFXIVMomoTalk.Windows.AliceTalkTheme", throwOnError: true)!;
var sanTierEnum = plugin.GetType("FFXIVMomoTalk.Windows.AliceSanTier", throwOnError: true)!;
var getTier = aliceThemeType.GetMethod("GetTier", BindingFlags.Static | BindingFlags.Public)!;
var shouldShowSanTag = aliceThemeType.GetMethod("ShouldShowSanTag", BindingFlags.Static | BindingFlags.Public)!;
var maybeGarble = aliceThemeType.GetMethod("MaybeGarbleMessage", BindingFlags.Static | BindingFlags.Public)!;
var rollSanLoss = aliceThemeType.GetMethod("RollTabSanLoss", BindingFlags.Static | BindingFlags.Public)!;
var getAlicePalette = aliceThemeType.GetMethod("GetPaletteOverride", BindingFlags.Static | BindingFlags.Public)!;

var tierSubmerged = Enum.Parse(sanTierEnum, "Submerged");
var tierShaken = Enum.Parse(sanTierEnum, "Shaken");
var tierAwakened = Enum.Parse(sanTierEnum, "Awakened");
Check(Equals(getTier.Invoke(null, [100]), tierSubmerged), "SAN 100 should be Submerged.");
Check(Equals(getTier.Invoke(null, [31]), tierSubmerged), "SAN 31 should be Submerged.");
Check(Equals(getTier.Invoke(null, [30]), tierShaken), "SAN 30 should be Shaken.");
Check(Equals(getTier.Invoke(null, [1]), tierShaken), "SAN 1 should be Shaken.");
Check(Equals(getTier.Invoke(null, [0]), tierAwakened), "SAN 0 should be Awakened.");
Check(Equals(getTier.Invoke(null, [-12]), tierAwakened), "Negative SAN should be Awakened.");
Check(!(bool)shouldShowSanTag.Invoke(null, [51])!, "SAN 51 should not show SAN tag.");
Check((bool)shouldShowSanTag.Invoke(null, [50])!, "SAN 50 should show SAN tag.");
Check((bool)shouldShowSanTag.Invoke(null, [-5])!, "Negative SAN should show SAN tag.");
var shouldBlackout = aliceThemeType.GetMethod("ShouldTriggerBlackout", BindingFlags.Static | BindingFlags.Public)!;
Check(!(bool)shouldBlackout.Invoke(null, [-99])!, "SAN -99 should not trigger blackout.");
Check((bool)shouldBlackout.Invoke(null, [-100])!, "SAN -100 should trigger blackout.");
Check((bool)shouldBlackout.Invoke(null, [-120])!, "SAN below -100 should trigger blackout.");
var shouldRollingMosaic = aliceThemeType.GetMethod(
    "ShouldUseRollingMosaicOverlay",
    BindingFlags.Static | BindingFlags.Public
)!;
Check(!(bool)shouldRollingMosaic.Invoke(null, [-49])!, "SAN -49 should still use horizontal bands.");
Check((bool)shouldRollingMosaic.Invoke(null, [-50])!, "SAN -50 should switch to rolling mosaic overlay.");
Check((bool)shouldRollingMosaic.Invoke(null, [-80])!, "SAN below -50 should use rolling mosaic overlay.");
var getHeaderTitle = aliceThemeType.GetMethod("GetHeaderTitle", BindingFlags.Static | BindingFlags.Public)!;
Check(
    (string)getHeaderTitle.Invoke(null, [tierSubmerged, "AliceTalk"])! == "AliceTalk",
    "Submerged tier should keep AliceTalk title."
);
Check(
    (string)getHeaderTitle.Invoke(null, [tierShaken, "AliceTalk"])! == "AliceTalk",
    "Shaken tier should keep AliceTalk title."
);
Check(
    (string)getHeaderTitle.Invoke(null, [tierAwakened, "AliceTalk"])! == "???Talk",
    "Awakened tier should switch title to ???Talk."
);
Check(getAlicePalette.Invoke(null, [tierSubmerged]) is null, "Submerged tier should keep base Aris palette.");
Check(getAlicePalette.Invoke(null, [tierShaken]) is not null, "Shaken tier should return a custom palette.");
Check(getAlicePalette.Invoke(null, [tierAwakened]) is not null, "Awakened tier should return a custom palette.");

for (var i = 0; i < 50; i++)
{
    var loss = (int)rollSanLoss.Invoke(null, [rng])!;
    Check(loss >= 2 && loss <= 8, $"Tab SAN loss {loss} must be in [2, 8].");
}

const string sampleText = "Hello Alice in Wonderland!";
Check(
    (string)maybeGarble.Invoke(null, [sampleText, 123L, 42, tierSubmerged])! == sampleText,
    "Submerged tier must not garble text."
);
var shakenGarbled = 0;
var awakenedGarbled = 0;
for (var id = 1L; id <= 500L; id++)
{
    if ((string)maybeGarble.Invoke(null, [sampleText, id, 42, tierShaken])! != sampleText)
        shakenGarbled++;
    if ((string)maybeGarble.Invoke(null, [sampleText, id, 42, tierAwakened])! != sampleText)
        awakenedGarbled++;
}
Check(shakenGarbled is > 60 and < 140, $"Shaken tier garble rate should be ~20%, got {shakenGarbled}/500.");
Check(awakenedGarbled is > 350 and < 450, $"Awakened tier garble rate should be ~80%, got {awakenedGarbled}/500.");
var shouldDeadSilence = aliceThemeType.GetMethod("ShouldUseDeadSilence", BindingFlags.Static | BindingFlags.Public)!;
Check(!(bool)shouldDeadSilence.Invoke(null, [-89])!, "SAN -89 should not enter dead silence.");
Check((bool)shouldDeadSilence.Invoke(null, [-90])!, "SAN -90 should enter dead silence.");
Check(!(bool)shouldDeadSilence.Invoke(null, [-100])!, "SAN -100 triggers blackout instead of dead silence.");
var shouldInvertTag = aliceThemeType.GetMethod("ShouldUseInvertedSanTag", BindingFlags.Static | BindingFlags.Public)!;
Check(!(bool)shouldInvertTag.Invoke(null, [1])!, "SAN > 0 should keep standard SAN tag.");
Check((bool)shouldInvertTag.Invoke(null, [0])!, "SAN <= 0 should invert SAN tag.");
var getPlaceholder = aliceThemeType.GetMethod("GetComposerPlaceholder", BindingFlags.Static | BindingFlags.Public)!;
Check(
    (string)getPlaceholder.Invoke(null, [tierSubmerged, "Write"])! == "Write",
    "Submerged tier keeps default composer hint."
);
Check(
    (string)getPlaceholder.Invoke(null, [tierAwakened, "Write"])! != "Write",
    "Awakened tier overrides composer hint."
);
var getDisplayTitle = aliceThemeType.GetMethod("GetDisplayHeaderTitle", BindingFlags.Static | BindingFlags.Public)!;
Check(
    (string)getDisplayTitle.Invoke(null, [tierShaken, 10, 0.02, "AliceTalk"])! != "AliceTalk",
    "Shaken title should briefly glitch near cycle start."
);
Check(
    (string)getDisplayTitle.Invoke(null, [tierShaken, 10, 2.0, "AliceTalk"])! == "AliceTalk",
    "Shaken title should remain AliceTalk outside brief glitch window."
);
var distortDivider = aliceThemeType.GetMethod("MaybeDistortTimeDivider", BindingFlags.Static | BindingFlags.Public)!;
Check(
    (string)distortDivider.Invoke(null, ["12:00", 1000L, 42, 50])! == "12:00",
    "Submerged tier must not distort time dividers."
);
var distortedDividers = 0;
for (var ts = 1L; ts <= 200L; ts++)
{
    if ((string)distortDivider.Invoke(null, ["12:00", ts, 42, 5])! != "12:00")
        distortedDividers++;
}
Check(distortedDividers > 30, $"Shaken tier should occasionally distort time dividers, got {distortedDividers}/200.");
Check(
    (bool)isUnlockedMethod.Invoke((object)cfg, ["my-dearest-one"])!,
    "AliceTalk should always remain unlocked without collection."
);
Check(
    (bool)isUnlockedMethod.Invoke((object)cfg, ["aemeath"])!,
    "AemeathTalk should always remain unlocked without collection."
);
Check(
    !unlockableAll.Contains("my-dearest-one")
        && !unlockableAll.Contains("aemeath")
        && !unlockableAll.Contains("phrenapates")
        && !unlockableAll.Contains("nameless-priests"),
    "Always-unlocked and special-action Easter eggs must stay excluded from random open rolls."
);
var getCornerOpacity = aliceThemeType.GetMethod("GetShakenCornerOpacity", BindingFlags.Static | BindingFlags.Public)!;
var getCornerDistort = aliceThemeType.GetMethod(
    "GetShakenCornerDistortion",
    BindingFlags.Static | BindingFlags.Public
)!;
Check((float)getCornerOpacity.Invoke(null, [31])! == 0f, "Submerged SAN should have 0 Shaken corner opacity.");
Check(
    (float)getCornerOpacity.Invoke(null, [1])! > (float)getCornerOpacity.Invoke(null, [30])!,
    "Lower Shaken SAN should increase corner Alice opacity."
);
Check((float)getCornerDistort.Invoke(null, [16])! == 0f, "SAN > 15 should not distort corner Alice.");
Check(
    (float)getCornerDistort.Invoke(null, [1])! > (float)getCornerDistort.Invoke(null, [15])!,
    "Lower SAN <= 15 should increase corner Alice distortion."
);
var endingEnum = plugin.GetType("FFXIVMomoTalk.Windows.AliceEndingKind", throwOnError: true)!;
var badEnding = Enum.Parse(endingEnum, "Bad");
var trueEnding = Enum.Parse(endingEnum, "True");
var rollEnding = aliceThemeType.GetMethod("RollEnding", BindingFlags.Static | BindingFlags.Public)!;
Check(Equals(rollEnding.Invoke(null, [0.05]), trueEnding), "Roll < 10% should trigger True ending.");
Check(Equals(rollEnding.Invoke(null, [0.10]), badEnding), "Roll >= 10% should trigger Bad ending.");
Check(Equals(rollEnding.Invoke(null, [0.95]), badEnding), "Roll 95% should trigger Bad ending.");
var aemeathSheetRes = (string)
    eggsType.GetField("AemeathSpriteSheetResourceName", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
Check(
    plugin.GetManifestResourceInfo(aemeathSheetRes) is not null,
    $"Missing embedded Aemeath spritesheet resource: {aemeathSheetRes}"
);
var aemeathIdleType = plugin.GetType("FFXIVMomoTalk.Windows.AemeathIdleTheme", throwOnError: true)!;
var clips = (System.Collections.IList)
    aemeathIdleType.GetField("Clips", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
int[] expectedFrameCounts = [6, 8, 8, 4, 5, 8, 6, 6, 6, 8, 8, 8, 8, 8, 8];
Check(clips.Count == expectedFrameCounts.Length, "AemeathIdleTheme should define 15 animation clips.");
for (var r = 0; r < expectedFrameCounts.Length; r++)
{
    var clip = clips[r]!;
    var row = (int)clip.GetType().GetProperty("Row")!.GetValue(clip)!;
    var count = (int)clip.GetType().GetProperty("FrameCount")!.GetValue(clip)!;
    Check(row == r && count == expectedFrameCounts[r], $"Aemeath clip row {r} frame count mismatch.");
}
var getFrameUv = aemeathIdleType.GetMethod("GetFrameUv", BindingFlags.Static | BindingFlags.Public)!;
var normalUv = ((Vector2 Uv0, Vector2 Uv1))getFrameUv.Invoke(null, [3, 5, false, 480, 975])!;
var flippedUv = ((Vector2 Uv0, Vector2 Uv1))getFrameUv.Invoke(null, [3, 5, true, 480, 975])!;
Check(
    normalUv.Uv0.X < normalUv.Uv1.X
        && flippedUv.Uv0.X > flippedUv.Uv1.X
        && MathF.Abs(normalUv.Uv0.X - flippedUv.Uv1.X) < 1e-6f
        && normalUv.Uv0.Y >= 0f
        && normalUv.Uv1.Y <= 1f,
    "AemeathIdleTheme.GetFrameUv should wrap frames and flip horizontally cleanly."
);
var aemeathEgg = findEgg.Invoke(null, ["aemeath"])!;
Check(
    (bool)aemeathEgg.GetType().GetProperty("StartWithFirstIcon")!.GetValue(aemeathEgg)!,
    "AemeathTalk should start with its first non-flight icon (Row 7: ActCool)."
);
var nonFlightRows = (
    (System.Collections.IEnumerable)
        aemeathIdleType.GetField("NonFlightRows", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!
)
    .Cast<int>()
    .ToArray();
Check(
    nonFlightRows.Length == 13 && nonFlightRows[0] == 7 && !nonFlightRows.Contains(1) && !nonFlightRows.Contains(2),
    "AemeathIdleTheme.NonFlightRows should contain 13 rows starting with ActCool (7) and excluding flight rows (1, 2)."
);
var getFlightRow = aemeathIdleType.GetMethod("GetFlightRow", BindingFlags.Static | BindingFlags.Public)!;
Check((int)getFlightRow.Invoke(null, [true])! == 1, "Moving right should use FlyRight (row 1).");
Check((int)getFlightRow.Invoke(null, [false])! == 2, "Moving left should use FlyLeft (row 2).");
var rollPoseChain = aemeathIdleType.GetMethod("RollPoseChainCount", BindingFlags.Static | BindingFlags.Public)!;
for (var i = 0; i < 30; i++)
{
    var chain = (int)rollPoseChain.Invoke(null, [rng])!;
    Check(chain >= 1 && chain <= 3, $"Pose chain count {chain} must be in [1, 3].");
}
var getTightUv = aemeathIdleType.GetMethod("GetTightFrameUv", BindingFlags.Static | BindingFlags.Public)!;
var actCoolFull = ((Vector2 Uv0, Vector2 Uv1))getFrameUv.Invoke(null, [7, 0, false, 480, 975])!;
var actCoolTight = ((Vector2 Uv0, Vector2 Uv1, Vector2 OffsetRatio, Vector2 SizeRatio))
    getTightUv.Invoke(null, [7, 0, false, 480, 975])!;
Check(
    actCoolTight.Uv0.Y > actCoolFull.Uv0.Y
        && actCoolTight.SizeRatio.X == 1f
        && actCoolTight.SizeRatio.Y < 1f
        && actCoolTight.OffsetRatio.Y > 0f,
    "AemeathIdleTheme.GetTightFrameUv should trim top blank margin and center ActCool cleanly."
);
var getHitRect = aemeathIdleType.GetMethod("GetSpriteHitRect", BindingFlags.Static | BindingFlags.Public)!;
var boxMin = new Vector2(100f, 100f);
var boxMax = new Vector2(160f, 165f);
var superSorryHit = ((Vector2 Min, Vector2 Max))getHitRect.Invoke(null, [boxMin, boxMax, 13, 6f])!;
var flyRightHit = ((Vector2 Min, Vector2 Max))getHitRect.Invoke(null, [boxMin, boxMax, 1, 6f])!;
Check(
    superSorryHit.Min.Y > boxMin.Y
        && superSorryHit.Min.X >= boxMin.X
        && superSorryHit.Max.X <= boxMax.X
        && superSorryHit.Max.Y <= boxMax.Y
        && flyRightHit.Min.X == boxMin.X
        && flyRightHit.Min.Y == boxMin.Y
        && flyRightHit.Max.X == boxMax.X
        && flyRightHit.Max.Y == boxMax.Y,
    "AemeathIdleTheme.GetSpriteHitRect should match trimmed sprite content with clamped padding."
);

var locType = plugin.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;
var setLanguage = locType.GetMethod("SetLanguage", BindingFlags.Static | BindingFlags.Public)!;
var tryGetPeripheralGlitch = aliceThemeType.GetMethod(
    "TryGetPeripheralGlitch",
    BindingFlags.Static | BindingFlags.Public
)!;

long? dividerJustNowTs = null;
long? dividerYesterdayTs = null;
setLanguage.Invoke(null, ["en", "en"]);
for (var ts = 1L; ts <= 200L && (!dividerJustNowTs.HasValue || !dividerYesterdayTs.HasValue); ts++)
{
    var val = (string)distortDivider.Invoke(null, ["12:00", ts, 42, 5])!;
    if (val == "just now...")
        dividerJustNowTs = ts;
    else if (val == "yesterday?")
        dividerYesterdayTs = ts;
}
Check(
    dividerJustNowTs.HasValue && dividerYesterdayTs.HasValue,
    "AliceTalkTheme.MaybeDistortTimeDivider should produce both 'just now...' and 'yesterday?' variants."
);

long? whisperMsgId = null;
for (var id = 1L; id <= 500L; id++)
{
    var val = (string)maybeGarble.Invoke(null, [sampleText, id, 42, tierAwakened])!;
    if (
        val
        is "Where is Alice?"
            or "Who are you looking at?"
            or "Don't close it."
            or "Find her."
            or "Don't look back."
            or "My dearest Alice..."
            or "Have you seen her?"
    )
    {
        whisperMsgId = id;
        break;
    }
}
Check(whisperMsgId.HasValue, "AliceTalkTheme.MaybeGarbleMessage should resolve English whispers.");

int? glitchRowHash = null;
for (var rowHash = 1; rowHash <= 400; rowHash++)
{
    object?[] probeArgs = [rowHash, -60, 0.0, null, null];
    if ((bool)tryGetPeripheralGlitch.Invoke(null, probeArgs)! && probeArgs[3] is string sub && !sub.Contains('.'))
    {
        glitchRowHash = rowHash;
        break;
    }
}
Check(glitchRowHash.HasValue, "AliceTalkTheme.TryGetPeripheralGlitch should resolve English whisper subtitles.");

foreach (
    var (lang, expectedShaken, expectedAwakened, expectedJustNow, expectedYesterday) in new[]
    {
        ("en", "...who is it?", "Where is Alice?", "just now...", "yesterday?"),
        ("ja", "……誰？", "アリスはどこにいるの？", "さっき……", "昨日？"),
        ("zh-Hans", "……是谁？", "爱丽丝在哪里？", "刚才……", "昨天？"),
        ("zh-Hant", "……是誰？", "愛麗絲在哪裡？", "剛才……", "昨天？"),
        ("de", "...who is it?", "Where is Alice?", "just now...", "yesterday?"),
        ("fr", "...who is it?", "Where is Alice?", "just now...", "yesterday?"),
    }
)
{
    setLanguage.Invoke(null, ["en", lang]);
    Check(
        (string)getPlaceholder.Invoke(null, [tierShaken, "Write"])! == expectedShaken
            && (string)getPlaceholder.Invoke(null, [tierAwakened, "Write"])! == expectedAwakened,
        $"AliceTalkTheme.GetComposerPlaceholder mismatch for {lang}."
    );
    Check(
        (string)distortDivider.Invoke(null, ["12:00", dividerJustNowTs!.Value, 42, 5])! == expectedJustNow
            && (string)distortDivider.Invoke(null, ["12:00", dividerYesterdayTs!.Value, 42, 5])! == expectedYesterday,
        $"AliceTalkTheme.MaybeDistortTimeDivider mismatch for {lang}."
    );

    var whisperOut = (string)maybeGarble.Invoke(null, [sampleText, whisperMsgId!.Value, 42, tierAwakened])!;
    object?[] glitchArgs = [glitchRowHash!.Value, -60, 0.0, null, null];
    var gotGlitch = (bool)tryGetPeripheralGlitch.Invoke(null, glitchArgs)!;
    var glitchSub = glitchArgs[3] as string;
    Check(gotGlitch && !string.IsNullOrEmpty(glitchSub), $"Peripheral glitch failed for {lang}.");
    if (lang is "en" or "de" or "fr")
    {
        Check(
            whisperOut != "爱丽丝在哪？" && whisperOut.All(ch => ch < '\u3000'),
            $"Whisper should resolve in English for {lang}, got '{whisperOut}'."
        );
        Check(
            glitchSub!.All(ch => ch < '\u3000'),
            $"Peripheral glitch whisper should resolve in English for {lang}, got '{glitchSub}'."
        );
    }
}
setLanguage.Invoke(null, ["en", null]);
Console.WriteLine(
    "All 6 themes, 12 off/on sprites, 13 Easter eggs, 48 bonus sprites + 8 scene assets + Aemeath spritesheet, palettes, animations, and config normalization passed."
);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

namespace ThemesTests
{
    public class ThemesLogProxy : DispatchProxy
    {
        private Func<MethodInfo, object?[], object?> handle = null!;

        public static object Create(Type interfaceType, Func<MethodInfo, object?[], object?> handle)
        {
            var proxy = (ThemesLogProxy)DispatchProxy.Create(interfaceType, typeof(ThemesLogProxy));
            proxy.handle = handle;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            handle(targetMethod!, args ?? []);
    }
}
