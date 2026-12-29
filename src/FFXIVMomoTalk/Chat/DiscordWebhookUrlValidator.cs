using System.Text.RegularExpressions;

namespace FFXIVMomoTalk.Chat;

internal static partial class DiscordWebhookUrlValidator
{
    public const int DefaultMaxErrorLength = 140;

    public static bool TryValidate(string? rawUrl, out Uri? uri, out string? errorKey)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            errorKey = "DiscordWebhookUrlRequired";
            return false;
        }

        foreach (var ch in rawUrl)
        {
            if (char.IsControl(ch))
            {
                errorKey = "DiscordWebhookUrlInvalid";
                return false;
            }
        }

        var trimmed = rawUrl.Trim();
        foreach (var ch in trimmed)
        {
            if (char.IsWhiteSpace(ch))
            {
                errorKey = "DiscordWebhookUrlInvalid";
                return false;
            }
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) || string.IsNullOrWhiteSpace(parsed.Host))
        {
            errorKey = "DiscordWebhookUrlInvalid";
            return false;
        }

        if (parsed.Scheme != Uri.UriSchemeHttps && !(parsed.Scheme == Uri.UriSchemeHttp && parsed.IsLoopback))
        {
            errorKey = "DiscordWebhookUrlInvalid";
            return false;
        }

        uri = parsed;
        errorKey = null;
        return true;
    }

    public static string BuildBucketKey(Uri uri)
    {
        var scheme = uri.Scheme.ToLowerInvariant();
        var host = (string.IsNullOrEmpty(uri.IdnHost) ? uri.Host : uri.IdnHost).ToLowerInvariant();
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
        var path = uri.AbsolutePath;
        if (path.Length > 1)
            path = path.TrimEnd('/');

        var query = CanonicalizeQuery(uri.Query);
        return query.Length == 0 ? $"{scheme}://{host}{port}{path}" : $"{scheme}://{host}{port}{path}?{query}";
    }

    public static string FormatSafeHostSummary(Uri uri)
    {
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
        return $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}{port}";
    }

    public static string RedactWebhookSecret(string? text, string? webhookUrl = null)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sanitized = text;
        if (!string.IsNullOrWhiteSpace(webhookUrl))
        {
            var trimmed = webhookUrl.Trim();
            sanitized = ReplaceIgnoreCase(sanitized, trimmed, "[redacted]");
            sanitized = ReplaceIgnoreCase(sanitized, Uri.EscapeDataString(trimmed), "[redacted]");

            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed))
            {
                var withoutQuery = parsed.GetLeftPart(UriPartial.Path);
                if (withoutQuery.Length > 0)
                {
                    sanitized = ReplaceIgnoreCase(sanitized, withoutQuery, "[redacted]");
                    sanitized = ReplaceIgnoreCase(sanitized, Uri.EscapeDataString(withoutQuery), "[redacted]");
                }

                var segments = parsed.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length > 0)
                {
                    var tail = segments[^1];
                    if (tail.Length >= 16)
                    {
                        sanitized = sanitized.Replace(tail, "[redacted]", StringComparison.Ordinal);
                        sanitized = sanitized.Replace(
                            Uri.EscapeDataString(tail),
                            "[redacted]",
                            StringComparison.Ordinal
                        );
                    }
                }
            }
        }

        sanitized = WebhookPathTokenRegex().Replace(sanitized, "$1[redacted]");
        sanitized = QuerySecretRegex().Replace(sanitized, "$1[redacted]");
        return sanitized;
    }

    public static string? RedactAndTruncate(
        string? text,
        string? webhookUrl = null,
        int maxLength = DefaultMaxErrorLength
    )
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var redacted = RedactWebhookSecret(text, webhookUrl);
        var collapsed = CollapseWhitespace(redacted);
        if (collapsed.Length == 0)
            return null;

        if (maxLength <= 0 || collapsed.Length <= maxLength)
            return collapsed;

        if (maxLength <= 3)
            return collapsed[..maxLength];

        var cut = maxLength - 3;
        if (cut > 0 && char.IsHighSurrogate(collapsed[cut - 1]))
            cut--;

        return cut <= 0 ? "..." : collapsed[..cut].TrimEnd() + "...";
    }

    private static string CanonicalizeQuery(string query)
    {
        if (string.IsNullOrEmpty(query))
            return string.Empty;

        var trimmed = query.TrimStart('?');
        if (trimmed.Length == 0)
            return string.Empty;

        var parts = trimmed
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .OrderBy(part => part, StringComparer.Ordinal)
            .ToArray();
        return string.Join('&', parts);
    }

    private static string ReplaceIgnoreCase(string input, string target, string replacement) =>
        string.IsNullOrEmpty(target) ? input : input.Replace(target, replacement, StringComparison.OrdinalIgnoreCase);

    private static string CollapseWhitespace(string value)
    {
        Span<char> buffer = value.Length <= 256 ? stackalloc char[value.Length] : new char[value.Length];
        var len = 0;
        var lastWasSpace = true;
        foreach (var ch in value)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch))
            {
                if (!lastWasSpace)
                {
                    buffer[len++] = ' ';
                    lastWasSpace = true;
                }
            }
            else
            {
                buffer[len++] = ch;
                lastWasSpace = false;
            }
        }

        while (len > 0 && buffer[len - 1] == ' ')
            len--;

        return new string(buffer[..len]);
    }

    [GeneratedRegex(@"(/webhooks/\d+/)[^/?#\s""'<>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WebhookPathTokenRegex();

    [GeneratedRegex(
        @"([?&](?:token|key|api_key|webhook_token)=)[^&#\s""'<>]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex QuerySecretRegex();
}
