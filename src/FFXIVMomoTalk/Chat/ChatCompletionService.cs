using System.Text;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.Completion;
using Lumina.Text;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace FFXIVMomoTalk.Chat;

internal readonly record struct CompletionKey(ushort Group, ushort Key, uint RowId)
{
    public bool IsAutoTranslate => Group is not (100 or 200);

    public string FormatInsertedText(string text) =>
        IsAutoTranslate ? $"{(char)SeIconChar.AutoTranslateOpen}{text}{(char)SeIconChar.AutoTranslateClose}" : text;
}

internal readonly record struct DraftAutoTranslateToken(
    int StartCharIndex,
    int LengthChars,
    CompletionKey Key,
    string Text
)
{
    public int EndCharIndex => StartCharIndex + LengthChars;
}

internal sealed record CompletionEntry(CompletionKey Key, string Text, int CategoryIndex, string CategoryName);

internal sealed record CompletionCategory(string Name, IReadOnlyList<CompletionEntry> Entries);

internal readonly record struct CompletionTokenSpan(int StartCharIndex, int LengthChars, string Query);

internal sealed record CompletionSearchResult(CompletionTokenSpan Token, IReadOnlyList<CompletionEntry> Matches);

internal sealed class ChatCompletionService : IChatCompletionService
{
    internal const int MaxSearchResults = 200;

    private readonly ISeStringEvaluator? evaluator;
    private readonly IPluginLog? log;
    private readonly Lock sync = new();
    private readonly bool useGameModule;

    private IReadOnlyList<CompletionCategory> categories = [];
    private CompletionEntry[] allEntries = [];
    private string[] foldedEntries = [];
    private static readonly TimeSpan RefreshFailureBackoff = TimeSpan.FromSeconds(10);
    private Dictionary<string, CompletionEntry> entriesByText = new(StringComparer.Ordinal);
    private int maxCatalogPhraseWords = 1;
    private volatile bool ready;
    private long lastRefreshFailureTimestamp;
    private bool loggedLoadFailure;

    public ChatCompletionService(ISeStringEvaluator? evaluator = null, IPluginLog? log = null)
    {
        this.evaluator = evaluator;
        this.log = log;
        useGameModule = true;
    }

    private ChatCompletionService(IReadOnlyList<CompletionCategory> staticCategories)
    {
        useGameModule = false;
        SetCatalog(staticCategories);
    }

    internal static ChatCompletionService FromCategories(IReadOnlyList<CompletionCategory> staticCategories) =>
        new(staticCategories);

    public bool IsReady => ready;

    public IReadOnlyList<CompletionCategory> Categories
    {
        get
        {
            lock (sync)
                return categories;
        }
    }

    public unsafe void RefreshFromGame()
    {
        if (!useGameModule || ready)
            return;

        if (
            lastRefreshFailureTimestamp != 0
            && System.Diagnostics.Stopwatch.GetElapsedTime(lastRefreshFailureTimestamp) < RefreshFailureBackoff
        )
            return;

        try
        {
            var ui = UIModule.Instance();
            if (ui is null)
                return;

            var module = &ui->CompletionModule;
            var categoryCount = (int)module->CategoryData.Count;
            if (categoryCount <= 0)
                return;

            var nameCount = (int)module->CategoryNames.Count;
            var builtCategories = new List<CompletionCategory>(categoryCount);

            for (var catIdx = 0; catIdx < categoryCount; catIdx++)
            {
                var categoryPtr = module->CategoryData[catIdx].Value;
                if (categoryPtr is null)
                    continue;

                var textCount = (int)categoryPtr->CompletionTexts.Count;
                var dataCount = (int)categoryPtr->CompletionData.Count;
                var entryCount = Math.Min(textCount, dataCount);
                if (entryCount <= 0)
                    continue;

                var categoryName =
                    catIdx < nameCount ? ReadUtf8Text(module->CategoryNames[catIdx].AsSpan()) : string.Empty;
                if (string.IsNullOrWhiteSpace(categoryName))
                    categoryName = $"Group {categoryPtr->Group}";

                var visibleCategoryIndex = builtCategories.Count;
                var entries = new List<CompletionEntry>(entryCount);
                var seenKeys = new HashSet<CompletionKey>();

                for (var entryIdx = 0; entryIdx < entryCount; entryIdx++)
                {
                    var rawSpan = categoryPtr->CompletionTexts[entryIdx].AsSpan();
                    var text = ReadUtf8Text(rawSpan).Trim();
                    if (text.Length == 0)
                        continue;

                    var data = categoryPtr->CompletionData[entryIdx];
                    var key = new CompletionKey(data.Group, data.Key, data.RowId);
                    if (!seenKeys.Add(key))
                        continue;

                    entries.Add(new CompletionEntry(key, text, visibleCategoryIndex, categoryName));
                }

                if (entries.Count > 0)
                {
                    builtCategories.Add(new CompletionCategory(categoryName, entries));
                }
            }

            if (builtCategories.Count > 0)
                SetCatalog(builtCategories);
        }
        catch (Exception ex)
        {
            lastRefreshFailureTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!loggedLoadFailure)
            {
                loggedLoadFailure = true;
                log?.Warning(ex, "Failed to read native chat completion dictionary.");
            }
        }
    }

    public CompletionSearchResult SearchAtCursor(string text, int cursorCharIndex)
    {
        text ??= string.Empty;
        cursorCharIndex = NormalizeCursorCharIndex(text, cursorCharIndex);

        CompletionEntry[] snapshot;
        string[] foldedSnapshot;
        int maxWords;
        lock (sync)
        {
            snapshot = allEntries;
            foldedSnapshot = foldedEntries;
            maxWords = maxCatalogPhraseWords;
        }

        var candidates = ExtractCandidateSpans(text, cursorCharIndex, maxWords);
        if (candidates.Count == 0)
            return new CompletionSearchResult(new CompletionTokenSpan(cursorCharIndex, 0, string.Empty), []);

        if (snapshot.Length == 0)
            return new CompletionSearchResult(candidates[^1], []);

        if (candidates.Count == 1)
            return new CompletionSearchResult(
                candidates[0],
                SearchFolded(snapshot, foldedSnapshot, candidates[0].Query)
            );

        var tailQuery = candidates[^1].Query;
        var foldedTail = FoldForSearch(tailQuery);
        if (foldedTail.Length == 0)
            return new CompletionSearchResult(candidates[^1], []);

        var tailHits = new List<int>();
        for (var i = 0; i < foldedSnapshot.Length; i++)
        {
            if (foldedSnapshot[i].Contains(foldedTail, StringComparison.Ordinal))
                tailHits.Add(i);
        }

        if (tailHits.Count == 0)
            return new CompletionSearchResult(candidates[^1], []);

        for (var c = 0; c < candidates.Count - 1; c++)
        {
            var candidate = candidates[c];
            var matches = SearchFolded(snapshot, foldedSnapshot, candidate.Query, tailHits);
            if (matches.Count > 0)
                return new CompletionSearchResult(candidate, matches);
        }

        return new CompletionSearchResult(
            candidates[^1],
            SearchFolded(snapshot, foldedSnapshot, tailQuery, tailHits, foldedTail)
        );
    }

    public bool TryEncodeCommand(
        string commandPrefix,
        string body,
        IReadOnlyList<DraftAutoTranslateToken>? tokens,
        out byte[] encodedCommand,
        out string error
    )
    {
        encodedCommand = [];
        error = string.Empty;

        using var buffer = new MemoryStream(Encoding.UTF8.GetByteCount(commandPrefix) + 1 + body.Length * 2);
        WriteUtf8(buffer, commandPrefix);
        buffer.WriteByte((byte)' ');

        var openChar = (char)SeIconChar.AutoTranslateOpen;
        var closeChar = (char)SeIconChar.AutoTranslateClose;
        var tokenByStart = BuildValidatedTokenMap(body, tokens);
        var index = 0;

        while (index < body.Length)
        {
            var openIndex = body.IndexOf(openChar, index);
            if (openIndex < 0)
            {
                WriteUtf8(buffer, body.AsSpan(index));
                break;
            }

            var closeIndex = body.IndexOf(closeChar, openIndex + 1);
            if (closeIndex < 0)
            {
                WriteUtf8(buffer, body.AsSpan(index));
                break;
            }

            var nextOpen = body.IndexOf(openChar, openIndex + 1);
            if (nextOpen >= 0 && nextOpen < closeIndex)
            {
                WriteUtf8(buffer, body.AsSpan(index, nextOpen - index));
                index = nextOpen;
                continue;
            }

            if (openIndex > index)
                WriteUtf8(buffer, body.AsSpan(index, openIndex - index));

            var tokenLen = closeIndex - openIndex + 1;
            var innerText = body.Substring(openIndex + 1, closeIndex - openIndex - 1);
            if (
                tokenByStart is not null
                && tokenByStart.TryGetValue(openIndex, out var draftToken)
                && draftToken.LengthChars == tokenLen
                && draftToken.Key.IsAutoTranslate
            )
            {
                var payloadBytes = EncodeAutoTranslateBytes(draftToken.Key);
                buffer.Write(payloadBytes, 0, payloadBytes.Length);
            }
            else if (
                innerText.Length > 0
                && TryResolveCatalogEntry(innerText, out var entry)
                && entry.Key.IsAutoTranslate
            )
            {
                var payloadBytes = EncodeAutoTranslateBytes(entry.Key);
                buffer.Write(payloadBytes, 0, payloadBytes.Length);
            }
            else
            {
                WriteUtf8(buffer, body.AsSpan(openIndex, tokenLen));
            }

            index = closeIndex + 1;
        }

        var bytes = buffer.ToArray();
        if (bytes.Length > ChatSender.MaxCommandBytes)
        {
            error = "MessageTooLong";
            return false;
        }

        encodedCommand = bytes;
        return true;
    }

    internal static string ApplyReplacement(
        string text,
        IReadOnlyList<DraftAutoTranslateToken> existingTokens,
        CompletionTokenSpan token,
        CompletionEntry entry,
        out int newCursorCharIndex,
        out List<DraftAutoTranslateToken> updatedTokens
    )
    {
        text ??= string.Empty;
        var start = Math.Clamp(token.StartCharIndex, 0, text.Length);
        var length = Math.Clamp(token.LengthChars, 0, text.Length - start);
        var end = start + length;
        var inserted = entry.Key.FormatInsertedText(entry.Text);
        var delta = inserted.Length - length;
        newCursorCharIndex = start + inserted.Length;

        updatedTokens = new List<DraftAutoTranslateToken>(existingTokens.Count + 1);
        var addedNew = false;
        foreach (var existing in existingTokens)
        {
            if (existing.EndCharIndex <= start)
            {
                updatedTokens.Add(existing);
            }
            else if (existing.StartCharIndex >= end)
            {
                if (!addedNew && entry.Key.IsAutoTranslate)
                {
                    updatedTokens.Add(new DraftAutoTranslateToken(start, inserted.Length, entry.Key, entry.Text));
                    addedNew = true;
                }

                updatedTokens.Add(existing with { StartCharIndex = existing.StartCharIndex + delta });
            }
        }

        if (!addedNew && entry.Key.IsAutoTranslate)
            updatedTokens.Add(new DraftAutoTranslateToken(start, inserted.Length, entry.Key, entry.Text));

        return string.Concat(text.AsSpan(0, start), inserted, text.AsSpan(end));
    }

    internal static bool ReconcileDraftEdit(
        string previousText,
        IReadOnlyList<DraftAutoTranslateToken> previousTokens,
        string currentText,
        int currentCursorCharIndex,
        out string reconciledText,
        out int reconciledCursorCharIndex,
        out List<DraftAutoTranslateToken> reconciledTokens
    )
    {
        reconciledText = currentText;
        reconciledCursorCharIndex = Math.Clamp(currentCursorCharIndex, 0, currentText.Length);
        reconciledTokens = [.. previousTokens];

        if (previousText == currentText)
            return false;

        var effectiveTokens = GetEffectiveTokenSpans(previousText, previousTokens);
        if (effectiveTokens.Count == 0)
        {
            reconciledTokens.Clear();
            return false;
        }

        var prefixLen = 0;
        var minLen = Math.Min(previousText.Length, currentText.Length);
        while (prefixLen < minLen && previousText[prefixLen] == currentText[prefixLen])
            prefixLen++;

        var maxSuffix = minLen - prefixLen;
        var suffixLen = 0;
        while (
            suffixLen < maxSuffix
            && previousText[previousText.Length - 1 - suffixLen] == currentText[currentText.Length - 1 - suffixLen]
        )
        {
            suffixLen++;
        }

        var oldStart = prefixLen;
        var oldEnd = previousText.Length - suffixLen;
        var newEnd = currentText.Length - suffixLen;
        var insertedLen = newEnd - oldStart;
        var delta = insertedLen - (oldEnd - oldStart);

        // Pure insertion strictly inside a token: reject internal edit and snap cursor to token boundary.
        if (oldStart == oldEnd && insertedLen > 0)
        {
            foreach (var tok in effectiveTokens)
            {
                if (oldStart > tok.StartCharIndex && oldStart < tok.EndCharIndex)
                {
                    reconciledText = previousText;
                    reconciledCursorCharIndex =
                        oldStart - tok.StartCharIndex <= tok.EndCharIndex - oldStart
                            ? tok.StartCharIndex
                            : tok.EndCharIndex;
                    reconciledTokens = [.. previousTokens];
                    return true;
                }
            }

            reconciledTokens = ShiftTokensAfterEdit(previousTokens, oldStart, oldEnd, delta);
            return false;
        }

        // Deletion or replacement: expand to cover any partially touched token atomically.
        var expandedStart = oldStart;
        var expandedEnd = oldEnd;
        foreach (var tok in effectiveTokens)
        {
            if (tok.StartCharIndex < oldEnd && tok.EndCharIndex > oldStart)
            {
                if (tok.StartCharIndex < expandedStart)
                    expandedStart = tok.StartCharIndex;
                if (tok.EndCharIndex > expandedEnd)
                    expandedEnd = tok.EndCharIndex;
            }
        }

        if (expandedStart == oldStart && expandedEnd == oldEnd)
        {
            reconciledTokens = ShiftTokensAfterEdit(previousTokens, oldStart, oldEnd, delta);
            return false;
        }

        var insertedSpan = currentText.AsSpan(oldStart, insertedLen);
        reconciledText = string.Concat(
            previousText.AsSpan(0, expandedStart),
            insertedSpan,
            previousText.AsSpan(expandedEnd)
        );
        reconciledCursorCharIndex = expandedStart + insertedLen;
        var expandedDelta = insertedLen - (expandedEnd - expandedStart);
        reconciledTokens = ShiftTokensAfterEdit(previousTokens, expandedStart, expandedEnd, expandedDelta);
        return true;
    }

    internal static bool TrySnapCursorOutsideTokens(
        IReadOnlyList<DraftAutoTranslateToken> tokens,
        int cursorCharIndex,
        int previousCursorCharIndex,
        out int snappedCursorCharIndex
    )
    {
        snappedCursorCharIndex = cursorCharIndex;
        foreach (var tok in tokens)
        {
            if (cursorCharIndex > tok.StartCharIndex && cursorCharIndex < tok.EndCharIndex)
            {
                if (cursorCharIndex < previousCursorCharIndex)
                    snappedCursorCharIndex = tok.StartCharIndex;
                else if (cursorCharIndex > previousCursorCharIndex)
                    snappedCursorCharIndex = tok.EndCharIndex;
                else
                    snappedCursorCharIndex =
                        cursorCharIndex - tok.StartCharIndex <= tok.EndCharIndex - cursorCharIndex
                            ? tok.StartCharIndex
                            : tok.EndCharIndex;
                return true;
            }
        }

        return false;
    }

    internal static List<DraftAutoTranslateToken> RebaseTokensForTrimmedBody(
        string rawDraft,
        string normalizedBody,
        IReadOnlyList<DraftAutoTranslateToken>? tokens
    )
    {
        if (tokens is null || tokens.Count == 0)
            return [];

        var leadingTrim = 0;
        while (leadingTrim < rawDraft.Length && char.IsWhiteSpace(rawDraft[leadingTrim]))
            leadingTrim++;

        var trimmedRaw = rawDraft.Trim();
        var isNormalizedIdentical = string.Equals(trimmedRaw, normalizedBody, StringComparison.Ordinal);
        var result = new List<DraftAutoTranslateToken>(tokens.Count);
        foreach (var tok in tokens)
        {
            if (isNormalizedIdentical)
            {
                var shiftedStart = tok.StartCharIndex - leadingTrim;
                if (shiftedStart >= 0 && shiftedStart + tok.LengthChars <= normalizedBody.Length)
                    result.Add(tok with { StartCharIndex = shiftedStart });
            }
            else
            {
                if (tok.StartCharIndex < leadingTrim || tok.LengthChars < 0 || tok.EndCharIndex > rawDraft.Length)
                    continue;

                var prefixBefore = rawDraft.Substring(leadingTrim, tok.StartCharIndex - leadingTrim);
                var normalizedPrefix = prefixBefore.Normalize(NormalizationForm.FormC);
                var normalizedToken = rawDraft
                    .Substring(tok.StartCharIndex, tok.LengthChars)
                    .Normalize(NormalizationForm.FormC);
                if (normalizedPrefix.Length + normalizedToken.Length <= normalizedBody.Length)
                {
                    result.Add(
                        tok with
                        {
                            StartCharIndex = normalizedPrefix.Length,
                            LengthChars = normalizedToken.Length,
                            Text = tok.Text.Normalize(NormalizationForm.FormC),
                        }
                    );
                }
            }
        }

        return result;
    }

    internal static int Utf8ByteOffsetToCharIndex(string text, int utf8ByteOffset)
    {
        if (string.IsNullOrEmpty(text) || utf8ByteOffset <= 0)
            return 0;

        var bytesSeen = 0;
        var charIndex = 0;
        while (charIndex < text.Length && bytesSeen < utf8ByteOffset)
        {
            var isSurrogatePair =
                char.IsHighSurrogate(text[charIndex])
                && charIndex + 1 < text.Length
                && char.IsLowSurrogate(text[charIndex + 1]);
            var charLen = isSurrogatePair ? 2 : 1;
            var byteLen = Encoding.UTF8.GetByteCount(text.AsSpan(charIndex, charLen));
            if (bytesSeen + byteLen > utf8ByteOffset)
                break;

            bytesSeen += byteLen;
            charIndex += charLen;
        }

        return charIndex;
    }

    internal static int CharIndexToUtf8ByteOffset(string text, int charIndex)
    {
        if (string.IsNullOrEmpty(text) || charIndex <= 0)
            return 0;

        var clamped = Math.Clamp(charIndex, 0, text.Length);
        return Encoding.UTF8.GetByteCount(text.AsSpan(0, clamped));
    }

    private static int NormalizeCursorCharIndex(string text, int cursorCharIndex)
    {
        cursorCharIndex = Math.Clamp(cursorCharIndex, 0, text.Length);
        if (
            cursorCharIndex > 0
            && cursorCharIndex < text.Length
            && char.IsHighSurrogate(text[cursorCharIndex - 1])
            && char.IsLowSurrogate(text[cursorCharIndex])
        )
        {
            cursorCharIndex--;
        }

        return cursorCharIndex;
    }

    internal static List<CompletionTokenSpan> ExtractCandidateSpans(
        string text,
        int cursorCharIndex,
        int maxPhraseWords
    )
    {
        var limit = Math.Max(1, maxPhraseWords);
        var result = new List<CompletionTokenSpan>(Math.Min(limit, 8));
        if (string.IsNullOrEmpty(text) || cursorCharIndex <= 0)
            return result;

        cursorCharIndex = NormalizeCursorCharIndex(text, cursorCharIndex);

        if (cursorCharIndex <= 0 || IsTokenBoundary(text[cursorCharIndex - 1]))
            return result;

        var wordStarts = new List<int>(Math.Min(limit, 8));
        var scan = cursorCharIndex - 1;
        while (scan >= 0 && wordStarts.Count < limit)
        {
            if (IsHardBoundary(text[scan]))
                break;

            while (scan >= 0 && !IsTokenBoundary(text[scan]))
                scan--;

            wordStarts.Add(scan + 1);

            var spaceEnd = scan;
            while (scan >= 0 && char.IsWhiteSpace(text[scan]))
                scan--;

            if (scan < 0 || IsHardBoundary(text[scan]) || scan == spaceEnd)
                break;
        }

        for (var i = wordStarts.Count - 1; i >= 0; i--)
        {
            var start = wordStarts[i];
            var length = cursorCharIndex - start;
            if (length <= 0)
                continue;

            result.Add(new CompletionTokenSpan(start, length, text.Substring(start, length)));
        }

        return result;
    }

    internal static byte[] EncodeFallbackFixedMacro(CompletionKey key)
    {
        var sb = new SeStringBuilder();
        sb.BeginMacro(MacroCode.Fixed)
            .AppendUIntExpression(key.Group)
            .AppendUIntExpression(key.RowId != 0 ? key.RowId : key.Key)
            .EndMacro();
        return sb.ToArray();
    }

    private static List<DraftAutoTranslateToken> ShiftTokensAfterEdit(
        IReadOnlyList<DraftAutoTranslateToken> tokens,
        int removedStart,
        int removedEnd,
        int delta
    )
    {
        var updated = new List<DraftAutoTranslateToken>(tokens.Count);
        foreach (var tok in tokens)
        {
            if (tok.EndCharIndex <= removedStart)
                updated.Add(tok);
            else if (tok.StartCharIndex >= removedEnd)
                updated.Add(tok with { StartCharIndex = tok.StartCharIndex + delta });
        }

        return updated;
    }

    internal static IReadOnlyList<DraftAutoTranslateToken> GetEffectiveTokenSpans(
        string text,
        IReadOnlyList<DraftAutoTranslateToken> trackedTokens
    )
    {
        if (text.IndexOf((char)SeIconChar.AutoTranslateOpen) < 0)
            return trackedTokens;

        var scanned = FindBracketTokenSpans(text);
        if (trackedTokens.Count == 0)
            return scanned;
        if (scanned.Count == 0)
            return trackedTokens;

        var merged = new List<DraftAutoTranslateToken>(trackedTokens.Count + scanned.Count);
        merged.AddRange(trackedTokens);
        foreach (var span in scanned)
        {
            var overlaps = false;
            foreach (var tok in trackedTokens)
            {
                if (span.StartCharIndex < tok.EndCharIndex && span.EndCharIndex > tok.StartCharIndex)
                {
                    overlaps = true;
                    break;
                }
            }

            if (!overlaps)
                merged.Add(span);
        }

        if (merged.Count > trackedTokens.Count)
            merged.Sort(static (a, b) => a.StartCharIndex.CompareTo(b.StartCharIndex));

        return merged;
    }

    private static List<DraftAutoTranslateToken> FindBracketTokenSpans(string text)
    {
        var openChar = (char)SeIconChar.AutoTranslateOpen;
        var closeChar = (char)SeIconChar.AutoTranslateClose;
        var list = new List<DraftAutoTranslateToken>();
        var scan = 0;
        while (scan < text.Length)
        {
            var openIndex = text.IndexOf(openChar, scan);
            if (openIndex < 0)
                break;

            var closeIndex = text.IndexOf(closeChar, openIndex + 1);
            if (closeIndex < 0)
                break;

            var nextOpen = text.IndexOf(openChar, openIndex + 1);
            if (nextOpen >= 0 && nextOpen < closeIndex)
            {
                scan = nextOpen;
                continue;
            }

            var tokenEnd = closeIndex + 1;
            list.Add(
                new DraftAutoTranslateToken(
                    openIndex,
                    tokenEnd - openIndex,
                    default,
                    text.Substring(openIndex + 1, closeIndex - openIndex - 1)
                )
            );
            scan = tokenEnd;
        }

        return list;
    }

    private static Dictionary<int, DraftAutoTranslateToken>? BuildValidatedTokenMap(
        string body,
        IReadOnlyList<DraftAutoTranslateToken>? tokens
    )
    {
        if (tokens is null || tokens.Count == 0)
            return null;

        var openChar = (char)SeIconChar.AutoTranslateOpen;
        var closeChar = (char)SeIconChar.AutoTranslateClose;
        Dictionary<int, DraftAutoTranslateToken>? map = null;
        foreach (var tok in tokens)
        {
            if (
                tok.StartCharIndex < 0
                || tok.LengthChars < 3
                || tok.EndCharIndex > body.Length
                || body[tok.StartCharIndex] != openChar
                || body[tok.EndCharIndex - 1] != closeChar
            )
            {
                continue;
            }

            if (
                !body.AsSpan(tok.StartCharIndex + 1, tok.LengthChars - 2)
                    .Equals(tok.Text.AsSpan(), StringComparison.Ordinal)
            )
            {
                continue;
            }

            map ??= new Dictionary<int, DraftAutoTranslateToken>(tokens.Count);
            map[tok.StartCharIndex] = tok;
        }

        return map;
    }

    internal static string FoldForSearch(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var needsLower = false;
        var hasNonAscii = false;
        foreach (var ch in text)
        {
            if (ch > 0x7F)
            {
                hasNonAscii = true;
                break;
            }

            if (ch is >= 'A' and <= 'Z')
                needsLower = true;
        }

        if (!hasNonAscii)
        {
            if (!needsLower)
                return text;

            return string.Create(text.Length, text, static (dst, src) =>
            {
                for (var i = 0; i < src.Length; i++)
                {
                    var ch = src[i];
                    dst[i] = ch is >= 'A' and <= 'Z' ? (char)(ch + 32) : ch;
                }
            });
        }

        string normalized;
        try
        {
            normalized = text.Normalize(NormalizationForm.FormKC);
        }
        catch (ArgumentException)
        {
            normalized = text;
        }
        var needsFold = false;
        foreach (var ch in normalized)
        {
            if (ch is >= '\u30A1' and <= '\u30F6' || char.IsUpper(ch))
            {
                needsFold = true;
                break;
            }
        }

        if (!needsFold)
            return normalized;

        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (ch is >= '\u30A1' and <= '\u30F6')
                sb.Append((char)(ch - 0x60));
            else
                sb.Append(char.ToLowerInvariant(ch));
        }

        return sb.ToString();
    }

    private static List<CompletionEntry> SearchFolded(
        CompletionEntry[] entries,
        string[] foldedEntries,
        string query,
        List<int>? candidateIndices = null,
        string? preFoldedQuery = null
    )
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        var foldedQuery = preFoldedQuery ?? FoldForSearch(query);
        if (foldedQuery.Length == 0)
            return [];

        var allowSubstring = query.Length >= 2 || HasNonAscii(query);
        var scored = new List<(int Tier, CompletionEntry Entry)>();

        if (candidateIndices is null)
        {
            for (var i = 0; i < entries.Length; i++)
                ScoreEntry(i);
        }
        else
        {
            foreach (var i in candidateIndices)
                ScoreEntry(i);
        }

        return FinalizeSearchResults(scored);

        void ScoreEntry(int i)
        {
            var foldedText = foldedEntries[i];
            if (allowSubstring)
            {
                var idx = foldedText.IndexOf(foldedQuery, StringComparison.Ordinal);
                if (idx < 0)
                    return;

                var tier =
                    idx > 0 ? 2
                    : foldedText.Length == foldedQuery.Length ? 0
                    : 1;
                scored.Add((tier, entries[i]));
            }
            else if (foldedText.StartsWith(foldedQuery, StringComparison.Ordinal))
            {
                var tier = foldedText.Length == foldedQuery.Length ? 0 : 1;
                scored.Add((tier, entries[i]));
            }
        }
    }

    private static List<CompletionEntry> FinalizeSearchResults(List<(int Tier, CompletionEntry Entry)> scored)
    {
        if (scored.Count == 0)
            return [];

        scored.Sort(
            static (a, b) =>
            {
                var tier = a.Tier.CompareTo(b.Tier);
                if (tier != 0)
                    return tier;

                var len = a.Entry.Text.Length.CompareTo(b.Entry.Text.Length);
                if (len != 0)
                    return len;

                var cat = a.Entry.CategoryIndex.CompareTo(b.Entry.CategoryIndex);
                if (cat != 0)
                    return cat;

                return StringComparer.OrdinalIgnoreCase.Compare(a.Entry.Text, b.Entry.Text);
            }
        );

        var results = new List<CompletionEntry>(Math.Min(scored.Count, MaxSearchResults));
        var seen = new HashSet<CompletionKey>();
        foreach (var (_, entry) in scored)
        {
            if (!seen.Add(entry.Key))
                continue;

            results.Add(entry);
            if (results.Count >= MaxSearchResults)
                break;
        }

        return results;
    }

    private static int CountWords(string text)
    {
        var count = 0;
        var inWord = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }

        return count;
    }

    private void SetCatalog(IReadOnlyList<CompletionCategory> builtCategories)
    {
        var flat = new List<CompletionEntry>();
        var folded = new List<string>();
        var byText = new Dictionary<string, CompletionEntry>(StringComparer.Ordinal);
        var maxWords = 1;
        foreach (var category in builtCategories)
        {
            foreach (var entry in category.Entries)
            {
                flat.Add(entry);
                folded.Add(FoldForSearch(entry.Text));
                var words = CountWords(entry.Text);
                if (words > maxWords)
                    maxWords = words;
                if (entry.Key.IsAutoTranslate)
                    byText.TryAdd(entry.Text, entry);
            }
        }

        lock (sync)
        {
            categories = builtCategories;
            allEntries = [.. flat];
            foldedEntries = [.. folded];
            entriesByText = byText;
            maxCatalogPhraseWords = maxWords;
            ready = builtCategories.Count > 0;
        }
    }

    private bool TryResolveCatalogEntry(string displayText, out CompletionEntry entry)
    {
        lock (sync)
            return entriesByText.TryGetValue(displayText, out entry!);
    }

    private unsafe byte[] EncodeAutoTranslateBytes(CompletionKey key)
    {
        if (useGameModule)
        {
            try
            {
                var ui = UIModule.Instance();
                if (ui is not null)
                {
                    var dataStruct = new CategoryData.CompletionDataStruct
                    {
                        Group = key.Group,
                        Key = key.Key,
                        RowId = key.RowId,
                    };
                    Utf8String output = default;
                    Utf8String display = default;
                    output.Ctor();
                    display.Ctor();
                    try
                    {
                        ui->CompletionModule.GetSelection(&dataStruct, 0, &output, &display);
                        var span = output.AsSpan();
                        if (!span.IsEmpty)
                            return span.ToArray();
                    }
                    finally
                    {
                        output.Dtor();
                        display.Dtor();
                    }
                }
            }
            catch (Exception ex)
            {
                log?.Warning(ex, "Native completion encoding failed; falling back to SeStringBuilder.");
            }
        }

        return EncodeFallbackFixedMacro(key);
    }

    private string ReadUtf8Text(ReadOnlySpan<byte> span)
    {
        if (span.IsEmpty)
            return string.Empty;

        if (span.IndexOf((byte)0x02) >= 0)
            return ChatTextExtractor.ExtractText(new ReadOnlySeString(span.ToArray()), evaluator);

        return Encoding.UTF8.GetString(span);
    }

    private static bool IsHardBoundary(char ch) =>
        ch == (char)SeIconChar.AutoTranslateOpen || ch == (char)SeIconChar.AutoTranslateClose;

    private static bool IsTokenBoundary(char ch) => char.IsWhiteSpace(ch) || IsHardBoundary(ch);

    private static bool HasNonAscii(string value)
    {
        foreach (var ch in value)
        {
            if (ch > 0x7F)
                return true;
        }

        return false;
    }

    private static void WriteUtf8(MemoryStream stream, ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
            return;

        var byteCount = Encoding.UTF8.GetByteCount(text);
        var rented = new byte[byteCount];
        Encoding.UTF8.GetBytes(text, rented);
        stream.Write(rented, 0, rented.Length);
    }
}
