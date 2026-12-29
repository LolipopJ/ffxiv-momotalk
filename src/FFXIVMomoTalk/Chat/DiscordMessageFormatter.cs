using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FFXIVMomoTalk.Chat;

internal readonly record struct DiscordChatSegment(string Body, AreaChatKind AreaChat = AreaChatKind.None);

internal static class DiscordMessageFormatter
{
    public const int MaxUsernameLength = 80;
    public const int MaxContentLength = 2000;

    private static readonly string[] BannedUsernameSubstrings = ["discord", "clyde", "everyone", "here"];

    private static readonly JsonSerializerOptions PayloadJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string FormatUsername(PlayerIdentity sender, PlayerIdentity localPlayer, string? sourcePrefix)
    {
        var baseName = CollapseSingleLine(DiscordMarkdownEscaper.CleanGameText(sender.Name));
        var world = CollapseSingleLine(DiscordMarkdownEscaper.CleanGameText(sender.World));
        var isCrossWorld =
            sender.WorldId != 0 && localPlayer.WorldId != 0
                ? sender.WorldId != localPlayer.WorldId
                : world.Length > 0
                    && !string.IsNullOrWhiteSpace(localPlayer.World)
                    && !StringComparer.OrdinalIgnoreCase.Equals(world, localPlayer.World.Trim());

        var display = isCrossWorld && world.Length > 0 ? $"{baseName} @ {world}" : baseName;
        var prefix = CollapseSingleLine(DiscordMarkdownEscaper.CleanGameText(sourcePrefix));
        var combined = prefix.Length > 0 ? (display.Length > 0 ? $"{prefix} {display}" : prefix) : display;
        combined = NeutralizeBannedSubstrings(combined).Trim();
        if (combined.Length == 0)
            return "Player";

        return TruncateUtf16Safe(combined, MaxUsernameLength);
    }

    public static string FormatChatContent(IReadOnlyList<DiscordChatSegment> segments)
    {
        if (segments.Count == 0)
            return string.Empty;

        var sb = new StringBuilder();
        for (var i = 0; i < segments.Count; i++)
        {
            if (i > 0)
                sb.Append('\n');

            var segment = segments[i];
            var prefix = segment.AreaChat switch
            {
                AreaChatKind.Yell => "[Yell] ",
                AreaChatKind.Shout => "[Shout] ",
                _ => string.Empty,
            };
            var cleaned = DiscordMarkdownEscaper.CleanGameText(segment.Body);
            sb.Append(prefix);
            sb.Append(DiscordMarkdownEscaper.Escape(cleaned));
        }

        return sb.ToString();
    }

    public static string FormatSystemContent(string body, string? detail = null)
    {
        var cleanedBody = DiscordMarkdownEscaper.CleanGameText(body);
        var escapedBody = DiscordMarkdownEscaper.Escape(cleanedBody);
        var sb = new StringBuilder();
        var bodyLines = escapedBody.Split('\n');
        for (var i = 0; i < bodyLines.Length; i++)
        {
            if (i > 0)
                sb.Append('\n');

            var line = bodyLines[i];
            sb.Append(line.Length == 0 ? ">" : $"> *{line}*");
        }

        var cleanedDetail = DiscordMarkdownEscaper.CleanGameText(detail);
        if (!string.IsNullOrWhiteSpace(cleanedDetail))
        {
            var escapedDetail = DiscordMarkdownEscaper.Escape(cleanedDetail);
            foreach (var line in escapedDetail.Split('\n'))
            {
                sb.Append('\n');
                sb.Append(line.Length == 0 ? ">" : $"> {line}");
            }
        }

        return sb.ToString();
    }

    public static IReadOnlyList<string> SplitContent(string content, int maxLength = MaxContentLength)
    {
        if (string.IsNullOrEmpty(content))
            return [];

        if (maxLength < 2)
            throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "Chunk size must be at least 2.");

        if (content.Length <= maxLength)
            return [content];

        var chunks = new List<string>();
        var offset = 0;
        while (offset < content.Length)
        {
            var remaining = content.Length - offset;
            if (remaining <= maxLength)
            {
                chunks.Add(content[offset..]);
                break;
            }

            var split = FindSplitIndex(content, offset, maxLength);
            chunks.Add(content[offset..split]);
            offset = split;
            // Consume a single separator newline so the next chunk does not start with an extra blank line.
            if (offset < content.Length && content[offset] == '\n')
                offset++;
        }

        return chunks;
    }

    public static string BuildPayloadJson(string content, string? username, string? avatarUrl)
    {
        string? safeAvatarUrl = null;
        if (
            !string.IsNullOrWhiteSpace(avatarUrl)
            && Uri.TryCreate(avatarUrl.Trim(), UriKind.Absolute, out var parsedAvatar)
            && parsedAvatar.Scheme == Uri.UriSchemeHttps
        )
        {
            safeAvatarUrl = parsedAvatar.AbsoluteUri;
        }

        var payload = new DiscordWebhookPayload(
            content,
            string.IsNullOrWhiteSpace(username) ? null : username,
            safeAvatarUrl,
            new DiscordAllowedMentions([])
        );
        return JsonSerializer.Serialize(payload, PayloadJsonOptions);
    }

    private static int FindSplitIndex(string content, int offset, int maxLength)
    {
        var limit = offset + maxLength;
        var lastNewline = content.LastIndexOf('\n', limit - 1, maxLength);
        if (lastNewline > offset)
            return AvoidUnsafeBoundary(content, offset, lastNewline);

        var lastSpace = -1;
        for (var i = limit - 1; i > offset; i--)
        {
            if (content[i] is ' ' or '\t')
            {
                lastSpace = i;
                break;
            }
        }

        if (lastSpace > offset)
            return AvoidUnsafeBoundary(content, offset, lastSpace);

        return AvoidUnsafeBoundary(content, offset, limit);
    }

    private static int AvoidUnsafeBoundary(string content, int start, int cut)
    {
        // Do not split UTF-16 surrogate pairs.
        if (cut > start && cut < content.Length && char.IsHighSurrogate(content[cut - 1]))
            cut--;

        // Do not leave an odd trailing run of backslash escape characters at the end of a chunk.
        var backslashes = 0;
        for (var i = cut - 1; i >= start && content[i] == '\\'; i--)
            backslashes++;

        if ((backslashes & 1) == 1 && cut - 1 > start)
            cut--;

        return cut > start ? cut : start + 1;
    }

    private static string NeutralizeBannedSubstrings(string value)
    {
        if (value.Length == 0)
            return value;

        var current = value;
        foreach (var word in BannedUsernameSubstrings)
        {
            int idx;
            while ((idx = current.IndexOf(word, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                current = current.Insert(idx + 1, "\u200B");
            }
        }

        return current;
    }

    private static string CollapseSingleLine(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        Span<char> buffer = value.Length <= 128 ? stackalloc char[value.Length] : new char[value.Length];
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

    private static string TruncateUtf16Safe(string value, int maxLength)
    {
        if (value.Length <= maxLength)
            return value;

        var cut = maxLength;
        if (cut > 0 && char.IsHighSurrogate(value[cut - 1]))
            cut--;

        return value[..cut].TrimEnd();
    }

    private sealed record DiscordAllowedMentions([property: JsonPropertyName("parse")] string[] Parse);

    private sealed record DiscordWebhookPayload(
        [property: JsonPropertyName("content")] string Content,
        [property: JsonPropertyName("username")] string? Username,
        [property: JsonPropertyName("avatar_url")] string? AvatarUrl,
        [property: JsonPropertyName("allowed_mentions")] DiscordAllowedMentions AllowedMentions
    );
}
