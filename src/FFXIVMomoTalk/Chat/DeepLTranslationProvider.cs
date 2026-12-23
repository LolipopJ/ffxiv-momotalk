using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace FFXIVMomoTalk.Chat;

internal sealed class DeepLTranslationProvider : ITranslationProvider, IDisposable
{
    private const string FreeApiEndpoint = "https://api-free.deepl.com/v2/translate";
    private const string ProApiEndpoint = "https://api.deepl.com/v2/translate";
    private const string OneshotFreeEndpoint = "https://oneshot-free.www.deepl.com/v1/translate";
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    private const string LegacyVersionNoticePrefix = "You're using an older version of DeepL";

    private readonly Configuration config;
    private readonly HttpClient httpClient;

    public DeepLTranslationProvider(Configuration config, HttpMessageHandler? handler = null)
    {
        this.config = config;
        httpClient = new HttpClient(
            handler
                ?? new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false,
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(3),
                },
            disposeHandler: handler is null
        )
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 1024 * 1024,
        };
    }

    public TranslationProviderKind Kind => TranslationProviderKind.DeepL;

    public bool SupportsBatchTranslation => config.HasDeepLApiKey;

    public Task<IReadOnlyDictionary<long, TranslationEntry>> TranslateAsync(
        TranslationBatchRequest request,
        CancellationToken ct
    )
    {
        var apiKey = (request.DeepLApiKey ?? config.DeepLApiKey).Trim();
        return apiKey.Length > 0
            ? TranslateWithOfficialApiAsync(request, apiKey, ct)
            : TranslateWithOneshotAsync(request, ct);
    }

    public Task WarmUpAsync(CancellationToken ct) => WarmUpAsync(config.DeepLApiKey, ct);

    internal async Task WarmUpAsync(string? apiKeyOverride, CancellationToken ct)
    {
        var apiKey = (apiKeyOverride ?? string.Empty).Trim();
        var targetEndpoint = apiKey.Length > 0 ? ResolveOfficialApiEndpoint(apiKey) : OneshotFreeEndpoint;
        var warmUpUrl = new Uri(targetEndpoint).GetLeftPart(UriPartial.Authority) + "/";
        using var request = new HttpRequestMessage(HttpMethod.Head, warmUpUrl);
        using var _ = await httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
    }

    public void Dispose() => httpClient.Dispose();

    internal static string ResolveOfficialApiEndpoint(string trimmedApiKey) =>
        trimmedApiKey.EndsWith(":fx", StringComparison.OrdinalIgnoreCase) ? FreeApiEndpoint : ProApiEndpoint;

    internal static string MapOfficialTargetLanguage(string? targetLanguage) =>
        Loc.NormalizeLanguageCode(targetLanguage) switch
        {
            "zh-Hans" => "ZH-HANS",
            "zh-Hant" => "ZH-HANT",
            "ja" => "JA",
            "de" => "DE",
            "fr" => "FR",
            _ => "EN",
        };

    internal static string MapOneshotTargetLanguage(string? targetLanguage) =>
        Loc.NormalizeLanguageCode(targetLanguage) switch
        {
            "zh-Hans" => "zh-Hans",
            "zh-Hant" => "zh-Hant",
            "ja" => "ja",
            "de" => "de",
            "fr" => "fr",
            _ => "en",
        };

    private async Task<IReadOnlyDictionary<long, TranslationEntry>> TranslateWithOfficialApiAsync(
        TranslationBatchRequest request,
        string trimmedApiKey,
        CancellationToken ct
    )
    {
        var batch = ChatTranslationTextPreprocessor.PrepareTraditionalBatch(request.Messages, request.AnchorMessageId);
        if (batch.Length == 0)
            return new Dictionary<long, TranslationEntry>();

        var endpoint = ResolveOfficialApiEndpoint(trimmedApiKey);
        var targetLang = MapOfficialTargetLanguage(request.TargetLanguage);
        var payload = BuildTranslatePayload(batch.Select(item => item.Text).ToArray(), targetLang);

        AuthenticationHeaderValue authHeader;
        try
        {
            authHeader = new AuthenticationHeaderValue("DeepL-Auth-Key", trimmedApiKey);
        }
        catch (FormatException)
        {
            throw new AiReplyService.AiRequestException(new("AiInvalidApiKeyFormat"));
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        httpRequest.Headers.Authorization = authHeader;

        using var response = await httpClient
            .SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, ct)
            .ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw CreateOfficialHttpError(response.StatusCode, body, trimmedApiKey);

        return ParseTranslationsArray(body, batch);
    }

    private async Task<IReadOnlyDictionary<long, TranslationEntry>> TranslateWithOneshotAsync(
        TranslationBatchRequest request,
        CancellationToken ct
    )
    {
        var anchor = request.FindAnchorMessage();
        if (anchor is null)
            return new Dictionary<long, TranslationEntry>();

        var cleaned = ChatTranslationTextPreprocessor.PrepareForTraditionalTranslation(anchor.Body);
        if (string.IsNullOrWhiteSpace(cleaned))
            return new Dictionary<long, TranslationEntry>();

        var targetLang = MapOneshotTargetLanguage(request.TargetLanguage);
        var payload = BuildTranslatePayload([cleaned], targetLang);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, OneshotFreeEndpoint)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        httpRequest.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
        httpRequest.Headers.TryAddWithoutValidation("Origin", "https://www.deepl.com");
        httpRequest.Headers.TryAddWithoutValidation("Referer", "https://www.deepl.com/");

        using var response = await httpClient
            .SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, ct)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw CreateOneshotHttpError(response.StatusCode);

        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return ParseTranslationsArray(body, [(anchor, cleaned)], rejectLegacyVersionNotice: true);
    }

    internal static IReadOnlyDictionary<long, TranslationEntry> ParseTranslationsArray(
        string json,
        (ChatMessage Message, string Text)[] batch,
        bool rejectLegacyVersionNotice = false
    )
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (
                doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("translations", out var translations)
                || translations.ValueKind != JsonValueKind.Array
                || translations.GetArrayLength() != batch.Length
            )
            {
                throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
            }

            var results = new Dictionary<long, TranslationEntry>(batch.Length);
            for (var i = 0; i < batch.Length; i++)
            {
                var item = translations[i];
                if (
                    item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("text", out var textElement)
                    || textElement.ValueKind != JsonValueKind.String
                )
                {
                    throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
                }

                var text = textElement.GetString();
                if (
                    rejectLegacyVersionNotice
                    && text is not null
                    && text.StartsWith(LegacyVersionNoticePrefix, StringComparison.OrdinalIgnoreCase)
                )
                {
                    throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
                }

                string? detected = null;
                if (
                    item.TryGetProperty("detected_source_language", out var langElement)
                    && langElement.ValueKind == JsonValueKind.String
                )
                {
                    detected = langElement.GetString();
                }

                results[batch[i].Message.Id] = new TranslationEntry(text, detected);
            }

            return results;
        }
        catch (JsonException)
        {
            throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
        }
    }

    private static string BuildTranslatePayload(string[] texts, string targetLang)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WritePropertyName("text");
            writer.WriteStartArray();
            foreach (var text in texts)
                writer.WriteStringValue(text);
            writer.WriteEndArray();
            writer.WriteString("target_lang", targetLang);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static AiReplyService.AiRequestException CreateOfficialHttpError(
        HttpStatusCode statusCode,
        string body,
        string apiKey
    )
    {
        var code = (int)statusCode;
        var rawMessage = TryReadErrorMessage(body);
        var preview = code is 401 or 403 ? null : AiReplyService.RedactAndTruncateErrorPreview(rawMessage, apiKey);
        return code switch
        {
            429 or 456 => new AiReplyService.AiRequestException(new("TranslationRateLimit"), preview),
            401 or 403 => new AiReplyService.AiRequestException(new("TranslationAuthError", code)),
            _ => new AiReplyService.AiRequestException(new("TranslationHttpError", code), preview),
        };
    }

    private static string? TryReadErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body) || !body.TrimStart().StartsWith('{'))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (
                doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("message", out var msg)
                && msg.ValueKind == JsonValueKind.String
            )
            {
                return msg.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static AiReplyService.AiRequestException CreateOneshotHttpError(HttpStatusCode statusCode) =>
        ChatTranslationService.CreateTraditionalHttpError(statusCode);
}
