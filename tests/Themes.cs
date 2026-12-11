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

var roll = eggsType.GetMethod("RollForTheme", BindingFlags.Static | BindingFlags.Public)!;
var rollOnOpen = eggsType.GetMethod("RollOnOpen", BindingFlags.Static | BindingFlags.Public)!;
var themeEnum = plugin.GetType("FFXIVMomoTalk.Windows.MomoThemeId", throwOnError: true)!;
var yuzuId = Enum.Parse(themeEnum, "Yuzu");
var momoiId = Enum.Parse(themeEnum, "Momoi");
var midoriId = Enum.Parse(themeEnum, "Midori");
var getForTheme = eggsType.GetMethod("GetForTheme", BindingFlags.Static | BindingFlags.Public)!;
Check(roll.Invoke(null, [yuzuId, 0.001, 0, 0.001]) is null, "Roll >= 0.1% should not trigger at min chance.");
Check(roll.Invoke(null, [yuzuId, 0.0005, 0, 0.001]) is not null, "Roll < 0.1% on Yuzu should trigger at min chance.");
Check(roll.Invoke(null, [yuzuId, 0.01, 0, 0.01]) is null, "Roll >= 1% should not trigger at max chance.");
Check(roll.Invoke(null, [yuzuId, 0.005, 0, 0.01]) is not null, "Roll < 1% on Yuzu should trigger at max chance.");

string? EggKey(object? egg) => egg?.GetType().GetProperty("Key")?.GetValue(egg) as string;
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
var phoebeEgg = findEgg.Invoke(null, ["phoebe"])!;
var getTagText = phoebeEgg.GetType().GetMethod("GetTagText", BindingFlags.Instance | BindingFlags.Public)!;
Check((string)getTagText.Invoke(phoebeEgg, null)! == "菲比啾比", "PhoebeTalk tag should display 菲比啾比.");
Check(
    EggKey(roll.Invoke(null, [momoiId, 0.0005, 0, 0.01])) == "doro"
        && EggKey(roll.Invoke(null, [momoiId, 0.0005, 1, 0.01])) == "elizabeth"
        && EggKey(roll.Invoke(null, [momoiId, 0.0005, 2, 0.01])) == "phoebe",
    "Momoi should roll doro, elizabeth, and phoebe."
);
Check(
    EggKey(roll.Invoke(null, [midoriId, 0.0005, 0, 0.01])) == "doro"
        && EggKey(roll.Invoke(null, [midoriId, 0.0005, 1, 0.01])) == "elizabeth"
        && EggKey(roll.Invoke(null, [midoriId, 0.0005, 2, 0.01])) == "phoebe",
    "Midori should roll doro, elizabeth, and phoebe."
);
Check(
    EggKey(rollOnOpen.Invoke(null, [momoiId, 0.0005, 0, 0.001])) == "doro",
    "Momoi [0, 0.1%) should roll shared theme Easter egg at 0s."
);
Check(
    EggKey(rollOnOpen.Invoke(null, [midoriId, 0.0005, 2, 0.001])) == "phoebe",
    "Midori [0, 0.1%) should roll shared theme Easter egg at 0s."
);
Check(
    EggKey(rollOnOpen.Invoke(null, [momoiId, 0.0015, 0, 0.001])) == "arona",
    "Momoi [0.1%, 0.2%) should roll Arona at 0s."
);
Check(
    EggKey(rollOnOpen.Invoke(null, [momoiId, 0.0025, 0, 0.001])) == "plana",
    "Momoi [0.2%, 0.3%) should roll Plana at 0s."
);
Check(rollOnOpen.Invoke(null, [momoiId, 0.003, 0, 0.001]) is null, "Momoi >= 0.3% should not roll at 0s.");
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
var arisId = Enum.Parse(themeEnum, "Aris");
Check(
    roll.Invoke(null, [arisId, 0.0005, 0, 0.001]) is null,
    "Always-unlocked Aris Easter eggs should not consume random Aris rolls."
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
Console.WriteLine(
    "All 6 themes, 12 off/on sprites, 13 Easter eggs, 48 bonus sprites + 8 scene assets + Aemeath spritesheet, palettes, animations, and config normalization passed."
);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
