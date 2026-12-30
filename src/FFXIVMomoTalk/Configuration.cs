using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Dalamud.Configuration;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Integrations;

namespace FFXIVMomoTalk;

public sealed class AiReplyExample : IAiReplyExample
{
    public string Context { get; set; } = string.Empty;

    public List<string> Replies { get; set; } = [string.Empty];

    IReadOnlyList<string> IAiReplyExample.Replies => Replies;
}

public sealed partial class Configuration : IPluginConfiguration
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
    public System.Numerics.Vector2? EntryPosition
    {
        get => EntryOffsetX is { } x && EntryOffsetY is { } y ? new System.Numerics.Vector2(x, y) : null;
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

    internal void ResetToDefaults()
    {
        Version = CurrentVersion;
        TempConversationRetentionDays = 30;
        UiLanguage = null;
        Theme = FFXIVMomoTalk.Windows.ChatVisuals.Themes[0].Key;
        ClearUnlockedEasterEggs();
        ClearEasterEggHolidaySeenDates();
        ShowFloatingEntry = true;
        ShowIntroAnimation = true;
        ShowClickEffects = true;
        EnableEdgeAutoHide = true;
        EdgeDockHandleOpacity = DefaultEdgeDockHandleOpacity;
        ShowSelfAvatar = false;
        ShowFriendAnniversaries = true;
        integrations.ResetToDefaults();
        EntryOffsetX = null;
        EntryOffsetY = null;
        SenderFilterRegex = string.Empty;
        MessageFilterRegex = string.Empty;
        LlmEndpoint = string.Empty;
        LlmApiKey = string.Empty;
        LlmModel = string.Empty;
        LlmTranslationLanguage = null;
        TraditionalTranslationEngine = TraditionalEngineGoogle;
        DeepLApiKey = string.Empty;
        EnableAiTranslation = true;
        LlmPromptPreset = AiReplyPresets.DefaultId;
        LlmCustomPrompt = AiReplyPresets.DefaultPrompt;
        LlmCustomExamples = [];
        LlmContextWindowMinutes = DefaultContextWindowMinutes;
        LlmContextMaxMessages = DefaultContextMaxMessages;
        LlmContextMinMessages = DefaultContextMinMessages;
        PreserveExistingFile = false;
    }

    private bool HasValidExamples() =>
        LlmCustomExamples is { Count: <= MaxCustomExamples }
        && LlmCustomExamples.All(example =>
            example is { Context: not null, Replies.Count: >= 1 and <= MaxExampleReplies }
            && example.Replies.All(reply => reply is not null)
        );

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
