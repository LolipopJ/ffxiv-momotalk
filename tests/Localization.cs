#!/usr/bin/env dotnet
// dotnet run --file tests/Localization.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Runtime.Loader;
using System.Text;

var pluginPath = Path.GetFullPath(args.Length == 0 ? "src/FFXIVMomoTalk/bin/Debug/FFXIVMomoTalk.dll" : args[0]);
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

var assembly = Assembly.LoadFrom(pluginPath);
var localization = assembly.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;
var selectLanguage = localization.GetMethod("SetLanguage")!.CreateDelegate<Action<string, string?>>();
var text = localization.GetMethod("Text")!.CreateDelegate<Func<string, string>>();
var reason = localization.GetMethod("Reason")!.CreateDelegate<Func<string, string>>();
var resources = new ResourceManager("FFXIVMomoTalk.Localization.Strings", assembly);
var english = ReadCatalog(CultureInfo.InvariantCulture);

foreach (
    var (culture, settings, appName) in new[]
    {
        ("en", "Settings", "MomoTalk"),
        ("ja", "設定", "モモトーク"),
        ("de", "Einstellungen", "MomoTalk"),
        ("fr", "Paramètres", "MomoTalk"),
        ("zh-Hans", "设置", "MomoTalk"),
        ("zh-Hant", "設定", "MomoTalk"),
    }
)
{
    if (culture != "en")
    {
        var catalog = ReadCatalog(CultureInfo.GetCultureInfo(culture));
        if (!english.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(catalog.Keys))
            throw new InvalidOperationException($"{culture} has missing or extra translations.");

        foreach (var (key, value) in catalog)
        {
            if (
                string.IsNullOrWhiteSpace(value)
                || CompositeFormat.Parse(value).MinimumArgumentCount
                    != CompositeFormat.Parse(english[key]).MinimumArgumentCount
            )
            {
                throw new InvalidOperationException($"{culture}/{key} has empty text or mismatched placeholders.");
            }
        }
    }

    selectLanguage(culture == "en" ? "ja" : "en", culture);
    CheckInterface(culture, settings, appName);
    if (!culture.StartsWith("zh", StringComparison.Ordinal))
    {
        selectLanguage(culture, null);
        CheckInterface(culture, settings, appName);
    }
}

const string savedReason = "TellRecipientBusy";
selectLanguage("en", "zh-Hans");
var chineseReason = reason(savedReason);
selectLanguage("en", null);
if (
    chineseReason == reason(savedReason)
    || reason(savedReason) == savedReason
    || reason("Native game error.") != "Native game error."
)
{
    throw new InvalidOperationException("Stored rejection reasons did not follow the language selection.");
}

foreach (var key in english.Keys)
{
    if (key.StartsWith("EggTag", StringComparison.Ordinal) || key.StartsWith("EggTip", StringComparison.Ordinal))
    {
        throw new InvalidOperationException($"Easter egg internal key '{key}' must not remain in Strings.*.resx.");
    }
}

foreach (
    var obsoleteKey in new[]
    {
        "IntegrationLodestoneDesc",
        "IntegrationFFLogsViewerDesc",
        "IntegrationTomestoneDesc",
        "ViewPartyFFLogs",
        "PlayerTrackNoteTooltip",
        "EditNote",
    }
)
{
    if (english.ContainsKey(obsoleteKey))
        throw new InvalidOperationException($"Obsolete localization key '{obsoleteKey}' must be removed.");
}

foreach (
    var requiredKey in new[]
    {
        "ViewFFLogs",
        "IntegrationFFLogsViewer",
        "IntegrationPlayerTrackFallbackNotes",
        "IntegrationPlayerTrackNameHistory",
        "CrossDcTravelConfirm",
    }
)
{
    if (!english.ContainsKey(requiredKey))
        throw new InvalidOperationException($"Missing required integration localization key '{requiredKey}'.");
}

foreach (
    var debugKey in new[]
    {
        "DebugWindowPresets",
        "DebugResetWideSize",
        "DebugResetNarrowSize",
        "DebugReplayIntro",
        "DebugScreenshotSection",
        "DebugScreenshotHint",
        "DebugOpenScreenshotsFolder",
        "DebugScreenshotSaved",
        "DebugScreenshotFailed",
        "DebugShowcaseMode",
        "DebugOpenShowcaseAvatars",
        "DebugRefreshShowcaseAvatars",
    }
)
{
    if (!english.ContainsKey(debugKey))
        throw new InvalidOperationException($"Missing required Debug localization key '{debugKey}'.");
}

var legacyJsonPath = Path.GetFullPath("src/Data/easter-egg-greetings.json");
if (File.Exists(legacyJsonPath))
    throw new InvalidOperationException("Temporary reference file src/Data/easter-egg-greetings.json must be removed.");

var greetingsType = assembly.GetType("FFXIVMomoTalk.Windows.ThemeEasterEggGreetings", throwOnError: true)!;
var hasAnyLines = greetingsType.GetMethod("HasAnyLines", BindingFlags.Static | BindingFlags.Public)!;
if ((bool)hasAnyLines.Invoke(null, ["phrenapates"])!)
    throw new InvalidOperationException("PhrenapatesTalk must stay completely silent with zero lines.");

foreach (
    var key in new[]
    {
        "arona",
        "plana",
        "kei-np0241",
        "kei-np0269",
        "yuuka-100kg",
        "doro",
        "elizabeth",
        "phoebe",
        "yuzusoft",
        "nameless-priests",
        "my-dearest-one",
        "aemeath",
    }
)
{
    if (!(bool)hasAnyLines.Invoke(null, [key])!)
        throw new InvalidOperationException($"Expected Easter egg theme '{key}' to declare greetings.");
}

var enumAllTexts = greetingsType.GetMethod("EnumerateAllLocalizedTexts", BindingFlags.Static | BindingFlags.Public)!;
var localizedCount = 0;
foreach (var entry in (IEnumerable)enumAllTexts.Invoke(null, null)!)
{
    localizedCount++;
    var entryType = entry.GetType();
    var isStatic = (bool)entryType.GetProperty("IsStatic")!.GetValue(entry)!;
    if (isStatic)
    {
        var staticText = (string?)entryType.GetProperty("StaticText")!.GetValue(entry);
        if (string.IsNullOrWhiteSpace(staticText))
            throw new InvalidOperationException("Static Easter egg text must not be empty.");
    }
    else
    {
        foreach (var propName in new[] { "En", "Ja", "ZhHans", "ZhHant" })
        {
            var val = (string)entryType.GetProperty(propName)!.GetValue(entry)!;
            if (string.IsNullOrWhiteSpace(val))
                throw new InvalidOperationException(
                    $"Missing non-empty {propName} text in code-embedded Easter egg copy."
                );
        }
    }
}
if (localizedCount == 0)
    throw new InvalidOperationException("Expected code-embedded Easter egg texts.");

var chineseGlyphs = (
    (string)localization.GetMethod("ChineseGlyphs", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, null)!
).ToHashSet();
var enumGlyphSources = greetingsType.GetMethod(
    "EnumerateChineseGlyphSources",
    BindingFlags.Static | BindingFlags.Public
)!;
foreach (string srcText in (IEnumerable)enumGlyphSources.Invoke(null, null)!)
{
    foreach (var ch in srcText)
    {
        if (ch >= '\u3000' && !chineseGlyphs.Contains(ch))
            throw new InvalidOperationException(
                $"Chinese glyph '{ch}' (U+{(int)ch:X4}) missing from Loc.ChineseGlyphs()."
            );
    }
}

Console.WriteLine(
    "Six catalogs, client language selection, overrides, stored rejection reasons, resx leak guard, 4-language theme copy, and Chinese glyphs passed."
);

void CheckInterface(string culture, string settings, string appName)
{
    if (text("Settings") != settings || text("AppName") != appName)
        throw new InvalidOperationException($"Selecting {culture} did not apply its catalog.");
}

Dictionary<string, string> ReadCatalog(CultureInfo culture) =>
    (
        resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
        ?? throw new InvalidOperationException($"Missing satellite catalog for {culture}.")
    )
        .Cast<DictionaryEntry>()
        .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
