using System.Text;

namespace FFXIVMomoTalk.Chat;

internal static class ChatTranslationTextPreprocessor
{
    public const int DefaultMaxBatchCharacters = 4500;

    private static readonly HashSet<string> ShortNoiseTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "o/",
        "\\o",
        "\\o/",
        "o7",
        "xd",
        ":d",
        ":p",
        ":3",
    };

    internal static string PrepareForTraditionalTranslation(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var normalized = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var sb = new StringBuilder(normalized.Length);
        var lineStart = 0;
        for (var i = 0; i <= normalized.Length; i++)
        {
            if (i < normalized.Length && normalized[i] != '\n')
                continue;

            AppendCleanedLine(sb, normalized.AsSpan(lineStart, i - lineStart));
            if (i < normalized.Length)
                sb.Append('\n');

            lineStart = i + 1;
        }

        return sb.ToString().Trim('\n');
    }

    internal static bool IsNonSemanticNoise(string? cleaned)
    {
        if (string.IsNullOrWhiteSpace(cleaned))
            return true;

        var trimmed = cleaned.Trim();
        if (ShortNoiseTokens.Contains(trimmed))
            return true;

        if (IsRepeatedGrass(trimmed))
            return true;

        foreach (var ch in trimmed)
        {
            if (char.IsLetter(ch))
                return false;
        }

        return true;
    }

    internal static (ChatMessage Message, string Text)[] PrepareTraditionalBatch(
        IReadOnlyList<ChatMessage> window,
        long anchorMessageId,
        int maxTotalCharacters = DefaultMaxBatchCharacters
    )
    {
        if (window.Count == 0)
            return [];

        var kept = new List<(ChatMessage Message, string Text)>(window.Count);
        var anchorIndex = -1;
        var totalChars = 0;

        foreach (var message in window)
        {
            var cleaned = PrepareForTraditionalTranslation(message.Body);
            var isAnchor = message.Id == anchorMessageId;
            if (isAnchor)
            {
                if (string.IsNullOrWhiteSpace(cleaned))
                    return [];

                anchorIndex = kept.Count;
                kept.Add((message, cleaned));
                totalChars += cleaned.Length;
                continue;
            }

            if (IsNonSemanticNoise(cleaned))
                continue;

            kept.Add((message, cleaned));
            totalChars += cleaned.Length;
        }

        if (anchorIndex < 0)
            return [];

        var budget = Math.Max(1, maxTotalCharacters);
        while (totalChars > budget && kept.Count > 1)
        {
            var leftDistance = anchorIndex;
            var rightDistance = kept.Count - 1 - anchorIndex;
            if (leftDistance >= rightDistance && anchorIndex > 0)
            {
                totalChars -= kept[0].Text.Length;
                kept.RemoveAt(0);
                anchorIndex--;
            }
            else
            {
                totalChars -= kept[^1].Text.Length;
                kept.RemoveAt(kept.Count - 1);
            }
        }

        return kept.ToArray();
    }

    internal static bool AreLanguagesEquivalent(string? detectedSourceLanguage, string? targetLanguage)
    {
        var source = NormalizeLanguageFamily(detectedSourceLanguage);
        var target = NormalizeLanguageFamily(targetLanguage);
        if (source is null || target is null)
            return false;

        if (string.Equals(source, target, StringComparison.Ordinal))
            return true;

        return (source == "zh" && (target == "zh-hans" || target == "zh-hant"))
            || (target == "zh" && (source == "zh-hans" || source == "zh-hant"));
    }

    internal static string? NormalizeLanguageFamily(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var token = raw.Trim().Replace('_', '-').ToLowerInvariant();
        return token switch
        {
            "zh-cn" or "zh-hans" or "zh-sg" or "zh-chs" => "zh-hans",
            "zh-tw" or "zh-hant" or "zh-hk" or "zh-mo" or "zh-cht" => "zh-hant",
            "zh" => "zh",
            "jp" or "ja" or "ja-jp" => "ja",
            _ when token.StartsWith("zh-hans", StringComparison.Ordinal) => "zh-hans",
            _ when token.StartsWith("zh-hant", StringComparison.Ordinal) => "zh-hant",
            _ when token.StartsWith("zh-cn", StringComparison.Ordinal) => "zh-hans",
            _ when token.StartsWith("zh-tw", StringComparison.Ordinal) => "zh-hant",
            _ when token == "en" || token.StartsWith("en-", StringComparison.Ordinal) => "en",
            _ when token == "ja" || token.StartsWith("ja-", StringComparison.Ordinal) => "ja",
            _ when token == "de" || token.StartsWith("de-", StringComparison.Ordinal) => "de",
            _ when token == "fr" || token.StartsWith("fr-", StringComparison.Ordinal) => "fr",
            _ => token,
        };
    }

    private static void AppendCleanedLine(StringBuilder sb, ReadOnlySpan<char> line)
    {
        var start = sb.Length;
        var previousSpace = false;

        foreach (var ch in line)
        {
            if (ch == '\uE040')
            {
                sb.Append('[');
                previousSpace = false;
                continue;
            }

            if (ch == '\uE041')
            {
                sb.Append(']');
                previousSpace = false;
                continue;
            }

            if (ch is >= '\uE000' and <= '\uF8FF')
                continue;

            if (ch is ' ' or '\t')
            {
                if (sb.Length > start && !previousSpace)
                {
                    sb.Append(' ');
                    previousSpace = true;
                }
                continue;
            }

            sb.Append(ch);
            previousSpace = false;
        }

        while (sb.Length > start && sb[^1] == ' ')
            sb.Length--;
    }

    private static bool IsRepeatedGrass(string text)
    {
        if (text.Length == 0)
            return false;

        foreach (var ch in text)
        {
            if (ch is not ('w' or 'W' or 'ｗ' or 'Ｗ'))
                return false;
        }

        return true;
    }
}
