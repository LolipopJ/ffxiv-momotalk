#!/usr/bin/env dotnet
// dotnet run --file tests/TraditionalTranslationProviders.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Collections;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using MomoTalkTests;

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
var newtonsoft = Assembly.LoadFrom(Path.Combine(dalamudPath, "Newtonsoft.Json.dll"));

var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;
var locType = plugin.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;
var identityType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerIdentity", throwOnError: true)!;
var messageType = plugin.GetType("FFXIVMomoTalk.Chat.ChatMessage", throwOnError: true)!;
var messageKindType = plugin.GetType("FFXIVMomoTalk.Chat.MessageKind", throwOnError: true)!;
var descriptorType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationDescriptor", throwOnError: true)!;
var keyType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationKey", throwOnError: true)!;
var sessionType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerSession", throwOnError: true)!;
var providerKindType = plugin.GetType("FFXIVMomoTalk.Chat.TranslationProviderKind", throwOnError: true)!;
var statusType = plugin.GetType("FFXIVMomoTalk.Chat.TranslationStatus", throwOnError: true)!;
var entryType = plugin.GetType("FFXIVMomoTalk.Chat.TranslationEntry", throwOnError: true)!;
var batchReqType = plugin.GetType("FFXIVMomoTalk.Chat.TranslationBatchRequest", throwOnError: true)!;
var providerInterface = plugin.GetType("FFXIVMomoTalk.Chat.ITranslationProvider", throwOnError: true)!;
var serviceType = plugin.GetType("FFXIVMomoTalk.Chat.ChatTranslationService", throwOnError: true)!;
var preprocessorType = plugin.GetType("FFXIVMomoTalk.Chat.ChatTranslationTextPreprocessor", throwOnError: true)!;
var googleType = plugin.GetType("FFXIVMomoTalk.Chat.GoogleTranslationProvider", throwOnError: true)!;
var bingType = plugin.GetType("FFXIVMomoTalk.Chat.BingTranslationProvider", throwOnError: true)!;
var deeplType = plugin.GetType("FFXIVMomoTalk.Chat.DeepLTranslationProvider", throwOnError: true)!;
var aiReqExType = plugin.GetType("FFXIVMomoTalk.Chat.AiReplyService+AiRequestException", throwOnError: true)!;
var pluginLogType = dalamud.GetType("Dalamud.Plugin.Services.IPluginLog", throwOnError: true)!;

var chatKind = Enum.ToObject(messageKindType, 0);
var speaker = Activator.CreateInstance(identityType, 2UL, "Akatsuki Bridge", 72u, "Tonberry")!;
var convKey = keyType.GetMethod("Tell")!.Invoke(null, [2UL])!;
var descriptor = Activator.CreateInstance(descriptorType, convKey, "Akatsuki Bridge", 72u, "Tonberry")!;

object MakeMessage(long id, string body, long sentAt = 1_700_000_000_000L) =>
    Activator.CreateInstance(messageType, id, sentAt + id * 1000L, false, speaker, body, null, chatKind, null)!;

object MakeMessageArray(params object[] msgs)
{
    var arr = Array.CreateInstance(messageType, msgs.Length);
    for (var i = 0; i < msgs.Length; i++)
        arr.SetValue(msgs[i], i);
    return arr;
}

object MakeBatchRequest(string targetLang, long anchorId, params object[] msgs) =>
    Activator.CreateInstance(batchReqType, descriptor, "Tell", targetLang, MakeMessageArray(msgs), anchorId)!;

async Task<IDictionary> InvokeTranslateAsync(object provider, object req, CancellationToken ct = default)
{
    var task = (Task)providerInterface.GetMethod("TranslateAsync")!.Invoke(provider, [req, ct])!;
    await task;
    return (IDictionary)task.GetType().GetProperty("Result")!.GetValue(task)!;
}

Task InvokeWarmUpAsync(object provider, CancellationToken ct = default) =>
    (Task)providerInterface.GetMethod("WarmUpAsync")!.Invoke(provider, [ct])!;

// 1. Configuration v2 backward compatibility & normalization
locType.GetMethod("SetLanguage", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, ["en", "zh-Hans"]);
var jsonConvertType = newtonsoft.GetType("Newtonsoft.Json.JsonConvert", throwOnError: true)!;
var deserializeMethod = jsonConvertType.GetMethod("DeserializeObject", [typeof(string), typeof(Type)])!;
var legacyJson = "{\"Version\":2,\"LlmTranslationLanguage\":\"ja\",\"LlmEndpoint\":\"https://api.example.com/v1\"}";
dynamic legacyCfg = deserializeMethod.Invoke(null, [legacyJson, configType])!;
Check(legacyCfg.Version == 2, "Legacy v2 config version should stay 2.");
Check(
    legacyCfg.TraditionalTranslationEngine == "google",
    "Legacy v2 config should default TraditionalTranslationEngine to google."
);
Check(legacyCfg.DeepLApiKey == string.Empty, "Legacy v2 config should default DeepLApiKey to empty string.");
Check(legacyCfg.EnableAiTranslation == true, "Legacy v2 config should default EnableAiTranslation to true.");
Check(
    legacyCfg.LlmTranslationLanguage == "ja" && legacyCfg.EffectiveTranslationLanguage == "ja",
    "Legacy LlmTranslationLanguage should be preserved."
);

legacyCfg.TraditionalTranslationEngine = "BING";
Check(legacyCfg.TraditionalTranslationEngine == "bing", "Engine normalization should lowercase bing.");
legacyCfg.TraditionalTranslationEngine = "DeepL";
Check(legacyCfg.TraditionalTranslationEngine == "deepl", "Engine normalization should lowercase deepl.");
legacyCfg.TraditionalTranslationEngine = "NONE";
Check(legacyCfg.TraditionalTranslationEngine == "none", "Engine normalization should allow none.");
legacyCfg.TraditionalTranslationEngine = "youdao";
Check(legacyCfg.TraditionalTranslationEngine == "google", "Unknown engine values should normalize back to google.");
Check(!legacyCfg.HasDeepLApiKey, "Empty DeepLApiKey should report HasDeepLApiKey = false.");
legacyCfg.DeepLApiKey = "  key:fx  ";
Check(legacyCfg.HasDeepLApiKey, "Non-whitespace DeepLApiKey should report HasDeepLApiKey = true.");

// 2. ChatTranslationTextPreprocessor
var prepClean = preprocessorType.GetMethod(
    "PrepareForTraditionalTranslation",
    BindingFlags.Static | BindingFlags.NonPublic
)!;
var prepNoise = preprocessorType.GetMethod("IsNonSemanticNoise", BindingFlags.Static | BindingFlags.NonPublic)!;
var prepBatch = preprocessorType.GetMethod("PrepareTraditionalBatch", BindingFlags.Static | BindingFlags.NonPublic)!;
var prepLangEq = preprocessorType.GetMethod("AreLanguagesEquivalent", BindingFlags.Static | BindingFlags.NonPublic)!;

var cleaned = (string)prepClean.Invoke(null, ["\uE040Hello!\uE041 \uE05DTonberry\r\nLine 2\uE0BB"])!;
Check(cleaned == "[Hello!] Tonberry\nLine 2", $"PUA cleanup failed: '{cleaned}'");
Check(
    (bool)prepNoise.Invoke(null, ["o/"])!
        && (bool)prepNoise.Invoke(null, ["www"])!
        && (bool)prepNoise.Invoke(null, ["12345"])!,
    "Noise tokens should be skipped."
);
Check(
    !(bool)prepNoise.Invoke(null, ["Hello"])! && !(bool)prepNoise.Invoke(null, ["你好"])!,
    "Meaningful text should not be treated as noise."
);

var batchInput = MakeMessageArray(
    MakeMessage(1, new string('a', 15)),
    MakeMessage(2, "o/"),
    MakeMessage(3, "Anchor text"),
    MakeMessage(4, new string('b', 15))
);
var trimmedBatch = (Array)prepBatch.Invoke(null, [batchInput, 3L, 28])!;
Check(
    trimmedBatch.Length == 2,
    $"Budget trimming should skip noise and drop farthest item, got {trimmedBatch.Length}."
);
Check(
    (bool)prepLangEq.Invoke(null, ["zh-CN", "zh-Hans"])! && (bool)prepLangEq.Invoke(null, ["zh-TW", "zh-Hant"])!,
    "Chinese language codes should match."
);
Check(
    (bool)prepLangEq.Invoke(null, ["en-US", "en"])!
        && !(bool)prepLangEq.Invoke(null, ["en", "zh-Hans"])!
        && !(bool)prepLangEq.Invoke(null, ["jav", "ja"])!
        && !(bool)prepLangEq.Invoke(null, ["fry", "fr"])!,
    "Language equivalence should distinguish matching vs different languages."
);

// 3. GoogleTranslationProvider (single-message, multiline, POST fallback, 429, invalid JSON)
string? lastGoogleMethod = null;
var googleHandler = new StubHttpHandler(
    async (req, _) =>
    {
        lastGoogleMethod = req.Method.Method;
        var url = req.RequestUri!.ToString();
        if (url.Contains("rate-limit", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("Too many requests"),
            };
        if (url.Contains("forbidden", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        if (url.Contains("empty-segments", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[[],null,\"en\"]", Encoding.UTF8, "application/json"),
            };
        if (url.Contains("bad-json", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not json") };
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "[[[\"你好\\n\",\"Hello\\n\",null,null,10],[\"世界\",\"World\",null,null,10]],null,\"en\"]",
                Encoding.UTF8,
                "application/json"
            ),
        };
    }
);
using (var google = (IDisposable)Activator.CreateInstance(googleType, [googleHandler])!)
{
    Check(
        !(bool)providerInterface.GetProperty("SupportsBatchTranslation")!.GetValue(google)!,
        "Google must not support batch translation."
    );
    var res = await InvokeTranslateAsync(google, MakeBatchRequest("zh-Hans", 1L, MakeMessage(1, "Hello\nWorld")));
    var entry = res[1L]!;
    Check(
        (string?)GetProp(entry, "Text") == "你好\n世界" && (string?)GetProp(entry, "DetectedSourceLanguage") == "en",
        "Google should preserve multiline translation and extract response[2]."
    );
    Check(lastGoogleMethod == "GET", "Short Google text should use GET.");

    await InvokeTranslateAsync(google, MakeBatchRequest("zh-Hans", 2L, MakeMessage(2, new string('x', 2000))));
    Check(lastGoogleMethod == "POST", "Long Google text (>1800 chars) should fall back to POST.");

    await CheckThrowsDisplayKey(
        () => InvokeTranslateAsync(google, MakeBatchRequest("zh-Hans", 3L, MakeMessage(3, "rate-limit"))),
        aiReqExType,
        "TranslationRateLimit"
    );
    await CheckThrowsDisplayKey(
        () => InvokeTranslateAsync(google, MakeBatchRequest("zh-Hans", 4L, MakeMessage(4, "bad-json"))),
        aiReqExType,
        "TranslationInvalidResponse"
    );
    await CheckThrowsDisplayKey(
        () => InvokeTranslateAsync(google, MakeBatchRequest("zh-Hans", 5L, MakeMessage(5, "empty-segments"))),
        aiReqExType,
        "TranslationInvalidResponse"
    );
    await CheckThrowsDisplayKey(
        () => InvokeTranslateAsync(google, MakeBatchRequest("zh-Hans", 6L, MakeMessage(6, "forbidden"))),
        aiReqExType,
        "TranslationAuthError"
    );

    await InvokeWarmUpAsync(google);
    Check(lastGoogleMethod == "HEAD", "Google warmup should send a lightweight HEAD request.");
}

// 4. BingTranslationProvider (single-flight JWT caching, 401 refresh-retry, batch mapping)
var bingAuthCalls = 0;
var bingTranslateCalls = 0;
var failFirstBingWith401 = false;
var now = DateTimeOffset.UtcNow;
var bingHandler = new StubHttpHandler(
    async (req, ct) =>
    {
        if (req.RequestUri!.AbsolutePath == "/translator")
        {
            var n = Interlocked.Increment(ref bingAuthCalls);
            await Task.Delay(30, ct);
            var html =
                $"<html><script>IG:\"IG{n}\";var params_AbusePreventionHelper = [123456,\"TOK{n}\",3600000];</script><div data-iid=\"translator.5023\"></div></html>";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) };
        }
        var call = Interlocked.Increment(ref bingTranslateCalls);
        if (failFirstBingWith401 && call == 1)
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        var form = await req.Content!.ReadAsStringAsync(ct);
        Check(
            form.Contains("fromLang=auto-detect", StringComparison.Ordinal),
            "Bing ttranslatev3 must pass fromLang=auto-detect."
        );
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "[{\"detectedLanguage\":{\"language\":\"en\"},\"translations\":[{\"text\":\"必应译文\"}]}]",
                Encoding.UTF8,
                "application/json"
            ),
        };
    }
);
using (var bing = (IDisposable)Activator.CreateInstance(bingType, [bingHandler, (Func<DateTimeOffset>)(() => now)])!)
{
    Check(
        !(bool)providerInterface.GetProperty("SupportsBatchTranslation")!.GetValue(bing)!,
        "Bing web ttranslatev3 should use single-message translation."
    );
    var req = MakeBatchRequest("zh-Hans", 10L, MakeMessage(10, "Hello"), MakeMessage(11, "你好"));
    var parallelResults = await Task.WhenAll(
        InvokeTranslateAsync(bing, req),
        InvokeTranslateAsync(bing, req),
        InvokeTranslateAsync(bing, req)
    );
    Check(
        bingAuthCalls == 1,
        $"Concurrent Bing calls should share single-flight session refresh, got {bingAuthCalls}."
    );
    Check(
        (string?)GetProp(parallelResults[0][10L]!, "Text") == "必应译文"
            && (string?)GetProp(parallelResults[0][10L]!, "DetectedSourceLanguage") == "en",
        "Bing ttranslatev3 should parse text and detectedLanguage."
    );
}
bingAuthCalls = 0;
bingTranslateCalls = 0;
failFirstBingWith401 = true;
using (
    var bingRetry = (IDisposable)Activator.CreateInstance(bingType, [bingHandler, (Func<DateTimeOffset>)(() => now)])!
)
{
    var res = await InvokeTranslateAsync(bingRetry, MakeBatchRequest("zh-Hans", 10L, MakeMessage(10, "Retry test")));
    Check(
        bingAuthCalls == 2 && bingTranslateCalls == 2 && (string?)GetProp(res[10L]!, "Text") == "必应译文",
        "Bing 403 should refresh session and retry once."
    );
}
bingAuthCalls = 0;
bingTranslateCalls = 0;
failFirstBingWith401 = false;
using (
    var bingWarm = (IDisposable)Activator.CreateInstance(bingType, [bingHandler, (Func<DateTimeOffset>)(() => now)])!
)
{
    await InvokeWarmUpAsync(bingWarm);
    Check(
        bingAuthCalls == 1 && bingTranslateCalls == 0,
        "Bing warmup should pre-fetch /translator session without calling ttranslatev3."
    );
    var res = await InvokeTranslateAsync(bingWarm, MakeBatchRequest("zh-Hans", 10L, MakeMessage(10, "Warm test")));
    Check(
        bingAuthCalls == 1 && bingTranslateCalls == 1 && (string?)GetProp(res[10L]!, "Text") == "必应译文",
        "First Bing translate after warmup should reuse pre-fetched session directly."
    );
}
var bingJsonErrAuthCalls = 0;
var bingJsonErrTranslateCalls = 0;
var bingJsonErrorHandler = new StubHttpHandler(
    (req, _) =>
    {
        if (req.RequestUri!.AbsolutePath == "/translator")
        {
            Interlocked.Increment(ref bingJsonErrAuthCalls);
            var html =
                "<html><script>IG:\"IG1\";var params_AbusePreventionHelper = [123456,\"TOK1\",3600000];</script><div data-iid=\"translator.5023\"></div></html>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) });
        }
        Interlocked.Increment(ref bingJsonErrTranslateCalls);
        return Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"statusCode\":429,\"errorMessage\":\"Too many requests\"}"),
            }
        );
    }
);
using (
    var bingJsonErr = (IDisposable)
        Activator.CreateInstance(bingType, [bingJsonErrorHandler, (Func<DateTimeOffset>)(() => now)])!
)
{
    await CheckThrowsDisplayKey(
        () => InvokeTranslateAsync(bingJsonErr, MakeBatchRequest("zh-Hans", 10L, MakeMessage(10, "Rate limit"))),
        aiReqExType,
        "TranslationRateLimit"
    );
    Check(
        bingJsonErrAuthCalls == 1 && bingJsonErrTranslateCalls == 1,
        $"Bing JSON 429 must not refresh session or retry, got auth={bingJsonErrAuthCalls}, translate={bingJsonErrTranslateCalls}."
    );
}

// 5. DeepLTranslationProvider (Free/Pro routing, batch, key redaction, keyless web fallback, 429)
dynamic deeplCfg = Activator.CreateInstance(configType)!;
var lastDeeplHost = string.Empty;
var lastDeeplMethod = string.Empty;
var lastDeeplHadAuth = false;
var deeplSecret = "my-super-secret-deepl-key:fx";
var deeplHandler = new StubHttpHandler(
    async (req, ct) =>
    {
        lastDeeplHost = req.RequestUri!.Host;
        lastDeeplMethod = req.Method.Method;
        lastDeeplHadAuth = req.Headers.Authorization is not null;
        if (req.Method == HttpMethod.Head)
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        var body = await req.Content!.ReadAsStringAsync(ct);
        if (body.Contains("trigger-redact-403", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent($"{{\"message\":\"Auth failed for {deeplSecret}\"}}"),
            };
        if (body.Contains("trigger-redact-400", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent($"{{\"message\":\"Bad request for {deeplSecret}\"}}"),
            };
        if (body.Contains("trigger-429", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (lastDeeplHost == "oneshot-free.www.deepl.com")
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"translations\":[{\"detected_source_language\":\"en\",\"text\":\"网页译文\"}]}",
                    Encoding.UTF8,
                    "application/json"
                ),
            };
        }
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"translations\":[{\"detected_source_language\":\"EN\",\"text\":\"官方译文1\"},{\"detected_source_language\":\"ZH\",\"text\":\"官方译文2\"}]}",
                Encoding.UTF8,
                "application/json"
            ),
        };
    }
);
using (var deepl = (IDisposable)Activator.CreateInstance(deeplType, [(object)deeplCfg, deeplHandler])!)
{
    Check(
        !(bool)providerInterface.GetProperty("SupportsBatchTranslation")!.GetValue(deepl)!,
        "Keyless DeepL must not support batch translation."
    );
    var webRes = await InvokeTranslateAsync(deepl, MakeBatchRequest("zh-Hans", 20L, MakeMessage(20, "Hello web")));
    Check(
        lastDeeplHost == "oneshot-free.www.deepl.com"
            && (string?)GetProp(webRes[20L]!, "Text") == "网页译文"
            && (string?)GetProp(webRes[20L]!, "DetectedSourceLanguage") == "en",
        "Keyless DeepL should fall back to oneshot-free.www.deepl.com/v1/translate."
    );

    deeplCfg.DeepLApiKey = deeplSecret;
    Check(
        (bool)providerInterface.GetProperty("SupportsBatchTranslation")!.GetValue(deepl)!,
        "DeepL with API key must support batch translation."
    );
    var freeRes = await InvokeTranslateAsync(
        deepl,
        MakeBatchRequest("zh-Hans", 20L, MakeMessage(20, "Hello"), MakeMessage(21, "你好"))
    );
    Check(
        lastDeeplHost == "api-free.deepl.com"
            && (string?)GetProp(freeRes[20L]!, "Text") == "官方译文1"
            && (string?)GetProp(freeRes[21L]!, "DetectedSourceLanguage") == "ZH",
        "DeepL :fx key should route to api-free.deepl.com with batch mapping."
    );

    try
    {
        await InvokeTranslateAsync(deepl, MakeBatchRequest("zh-Hans", 20L, MakeMessage(20, "trigger-redact-403")));
        throw new InvalidOperationException("Expected DeepL 403 to throw.");
    }
    catch (Exception ex) when (aiReqExType.IsInstanceOfType(ex))
    {
        var display = GetProp(ex, "DisplayMessage")!;
        var preview = (string?)GetProp(display, "Preview");
        Check(preview is null, "DeepL 403 should suppress raw error preview.");
    }

    try
    {
        await InvokeTranslateAsync(deepl, MakeBatchRequest("zh-Hans", 20L, MakeMessage(20, "trigger-redact-400")));
        throw new InvalidOperationException("Expected DeepL 400 to throw.");
    }
    catch (Exception ex) when (aiReqExType.IsInstanceOfType(ex))
    {
        var display = GetProp(ex, "DisplayMessage")!;
        var preview = (string?)GetProp(display, "Preview") ?? string.Empty;
        Check(
            !preview.Contains(deeplSecret, StringComparison.Ordinal)
                && preview.Contains("[redacted]", StringComparison.Ordinal)
                && !preview.StartsWith("HTTP 400", StringComparison.Ordinal),
            $"DeepL 400 preview must redact API key without duplicating HTTP status, got: '{preview}'"
        );
    }

    await CheckThrowsDisplayKey(
        () => InvokeTranslateAsync(deepl, MakeBatchRequest("zh-Hans", 20L, MakeMessage(20, "trigger-429"))),
        aiReqExType,
        "TranslationRateLimit"
    );

    deeplCfg.DeepLApiKey = "pro-key-without-suffix";
    await InvokeTranslateAsync(
        deepl,
        MakeBatchRequest("zh-Hans", 20L, MakeMessage(20, "Hello"), MakeMessage(21, "World"))
    );
    Check(lastDeeplHost == "api.deepl.com", "DeepL Pro key should route to api.deepl.com.");

    await InvokeWarmUpAsync(deepl);
    Check(
        lastDeeplMethod == "HEAD" && lastDeeplHost == "api.deepl.com" && !lastDeeplHadAuth,
        "DeepL Pro warmup should send credential-free HEAD to api.deepl.com."
    );
    deeplCfg.DeepLApiKey = deeplSecret;
    await InvokeWarmUpAsync(deepl);
    Check(
        lastDeeplMethod == "HEAD" && lastDeeplHost == "api-free.deepl.com" && !lastDeeplHadAuth,
        "DeepL Free warmup should send credential-free HEAD to api-free.deepl.com."
    );
    deeplCfg.DeepLApiKey = string.Empty;
    await InvokeWarmUpAsync(deepl);
    Check(
        lastDeeplMethod == "HEAD" && lastDeeplHost == "oneshot-free.www.deepl.com" && !lastDeeplHadAuth,
        "Keyless DeepL warmup should send credential-free HEAD to oneshot-free.www.deepl.com."
    );
}

// 6. ChatTranslationService orchestration
dynamic svcCfg = Activator.CreateInstance(configType)!;
svcCfg.LlmTranslationLanguage = "zh-Hans";
var logStub = NoOpLogProxy.Create(pluginLogType);
var session = RuntimeHelpers.GetUninitializedObject(sessionType);
var contentIdBacking = sessionType.GetField(
    "<ContentId>k__BackingField",
    BindingFlags.Instance | BindingFlags.NonPublic
)!;
contentIdBacking.SetValue(session, 999UL);

var googleObservedCount = 0;
var bingObservedCount = 0;
var bingWarmUpCalls = 0;
var svcNow = DateTimeOffset.UtcNow;
var slowTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

var dictType = typeof(Dictionary<,>).MakeGenericType(providerKindType, providerInterface);
var providersDict = (IDictionary)Activator.CreateInstance(dictType)!;
providersDict.Add(
    Enum.Parse(providerKindType, "Google"),
    ProviderProxy.Create(providerInterface, Enum.Parse(providerKindType, "Google"), false, (req, _) =>
    {
        var msgs = ((IEnumerable)GetProp(req, "Messages")!).Cast<object>().ToArray();
        googleObservedCount = msgs.Length;
        var dict = MakeEntryDict(entryType);
        dict.Add(100L, Activator.CreateInstance(entryType, "Google译文", "en")!);
        return Task.FromResult<object>(dict);
    })
);
providersDict.Add(
    Enum.Parse(providerKindType, "Bing"),
    ProviderProxy.Create(
        providerInterface,
        Enum.Parse(providerKindType, "Bing"),
        true,
        (req, _) =>
        {
            var msgs = ((IEnumerable)GetProp(req, "Messages")!).Cast<object>().ToArray();
            bingObservedCount = msgs.Length;
            var dict = MakeEntryDict(entryType);
            dict.Add(100L, Activator.CreateInstance(entryType, "Bing覆盖译文", "en")!);
            dict.Add(101L, Activator.CreateInstance(entryType, "本来就是中文", "zh-Hans")!);
            dict.Add(102L, Activator.CreateInstance(entryType, "日语译文", "ja")!);
            return Task.FromResult<object>(dict);
        },
        _ =>
        {
            Interlocked.Increment(ref bingWarmUpCalls);
            return Task.CompletedTask;
        }
    )
);
providersDict.Add(
    Enum.Parse(providerKindType, "DeepL"),
    ProviderProxy.Create(providerInterface, Enum.Parse(providerKindType, "DeepL"), false, async (_, ct) =>
    {
        await slowTcs.Task.WaitAsync(ct);
        return MakeEntryDict(entryType);
    })
);

var internalCtor = serviceType.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
var svc = internalCtor.Invoke([(object)svcCfg, providersDict, logStub, (Func<DateTimeOffset>)(() => svcNow)]);
try
{
    var tryTranslate = serviceType.GetMethod("TryTranslateMessages")!;
    var getTrans = serviceType.GetMethod("GetTranslation")!;
    var getState = serviceType.GetMethod("GetTranslationState")!;
    var cancelProvider = serviceType.GetMethod("CancelProviderTranslations")!;
    var m100 = MakeMessage(100, "Hello world");
    var m101 = MakeMessage(101, "你好世界");
    var m102 = MakeMessage(102, "こんにちは");
    var visible = MakeMessageArray(m100, m101, m102);

    Check(
        (bool)
            tryTranslate.Invoke(
                svc,
                [session, descriptor, "Tell", visible, 100L, Enum.Parse(providerKindType, "Google")]
            )!,
        "Google request should start."
    );
    await WaitUntilIdle(svc, getState, convKey, statusType);
    Check(googleObservedCount == 1, $"Google should only receive 1 anchor message, got {googleObservedCount}.");
    Check((string?)getTrans.Invoke(svc, [999UL, m100]) == "Google译文", "Google translation should be cached.");
    serviceType.GetMethod("SyncTranslationLanguage")!.Invoke(svc, null);
    Check(
        (string?)getTrans.Invoke(svc, [999UL, m100]) == "Google译文",
        "SyncTranslationLanguage must not clear cache when target language is unchanged."
    );

    Check(
        (bool)
            tryTranslate.Invoke(
                svc,
                [session, descriptor, "Tell", visible, 100L, Enum.Parse(providerKindType, "Bing")]
            )!,
        "Bing request should start."
    );
    await WaitUntilIdle(svc, getState, convKey, statusType);
    Check(bingObservedCount == 3, $"Bing should receive all 3 window messages, got {bingObservedCount}.");
    Check(
        (string?)getTrans.Invoke(svc, [999UL, m100]) == "Bing覆盖译文",
        "Bing should overwrite Google cached translation."
    );
    Check(
        getTrans.Invoke(svc, [999UL, m101]) is null,
        "Non-anchor message whose detected source matches target language must be skipped."
    );
    Check((string?)getTrans.Invoke(svc, [999UL, m102]) == "日语译文", "Other-language batch message should be cached.");

    Check(
        (bool)
            tryTranslate.Invoke(
                svc,
                [session, descriptor, "Tell", visible, 100L, Enum.Parse(providerKindType, "DeepL")]
            )!,
        "Slow DeepL request should start."
    );
    Check(
        !(bool)
            tryTranslate.Invoke(
                svc,
                [session, descriptor, "Tell", visible, 100L, Enum.Parse(providerKindType, "Google")]
            )!,
        "Concurrent request for same conversation must be blocked while loading."
    );
    cancelProvider.Invoke(svc, [Enum.Parse(providerKindType, "DeepL")]);
    var stateAfterCancel = getState.Invoke(svc, [convKey])!;
    Check(
        GetProp(stateAfterCancel, "Status")!.ToString() == "Idle",
        "CancelProviderTranslations should reset loading state to Idle."
    );

    var warmUpMethod = serviceType.GetMethod("WarmUpConfiguredTraditionalProvider")!;
    svcCfg.TraditionalTranslationEngine = "none";
    warmUpMethod.Invoke(svc, null);
    await Task.Delay(30);
    Check(bingWarmUpCalls == 0, "Warmup must not run when traditional engine is disabled.");

    svcCfg.TraditionalTranslationEngine = "bing";
    warmUpMethod.Invoke(svc, null);
    warmUpMethod.Invoke(svc, null);
    for (var i = 0; i < 50 && Volatile.Read(ref bingWarmUpCalls) == 0; i++)
        await Task.Delay(15);
    Check(Volatile.Read(ref bingWarmUpCalls) == 1, "Warmup should deduplicate calls within cooldown.");

    svcNow = svcNow.AddSeconds(61);
    warmUpMethod.Invoke(svc, null);
    for (var i = 0; i < 50 && Volatile.Read(ref bingWarmUpCalls) < 2; i++)
        await Task.Delay(15);
    Check(Volatile.Read(ref bingWarmUpCalls) == 2, "Warmup should run again after cooldown expires.");

    // Auto-rollover language epoch inside TryTranslateMessages prevents cross-language cache poisoning.
    Check(
        (bool)
            tryTranslate.Invoke(
                svc,
                [session, descriptor, "Tell", visible, 100L, Enum.Parse(providerKindType, "Google")]
            )!,
        "Pre-change Google translation should start."
    );
    await WaitUntilIdle(svc, getState, convKey, statusType);
    Check((string?)getTrans.Invoke(svc, [999UL, m100]) == "Google译文", "Pre-change translation should be cached.");
    svcCfg.LlmTranslationLanguage = "ja";
    Check(
        (bool)
            tryTranslate.Invoke(
                svc,
                [session, descriptor, "Tell", visible, 100L, Enum.Parse(providerKindType, "Google")]
            )!,
        "Post-change translation should start without manual SyncTranslationLanguage."
    );
    await WaitUntilIdle(svc, getState, convKey, statusType);
    Check(getTrans.Invoke(svc, [999UL, m102]) is null, "Old-language cached entries must be cleared on rollover.");
}
finally
{
    await ((IAsyncDisposable)svc).DisposeAsync();
}

// Bing short lifetimeMs clamp & post-Dispose guard.
var shortLifetimeCalls = 0;
var shortNow = DateTimeOffset.UtcNow;
var shortHandler = new StubHttpHandler(
    (req, _) =>
    {
        if (req.RequestUri!.AbsolutePath == "/translator")
        {
            Interlocked.Increment(ref shortLifetimeCalls);
            var html =
                "<html><script>IG:\"IG1\";var params_AbusePreventionHelper = [123456,\"TOK1\",30000];</script><div data-iid=\"translator.5023\"></div></html>";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) });
        }
        return Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "[{\"detectedLanguage\":{\"language\":\"en\"},\"translations\":[{\"text\":\"ok\"}]}]",
                    Encoding.UTF8,
                    "application/json"
                ),
            }
        );
    }
);
var bingShort = (IDisposable)
    Activator.CreateInstance(bingType, [shortHandler, (Func<DateTimeOffset>)(() => shortNow)])!;
await InvokeTranslateAsync(bingShort, MakeBatchRequest("zh-Hans", 1L, MakeMessage(1, "First")));
await InvokeTranslateAsync(bingShort, MakeBatchRequest("zh-Hans", 1L, MakeMessage(1, "Second")));
Check(
    shortLifetimeCalls == 1,
    $"Short Bing lifetimeMs (30s) must be clamped above safety margin to avoid refetch thrash, got {shortLifetimeCalls}."
);
bingShort.Dispose();
var bingDisposedThrew = false;
try
{
    await InvokeTranslateAsync(bingShort, MakeBatchRequest("zh-Hans", 1L, MakeMessage(1, "After dispose")));
}
catch (ObjectDisposedException)
{
    bingDisposedThrew = true;
}
Check(bingDisposedThrew, "BingTranslationProvider must throw ObjectDisposedException after Dispose.");

// AiReplyService.RequestCompletionAsync drains on DisposeAsync and rejects post-dispose calls.
var aiReplyType = plugin.GetType("FFXIVMomoTalk.Chat.AiReplyService", throwOnError: true)!;
var aiCtor = aiReplyType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
var aiCfg = Activator.CreateInstance(configType)!;
var aiService = (IAsyncDisposable)aiCtor.Invoke([aiCfg, null, null, logStub]);
var reqCompletion = aiReplyType.GetMethod("RequestCompletionAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
await aiService.DisposeAsync();
var aiDisposedThrewCanceled = false;
try
{
    await (Task<string>)
        reqCompletion.Invoke(
            aiService,
            [new Uri("https://127.0.0.1/v1/chat/completions"), "k", "m", "sys", "usr", CancellationToken.None]
        )!;
}
catch (OperationCanceledException)
{
    aiDisposedThrewCanceled = true;
}
Check(aiDisposedThrewCanceled, "RequestCompletionAsync must throw OperationCanceledException after DisposeAsync.");

// AvatarCache: repeated DisposeAsync is idempotent, GetTexture returns null after dispose, Publish(null, null) keeps path.
var avatarCacheType = plugin.GetType("FFXIVMomoTalk.Chat.AvatarCache", throwOnError: true)!;
var lookupType = avatarCacheType.GetNestedType("Lookup", BindingFlags.NonPublic)!;
var lookupInstance = Activator.CreateInstance(lookupType)!;
var publishMethod = lookupType.GetMethod("Publish")!;
var pathField = lookupType.GetField("path", BindingFlags.Instance | BindingFlags.NonPublic)!;
publishMethod.Invoke(lookupInstance, ["C:\\tmp\\avatar-1.jpg", "12345", null, null]);
publishMethod.Invoke(lookupInstance, [null, null, null, null]);
Check(
    (string?)pathField.GetValue(lookupInstance) == "C:\\tmp\\avatar-1.jpg",
    "Lookup.Publish(null, null) must preserve an already-published avatar image path."
);

var tempAvatarDir = Directory.CreateTempSubdirectory("momotalk-avatar-test-");
try
{
    var avatarCache = (IAsyncDisposable)
        Activator.CreateInstance(avatarCacheType, [tempAvatarDir.FullName, null, logStub])!;
    await avatarCache.DisposeAsync();
    await avatarCache.DisposeAsync();
    var getTexture = avatarCacheType.GetMethod("GetTexture")!;
    Check(
        getTexture.Invoke(avatarCache, [speaker]) is null,
        "AvatarCache.GetTexture must return null after DisposeAsync without throwing."
    );
}
finally
{
    tempAvatarDir.Delete(recursive: true);
}

// ChatTranslationService DeepL batch window uses snapshotted DeepLApiKey inside gate.
var deepLObservedCount = 0;
dynamic deepLOrderCfg = Activator.CreateInstance(configType)!;
deepLOrderCfg.LlmTranslationLanguage = "zh-Hans";
deepLOrderCfg.DeepLApiKey = string.Empty;
var deepLOrderProviders = (IDictionary)Activator.CreateInstance(dictType)!;
deepLOrderProviders.Add(
    Enum.Parse(providerKindType, "DeepL"),
    Activator.CreateInstance(
        deeplType,
        [
            (object)deepLOrderCfg,
            new StubHttpHandler(
                (req, ct) =>
                {
                    var reqBody = req.Content!.ReadAsStringAsync(ct).Result;
                    using var doc = JsonDocument.Parse(reqBody);
                    deepLObservedCount = doc.RootElement.GetProperty("text").GetArrayLength();
                    return Task.FromResult(
                        new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(
                                "{\"translations\":[{\"detected_source_language\":\"EN\",\"text\":\"t1\"},{\"detected_source_language\":\"EN\",\"text\":\"t2\"}]}",
                                Encoding.UTF8,
                                "application/json"
                            ),
                        }
                    );
                }
            ),
        ]
    )!
);
var deepLOrderSvc = internalCtor.Invoke([
    (object)deepLOrderCfg,
    deepLOrderProviders,
    logStub,
    (Func<DateTimeOffset>)(() => svcNow),
]);
try
{
    deepLOrderCfg.DeepLApiKey = "test-key:fx";
    var deepLTryTranslate = serviceType.GetMethod("TryTranslateMessages")!;
    var deepLGetState = serviceType.GetMethod("GetTranslationState")!;
    var msgs2 = MakeMessageArray(MakeMessage(1, "One"), MakeMessage(2, "Two"));
    Check(
        (bool)
            deepLTryTranslate.Invoke(
                deepLOrderSvc,
                [session, descriptor, "Tell", msgs2, 1L, Enum.Parse(providerKindType, "DeepL")]
            )!,
        "DeepL translation with API key should start."
    );
    await WaitUntilIdle(deepLOrderSvc, deepLGetState, convKey, statusType);
    Check(deepLObservedCount == 2, $"Official DeepL should receive batch of 2 messages, got {deepLObservedCount}.");
}
finally
{
    await ((IAsyncDisposable)deepLOrderSvc).DisposeAsync();
}

Console.WriteLine(
    "Configuration v2 upgrade, PUA preprocessor, Google/Bing/DeepL providers, and ChatTranslationService orchestration passed."
);

static async Task WaitUntilIdle(object svc, MethodInfo getState, object convKey, Type statusType)
{
    for (var i = 0; i < 200; i++)
    {
        var snap = getState.Invoke(svc, [convKey])!;
        if (GetProp(snap, "Status")!.ToString() != "Loading")
            return;
        await Task.Delay(15);
    }
    throw new TimeoutException("Translation did not finish in time.");
}

static IDictionary MakeEntryDict(Type entryType) =>
    (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(long), entryType))!;

static async Task CheckThrowsDisplayKey(Func<Task> action, Type exType, string expectedKey)
{
    try
    {
        await action();
        throw new InvalidOperationException($"Expected exception with key '{expectedKey}', but succeeded.");
    }
    catch (Exception ex) when (exType.IsInstanceOfType(ex))
    {
        var dm = GetProp(ex, "DisplayMessage")!;
        var key = (string)GetProp(dm, "Key")!;
        Check(key == expectedKey, $"Expected DisplayMessage.Key '{expectedKey}', got '{key}'.");
    }
}

static object? GetProp(object instance, string name) => instance.GetType().GetProperty(name)!.GetValue(instance);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

file sealed class StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) => handler(request, cancellationToken);
}

namespace MomoTalkTests
{
    public class NoOpLogProxy : DispatchProxy
    {
        public static object Create(Type iface)
        {
            var method = typeof(DispatchProxy)
                .GetMethod(nameof(DispatchProxy.Create), Type.EmptyTypes)!
                .MakeGenericMethod(iface, typeof(NoOpLogProxy));
            return method.Invoke(null, null)!;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => null;
    }

    public class ProviderProxy : DispatchProxy
    {
        private object kind = null!;
        private bool supportsBatch;
        private Func<object, CancellationToken, Task<object>> translate = null!;
        private Func<CancellationToken, Task>? warmUp;
        private Type entryType = null!;

        public static object Create(
            Type iface,
            object kind,
            bool supportsBatch,
            Func<object, CancellationToken, Task<object>> translate,
            Func<CancellationToken, Task>? warmUp = null
        )
        {
            var method = typeof(DispatchProxy)
                .GetMethod(nameof(DispatchProxy.Create), Type.EmptyTypes)!
                .MakeGenericMethod(iface, typeof(ProviderProxy));
            var proxy = (ProviderProxy)method.Invoke(null, null)!;
            proxy.kind = kind;
            proxy.supportsBatch = supportsBatch;
            proxy.translate = translate;
            proxy.warmUp = warmUp;
            proxy.entryType = iface.Assembly.GetType("FFXIVMomoTalk.Chat.TranslationEntry", throwOnError: true)!;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return targetMethod!.Name switch
            {
                "get_Kind" => kind,
                "get_SupportsBatchTranslation" => supportsBatch,
                "TranslateAsync" => InvokeTyped(args![0]!, (CancellationToken)args[1]!),
                "WarmUpAsync" => warmUp?.Invoke((CancellationToken)args![0]!) ?? Task.CompletedTask,
                _ => null,
            };
        }

        private object InvokeTyped(object req, CancellationToken ct)
        {
            var helper = typeof(ProviderProxy)
                .GetMethod(nameof(CastTaskAsync), BindingFlags.Static | BindingFlags.NonPublic)!
                .MakeGenericMethod(entryType);
            return helper.Invoke(null, [translate(req, ct)])!;
        }

        private static async Task<IReadOnlyDictionary<long, T>> CastTaskAsync<T>(Task<object> task) =>
            (IReadOnlyDictionary<long, T>)await task;
    }
}
