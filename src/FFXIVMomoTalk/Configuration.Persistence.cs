using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Migrations.Configuration;

namespace FFXIVMomoTalk;

public sealed partial class Configuration
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
    };

    internal string SerializeToJson() => JsonSerializer.Serialize(this, JsonOptions);

    internal static Configuration DeserializeCurrent(JsonObject json)
    {
        if (
            json.Deserialize<Configuration>(JsonOptions) is not { Version: CurrentVersion } config
            || !config.HasValidExamples()
        )
        {
            throw new JsonException("Settings do not match the current configuration.");
        }

        config.LlmContextMinMessages = Math.Min(config.LlmContextMinMessages, config.LlmContextMaxMessages);
        config.PruneUnseenEasterEggs();
        config.PruneExpiredEasterEggHolidayDates(DateOnly.FromDateTime(DateTime.Now));
        return config;
    }

    public static Configuration Load(
        IDalamudPluginInterface pluginInterface,
        IReliableFileStorage storage,
        IPluginLog log
    ) => Load(pluginInterface, storage, log, out _);

    public static Configuration Load(
        IDalamudPluginInterface pluginInterface,
        IReliableFileStorage storage,
        IPluginLog log,
        out bool needsRewrite
    )
    {
        needsRewrite = false;
        var path = pluginInterface.ConfigFile.FullName;
        if (!storage.Exists(path))
            return new Configuration();

        var attempts = 0;
        long? version = null;
        string? v1Raw = null;
        JsonObject? v1Json = null;
        Configuration? loaded = null;
        var incompatible = false;
        var step = "read version";

        try
        {
            Task.Run(() => storage.ReadAllTextAsync(path, raw =>
                    {
                        attempts++;
                        version = null;
                        v1Raw = null;
                        v1Json = null;
                        loaded = null;
                        incompatible = false;
                        step = "read version";

                        if (JsonNode.Parse(raw) is not JsonObject json)
                            throw new JsonException("Configuration root must be a JSON object.");

                        if (
                            json[nameof(Version)] is JsonValue versionValue
                            && versionValue.GetValueKind() == JsonValueKind.Number
                            && versionValue.TryGetValue<long>(out var parsedVersion)
                        )
                        {
                            version = parsedVersion;
                        }

                        if (version == 1)
                        {
                            v1Raw = raw;
                            v1Json = json;
                            return;
                        }

                        if (version == CurrentVersion)
                        {
                            step = "deserialize and validate settings";
                            loaded = DeserializeCurrent(json);
                            return;
                        }

                        // Do not throw for syntactically valid JSON with an unknown or future version
                        // so IReliableFileStorage does not roll back a newer file to an older backup.
                        incompatible = true;
                    }))
                .GetAwaiter()
                .GetResult();

            if (incompatible)
            {
                log.Error(
                    "Configuration version check failed (source {SourceVersion}, target v{TargetVersion}). The existing file was preserved.",
                    version?.ToString(CultureInfo.InvariantCulture) ?? "unknown",
                    CurrentVersion
                );
                return new Configuration { PreserveExistingFile = true };
            }

            if (v1Json is not null)
            {
                if (attempts > 1 || !File.Exists(path))
                {
                    log.Warning(
                        "Configuration v1 was recovered from reliable storage backup before migrating to v{TargetVersion}.",
                        CurrentVersion
                    );
                }

                return V1ToV2.Migrate(path, v1Raw!, v1Json, storage, log)
                    ?? new Configuration { PreserveExistingFile = true };
            }

            if (loaded is not null)
            {
                if (attempts > 1 || !File.Exists(path))
                {
                    needsRewrite = true;
                    log.Warning(
                        "Configuration was recovered from reliable storage backup and will be rewritten to disk."
                    );
                }

                return loaded;
            }

            log.Error(
                "Configuration version check failed (source {SourceVersion}, target v{TargetVersion}). The existing file was preserved.",
                version?.ToString(CultureInfo.InvariantCulture) ?? "unknown",
                CurrentVersion
            );
        }
        catch (Exception exception)
        {
            log.Error(
                "Configuration {Step} failed (source {SourceVersion}, target v{TargetVersion}, {ErrorType}). The existing file was preserved.",
                step,
                version?.ToString(CultureInfo.InvariantCulture) ?? "unknown",
                CurrentVersion,
                exception.GetType().Name
            );
        }

        return new Configuration { PreserveExistingFile = true };
    }

    internal ConfigResetResult TryBackupAndReset(
        string configPath,
        IReliableFileStorage storage,
        IPluginLog log,
        out string? writtenJson
    )
    {
        writtenJson = null;
        if (!PreserveExistingFile)
            return new ConfigResetResult(false, null, null);

        var step = "back up preserved settings";
        string? createdBackupPath = null;
        try
        {
            var backupBase = configPath + ".bak";
            var backupPath = backupBase;
            for (var copy = 1; File.Exists(backupPath); copy++)
                backupPath = $"{backupBase}.{copy}";

            if (Path.GetDirectoryName(backupPath) is { Length: > 0 } dir)
                Directory.CreateDirectory(dir);

            if (File.Exists(configPath))
            {
                File.Copy(configPath, backupPath, overwrite: false);
            }
            else if (storage.Exists(configPath))
            {
                var bytes = Task.Run(() => storage.ReadAllBytesAsync(configPath)).GetAwaiter().GetResult();
                using var stream = new FileStream(backupPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            else
            {
                backupPath = null;
            }

            if (backupPath is not null)
            {
                createdBackupPath = backupPath;
                log.Information(
                    "Preserved configuration backup created at {BackupPath}. To roll back, close the game and replace {ConfigPath} with a copy of this backup.",
                    backupPath,
                    configPath
                );
            }

            step = "write default settings";
            var defaults = new Configuration();
            var json = defaults.SerializeToJson();
            Task.Run(() => storage.WriteAllTextAsync(configPath, json)).GetAwaiter().GetResult();

            ResetToDefaults();
            writtenJson = json;
            return new ConfigResetResult(true, createdBackupPath, null);
        }
        catch (Exception exception)
        {
            if (createdBackupPath is not null)
            {
                log.Error(
                    "Configuration reset failed at {Step} ({ErrorType}). The existing file was preserved. Backup path: {BackupPath}.",
                    step,
                    exception.GetType().Name,
                    createdBackupPath
                );
            }
            else
            {
                log.Error(
                    "Configuration reset failed at {Step} ({ErrorType}). The existing file was preserved.",
                    step,
                    exception.GetType().Name
                );
            }

            return new ConfigResetResult(false, createdBackupPath, null);
        }
    }
}
