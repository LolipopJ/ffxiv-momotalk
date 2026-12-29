#!/usr/bin/env dotnet
// dotnet run --file tests/DiscordWebhookSync.cs after building the plugin in Debug.
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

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

var tempRoot = Directory.CreateTempSubdirectory("momotalk-discord-sync-");
try
{
    await VerifyDiscordSyncStoreAsync(tempRoot.FullName);
    await VerifyStaticDisbandPausesBindingAsync(tempRoot.FullName);
    VerifyUrlValidatorAndRedaction();
    VerifyMarkdownEscaperAndFormatter();
    await VerifyDeliveryEngineWithLoopbackHttpAsync(tempRoot.FullName);
    await VerifyAvatarCacheTryGetCachedAvatarUrlAsync(tempRoot.FullName);
    await VerifyPermanentDeleteRemovesDiscordBindingAsync(tempRoot.FullName);
    Console.WriteLine(
        "DiscordSyncStore, lifecycle, URL validator/redaction, Markdown/formatter, HTTP delivery, AvatarCache, and permanent delete checks passed."
    );
}
finally
{
    tempRoot.Delete(recursive: true);
}

async Task VerifyDiscordSyncStoreAsync(string root)
{
    const ulong owner1 = 0x1001UL;
    const ulong owner2 = 0x2002UL;
    const ulong ownerBad = 0x3003UL;

    var charactersRoot = Path.Combine(root, "characters");
    await using var store = (IAsyncDisposable)New("DiscordSyncStore", charactersRoot, null);
    await using var msgStore = (IAsyncDisposable)New("MessageStore", charactersRoot, null);

    var events = new List<(ulong Owner, object Key, object? Binding)>();
    var changedEvent = TypeOf("DiscordSyncStore").GetEvent("BindingChanged")!;
    var handlerType = changedEvent.EventHandlerType!;
    var handlerArgs = handlerType.GetGenericArguments();
    var pOwner = System.Linq.Expressions.Expression.Parameter(handlerArgs[0], "owner");
    var pKey = System.Linq.Expressions.Expression.Parameter(handlerArgs[1], "key");
    var pBinding = System.Linq.Expressions.Expression.Parameter(handlerArgs[2], "binding");
    var recorder = new DiscordSyncTestEvents(events);
    var callRecord = System.Linq.Expressions.Expression.Call(
        System.Linq.Expressions.Expression.Constant(recorder),
        typeof(DiscordSyncTestEvents).GetMethod(nameof(DiscordSyncTestEvents.OnChanged))!,
        pOwner,
        System.Linq.Expressions.Expression.Convert(pKey, typeof(object)),
        System.Linq.Expressions.Expression.Convert(pBinding, typeof(object))
    );
    var eventWrapper = System
        .Linq.Expressions.Expression.Lambda(handlerType, callRecord, pOwner, pKey, pBinding)
        .Compile();
    changedEvent.AddEventHandler(store, eventWrapper);

    var convKeyType = TypeOf("ConversationKey");
    var allKeys = new[]
    {
        convKeyType.GetMethod("Tell")!.Invoke(null, [10UL])!,
        convKeyType.GetMethod("FreeCompany")!.Invoke(null, [20UL])!,
        convKeyType.GetMethod("Linkshell")!.Invoke(null, [30UL])!,
        convKeyType.GetMethod("CrossWorldLinkshell")!.Invoke(null, [40U])!,
        convKeyType.GetMethod("Static")!.Invoke(null, ["0000000000001001-0000000000001002"])!,
        convKeyType.GetMethod("TempParty")!.Invoke(null, null)!,
        convKeyType.GetMethod("TempAlliance")!.Invoke(null, null)!,
    };

    var initialRev = (long)Get(store, "Revision")!;
    var emptyRead = await ReadAllAsync(store, owner1);
    Check(emptyRead.Count == 0, "Fresh discord_sync.sqlite3 must be empty.");

    var dbPath1 = Path.Combine(charactersRoot, $"{owner1:X16}", "discord_sync.sqlite3");
    Check(File.Exists(dbPath1), "discord_sync.sqlite3 must be created under character folder.");

    using (var checkConn = new SqliteConnection($"Data Source={dbPath1};Pooling=False"))
    {
        checkConn.Open();
        using var verCmd = checkConn.CreateCommand();
        verCmd.CommandText = "PRAGMA user_version;";
        Check(
            Convert.ToInt32(verCmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 1,
            "discord_sync.sqlite3 schema user_version must be 1."
        );

        using var modeCmd = checkConn.CreateCommand();
        modeCmd.CommandText = "PRAGMA journal_mode;";
        Check(
            string.Equals(
                Convert.ToString(modeCmd.ExecuteScalar(), CultureInfo.InvariantCulture),
                "wal",
                StringComparison.OrdinalIgnoreCase
            ),
            "discord_sync.sqlite3 must use WAL mode."
        );
    }

    // CRUD across all 7 ConversationKind values
    for (var i = 0; i < allKeys.Length; i++)
    {
        var url = $"https://discord.com/api/webhooks/{100 + i}/secretToken{i}?thread_id={900 + i}";
        var binding = await UpsertAsync(
            store,
            owner1,
            allKeys[i],
            url,
            enabled: true,
            includeSelf: i % 2 == 0,
            includeSystem: i % 3 == 0,
            sourcePrefix: i == 0 ? "[FF14]" : "",
            autoPausedReason: null,
            updatedAt: 1000L + i
        );
        Check((string)Get(binding, "WebhookUrl")! == url, "UpsertAsync must preserve full webhook URL with thread_id.");
    }

    Check((long)Get(store, "Revision")! == initialRev + allKeys.Length, "Each UpsertAsync must bump Revision.");
    var allOwner1 = await ReadAllAsync(store, owner1);
    Check(allOwner1.Count == 7, "All 7 ConversationKind bindings must persist.");
    Check(
        events.Count == 7 && events.All(e => e.Owner == owner1 && e.Binding is not null),
        "BindingChanged must fire on upsert."
    );

    // Character isolation
    var allOwner2 = await ReadAllAsync(store, owner2);
    Check(allOwner2.Count == 0, "Bindings must be strictly isolated per character.");

    // AutoPauseAsync sets enabled=0 and records auto_paused_reason
    var staticKey = allKeys[4];
    var revBeforePause = (long)Get(store, "Revision")!;
    Check(
        await (Task<bool>)Call(store, "AutoPauseAsync", owner1, staticKey, "ERR:AUTOPAUSE:404")!,
        "AutoPauseAsync must return true when updating active binding."
    );
    Check(
        !(await (Task<bool>)Call(store, "AutoPauseAsync", owner1, staticKey, "ERR:AUTOPAUSE:404")!),
        "AutoPauseAsync must be idempotent when reason and state match."
    );
    var pausedStatic = (await ReadAllAsync(store, owner1))[staticKey];
    Check(
        !(bool)Get(pausedStatic, "Enabled")!
            && (string?)Get(pausedStatic, "AutoPausedReason") == "ERR:AUTOPAUSE:404"
            && (long)Get(store, "Revision")! == revBeforePause + 1,
        "AutoPauseAsync must disable binding, store reason, and bump Revision once."
    );

    // PauseIfBoundAsync preserves URL/prefs and clears AutoPausedReason
    var tellKey = allKeys[0];
    Check(
        await (Task<bool>)Call(store, "PauseIfBoundAsync", owner1, staticKey)!,
        "PauseIfBoundAsync must clear AutoPausedReason on auto-paused binding."
    );
    var afterStaticPause = (await ReadAllAsync(store, owner1))[staticKey];
    Check(
        !(bool)Get(afterStaticPause, "Enabled")!
            && Get(afterStaticPause, "AutoPausedReason") is null
            && ((string)Get(afterStaticPause, "WebhookUrl")!).Contains("secretToken4", StringComparison.Ordinal),
        "PauseIfBoundAsync must keep URL and preferences while clearing AutoPausedReason."
    );
    Check(
        !(await (Task<bool>)Call(store, "PauseIfBoundAsync", owner1, staticKey)!),
        "PauseIfBoundAsync must return false when already manually paused with no error reason."
    );

    // SetEnabledAsync re-enables and clears auto_paused_reason
    Check(
        await (Task<bool>)Call(store, "SetEnabledAsync", owner1, staticKey, true, true)!,
        "SetEnabledAsync(true) must re-enable paused binding."
    );
    Check(
        (bool)Get((await ReadAllAsync(store, owner1))[staticKey], "Enabled")!,
        "Binding must report Enabled == true after SetEnabledAsync(true)."
    );

    // DeleteAsync removes row and fires null BindingChanged
    var revBeforeDelete = (long)Get(store, "Revision")!;
    Check(
        await (Task<bool>)Call(store, "DeleteAsync", owner1, tellKey)!,
        "DeleteAsync must return true when row exists."
    );
    Check(
        !(await (Task<bool>)Call(store, "DeleteAsync", owner1, tellKey)!),
        "DeleteAsync must return false when row missing."
    );
    Check(
        !(await ReadAllAsync(store, owner1)).ContainsKey(tellKey)
            && (long)Get(store, "Revision")! == revBeforeDelete + 1
            && events[^1].Binding is null,
        "DeleteAsync must remove row, bump Revision, and fire BindingChanged with null."
    );

    // Unknown schema version must preserve file verbatim, isolate error, and leave MessageStore working
    var badDir = Path.Combine(charactersRoot, $"{ownerBad:X16}");
    Directory.CreateDirectory(badDir);
    var badDbPath = Path.Combine(badDir, "discord_sync.sqlite3");
    using (var seed = new SqliteConnection($"Data Source={badDbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE sentinel (val TEXT); INSERT INTO sentinel VALUES ('keep-me'); PRAGMA user_version = 99;";
        cmd.ExecuteNonQuery();
    }
    var originalBytes = await File.ReadAllBytesAsync(badDbPath);

    var threwIncompatible = false;
    try
    {
        _ = await ReadAllAsync(store, ownerBad);
    }
    catch (InvalidDataException)
    {
        threwIncompatible = true;
    }

    Check(threwIncompatible, "Unknown discord_sync.sqlite3 user_version must throw InvalidDataException.");
    Check((bool)Call(store, "IsIncompatibleFor", ownerBad)!, "Store must mark owner incompatible.");
    Check(
        (await File.ReadAllBytesAsync(badDbPath)).SequenceEqual(originalBytes),
        "Incompatible discord_sync.sqlite3 file must be preserved byte-for-byte."
    );

    // Sibling MessageStore must still work normally for the same character
    var badConvsTask = (Task)Call(msgStore, "ReadConversationsAsync", ownerBad)!;
    await badConvsTask;
    Check(
        !(bool)Call(msgStore, "IsFailedFor", ownerBad)!,
        "MessageStore must remain unaffected by bad discord_sync.sqlite3."
    );
    changedEvent.RemoveEventHandler(store, eventWrapper);
}

async Task VerifyStaticDisbandPausesBindingAsync(string root)
{
    const ulong ownerId = 0x5005UL;
    var charactersRoot = Path.Combine(root, "static-disband");
    await using var statics = (IAsyncDisposable)New("StaticStore", charactersRoot);
    await using var messages = (IAsyncDisposable)New("MessageStore", charactersRoot, null);
    await using var syncStore = (IAsyncDisposable)New("DiscordSyncStore", charactersRoot, null);

    var ownerPlayer = New("PlayerIdentity", ownerId, "Local Player", 1U, "World A");
    var allyPlayer = New("PlayerIdentity", 0x6006UL, "Ally Player", 1U, "World A");
    var session = New("PlayerSession", ownerId, ownerPlayer);
    var convKeyType = TypeOf("ConversationKey");
    var rosterKey = (string)
        convKeyType.GetMethod("BuildStaticRosterKey")!.Invoke(null, [new ulong[] { ownerId, 0x6006UL }])!;
    var staticKey = convKeyType.GetMethod("Static")!.Invoke(null, [rosterKey])!;

    var members = Array.CreateInstance(TypeOf("PlayerIdentity"), 2);
    members.SetValue(ownerPlayer, 0);
    members.SetValue(allyPlayer, 1);
    var group = New("StaticGroup", rosterKey, "Raid Team", 1_000L, members);
    await (Task)Call(statics, "CreateStaticAsync", ownerId, group)!;

    await UpsertAsync(
        syncStore,
        ownerId,
        staticKey,
        "https://discord.com/api/webhooks/777/secretStatic?thread_id=111",
        enabled: true,
        includeSelf: true,
        includeSystem: true,
        sourcePrefix: "[Raid]",
        autoPausedReason: "ERR:AUTOPAUSE:404",
        updatedAt: 2_000L
    );

    var socialType = TypeOf("SocialDirectory");
    var social = New("SocialDirectory", null, null, null, null, null, null, statics, messages, null);
    socialType.GetProperty("DiscordSyncStore")!.SetValue(social, syncStore);

    var staticsMap = (System.Collections.IDictionary)
        Activator.CreateInstance(
            typeof(Dictionary<,>).MakeGenericType(typeof(string), TypeOf("StaticGroup")),
            StringComparer.Ordinal
        )!;
    staticsMap.Add(rosterKey, group);
    var emptySnap = TypeOf("SocialSnapshot").GetMethod("Empty")!.Invoke(null, [session])!;
    var snap = emptySnap.GetType().GetMethod("<Clone>$")!.Invoke(emptySnap, null)!;
    snap.GetType().GetProperty("Statics")!.SetValue(snap, staticsMap);
    SetField(social, "current", snap);

    var disbanded = await (Task<bool>)Call(social, "DisbandStaticAsync", session, rosterKey)!;
    Check(disbanded, "DisbandStaticAsync must succeed.");

    object? kept = null;
    for (var i = 0; i < 40; i++)
    {
        var bindings = await ReadAllAsync(syncStore, ownerId);
        Check(bindings.TryGetValue(staticKey, out kept), "Disbanding a static must preserve its Discord sync binding.");
        if (!(bool)Get(kept!, "Enabled")!)
            break;
        await Task.Delay(25);
    }

    Check(
        kept is not null
            && !(bool)Get(kept, "Enabled")!
            && Get(kept, "AutoPausedReason") is null
            && (string)Get(kept, "WebhookUrl")! == "https://discord.com/api/webhooks/777/secretStatic?thread_id=111"
            && (bool)Get(kept, "IncludeSystem")!
            && (string)Get(kept, "SourcePrefix")! == "[Raid]",
        "Disbanding a static must pause binding, clear AutoPausedReason, and preserve URL/preferences."
    );
}

void VerifyUrlValidatorAndRedaction()
{
    var validator = TypeOf("DiscordWebhookUrlValidator");
    bool TryValidate(string? raw, out Uri? uri, out string? errorKey)
    {
        var args = new object?[] { raw, null, null };
        var ok = (bool)validator.GetMethod("TryValidate")!.Invoke(null, args)!;
        uri = (Uri?)args[1];
        errorKey = (string?)args[2];
        return ok;
    }

    string BucketKey(Uri uri) => (string)validator.GetMethod("BuildBucketKey")!.Invoke(null, [uri])!;
    string Redact(string? text, string? url) =>
        (string)validator.GetMethod("RedactWebhookSecret")!.Invoke(null, [text, url])!;
    string? RedactTrunc(string? text, string? url, int max) =>
        (string?)validator.GetMethod("RedactAndTruncate")!.Invoke(null, [text, url, max]);

    Check(
        !TryValidate(null, out _, out var errEmpty) && errEmpty == "DiscordWebhookUrlRequired",
        "Null URL must fail required."
    );
    Check(
        !TryValidate("   ", out _, out var errBlank) && errBlank == "DiscordWebhookUrlRequired",
        "Blank URL must fail required."
    );
    Check(!TryValidate("https://discord.com/api/webhooks/1/tok\nen", out _, out _), "Control char URL must fail.");
    Check(
        !TryValidate("https://discord.com/api/webhooks/1/tok en", out _, out _),
        "Internal whitespace URL must fail."
    );
    Check(!TryValidate("http://discord.com/api/webhooks/1/tok", out _, out _), "Non-loopback HTTP must fail.");
    Check(!TryValidate("ftp://example.com/hook", out _, out _), "Non-HTTP(S) scheme must fail.");

    Check(
        TryValidate("https://my-proxy.workers.dev/webhook?thread_id=123456", out var proxyUri, out _)
            && proxyUri!.Query == "?thread_id=123456",
        "Custom HTTPS proxy with thread_id must succeed and preserve query."
    );
    Check(
        TryValidate("http://localhost:8080/hook?thread_id=42", out var localUri, out _)
            && localUri!.Query == "?thread_id=42",
        "Loopback localhost HTTP must succeed."
    );
    Check(TryValidate("http://127.0.0.1:9000/hook", out _, out _), "Loopback 127.0.0.1 HTTP must succeed.");

    Check(
        TryValidate("https://Discord.COM:443/api/webhooks/123/AbC/?b=2&thread_id=9", out var b1, out _),
        "First bucket URL valid."
    );
    Check(
        TryValidate("https://discord.com/api/webhooks/123/AbC?thread_id=9&b=2", out var b2, out _),
        "Second bucket URL valid."
    );
    Check(
        TryValidate("https://discord.com/api/webhooks/123/AbC?thread_id=10&b=2", out var b3, out _),
        "Third bucket URL valid."
    );
    Check(
        BucketKey(b1!) == BucketKey(b2!),
        "Equivalent URLs with different host case/default port/query order must share bucket."
    );
    Check(BucketKey(b1!) != BucketKey(b3!), "Different thread_id must use distinct bucket key.");

    const string secretUrl = "https://discord.com/api/webhooks/123456789/SuperSecretWebhookToken999?thread_id=77";
    var leaked =
        $"Failed POST\n{secretUrl} and token SuperSecretWebhookToken999 and /webhooks/555/AnotherToken123456789";
    var redacted = Redact(leaked, secretUrl);
    Check(
        !redacted.Contains("SuperSecretWebhookToken999", StringComparison.Ordinal),
        "Full URL token must be redacted."
    );
    Check(
        !redacted.Contains("AnotherToken123456789", StringComparison.Ordinal),
        "Regex webhook path token must be redacted."
    );

    var longLeaked = $"Error: {secretUrl} " + string.Concat(Enumerable.Repeat("😀", 40));
    var truncated = RedactTrunc(longLeaked, secretUrl, 40)!;
    Check(
        truncated.Length <= 40
            && !truncated.Contains("SuperSecretWebhookToken999", StringComparison.Ordinal)
            && !char.IsHighSurrogate(truncated[^1]),
        "RedactAndTruncate must redact BEFORE truncating and never split surrogate pairs."
    );
}

void VerifyMarkdownEscaperAndFormatter()
{
    var escaper = TypeOf("DiscordMarkdownEscaper");
    var formatter = TypeOf("DiscordMessageFormatter");
    var segType = TypeOf("DiscordChatSegment");
    var areaKindType = TypeOf("AreaChatKind");

    string Clean(string s) => (string)escaper.GetMethod("CleanGameText")!.Invoke(null, [s])!;
    string Escape(string s) => (string)escaper.GetMethod("Escape")!.Invoke(null, [s])!;

    var cleaned = Clean("\uE040Hello\uE041 Alice\uE05DBahamut \uE0BB\uE0C0");
    Check(
        cleaned == "[Hello] Alice@Bahamut ",
        "CleanGameText must map auto-translate brackets, CrossWorld, and strip other PUA chars."
    );

    var escaped = Escape("^_^ _(:3」∠)_ *action* https://example.com/a_b?c=1&d=2.");
    Check(
        escaped.Contains(@"\_(:3」∠)\_", StringComparison.Ordinal)
            && escaped.Contains(@"\*action\*", StringComparison.Ordinal)
            && escaped.Contains("https://example.com/a_b?c=1&d=2", StringComparison.Ordinal)
            && !escaped.Contains(@"https://example.com/a\_b", StringComparison.Ordinal),
        $"Markdown escaping must escape control chars while preserving clickable URLs. Got: {escaped}"
    );

    var wrappedUrl = Escape("(https://example.com/wiki/Foo_(bar))");
    Check(
        wrappedUrl.Contains("https://example.com/wiki/Foo_(bar)", StringComparison.Ordinal),
        $"Balanced parens inside URL must stay intact. Got: {wrappedUrl}"
    );

    var localPlayer = New("PlayerIdentity", 1UL, "Local Hero", 1U, "Tonberry");
    var sameWorld = New("PlayerIdentity", 2UL, "Friend One", 1U, "Tonberry");
    var crossWorld = New("PlayerIdentity", 3UL, "Cross Pal", 2U, "Kujata");
    var bannedSender = New("PlayerIdentity", 4UL, "DisDiscordcord Clyde Everyone Here", 1U, "Tonberry");

    string FormatUser(object sender, string? prefix) =>
        (string)formatter.GetMethod("FormatUsername")!.Invoke(null, [sender, localPlayer, prefix])!;

    Check(FormatUser(sameWorld, null) == "Friend One", "Same-world username must omit world.");
    Check(
        FormatUser(crossWorld, "[Static]") == "[Static] Cross Pal @ Kujata",
        "Cross-world username must include @ World and prefix."
    );
    var sanitizedUser = FormatUser(bannedSender, null);
    Check(
        !sanitizedUser.Contains("discord", StringComparison.OrdinalIgnoreCase)
            && !sanitizedUser.Contains("clyde", StringComparison.OrdinalIgnoreCase)
            && !sanitizedUser.Contains("everyone", StringComparison.OrdinalIgnoreCase)
            && !sanitizedUser.Contains("here", StringComparison.OrdinalIgnoreCase),
        $"Banned Discord username words (incl. nested) must be neutralized. Got: {sanitizedUser}"
    );

    var longNameSender = New("PlayerIdentity", 5UL, new string('A', 79) + "😀BC", 1U, "Tonberry");
    var truncUser = FormatUser(longNameSender, null);
    Check(
        truncUser.Length <= 80 && !char.IsHighSurrogate(truncUser[^1]),
        "Username must truncate safely to <= 80 UTF-16 chars."
    );

    // Chat content with [Yell] and [Shout]
    var segs = Array.CreateInstance(segType, 3);
    segs.SetValue(Activator.CreateInstance(segType, "normal *msg*", Enum.Parse(areaKindType, "None"))!, 0);
    segs.SetValue(Activator.CreateInstance(segType, "help!", Enum.Parse(areaKindType, "Yell"))!, 1);
    segs.SetValue(Activator.CreateInstance(segType, "lfg", Enum.Parse(areaKindType, "Shout"))!, 2);
    var chatContent = (string)formatter.GetMethod("FormatChatContent")!.Invoke(null, [segs])!;
    Check(chatContent == "normal \\*msg\\*\n[Yell] help!\n[Shout] lfg", $"Unexpected chat content: {chatContent}");

    // System message formatting
    var sysContent = (string)
        formatter.GetMethod("FormatSystemContent")!.Invoke(null, ["Trade complete!", "Item A x1\nGil: 500"])!;
    Check(
        sysContent == "> *Trade complete!*\n> Item A x1\n> Gil: 500",
        $"Unexpected system message format: {sysContent}"
    );

    // Payload JSON must always include allowed_mentions.parse = [] and omit username/avatar_url when null
    var sysJson = (string)formatter.GetMethod("BuildPayloadJson")!.Invoke(null, [sysContent, null, null])!;
    using (var doc = System.Text.Json.JsonDocument.Parse(sysJson))
    {
        var root = doc.RootElement;
        Check(
            root.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength() == 0,
            "Payload must include allowed_mentions.parse = []."
        );
        Check(
            !root.TryGetProperty("username", out _) && !root.TryGetProperty("avatar_url", out _),
            "System payload must omit username and avatar_url."
        );
    }

    var chatJson = (string)
        formatter
            .GetMethod("BuildPayloadJson")!
            .Invoke(null, ["hi", "Alice", "https://img2.finalfantasyxiv.com/f/abc.jpg"])!;
    using (var doc = System.Text.Json.JsonDocument.Parse(chatJson))
    {
        var root = doc.RootElement;
        Check(root.GetProperty("username").GetString() == "Alice", "Chat payload must include username.");
        Check(
            root.GetProperty("avatar_url").GetString() == "https://img2.finalfantasyxiv.com/f/abc.jpg",
            "Chat payload must include HTTPS avatar_url."
        );
    }

    // 2000-char chunking: newlines, surrogates, and trailing escape backslash safety
    var escapedLong = string.Concat(Enumerable.Repeat(@"\*", 1005)); // 2010 chars, every odd index is '*'
    var chunks = (
        (System.Collections.Generic.IReadOnlyList<string>)
            formatter.GetMethod("SplitContent")!.Invoke(null, [escapedLong, 2000])!
    );
    Check(
        chunks.Count == 2 && chunks.All(c => c.Length <= 2000),
        "Oversized content must split into <=2000 char chunks."
    );
    Check(!chunks[0].EndsWith('\\'), "Chunk boundary must not split right after an escape backslash.");

    var emojiLong = new string('a', 1999) + "😀" + "b";
    var emojiChunks = (
        (System.Collections.Generic.IReadOnlyList<string>)
            formatter.GetMethod("SplitContent")!.Invoke(null, [emojiLong, 2000])!
    );
    Check(
        emojiChunks.Count == 2 && !char.IsHighSurrogate(emojiChunks[0][^1]) && !char.IsLowSurrogate(emojiChunks[1][0]),
        "Chunk boundary must not split a UTF-16 surrogate pair."
    );
}

async Task VerifyDeliveryEngineWithLoopbackHttpAsync(string root)
{
    var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;
    dynamic config = Activator.CreateInstance(configType)!;
    config.Integrations.EnableDiscordWebhookSync = true;

    // Verify default merge interval matches MessageStore.MergeIntervalMs (500ms)
    Check(
        (long)
            TypeOf("MessageStore")
                .GetField("MergeIntervalMs", BindingFlags.Static | BindingFlags.NonPublic)!
                .GetValue(null)! == 500L,
        "MessageStore.MergeIntervalMs must be 500."
    );

    var charactersRoot = Path.Combine(root, "delivery");
    await using var msgStore = (IAsyncDisposable)New("MessageStore", charactersRoot, null);
    await using var syncStore = (IAsyncDisposable)New("DiscordSyncStore", charactersRoot, null);
    var capture = New("ChatCapture", null, null, null, msgStore, null, null, config, null);

    var avatarType = TypeOf("IAvatarProvider");
    var avatarProxy = DiscordSyncTests.SyncProxy.Create(avatarType, (m, _) =>
        m.Name == "TryGetCachedAvatarUrl" ? "https://img2.finalfantasyxiv.com/f/cached.jpg" : null
    );
    var pluginLogType = TypeOf("DiscordSyncService").GetConstructors().Single().GetParameters()[4].ParameterType;
    var logMessages = new List<string>();
    var logProxy = DiscordSyncTests.SyncProxy.Create(pluginLogType, (m, args) =>
    {
        if (args.Length > 0 && args[0] is string msg)
            logMessages.Add(msg);
        return null;
    });

    await using var redirectServer = new LoopbackWebhookServer((_, _) => (204, [], ""));
    await using var server = new LoopbackWebhookServer();

    var service = (IAsyncDisposable)New(
        "DiscordSyncService",
        config,
        capture,
        avatarProxy,
        syncStore,
        logProxy,
        null,
        TimeSpan.FromMilliseconds(120),
        TimeSpan.FromMilliseconds(320),
        2,
        TimeSpan.FromMilliseconds(40)
    );
    try
    {
        Call(service, "Attach");
        var owner = New("PlayerIdentity", 10UL, "Local Hero", 1U, "Tonberry");
        var peer = New("PlayerIdentity", 20UL, "Friend Cross", 2U, "Kujata");
        var session = New("PlayerSession", 10UL, owner);
        var session2 = New("PlayerSession", 11UL, New("PlayerIdentity", 11UL, "Alt Hero", 1U, "Tonberry"));
        var convKeyType = TypeOf("ConversationKey");
        var convDescType = TypeOf("ConversationDescriptor");
        var chatKind = Enum.Parse(TypeOf("MessageKind"), "Chat");
        var sysKind = Enum.Parse(TypeOf("MessageKind"), "System");
        var silentKind = Enum.Parse(TypeOf("MessageKind"), "SilentSystem");
        var tellKey = convKeyType.GetMethod("Tell")!.Invoke(null, [20UL])!;
        var tellDesc = convDescType.GetMethod("FromFriend")!.Invoke(null, [peer])!;
        var fcKey = convKeyType.GetMethod("FreeCompany")!.Invoke(null, [99UL])!;
        var fcDesc = Activator.CreateInstance(convDescType, fcKey, "FC", 0U, "")!;
        var allianceKey = convKeyType.GetMethod("TempAlliance")!.Invoke(null, null)!;
        var allianceDesc = Activator.CreateInstance(convDescType, allianceKey, "Raid", 0U, "")!;

        var capturedField = TypeOf("ChatCapture").GetField("Captured", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var rejectedField = TypeOf("ChatCapture").GetField("Rejected", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void EmitCaptured(object msg, Task<long>? archive) =>
            ((Delegate?)capturedField.GetValue(capture))?.DynamicInvoke(msg, archive);
        void EmitRejected(object sess, object key, object msg, string reason) =>
            ((Delegate?)rejectedField.GetValue(capture))?.DynamicInvoke(sess, key, msg, reason);

        object MakeCaptured(
            object sess,
            object desc,
            object sender,
            long sentAt,
            bool outgoing,
            string body,
            object kind,
            string? detail = null,
            string area = "None"
        )
        {
            var m = New("CapturedMessage", sess, desc, sender, sentAt, outgoing, body, kind, detail);
            var areaEnum = Enum.Parse(TypeOf("AreaChatKind"), area);
            m.GetType().GetProperty("AreaChat")!.SetValue(m, areaEnum);
            m.GetType().GetProperty("IsAreaChat")!.SetValue(m, area != "None");
            return m;
        }

        Call(service, "SyncSession", session);
        var tellUrl = $"{server.BaseUrl}/api/webhooks/111/SecretTok?thread_id=987654";
        await (Task)Call(service, "SaveBindingAsync", tellKey, tellUrl, true, true, true, "[T]")!;
        await (Task)
            Call(
                service,
                "SaveBindingAsync",
                fcKey,
                $"{server.BaseUrl}/api/webhooks/222/FcTok",
                true,
                false,
                false,
                ""
            )!;
        await (Task)
            Call(
                service,
                "SaveBindingAsync",
                allianceKey,
                $"{server.BaseUrl}/api/webhooks/333/AlTok",
                true,
                true,
                false,
                ""
            )!;

        // 1. Real-time forwarding, thread_id preservation, cross-world username, avatar_url, filtered echo skip
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 1000, true, "filtered-out", chatKind), null);
        EmitCaptured(MakeCaptured(session, tellDesc, peer, 1001, false, "msg *1*", chatKind), Task.FromResult(1L));
        await Task.Delay(30);
        EmitCaptured(MakeCaptured(session, tellDesc, peer, 1002, false, "msg _2_", chatKind), Task.FromResult(2L));
        await WaitForCountAsync(server, 1, 2500);
        var firstReq = server.Requests[0];
        Check(
            firstReq.PathAndQuery == "/api/webhooks/111/SecretTok?thread_id=987654",
            $"thread_id must be preserved. Got: {firstReq.PathAndQuery}"
        );
        using (var doc = JsonDocument.Parse(firstReq.Body))
        {
            var r = doc.RootElement;
            Check(
                r.GetProperty("content").GetString() == "msg \\*1\\*\nmsg \\_2\\_",
                "500ms merge must join consecutive messages with newline and escape Markdown."
            );
            Check(
                r.GetProperty("username").GetString() == "[T] Friend Cross @ Kujata",
                "Cross-world username + prefix mismatch."
            );
            Check(
                r.GetProperty("avatar_url").GetString() == "https://img2.finalfantasyxiv.com/f/cached.jpg",
                "Cached Lodestone avatar_url must be attached."
            );
            Check(
                r.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength() == 0,
                "allowed_mentions.parse must be []."
            );
        }

        // 2. Hard cap flush (320ms test cap) while messages keep arriving every 70ms
        server.Clear();
        for (var i = 0; i < 6; i++)
        {
            EmitCaptured(
                MakeCaptured(session, tellDesc, peer, 2000 + i, false, $"spam{i}", chatKind),
                Task.FromResult(10L + i)
            );
            await Task.Delay(70);
        }
        await WaitForCountAsync(server, 2, 2500);
        Check(server.Requests.Length >= 2, "Continuous stream exceeding maxMergeWindow must flush before stream ends.");

        // 3. TellOutgoing rejected inside merge window is cancelled and never sent
        server.Clear();
        var rejectedTell = MakeCaptured(session, tellDesc, owner, 3000, true, "will-reject", chatKind);
        EmitCaptured(rejectedTell, Task.FromResult(20L));
        EmitRejected(session, tellKey, rejectedTell, "TellRecipientBusy");
        await Task.Delay(250);
        Check(server.Requests.Length == 0, "TellOutgoing rejected inside merge window must not be posted.");

        // 4. IncludeSelf=false & IncludeSystem=false skip; IncludeSystem=true forwards System & SilentSystem
        server.Clear();
        EmitCaptured(MakeCaptured(session, fcDesc, owner, 4000, true, "self-skip", chatKind), Task.FromResult(30L));
        EmitCaptured(MakeCaptured(session, fcDesc, owner, 4001, false, "sys-skip", sysKind), Task.FromResult(31L));
        EmitCaptured(
            MakeCaptured(session, tellDesc, owner, 4002, false, "trade done", sysKind, "100 gil"),
            Task.FromResult(32L)
        );
        EmitCaptured(
            MakeCaptured(session, tellDesc, owner, 4003, false, "silent event", silentKind),
            Task.FromResult(33L)
        );
        await WaitForCountAsync(server, 2, 2500);
        Check(
            server.Requests.All(r => r.PathAndQuery.Contains("/222/", StringComparison.Ordinal) == false),
            "FC with IncludeSelf=false and IncludeSystem=false must not forward self or system messages."
        );
        var systemContents = server
            .Requests.Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("content").GetString()!)
            .ToArray();
        Check(
            systemContents.Any(c => c == "> *trade done*\n> 100 gil")
                && systemContents.Any(c => c == "> *silent event*"),
            $"Both System and SilentSystem must forward when IncludeSystem=true. Got: {string.Join(" | ", systemContents)}"
        );

        // 5. TempAlliance Yell/Shout prefixes
        server.Clear();
        EmitCaptured(
            MakeCaptured(session, allianceDesc, peer, 5000, false, "incoming", chatKind, area: "Yell"),
            Task.FromResult(40L)
        );
        await Task.Delay(25);
        EmitCaptured(
            MakeCaptured(session, allianceDesc, peer, 5001, false, "stack", chatKind, area: "Shout"),
            Task.FromResult(41L)
        );
        await WaitForCountAsync(server, 1, 2500);
        Check(
            server.Requests[0].Body.Contains("[Yell] incoming\\n[Shout] stack", StringComparison.Ordinal),
            "TempAlliance Yell/Shout must carry [Yell]/[Shout] tags."
        );

        // 6. 429 retry_after retries and succeeds; X-RateLimit-Remaining: 0 paces next request
        server.Clear();
        var attempt429 = 0;
        server.Handler = (_, _) =>
        {
            if (Interlocked.Increment(ref attempt429) == 1)
                return (429, [], "{\"retry_after\":0.05}");
            return (204, [("X-RateLimit-Remaining", "0"), ("X-RateLimit-Reset-After", "0.08")], "");
        };
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 6000, false, "retry-me", sysKind), Task.FromResult(50L));
        await WaitForCountAsync(server, 2, 2500);
        Check(server.Requests.Length == 2, "429 retry_after must retry and succeed on second attempt.");
        server.Handler = null;

        // 7. 302 redirect is NOT followed and marks runtime error
        server.Clear();
        server.Handler = (_, _) => (302, [("Location", $"{redirectServer.BaseUrl}/leaked")], "");
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 7000, false, "no-redirect", sysKind), Task.FromResult(60L));
        await WaitForCountAsync(server, 1, 2500);
        await Task.Delay(120);
        Check(redirectServer.Requests.Length == 0, "HTTP redirect must never be followed.");
        var afterRedirect = Call(service, "GetStatus", tellKey)!;
        Check(Get(afterRedirect, "VisualState")!.ToString() == "Error", "Redirect must mark Error status.");

        // 8. Queue overflow drops excess messages without blocking (bucket capacity = 2)
        server.Clear();
        var gateTcs = new TaskCompletionSource();
        server.Handler = (_, _) =>
        {
            gateTcs.Task.Wait(TimeSpan.FromSeconds(2));
            return (204, [], "");
        };
        for (var i = 0; i < 6; i++)
            EmitCaptured(
                MakeCaptured(session, tellDesc, owner, 8000 + i, false, $"ov{i}", sysKind),
                Task.FromResult(70L + i)
            );
        await Task.Delay(100);
        var overflowStatus = Call(service, "GetStatus", tellKey)!;
        Check(
            (int)Get(overflowStatus, "DroppedCount")! > 0,
            "Overflow beyond bounded queue capacity must drop and increment DroppedCount."
        );
        gateTcs.TrySetResult();
        await Task.Delay(200);
        server.Handler = null;

        // 9. 401 and 404 auto-pause in DB and stop further requests
        server.Clear();
        server.Handler = (_, _) => (404, [], $"{{\"message\":\"Unknown webhook {tellUrl}\"}}");
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 9000, false, "gone", sysKind), Task.FromResult(80L));
        await WaitForCountAsync(server, 1, 2500);
        await Task.Delay(150);
        var status404 = Call(service, "GetStatus", tellKey)!;
        Check(
            !(bool)Get(status404, "Enabled")!
                && Get(status404, "VisualState")!.ToString() == "Error"
                && !((string)Get(status404, "ErrorSummary")!).Contains("SecretTok", StringComparison.Ordinal),
            "404 must auto-pause, mark Error, and redact secret token from reason."
        );
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 9001, false, "after-404", sysKind), Task.FromResult(81L));
        await Task.Delay(150);
        Check(server.Requests.Length == 1, "Auto-paused webhook must stop sending subsequent messages.");

        // 9b. 401 also auto-pauses in DB and stops further requests
        server.Clear();
        await (Task)Call(service, "SetBindingEnabledAsync", tellKey, true)!;
        server.Handler = (_, _) => (401, [], $"{{\"message\":\"Invalid token {tellUrl}\"}}");
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 9010, false, "unauth", sysKind), Task.FromResult(82L));
        await WaitForCountAsync(server, 1, 2500);
        await Task.Delay(150);
        var status401 = Call(service, "GetStatus", tellKey)!;
        var persisted401 = (await ReadAllAsync(syncStore, 10UL))[tellKey];
        Check(
            !(bool)Get(status401, "Enabled")!
                && !(bool)Get(persisted401, "Enabled")!
                && Get(status401, "VisualState")!.ToString() == "Error"
                && !((string)Get(status401, "ErrorSummary")!).Contains("SecretTok", StringComparison.Ordinal),
            "401 must auto-pause in DB, mark Error, and redact secret token."
        );
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 9011, false, "after-401", sysKind), Task.FromResult(83L));
        await Task.Delay(150);
        Check(server.Requests.Length == 1, "401 auto-paused webhook must stop sending subsequent messages.");

        // 10. TestWebhookAsync tests input URL directly without modifying DB and redacts errors
        server.Handler = null;
        server.Clear();
        var revBeforeTest = (long)Get(syncStore, "Revision")!;
        var okTask = (Task)
            Call(
                service,
                "TestWebhookAsync",
                $"{server.BaseUrl}/api/webhooks/555/TestTok?thread_id=1",
                "hello",
                CancellationToken.None
            )!;
        await okTask;
        var okRes = Get(okTask, "Result")!;
        Check(
            (bool)Get(okRes, "Success")!
                && Get(okRes, "ElapsedMs") is int
                && (long)Get(syncStore, "Revision")! == revBeforeTest,
            "TestWebhookAsync must succeed with elapsed ms and never mutate DB."
        );
        server.Handler = (_, _) => (401, [], "{\"message\":\"bad token SecretTestTok999999\"}");
        var failTask = (Task)
            Call(
                service,
                "TestWebhookAsync",
                $"{server.BaseUrl}/api/webhooks/555/SecretTestTok999999",
                "hello",
                CancellationToken.None
            )!;
        await failTask;
        var failRes = Get(failTask, "Result")!;
        Check(
            !(bool)Get(failRes, "Success")!
                && !((string)Get(failRes, "ErrorSummary")!).Contains("SecretTestTok999999", StringComparison.Ordinal),
            "TestWebhookAsync failure must redact webhook token."
        );
        server.Handler = null;

        // 11. 5xx backoff retry recovers on 3rd attempt; exhausted 5xx reports ERR:HTTP:500
        server.Clear();
        var attempt503 = 0;
        server.Handler = (_, _) =>
        {
            if (Interlocked.Increment(ref attempt503) <= 2)
                return (503, [], "{\"message\":\"upstream unavailable\"}");
            return (204, [], "");
        };
        await (Task)Call(service, "SetBindingEnabledAsync", tellKey, true)!;
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 9200, false, "retry-503", sysKind), Task.FromResult(84L));
        await WaitForCountAsync(server, 3, 2500);
        await Task.Delay(120);
        var status503 = Call(service, "GetStatus", tellKey)!;
        Check(
            server.Requests.Length == 3
                && Get(status503, "VisualState")!.ToString() == "Active"
                && Get(status503, "ErrorSummary") is null,
            "Transient 503 must retry with backoff and clear runtime error upon recovery."
        );

        server.Clear();
        server.Handler = (_, _) => (500, [], "{\"message\":\"server error\"}");
        EmitCaptured(MakeCaptured(session, tellDesc, owner, 9210, false, "fail-500", sysKind), Task.FromResult(85L));
        await WaitForCountAsync(server, 4, 2500);
        await Task.Delay(120);
        var status500 = Call(service, "GetStatus", tellKey)!;
        Check(
            server.Requests.Length == 4
                && Get(status500, "VisualState")!.ToString() == "Error"
                && ((string?)Get(status500, "ErrorSummary") ?? "").StartsWith("ERR:HTTP:500", StringComparison.Ordinal),
            "Exhausted 500 retries must issue 4 attempts and mark ERR:HTTP:500."
        );

        // 12. Manual pause and static disband clear transient runtime error and cancel pending merge batch
        server.Handler = null;
        server.Clear();
        EmitCaptured(
            MakeCaptured(session, tellDesc, peer, 9220, false, "cancel-on-pause", chatKind),
            Task.FromResult(86L)
        );
        await (Task)Call(service, "SetBindingEnabledAsync", tellKey, false)!;
        var pausedAfterError = Call(service, "GetStatus", tellKey)!;
        Check(
            !(bool)Get(pausedAfterError, "Enabled")!
                && Get(pausedAfterError, "VisualState")!.ToString() == "Paused"
                && Get(pausedAfterError, "ErrorSummary") is null,
            "Manual pause after transient runtime error must transition to Paused and clear ErrorSummary."
        );
        await Task.Delay(250);
        Check(
            server.Requests.Length == 0,
            "Manual pause must cancel pending merge batch so no further HTTP request is sent."
        );

        var staticKey = convKeyType.GetMethod("Static")!.Invoke(null, ["0000000000000010-0000000000000020"])!;
        var staticDesc = Activator.CreateInstance(convDescType, staticKey, "Raid Team", 0U, "")!;
        await (Task)
            Call(
                service,
                "SaveBindingAsync",
                staticKey,
                $"{server.BaseUrl}/api/webhooks/444/StaticTok",
                true,
                true,
                true,
                ""
            )!;
        server.Clear();
        server.Handler = (_, _) => (302, [("Location", $"{redirectServer.BaseUrl}/leaked")], "");
        EmitCaptured(
            MakeCaptured(session, staticDesc, owner, 9230, false, "static-err", sysKind),
            Task.FromResult(87L)
        );
        await WaitForCountAsync(server, 1, 2500);
        await Task.Delay(120);
        Check(
            Get(Call(service, "GetStatus", staticKey)!, "VisualState")!.ToString() == "Error",
            "Static binding must enter Error state after redirect failure."
        );
        await (Task)Call(syncStore, "PauseIfBoundAsync", 10UL, staticKey)!;
        await Task.Delay(80);
        var staticPaused = Call(service, "GetStatus", staticKey)!;
        Check(
            !(bool)Get(staticPaused, "Enabled")!
                && Get(staticPaused, "VisualState")!.ToString() == "Paused"
                && Get(staticPaused, "ErrorSummary") is null,
            "PauseIfBoundAsync (static disband) must clear transient runtime error and report Paused."
        );
        server.Handler = null;

        // 13. Master toggle off and character switch clear queues while preserving DB rows
        server.Clear();
        await (Task)Call(service, "SetBindingEnabledAsync", tellKey, true)!;
        EmitCaptured(
            MakeCaptured(session, tellDesc, peer, 9500, false, "dropped-by-toggle", chatKind),
            Task.FromResult(90L)
        );
        config.Integrations.EnableDiscordWebhookSync = false;
        Call(service, "OnMasterToggleChanged", false);
        await Task.Delay(250);
        Check(
            server.Requests.Length == 0,
            "Disabling master toggle must immediately clear pending buffers and stop sending."
        );
        Check((await ReadAllAsync(syncStore, 10UL)).Count == 4, "Disabling master toggle must preserve DB bindings.");

        config.Integrations.EnableDiscordWebhookSync = true;
        Call(service, "OnMasterToggleChanged", true);
        Call(service, "SyncSession", session2);
        await Task.Delay(100);
        Check(
            ((System.Collections.ICollection)Call(service, "GetAllBindings")!).Count == 0,
            "Switching character must clear in-memory bindings for the previous character."
        );

        Check(
            logMessages.All(m =>
                !m.Contains("SecretTok", StringComparison.Ordinal)
                && !m.Contains("SecretTestTok999999", StringComparison.Ordinal)
            ),
            "Logs must never contain webhook tokens."
        );
    }
    finally
    {
        await service.DisposeAsync();
    }
}

async Task VerifyAvatarCacheTryGetCachedAvatarUrlAsync(string root)
{
    var avatarDir = Path.Combine(root, "avatar-cache");
    Directory.CreateDirectory(avatarDir);

    const ulong hitCid = 0x1010UL;
    const ulong badCid = 0x2020UL;
    const ulong missCid = 0x3030UL;
    const string validUrl = "https://img2.finalfantasyxiv.com/f/disk-hit.jpg";

    var hitMeta = new
    {
        LodestoneId = "123456",
        FetchedAt = DateTimeOffset.UtcNow,
        Image = "hit.jpg",
        AvatarUrl = validUrl,
        ETag = (string?)null,
        LastModified = (DateTimeOffset?)null,
    };
    await File.WriteAllTextAsync(Path.Combine(avatarDir, $"{hitCid:X16}.json"), JsonSerializer.Serialize(hitMeta));

    var badMeta = new
    {
        LodestoneId = "234567",
        FetchedAt = DateTimeOffset.UtcNow,
        Image = "bad.jpg",
        AvatarUrl = "https://evil.example.com/a.jpg",
        ETag = (string?)null,
        LastModified = (DateTimeOffset?)null,
    };
    await File.WriteAllTextAsync(Path.Combine(avatarDir, $"{badCid:X16}.json"), JsonSerializer.Serialize(badMeta));

    var avatarCacheType = TypeOf("AvatarCache");
    var pluginLogType = TypeOf("DiscordSyncService").GetConstructors().Single().GetParameters()[4].ParameterType;
    var logProxy = DiscordSyncTests.SyncProxy.Create(pluginLogType, (_, _) => null);
    var avatarCache = (IAsyncDisposable)Activator.CreateInstance(avatarCacheType, [avatarDir, null, logProxy])!;
    var requestsSem = (SemaphoreSlim)
        avatarCacheType.GetField("requests", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(avatarCache)!;
    var lookups = (System.Collections.IDictionary)
        avatarCacheType.GetField("lookups", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(avatarCache)!;
    var avatarKeyType = avatarCacheType.GetNestedType("AvatarKey", BindingFlags.NonPublic)!;
    var fromPlayer = avatarKeyType.GetMethod("FromPlayer")!;
    var tryGetUrl = avatarCacheType.GetMethod("TryGetCachedAvatarUrl")!;

    await requestsSem.WaitAsync();
    try
    {
        var hitPlayer = New("PlayerIdentity", hitCid, "Disk Hit", 1U, "Tonberry");
        var badPlayer = New("PlayerIdentity", badCid, "Bad Url", 1U, "Tonberry");
        var missPlayer = New("PlayerIdentity", missCid, "Cache Miss", 1U, "Tonberry");

        var hitResult = (string?)tryGetUrl.Invoke(avatarCache, [hitPlayer, true]);
        var hitLookup = lookups[fromPlayer.Invoke(null, [hitPlayer])!]!;
        Check(
            hitResult == validUrl && Get(hitLookup, "Work") is null,
            "TryGetCachedAvatarUrl must return valid disk-cached URL immediately without starting warmup."
        );

        var badResult = (string?)tryGetUrl.Invoke(avatarCache, [badPlayer, false]);
        Check(badResult is null, "TryGetCachedAvatarUrl must reject non-FFXIV avatar URLs from disk metadata.");

        var missNoWarm = (string?)tryGetUrl.Invoke(avatarCache, [missPlayer, false]);
        var missLookup = lookups[fromPlayer.Invoke(null, [missPlayer])!]!;
        Check(
            missNoWarm is null && Get(missLookup, "Work") is null,
            "TryGetCachedAvatarUrl(triggerWarmup: false) must return null without scheduling warmup."
        );

        var missWarm = (string?)tryGetUrl.Invoke(avatarCache, [missPlayer, true]);
        Check(
            missWarm is null && Get(missLookup, "Work") is not null,
            "TryGetCachedAvatarUrl(triggerWarmup: true) must return null immediately and schedule background warmup."
        );
    }
    finally
    {
        await avatarCache.DisposeAsync();
    }
}

async Task VerifyPermanentDeleteRemovesDiscordBindingAsync(string root)
{
    const ulong ownerId = 0x7007UL;
    var charsDir = Path.Combine(root, "permanent-delete");
    await using var cacheStore = (IAsyncDisposable)New("CacheStore", charsDir);
    await using var syncStore = (IAsyncDisposable)New("DiscordSyncStore", charsDir, null);

    var ownerPlayer = New("PlayerIdentity", ownerId, "Local Owner", 1U, "Tonberry");
    var friendPlayer = New("PlayerIdentity", 0x8008UL, "Hidden Pal", 1U, "Tonberry");
    var session = New("PlayerSession", ownerId, ownerPlayer);
    var tellKey = TypeOf("ConversationKey").GetMethod("Tell")!.Invoke(null, [0x8008UL])!;
    var tellDesc = TypeOf("ConversationDescriptor").GetMethod("FromFriend")!.Invoke(null, [friendPlayer])!;

    await UpsertAsync(
        syncStore,
        ownerId,
        tellKey,
        "https://discord.com/api/webhooks/888/DeleteTok",
        enabled: true,
        includeSelf: true,
        includeSystem: false,
        sourcePrefix: "",
        autoPausedReason: null,
        updatedAt: 5_000L
    );
    Check((await ReadAllAsync(syncStore, ownerId)).ContainsKey(tellKey), "Seeded binding must exist before delete.");

    var windowType = plugin.GetType("FFXIVMomoTalk.Windows.MomoTalkWindow", throwOnError: true)!;
    var sessionStateType = plugin.GetType("FFXIVMomoTalk.Windows.WindowSessionState", throwOnError: true)!;
    var window = RuntimeHelpers.GetUninitializedObject(windowType);
    var sessionState = Activator.CreateInstance(sessionStateType, session, 0L)!;
    var hiddenSet = Get(sessionState, "Hidden")!;
    hiddenSet.GetType().GetMethod("Add")!.Invoke(hiddenSet, [tellKey]);

    var pluginLogType = TypeOf("DiscordSyncService").GetConstructors().Single().GetParameters()[4].ParameterType;
    var senderProxy = DiscordSyncTests.SyncProxy.Create(TypeOf("IChatSender"), (_, _) => null);
    var aiReplyProxy = DiscordSyncTests.SyncProxy.Create(TypeOf("IAiReplyService"), (_, _) => null);
    var translationProxy = DiscordSyncTests.SyncProxy.Create(TypeOf("IChatTranslationService"), (_, _) => null);
    var logProxy = DiscordSyncTests.SyncProxy.Create(pluginLogType, (_, _) => null);

    SetField(window, "sessionState", sessionState);
    SetField(window, "cache", cacheStore);
    SetField(window, "discordSyncStore", syncStore);
    SetField(window, "sender", senderProxy);
    SetField(window, "aiReply", aiReplyProxy);
    SetField(window, "chatTranslation", translationProxy);
    SetField(window, "log", logProxy);
    SetField(window, "sortByRecent", true);

    var snapshot = TypeOf("SocialSnapshot").GetMethod("Empty")!.Invoke(null, [session])!;
    Call(window, "CompletePermanentDeleteChat", snapshot, tellDesc);

    var deleted = false;
    for (var i = 0; i < 80; i++)
    {
        if (!(await ReadAllAsync(syncStore, ownerId)).ContainsKey(tellKey))
        {
            deleted = true;
            break;
        }
        await Task.Delay(25);
    }

    Check(deleted, "CompletePermanentDeleteChat must delete the Discord sync binding for non-temporary chats.");
}

static async Task WaitForCountAsync(LoopbackWebhookServer server, int expected, int timeoutMs)
{
    var deadline = Environment.TickCount64 + timeoutMs;
    while (Environment.TickCount64 < deadline)
    {
        if (server.Requests.Length >= expected)
            return;
        await Task.Delay(20);
    }

    throw new TimeoutException($"Timed out waiting for {expected} requests; received {server.Requests.Length}.");
}

async Task<Dictionary<object, object>> ReadAllAsync(object store, ulong owner)
{
    var task = (Task)Call(store, "ReadAllAsync", owner)!;
    await task;
    var raw = (System.Collections.IDictionary)Get(task, "Result")!;
    var copy = new Dictionary<object, object>();
    foreach (System.Collections.DictionaryEntry entry in raw)
        copy[entry.Key] = entry.Value!;
    return copy;
}

async Task<object> UpsertAsync(
    object store,
    ulong owner,
    object key,
    string webhookUrl,
    bool enabled,
    bool includeSelf,
    bool includeSystem,
    string sourcePrefix,
    string? autoPausedReason,
    long? updatedAt
)
{
    var task = (Task)
        Call(
            store,
            "UpsertAsync",
            owner,
            key,
            webhookUrl,
            enabled,
            includeSelf,
            includeSystem,
            sourcePrefix,
            autoPausedReason,
            updatedAt
        )!;
    await task;
    return Get(task, "Result")!;
}

Type TypeOf(string name) => plugin.GetType($"FFXIVMomoTalk.Chat.{name}", throwOnError: true)!;
object New(string name, params object?[] arguments) => Activator.CreateInstance(TypeOf(name), arguments)!;
static object? Get(object instance, string property) => instance.GetType().GetProperty(property)!.GetValue(instance);
static void SetField(object instance, string name, object? value) =>
    instance
        .GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
        .SetValue(instance, value);
static object? Call(object instance, string name, params object?[] arguments) =>
    (
        instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public)
        ?? instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
    )!.Invoke(instance, arguments);
static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

internal sealed class DiscordSyncTestEvents(List<(ulong Owner, object Key, object? Binding)> events)
{
    public void OnChanged(ulong owner, object key, object? binding) => events.Add((owner, key, binding));
}

namespace DiscordSyncTests
{
    public class SyncProxy : DispatchProxy
    {
        private Func<MethodInfo, object?[], object?> handler = null!;

        public static object Create(Type interfaceType, Func<MethodInfo, object?[], object?> invoke)
        {
            var method = typeof(DispatchProxy)
                .GetMethod(nameof(DispatchProxy.Create), Type.EmptyTypes)!
                .MakeGenericMethod(interfaceType, typeof(SyncProxy));
            var proxy = (SyncProxy)method.Invoke(null, null)!;
            proxy.handler = invoke;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            handler(targetMethod!, args ?? []);
    }
}

internal sealed class LoopbackWebhookServer : IAsyncDisposable
{
    private readonly TcpListener listener;
    private readonly CancellationTokenSource cts = new();
    private readonly Task acceptLoop;
    private readonly Lock requestsLock = new();
    private readonly List<RecordedRequest> requests = [];

    public LoopbackWebhookServer(
        Func<string, string, (int Status, (string Name, string Value)[] Headers, string Body)>? handler = null
    )
    {
        Handler = handler;
        listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        BaseUrl = $"http://127.0.0.1:{port}";
        acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public string BaseUrl { get; }

    public Func<string, string, (int Status, (string Name, string Value)[] Headers, string Body)>? Handler { get; set; }

    public RecordedRequest[] Requests
    {
        get
        {
            lock (requestsLock)
                return requests.ToArray();
        }
    }

    public void Clear()
    {
        lock (requestsLock)
            requests.Clear();
    }

    private async Task AcceptLoopAsync()
    {
        while (!cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cts.Token);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(client));
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        await using (var stream = client.GetStream())
        {
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    var req = await ReadHttpRequestAsync(stream, cts.Token);
                    if (req is null)
                        break;

                    lock (requestsLock)
                        requests.Add(req);

                    var (status, headers, body) = Handler is not null
                        ? Handler(req.PathAndQuery, req.Body)
                        : (204, [], "");
                    var bodyBytes = Encoding.UTF8.GetBytes(body);
                    var sb = new StringBuilder();
                    sb.Append(CultureInfo.InvariantCulture, $"HTTP/1.1 {status} Test\r\n");
                    sb.Append(CultureInfo.InvariantCulture, $"Content-Length: {bodyBytes.Length}\r\n");
                    if (bodyBytes.Length > 0)
                        sb.Append("Content-Type: application/json\r\n");
                    foreach (var (name, value) in headers)
                        sb.Append(CultureInfo.InvariantCulture, $"{name}: {value}\r\n");
                    sb.Append("Connection: close\r\n\r\n");
                    var headerBytes = Encoding.ASCII.GetBytes(sb.ToString());
                    await stream.WriteAsync(headerBytes, cts.Token);
                    if (bodyBytes.Length > 0)
                        await stream.WriteAsync(bodyBytes, cts.Token);
                    await stream.FlushAsync(cts.Token);
                    break;
                }
            }
            catch { }
        }
    }

    private static async Task<RecordedRequest?> ReadHttpRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[1024];
        var headerEnd = -1;
        while (headerEnd < 0)
        {
            var read = await stream.ReadAsync(chunk, ct);
            if (read == 0)
                return null;
            buffer.Write(chunk, 0, read);
            var span = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
            headerEnd = span.IndexOf("\r\n\r\n"u8);
        }

        var allBytes = buffer.ToArray();
        var headerText = Encoding.ASCII.GetString(allBytes, 0, headerEnd);
        var lines = headerText.Split("\r\n");
        var requestLine = lines[0].Split(' ');
        var pathAndQuery = requestLine.Length >= 2 ? requestLine[1] : "/";
        var contentLength = 0;
        for (var i = 1; i < lines.Length; i++)
        {
            var colon = lines[i].IndexOf(':');
            if (colon <= 0)
                continue;
            var name = lines[i][..colon].Trim();
            var value = lines[i][(colon + 1)..].Trim();
            if (StringComparer.OrdinalIgnoreCase.Equals(name, "Content-Length"))
                int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out contentLength);
        }

        var bodyStart = headerEnd + 4;
        var alreadyHave = allBytes.Length - bodyStart;
        var bodyBytes = new byte[contentLength];
        if (alreadyHave > 0)
            Array.Copy(allBytes, bodyStart, bodyBytes, 0, Math.Min(alreadyHave, contentLength));
        var total = Math.Min(alreadyHave, contentLength);
        while (total < contentLength)
        {
            var read = await stream.ReadAsync(bodyBytes.AsMemory(total, contentLength - total), ct);
            if (read == 0)
                break;
            total += read;
        }

        return new RecordedRequest(pathAndQuery, Encoding.UTF8.GetString(bodyBytes, 0, total));
    }

    public async ValueTask DisposeAsync()
    {
        await cts.CancelAsync();
        listener.Stop();
        try
        {
            await acceptLoop;
        }
        catch { }
        cts.Dispose();
    }

    internal sealed record RecordedRequest(string PathAndQuery, string Body);
}
