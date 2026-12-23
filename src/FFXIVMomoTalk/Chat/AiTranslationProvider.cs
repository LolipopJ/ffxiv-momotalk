using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FFXIVMomoTalk.Chat;

internal sealed class AiTranslationProvider(Configuration config, AiReplyService aiReply) : ITranslationProvider
{
    private static readonly JsonSerializerOptions PromptJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public TranslationProviderKind Kind => TranslationProviderKind.Ai;

    public bool SupportsBatchTranslation => true;

    public async Task<IReadOnlyDictionary<long, TranslationEntry>> TranslateAsync(
        TranslationBatchRequest request,
        CancellationToken ct
    )
    {
        var endpoint = request.LlmEndpoint ?? config.LlmEndpoint;
        var apiKey = request.LlmApiKey ?? config.LlmApiKey;
        var model = request.LlmModel ?? config.LlmModel;
        if (!AiReplyService.TryBuildCompletionsUri(endpoint, out var endpointUri) || endpointUri is null)
            throw new AiReplyService.AiRequestException(new("AiInvalidEndpoint"));

        var systemPrompt = BuildTranslationSystemPrompt(request.TargetLanguage);
        var userPrompt = BuildTranslationUserPrompt(
            request.Conversation,
            request.ChannelTag,
            request.Messages,
            request.TargetLanguage
        );

        var rawContent = await aiReply
            .RequestCompletionAsync(endpointUri, apiKey, model, systemPrompt, userPrompt, ct)
            .ConfigureAwait(false);

        if (
            !AiTranslationParser.TryParse(rawContent, request.Messages, out var parsed)
            || !parsed.ContainsKey(request.AnchorMessageId)
        )
        {
            throw new AiReplyService.AiRequestException(new("AiNoTranslations"));
        }

        var entries = new Dictionary<long, TranslationEntry>(parsed.Count);
        foreach (var (id, translation) in parsed)
            entries[id] = new TranslationEntry(translation);

        return entries;
    }

    internal static string BuildTranslationSystemPrompt(string? targetLanguageCode)
    {
        var targetLanguageName = Loc.PromptLanguageName(targetLanguageCode);
        return $$"""
            You are a translator for FINAL FANTASY XIV in-game chat messages.
            Translate each message naturally and concisely into {{targetLanguageName}}, using surrounding messages and speaker context to resolve omitted subjects, pronouns, FFXIV terms, slang, and tone.

            Mandatory output format constraints (always follow):
            - Return ONLY valid JSON in the exact shape: {"translations": [{"id": 1, "translation": "..."}]}.
            - Include one entry for each input message id.
            - Preserve line breaks inside multi-line messages when appropriate, and do not add markdown, speaker prefixes, timestamps, or commentary.
            - If a message is already written purely in {{targetLanguageName}} and needs no translation, set "translation" to null.
            - Do not include extra JSON keys outside "translations", "id", and "translation".
            """;
    }

    internal static string BuildTranslationUserPrompt(
        ConversationDescriptor conversation,
        string channelTag,
        IReadOnlyList<ChatMessage> messages,
        string? targetLanguageCode
    )
    {
        var targetLanguageName = Loc.PromptLanguageName(targetLanguageCode);
        var channelType = conversation.Key.Kind switch
        {
            ConversationKind.Tell => "Tell (Private Message)",
            ConversationKind.FreeCompany => "Free Company",
            ConversationKind.Linkshell => "Linkshell",
            ConversationKind.CrossWorldLinkshell => "Cross-World Linkshell",
            ConversationKind.Static => "Static Party",
            ConversationKind.TempParty => "Party",
            ConversationKind.TempAlliance => "Alliance",
            _ => "Chat",
        };

        var targetName =
            conversation.Key.Kind == ConversationKind.Tell && !string.IsNullOrWhiteSpace(conversation.WorldName)
                ? $"{conversation.DisplayName} ({conversation.WorldName})"
            : string.IsNullOrWhiteSpace(channelTag) ? conversation.DisplayName
            : $"{conversation.DisplayName} [{channelTag}]";

        var payload = new TranslationPromptItem[messages.Count];
        for (var i = 0; i < messages.Count; i++)
        {
            var message = messages[i];
            var speaker =
                message.Outgoing ? "You"
                : !string.IsNullOrWhiteSpace(message.Sender.Name) ? message.Sender.Name
                : conversation.DisplayName;
            payload[i] = new TranslationPromptItem(i + 1, speaker, message.Body);
        }

        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"Channel: {channelType}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Conversation: {targetName}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Target language: {targetLanguageName}");
        sb.AppendLine();
        sb.AppendLine("Messages to translate (oldest to newest):");
        sb.Append(JsonSerializer.Serialize(payload, PromptJsonOptions));
        return sb.ToString();
    }

    private sealed record TranslationPromptItem(
        [property: JsonPropertyName("id")] int Id,
        [property: JsonPropertyName("speaker")] string Speaker,
        [property: JsonPropertyName("text")] string Text
    );
}
