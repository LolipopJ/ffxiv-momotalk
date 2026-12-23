using System.Net;
using System.Text;
using System.Text.Json;

namespace FFXIVMomoTalk.Chat;

internal sealed class GoogleTranslationProvider : ITranslationProvider, IDisposable
{
    private const int MaxGetUrlLength = 1800;
    private const string EndpointBase = "https://translate.googleapis.com/translate_a/single";
    private const string WarmUpEndpoint = "https://translate.googleapis.com/generate_204";

    private readonly HttpClient httpClient;

    public GoogleTranslationProvider(HttpMessageHandler? handler = null)
    {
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

    public TranslationProviderKind Kind => TranslationProviderKind.Google;

    public bool SupportsBatchTranslation => false;

    public async Task<IReadOnlyDictionary<long, TranslationEntry>> TranslateAsync(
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

        var targetLang = MapTargetLanguage(request.TargetLanguage);
        using var httpRequest = BuildRequest(cleaned, targetLang);
        using var response = await httpClient
            .SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, ct)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw CreateHttpError(response.StatusCode);

        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var entry = ParseResponse(body);
        return new Dictionary<long, TranslationEntry> { [anchor.Id] = entry };
    }

    public async Task WarmUpAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, WarmUpEndpoint);
        using var _ = await httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
    }

    public void Dispose() => httpClient.Dispose();

    internal static string MapTargetLanguage(string? targetLanguage) =>
        Loc.NormalizeLanguageCode(targetLanguage) switch
        {
            "zh-Hans" => "zh-CN",
            "zh-Hant" => "zh-TW",
            "ja" => "ja",
            "de" => "de",
            "fr" => "fr",
            _ => "en",
        };

    internal static TranslationEntry ParseResponse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
                throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));

            var segments = doc.RootElement[0];
            if (segments.ValueKind != JsonValueKind.Array)
                throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));

            var sb = new StringBuilder();
            var hasSegment = false;
            foreach (var segment in segments.EnumerateArray())
            {
                if (
                    segment.ValueKind == JsonValueKind.Array
                    && segment.GetArrayLength() > 0
                    && segment[0].ValueKind == JsonValueKind.String
                )
                {
                    sb.Append(segment[0].GetString());
                    hasSegment = true;
                }
            }

            if (!hasSegment)
                throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));

            string? detectedSource = null;
            if (doc.RootElement.GetArrayLength() > 2 && doc.RootElement[2].ValueKind == JsonValueKind.String)
                detectedSource = doc.RootElement[2].GetString();

            return new TranslationEntry(sb.ToString(), detectedSource);
        }
        catch (JsonException)
        {
            throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
        }
    }

    private static HttpRequestMessage BuildRequest(string text, string targetLang)
    {
        var queryPrefix = $"{EndpointBase}?client=gtx&sl=auto&tl={Uri.EscapeDataString(targetLang)}&dt=t";
        var getUrl = $"{queryPrefix}&q={Uri.EscapeDataString(text)}";
        if (getUrl.Length <= MaxGetUrlLength)
            return new HttpRequestMessage(HttpMethod.Get, getUrl);

        return new HttpRequestMessage(HttpMethod.Post, queryPrefix)
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("q", text)]),
        };
    }

    private static AiReplyService.AiRequestException CreateHttpError(HttpStatusCode statusCode) =>
        ChatTranslationService.CreateTraditionalHttpError(statusCode);
}
