using System.Text;

namespace FFXIVMomoTalk.Chat;

internal static class DiscordMarkdownEscaper
{
    private const char AutoTranslateOpen = '\uE040';
    private const char AutoTranslateClose = '\uE041';
    private const char CrossWorldIcon = '\uE05D';

    public static string CleanGameText(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
                sb.Append('\n');
                continue;
            }

            switch (ch)
            {
                case AutoTranslateOpen:
                    sb.Append('[');
                    break;
                case AutoTranslateClose:
                    sb.Append(']');
                    break;
                case CrossWorldIcon:
                    sb.Append('@');
                    break;
                default:
                    if (ch is not (>= '\uE000' and <= '\uF8FF'))
                        sb.Append(ch);
                    break;
            }
        }

        return sb.ToString();
    }

    public static string Escape(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length + 16);
        var i = 0;
        while (i < text.Length)
        {
            if (TryMatchHttpUrl(text, i, out var urlEnd))
            {
                sb.Append(text, i, urlEnd - i);
                i = urlEnd;
                continue;
            }

            var ch = text[i++];
            if (IsMarkdownSpecial(ch))
                sb.Append('\\');
            sb.Append(ch);
        }

        return sb.ToString();
    }

    private static bool IsMarkdownSpecial(char ch) =>
        ch is '\\' or '*' or '_' or '~' or '`' or '|' or '>' or '[' or ']';

    private static bool TryMatchHttpUrl(string text, int start, out int urlEnd)
    {
        urlEnd = start;
        var span = text.AsSpan(start);
        int schemeLen;
        if (span.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            schemeLen = 8;
        else if (span.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            schemeLen = 7;
        else
            return false;

        // Avoid matching embedded scheme fragments inside words like "foohttp://bar".
        if (start > 0 && char.IsLetterOrDigit(text[start - 1]))
            return false;

        var end = start + schemeLen;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ('<' or '>'))
            end++;

        while (end > start + schemeLen)
        {
            var last = text[end - 1];
            if (
                last
                is '.'
                    or ','
                    or ';'
                    or ':'
                    or '!'
                    or '?'
                    or '\''
                    or '"'
                    or '”'
                    or '’'
                    or '。'
                    or '，'
                    or '！'
                    or '？'
                    or '；'
                    or '：'
                    or '、'
            )
            {
                end--;
                continue;
            }

            if (last == ')' && CountChar(text, start, end, '(') < CountChar(text, start, end, ')'))
            {
                end--;
                continue;
            }

            if (last == ']' && CountChar(text, start, end, '[') < CountChar(text, start, end, ']'))
            {
                end--;
                continue;
            }

            if (last == '}' && CountChar(text, start, end, '{') < CountChar(text, start, end, '}'))
            {
                end--;
                continue;
            }

            break;
        }

        if (end <= start + schemeLen)
            return false;

        urlEnd = end;
        return true;
    }

    private static int CountChar(string text, int start, int end, char target)
    {
        var count = 0;
        for (var i = start; i < end; i++)
        {
            if (text[i] == target)
                count++;
        }

        return count;
    }
}
