using System.Text;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    private const int TextCacheLimit = 1024;
    private const float WrapEpsilon = 0.01f;

    private static readonly TwoGenTextCache WrapCache = new(TextCacheLimit);

    public static unsafe string WrapText(string text, ImFontPtr font, float fontSize, float wrapWidth)
    {
        if (wrapWidth <= 0f || string.IsNullOrEmpty(text))
            return text;

        var baseFontSize = font.FontSize > 0f ? font.FontSize : fontSize;
        var scale = baseFontSize > 0f ? fontSize / baseFontSize : 1f;
        var key = new WrapCacheKey(
            (nint)font.Handle,
            (int)MathF.Round(fontSize * 100f),
            (int)MathF.Round(wrapWidth * 10f),
            text
        );

        if (WrapCache.TryGet(key, out var cached))
            return cached;

        var wrapped = WrapTextCore(text, wrapWidth, rune => MeasureFontRune(font, scale, rune));
        WrapCache.Set(key, wrapped);
        return wrapped;
    }

    private sealed class TwoGenTextCache(int limit)
    {
        private Dictionary<WrapCacheKey, string> current = new();
        private Dictionary<WrapCacheKey, string> previous = new();
        private readonly Lock gate = new();

        public bool TryGet(WrapCacheKey key, out string value)
        {
            lock (gate)
            {
                if (current.TryGetValue(key, out value!))
                    return true;

                if (previous.TryGetValue(key, out value!))
                {
                    Promote(key, value);
                    return true;
                }
            }

            return false;
        }

        public void Set(WrapCacheKey key, string value)
        {
            lock (gate)
                Promote(key, value);
        }

        private void Promote(WrapCacheKey key, string value)
        {
            if (current.Count >= limit)
            {
                (previous, current) = (current, previous);
                current.Clear();
            }

            current[key] = value;
        }
    }

    public static int FindUtf8WrapLength(ImFontPtr font, float fontScale, ReadOnlySpan<byte> line, float wrapWidth)
    {
        if (wrapWidth <= 0f || line.IsEmpty)
            return line.Length;

        return FindUtf8WrapLengthCore(line, wrapWidth, rune => MeasureFontRune(font, fontScale, rune));
    }

    internal static string WrapTextCore(string text, float wrapWidth, Func<Rune, float> measureRune)
    {
        if (wrapWidth <= 0f || string.IsNullOrEmpty(text))
            return text;

        var sb = new StringBuilder(text.Length + 16);
        var lineAtoms = new List<(int Start, int Length, bool IsAsciiSpace)>(32);
        var index = 0;
        var firstParagraph = true;

        while (index <= text.Length)
        {
            var nextNewline = index < text.Length ? text.IndexOf('\n', index) : -1;
            var paraEnd = nextNewline < 0 ? text.Length : nextNewline;
            var paragraph = text.AsSpan(index, paraEnd - index);
            if (!paragraph.IsEmpty && paragraph[^1] == '\r')
                paragraph = paragraph[..^1];

            if (!firstParagraph)
                sb.Append('\n');
            firstParagraph = false;

            if (!paragraph.IsEmpty)
                AppendWrappedParagraph(paragraph, wrapWidth, measureRune, sb, lineAtoms);

            if (nextNewline < 0)
                break;

            index = nextNewline + 1;
        }

        return sb.ToString();
    }

    internal static int FindUtf8WrapLengthCore(ReadOnlySpan<byte> line, float wrapWidth, Func<Rune, float> measureRune)
    {
        if (wrapWidth <= 0f || line.IsEmpty)
            return line.Length;

        var offset = 0;
        var currentWidth = 0f;
        var acceptedEnd = 0;

        while (offset < line.Length)
        {
            var atomStart = offset;
            var atomWidth = ReadNextUtf8Atom(line, ref offset, measureRune);
            if (acceptedEnd > 0 && currentWidth + atomWidth > wrapWidth + WrapEpsilon)
                return acceptedEnd;

            if (acceptedEnd == 0 && atomWidth > wrapWidth + WrapEpsilon)
            {
                // Split an over-wide single atom (e.g. long URL) by rune boundaries.
                var runeOffset = atomStart;
                var width = 0f;
                while (runeOffset < offset)
                {
                    if (
                        Rune.DecodeFromUtf8(line[runeOffset..offset], out var rune, out var bytes)
                            != System.Buffers.OperationStatus.Done
                        || bytes <= 0
                    )
                    {
                        bytes = 1;
                        rune = Rune.ReplacementChar;
                    }

                    var rw = measureRune(rune);
                    if (runeOffset > atomStart && width + rw > wrapWidth + WrapEpsilon)
                        return runeOffset;

                    width += rw;
                    runeOffset += bytes;
                }

                return offset;
            }

            currentWidth += atomWidth;
            acceptedEnd = offset;
        }

        return line.Length;
    }

    private static float MeasureFontRune(ImFontPtr font, float scale, Rune rune)
    {
        if (rune.Value == '\t')
            return font.GetCharAdvance(' ') * scale * 4f;

        var codepoint = rune.Value <= 0xFFFF ? (ushort)rune.Value : (ushort)0xFFFD;
        return font.GetCharAdvance(codepoint) * scale;
    }

    private static void AppendWrappedParagraph(
        ReadOnlySpan<char> paragraph,
        float wrapWidth,
        Func<Rune, float> measureRune,
        StringBuilder sb,
        List<(int Start, int Length, bool IsAsciiSpace)> lineAtoms
    )
    {
        lineAtoms.Clear();
        var currentWidth = 0f;
        var pos = 0;
        var hasWrittenLine = false;

        while (pos < paragraph.Length)
        {
            var atomStart = pos;
            var atomWidth = ReadNextUtf16Atom(paragraph, ref pos, out var isAsciiSpace, measureRune);
            var atomLength = pos - atomStart;

            if (isAsciiSpace && lineAtoms.Count == 0 && hasWrittenLine)
                continue;

            if (lineAtoms.Count > 0 && currentWidth + atomWidth > wrapWidth + WrapEpsilon)
            {
                if (isAsciiSpace)
                {
                    FlushLine(sb, paragraph, lineAtoms, ref hasWrittenLine);
                    currentWidth = 0f;
                    continue;
                }

                FlushLine(sb, paragraph, lineAtoms, ref hasWrittenLine);
                currentWidth = 0f;
            }

            if (lineAtoms.Count == 0 && !isAsciiSpace && atomWidth > wrapWidth + WrapEpsilon)
            {
                AppendOversizedAtom(
                    paragraph,
                    atomStart,
                    atomLength,
                    wrapWidth,
                    measureRune,
                    sb,
                    lineAtoms,
                    ref currentWidth,
                    ref hasWrittenLine
                );
                continue;
            }

            lineAtoms.Add((atomStart, atomLength, isAsciiSpace));
            currentWidth += atomWidth;
        }

        if (lineAtoms.Count > 0)
            FlushLine(sb, paragraph, lineAtoms, ref hasWrittenLine, trimTrailingSpaces: false);
    }

    private static void AppendOversizedAtom(
        ReadOnlySpan<char> paragraph,
        int atomStart,
        int atomLength,
        float wrapWidth,
        Func<Rune, float> measureRune,
        StringBuilder sb,
        List<(int Start, int Length, bool IsAsciiSpace)> lineAtoms,
        ref float currentWidth,
        ref bool hasWrittenLine
    )
    {
        var atom = paragraph.Slice(atomStart, atomLength);
        var i = 0;
        var chunkStart = 0;
        var chunkWidth = 0f;

        while (i < atom.Length)
        {
            if (
                Rune.DecodeFromUtf16(atom[i..], out var rune, out var chars) != System.Buffers.OperationStatus.Done
                || chars <= 0
            )
            {
                chars = 1;
                rune = Rune.ReplacementChar;
            }

            var rw = measureRune(rune);
            if (i > chunkStart && chunkWidth + rw > wrapWidth + WrapEpsilon)
            {
                lineAtoms.Add((atomStart + chunkStart, i - chunkStart, false));
                FlushLine(sb, paragraph, lineAtoms, ref hasWrittenLine);
                chunkStart = i;
                chunkWidth = 0f;
            }

            chunkWidth += rw;
            i += chars;
        }

        if (chunkStart < atom.Length)
        {
            lineAtoms.Add((atomStart + chunkStart, atom.Length - chunkStart, false));
            currentWidth = chunkWidth;
        }
    }

    private static void FlushLine(
        StringBuilder sb,
        ReadOnlySpan<char> paragraph,
        List<(int Start, int Length, bool IsAsciiSpace)> lineAtoms,
        ref bool hasWrittenLine,
        bool trimTrailingSpaces = true
    )
    {
        var end = lineAtoms.Count;
        if (trimTrailingSpaces)
        {
            while (end > 0 && lineAtoms[end - 1].IsAsciiSpace)
                end--;
        }

        if (hasWrittenLine)
            sb.Append('\n');

        for (var i = 0; i < end; i++)
            sb.Append(paragraph.Slice(lineAtoms[i].Start, lineAtoms[i].Length));

        lineAtoms.Clear();
        hasWrittenLine = true;
    }

    private static float ReadNextUtf16Atom(
        ReadOnlySpan<char> text,
        ref int pos,
        out bool isAsciiSpace,
        Func<Rune, float> measureRune
    )
    {
        var width = 0f;
        isAsciiSpace = false;

        // Attach leading opening kinsoku brackets/quotes to the following core token.
        var hadOpening = false;
        while (pos < text.Length)
        {
            var r = PeekUtf16Rune(text, pos, out var len);
            if (!IsOpeningKinsoku(r))
                break;

            width += measureRune(r);
            pos += len;
            hadOpening = true;
        }

        if (pos < text.Length)
        {
            var r = PeekUtf16Rune(text, pos, out var len);
            if (!hadOpening && IsAsciiWhitespace(r))
            {
                isAsciiSpace = true;
                width += measureRune(r);
                pos += len;
                while (pos < text.Length)
                {
                    var next = PeekUtf16Rune(text, pos, out var nextLen);
                    if (!IsAsciiWhitespace(next))
                        break;

                    width += measureRune(next);
                    pos += nextLen;
                }

                return width;
            }

            if (r.Value == '\u3000')
            {
                width += measureRune(r);
                pos += len;
            }
            else if (IsCjkOrFullwidth(r))
            {
                width += measureRune(r);
                pos += len;
            }
            else if (IsBreakAfterPunct(r) || IsClosingKinsoku(r))
            {
                width += measureRune(r);
                pos += len;
            }
            else
            {
                // Non-CJK word run (Latin, Vietnamese, digits, internal punctuation like 21:00 / 120,000).
                while (pos < text.Length)
                {
                    var cur = PeekUtf16Rune(text, pos, out var curLen);
                    if (
                        IsAsciiWhitespace(cur)
                        || cur.Value == '\u3000'
                        || IsCjkOrFullwidth(cur)
                        || IsOpeningKinsoku(cur)
                        || IsBreakAfterPunct(cur)
                    )
                    {
                        break;
                    }

                    if (IsClosingKinsoku(cur))
                    {
                        // Allow '.' / ',' / ':' inside numbers/words (e.g. 120,000, v1.7, 21:00) to continue the word.
                        if (
                            (cur.Value is '.' or ',' or ':')
                            && pos + curLen < text.Length
                            && IsWordContinuation(PeekUtf16Rune(text, pos + curLen, out _))
                        )
                        {
                            width += measureRune(cur);
                            pos += curLen;
                            continue;
                        }

                        break;
                    }

                    width += measureRune(cur);
                    pos += curLen;
                }
            }
        }

        // Attach trailing break-after punctuation and closing kinsoku (e.g. ，。、！？：；）】」』).
        while (pos < text.Length)
        {
            var r = PeekUtf16Rune(text, pos, out var len);
            if (!IsClosingKinsoku(r) && !IsBreakAfterPunct(r))
                break;

            width += measureRune(r);
            pos += len;
            if (IsBreakAfterPunct(r))
                break;
        }

        return width;
    }

    private static float ReadNextUtf8Atom(ReadOnlySpan<byte> text, ref int pos, Func<Rune, float> measureRune)
    {
        var width = 0f;
        var hadOpening = false;

        while (pos < text.Length)
        {
            var r = PeekUtf8Rune(text, pos, out var len);
            if (!IsOpeningKinsoku(r))
                break;

            width += measureRune(r);
            pos += len;
            hadOpening = true;
        }

        if (pos < text.Length)
        {
            var r = PeekUtf8Rune(text, pos, out var len);
            if (!hadOpening && IsAsciiWhitespace(r))
            {
                width += measureRune(r);
                pos += len;
                while (pos < text.Length)
                {
                    var next = PeekUtf8Rune(text, pos, out var nextLen);
                    if (!IsAsciiWhitespace(next))
                        break;

                    width += measureRune(next);
                    pos += nextLen;
                }

                return width;
            }

            if (r.Value == '\u3000' || IsCjkOrFullwidth(r) || IsBreakAfterPunct(r) || IsClosingKinsoku(r))
            {
                width += measureRune(r);
                pos += len;
            }
            else
            {
                while (pos < text.Length)
                {
                    var cur = PeekUtf8Rune(text, pos, out var curLen);
                    if (
                        IsAsciiWhitespace(cur)
                        || cur.Value == '\u3000'
                        || IsCjkOrFullwidth(cur)
                        || IsOpeningKinsoku(cur)
                        || IsBreakAfterPunct(cur)
                    )
                    {
                        break;
                    }

                    if (IsClosingKinsoku(cur))
                    {
                        if (
                            (cur.Value is '.' or ',' or ':')
                            && pos + curLen < text.Length
                            && IsWordContinuation(PeekUtf8Rune(text, pos + curLen, out _))
                        )
                        {
                            width += measureRune(cur);
                            pos += curLen;
                            continue;
                        }

                        break;
                    }

                    width += measureRune(cur);
                    pos += curLen;
                }
            }
        }

        while (pos < text.Length)
        {
            var r = PeekUtf8Rune(text, pos, out var len);
            if (!IsClosingKinsoku(r) && !IsBreakAfterPunct(r))
                break;

            width += measureRune(r);
            pos += len;
            if (IsBreakAfterPunct(r))
                break;
        }

        return width;
    }

    private static Rune PeekUtf16Rune(ReadOnlySpan<char> text, int pos, out int charCount)
    {
        if (
            Rune.DecodeFromUtf16(text[pos..], out var rune, out charCount) == System.Buffers.OperationStatus.Done
            && charCount > 0
        )
            return rune;

        charCount = 1;
        return Rune.ReplacementChar;
    }

    private static Rune PeekUtf8Rune(ReadOnlySpan<byte> text, int pos, out int byteCount)
    {
        if (
            Rune.DecodeFromUtf8(text[pos..], out var rune, out byteCount) == System.Buffers.OperationStatus.Done
            && byteCount > 0
        )
            return rune;

        byteCount = 1;
        return Rune.ReplacementChar;
    }

    private static bool IsAsciiWhitespace(Rune rune) => rune.Value is ' ' or '\t';

    private static bool IsWordContinuation(Rune rune) => Rune.IsLetterOrDigit(rune);

    private static bool IsCjkOrFullwidth(Rune rune) =>
        rune.Value
            is (>= 0x2E80 and <= 0x9FFF)
                or (>= 0xF900 and <= 0xFAFF)
                or (>= 0xFE10 and <= 0xFE6F)
                or (>= 0xFF00 and <= 0xFFEF)
                or (>= 0x1100 and <= 0x11FF)
                or (>= 0x3130 and <= 0x318F)
                or (>= 0xAC00 and <= 0xD7AF)
                or (>= 0x20000 and <= 0x2FA1F);

    private static bool IsOpeningKinsoku(Rune rune) =>
        rune.Value
            is '('
                or '['
                or '{'
                or '$'
                or '¥'
                or '￥'
                or '（'
                or '【'
                or '《'
                or '〈'
                or '「'
                or '『'
                or '“'
                or '‘'
                or '〔'
                or '〖'
                or '〘'
                or '〚';

    private static bool IsClosingKinsoku(Rune rune) =>
        rune.Value
            is ','
                or '.'
                or '!'
                or '?'
                or ';'
                or ':'
                or ')'
                or ']'
                or '}'
                or '%'
                or '，'
                or '。'
                or '、'
                or '！'
                or '？'
                or '：'
                or '；'
                or '）'
                or '】'
                or '》'
                or '〉'
                or '」'
                or '』'
                or '”'
                or '’'
                or '〕'
                or '〗'
                or '〙'
                or '〛'
                or '％'
                or '‰'
                or '…'
                or '～'
                or '·';

    private static bool IsBreakAfterPunct(Rune rune) => rune.Value is '/' or '-' or '—';

    private readonly record struct WrapCacheKey(
        nint FontHandle,
        int FontSizeHundredths,
        int WrapWidthTenths,
        string Text
    );
}
