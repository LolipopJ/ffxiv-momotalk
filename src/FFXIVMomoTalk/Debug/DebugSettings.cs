#if DEBUG
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Windows;

namespace FFXIVMomoTalk.Debug;

internal sealed class DebugSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
    };

    private string? nextEasterEgg;
    private string? filePath;
    private IPluginLog? log;

    public string? NextEasterEgg
    {
        get => nextEasterEgg;
        set => nextEasterEgg = ThemeEasterEggs.NormalizeKey(value);
    }

    public bool ForceAliceTrueEnding { get; set; }

    [JsonIgnore]
    internal string? FilePath => filePath;

    public static DebugSettings Load(string configDirectory, IPluginLog log)
    {
        var path = Path.Combine(configDirectory, "debug.json");
        DebugSettings settings;
        if (!File.Exists(path))
        {
            settings = new DebugSettings();
        }
        else
        {
            try
            {
                var json = File.ReadAllText(path);
                settings = JsonSerializer.Deserialize<DebugSettings>(json, JsonOptions) ?? new DebugSettings();
            }
            catch (Exception exception)
            {
                log.Debug("Debug settings could not be read ({ErrorType}); using defaults.", exception.GetType().Name);
                settings = new DebugSettings();
            }
        }

        settings.filePath = path;
        settings.log = log;
        return settings;
    }

    public void Save()
    {
        if (string.IsNullOrEmpty(filePath))
            return;

        string? tempPath = null;
        try
        {
            if (Path.GetDirectoryName(filePath) is { Length: > 0 } dir)
                Directory.CreateDirectory(dir);

            tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, filePath, overwrite: true);
            tempPath = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log?.Warning("Debug settings could not be saved ({ErrorType}).", exception.GetType().Name);
        }
        finally
        {
            if (tempPath is not null)
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
#endif
