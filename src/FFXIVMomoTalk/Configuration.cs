using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Dalamud.Configuration;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Integrations;
using FFXIVMomoTalk.Migrations.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FFXIVMomoTalk;

[Serializable]
public sealed class AiReplyExample : IAiReplyExample
{
    public string Context { get; set; } = string.Empty;

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> Replies { get; set; } = [string.Empty];

    IReadOnlyList<string> IAiReplyExample.Replies => Replies;
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public const int CurrentVersion = 2;
    public const int MaxCustomExamples = 10;
    public const int MaxExampleReplies = 3;

    public const int DefaultContextWindowMinutes = 10;
    public const int MinContextWindowMinutes = 1;
    public const int MaxContextWindowMinutes = 1440;

    public const int DefaultContextMaxMessages = 100;
    public const int MinContextMaxMessages = 1;
    public const int MaxContextMaxMessages = 500;

    public const int DefaultContextMinMessages = 5;
    public const int MinContextMinMessages = 0;
    public const int MaxContextMinMessages = 500;

    public const int DefaultEdgeDockHandleOpacity = 100;
    public const int MinEdgeDockHandleOpacity = 0;
    public const int MaxEdgeDockHandleOpacity = 100;
    public const string TraditionalEngineNone = "none";
    public const string TraditionalEngineGoogle = "google";
    public const string TraditionalEngineBing = "bing";
    public const string TraditionalEngineDeepL = "deepl";
    private static readonly TimeSpan FilterRegexTimeout = TimeSpan.FromMilliseconds(50);

    private string? uiLanguage;
    private string llmEndpoint = string.Empty;
    private string llmApiKey = string.Empty;
    private string llmModel = string.Empty;
    private string theme = FFXIVMomoTalk.Windows.ChatVisuals.Themes[0].Key;
    private string? activeEasterEgg;
#if DEBUG
    private string? debugNextEasterEgg;
#endif
    private List<string> unlockedEasterEggs = [];
    private List<string> unseenEasterEggs = [];
    private Dictionary<string, string> easterEggHolidaySeenDates = new(StringComparer.Ordinal);
    private string? llmTranslationLanguage;
    private string traditionalTranslationEngine = TraditionalEngineGoogle;
    private string deepLApiKey = string.Empty;
    private AiReplyPreset? llmPreset = AiReplyPresets.Default;
    private string llmCustomPrompt = AiReplyPresets.DefaultPrompt;
    private int llmContextWindowMinutes = DefaultContextWindowMinutes;
    private int llmContextMaxMessages = DefaultContextMaxMessages;
    private int llmContextMinMessages = DefaultContextMinMessages;
    private int edgeDockHandleOpacity = DefaultEdgeDockHandleOpacity;
    private CompiledRegexFilter senderFilter = CompiledRegexFilter.Empty;
    private CompiledRegexFilter messageFilter = CompiledRegexFilter.Empty;
    private IntegrationConfig integrations = new();

    public static readonly int[] TempRetentionOptions = [90, 30, 14, 7, 3, 0];

    public int TempConversationRetentionDays
    {
        get;
        set =>
            field = value switch
            {
                <= 0 => 0,
                <= 3 => 3,
                <= 7 => 7,
                <= 14 => 14,
                <= 30 => 30,
                _ => 90,
            };
    } = 30;

    public int Version { get; set; } = CurrentVersion;

    public string? UiLanguage
    {
        get => uiLanguage;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                uiLanguage = null;
                return;
            }

            var normalized = Loc.NormalizeLanguageCode(value);
            uiLanguage = Loc.Languages.Any(language => language.Code == normalized) ? normalized : null;
        }
    }

    public string Theme
    {
        get => theme;
        set => theme = FFXIVMomoTalk.Windows.ChatVisuals.NormalizeThemeKey(value);
    }

    public string? ActiveEasterEgg
    {
        get => activeEasterEgg;
        set => activeEasterEgg = FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(value);
    }

#if DEBUG
    public string? DebugNextEasterEgg
    {
        get => debugNextEasterEgg;
        set => debugNextEasterEgg = FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(value);
    }

    public bool DebugForceAliceTrueEnding { get; set; }
#endif

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> UnlockedEasterEggs
    {
        get => unlockedEasterEggs;
        set
        {
            unlockedEasterEggs = [];
            if (value is null)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in value)
            {
                if (
                    FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(item) is { AlwaysUnlocked: false } egg
                    && seen.Add(egg.Key)
                )
                    unlockedEasterEggs.Add(egg.Key);
            }
        }
    }

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> UnseenEasterEggs
    {
        get => unseenEasterEggs;
        set
        {
            unseenEasterEggs = [];
            if (value is null)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in value)
            {
                if (
                    FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(item) is { AlwaysUnlocked: false } egg
                    && seen.Add(egg.Key)
                )
                    unseenEasterEggs.Add(egg.Key);
            }
        }
    }

    internal bool IsEasterEggUnlocked(string key) =>
        FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(key) is { } egg
        && (egg.AlwaysUnlocked || unlockedEasterEggs.Contains(egg.Key));

    internal bool IsEasterEggUnseen(string key) =>
        FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(key) is { AlwaysUnlocked: false } egg
        && unlockedEasterEggs.Contains(egg.Key)
        && unseenEasterEggs.Contains(egg.Key);

    internal bool MarkEasterEggSeen(string key) =>
        FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is { } normalized
        && unseenEasterEggs.Remove(normalized);

    internal bool UnlockEasterEgg(string key)
    {
        if (FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(key) is not { } egg)
            return false;

        var changed = false;
        if (!egg.AlwaysUnlocked && !unlockedEasterEggs.Contains(egg.Key))
        {
            unlockedEasterEggs.Add(egg.Key);
            if (!unseenEasterEggs.Contains(egg.Key))
                unseenEasterEggs.Add(egg.Key);
            changed = true;
        }

        foreach (var companionKey in egg.CompanionUnlockKeys)
        {
            if (
                FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(companionKey) is { AlwaysUnlocked: false } companion
                && !unlockedEasterEggs.Contains(companion.Key)
            )
            {
                unlockedEasterEggs.Add(companion.Key);
                if (!unseenEasterEggs.Contains(companion.Key))
                    unseenEasterEggs.Add(companion.Key);
                changed = true;
            }
        }

        return changed;
    }

    internal void ClearUnlockedEasterEggs()
    {
        unlockedEasterEggs.Clear();
        unseenEasterEggs.Clear();
        activeEasterEgg = null;
    }

    private void PruneUnseenEasterEggs() => unseenEasterEggs.RemoveAll(key => !unlockedEasterEggs.Contains(key));

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public Dictionary<string, string> EasterEggHolidaySeenDates
    {
        get => easterEggHolidaySeenDates;
        set
        {
            easterEggHolidaySeenDates = new Dictionary<string, string>(StringComparer.Ordinal);
            if (value is null)
                return;

            foreach (var (rawKey, rawDate) in value)
            {
                if (
                    FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(rawKey) is { } key
                    && DateOnly.TryParseExact(
                        rawDate,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var date
                    )
                )
                {
                    easterEggHolidaySeenDates[key] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
            }
        }
    }

    internal bool HasSeenHolidayOrSpecialToday(string? key, DateOnly today)
    {
        if (FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is not { } normalized)
            return false;

        if (!easterEggHolidaySeenDates.TryGetValue(normalized, out var recorded))
            return false;

        return string.Equals(
            recorded,
            today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            StringComparison.Ordinal
        );
    }

    internal bool MarkHolidayOrSpecialSeenToday(string? key, DateOnly today)
    {
        var changed = PruneExpiredEasterEggHolidayDates(today);
        if (FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is not { } normalized)
            return changed;

        var todayText = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (
            easterEggHolidaySeenDates.TryGetValue(normalized, out var existing)
            && string.Equals(existing, todayText, StringComparison.Ordinal)
        )
        {
            return changed;
        }

        easterEggHolidaySeenDates[normalized] = todayText;
        return true;
    }

    internal bool PruneExpiredEasterEggHolidayDates(DateOnly today)
    {
        if (easterEggHolidaySeenDates.Count == 0)
            return false;

        var todayText = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        List<string>? toRemove = null;
        foreach (var (key, value) in easterEggHolidaySeenDates)
        {
            if (
                FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is null
                || !string.Equals(value, todayText, StringComparison.Ordinal)
            )
            {
                (toRemove ??= []).Add(key);
            }
        }

        if (toRemove is null)
            return false;

        foreach (var key in toRemove)
            easterEggHolidaySeenDates.Remove(key);

        return true;
    }

    internal bool ClearEasterEggHolidaySeenDates()
    {
        if (easterEggHolidaySeenDates.Count == 0)
            return false;

        easterEggHolidaySeenDates.Clear();
        return true;
    }

    public bool ShowFloatingEntry { get; set; } = true;

    public bool ShowIntroAnimation { get; set; } = true;

    public bool ShowClickEffects { get; set; } = true;

    public bool EnableEdgeAutoHide { get; set; } = true;

    public int EdgeDockHandleOpacity
    {
        get => edgeDockHandleOpacity;
        set => edgeDockHandleOpacity = Math.Clamp(value, MinEdgeDockHandleOpacity, MaxEdgeDockHandleOpacity);
    }

    public bool ShowSelfAvatar { get; set; }

    public bool ShowFriendAnniversaries { get; set; } = true;

    public IntegrationConfig Integrations
    {
        get => integrations;
        set => integrations = value ?? new IntegrationConfig();
    }

    public float? EntryOffsetX { get; set; }

    public float? EntryOffsetY { get; set; }

    public string SenderFilterRegex
    {
        get => senderFilter.Pattern;
        set
        {
            var pattern = value ?? string.Empty;
            if (!string.Equals(senderFilter.Pattern, pattern, StringComparison.Ordinal))
                senderFilter = CompiledRegexFilter.Create(pattern);
        }
    }

    public string MessageFilterRegex
    {
        get => messageFilter.Pattern;
        set
        {
            var pattern = value ?? string.Empty;
            if (!string.Equals(messageFilter.Pattern, pattern, StringComparison.Ordinal))
                messageFilter = CompiledRegexFilter.Create(pattern);
        }
    }

    [JsonIgnore]
    internal Regex? CompiledSenderFilterRegex => senderFilter.Regex;

    [JsonIgnore]
    internal string? SenderFilterRegexError => senderFilter.Error;

    [JsonIgnore]
    internal Regex? CompiledMessageFilterRegex => messageFilter.Regex;

    [JsonIgnore]
    internal string? MessageFilterRegexError => messageFilter.Error;

    public string LlmEndpoint
    {
        get => llmEndpoint;
        set => llmEndpoint = value ?? string.Empty;
    }

    public string LlmApiKey
    {
        get => llmApiKey;
        set => llmApiKey = value ?? string.Empty;
    }

    public string LlmModel
    {
        get => llmModel;
        set => llmModel = value ?? string.Empty;
    }

    public string? LlmTranslationLanguage
    {
        get => llmTranslationLanguage;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                llmTranslationLanguage = null;
                return;
            }

            var normalized = Loc.NormalizeLanguageCode(value);
            llmTranslationLanguage = Loc.Languages.Any(language => language.Code == normalized) ? normalized : null;
        }
    }

    public string TraditionalTranslationEngine
    {
        get => traditionalTranslationEngine;
        set => traditionalTranslationEngine = NormalizeTraditionalTranslationEngine(value);
    }

    public string DeepLApiKey
    {
        get => deepLApiKey;
        set => deepLApiKey = value ?? string.Empty;
    }

    public bool EnableAiTranslation { get; set; } = true;

    public string LlmPromptPreset
    {
        get => llmPreset?.Id ?? AiReplyPresets.CustomId;
        set =>
            llmPreset = value == AiReplyPresets.CustomId ? null : AiReplyPresets.Find(value) ?? AiReplyPresets.Default;
    }

    public string LlmCustomPrompt
    {
        get => llmCustomPrompt;
        set => llmCustomPrompt = value ?? string.Empty;
    }

    public List<AiReplyExample> LlmCustomExamples { get; set; } = [];

    public int LlmContextWindowMinutes
    {
        get => llmContextWindowMinutes;
        set => llmContextWindowMinutes = Math.Clamp(value, MinContextWindowMinutes, MaxContextWindowMinutes);
    }

    public int LlmContextMaxMessages
    {
        get => llmContextMaxMessages;
        set => llmContextMaxMessages = Math.Clamp(value, MinContextMaxMessages, MaxContextMaxMessages);
    }

    public int LlmContextMinMessages
    {
        get => llmContextMinMessages;
        set => llmContextMinMessages = Math.Clamp(value, MinContextMinMessages, MaxContextMinMessages);
    }

    [JsonIgnore]
    public bool IsAiReplyConfigured =>
        !string.IsNullOrWhiteSpace(LlmEndpoint)
        && !string.IsNullOrWhiteSpace(LlmApiKey)
        && !string.IsNullOrWhiteSpace(LlmModel);

    [JsonIgnore]
    public bool IsAiTranslationEnabled => IsAiReplyConfigured && EnableAiTranslation;

    [JsonIgnore]
    public bool HasDeepLApiKey => !string.IsNullOrWhiteSpace(DeepLApiKey);

    internal static string NormalizeTraditionalTranslationEngine(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return TraditionalEngineGoogle;

        return value.Trim().ToLowerInvariant() switch
        {
            TraditionalEngineNone => TraditionalEngineNone,
            TraditionalEngineGoogle => TraditionalEngineGoogle,
            TraditionalEngineBing => TraditionalEngineBing,
            TraditionalEngineDeepL => TraditionalEngineDeepL,
            _ => TraditionalEngineGoogle,
        };
    }

    [JsonIgnore]
    public string EffectiveTranslationLanguage =>
        string.IsNullOrWhiteSpace(LlmTranslationLanguage)
            ? Loc.NormalizeLanguageCode(Loc.Culture.Name)
            : LlmTranslationLanguage;

    [JsonIgnore]
    public bool IsCustomPreset => llmPreset is null;

    [JsonIgnore]
    public string EffectiveLlmPrompt =>
        llmPreset?.Prompt
        ?? (string.IsNullOrWhiteSpace(LlmCustomPrompt) ? AiReplyPresets.DefaultPrompt : LlmCustomPrompt);

    [JsonIgnore]
    public IReadOnlyList<IAiReplyExample> EffectiveLlmExamples =>
        llmPreset is { } preset ? preset.Examples : LlmCustomExamples;

    [JsonIgnore]
    public bool PreserveExistingFile { get; private set; }

    [JsonIgnore]
    public Vector2? EntryPosition
    {
        get => EntryOffsetX is { } x && EntryOffsetY is { } y ? new Vector2(x, y) : null;
        set
        {
            EntryOffsetX = value?.X;
            EntryOffsetY = value?.Y;
        }
    }

    public void CopyPresetToCustom(string presetId)
    {
        if (AiReplyPresets.Find(presetId) is not { } preset)
            return;

        LlmCustomPrompt = preset.Prompt;
        LlmCustomExamples = preset
            .Examples.Select(example => new AiReplyExample
            {
                Context = example.Context,
                Replies = [.. example.Replies],
            })
            .ToList();
        LlmPromptPreset = AiReplyPresets.CustomId;
    }

    private bool HasValidExamples() =>
        LlmCustomExamples is { Count: <= MaxCustomExamples }
        && LlmCustomExamples.All(example =>
            example is { Context: not null, Replies.Count: >= 1 and <= MaxExampleReplies }
            && example.Replies.All(reply => reply is not null)
        );

    internal static Configuration DeserializeCurrent(JObject json)
    {
        var serializer = new JsonSerializer { MetadataPropertyHandling = MetadataPropertyHandling.Ignore };
        if (
            json.ToObject<Configuration>(serializer) is not { Version: CurrentVersion } config
            || !config.HasValidExamples()
        )
        {
            throw new JsonSerializationException("Settings do not match the current configuration.");
        }

        config.LlmContextMinMessages = Math.Min(config.LlmContextMinMessages, config.LlmContextMaxMessages);
        config.PruneUnseenEasterEggs();
        config.PruneExpiredEasterEggHolidayDates(DateOnly.FromDateTime(DateTime.Now));
        return config;
    }

    public static Configuration Load(IDalamudPluginInterface pluginInterface, IPluginLog log) =>
        Load(pluginInterface, log, replaceFile: null);

    internal static Configuration Load(
        IDalamudPluginInterface pluginInterface,
        IPluginLog log,
        Action<string, string>? replaceFile
    )
    {
        var file = pluginInterface.ConfigFile;
        if (!file.Exists)
            return new Configuration();

        long? version = null;
        var step = "read version";
        try
        {
            using var reader = new JsonTextReader(new StringReader(File.ReadAllText(file.FullName)));
            var json = new JsonSerializer
            {
                DateParseHandling = DateParseHandling.None,
                CheckAdditionalContent = true,
            }.Deserialize<JObject>(reader);
            if (json?[nameof(Version)] is { Type: JTokenType.Integer } versionToken)
                version = versionToken.Value<long>();

            if (version == 1)
                return V1ToV2.Migrate(file.FullName, json!, log, replaceFile)
                    ?? new Configuration { PreserveExistingFile = true };

            if (version == CurrentVersion)
            {
                step = "deserialize and validate settings";
                return DeserializeCurrent(json!);
            }

            log.Error(
                "Configuration version check failed (source {SourceVersion}, target v{TargetVersion}). The existing file was preserved.",
                version?.ToString(CultureInfo.InvariantCulture) ?? "unknown",
                CurrentVersion
            );
        }
        catch (Exception exception)
        {
            log.Error(
                "Configuration {Step} failed (source {SourceVersion}, target v{TargetVersion}, {ErrorType}). The existing file was preserved.",
                step,
                version?.ToString(CultureInfo.InvariantCulture) ?? "unknown",
                CurrentVersion,
                exception.GetType().Name
            );
        }

        return new Configuration { PreserveExistingFile = true };
    }

    public void Save(IDalamudPluginInterface pluginInterface)
    {
        if (PreserveExistingFile)
            return;

        pluginInterface.SavePluginConfig(this);
    }

    private sealed record CompiledRegexFilter(string Pattern, Regex? Regex, string? Error)
    {
        public static CompiledRegexFilter Empty { get; } = new(string.Empty, null, null);

        public static CompiledRegexFilter Create(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                return new CompiledRegexFilter(pattern, null, null);

            try
            {
                return new CompiledRegexFilter(
                    pattern,
                    new Regex(pattern, RegexOptions.CultureInvariant, FilterRegexTimeout),
                    null
                );
            }
            catch (ArgumentException exception)
            {
                return new CompiledRegexFilter(pattern, null, exception.Message);
            }
        }
    }
}
