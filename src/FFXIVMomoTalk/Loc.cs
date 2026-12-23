using System.Collections;
using System.Globalization;
using System.Resources;

namespace FFXIVMomoTalk;

internal static class Loc
{
    private static readonly ResourceManager Resources = new("FFXIVMomoTalk.Localization.Strings", typeof(Loc).Assembly);

    public static IReadOnlyList<(string Code, string Name)> Languages { get; } =
    [
        ("en", "English"),
        ("ja", "日本語"),
        ("de", "Deutsch"),
        ("fr", "Français"),
        ("zh-Hans", "简体中文"),
        ("zh-Hant", "繁體中文"),
    ];

    private static volatile CultureInfo culture = CultureInfo.GetCultureInfo("en");

    public static CultureInfo Culture
    {
        get => culture;
        private set => culture = value;
    }

    public static string NormalizeLanguageCode(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
            return Culture.Name;

        var trimmed = languageCode.Trim();
        foreach (var (code, _) in Languages)
        {
            if (StringComparer.OrdinalIgnoreCase.Equals(code, trimmed))
                return code;
        }

        return trimmed;
    }

    public static bool IsSameLanguage(string? left, string? right) =>
        StringComparer.OrdinalIgnoreCase.Equals(NormalizeLanguageCode(left), NormalizeLanguageCode(right));

    public static string PromptLanguageName(string? languageCode) =>
        NormalizeLanguageCode(languageCode) switch
        {
            "en" => "English",
            "ja" => "Japanese",
            "de" => "German",
            "fr" => "French",
            "zh-Hans" => "Simplified Chinese",
            "zh-Hant" => "Traditional Chinese",
            var code => CultureInfo.GetCultureInfo(code).EnglishName,
        };

    public static void SetLanguage(string clientLanguage, string? selectedLanguage)
    {
        string? resolvedSelected = null;
        if (!string.IsNullOrWhiteSpace(selectedLanguage))
        {
            var normalized = NormalizeLanguageCode(selectedLanguage);
            if (Languages.Any(language => language.Code == normalized))
                resolvedSelected = normalized;
        }

        var code = resolvedSelected ?? clientLanguage;
        Culture = CultureInfo.GetCultureInfo(code);
    }

    public static string TempName(Chat.ConversationDescriptor chat)
    {
        var current = Culture;
        var label = TextFor(current, chat.Key.Kind == Chat.ConversationKind.TempParty ? "TempParty" : "TempAlliance");
        var start = DateTimeOffset.FromUnixTimeMilliseconds(chat.StartedAt).LocalDateTime;
        if (chat.EndedAt == 0)
            return FormatFor(current, "TempActive", label, start);
        var end = DateTimeOffset.FromUnixTimeMilliseconds(chat.EndedAt).LocalDateTime;
        return start.Date == end.Date
            ? FormatFor(current, "TempEndedSameDay", label, start, end)
            : FormatFor(current, "TempEnded", label, start, end);
    }

    public static string Text(string key) => TextFor(Culture, key);

    public static string TextFor(CultureInfo culture, string key) =>
        Resources.GetString(key, culture)
        ?? throw new MissingManifestResourceException($"Missing translation for '{key}'.");

    public static string Format(string key, params object[] arguments) => FormatFor(Culture, key, arguments);

    private static string FormatFor(CultureInfo culture, string key, params object[] arguments) =>
        string.Format(culture, TextFor(culture, key), arguments);

    // Saved rejection reasons may contain text supplied by the game or recorded before localization.
    public static string Reason(string reason) => Resources.GetString(reason, Culture) ?? reason;

    public static string ChineseGlyphs()
    {
        var text = Languages
            .Where(language => language.Code.StartsWith("zh-", StringComparison.Ordinal))
            .SelectMany(language =>
                Resources
                    .GetResourceSet(CultureInfo.GetCultureInfo(language.Code), true, false)!
                    .Cast<DictionaryEntry>()
                    .Select(entry => (string)entry.Value!)
            );
        var sources = text.Concat(Languages.Select(language => language.Name))
            .Concat(Windows.ThemeEasterEggGreetings.EnumerateChineseGlyphSources());
#if DEBUG
        sources = sources.Concat(global::FFXIVMomoTalk.Debug.ShowcaseDataset.EnumerateChineseGlyphSources());
#endif
        return new string(
            sources.SelectMany(value => value).Where(character => character >= '\u3000').Distinct().ToArray()
        );
    }
}
