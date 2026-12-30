#if DEBUG
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Windows;

namespace FFXIVMomoTalk.Debug;

internal sealed partial class DebugPromoController : IAsyncDisposable
{
    private const double ToastDurationSeconds = 2.5;
    private const double ToastFadeSeconds = 0.4;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkF12 = 0x7B;

    private readonly WindowSystem windows;
    private readonly MomoTalkWindow realMainWindow;
    private readonly Configuration config;
    private readonly Action saveConfig;
    private readonly Action onUiLanguageChanged;
    private readonly ITextureProvider textures;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly DebugSettings debugSettings;
    private readonly WindowScreenshotCapture screenshotCapture;
    private readonly ShowcaseAvatarProvider showcaseAvatars;
    private readonly Lock toastGate = new();

    private ShowcaseHost? activeHost;
    private Task transition = Task.CompletedTask;
    private readonly CancellationTokenSource shutdown = new();
    private int detached;
    private bool targetShowcaseEnabled;
    private string? queuedShowcaseLanguage;
    private bool screenshotHotkeyDown;
    private long lastHotkeyPollAt;
    private string toastMessage = string.Empty;
    private bool toastIsError;
    private long toastShownAt;

    public DebugPromoController(
        string configDirectory,
        WindowSystem windows,
        MomoTalkWindow realMainWindow,
        Configuration config,
        Action saveConfig,
        Action onUiLanguageChanged,
        ITextureProvider textures,
        IFramework framework,
        ITextureReadbackProvider readback,
        IPluginLog log
    )
    {
        this.windows = windows;
        this.realMainWindow = realMainWindow;
        this.config = config;
        this.saveConfig = saveConfig;
        this.onUiLanguageChanged = onUiLanguageChanged;
        this.textures = textures;
        this.framework = framework;
        this.log = log;
        debugSettings = DebugSettings.Load(configDirectory, log);

        screenshotCapture = new WindowScreenshotCapture(
            Path.Combine(configDirectory, "screenshots"),
            textures,
            readback,
            log
        );
        showcaseAvatars = new ShowcaseAvatarProvider(
            Path.Combine(configDirectory, "showcase-avatars"),
            textures,
            framework,
            log
        );

        _ = Task.Run(CleanupStaleSandboxes);
    }

    public DebugSettings Settings => debugSettings;

    public bool IsShowcaseActive => activeHost is not null;

    public bool IsShowcaseTransitioning => !transition.IsCompleted;

    public MomoTalkWindow ActiveMainWindow => activeHost?.Window ?? realMainWindow;

    public void OpenScreenshotsFolder() => screenshotCapture.OpenScreenshotsFolder();

    public void OpenAvatarFolder() => showcaseAvatars.OpenAvatarFolder();

    public void RefreshAvatars() => showcaseAvatars.Reload();

    public void ClearScreenshotToast()
    {
        lock (toastGate)
        {
            toastMessage = string.Empty;
            toastShownAt = 0;
        }
    }

    public bool ConsumeScreenshotHotkey(bool imguiTriggered)
    {
        var f12State = GetAsyncKeyState(VkF12);
        var now = Stopwatch.GetTimestamp();
        var allowSinceLastPoll =
            lastHotkeyPollAt != 0 && Stopwatch.GetElapsedTime(lastHotkeyPollAt, now).TotalMilliseconds < 250.0;
        lastHotkeyPollAt = now;

        var isForeground = IsCurrentProcessForeground();
        var modsMatch = isForeground && IsVkDown(VkControl) && IsVkDown(VkShift) && !IsVkDown(VkMenu);
        var f12Down = (f12State & 0x8000) != 0;
        var f12PressedSinceLastPoll = (f12State & 0x0001) != 0;

        return EvaluateScreenshotHotkey(
            isForeground,
            modsMatch,
            f12Down,
            f12PressedSinceLastPoll,
            allowSinceLastPoll,
            imguiTriggered,
            ref screenshotHotkeyDown
        );
    }

    internal static bool EvaluateScreenshotHotkey(
        bool isForeground,
        bool modsMatch,
        bool f12Down,
        bool f12PressedSinceLastPoll,
        bool allowSinceLastPoll,
        bool imguiTriggered,
        ref bool wasComboDown
    )
    {
        if (!isForeground)
        {
            wasComboDown = false;
            return false;
        }

        var comboDown = modsMatch && f12Down;
        var triggered =
            (!wasComboDown && comboDown)
            || (!wasComboDown && modsMatch && allowSinceLastPoll && f12PressedSinceLastPoll)
            || (!wasComboDown && imguiTriggered);
        wasComboDown = comboDown || (wasComboDown && f12Down);
        return triggered;
    }

    public void BeginScreenshotCapture(
        uint viewportId,
        Vector2 uv0,
        Vector2 uv1,
        float windowPixelWidth,
        float logicalCornerRadiusPx
    ) => screenshotCapture.BeginCapture(viewportId, uv0, uv1, windowPixelWidth, logicalCornerRadiusPx, result =>
        {
            lock (toastGate)
            {
                toastIsError = !result.Succeeded;
                toastMessage = result.Succeeded
                    ? Loc.Format("DebugScreenshotSaved", result.Value)
                    : Loc.Format("DebugScreenshotFailed", result.Value);
                toastShownAt = Stopwatch.GetTimestamp();
            }
        });

    public bool TryGetActiveScreenshotToast(out string message, out bool isError, out float alpha)
    {
        lock (toastGate)
        {
            if (toastShownAt == 0 || string.IsNullOrEmpty(toastMessage))
            {
                message = string.Empty;
                isError = false;
                alpha = 0f;
                return false;
            }

            var elapsed = Stopwatch.GetElapsedTime(toastShownAt).TotalSeconds;
            if (elapsed >= ToastDurationSeconds)
            {
                toastMessage = string.Empty;
                toastShownAt = 0;
                message = string.Empty;
                isError = false;
                alpha = 0f;
                return false;
            }

            message = toastMessage;
            isError = toastIsError;
            var remaining = ToastDurationSeconds - elapsed;
            alpha = remaining < ToastFadeSeconds ? Math.Clamp((float)(remaining / ToastFadeSeconds), 0f, 1f) : 1f;
            return true;
        }
    }

    public void SetShowcaseEnabled(bool enabled)
    {
        if (
            Volatile.Read(ref detached) != 0
            || shutdown.IsCancellationRequested
            || IsShowcaseTransitioning
            || enabled == IsShowcaseActive
        )
            return;

        Volatile.Write(ref targetShowcaseEnabled, enabled);
        Volatile.Write(ref queuedShowcaseLanguage, null);
        transition = SwitchShowcaseAsync(enabled ? Loc.Culture.Name : null);
    }

    public void OnLanguageChanged(string languageCode)
    {
        if (Volatile.Read(ref detached) != 0 || shutdown.IsCancellationRequested)
            return;

        var language = ShowcaseDataset.NormalizeLanguage(languageCode);
        if (IsShowcaseTransitioning)
        {
            if (Volatile.Read(ref targetShowcaseEnabled))
                Volatile.Write(ref queuedShowcaseLanguage, language);
            return;
        }

        if (activeHost is null)
            return;

        if (language != activeHost.Language)
            transition = SwitchShowcaseAsync(language);
    }

    public void Detach()
    {
        if (Interlocked.Exchange(ref detached, 1) != 0)
            return;

        Volatile.Write(ref queuedShowcaseLanguage, null);
        shutdown.Cancel();
        if (activeHost is { } host)
        {
            activeHost = null;
            transition = Task.WhenAll(transition, host.DisposeAsync().AsTask());
        }
    }

    public async ValueTask DisposeAsync()
    {
        Detach();
        try
        {
            await Task.WhenAll(transition, screenshotCapture.DisposeAsync().AsTask()).ConfigureAwait(false);
        }
        finally
        {
            shutdown.Dispose();
            showcaseAvatars.Dispose();
        }
    }

    private async Task SwitchShowcaseAsync(string? initialLanguage)
    {
        var nextLanguage = initialLanguage;
        while (true)
        {
            ShowcaseHost? pending = null;
            try
            {
                if (nextLanguage is not null)
                {
                    pending = await Task.Run(() => ShowcaseHost.CreateAndSeedAsync(nextLanguage, showcaseAvatars))
                        .ConfigureAwait(false);
                }

                await framework
                    .RunOnTick(
                        () =>
                        {
                            var next = pending;
                            pending = null;
                            return ReplaceWindowAsync(next);
                        },
                        cancellationToken: shutdown.Token
                    )
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                log.Error(exception, "Failed to switch Showcase mode.");
                Volatile.Write(ref queuedShowcaseLanguage, null);
                return;
            }
            finally
            {
                if (pending is not null)
                    await pending.DisposeAsync().ConfigureAwait(false);
            }

            if (
                !shutdown.IsCancellationRequested
                && Volatile.Read(ref targetShowcaseEnabled)
                && activeHost is { } host
                && Interlocked.Exchange(ref queuedShowcaseLanguage, null) is { } queued
                && queued != host.Language
            )
            {
                nextLanguage = queued;
                continue;
            }

            Volatile.Write(ref queuedShowcaseLanguage, null);
            return;
        }
    }

    private async Task ReplaceWindowAsync(ShowcaseHost? next)
    {
        // The incoming host owns its window even if preparation fails.
        var retiring = next;
        try
        {
            if (shutdown.IsCancellationRequested)
                return;

            var current = ActiveMainWindow;
            var target = next?.CreateWindow(config, saveConfig, onUiLanguageChanged, textures, log, this)
                ?? realMainWindow;
            var state = current.CaptureDebugWindowState();
            current.PrepareForShowcaseHandoff();

            windows.RemoveWindow(current);
            windows.AddWindow(target);
            retiring = activeHost;
            activeHost = next;
            target.ApplyDebugWindowState(state, preserveNavigation: retiring is not null && next is not null);
        }
        finally
        {
            if (retiring is not null)
                await retiring.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static void CleanupStaleSandboxes()
    {
        var baseDir = ShowcaseHost.DefaultSandboxBaseDirectory;
        if (!Directory.Exists(baseDir))
            return;

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(baseDir))
                ShowcaseHost.TryDeleteDirectory(dir);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static bool IsVkDown(int vKey) => (GetAsyncKeyState(vKey) & 0x8000) != 0;

    private static bool IsCurrentProcessForeground()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == 0)
            return false;

        _ = GetWindowThreadProcessId(hwnd, out var pid);
        return pid == (uint)Environment.ProcessId;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int vKey);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hWnd, out uint processId);
}
#endif
