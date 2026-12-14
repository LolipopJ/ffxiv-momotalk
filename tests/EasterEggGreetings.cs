#!/usr/bin/env dotnet
// dotnet run --file tests/EasterEggGreetings.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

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
var greetingsType = plugin.GetType("FFXIVMomoTalk.Windows.ThemeEasterEggGreetings", throwOnError: true)!;
var timeSlotEnum = plugin.GetType("FFXIVMomoTalk.Windows.EasterEggTimeSlot", throwOnError: true)!;
var holidayEnum = plugin.GetType("FFXIVMomoTalk.Windows.EasterEggHolidayKind", throwOnError: true)!;
var specialEnum = plugin.GetType("FFXIVMomoTalk.Windows.EasterEggSpecialDateKind", throwOnError: true)!;
var locType = plugin.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;
var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;

var getTimeSlot = greetingsType.GetMethod("GetTimeSlot", BindingFlags.Static | BindingFlags.Public)!;
var getHoliday = greetingsType.GetMethod("GetHoliday", BindingFlags.Static | BindingFlags.Public)!;
var getSpecialDate = greetingsType.GetMethod("GetSpecialDate", BindingFlags.Static | BindingFlags.Public)!;
var resolveMethod = greetingsType.GetMethod("Resolve", BindingFlags.Static | BindingFlags.Public)!;
var setLanguage = locType.GetMethod("SetLanguage", BindingFlags.Static | BindingFlags.Public)!;

object Slot(string name) => Enum.Parse(timeSlotEnum, name);
object Holiday(string name) => Enum.Parse(holidayEnum, name);
object Special(string name) => Enum.Parse(specialEnum, name);

// 1. Time slot boundaries
foreach (
    var (hour, expected) in new[]
    {
        (0, "LateNight"),
        (4, "LateNight"),
        (5, "Morning"),
        (11, "Morning"),
        (12, "Afternoon"),
        (17, "Afternoon"),
        (18, "Evening"),
        (22, "Evening"),
        (23, "LateNight"),
    }
)
{
    var actual = getTimeSlot.Invoke(null, [new DateTime(2026, 6, 15, hour, 30, 0)])!;
    Check(Equals(actual, Slot(expected)), $"Hour {hour} should map to {expected}, got {actual}.");
}

// 2. Gregorian and Lunar New Year holidays
Check(Equals(getHoliday.Invoke(null, [new DateTime(2026, 1, 1)]), Holiday("NewYear")), "Jan 1 should be NewYear.");
Check(
    Equals(getHoliday.Invoke(null, [new DateTime(2026, 2, 14)]), Holiday("Valentines")),
    "Feb 14 should be Valentines."
);
Check(
    Equals(getHoliday.Invoke(null, [new DateTime(2026, 4, 1)]), Holiday("AprilFools")),
    "Apr 1 should be AprilFools."
);
Check(
    Equals(getHoliday.Invoke(null, [new DateTime(2026, 10, 31)]), Holiday("Halloween")),
    "Oct 31 should be Halloween."
);
Check(
    Equals(getHoliday.Invoke(null, [new DateTime(2026, 12, 25)]), Holiday("Christmas")),
    "Dec 25 should be Christmas."
);
Check(
    Equals(getHoliday.Invoke(null, [new DateTime(2025, 1, 29)]), Holiday("LunarNewYear")),
    "2025-01-29 should be LunarNewYear."
);
Check(
    Equals(getHoliday.Invoke(null, [new DateTime(2026, 2, 17)]), Holiday("LunarNewYear")),
    "2026-02-17 should be LunarNewYear."
);
Check(Equals(getHoliday.Invoke(null, [new DateTime(2026, 6, 15)]), Holiday("None")), "Normal date should be None.");

// 3. Character special dates
Check(
    Equals(getSpecialDate.Invoke(null, ["yuuka-100kg", new DateTime(2026, 2, 1)]), Special("MonthBoundary")),
    "Yuuka day 1 should be MonthBoundary."
);
Check(
    Equals(getSpecialDate.Invoke(null, ["yuuka-100kg", new DateTime(2024, 2, 29)]), Special("MonthBoundary")),
    "Yuuka leap-year Feb 29 should be MonthBoundary."
);
Check(
    Equals(getSpecialDate.Invoke(null, ["yuuka-100kg", new DateTime(2026, 2, 28)]), Special("MonthBoundary")),
    "Yuuka Feb 28 should be MonthBoundary."
);
Check(
    Equals(getSpecialDate.Invoke(null, ["yuuka-100kg", new DateTime(2026, 6, 15)]), Special("None")),
    "Yuuka mid-month should be None."
);
Check(
    Equals(getSpecialDate.Invoke(null, ["arona", new DateTime(2026, 2, 4)]), Special("SchaleAnniversary")),
    "Arona Feb 4 should be SchaleAnniversary."
);
Check(
    Equals(getSpecialDate.Invoke(null, ["plana", new DateTime(2026, 2, 4)]), Special("SchaleAnniversary")),
    "Plana Feb 4 should be SchaleAnniversary."
);

// 4. First-seen holiday 100% guarantee, repeat 35% probability, and missing-holiday fallback
var alwaysHighRng = new FixedUnitRandom(0.99);
var alwaysLowRng = new FixedUnitRandom(0.01);

var unseenXmas = ResolveGreeting(
    "arona",
    "FFXIVMomoTalk.Assets.bonus.arona_spr_00.png",
    new DateTime(2026, 12, 25, 14, 0, 0),
    false,
    alwaysHighRng
);
Check(
    unseenXmas.TriggeredFirst && unseenXmas.UsedHoliday && unseenXmas.Tag("en") == "Merry Christmas!",
    "Unseen configured holiday must trigger at 100%."
);

var repeatHigh = ResolveGreeting(
    "arona",
    "FFXIVMomoTalk.Assets.bonus.arona_spr_00.png",
    new DateTime(2026, 12, 25, 14, 0, 0),
    true,
    alwaysHighRng
);
Check(!repeatHigh.TriggeredFirst && !repeatHigh.UsedHoliday, "High roll after seen holiday must skip repeat.");

var repeatLow = ResolveGreeting(
    "arona",
    "FFXIVMomoTalk.Assets.bonus.arona_spr_00.png",
    new DateTime(2026, 12, 25, 14, 0, 0),
    true,
    alwaysLowRng
);
Check(
    !repeatLow.TriggeredFirst && repeatLow.UsedHoliday && repeatLow.Tag("en") == "Merry Christmas!",
    "Low roll after seen holiday must repeat."
);

var unseenSpecial = ResolveGreeting(
    "yuuka-100kg",
    "FFXIVMomoTalk.Assets.bonus.yuuka-100kg.png",
    new DateTime(2026, 6, 1, 14, 0, 0),
    false,
    alwaysHighRng
);
Check(
    unseenSpecial.TriggeredFirst
        && unseenSpecial.UsedHoliday
        && unseenSpecial.Tag("en") == "Time for a review meeting.",
    "Unseen Yuuka month boundary must trigger at 100%."
);

var doroXmas = ResolveGreeting(
    "doro",
    "FFXIVMomoTalk.Assets.bonus.doro.png",
    new DateTime(2026, 12, 25, 14, 0, 0),
    false,
    alwaysHighRng
);
Check(
    !doroXmas.TriggeredFirst && !doroXmas.UsedHoliday && doroXmas.HasLine,
    "Doro without Christmas lines should safely fall back."
);

var elizabethMidYear = ResolveGreeting(
    "elizabeth",
    "FFXIVMomoTalk.Assets.bonus.elizabeth.jpg",
    new DateTime(2026, 6, 15, 14, 0, 0),
    false,
    alwaysLowRng
);
Check(!elizabethMidYear.HasLine, "Elizabeth on non-New-Year date should cleanly return no line.");

var elizabethNewYear = ResolveGreeting(
    "elizabeth",
    "FFXIVMomoTalk.Assets.bonus.elizabeth.jpg",
    new DateTime(2026, 1, 1, 14, 0, 0),
    false,
    alwaysHighRng
);
Check(
    elizabethNewYear.HasLine && elizabethNewYear.Tag("ja") == "あけおめ",
    "Elizabeth on Jan 1 should display New Year placard."
);

// 5. LateNight probability threshold (45% vs 28%)
var lateNightEdge = ResolveGreeting(
    "arona",
    "FFXIVMomoTalk.Assets.bonus.arona_spr_00.png",
    new DateTime(2026, 6, 15, 23, 30, 0),
    true,
    new FixedUnitRandom(0.40)
);
Check(
    lateNightEdge.Tag("en") == "Take care of your health!",
    "0.40 roll in LateNight (< 0.45) should pick LateNight line."
);

var morningEdge = ResolveGreeting(
    "arona",
    "FFXIVMomoTalk.Assets.bonus.arona_spr_00.png",
    new DateTime(2026, 6, 15, 9, 0, 0),
    true,
    new FixedUnitRandom(0.40)
);
Check(morningEdge.Tag("en") == "Welcome, Sensei.", "0.40 roll in Morning (>= 0.28) should fall back to sprite pool.");

// 6. Phrenapates complete silence across all conditions
foreach (
    var dt in new[]
    {
        new DateTime(2026, 1, 1, 0, 0, 0),
        new DateTime(2026, 2, 4, 23, 30, 0),
        new DateTime(2026, 12, 25, 14, 0, 0),
    }
)
{
    var res = ResolveGreeting("phrenapates", "FFXIVMomoTalk.Assets.bonus.phrenapates.png", dt, false, alwaysLowRng);
    Check(!res.HasLine && !res.TriggeredFirst, "PhrenapatesTalk must always stay silent.");
}

// 7. All 25 multi-sprite stems + interaction overrides
var expectedMultiSpriteCounts = new Dictionary<string, int>
{
    ["arona"] = 7,
    ["plana"] = 7,
    ["kei-np0241"] = 5,
    ["kei-np0269"] = 6,
};
var eggsType = plugin.GetType("FFXIVMomoTalk.Windows.ThemeEasterEggs", throwOnError: true)!;
var findEgg = eggsType.GetMethod("Find", BindingFlags.Static | BindingFlags.Public)!;
var seenMultiTags = new HashSet<string>(StringComparer.Ordinal);
var totalMultiSprites = 0;
foreach (var (key, expectedCount) in expectedMultiSpriteCounts)
{
    var egg = findEgg.Invoke(null, [key])!;
    var icons = (System.Collections.IList)egg.GetType().GetProperty("IconResourceNames")!.GetValue(egg)!;
    Check(icons.Count == expectedCount, $"{key} should have {expectedCount} sprites.");
    foreach (string icon in icons)
    {
        totalMultiSprites++;
        var res = ResolveGreeting(key, icon, new DateTime(2026, 6, 15, 14, 0, 0), true, alwaysHighRng);
        Check(res.HasLine, $"Sprite {icon} should resolve a greeting.");
        seenMultiTags.Add($"{key}:{res.Tag("en")}");
    }
}
Check(totalMultiSprites == 25, $"Expected 25 multi-sprite icons, counted {totalMultiSprites}.");
Check(seenMultiTags.Count == 25, "All 25 multi-sprite icons should map to distinct sprite-specific tags.");

var keiCry = ResolveGreeting(
    "kei-np0241",
    "FFXIVMomoTalk.Assets.bonus.NP0241_spr_17.png",
    new DateTime(2026, 6, 15, 14, 0, 0),
    true,
    alwaysHighRng
);
Check(
    keiCry.Tag("en") == "先生を殺して私も死にます！！"
        && keiCry.Tag("zh-Hans") == "先生を殺して私も死にます！！"
        && keiCry.Tooltip("ja") == "これも全部、あなたたちのせいですから！"
        && keiCry.Tooltip("zh-Hans") == "这一切全都是你们的错！"
        && keiCry.Tooltip("de") == "Because this is all your fault!!",
    "NP0241_spr_17 should keep static tag and 4-language CommonSkill tooltip with en fallback."
);

var keiTickle = ResolveGreeting(
    "kei-np0269",
    "FFXIVMomoTalk.Assets.bonus.NP0269_spr_17.png",
    new DateTime(2026, 6, 15, 14, 0, 0),
    true,
    alwaysHighRng,
    interactionKey: "tickle"
);
Check(keiTickle.Tooltip("zh-Hans") == "看招，挠痒痒攻击！！", "Kei tickle interaction should resolve tickle line.");

var aronaRainbow = ResolveGreeting(
    "arona",
    "FFXIVMomoTalk.Assets.bonus.arona_spr_00.png",
    new DateTime(2026, 6, 15, 14, 0, 0),
    true,
    alwaysHighRng,
    interactionKey: "gachaRainbow"
);
Check(aronaRainbow.Tag("ja") == "特別なプレゼントです！", "Arona rainbow interaction should resolve rainbow line.");

// 8. AliceTalk and AemeathTalk code-embedded copy + de/fr fallback to en
var aliceRes = ResolveGreeting("my-dearest-one", null, new DateTime(2026, 6, 15, 14, 0, 0), false, alwaysLowRng);
Check(
    aliceRes.Tag("zh-Hans") == "我心爱的爱丽丝，在哪里？"
        && aliceRes.Tag("zh-Hant") == "我心愛的愛麗絲，在哪裡？"
        && aliceRes.Tag("ja") == "愛しのアリス、どこにいるの？"
        && aliceRes.Tag("en") == "Where is my dearest Alice?"
        && aliceRes.Tag("de") == "Where is my dearest Alice?"
        && aliceRes.Tag("fr") == "Where is my dearest Alice?",
    "AliceTalk top-bar tag should support 4 languages and fall back to en for de/fr."
);
var aemeathRes = ResolveGreeting("aemeath", null, new DateTime(2026, 6, 15, 14, 0, 0), false, alwaysLowRng);
Check(
    aemeathRes.Tag("zh-Hans") == "爱弥斯在网上就是爹"
        && aemeathRes.Tag("zh-Hant") == "愛彌斯在網上就是爹"
        && aemeathRes.Tag("ja") == "ネットではエイメスが最強"
        && aemeathRes.Tag("en") == "Aemeath rules the internet"
        && aemeathRes.Tag("de") == "Aemeath rules the internet"
        && aemeathRes.Tag("fr") == "Aemeath rules the internet",
    "AemeathTalk top-bar tag should support 4 languages and fall back to en for de/fr."
);

// 9. Configuration v2 backward compatibility & seen-date pruning
var deserializeCurrent = configType.GetMethod("DeserializeCurrent", BindingFlags.Static | BindingFlags.NonPublic)!;
var jObjectParse = deserializeCurrent
    .GetParameters()[0]
    .ParameterType.GetMethod("Parse", BindingFlags.Static | BindingFlags.Public, [typeof(string)])!;
var legacyV2 = jObjectParse.Invoke(null, ["""{"Version":2,"Theme":"momoi","UnlockedEasterEggs":["arona"]}"""])!;
dynamic cfgLegacy = deserializeCurrent.Invoke(null, [legacyV2])!;
Check(
    cfgLegacy.Version == 2 && cfgLegacy.EasterEggHolidaySeenDates.Count == 0,
    "Legacy v2 config without EasterEggHolidaySeenDates must load cleanly."
);

var today = DateOnly.FromDateTime(DateTime.Now);
var todayStr = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
var staleStr = today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
var withDatesJson = JsonSerializer.Serialize(
    new
    {
        Version = 2,
        Theme = "momoi",
        EasterEggHolidaySeenDates = new Dictionary<string, string>
        {
            ["Arona"] = todayStr,
            ["plana"] = staleStr,
            ["unknown-theme"] = todayStr,
            ["yuuka-100kg"] = "not-a-date",
        },
    }
);
var withDates = jObjectParse.Invoke(null, [withDatesJson])!;
dynamic cfgDates = deserializeCurrent.Invoke(null, [withDates])!;
Check(
    cfgDates.EasterEggHolidaySeenDates.Count == 1 && cfgDates.EasterEggHolidaySeenDates["arona"] == todayStr,
    "Loaded v2 config should normalize valid keys and prune stale/unknown/invalid holiday dates."
);

var hasSeenToday = configType.GetMethod(
    "HasSeenHolidayOrSpecialToday",
    BindingFlags.Instance | BindingFlags.NonPublic
)!;
var markSeenToday = configType.GetMethod(
    "MarkHolidayOrSpecialSeenToday",
    BindingFlags.Instance | BindingFlags.NonPublic
)!;
var clearSeenToday = configType.GetMethod(
    "ClearEasterEggHolidaySeenDates",
    BindingFlags.Instance | BindingFlags.NonPublic
)!;

Check((bool)hasSeenToday.Invoke((object)cfgDates, ["arona", today])!, "Arona should report seen today.");
Check(
    !(bool)hasSeenToday.Invoke((object)cfgDates, ["plana", today])!,
    "Expired Plana record should not report seen today."
);
Check((bool)markSeenToday.Invoke((object)cfgDates, ["Plana", today])!, "Marking Plana seen today should return true.");
Check((bool)hasSeenToday.Invoke((object)cfgDates, ["plana", today])!, "Plana should report seen after marking.");
Check((bool)clearSeenToday.Invoke((object)cfgDates, null)!, "Clearing non-empty seen dates should return true.");
Check(
    !(bool)hasSeenToday.Invoke((object)cfgDates, ["arona", today])!,
    "Arona should no longer report seen after clear."
);

// 10. Plana lead-in blink and character-by-character typewriter progression
var effectsType = plugin.GetType("FFXIVMomoTalk.Windows.ThemeEasterEggEffects", throwOnError: true)!;
var effectStateType = plugin.GetType("FFXIVMomoTalk.Windows.EasterEggHeaderEffectState", throwOnError: true)!;
var formatHeaderTagText = effectsType.GetMethod("FormatHeaderTagText", BindingFlags.Static | BindingFlags.Public)!;
var decodeElapsedField = effectStateType.GetField("TagDecodeElapsed", BindingFlags.Instance | BindingFlags.Public)!;
const string planaSample = "Connection confirmed.";
string FormatPlanaAt(float elapsed)
{
    var stateBox = Activator.CreateInstance(effectStateType)!;
    decodeElapsedField.SetValue(stateBox, elapsed);
    return (string)formatHeaderTagText.Invoke(null, [stateBox, "plana", planaSample, 0.0])!;
}

Check(
    FormatPlanaAt(0.05f) == "_" && FormatPlanaAt(0.20f) == "_",
    "Plana tag should show underscore during initial cursor blink lead-in."
);
var midEarly = FormatPlanaAt(0.40f);
var midLate = FormatPlanaAt(0.55f);
Check(
    midEarly.EndsWith('_')
        && midLate.EndsWith('_')
        && midEarly.Length > 1
        && midLate.Length > midEarly.Length
        && midLate.Length < planaSample.Length + 1
        && planaSample.StartsWith(midEarly[..^1], StringComparison.Ordinal)
        && planaSample.StartsWith(midLate[..^1], StringComparison.Ordinal),
    $"Plana tag should progressively type characters with trailing underscore ({midEarly} -> {midLate})."
);
Check(
    FormatPlanaAt(1.50f) == planaSample,
    "Plana tag should settle cleanly to final text without trailing underscore."
);

Console.WriteLine(
    "Time slots, Gregorian/Lunar holidays, special dates, first-seen/repeat rules, 25 sprite mappings, Phrenapates silence, 4-lang fallback, and v2 config pruning passed."
);

(
    bool HasLine,
    bool TriggeredFirst,
    bool UsedHoliday,
    Func<string, string> Tag,
    Func<string, string?> Tooltip
) ResolveGreeting(
    string key,
    string? sprite,
    DateTime localNow,
    bool seenToday,
    Random rng,
    string? interactionKey = null
)
{
    var res = resolveMethod.Invoke(
        null,
        [key, sprite, localNow, seenToday, rng, null, null, null, null, interactionKey, false]
    )!;
    var resType = res.GetType();
    var line = resType.GetProperty("Line")!.GetValue(res);
    var triggered = (bool)resType.GetProperty("TriggeredFirstHolidayOrSpecialToday")!.GetValue(res)!;
    var used = (bool)resType.GetProperty("UsedHolidayOrSpecial")!.GetValue(res)!;
    if (line is null)
        return (false, triggered, used, _ => string.Empty, _ => null);

    var lineType = line.GetType();
    var tagObj = lineType.GetProperty("Tag")!.GetValue(line)!;
    var tipObj = lineType.GetProperty("Tooltip")!.GetValue(line);
    var resolveText = tagObj.GetType().GetMethod("Resolve", BindingFlags.Instance | BindingFlags.Public)!;
    string TagFn(string lang)
    {
        setLanguage.Invoke(null, ["en", lang]);
        return (string)resolveText.Invoke(tagObj, [null])!;
    }
    string? TipFn(string lang)
    {
        if (tipObj is null)
            return null;
        setLanguage.Invoke(null, ["en", lang]);
        return (string)resolveText.Invoke(tipObj, [null])!;
    }

    return (true, triggered, used, TagFn, TipFn);
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

file sealed class FixedUnitRandom(double unit) : Random
{
    public override double NextDouble() => unit;

    public override int Next(int maxValue) => 0;
}
