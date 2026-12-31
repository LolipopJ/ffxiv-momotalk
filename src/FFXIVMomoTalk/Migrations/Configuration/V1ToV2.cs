using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Chat;
using PluginConfiguration = FFXIVMomoTalk.Configuration;

namespace FFXIVMomoTalk.Migrations.Configuration;

internal static class V1ToV2
{
    private const string DefaultV1Prompt =
        "You are a player chatting casually in FINAL FANTASY XIV.\n"
        + "Suggest 1 to 3 short, natural, everyday single-line replies\n"
        + "that fit the recent conversation with varied tones or angles.\n"
        + "Always match the language used in the recent messages\n"
        + "(e.g. Chinese, English, or Japanese).\n"
        + "Avoid robotic phrasing, long paragraphs, or explanations.";

    public static PluginConfiguration? Migrate(
        string path,
        string rawV1,
        JsonObject json,
        IReliableFileStorage storage,
        IPluginLog log
    )
    {
        var step = "back up v1 settings";
        var backupBase = path + ".v1.bak";
        var backupPath = backupBase;
        string? createdBackupPath = null;
        try
        {
            for (var copy = 1; File.Exists(backupPath); copy++)
                backupPath = $"{backupBase}.{copy}";

            if (Path.GetDirectoryName(backupPath) is { Length: > 0 } dir)
                Directory.CreateDirectory(dir);

            using (var stream = new FileStream(backupPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(rawV1);
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            createdBackupPath = backupPath;
            log.Information(
                "Configuration v1 backup created at {BackupPath}. To roll back, close the game and replace {ConfigPath} with a copy of this backup.",
                backupPath,
                path
            );

            step = "convert v1 settings";
            var oldPrompt = string.Empty;
            if (json.TryGetPropertyValue("LlmPrompt", out var promptNode) && promptNode is not null)
            {
                if (promptNode is not JsonValue promptValue || promptValue.GetValueKind() != JsonValueKind.String)
                    throw new JsonException("The v1 prompt must be text.");

                oldPrompt = promptValue.GetValue<string>();
            }

            var normalizedPrompt = oldPrompt.ReplaceLineEndings("\n").Trim();
            var isCustom = normalizedPrompt.Length > 0 && normalizedPrompt != DefaultV1Prompt;
            json["LlmPromptPreset"] = isCustom ? AiReplyPresets.CustomId : AiReplyPresets.DefaultId;
            json["LlmCustomPrompt"] = isCustom ? oldPrompt : AiReplyPresets.DefaultPrompt;
            json["LlmCustomExamples"] = new JsonArray();
            json.Remove("LlmPrompt");
            json.Remove("$type");
            json["Version"] = 2;

            step = "deserialize and validate v2 settings";
            var migrated = PluginConfiguration.DeserializeCurrent(json);

            step = "replace the configuration file";
            var serialized = json.ToJsonString(PluginConfiguration.JsonOptions);
            Task.Run(() => storage.WriteAllTextAsync(path, serialized)).GetAwaiter().GetResult();
            return migrated;
        }
        catch (Exception exception)
        {
            if (createdBackupPath is not null)
            {
                log.Error(
                    "Configuration migration v1 to v2 failed at {Step} ({ErrorType}). The existing file was preserved. Backup path: {BackupPath}.",
                    step,
                    exception.GetType().Name,
                    createdBackupPath
                );
            }
            else
            {
                log.Error(
                    "Configuration migration v1 to v2 failed at {Step} ({ErrorType}). The existing file was preserved.",
                    step,
                    exception.GetType().Name
                );
            }

            return null;
        }
    }
}
