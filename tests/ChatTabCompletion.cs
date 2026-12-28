#!/usr/bin/env dotnet
// dotnet run --file tests/ChatTabCompletion.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;

var pluginPath = Path.GetFullPath(args.Length == 0 ? "src/FFXIVMomoTalk/bin/Debug/FFXIVMomoTalk.dll" : args[0]);
var dalamudPath = Environment.GetEnvironmentVariable("DALAMUD_HOME")
    ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "XIVLauncher",
        "addon",
        "Hooks",
        "dev"
    );
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var path = Path.Combine(Path.GetDirectoryName(pluginPath)!, $"{name.Name}.dll");
    if (!File.Exists(path))
        path = Path.Combine(dalamudPath, $"{name.Name}.dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(Path.GetFullPath(path)) : null;
};

const char OpenIcon = '\uE040';
const char CloseIcon = '\uE041';

var plugin = Assembly.LoadFrom(pluginPath);
var completionKeyType = TypeOf("CompletionKey");
var completionEntryType = TypeOf("CompletionEntry");
var completionCategoryType = TypeOf("CompletionCategory");
var draftTokenType = TypeOf("DraftAutoTranslateToken");
var completionServiceType = TypeOf("ChatCompletionService");
var chatSenderType = TypeOf("ChatSender");
var sendTargetType = TypeOf("SendTarget");
var conversationKeyType = TypeOf("ConversationKey");
var popupStateType = plugin.GetType("FFXIVMomoTalk.Windows.ChatCompletionPopupState", throwOnError: true)!;

object MakeKey(ushort group, ushort key, uint rowId) => Activator.CreateInstance(completionKeyType, group, key, rowId)!;

object MakeEntry(ushort group, ushort key, uint rowId, string text, int catIdx, string catName) =>
    Activator.CreateInstance(completionEntryType, MakeKey(group, key, rowId), text, catIdx, catName)!;

IList MakeTypedList(Type itemType, params object[] items)
{
    var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType))!;
    foreach (var item in items)
        list.Add(item);
    return list;
}

object MakeCategory(string name, params object[] entries) =>
    Activator.CreateInstance(completionCategoryType, name, MakeTypedList(completionEntryType, entries))!;

var hello = MakeEntry(2, 1, 1, "Hello!", 0, "Greetings");
var goodGame = MakeEntry(2, 2, 2, "Good game!", 0, "Greetings");
var goodMorning = MakeEntry(2, 3, 3, "Good morning!", 0, "Greetings");
var niceToMeetYou = MakeEntry(2, 5, 5, "Nice to meet you.", 0, "Greetings");
var yoroshiku = MakeEntry(2, 4, 4, "よろしくお願いします", 0, "Greetings");
var fire1 = MakeEntry(12, 0, 141, "Fire", 1, "Actions");
var fire3 = MakeEntry(12, 0, 152, "Fire III", 1, "Actions");
var dupeAction = MakeEntry(12, 0, 999, "Hello!", 1, "Actions");
var textCmd = MakeEntry(100, 1, 1, "/dance", 2, "Text Commands");

var categories = MakeTypedList(
    completionCategoryType,
    MakeCategory("Greetings", hello, goodGame, goodMorning, niceToMeetYou, yoroshiku),
    MakeCategory("Actions", fire1, fire3, dupeAction),
    MakeCategory("Text Commands", textCmd)
);

var service = completionServiceType
    .GetMethod("FromCategories", BindingFlags.Static | BindingFlags.NonPublic)!
    .Invoke(null, [categories])!;

var applyMethod = completionServiceType.GetMethod("ApplyReplacement", BindingFlags.Static | BindingFlags.NonPublic)!;
var reconcileMethod = completionServiceType.GetMethod(
    "ReconcileDraftEdit",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var snapCursorMethod = completionServiceType.GetMethod(
    "TrySnapCursorOutsideTokens",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var toCharMethod = completionServiceType.GetMethod(
    "Utf8ByteOffsetToCharIndex",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var toByteMethod = completionServiceType.GetMethod(
    "CharIndexToUtf8ByteOffset",
    BindingFlags.Static | BindingFlags.NonPublic
)!;

// 1. Empty / trailing whitespace returns empty query (triggers Category Browse mode)
var emptyRes = Search(service, "hello ", 6);
Assert(GetAs<string>(Get(emptyRes, "Token")!, "Query") == string.Empty, "Trailing space should yield empty query.");
Assert(CountOf(Get(emptyRes, "Matches")!) == 0, "Empty query should have 0 matches.");

// 2. Multi-word phrase extraction (2-word and 4-word phrases)
var phraseRes = Search(service, "hey good ga", 11);
var phraseToken = Get(phraseRes, "Token")!;
Assert(GetAs<string>(phraseToken, "Query") == "good ga", "Expected multi-word query 'good ga'.");
Assert(GetAs<int>(phraseToken, "StartCharIndex") == 4, "Expected StartCharIndex 4.");
var phraseMatches = ToList(Get(phraseRes, "Matches")!);
Assert(
    phraseMatches.Count == 1 && GetAs<string>(phraseMatches[0], "Text") == "Good game!",
    "Expected exact match 'Good game!'."
);

var longPhraseRes = Search(service, "Nice to meet y", 14);
var longPhraseToken = Get(longPhraseRes, "Token")!;
Assert(GetAs<string>(longPhraseToken, "Query") == "Nice to meet y", "Expected 4-word query 'Nice to meet y'.");
Assert(GetAs<int>(longPhraseToken, "StartCharIndex") == 0, "Expected StartCharIndex 0 for 4-word phrase.");
var longPhraseMatches = ToList(Get(longPhraseRes, "Matches")!);
Assert(
    longPhraseMatches.Count == 1 && GetAs<string>(longPhraseMatches[0], "Text") == "Nice to meet you.",
    "Expected match 'Nice to meet you.'."
);
var longArgs = new object?[]
{
    "Nice to meet y",
    MakeTypedList(draftTokenType),
    longPhraseToken,
    longPhraseMatches[0],
    0,
    null,
};
var longReplaced = (string)applyMethod.Invoke(null, longArgs)!;
Assert(
    longReplaced == $"{OpenIcon}Nice to meet you.{CloseIcon}",
    $"4-word replacement duplicated prefix: {longReplaced}"
);

// 3. Exact > Prefix > Substring ranking and case/kana insensitivity
var fireRes = Search(service, "fire", 4);
var fireMatches = ToList(Get(fireRes, "Matches")!);
Assert(fireMatches.Count == 2, "Expected 2 Fire matches.");
Assert(GetAs<string>(fireMatches[0], "Text") == "Fire", "Exact match 'Fire' should rank first.");
Assert(GetAs<string>(fireMatches[1], "Text") == "Fire III", "Prefix match 'Fire III' should rank second.");

var kanaRes = Search(service, "ヨロシク", 4);
var kanaMatches = ToList(Get(kanaRes, "Matches")!);
Assert(
    kanaMatches.Count == 1 && GetAs<string>(kanaMatches[0], "Text") == "よろしくお願いします",
    "Katakana query should match Hiragana entry."
);

// 4. Hard boundary after AutoTranslateClose stops token extraction
var afterTokenText = $"{OpenIcon}Hello!{CloseIcon}fir";
var afterRes = Search(service, afterTokenText, afterTokenText.Length);
Assert(GetAs<string>(Get(afterRes, "Token")!, "Query") == "fir", "Token after AutoTranslateClose should be 'fir'.");

// 5. Replacement + cursor positioning + UTF-8 byte offset round-trip + Group 100 plain text
var replaceArgs = new object?[]
{
    "hey good ga!",
    MakeTypedList(draftTokenType),
    phraseToken,
    phraseMatches[0],
    0,
    null,
};
var replaced = (string)applyMethod.Invoke(null, replaceArgs)!;
var newCursorChar = (int)replaceArgs[4]!;
Assert(replaced == $"hey {OpenIcon}Good game!{CloseIcon}!", $"Unexpected replaced text: {replaced}");
Assert(newCursorChar == 4 + 1 + "Good game!".Length + 1, "Cursor should land immediately after AutoTranslateClose.");
Assert(CountOf(replaceArgs[5]!) == 1, "ApplyReplacement should record 1 DraftAutoTranslateToken.");

var utf8Bytes = (int)toByteMethod.Invoke(null, [replaced, newCursorChar])!;
var roundTripChar = (int)toCharMethod.Invoke(null, [replaced, utf8Bytes])!;
Assert(roundTripChar == newCursorChar, "UTF-8 byte offset round-trip failed for AutoTranslate icons.");

var cmdToken = Activator.CreateInstance(TypeOf("CompletionTokenSpan"), 0, 4, "/dan")!;
var cmdArgs = new object?[] { "/dan", MakeTypedList(draftTokenType), cmdToken, textCmd, 0, null };
var cmdReplaced = (string)applyMethod.Invoke(null, cmdArgs)!;
Assert(cmdReplaced == "/dance", $"Group 100 command should insert plain text, got: {cmdReplaced}");
Assert(CountOf(cmdArgs[5]!) == 0, "Group 100 command must not record an AutoTranslate token.");

// 6. Wire command encoding with independent hardcoded MacroCode.Fixed bytes + per-draft disambiguation
byte[] expectedHelloBytes = [0x02, 0x2E, 0x03, 0x03, 0x02, 0x03];
byte[] expectedDupeBytes = [0x02, 0x2E, 0x05, 0x0D, 0xF2, 0x03, 0xE7, 0x03];

var sender = Activator.CreateInstance(chatSenderType, null, null, null, null, null, null)!;
chatSenderType.GetProperty("Completion")!.SetValue(sender, service);
var target = Activator.CreateInstance(
    sendTargetType,
    conversationKeyType.GetMethod("TempAlliance")!.Invoke(null, null)!,
    "/a",
    null
)!;
var tryBuildEncoded = chatSenderType.GetMethod(
    "TryBuildEncodedCommand",
    BindingFlags.Instance | BindingFlags.NonPublic
)!;

// Build Draft A with Greeting Hello! (2,1,1) and Draft B with Action Hello! (12,0,999)
var spanA = Activator.CreateInstance(TypeOf("CompletionTokenSpan"), 3, 2, "he")!;
var argsA = new object?[] { "Hi he", MakeTypedList(draftTokenType), spanA, hello, 0, null };
var draftAText = (string)applyMethod.Invoke(null, argsA)!;
var draftATokens = argsA[5]!;

var spanB = Activator.CreateInstance(TypeOf("CompletionTokenSpan"), 0, 2, "he")!;
var argsB = new object?[] { "he", MakeTypedList(draftTokenType), spanB, dupeAction, 0, null };
var draftBText = (string)applyMethod.Invoke(null, argsB)!;
var draftBTokens = argsB[5]!;

// Sending Draft B then Draft A must encode each draft's own key without cross-talk
var encB = new object?[] { target, draftBText, draftBTokens, null, null, null, null };
Assert((bool)tryBuildEncoded.Invoke(sender, encB)!, "Draft B TryBuildEncodedCommand failed.");
Assert(
    ((byte[])encB[5]!).AsSpan().SequenceEqual(Concat(Encoding.UTF8.GetBytes("/a "), expectedDupeBytes)),
    "Draft B did not encode Action Hello! (12,0,999)."
);

var encA = new object?[] { target, draftAText, draftATokens, null, null, null, null };
Assert((bool)tryBuildEncoded.Invoke(sender, encA)!, "Draft A TryBuildEncodedCommand failed.");
Assert(
    ((byte[])encA[5]!).AsSpan().SequenceEqual(Concat(Encoding.UTF8.GetBytes("/a Hi "), expectedHelloBytes)),
    "Draft A did not retain Greeting Hello! (2,1,1) after Draft B selection."
);

// Single draft containing BOTH identical-text tokens with different keys (plus leading/trailing spaces)
var leadSpan1 = Activator.CreateInstance(TypeOf("CompletionTokenSpan"), 5, 2, "he")!;
var leadArgs1 = new object?[] { "  Hi he", MakeTypedList(draftTokenType), leadSpan1, hello, 0, null };
var leadText1 = (string)applyMethod.Invoke(null, leadArgs1)!;
var leadTokens1 = leadArgs1[5]!;
var secondSpan = Activator.CreateInstance(TypeOf("CompletionTokenSpan"), leadText1.Length + 1, 2, "he")!;
var combinedArgs = new object?[] { leadText1 + " he  ", leadTokens1, secondSpan, dupeAction, 0, null };
var bothText = (string)applyMethod.Invoke(null, combinedArgs)!;
var bothTokens = combinedArgs[5]!;
var encBoth = new object?[] { target, bothText, bothTokens, null, null, null, null };
Assert((bool)tryBuildEncoded.Invoke(sender, encBoth)!, "Combined same-name draft failed.");
var expectedBoth = Concat(
    Concat(Encoding.UTF8.GetBytes("/a Hi "), expectedHelloBytes),
    Concat(Encoding.UTF8.GetBytes(" "), expectedDupeBytes)
);
Assert(
    ((byte[])encBoth[5]!).AsSpan().SequenceEqual(expectedBoth),
    "Same draft with two same-name tokens did not encode distinct keys (with leading-space rebase)."
);

// Unresolved brackets degrade gracefully to literal UTF-8
var encUnresolved = new object?[] { target, $"{OpenIcon}NotInDictionary{CloseIcon}", null, null, null, null, null };
Assert((bool)tryBuildEncoded.Invoke(sender, encUnresolved)!, "Unresolved token should degrade to plain UTF-8.");
Assert(
    ((byte[])encUnresolved[5]!)
        .AsSpan()
        .SequenceEqual(Encoding.UTF8.GetBytes($"/a {OpenIcon}NotInDictionary{CloseIcon}")),
    "Unresolved token bytes mismatch."
);

// Exact 499 / 500 / 501 encoded byte boundary with AutoTranslate token
// "/a " (3) + expectedHelloBytes (6) = 9 bytes
var enc499 = new object?[]
{
    target,
    new string('a', 490) + $"{OpenIcon}Hello!{CloseIcon}",
    null,
    null,
    null,
    null,
    null,
};
Assert((bool)tryBuildEncoded.Invoke(sender, enc499)!, "499-byte encoded command must succeed.");
Assert(((byte[])enc499[5]!).Length == 499, $"Expected 499 bytes, got {((byte[])enc499[5]!).Length}.");

var enc500 = new object?[]
{
    target,
    new string('a', 491) + $"{OpenIcon}Hello!{CloseIcon}",
    null,
    null,
    null,
    null,
    null,
};
Assert((bool)tryBuildEncoded.Invoke(sender, enc500)!, "500-byte encoded command must succeed.");
Assert(((byte[])enc500[5]!).Length == 500, $"Expected 500 bytes, got {((byte[])enc500[5]!).Length}.");

var enc501 = new object?[]
{
    target,
    new string('a', 492) + $"{OpenIcon}Hello!{CloseIcon}",
    null,
    null,
    null,
    null,
    null,
};
Assert(!(bool)tryBuildEncoded.Invoke(sender, enc501)!, "501-byte encoded command must be rejected.");
Assert((string)enc501[6]! == "MessageTooLong", "Expected MessageTooLong at 501 bytes.");

// 7. ReconcileDraftEdit: atomic deletion, internal insertion rejection, internal replacement expansion, adjacent tokens
var tokHello = Activator.CreateInstance(draftTokenType, 3, 8, MakeKey(2, 1, 1), "Hello!")!;
var tokHelloAt0 = Activator.CreateInstance(draftTokenType, 0, 8, MakeKey(2, 1, 1), "Hello!")!;
var tokGoodGameAt8 = Activator.CreateInstance(draftTokenType, 8, 12, MakeKey(2, 2, 2), "Good game!")!;

var bsArgs = new object?[]
{
    $"Hi {OpenIcon}Hello!{CloseIcon}",
    MakeTypedList(draftTokenType, tokHello),
    $"Hi {OpenIcon}Hello!",
    10,
    null,
    0,
    null,
};
Assert((bool)reconcileMethod.Invoke(null, bsArgs)!, "Backspace after AutoTranslateClose should collapse token.");
Assert((string)bsArgs[4]! == "Hi " && (int)bsArgs[5]! == 3 && CountOf(bsArgs[6]!) == 0, "Backspace collapse mismatch.");

var delArgs = new object?[]
{
    $"Hi {OpenIcon}Hello!{CloseIcon} ok",
    MakeTypedList(draftTokenType, tokHello),
    $"Hi Hello!{CloseIcon} ok",
    3,
    null,
    0,
    null,
};
Assert((bool)reconcileMethod.Invoke(null, delArgs)!, "Delete before AutoTranslateOpen should collapse token.");
Assert(
    (string)delArgs[4]! == "Hi  ok" && (int)delArgs[5]! == 3 && CountOf(delArgs[6]!) == 0,
    "Delete collapse mismatch."
);

var insArgs = new object?[]
{
    $"{OpenIcon}Hello!{CloseIcon}",
    MakeTypedList(draftTokenType, tokHelloAt0),
    $"{OpenIcon}HeXllo!{CloseIcon}",
    4,
    null,
    0,
    null,
};
Assert((bool)reconcileMethod.Invoke(null, insArgs)!, "Insertion inside token must be rejected.");
Assert(
    (string)insArgs[4]! == $"{OpenIcon}Hello!{CloseIcon}" && CountOf(insArgs[6]!) == 1,
    "Internal insertion corrupted token."
);

var repArgs = new object?[]
{
    $"{OpenIcon}Hello!{CloseIcon}",
    MakeTypedList(draftTokenType, tokHelloAt0),
    $"{OpenIcon}Hallo!{CloseIcon}",
    3,
    null,
    0,
    null,
};
Assert((bool)reconcileMethod.Invoke(null, repArgs)!, "Replacement inside token must expand atomically.");
Assert(
    (string)repArgs[4]! == "a" && (int)repArgs[5]! == 1 && CountOf(repArgs[6]!) == 0,
    "Internal replacement mismatch."
);

var adjArgs = new object?[]
{
    $"{OpenIcon}Hello!{CloseIcon}{OpenIcon}Good game!{CloseIcon}",
    MakeTypedList(draftTokenType, tokHelloAt0, tokGoodGameAt8),
    $"{OpenIcon}Hello!{CloseIcon}{OpenIcon}Good game!",
    19,
    null,
    0,
    null,
};
Assert((bool)reconcileMethod.Invoke(null, adjArgs)!, "Adjacent tokens should collapse only edited token.");
Assert(
    (string)adjArgs[4]! == $"{OpenIcon}Hello!{CloseIcon}" && (int)adjArgs[5]! == 8 && CountOf(adjArgs[6]!) == 1,
    "Adjacent collapse mismatch."
);

var shiftArgs = new object?[]
{
    $"Hi {OpenIcon}Hello!{CloseIcon}",
    MakeTypedList(draftTokenType, tokHello),
    $"Hey {OpenIcon}Hello!{CloseIcon}",
    3,
    null,
    0,
    null,
};
Assert(!(bool)reconcileMethod.Invoke(null, shiftArgs)!, "Edit outside token must not alter text.");
var shiftedTokens = ToList(shiftArgs[6]!);
Assert(
    shiftedTokens.Count == 1 && GetAs<int>(shiftedTokens[0], "StartCharIndex") == 4,
    "Edit before token must shift StartCharIndex."
);

// Cursor snapping skips over AutoTranslate token cleanly
var snapRight = new object?[] { MakeTypedList(draftTokenType, tokHelloAt0), 1, 0, 0 };
Assert(
    (bool)snapCursorMethod.Invoke(null, snapRight)! && (int)snapRight[3]! == 8,
    "Cursor moving right into token should snap to end."
);
var snapLeft = new object?[] { MakeTypedList(draftTokenType, tokHelloAt0), 7, 8, 0 };
Assert(
    (bool)snapCursorMethod.Invoke(null, snapLeft)! && (int)snapLeft[3]! == 0,
    "Cursor moving left into token should snap to start."
);

// Mixed pasted + tracked Tab-inserted tokens stay atomic and shift tracked tokens properly
var tokGoodGameAt9 = Activator.CreateInstance(draftTokenType, 9, 12, MakeKey(2, 2, 2), "Good game!")!;
var mixedPrev = $"{OpenIcon}Hello!{CloseIcon} {OpenIcon}Good game!{CloseIcon}";
var mixedTracked = MakeTypedList(draftTokenType, tokGoodGameAt9);
var mixedBsArgs = new object?[]
{
    mixedPrev,
    mixedTracked,
    $"{OpenIcon}Hello! {OpenIcon}Good game!{CloseIcon}",
    7,
    null,
    0,
    null,
};
Assert(
    (bool)reconcileMethod.Invoke(null, mixedBsArgs)!,
    "Backspacing pasted token alongside tracked token should collapse pasted token atomically."
);
var mixedBsShifted = ToList(mixedBsArgs[6]!);
Assert(
    (string)mixedBsArgs[4]! == $" {OpenIcon}Good game!{CloseIcon}"
        && (int)mixedBsArgs[5]! == 0
        && mixedBsShifted.Count == 1
        && GetAs<int>(mixedBsShifted[0], "StartCharIndex") == 1,
    "Mixed backspace collapse or tracked token shift mismatch."
);

var mixedInsArgs = new object?[]
{
    mixedPrev,
    mixedTracked,
    $"{OpenIcon}HeXllo!{CloseIcon} {OpenIcon}Good game!{CloseIcon}",
    4,
    null,
    0,
    null,
};
Assert(
    (bool)reconcileMethod.Invoke(null, mixedInsArgs)!,
    "Insertion inside pasted token alongside tracked token must be rejected."
);
Assert(
    (string)mixedInsArgs[4]! == mixedPrev && CountOf(mixedInsArgs[6]!) == 1,
    "Mixed internal insertion corrupted text or tracked tokens."
);

var getEffectiveMethod = completionServiceType.GetMethod(
    "GetEffectiveTokenSpans",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var mixedEffective = getEffectiveMethod.Invoke(null, [mixedPrev, mixedTracked])!;
Assert(CountOf(mixedEffective) == 2, "GetEffectiveTokenSpans should include both pasted and tracked tokens.");
var mixedSnap = new object?[] { mixedEffective, 2, 0, 0 };
Assert(
    (bool)snapCursorMethod.Invoke(null, mixedSnap)! && (int)mixedSnap[3]! == 8,
    "Cursor snapping with mixed tokens must snap outside pasted token."
);

// 8. ChatCompletionPopupState.ResetAll clears pending edits and conversation binding
var popup = Activator.CreateInstance(popupStateType)!;
popupStateType.GetField("IsOpen")!.SetValue(popup, true);
popupStateType
    .GetField("PendingEditConversation")!
    .SetValue(popup, conversationKeyType.GetMethod("TempAlliance")!.Invoke(null, null));
popupStateType.GetField("PendingTextReplacement")!.SetValue(popup, "stale");
popupStateType.GetField("PendingCursorOnlyBytePos")!.SetValue(popup, 5);
popupStateType.GetField("RefocusInputNextFrame")!.SetValue(popup, true);
popupStateType.GetMethod("ResetAll")!.Invoke(popup, null);
Assert(!(bool)popupStateType.GetField("IsOpen")!.GetValue(popup)!, "ResetAll must close popup.");
Assert(
    popupStateType.GetField("PendingEditConversation")!.GetValue(popup) is null,
    "ResetAll must clear PendingEditConversation."
);
Assert(
    popupStateType.GetField("PendingTextReplacement")!.GetValue(popup) is null,
    "ResetAll must clear PendingTextReplacement."
);
Assert(
    popupStateType.GetField("PendingCursorOnlyBytePos")!.GetValue(popup) is null,
    "ResetAll must clear PendingCursorOnlyBytePos."
);
Assert(
    !(bool)popupStateType.GetField("RefocusInputNextFrame")!.GetValue(popup)!,
    "ResetAll must clear RefocusInputNextFrame."
);

// 9. Pre-folded search + tail pre-filter edge cases (fullwidth, halfwidth kana, voiced marks, 1-char ASCII tail)
var foldedCatalog = MakeTypedList(
    completionCategoryType,
    MakeCategory(
        "EdgeCases",
        MakeEntry(1, 1, 101, "Fire", 0, "EdgeCases"),
        MakeEntry(1, 2, 102, "よろしくお願いします", 0, "EdgeCases"),
        MakeEntry(1, 3, 103, "がんばれ！", 0, "EdgeCases"),
        MakeEntry(1, 4, 104, "You have a party", 0, "EdgeCases")
    )
);
var foldedSvc = completionServiceType
    .GetMethod("FromCategories", BindingFlags.Static | BindingFlags.NonPublic)!
    .Invoke(null, [foldedCatalog])!;
var fullwidthHit = Search(foldedSvc, "Ｆｉｒｅ", 4);
Assert(
    CountOf(Get(fullwidthHit, "Matches")!) == 1
        && GetAs<string>(ToList(Get(fullwidthHit, "Matches")!)[0], "Text") == "Fire",
    "Fullwidth Latin query must match ASCII entry."
);
var halfKanaHit = Search(foldedSvc, "ﾖﾛｼｸ", 4);
Assert(
    CountOf(Get(halfKanaHit, "Matches")!) == 1
        && GetAs<string>(ToList(Get(halfKanaHit, "Matches")!)[0], "Text") == "よろしくお願いします",
    "Halfwidth katakana query must match hiragana entry."
);
var voicedKanaHit = Search(foldedSvc, "ｶﾞ", 2);
Assert(
    CountOf(Get(voicedKanaHit, "Matches")!) == 1
        && GetAs<string>(ToList(Get(voicedKanaHit, "Matches")!)[0], "Text") == "がんばれ！",
    "Halfwidth voiced katakana query must match voiced hiragana entry."
);
var oneCharTailHit = Search(foldedSvc, "have a", 6);
Assert(
    CountOf(Get(oneCharTailHit, "Matches")!) == 1
        && GetAs<string>(ToList(Get(oneCharTailHit, "Matches")!)[0], "Text") == "You have a party",
    "Multi-word query ending with 1-char ASCII token must still match substring phrase."
);
var noMatchSentence = Search(foldedSvc, "this phrase definitely zzznotfound", 34);
Assert(CountOf(Get(noMatchSentence, "Matches")!) == 0, "Non-matching multi-word sentence must return zero matches.");

var splitSurrogate = Search(foldedSvc, "😀", 1);
Assert(
    GetAs<int>(Get(splitSurrogate, "Token")!, "StartCharIndex") == 0
        && GetAs<string>(Get(splitSurrogate, "Token")!, "Query") == ""
        && CountOf(Get(splitSurrogate, "Matches")!) == 0,
    "Cursor landing mid-surrogate must step back to StartCharIndex 0 and return empty query."
);
var splitAfterWord = Search(foldedSvc, "Fire😀", 5);
Assert(
    GetAs<string>(Get(splitAfterWord, "Token")!, "Query") == "Fire" && CountOf(Get(splitAfterWord, "Matches")!) == 1,
    "Cursor landing mid-surrogate after a word must step back to the preceding valid boundary."
);
var foldMethod = completionServiceType.GetMethod("FoldForSearch", BindingFlags.Static | BindingFlags.NonPublic)!;
Assert(
    (string)foldMethod.Invoke(null, ["\uD83DFire"])! == "\uD83Dfire",
    "FoldForSearch must tolerate unpaired surrogates without throwing."
);
var unpairedSearch = Search(foldedSvc, "\uD83D", 1);
Assert(
    CountOf(Get(unpairedSearch, "Matches")!) == 0,
    "SearchAtCursor must tolerate an unpaired surrogate query without throwing."
);

Console.WriteLine("ChatTabCompletion passed!");

Type TypeOf(string name) => plugin.GetType($"FFXIVMomoTalk.Chat.{name}", throwOnError: true)!;
object Search(object svc, string txt, int cursor) =>
    completionServiceType.GetMethod("SearchAtCursor")!.Invoke(svc, [txt, cursor])!;
object? Get(object targetObj, string prop) => targetObj.GetType().GetProperty(prop)!.GetValue(targetObj);
T GetAs<T>(object targetObj, string prop) => (T)Get(targetObj, prop)!;
int CountOf(object listObj) => ((ICollection)listObj).Count;
List<object> ToList(object listObj) => [.. ((IEnumerable)listObj).Cast<object>()];
byte[] Concat(byte[] a, byte[] b)
{
    var r = new byte[a.Length + b.Length];
    Buffer.BlockCopy(a, 0, r, 0, a.Length);
    Buffer.BlockCopy(b, 0, r, a.Length, b.Length);
    return r;
}
void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
