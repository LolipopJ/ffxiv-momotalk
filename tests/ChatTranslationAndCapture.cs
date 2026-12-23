#!/usr/bin/env dotnet
// dotnet run --file tests/ChatTranslationAndCapture.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;
using System.Text;

var pluginPath = Path.GetFullPath("src/FFXIVMomoTalk/bin/Debug/FFXIVMomoTalk.dll");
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

var plugin = Assembly.LoadFrom(pluginPath);
var dalamud = Assembly.LoadFrom(Path.Combine(dalamudPath, "Dalamud.dll"));

// 1. User-configured regex message filtering
var chatCapture = plugin.GetType("FFXIVMomoTalk.Chat.ChatCapture", throwOnError: true)!;
var mapChat = chatCapture.GetMethod("TryMapChatType", BindingFlags.Static | BindingFlags.NonPublic)!;
var buildCommand = plugin
    .GetType("FFXIVMomoTalk.Chat.ChatSender")!
    .GetMethod("TryBuildCommand", BindingFlags.Static | BindingFlags.NonPublic)!;
foreach (var channel in new[] { "Alliance", "Shout", "Yell", "Party", "CrossParty" })
{
    var type = mapChat.GetParameters()[0].ParameterType;
    object?[] mapped = [Enum.Parse(type, channel), null, null];
    var partyChannel = channel is "Party" or "CrossParty";
    Check(
        (bool)mapChat.Invoke(null, mapped)! && mapped[1]!.ToString() == (partyChannel ? "Static" : "TempAlliance"),
        channel
    );
    var key = plugin
        .GetType("FFXIVMomoTalk.Chat.ConversationKey")!
        .GetMethod(partyChannel ? "TempParty" : "TempAlliance")!
        .Invoke(null, null);
    var prefix = partyChannel ? "/p" : "/a";
    var target = Activator.CreateInstance(buildCommand.GetParameters()[0].ParameterType, key, prefix, null);
    object?[] commandArgs = [target, "hello", null, null, null];
    Check((bool)buildCommand.Invoke(null, commandArgs)! && (string)commandArgs[3]! == prefix + " hello", channel);
}
var shouldFilter = chatCapture.GetMethod("ShouldFilterMessage", BindingFlags.Static | BindingFlags.NonPublic)!;
var readPeer = chatCapture.GetMethod("ReadPeer", BindingFlags.Static | BindingFlags.NonPublic)!;
var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;
var seStringType = dalamud.GetType("Dalamud.Game.Text.SeStringHandling.SeString", throwOnError: true)!;
var payloadType = dalamud.GetType("Dalamud.Game.Text.SeStringHandling.Payload", throwOnError: true)!;
var textPayloadType = dalamud.GetType("Dalamud.Game.Text.SeStringHandling.Payloads.TextPayload", throwOnError: true)!;
var playerPayloadType = dalamud.GetType(
    "Dalamud.Game.Text.SeStringHandling.Payloads.PlayerPayload",
    throwOnError: true
)!;

object MakeSeString(params object[] payloads)
{
    var arr = Array.CreateInstance(payloadType, payloads.Length);
    for (var i = 0; i < payloads.Length; i++)
        arr.SetValue(payloads[i], i);
    return Activator.CreateInstance(seStringType, [arr])!;
}

var tellPeerType = plugin.GetType("FFXIVMomoTalk.Chat.TellPeer", throwOnError: true)!;
var souSender = MakeSeString(
    Activator.CreateInstance(textPayloadType, ["▲"])!,
    Activator.CreateInstance(playerPayloadType, ["Sou Taro", 72u])!,
    Activator.CreateInstance(textPayloadType, ["Sou T."])!
);
var souPeer = Activator.CreateInstance(tellPeerType, ["Sou Taro", 72u, null, true])!;

var ctWithPayload = MakeSeString(
    Activator.CreateInstance(textPayloadType, ["\uE0B2[CT] "])!,
    Activator.CreateInstance(playerPayloadType, ["Akatsuki Bridge", 72u])!,
    Activator.CreateInstance(textPayloadType, ["Akatsuki B-bridge"])!
);
var ctWithPayloadPeer = Activator.CreateInstance(tellPeerType, ["Akatsuki Bridge", 72u, null, true])!;

var ctPlain = MakeSeString(Activator.CreateInstance(textPayloadType, ["[CT] Akatsuki B-bridge"])!);
var ctPlainPeer = readPeer.Invoke(null, [ctPlain])!;

dynamic filterConfig = Activator.CreateInstance(configType)!;
Check(
    filterConfig.SenderFilterRegex == string.Empty && filterConfig.MessageFilterRegex == string.Empty,
    "Regex filters should default to empty strings."
);
Check(
    !(bool)shouldFilter.Invoke(null, [filterConfig, souSender, souPeer, "こんばんわわわわわ～。"])!
        && !(bool)shouldFilter.Invoke(null, [filterConfig, ctPlain, ctPlainPeer, "Translated line"])!,
    "Empty filter regexes should not filter any sender or message."
);

filterConfig.SenderFilterRegex = @"^\[CT\]";
Check(
    (bool)shouldFilter.Invoke(null, [filterConfig, ctPlain, ctPlainPeer, "Hello"])!
        && (bool)shouldFilter.Invoke(null, [filterConfig, ctWithPayload, ctWithPayloadPeer, "Hello"])!,
    "SenderFilterRegex should match visible sender text after stripping PUA icons, including senders with PlayerPayload."
);
Check(
    !(bool)shouldFilter.Invoke(null, [filterConfig, souSender, souPeer, "こんばんわわわわわ～。"])!,
    "SenderFilterRegex should not filter unrelated real players with custom icons."
);

filterConfig.SenderFilterRegex = "Sou Taro";
Check(
    (bool)shouldFilter.Invoke(null, [filterConfig, souSender, souPeer, "Hi"])!,
    "SenderFilterRegex should also check resolved PlayerPayload player name."
);

filterConfig.SenderFilterRegex = @"^\[CT\]";
filterConfig.MessageFilterRegex = @"^\[CT\]|广告";
Check(
    (bool)shouldFilter.Invoke(null, [filterConfig, souSender, souPeer, "[CT] translated"])!
        && (bool)shouldFilter.Invoke(null, [filterConfig, souSender, souPeer, "最新广告"])!,
    "MessageFilterRegex should filter matching message bodies even when sender does not match."
);
Check(
    (bool)shouldFilter.Invoke(null, [filterConfig, ctPlain, ctPlainPeer, "normal text"])!,
    "Matching either SenderFilterRegex or MessageFilterRegex should filter the message."
);
Check(
    !(bool)shouldFilter.Invoke(null, [filterConfig, souSender, souPeer, "normal text"])!,
    "Messages matching neither regex should pass."
);

filterConfig.SenderFilterRegex = "[unclosed";
filterConfig.MessageFilterRegex = "(";
var senderErrProp = configType.GetProperty("SenderFilterRegexError", BindingFlags.Instance | BindingFlags.NonPublic)!;
var messageErrProp = configType.GetProperty("MessageFilterRegexError", BindingFlags.Instance | BindingFlags.NonPublic)!;
Check(
    senderErrProp.GetValue(filterConfig) is string && messageErrProp.GetValue(filterConfig) is string,
    "Invalid filter regexes should expose parse errors for the Settings UI."
);
Check(
    !(bool)shouldFilter.Invoke(null, [filterConfig, ctPlain, ctPlainPeer, "Hello"])!,
    "Invalid filter regexes should fail open without blocking messages."
);

// 2. Translation target language configuration default & override
var locType = plugin.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;
var setLanguage = locType.GetMethod("SetLanguage", BindingFlags.Static | BindingFlags.Public)!;
dynamic config = Activator.CreateInstance(configType)!;
setLanguage.Invoke(null, ["en", "zh-Hans"]);
Check(
    config.LlmTranslationLanguage is null && config.EffectiveTranslationLanguage == "zh-Hans",
    "Translation language should default to the active plugin language."
);
config.LlmTranslationLanguage = "ja";
Check(
    config.LlmTranslationLanguage == "ja" && config.EffectiveTranslationLanguage == "ja",
    "Explicit translation language should override the plugin language."
);
config.LlmTranslationLanguage = "invalid-code";
Check(
    config.LlmTranslationLanguage is null && config.EffectiveTranslationLanguage == "zh-Hans",
    "Unknown translation language codes should fall back to following plugin language."
);

// 3. Window selection (up to 5 before, selected, up to 4 after = 10 max)
var aiReplyType = plugin.GetType("FFXIVMomoTalk.Chat.AiReplyService", throwOnError: true)!;
var chatTranslationType = plugin.GetType("FFXIVMomoTalk.Chat.ChatTranslationService", throwOnError: true)!;
var aiTranslationProviderType = plugin.GetType("FFXIVMomoTalk.Chat.AiTranslationProvider", throwOnError: true)!;
var identityType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerIdentity", throwOnError: true)!;
var messageType = plugin.GetType("FFXIVMomoTalk.Chat.ChatMessage", throwOnError: true)!;
var messageKindType = plugin.GetType("FFXIVMomoTalk.Chat.MessageKind", throwOnError: true)!;
var chatKind = Enum.ToObject(messageKindType, 0);
var descriptorType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationDescriptor", throwOnError: true)!;
var keyType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationKey", throwOnError: true)!;
var selectWindow = chatTranslationType.GetMethod(
    "SelectTranslationWindow",
    BindingFlags.Static | BindingFlags.NonPublic
)!;

var speaker = Activator.CreateInstance(identityType, 2UL, "Akatsuki Bridge", 72u, "Tonberry")!;
var allMessages = Array.CreateInstance(messageType, 15);
for (var i = 0; i < 15; i++)
    allMessages.SetValue(
        Activator.CreateInstance(
            messageType,
            (long)(i + 1),
            1_700_000_000_000L + i * 1000L,
            i % 2 == 1,
            speaker,
            $"Message {i + 1}",
            null,
            chatKind,
            null
        ),
        i
    );

var middleWindow = ((IEnumerable)selectWindow.Invoke(null, [allMessages, 8L])!).Cast<object>().ToArray();
Check(
    middleWindow.Length == 10
        && (long)GetProp(middleWindow[0], "Id")! == 3L
        && (long)GetProp(middleWindow[^1], "Id")! == 12L,
    "Middle anchor should select 5 preceding, anchor, and 4 following messages (IDs 3..12)."
);

var headWindowRaw = selectWindow.Invoke(null, [allMessages, 2L])!;
var headWindow = ((IEnumerable)headWindowRaw).Cast<object>().ToArray();
Check(
    headWindow.Length == 6 && (long)GetProp(headWindow[0], "Id")! == 1L && (long)GetProp(headWindow[^1], "Id")! == 6L,
    "Near-start anchor should clamp preceding messages cleanly (IDs 1..6)."
);

var tailWindow = ((IEnumerable)selectWindow.Invoke(null, [allMessages, 14L])!).Cast<object>().ToArray();
Check(
    tailWindow.Length == 7 && (long)GetProp(tailWindow[0], "Id")! == 9L && (long)GetProp(tailWindow[^1], "Id")! == 15L,
    "Near-end anchor should clamp following messages cleanly (IDs 9..15)."
);

var mixedMessages = new[]
{
    Activator.CreateInstance(messageType, 1L, 1_700_000_001_000L, true, speaker, "Normal 1", null, chatKind, null),
    Activator.CreateInstance(
        messageType,
        2L,
        1_700_000_002_000L,
        true,
        speaker,
        "Failed 2",
        "TellFailed",
        chatKind,
        null
    ),
    Activator.CreateInstance(messageType, 3L, 1_700_000_003_000L, false, speaker, "Normal 3", null, chatKind, null),
};
var mixedArr = Array.CreateInstance(messageType, 3);
Array.Copy(mixedMessages, mixedArr, 3);
var normalAnchorWindow = ((IEnumerable)selectWindow.Invoke(null, [mixedArr, 3L])!).Cast<object>().ToArray();
Check(
    normalAnchorWindow.Select(m => (long)GetProp(m, "Id")!).SequenceEqual([1L, 3L]),
    "SelectTranslationWindow must exclude neighboring rejected messages when translating a normal message."
);
var failedAnchorWindow = ((IEnumerable)selectWindow.Invoke(null, [mixedArr, 2L])!).Cast<object>().ToArray();
Check(
    failedAnchorWindow.Select(m => (long)GetProp(m, "Id")!).SequenceEqual([1L, 2L, 3L]),
    "SelectTranslationWindow must include a rejected message only when explicitly selected as anchor."
);

// 4. Translation prompt & parser
var buildSystemPrompt = aiTranslationProviderType.GetMethod(
    "BuildTranslationSystemPrompt",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var buildUserPrompt = aiTranslationProviderType.GetMethod(
    "BuildTranslationUserPrompt",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var descriptor = Activator.CreateInstance(
    descriptorType,
    Activator.CreateInstance(keyType)!,
    "Free Company",
    0u,
    string.Empty
)!;
var sysPrompt = (string)buildSystemPrompt.Invoke(null, ["zh-Hans"])!;
var usrPrompt = (string)buildUserPrompt.Invoke(null, [descriptor, "FC", headWindowRaw, "zh-Hans"])!;
Check(
    sysPrompt.Contains("Simplified Chinese") && usrPrompt.Contains("\"id\":1") && usrPrompt.Contains("Message 6"),
    "Translation prompts should include target language and sequential message items."
);

var parserType = plugin.GetType("FFXIVMomoTalk.Chat.AiTranslationParser", throwOnError: true)!;
var tryParse = parserType.GetMethod("TryParse", BindingFlags.Static | BindingFlags.NonPublic)!;
var parseArgs = new object?[]
{
    """
    <think>translating</think>
    ```json
    {"translations":[
      {"id":1,"translation":"第一行\r\n第二行"},
      {"id":2,"translation":"Message 2"},
      {"id":3,"translation":null}
    ]}
    ```
    """,
    headWindowRaw,
    null,
};
Check((bool)tryParse.Invoke(null, parseArgs)!, "Valid fenced JSON translation payload should parse.");
var parsed = (Dictionary<long, string?>)parseArgs[2]!;
Check(
    parsed[1L] == "第一行\n第二行" && parsed[2L] is null && parsed[3L] is null,
    "Parser should preserve newlines while suppressing identical or null translations."
);

var badArgs = new object?[] { "Not JSON at all", headWindowRaw, null };
Check(!(bool)tryParse.Invoke(null, badArgs)!, "Non-JSON response should fail parsing.");

var emptyTranslationsArgs = new object?[] { """{"translations":[]}""", headWindowRaw, null };
Check(!(bool)tryParse.Invoke(null, emptyTranslationsArgs)!, "Empty translations array should fail parsing.");

var missingFieldArgs = new object?[] { """{"translations":[{"id":2}]}""", headWindowRaw, null };
Check(!(bool)tryParse.Invoke(null, missingFieldArgs)!, "Item without a translation field should fail parsing.");

var explicitNullArgs = new object?[] { """{"translations":[{"id":2,"translation":null}]}""", headWindowRaw, null };
Check(
    (bool)tryParse.Invoke(null, explicitNullArgs)!
        && ((Dictionary<long, string?>)explicitNullArgs[2]!).TryGetValue(2L, out var nullTrans)
        && nullTrans is null,
    "Explicit null translation should remain valid."
);

// 5. Bounded 1000-entry in-memory translation cache
var cacheType = plugin.GetType("FFXIVMomoTalk.Chat.ChatTranslationCache", throwOnError: true)!;
var cache = Activator.CreateInstance(cacheType, [1000])!;
var cacheSet = cacheType.GetMethod("Set")!;
var cacheTryGet = cacheType.GetMethod("TryGet")!;
object CacheMessage(long id, string? body = null, long sentAt = 1000) =>
    Activator.CreateInstance(messageType, id, sentAt, false, speaker, body ?? $"Body {id}", null, chatKind, null)!;
for (var i = 1; i <= 1005; i++)
    cacheSet.Invoke(cache, [1UL, CacheMessage(i), $"译文 {i}"]);

Check((int)GetProp(cache, "Count")! == 1000, "In-memory translation cache must cap at 1000 entries.");
Check(
    cacheTryGet.Invoke(cache, [1UL, CacheMessage(1)]) is null
        && cacheTryGet.Invoke(cache, [1UL, CacheMessage(5)]) is null,
    "Oldest entries beyond 1000 should be evicted."
);
Check(
    (string?)cacheTryGet.Invoke(cache, [1UL, CacheMessage(6)]) == "译文 6"
        && (string?)cacheTryGet.Invoke(cache, [1UL, CacheMessage(1005)]) == "译文 1005",
    "Recent 1000 entries should remain retrievable."
);
Check(
    cacheTryGet.Invoke(cache, [1UL, CacheMessage(1005, "Body 1005\nMerged")]) is null,
    "Cache lookup should ignore stale translation when bubble text changed after merge."
);
Check(
    cacheTryGet.Invoke(cache, [2UL, CacheMessage(1005)]) is null,
    "Cache entries must be isolated by character ContentId."
);
Check(
    cacheTryGet.Invoke(cache, [1UL, CacheMessage(1005, sentAt: 2000)]) is null,
    "A reused SQLite ID with the same body must not inherit a deleted message's translation."
);
cacheSet.Invoke(cache, [1UL, CacheMessage(6), "updated"]);
cacheSet.Invoke(cache, [1UL, CacheMessage(1006), "new"]);
Check(cacheTryGet.Invoke(cache, [1UL, CacheMessage(6)]) is null, "Updating a translation must preserve FIFO order.");

// 5b. Translation language changes cancel in-flight translations and clear cached translations
var translationConfig = Activator.CreateInstance(configType)!;
var translationLanguageProperty = configType.GetProperty("LlmTranslationLanguage")!;
var effectiveLanguageProperty = configType.GetProperty("EffectiveTranslationLanguage")!;
translationLanguageProperty.SetValue(translationConfig, "ja");
var aiReplyCtor = aiReplyType
    .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
    .Single();
var aiReply = aiReplyCtor.Invoke([translationConfig, null, null, null]);
var chatTranslationCtor = chatTranslationType.GetConstructor([
    configType,
    aiReplyType,
    typeof(object).Assembly.GetType("System.Object")!,
]) ?? chatTranslationType.GetConstructors(BindingFlags.Instance | BindingFlags.Public).Single();
var chatTranslation = chatTranslationCtor.Invoke([translationConfig, aiReply, null]);
try
{
    var syncTranslationLanguage = chatTranslationType.GetMethod("SyncTranslationLanguage")!;
    var translationRevisionProperty = chatTranslationType.GetProperty("TranslationRevision")!;
    syncTranslationLanguage.Invoke(chatTranslation, null);
    var revisionBefore = (long)translationRevisionProperty.GetValue(chatTranslation)!;

    var translationCacheField = chatTranslationType.GetField(
        "translationCache",
        BindingFlags.Instance | BindingFlags.NonPublic
    )!;
    var serviceCache = translationCacheField.GetValue(chatTranslation)!;
    var cachedMessage = CacheMessage(501, "Cached old-language text");
    serviceCache.GetType().GetMethod("Set")!.Invoke(serviceCache, [1UL, cachedMessage, "旧译文"]);
    var translationStatesField = chatTranslationType.GetField(
        "translationStates",
        BindingFlags.Instance | BindingFlags.NonPublic
    )!;
    var translationStates = (System.Collections.IDictionary)translationStatesField.GetValue(chatTranslation)!;
    var translationStateType = chatTranslationType.GetNestedType(
        "ConversationTranslationState",
        BindingFlags.NonPublic
    )!;
    var translationStatusType = plugin.GetType("FFXIVMomoTalk.Chat.TranslationStatus", throwOnError: true)!;
    var translationState = Activator.CreateInstance(translationStateType)!;
    translationStateType
        .GetProperty("Status")!
        .SetValue(translationState, Enum.Parse(translationStatusType, "Loading"));
    translationStateType.GetProperty("AnchorMessageId")!.SetValue(translationState, 501L);
    translationStateType.GetProperty("GenerationId")!.SetValue(translationState, 7L);
    using var pendingCts = new CancellationTokenSource();
    translationStateType.GetProperty("Cts")!.SetValue(translationState, pendingCts);
    var conversationKey = keyType.GetMethod("Tell")!.Invoke(null, [2UL])!;
    translationStates.Add(conversationKey, translationState);
    Check(
        (int)GetProp(serviceCache, "Count")! == 1 && translationStates.Count == 1,
        "Translation language test setup should seed one cached translation and one pending translation state."
    );

    translationLanguageProperty.SetValue(translationConfig, "en");
    Check(
        (string)effectiveLanguageProperty.GetValue(translationConfig)! == "en",
        "Changing the translation setting should change the effective target language."
    );
    syncTranslationLanguage.Invoke(chatTranslation, null);
    var revisionAfter = (long)translationRevisionProperty.GetValue(chatTranslation)!;
    Check(
        pendingCts.IsCancellationRequested
            && translationStates.Count == 0
            && (int)GetProp(serviceCache, "Count")! == 0
            && revisionAfter == revisionBefore + 1,
        "Changing the effective translation language must cancel pending translations, clear cached translations, and bump the revision."
    );

    syncTranslationLanguage.Invoke(chatTranslation, null);
    Check(
        (long)translationRevisionProperty.GetValue(chatTranslation)! == revisionAfter,
        "Syncing an unchanged translation language must not clear translations or bump the revision."
    );
}
finally
{
    await ((IAsyncDisposable)chatTranslation).DisposeAsync();
    await ((IAsyncDisposable)aiReply).DisposeAsync();
}

// 5c. Group log source selection keeps unreadable-detail fallback and prefers verified matches
var socialDirectoryType = plugin.GetType("FFXIVMomoTalk.Chat.SocialDirectory", throwOnError: true)!;
var logSourceCandidateType = plugin.GetType("FFXIVMomoTalk.Chat.LogSourceCandidate", throwOnError: true)!;
var logSourceStatusType = plugin.GetType("FFXIVMomoTalk.Chat.LogSourceSenderStatus", throwOnError: true)!;
var selectLogSource = socialDirectoryType.GetMethod(
    "SelectLogSourceContentId",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var logCandidateListType = typeof(List<>).MakeGenericType(logSourceCandidateType);
var logCandidateList = Activator.CreateInstance(logCandidateListType)!;
var addLogCandidate = logCandidateListType.GetMethod("Add")!;
void AddLogCandidate(int index, ulong contentId, string status) =>
    addLogCandidate.Invoke(
        logCandidateList,
        [Activator.CreateInstance(logSourceCandidateType, index, contentId, Enum.Parse(logSourceStatusType, status))!]
    );

AddLogCandidate(10, 111UL, "Unavailable");
Check(
    (ulong)selectLogSource.Invoke(null, [logCandidateList])! == 111UL,
    "Log source selection must keep using an entry whose sender detail is not yet readable."
);

logCandidateList = Activator.CreateInstance(logCandidateListType)!;
AddLogCandidate(9, 333UL, "Matched");
AddLogCandidate(12, 444UL, "Mismatched");
Check(
    (ulong)selectLogSource.Invoke(null, [logCandidateList])! == 333UL,
    "Log source selection must skip a higher-index entry whose readable sender does not match."
);

logCandidateList = Activator.CreateInstance(logCandidateListType)!;
AddLogCandidate(10, 111UL, "Unavailable");
AddLogCandidate(11, 222UL, "Matched");
Check(
    (ulong)selectLogSource.Invoke(null, [logCandidateList])! == 222UL,
    "Log source selection must prefer a verified higher-index match over an unverified fallback."
);

logCandidateList = Activator.CreateInstance(logCandidateListType)!;
AddLogCandidate(10, 222UL, "Matched");
AddLogCandidate(11, 111UL, "Unavailable");
Check(
    (ulong)selectLogSource.Invoke(null, [logCandidateList])! == 222UL,
    "Log source selection must prefer a verified match over a newer unverified fallback."
);

// 6. ChatTextExtractor fixed-macro / icon / newline & cross-world ReadPeer
var lumina = Assembly.LoadFrom(Path.Combine(dalamudPath, "Lumina.dll"));
var readOnlySeStringType = lumina.GetType("Lumina.Text.ReadOnly.ReadOnlySeString", throwOnError: true)!;
var readOnlySeStringSpanType = lumina.GetType("Lumina.Text.ReadOnly.ReadOnlySeStringSpan", throwOnError: true)!;
var extractorType = plugin.GetType("FFXIVMomoTalk.Chat.ChatTextExtractor", throwOnError: true)!;
var fixedEvalDelegateType = plugin.GetType("FFXIVMomoTalk.Chat.FixedMacroEvaluator", throwOnError: true)!;
var extractSpanMethod = extractorType.GetMethod(
    "ExtractText",
    BindingFlags.Static | BindingFlags.NonPublic,
    null,
    [readOnlySeStringSpanType, fixedEvalDelegateType],
    null
)!;

var byteSpanCtor = typeof(ReadOnlySpan<byte>).GetConstructor([typeof(byte[])])!;
var roSpanCtor = readOnlySeStringSpanType.GetConstructor([typeof(ReadOnlySpan<byte>)])!;
var roSpanDataField = readOnlySeStringSpanType.GetField("Data", BindingFlags.Instance | BindingFlags.Public)!;
var roSpanToArray = typeof(ReadOnlySpan<byte>).GetMethod("ToArray", BindingFlags.Instance | BindingFlags.Public)!;
var roSeStringCtor = readOnlySeStringType.GetConstructor([typeof(byte[])])!;

var adapterMethod = new DynamicMethod(
    "FixedMacroEvalAdapter",
    readOnlySeStringType,
    [typeof(Func<byte[], byte[]>), readOnlySeStringSpanType],
    typeof(object).Module,
    skipVisibility: true
);
var ilAdapter = adapterMethod.GetILGenerator();
ilAdapter.Emit(OpCodes.Ldarg_0);
ilAdapter.Emit(OpCodes.Ldarga_S, (byte)1);
ilAdapter.Emit(OpCodes.Ldfld, roSpanDataField);
var spanLocal = ilAdapter.DeclareLocal(typeof(ReadOnlySpan<byte>));
ilAdapter.Emit(OpCodes.Stloc, spanLocal);
ilAdapter.Emit(OpCodes.Ldloca_S, spanLocal);
ilAdapter.Emit(OpCodes.Call, roSpanToArray);
ilAdapter.Emit(OpCodes.Callvirt, typeof(Func<byte[], byte[]>).GetMethod("Invoke")!);
ilAdapter.Emit(OpCodes.Newobj, roSeStringCtor);
ilAdapter.Emit(OpCodes.Ret);

var callerMethod = new DynamicMethod(
    "CallExtractText",
    typeof(string),
    [typeof(byte[]), typeof(object)],
    typeof(object).Module,
    skipVisibility: true
);
var ilCaller = callerMethod.GetILGenerator();
ilCaller.Emit(OpCodes.Ldarg_0);
ilCaller.Emit(OpCodes.Newobj, byteSpanCtor);
ilCaller.Emit(OpCodes.Newobj, roSpanCtor);
ilCaller.Emit(OpCodes.Ldarg_1);
ilCaller.Emit(OpCodes.Castclass, fixedEvalDelegateType);
ilCaller.Emit(OpCodes.Call, extractSpanMethod);
ilCaller.Emit(OpCodes.Ret);

var extractText = callerMethod.CreateDelegate<Func<byte[], object?, string>>();
object? MakeEvaluator(Func<byte[], byte[]>? stub) =>
    stub is null ? null : adapterMethod.CreateDelegate(fixedEvalDelegateType, stub);

var iconPayloadType = dalamud.GetType("Dalamud.Game.Text.SeStringHandling.Payloads.IconPayload", throwOnError: true)!;
var newLinePayloadType = dalamud.GetType(
    "Dalamud.Game.Text.SeStringHandling.Payloads.NewLinePayload",
    throwOnError: true
)!;
var bitmapFontIconType = dalamud.GetType("Dalamud.Game.Text.SeStringHandling.BitmapFontIcon", throwOnError: true)!;
var encodeMethod = seStringType.GetMethod("Encode", BindingFlags.Instance | BindingFlags.Public)!;
var autoTranslateBegin = Enum.Parse(bitmapFontIconType, "AutoTranslateBegin");
var autoTranslateEnd = Enum.Parse(bitmapFontIconType, "AutoTranslateEnd");
var crossWorldIcon = Enum.Parse(bitmapFontIconType, "CrossWorld");

byte[] EncodeSeString(params object[] payloads) => (byte[])encodeMethod.Invoke(MakeSeString(payloads), null)!;
byte[] ConcatBytes(params byte[][] parts) => [.. parts.SelectMany(p => p)];

byte[] autoTranslateHello = [0x02, 0x2E, 0x03, 0x03, 0x02, 0x03];
byte[] autoTranslateThanks = [0x02, 0x2E, 0x03, 0x03, 0x03, 0x03];
byte[] group100Macro = [0x02, 0x2E, 0x04, 0x65, 0x06, 0x01, 0x03];
byte[] group200Macro = [0x02, 0x2E, 0x04, 0xC9, 0x06, 0x01, 0x03];

var phraseEvaluator = MakeEvaluator(payload =>
{
    if (payload.SequenceEqual(autoTranslateHello))
        return Encoding.UTF8.GetBytes("Hello!");
    if (payload.SequenceEqual(autoTranslateThanks))
        return Encoding.UTF8.GetBytes("Thank you!");
    if (payload.SequenceEqual(group100Macro) || payload.SequenceEqual(group200Macro))
        return Encoding.UTF8.GetBytes("<se.1>");
    return [];
});

Check(
    extractText(autoTranslateHello, phraseEvaluator) == "\uE040Hello!\uE041",
    "Pure auto-translate payload should be bracketed with \\uE040 and \\uE041."
);

var mixedAutoTranslate = ConcatBytes(
    EncodeSeString(Activator.CreateInstance(textPayloadType, ["Hey "])!),
    autoTranslateHello,
    EncodeSeString(Activator.CreateInstance(textPayloadType, [" friend"])!)
);
Check(
    extractText(mixedAutoTranslate, phraseEvaluator) == "Hey \uE040Hello!\uE041 friend",
    "Mixed text and auto-translate payload should preserve surrounding text."
);

var spacedAutoTranslate = ConcatBytes(
    autoTranslateHello,
    EncodeSeString(Activator.CreateInstance(textPayloadType, [" "])!),
    autoTranslateThanks
);
Check(
    extractText(spacedAutoTranslate, phraseEvaluator) == "\uE040Hello!\uE041 \uE040Thank you!\uE041",
    "Two auto-translate phrases separated by a space should preserve both phrases and the space."
);

var bracketedEvalOutput = EncodeSeString(
    Activator.CreateInstance(iconPayloadType, [autoTranslateBegin])!,
    Activator.CreateInstance(textPayloadType, ["Hello!"])!,
    Activator.CreateInstance(iconPayloadType, [autoTranslateEnd])!
);
var sheetEvaluator = MakeEvaluator(_ => bracketedEvalOutput);
Check(
    extractText(autoTranslateHello, sheetEvaluator) == "\uE040Hello!\uE041",
    "Evaluator output already containing Icon(54)/Icon(55) must not double-wrap auto-translate brackets."
);

Check(
    extractText(group100Macro, phraseEvaluator) == "<se.1>" && extractText(group200Macro, phraseEvaluator) == "<se.1>",
    "Group 100/200 fixed macros should emit directly without auto-translate brackets."
);

var crossWorldBytes = EncodeSeString(
    Activator.CreateInstance(textPayloadType, ["Example Name"])!,
    Activator.CreateInstance(iconPayloadType, [crossWorldIcon])!,
    Activator.CreateInstance(textPayloadType, ["Tonberry"])!
);
Check(
    extractText(crossWorldBytes, null) == "Example Name\uE05DTonberry",
    "MacroCode.Icon CrossWorld should emit \\uE05D between player name and world."
);

var newLineBytes = EncodeSeString(
    Activator.CreateInstance(textPayloadType, ["Line 1"])!,
    Activator.CreateInstance(newLinePayloadType)!,
    Activator.CreateInstance(textPayloadType, ["Line 2"])!
);
Check(extractText(newLineBytes, null) == "Line 1\nLine 2", "MacroCode.NewLine should emit \\n rather than \\r\\n.");

var throwingEvaluator = MakeEvaluator(_ => throw new InvalidOperationException("Stub failure"));
Check(
    extractText(mixedAutoTranslate, null) == "Hey  friend"
        && extractText(mixedAutoTranslate, throwingEvaluator) == "Hey  friend",
    "Null or throwing FixedMacroEvaluator should safely fall back without crashing."
);

var crossWorldSender = MakeSeString(
    Activator.CreateInstance(textPayloadType, ["Bot Name"])!,
    Activator.CreateInstance(iconPayloadType, [crossWorldIcon])!,
    Activator.CreateInstance(textPayloadType, ["Tonberry"])!
);
var crossWorldPeer = readPeer.Invoke(null, [crossWorldSender]);
Check(
    crossWorldPeer is not null
        && (string)GetProp(crossWorldPeer, "Name")! == "Bot Name"
        && (string?)GetProp(crossWorldPeer, "World") == "Tonberry"
        && (uint)GetProp(crossWorldPeer, "WorldId")! == 0U
        && !(bool)GetProp(crossWorldPeer, "HasPlayerPayload")!,
    "ReadPeer should split Name and World across IconPayload(CrossWorld)."
);

filterConfig.SenderFilterRegex = @"^Bot Name@Tonberry$";
filterConfig.MessageFilterRegex = string.Empty;
Check(
    (bool)shouldFilter.Invoke(null, [filterConfig, crossWorldSender, crossWorldPeer, "Hi"])!,
    "ShouldFilterMessage should match SenderFilterRegex against Name@World formatted from IconPayload(CrossWorld)."
);

Console.WriteLine(
    "Chat sender filtering, translation config, language sync, window selection, parser, 1000-entry cache, log source selection, and text extraction passed."
);

static object? GetProp(object instance, string name) => instance.GetType().GetProperty(name)!.GetValue(instance);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
