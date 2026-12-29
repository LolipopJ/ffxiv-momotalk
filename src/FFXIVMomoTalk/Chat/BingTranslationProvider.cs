using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FFXIVMomoTalk.Chat;

internal sealed partial class BingTranslationProvider : ITranslationProvider, IDisposable
{
    private const string TranslatorPageEndpoint = "https://www.bing.com/translator";
    private const string DefaultIid = "translator.5023";
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    private static readonly TimeSpan ExpirySafetyMargin = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan FallbackSessionLifetime = TimeSpan.FromMinutes(10);

    private readonly HttpClient httpClient;
    private readonly CookieContainer? ownedCookies;
    private readonly SemaphoreSlim sessionGate = new(1, 1);
    private readonly Func<DateTimeOffset> utcNow;
    private volatile BingWebSession? cachedSession;
    private volatile bool disposed;

    public BingTranslationProvider(HttpMessageHandler? handler = null, Func<DateTimeOffset>? utcNow = null)
    {
        this.utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        if (handler is null)
            ownedCookies = new CookieContainer();
        httpClient = new HttpClient(
            handler
                ?? new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = true,
                    CookieContainer = ownedCookies!,
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(3),
                },
            disposeHandler: handler is null
        )
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 2 * 1024 * 1024,
        };
    }

    public TranslationProviderKind Kind => TranslationProviderKind.Bing;

    public bool SupportsBatchTranslation => false;

    public async Task<IReadOnlyDictionary<long, TranslationEntry>> TranslateAsync(
        TranslationBatchRequest request,
        CancellationToken ct
    )
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        var anchor = request.FindAnchorMessage();
        if (anchor is null)
            return new Dictionary<long, TranslationEntry>();

        var cleaned = ChatTranslationTextPreprocessor.PrepareForTraditionalTranslation(anchor.Body);
        if (string.IsNullOrWhiteSpace(cleaned))
            return new Dictionary<long, TranslationEntry>();

        var targetLang = MapTargetLanguage(request.TargetLanguage);
        var session = await GetValidSessionAsync(ct).ConfigureAwait(false);
        var (statusCode, body) = await SendTranslateAsync(cleaned, targetLang, session, ct).ConfigureAwait(false);

        if (ShouldRefreshAndRetry(statusCode, body))
        {
            session = await RefreshSessionAfterFailureAsync(session, ct).ConfigureAwait(false);
            (statusCode, body) = await SendTranslateAsync(cleaned, targetLang, session, ct).ConfigureAwait(false);
        }

        if ((int)statusCode < 200 || (int)statusCode >= 300)
            throw CreateHttpError(statusCode);

        if (TryReadJsonErrorStatusCode(body, out var jsonStatusCode))
            throw CreateHttpError((HttpStatusCode)jsonStatusCode);

        var entry = ParseResponse(body);
        return new Dictionary<long, TranslationEntry> { [anchor.Id] = entry };
    }

    public async Task WarmUpAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        _ = await GetValidSessionAsync(ct).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        cachedSession = null;
        httpClient.Dispose();
        sessionGate.Dispose();
    }

    internal static string MapTargetLanguage(string? targetLanguage) =>
        Loc.NormalizeLanguageCode(targetLanguage) switch
        {
            "zh-Hans" => "zh-Hans",
            "zh-Hant" => "zh-Hant",
            "ja" => "ja",
            "de" => "de",
            "fr" => "fr",
            _ => "en",
        };

    internal static BingWebSession ParseSessionFromHtml(string html, string origin, DateTimeOffset now)
    {
        var igMatch = IgRegex().Match(html);
        var abuseMatch = AbusePreventionRegex().Match(html);
        if (!igMatch.Success || !abuseMatch.Success)
            throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));

        var ig = igMatch.Groups[1].Value;
        var iidMatch = IidRegex().Match(html);
        var iid = iidMatch.Success ? iidMatch.Groups[1].Value : DefaultIid;
        var key = abuseMatch.Groups[1].Value;
        var token = abuseMatch.Groups[2].Value;
        var minLifetimeMs = (long)ExpirySafetyMargin.TotalMilliseconds + 30_000;
        var expiry =
            long.TryParse(abuseMatch.Groups[3].Value, out var lifetimeMs) && lifetimeMs > 0
                ? now.AddMilliseconds(Math.Clamp(lifetimeMs, minLifetimeMs, 3_600_000))
                : now + FallbackSessionLifetime;

        return new BingWebSession(origin, ig, iid, key, token, expiry);
    }

    internal static TranslationEntry ParseResponse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
                throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));

            var item = doc.RootElement[0];
            if (
                item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("translations", out var translations)
                || translations.ValueKind != JsonValueKind.Array
                || translations.GetArrayLength() == 0
            )
            {
                throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
            }

            var first = translations[0];
            if (
                first.ValueKind != JsonValueKind.Object
                || !first.TryGetProperty("text", out var textElement)
                || textElement.ValueKind != JsonValueKind.String
            )
            {
                throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
            }

            string? detected = null;
            if (
                item.TryGetProperty("detectedLanguage", out var detectedElement)
                && detectedElement.ValueKind == JsonValueKind.Object
                && detectedElement.TryGetProperty("language", out var langElement)
                && langElement.ValueKind == JsonValueKind.String
            )
            {
                detected = langElement.GetString();
            }

            return new TranslationEntry(textElement.GetString(), detected);
        }
        catch (JsonException)
        {
            throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
        }
    }

    private async Task<BingWebSession> GetValidSessionAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var current = cachedSession;
        if (current is not null && utcNow() + ExpirySafetyMargin < current.ExpiryUtc)
            return current;

        await sessionGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            current = cachedSession;
            if (current is not null && utcNow() + ExpirySafetyMargin < current.ExpiryUtc)
                return current;

            var refreshed = await FetchSessionAsync(ct).ConfigureAwait(false);
            cachedSession = refreshed;
            return refreshed;
        }
        finally
        {
            sessionGate.Release();
        }
    }

    private async Task<BingWebSession> RefreshSessionAfterFailureAsync(
        BingWebSession failedSession,
        CancellationToken ct
    )
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        await sessionGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var current = cachedSession;
            if (
                current is not null
                && !string.Equals(current.Token, failedSession.Token, StringComparison.Ordinal)
                && utcNow() + ExpirySafetyMargin < current.ExpiryUtc
            )
            {
                return current;
            }

            if (current is not null && string.Equals(current.Token, failedSession.Token, StringComparison.Ordinal))
            {
                cachedSession = null;
                ExpireOwnedCookies();
            }

            var refreshed = await FetchSessionAsync(ct).ConfigureAwait(false);
            cachedSession = refreshed;
            return refreshed;
        }
        finally
        {
            sessionGate.Release();
        }
    }

    private void ExpireOwnedCookies()
    {
        if (ownedCookies is null)
            return;

        foreach (Cookie cookie in ownedCookies.GetAllCookies())
            cookie.Expired = true;
    }

    private async Task<BingWebSession> FetchSessionAsync(CancellationToken ct)
    {
        var uri = new Uri(TranslatorPageEndpoint);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
            request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");

            using var response = await httpClient
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, ct)
                .ConfigureAwait(false);

            if (
                (int)response.StatusCode is >= 300 and < 400
                && response.Headers.Location is { } location
                && attempt == 0
            )
            {
                var redirected = location.IsAbsoluteUri ? location : new Uri(uri, location);
                if (
                    redirected.Scheme == Uri.UriSchemeHttps
                    && (
                        redirected.Host.Equals("bing.com", StringComparison.OrdinalIgnoreCase)
                        || redirected.Host.EndsWith(".bing.com", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    uri = redirected;
                    continue;
                }
            }

            if (!response.IsSuccessStatusCode)
                throw CreateHttpError(response.StatusCode);

            var html = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var origin = uri.GetLeftPart(UriPartial.Authority);
            return ParseSessionFromHtml(html, origin, utcNow());
        }

        throw new AiReplyService.AiRequestException(new("TranslationInvalidResponse"));
    }

    private async Task<(HttpStatusCode StatusCode, string Body)> SendTranslateAsync(
        string text,
        string targetLang,
        BingWebSession session,
        CancellationToken ct
    )
    {
        var endpoint =
            $"{session.Origin}/ttranslatev3?isVertical=1&IG={Uri.EscapeDataString(session.Ig)}&IID={Uri.EscapeDataString(session.Iid)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new FormUrlEncodedContent([
                new KeyValuePair<string, string>("fromLang", "auto-detect"),
                new KeyValuePair<string, string>("to", targetLang),
                new KeyValuePair<string, string>("text", text),
                new KeyValuePair<string, string>("token", session.Token),
                new KeyValuePair<string, string>("key", session.Key),
            ]),
        };
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
        request.Headers.TryAddWithoutValidation("Origin", session.Origin);
        request.Headers.TryAddWithoutValidation("Referer", $"{session.Origin}/translator");
        request.Headers.TryAddWithoutValidation("Accept", "*/*");
        request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
        request.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");

        using var response = await httpClient
            .SendAsync(request, HttpCompletionOption.ResponseContentRead, ct)
            .ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return (response.StatusCode, body);
    }

    private static bool ShouldRefreshAndRetry(HttpStatusCode statusCode, string body)
    {
        if (statusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return true;

        return statusCode == HttpStatusCode.OK
            && TryReadJsonErrorStatusCode(body, out var jsonStatusCode)
            && jsonStatusCode is 205 or 401 or 403;
    }

    private static bool TryReadJsonErrorStatusCode(string body, out int statusCode)
    {
        statusCode = 0;
        if (!body.TrimStart().StartsWith('{'))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (
                doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("statusCode", out var codeElement)
                && codeElement.ValueKind == JsonValueKind.Number
                && codeElement.TryGetInt32(out var code)
                && code is < 200 or >= 300
            )
            {
                statusCode = code;
                return true;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static AiReplyService.AiRequestException CreateHttpError(HttpStatusCode statusCode) =>
        ChatTranslationService.CreateTraditionalHttpError(statusCode);

    [GeneratedRegex("IG:\"([A-Za-z0-9]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex IgRegex();

    [GeneratedRegex("data-iid=\"([^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex IidRegex();

    [GeneratedRegex(
        "params_AbusePreventionHelper\\s*=\\s*\\[(\\d+),\"([^\"]+)\",(\\d+)\\]",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex AbusePreventionRegex();

    internal sealed record BingWebSession(
        string Origin,
        string Ig,
        string Iid,
        string Key,
        string Token,
        DateTimeOffset ExpiryUtc
    );
}
