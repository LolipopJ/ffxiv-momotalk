#!/usr/bin/env dotnet
// dotnet run --file tests/AiReplyConfiguration.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MomoTalkTests;

const string defaultV1Prompt = """
    You are a player chatting casually in FINAL FANTASY XIV.
    Suggest 1 to 3 short, natural, everyday single-line replies
    that fit the recent conversation with varied tones or angles.
    Always match the language used in the recent messages
    (e.g. Chinese, English, or Japanese).
    Avoid robotic phrasing, long paragraphs, or explanations.
    """;
const string customPrompt = "  今日は、\"夜\"に集合。\r\n用中文回复，路径是 C:\\raid。  ";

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
var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;
var saveQueueType = plugin.GetType("FFXIVMomoTalk.ConfigurationSaveQueue", throwOnError: true)!;
var load = configType
    .GetMethods(BindingFlags.Static | BindingFlags.Public)
    .Single(m => m.Name == "Load" && m.GetParameters().Length == 3);
var loadWithRewrite = configType
    .GetMethods(BindingFlags.Static | BindingFlags.Public)
    .Single(m => m.Name == "Load" && m.GetParameters().Length == 4);
var loadParameters = load.GetParameters();
var directory = Directory.CreateTempSubdirectory("momotalk-ai-config-");
var configPath = Path.Combine(directory.FullName, "FFXIVMomoTalk.json");
var backupPath = configPath + ".v1.bak";
var errors = new List<string>();
var storageBackups = new Dictionary<string, string>(StringComparer.Ordinal);
var writeCount = 0;
Action<string, string>? onWrite = null;
TaskCompletionSource<bool>? writeSignal = null;
TaskCompletionSource<bool>? errorSignal = null;
var host = ConfigTestProxy.Create(loadParameters[0].ParameterType, (method, _) =>
    method.Name switch
    {
        "get_ConfigFile" => new FileInfo(configPath),
        "GetPluginConfig" => null,
        "SavePluginConfig" => throw new InvalidOperationException(
            "Configuration should use IReliableFileStorage instead of SavePluginConfig."
        ),
        _ => throw new NotSupportedException(method.Name),
    }
);
var storage = ConfigTestProxy.Create(loadParameters[1].ParameterType, (method, arguments) =>
{
    switch (method.Name)
    {
        case "Exists":
        {
            var path = (string)arguments[0]!;
            return File.Exists(path) || storageBackups.ContainsKey(path);
        }
        case "ReadAllTextAsync":
        {
            var path = (string)arguments[0]!;
            var reader = (Action<string>)arguments[1]!;
            Exception? firstError = null;
            if (File.Exists(path))
            {
                try
                {
                    reader(File.ReadAllText(path));
                    return Task.CompletedTask;
                }
                catch (Exception ex)
                {
                    firstError = ex;
                }
            }

            if (storageBackups.TryGetValue(path, out var backup))
            {
                reader(backup);
                return Task.CompletedTask;
            }

            return Task.FromException(firstError ?? new FileNotFoundException(path));
        }
        case "ReadAllBytesAsync":
        {
            var path = (string)arguments[0]!;
            var forceBackup = arguments.Length > 1 && (bool)arguments[1]!;
            if (!forceBackup && File.Exists(path))
                return Task.FromResult(File.ReadAllBytes(path));
            if (storageBackups.TryGetValue(path, out var backup))
                return Task.FromResult(Encoding.UTF8.GetBytes(backup));
            return Task.FromException<byte[]>(new FileNotFoundException(path));
        }
        case "WriteAllTextAsync":
        {
            var path = (string)arguments[0]!;
            var contents = (string?)arguments[1] ?? string.Empty;
            try
            {
                onWrite?.Invoke(path, contents);
                Interlocked.Increment(ref writeCount);
                if (Path.GetDirectoryName(path) is { Length: > 0 } dir)
                    Directory.CreateDirectory(dir);
                File.WriteAllText(path, contents);
                storageBackups[path] = contents;
                writeSignal?.TrySetResult(true);
                return Task.CompletedTask;
            }
            catch (Exception ex)
            {
                return Task.FromException(ex);
            }
        }
        default:
            throw new NotSupportedException(method.Name);
    }
});
var log = ConfigTestProxy.Create(loadParameters[2].ParameterType, (method, arguments) =>
{
    if (method.Name == "Error")
    {
        errors.Add(
            string.Join(
                " ",
                arguments.Select(argument => argument is object[] values ? string.Join(" ", values) : argument)
            )
        );
        errorSignal?.TrySetResult(true);
    }
    return null;
});

try
{
    dynamic fresh = Load();
    Check(fresh.Version == 2, "Fresh configuration should initialize at v2.");
    Check(fresh.ShowFriendAnniversaries, "Fresh configuration should enable friend anniversaries by default.");
    Check(
        fresh.LlmPromptPreset == "default" && fresh.LlmCustomExamples.Count == 0 && !File.Exists(configPath),
        "Fresh configuration should select the default preset without writing a file."
    );

    var defaultV1 = V1Settings("\r\n" + defaultV1Prompt.ReplaceLineEndings("\r\n") + "\r\n");
    File.WriteAllText(configPath, defaultV1);
    dynamic migratedDefault = Load();
    Check(
        migratedDefault.Version == 2 && migratedDefault.LlmPromptPreset == "default",
        "An unchanged v1 prompt should migrate to the default preset."
    );
    Check(File.ReadAllText(backupPath) == defaultV1, "The v1 backup should contain the original configuration.");

    var customV1 = V1Settings(customPrompt);
    File.WriteAllText(configPath, customV1);
    storageBackups.Clear();
    string? stagedContent = null;
    onWrite = (destination, content) =>
    {
        stagedContent = content;
        Check(destination == configPath, "Migration should write to the live configuration path.");
        throw new IOException("Simulated replacement failure.");
    };
    dynamic failed = Load();
    onWrite = null;
    Check(
        failed.PreserveExistingFile
            && File.ReadAllText(configPath) == customV1
            && stagedContent is { Length: > 0 }
            && !stagedContent!.Contains("$type", StringComparison.Ordinal),
        "A failed migration write should preserve the live file and produce clean JSON without $type."
    );
    Check(
        errors.Any(error =>
            error.Contains("Configuration")
            && error.Contains('1')
            && error.Contains('2')
            && error.Contains("replace", StringComparison.OrdinalIgnoreCase)
        ),
        "A failed replacement should log the data domain, versions, and failed step."
    );
    await using (
        var failedQueue = (IAsyncDisposable)
            Activator.CreateInstance(
                saveQueueType,
                [(object)failed, configPath, storage, log, TimeSpan.FromMilliseconds(20)]
            )!
    )
    {
        saveQueueType.GetMethod("SaveImmediate")!.Invoke(failedQueue, null);
        saveQueueType.GetMethod("SaveDebounced")!.Invoke(failedQueue, null);
    }
    Check(File.ReadAllText(configPath) == customV1, "Save queue should leave a protected configuration untouched.");

    dynamic migrated = Load();
    Check(
        migrated.Version == 2
            && migrated.LlmPromptPreset == "custom"
            && migrated.LlmCustomPrompt == customPrompt
            && migrated.LlmCustomExamples.Count == 0
            && !migrated.PreserveExistingFile,
        "Retry should migrate the custom prompt verbatim with empty custom examples."
    );
    Check(
        File.ReadAllText(backupPath) == defaultV1 && File.ReadAllText(backupPath + ".1") == customV1,
        "Retry should retain earlier backups without overwriting them."
    );
    Check(!directory.EnumerateFiles("*.tmp").Any(), "Migration should clean up temporary files.");

    var expected = JsonNode.Parse(customV1)!.AsObject();
    expected.Remove("Version");
    expected.Remove("LlmPrompt");
    expected.Remove("$type");
    var actualText = File.ReadAllText(configPath);
    Check(!actualText.Contains("$type", StringComparison.Ordinal), "Migrated v2 JSON must not emit $type metadata.");
    Check(
        actualText.Contains("今日は", StringComparison.Ordinal),
        "JSON output should preserve readable Unicode text."
    );
    var actual = JsonNode.Parse(actualText)!.AsObject();
    Check(
        !actual.ContainsKey("LlmPrompt")
            && expected.All(setting => JsonNode.DeepEquals(setting.Value, actual[setting.Key])),
        "Migration should remove the old prompt and preserve the remaining settings."
    );

    dynamic reloaded = Load();
    Check(
        reloaded.LlmCustomPrompt == customPrompt
            && reloaded.LlmApiKey == "2026-10-01T00:00:00Z"
            && reloaded.UiLanguage == "ja"
            && reloaded.LlmContextMaxMessages == 18
            && reloaded.ShowFriendAnniversaries,
        "A valid v2 file should reload when the host configuration lookup returns null and default ShowFriendAnniversaries to true."
    );

    actual["ShowFriendAnniversaries"] = false;
    File.WriteAllText(configPath, actual.ToJsonString());
    dynamic toggledOff = Load();
    Check(!toggledOff.ShowFriendAnniversaries, "Disabling ShowFriendAnniversaries should persist across reload.");

    actual["LlmCustomExamples"] = JsonNode.Parse(
        """
        [{"$type":"FFXIVMomoTalk.AiReplyExample, FFXIVMomoTalk","Context":"次は？","Replies":["行こう。","明日でもいいよ。"]}]
        """
    );
    File.WriteAllText(configPath, actual.ToJsonString());
    dynamic savedExamples = Load();
    Check(
        !savedExamples.PreserveExistingFile
            && savedExamples.LlmCustomExamples[0].Context == "次は？"
            && savedExamples.LlmCustomExamples[0].Replies.Count == 2,
        "Reload should preserve saved examples and their exact reply counts."
    );

    File.Copy(backupPath + ".1", configPath, overwrite: true);
    Check(
        File.ReadAllText(configPath) == customV1
            && JsonNode.Parse(File.ReadAllText(configPath))!["Version"]!.GetValue<int>() == 1,
        "Restoring the backup should recover the exact v1 configuration."
    );

    foreach (
        var unsupported in new[]
        {
            "{}",
            """{"Version":0}""",
            """{"Version":3}""",
            """{"Version":"1"}""",
            "{",
            """{"Version":2,"LlmCustomExamples":[{"Context":"Example","Replies":[]}]}""",
        }
    )
    {
        storageBackups.Clear();
        File.WriteAllText(configPath, unsupported);
        var previousErrors = errors.Count;
        dynamic protectedConfig = Load();
        Check(
            protectedConfig.PreserveExistingFile && errors.Count == previousErrors + 1,
            "An unknown, future, or unreadable configuration should be reported and protected."
        );
        await using (
            var protectedQueue = (IAsyncDisposable)
                Activator.CreateInstance(
                    saveQueueType,
                    [(object)protectedConfig, configPath, storage, log, TimeSpan.FromMilliseconds(20)]
                )!
        )
        {
            saveQueueType.GetMethod("SaveImmediate")!.Invoke(protectedQueue, null);
        }
        Check(File.ReadAllText(configPath) == unsupported, "Saving should leave a protected configuration untouched.");
    }

    // IReliableFileStorage backup recovery & future-version non-rollback
    var validBackupJson = """{"Version":2,"Theme":"yuuka","LlmEndpoint":"https://backup.invalid/v1"}""";
    storageBackups[configPath] = validBackupJson;
    File.WriteAllText(configPath, "{");
    var (recovered, needsRewrite) = LoadWithRewriteFlag();
    Check(
        !((dynamic)recovered).PreserveExistingFile
            && needsRewrite
            && ((dynamic)recovered).Theme == "yuuka"
            && ((dynamic)recovered).LlmEndpoint == "https://backup.invalid/v1",
        "Corrupted disk file should recover from IReliableFileStorage backup and request rewrite."
    );

    const string futureV3 = """{"Version":3,"FutureField":true}""";
    File.WriteAllText(configPath, futureV3);
    var (futureConfig, futureRewrite) = LoadWithRewriteFlag();
    Check(
        ((dynamic)futureConfig).PreserveExistingFile && !futureRewrite && File.ReadAllText(configPath) == futureV3,
        "A syntactically valid future version must stay protected and must not roll back to an older backup."
    );

    // Corrupted main file with valid v1 reliable storage backup should back up rawV1, not the corrupt file
    const string recoveredV1Prompt = "recovered v1 backup prompt";
    var recoveredV1 = V1Settings(recoveredV1Prompt);
    var existingV1Backups = directory
        .EnumerateFiles("*.v1.bak*")
        .ToDictionary(file => file.FullName, file => File.ReadAllText(file.FullName), StringComparer.Ordinal);
    storageBackups[configPath] = recoveredV1;
    File.WriteAllText(configPath, "{broken");
    dynamic recoveredV1Config = Load();
    var newV1Backups = directory
        .EnumerateFiles("*.v1.bak*")
        .Where(file => !existingV1Backups.ContainsKey(file.FullName))
        .ToArray();
    Check(
        recoveredV1Config.Version == 2
            && !recoveredV1Config.PreserveExistingFile
            && recoveredV1Config.LlmPromptPreset == "custom"
            && recoveredV1Config.LlmCustomPrompt == recoveredV1Prompt
            && JsonNode.Parse(File.ReadAllText(configPath))!["Version"]!.GetValue<int>() == 2
            && newV1Backups.Length == 1
            && File.ReadAllText(newV1Backups[0].FullName) == recoveredV1
            && existingV1Backups.All(entry => File.ReadAllText(entry.Key) == entry.Value),
        "Migrating from a valid v1 reliable storage backup while the live file is corrupt should back up the recovered v1 text without overwriting earlier backups."
    );

    // Clean System.Text.Json serialization without $type
    var serializedClean = (string)
        configType
            .GetMethod("SerializeToJson", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(recovered, null)!;
    Check(
        !serializedClean.Contains("$type", StringComparison.Ordinal)
            && serializedClean.Contains("\"Theme\": \"yuuka\"", StringComparison.Ordinal),
        "SerializeToJson should write indented JSON without $type metadata."
    );

    // ConfigurationSaveQueue coalescing, debounce, flush-on-dispose, and retry after failure
    storageBackups.Clear();
    File.Delete(configPath);
    writeCount = 0;
    onWrite = null;
    dynamic queueConfig = Activator.CreateInstance(configType)!;
    await using (
        var queue = (IAsyncDisposable)
            Activator.CreateInstance(
                saveQueueType,
                [(object)queueConfig, configPath, storage, log, TimeSpan.FromMilliseconds(40)]
            )!
    )
    {
        var saveDebounced = saveQueueType.GetMethod("SaveDebounced")!;
        var tick = saveQueueType.GetMethod("Tick")!;
        var saveImmediate = saveQueueType.GetMethod("SaveImmediate")!;

        queueConfig.LlmModel = "draft-1";
        saveDebounced.Invoke(queue, null);
        queueConfig.LlmModel = "draft-2";
        saveDebounced.Invoke(queue, null);
        tick.Invoke(queue, null);
        Check(writeCount == 0, "Debounced writes must not flush before the delay elapses.");

        await Task.Delay(70);
        writeSignal = NewSignal();
        tick.Invoke(queue, null);
        await WaitSignal(writeSignal, "debounced configuration write");
        writeSignal = null;
        Check(
            writeCount == 1
                && JsonNode.Parse(File.ReadAllText(configPath))!["LlmModel"]!.GetValue<string>() == "draft-2",
            "Rapid debounced edits should coalesce into a single write with the latest value."
        );

        var failOnce = true;
        onWrite = (_, _) =>
        {
            if (failOnce)
            {
                failOnce = false;
                throw new IOException("Transient save error.");
            }
        };
        errorSignal = NewSignal();
        queueConfig.LlmModel = "retry-me";
        saveImmediate.Invoke(queue, null);
        await WaitSignal(errorSignal, "transient configuration write error");
        errorSignal = null;
        Check(
            JsonNode.Parse(File.ReadAllText(configPath))!["LlmModel"]!.GetValue<string>() == "draft-2",
            "Failed write should preserve previous file."
        );
        writeSignal = NewSignal();
        saveImmediate.Invoke(queue, null);
        await WaitSignal(writeSignal, "retried configuration write");
        writeSignal = null;
        onWrite = null;
        Check(
            JsonNode.Parse(File.ReadAllText(configPath))!["LlmModel"]!.GetValue<string>() == "retry-me",
            "Queue must allow retrying the same snapshot after a transient write failure."
        );

        queueConfig.LlmModel = "flushed-on-dispose";
        saveDebounced.Invoke(queue, null);
    }
    writeSignal = null;
    errorSignal = null;
    Check(
        JsonNode.Parse(File.ReadAllText(configPath))!["LlmModel"]!.GetValue<string>() == "flushed-on-dispose",
        "DisposeAsync must flush any pending debounced configuration edit."
    );

    // TryBackupAndReset failure preserves state; success backs up non-overwriting and resets to defaults
    const string corruptText = "{broken";
    File.WriteAllText(configPath, corruptText);
    storageBackups.Clear();
    dynamic resetTarget = Load();
    resetTarget.Theme = "yuuka";
    Check(resetTarget.PreserveExistingFile, "Corrupt config should start in preservation mode.");
    var tryReset = configType.GetMethod("TryBackupAndReset", BindingFlags.Instance | BindingFlags.NonPublic)!;

    onWrite = (_, _) => throw new IOException("Simulated reset write failure.");
    object?[] failResetArgs = [configPath, storage, log, null];
    var failResetResult = tryReset.Invoke((object)resetTarget, failResetArgs)!;
    onWrite = null;
    Check(
        !(bool)failResetResult.GetType().GetProperty("Succeeded")!.GetValue(failResetResult)!
            && resetTarget.PreserveExistingFile
            && resetTarget.Theme == "yuuka",
        "Failed backup-and-reset must keep PreserveExistingFile=true and in-memory state unchanged."
    );

    object?[] okResetArgs = [configPath, storage, log, null];
    var okResetResult = tryReset.Invoke((object)resetTarget, okResetArgs)!;
    var resetBackupPath = (string?)okResetResult.GetType().GetProperty("BackupPath")!.GetValue(okResetResult);
    Check(
        (bool)okResetResult.GetType().GetProperty("Succeeded")!.GetValue(okResetResult)!
            && !resetTarget.PreserveExistingFile
            && resetTarget.Theme == "momoi"
            && resetTarget.ShowFriendAnniversaries
            && okResetArgs[3] is string
            && resetBackupPath is not null
            && File.Exists(resetBackupPath)
            && File.ReadAllText(resetBackupPath!) == corruptText
            && JsonNode.Parse(File.ReadAllText(configPath))!["Version"]!.GetValue<int>() == 2,
        "Successful backup-and-reset should save the original file, write default v2 JSON, and clear PreserveExistingFile."
    );

    // Backup-only file missing on disk should also back up cleanly
    File.Delete(configPath);
    storageBackups[configPath] = futureV3;
    dynamic backupOnlyTarget = Load();
    Check(backupOnlyTarget.PreserveExistingFile, "Backup-only future v3 config should be protected.");
    object?[] backupOnlyArgs = [configPath, storage, log, null];
    var backupOnlyResult = tryReset.Invoke((object)backupOnlyTarget, backupOnlyArgs)!;
    var backupOnlyPath = (string?)backupOnlyResult.GetType().GetProperty("BackupPath")!.GetValue(backupOnlyResult);
    Check(
        (bool)backupOnlyResult.GetType().GetProperty("Succeeded")!.GetValue(backupOnlyResult)!
            && !string.IsNullOrEmpty(backupOnlyPath)
            && backupOnlyPath != resetBackupPath
            && File.ReadAllText(backupOnlyPath) == futureV3,
        "Resetting a backup-only protected config should create a non-overwriting backup from IReliableFileStorage."
    );

    foreach (
        var preset in new[]
        {
            "default",
            "sensei",
            "paladin-reliable",
            "rogue-cunning",
            "sage-wise",
            "dark-knight-aloof",
            "bard-cheerful",
            "red-mage-flamboyant",
            "white-mage-mercy",
            "black-mage-fervor",
            "astrologian-oracle",
            "hero-paragon",
            "demon-lord-chaos",
        }
    )
    {
        reloaded.LlmPromptPreset = preset;
        var promptText = (string)reloaded.EffectiveLlmPrompt;
        var examples = ((IEnumerable)reloaded.EffectiveLlmExamples).Cast<object>().ToArray();
        var expectedExamples = preset switch
        {
            "default" => 5,
            "sensei" => 10,
            _ => 6,
        };
        Check(
            reloaded.LlmPromptPreset == preset
                && !string.IsNullOrWhiteSpace(promptText)
                && !promptText.Contains('\r')
                && !promptText.Contains("Always reply in the language", StringComparison.OrdinalIgnoreCase)
                && Encoding.UTF8.GetByteCount(promptText) <= 4096,
            $"Preset {preset} should supply a valid LF-only prompt within editor bounds and delegate language rules to prompt injection."
        );
        Check(
            examples.Length == expectedExamples
                && examples.All(example =>
                {
                    var context = Context(example);
                    var exampleReplies = Replies(example).ToArray();
                    return !string.IsNullOrWhiteSpace(context)
                        && !context.Contains('\r')
                        && !context.Contains('\n')
                        && Encoding.UTF8.GetByteCount(context) <= 1024
                        && exampleReplies.Length == 3
                        && exampleReplies.All(reply =>
                            !string.IsNullOrWhiteSpace(reply)
                            && !reply.Contains('\r')
                            && !reply.Contains('\n')
                            && Encoding.UTF8.GetByteCount(reply) <= 440
                        );
                }),
            $"Preset {preset} should supply {expectedExamples} single-line examples with three bounded replies each."
        );
    }

    reloaded.LlmPromptPreset = "unknown";
    Check(reloaded.LlmPromptPreset == "default", "An unknown preset ID should select the default.");
    reloaded.LlmPromptPreset = "custom";
    Check(
        reloaded.LlmCustomPrompt == customPrompt && reloaded.LlmCustomExamples.Count == 0,
        "Selecting built-in presets should leave custom content intact."
    );
    reloaded.LlmPromptPreset = "sage-wise";
    var wisePrompt = (string)reloaded.EffectiveLlmPrompt;
    var wiseReply = Replies(((IEnumerable)reloaded.EffectiveLlmExamples).Cast<object>().First()).First();
    reloaded.CopyPresetToCustom("sage-wise");
    Check(
        reloaded.IsCustomPreset
            && reloaded.LlmCustomPrompt == wisePrompt
            && reloaded.LlmCustomExamples[0].Replies[0] == wiseReply,
        "Copy should switch to Custom with the complete preset."
    );
    reloaded.LlmCustomExamples[0].Replies[0] = "Change the copy.";
    reloaded.LlmPromptPreset = "sage-wise";
    Check(
        Replies(((IEnumerable)reloaded.EffectiveLlmExamples).Cast<object>().First()).First() == wiseReply,
        "Editing a copied reply should leave the built-in preset intact."
    );

    reloaded.CopyPresetToCustom("sensei");
    Check(
        reloaded.IsCustomPreset && reloaded.LlmCustomExamples.Count == 10,
        "Copy should transfer all 10 Sensei examples to Custom."
    );
    actual["LlmPromptPreset"] = "custom";
    actual["LlmCustomPrompt"] = (string)reloaded.LlmCustomPrompt;
    actual["LlmCustomExamples"] = JsonNode.Parse(JsonSerializer.Serialize((object)reloaded.LlmCustomExamples));
    File.WriteAllText(configPath, actual.ToJsonString());
    dynamic loadedSensei = Load();
    Check(
        !loadedSensei.PreserveExistingFile && loadedSensei.LlmCustomExamples.Count == 10,
        "Reload should accept all 10 copied Sensei examples within MaxCustomExamples."
    );

    var targetType = plugin.GetType("FFXIVMomoTalk.Chat.SendTarget", throwOnError: true)!;
    var key = Activator.CreateInstance(plugin.GetType("FFXIVMomoTalk.Chat.ConversationKey", throwOnError: true)!);
    var target = Activator.CreateInstance(targetType, key, "/fc", null);
    var aiReply = plugin.GetType("FFXIVMomoTalk.Chat.AiReplyService", throwOnError: true)!;
    var aiParser = plugin.GetType("FFXIVMomoTalk.Chat.AiReplyParser", throwOnError: true)!;
    var snapshotExamples = aiReply.GetMethod("SnapshotExamples", BindingFlags.Static | BindingFlags.NonPublic)!;
    var buildPrompt = aiReply.GetMethod("BuildSystemPrompt", BindingFlags.Static | BindingFlags.NonPublic)!;
    var buildUserPrompt = aiReply.GetMethod("BuildUserPrompt", BindingFlags.Static | BindingFlags.NonPublic)!;
    var parseCandidates = aiParser.GetMethod("ParseCandidates", BindingFlags.Static | BindingFlags.NonPublic)!;
    var filterValidReplies = aiParser.GetMethod("FilterValidReplies", BindingFlags.Static | BindingFlags.NonPublic)!;
    reloaded.LlmPromptPreset = "custom";
    reloaded.LlmCustomExamples.Clear();
    reloaded.LlmCustomPrompt = "用近期对话的语言回复。";
    AddExample("  ", "Ignored reply");
    AddExample("Draft without replies", " \r\n ");
    var noExamples = BuildPrompt(forcedLanguage: null, uiLanguage: "zh-Hans");
    Check(
        !noExamples.Contains("Dialogue examples")
            && noExamples.Contains("Mandatory output format constraints")
            && noExamples.Contains("Simplified Chinese")
            && noExamples.Contains("\"translation\""),
        "Draft examples should not produce an empty section and auto mode should request conditional UI-language translations."
    );

    AddExample("  日本語で「集合」？\r\n明日だよ。 ", "可以说 \"好\"，路径 C:\\raid。", " ", "もちろん！");
    var prompt = BuildPrompt(forcedLanguage: null, uiLanguage: "zh-Hans");
    Check(
        prompt.StartsWith("用近期对话的语言回复。", StringComparison.Ordinal)
            && prompt.Contains("tone and option-variety")
            && prompt.Contains("language used by the recent conversation messages")
            && prompt.Contains("\"translation\"")
            && !prompt.Contains("Ignored reply")
            && !prompt.Contains("Draft without replies"),
        "The prompt should retain the custom style, explain language matching, request conditional translations, and omit invalid drafts."
    );
    var lines = prompt.Split('\n');
    const string incomingPrefix = "Incoming: ";
    const string referencePrefix = "Reference replies: ";
    var incoming = lines.Single(line => line.StartsWith(incomingPrefix, StringComparison.Ordinal));
    var referenceJson = lines.Single(line => line.StartsWith(referencePrefix, StringComparison.Ordinal));
    Check(
        JsonSerializer.Deserialize<string>(incoming[incomingPrefix.Length..]) == "日本語で「集合」？ 明日だよ。",
        "The example context should be serialized and cleaned to a single line."
    );
    using var parsed = JsonDocument.Parse(referenceJson[referencePrefix.Length..]);
    var replies = parsed.RootElement;
    Check(
        replies.GetArrayLength() == 2
            && replies[0].GetString() == "可以说 \"好\"，路径 C:\\raid。"
            && replies[1].GetString() == "もちろん！",
        "The example JSON should preserve escaped multilingual replies."
    );

    var forcedForeign = BuildPrompt(forcedLanguage: "ja", uiLanguage: "zh-Hans");
    Check(
        forcedForeign.Contains("MUST write every reply in Japanese, overriding")
            && forcedForeign.Contains("always write replies in Japanese")
            && forcedForeign.Contains("Simplified Chinese translation of \"text\" in \"translation\"")
            && !forcedForeign.Contains("Match the language used in the recent conversation messages"),
        "Forcing a language different from the UI language should override language rules and require UI-language translations."
    );

    var forcedSame = BuildPrompt(forcedLanguage: "zh-Hans", uiLanguage: "zh-Hans");
    Check(
        forcedSame.Contains("MUST write every reply in Simplified Chinese, overriding")
            && forcedSame.Contains("{\"replies\": [\"...\", \"...\"]}")
            && !forcedSame.Contains("\"translation\""),
        "Forcing the same language as the UI language should omit translations and use the compact string array schema."
    );

    var identityType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerIdentity", throwOnError: true)!;
    var sessionType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerSession", throwOnError: true)!;
    var descriptorType = plugin.GetType("FFXIVMomoTalk.Chat.ConversationDescriptor", throwOnError: true)!;
    var messageType = plugin.GetType("FFXIVMomoTalk.Chat.ChatMessage", throwOnError: true)!;
    var messageKindType = plugin.GetType("FFXIVMomoTalk.Chat.MessageKind", throwOnError: true)!;
    var chatKind = Enum.ToObject(messageKindType, 0);
    var player = Activator.CreateInstance(identityType, 1UL, "Player One", 1u, "World")!;
    var session = Activator.CreateInstance(sessionType, 1UL, player)!;
    var descriptor = Activator.CreateInstance(descriptorType, key, "Free Company", 0u, string.Empty)!;
    var emptyMessages = Array.CreateInstance(messageType, 0);
    var forcedOpening = (string)
        buildUserPrompt.Invoke(null, [session, descriptor, "FC", emptyMessages, null, 1_700_000_000_000L, "de"])!;
    Check(
        forcedOpening.Contains("in German to start this conversation"),
        "Forced language should apply to empty conversation opening greetings."
    );

    var singleMessage = Array.CreateInstance(messageType, 1);
    singleMessage.SetValue(
        Activator.CreateInstance(messageType, 1L, 1_700_000_000_000L, false, player, "Hello!", null, chatKind, null),
        0
    );
    var forcedReply = (string)
        buildUserPrompt.Invoke(null, [session, descriptor, "FC", singleMessage, null, 1_700_000_000_000L, "fr"])!;
    Check(
        forcedReply.Contains("for [You] in French."),
        "Forced language should apply to reply generation when recent messages exist."
    );

    var parsedObjects = parseCandidates.Invoke(
        null,
        [
            """
            {"replies":[
                {"text":"了解！\nすぐ行くよ","translation":"收到！\n马上来"},
                {"text":"OK","translation":"ok"},
                {"text":"ありがとう","translation":null}
            ]}
            """,
        ]
    )!;
    var filteredWithTrans = ((IEnumerable)filterValidReplies.Invoke(null, [target, parsedObjects, true])!)
        .Cast<object>()
        .ToArray();
    Check(
        filteredWithTrans.Length == 3
            && OptionText(filteredWithTrans[0]) == "了解！ すぐ行くよ"
            && OptionTranslation(filteredWithTrans[0]) == "收到！ 马上来"
            && OptionText(filteredWithTrans[1]) == "OK"
            && OptionTranslation(filteredWithTrans[1]) is null
            && OptionText(filteredWithTrans[2]) == "ありがとう"
            && OptionTranslation(filteredWithTrans[2]) is null,
        "Object replies should preserve cleaned translations while suppressing identical or null translations."
    );

    var filteredNoTrans = ((IEnumerable)filterValidReplies.Invoke(null, [target, parsedObjects, false])!)
        .Cast<object>()
        .ToArray();
    Check(
        filteredNoTrans.Length == 3 && filteredNoTrans.All(option => OptionTranslation(option) is null),
        "Disallowing translations should strip translations from all options."
    );

    var parsedStrings = parseCandidates.Invoke(null, ["""{"replies":["Sure thing!","On my way!"]}"""])!;
    var filteredStrings = ((IEnumerable)filterValidReplies.Invoke(null, [target, parsedStrings, true])!)
        .Cast<object>()
        .ToArray();
    Check(
        filteredStrings.Length == 2
            && OptionText(filteredStrings[0]) == "Sure thing!"
            && OptionTranslation(filteredStrings[0]) is null,
        "Legacy string-array responses should remain supported with null translations."
    );

    string[] rejectedPayloads =
    [
        """{"replies":[],"warnings":["quota"]}""",
        """{"replies":["partial""",
        """{"warnings":["quota"]}""",
        "```json\n{\"replies\":[\"partial\n```",
    ];
    foreach (var badPayload in rejectedPayloads)
    {
        var badCandidates = ((IEnumerable)parseCandidates.Invoke(null, [badPayload])!).Cast<object>().ToArray();
        Check(badCandidates.Length == 0, $"Malformed or unrelated JSON payload should be rejected: {badPayload}");
    }

    var plainTextCandidates = ((IEnumerable)parseCandidates.Invoke(null, ["[1] Hello\n[2] World"])!)
        .Cast<object>()
        .ToArray();
    Check(
        plainTextCandidates.Length == 2
            && OptionText(plainTextCandidates[0]) == "Hello"
            && OptionText(plainTextCandidates[1]) == "World",
        "Genuine numbered plain-text replies should remain supported."
    );

    const string privateText = "Synthetic private chat sentence";
    const string apiKey = "synthetic-secret";
    var errorBody = JsonSerializer.Serialize(
        new { error = new { message = $"{privateText} {apiKey}\n{new string('x', 200)}" } }
    );
    var createHttpError = aiReply.GetMethod("CreateHttpError", BindingFlags.Static | BindingFlags.NonPublic)!;
    var requestError = (Exception)
        createHttpError.Invoke(null, [System.Net.HttpStatusCode.BadRequest, errorBody, apiKey])!;
    Check(
        requestError.Message.Contains("HTTP 400")
            && !requestError.Message.Contains(privateText)
            && !requestError.Message.Contains(apiKey),
        "HTTP warning details should include the status and exclude provider text."
    );
    var displayNotice = requestError.GetType().GetProperty("DisplayMessage")!.GetValue(requestError)!;
    var preview = (string)
        displayNotice
            .GetType()
            .GetMethod("Format")!
            .Invoke(displayNotice, [System.Globalization.CultureInfo.InvariantCulture])!;
    Check(
        preview.Contains(privateText)
            && preview.Contains("[redacted]")
            && !preview.Contains(apiKey)
            && !preview.Contains('\n')
            && preview.EndsWith("...", StringComparison.Ordinal),
        "The UI should show a redacted and truncated provider preview."
    );

    Console.WriteLine("AI reply configuration, migration recovery, and prompt examples passed.");

    void AddExample(string context, params string[] replies)
    {
        dynamic example = Activator.CreateInstance(
            plugin.GetType("FFXIVMomoTalk.AiReplyExample", throwOnError: true)!
        )!;
        example.Context = context;
        example.Replies = replies.ToList();
        reloaded.LlmCustomExamples.Add(example);
    }

    string BuildPrompt(string? forcedLanguage = null, string? uiLanguage = "en")
    {
        var examples = snapshotExamples.Invoke(null, [(object)reloaded.EffectiveLlmExamples]);
        return (string)
            buildPrompt.Invoke(
                null,
                [(string)reloaded.EffectiveLlmPrompt, target, examples, forcedLanguage, uiLanguage]
            )!;
    }
}
finally
{
    foreach (var file in directory.EnumerateFiles())
        file.Delete();
    directory.Delete();
}

object Load() => load.Invoke(null, [host, storage, log])!;

(object Config, bool NeedsRewrite) LoadWithRewriteFlag()
{
    object?[] arguments = [host, storage, log, false];
    var result = loadWithRewrite.Invoke(null, arguments)!;
    return (result, (bool)arguments[3]!);
}

static string Context(object example) => (string)example.GetType().GetProperty("Context")!.GetValue(example)!;

static IEnumerable<string> Replies(object example) =>
    (IEnumerable<string>)example.GetType().GetProperty("Replies")!.GetValue(example)!;

static string OptionText(object option) => (string)option.GetType().GetProperty("Text")!.GetValue(option)!;

static string? OptionTranslation(object option) =>
    (string?)option.GetType().GetProperty("Translation")!.GetValue(option);

static string V1Settings(string prompt) =>
    JsonSerializer
        .Serialize(
            new
            {
                Version = 1,
                UiLanguage = "ja",
                ShowFloatingEntry = false,
                ShowIntroAnimation = false,
                ShowSelfAvatar = true,
                EntryOffsetX = 17.5,
                EntryOffsetY = 26,
                LlmEndpoint = "https://example.invalid/v1",
                LlmApiKey = "2026-10-01T00:00:00Z",
                LlmModel = "fixture-model",
                LlmContextWindowMinutes = 7,
                LlmContextMaxMessages = 18,
                LlmContextMinMessages = 3,
                LlmPrompt = prompt,
            }
        )
        .Insert(
            1,
            """
            "$type":"FFXIVMomoTalk.Configuration, FFXIVMomoTalk",
            """
        );

static TaskCompletionSource<bool> NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

static async Task WaitSignal(TaskCompletionSource<bool> signal, string description)
{
    try
    {
        await signal.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
    catch (TimeoutException ex)
    {
        throw new TimeoutException($"Timed out waiting for {description}.", ex);
    }
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

namespace MomoTalkTests
{
    public class ConfigTestProxy : DispatchProxy
    {
        private Func<MethodInfo, object?[], object?>? handle;

        public static object Create(Type interfaceType, Func<MethodInfo, object?[], object?> handle)
        {
            var proxy = (ConfigTestProxy)DispatchProxy.Create(interfaceType, typeof(ConfigTestProxy));
            proxy.handle = handle;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            handle!(targetMethod!, args ?? []);
    }
}
