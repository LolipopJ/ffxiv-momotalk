#if DEBUG
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Interface;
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
    private readonly ITextureProvider textures;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly WindowScreenshotCapture screenshotCapture;
    private readonly ShowcaseAvatarProvider showcaseAvatars;
    private readonly Lock toastGate = new();
    private readonly Lock retireGate = new();
    private readonly List<Task> retiringHosts = [];

    private ShowcaseHost? activeHost;
    private MomoTalkWindow? showcaseWindow;
    private volatile bool showcaseTransitioning;
    private volatile bool disposed;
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
        ITextureProvider textures,
        IFramework framework,
        IUiBuilder uiBuilder,
        IPluginLog log
    )
    {
        this.windows = windows;
        this.realMainWindow = realMainWindow;
        this.config = config;
        this.saveConfig = saveConfig;
        this.textures = textures;
        this.framework = framework;
        this.log = log;

        screenshotCapture = new WindowScreenshotCapture(
            Path.Combine(configDirectory, "screenshots"),
            textures,
            uiBuilder,
            log
        );
        showcaseAvatars = new ShowcaseAvatarProvider(Path.Combine(configDirectory, "showcase-avatars"), textures, log);

        _ = Task.Run(CleanupStaleSandboxes);
    }

    public bool IsShowcaseActive => showcaseWindow is not null;

    public bool IsShowcaseTransitioning => showcaseTransitioning;

    public MomoTalkWindow ActiveMainWindow => showcaseWindow ?? realMainWindow;

    public void ProcessPresentThreadWork() => screenshotCapture.ProcessPresentThreadWork();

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
    ) => screenshotCapture.TryBeginCapture(viewportId, uv0, uv1, windowPixelWidth, logicalCornerRadiusPx, result =>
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
        if (disposed || showcaseTransitioning || enabled == IsShowcaseActive)
            return;

        if (!enabled)
        {
            DisableShowcaseOnFrameworkThread();
            return;
        }

        showcaseTransitioning = true;
        var language = Loc.Culture.Name;
        _ = EnableShowcaseAsync(language);
    }

    public void OnLanguageChanged(string languageCode)
    {
        if (disposed || showcaseTransitioning || showcaseWindow is null || activeHost is null)
            return;

        var targetLanguage = ShowcaseDataset.NormalizeLanguage(languageCode);
        if (StringComparer.Ordinal.Equals(targetLanguage, activeHost.Language))
            return;

        showcaseTransitioning = true;
        _ = RebuildShowcaseForLanguageAsync(targetLanguage);
    }

    public void Detach()
    {
        disposed = true;
        showcaseTransitioning = false;
        screenshotCapture.CancelPending();
        if (showcaseWindow is { } window)
        {
            showcaseWindow = null;
            RemoveWindowIfPresent(window);
            window.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        disposed = true;
        await screenshotCapture.DisposeAsync().ConfigureAwait(false);
        if (activeHost is { } current)
        {
            activeHost = null;
            TrackRetiringHost(current.DisposeAsync().AsTask());
        }

        Task[] pendingRetire;
        lock (retireGate)
            pendingRetire = [.. retiringHosts];

        if (pendingRetire.Length > 0)
            await Task.WhenAll(pendingRetire).ConfigureAwait(false);

        showcaseAvatars.Dispose();
    }

    private async Task EnableShowcaseAsync(string language)
    {
        ShowcaseHost? nextHost = null;
        try
        {
            nextHost = await ShowcaseHost.CreateAndSeedAsync(language, showcaseAvatars).ConfigureAwait(false);
            await framework
                .RunOnFrameworkThread(() =>
                {
                    if (disposed || showcaseWindow is not null)
                    {
                        TrackRetiringHost(nextHost.DisposeAsync().AsTask());
                        nextHost = null;
                        showcaseTransitioning = false;
                        return;
                    }

                    var nextWindow = nextHost.CreateWindow(config, saveConfig, textures, log);
                    nextWindow.AttachDebugPromoController(this);
                    nextWindow.PreloadAssets();

                    var state = realMainWindow.CaptureDebugWindowState();
                    realMainWindow.PrepareForShowcaseHandoff();
                    RemoveWindowIfPresent(realMainWindow);
                    windows.AddWindow(nextWindow);

                    activeHost = nextHost;
                    showcaseWindow = nextWindow;
                    nextHost = null;

                    nextWindow.ApplyDebugWindowState(state, preserveNavigation: false);
                    showcaseTransitioning = false;
                })
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            log.Error(exception, "Failed to start Showcase demo mode.");
            if (nextHost is not null)
                TrackRetiringHost(nextHost.DisposeAsync().AsTask());
            showcaseTransitioning = false;
        }
    }

    private void DisableShowcaseOnFrameworkThread()
    {
        var oldWindow = showcaseWindow;
        var oldHost = activeHost;
        if (oldWindow is null)
            return;

        var state = oldWindow.CaptureDebugWindowState();
        oldWindow.PrepareForShowcaseHandoff();
        RemoveWindowIfPresent(oldWindow);
        windows.AddWindow(realMainWindow);

        showcaseWindow = null;
        activeHost = null;
        realMainWindow.ApplyDebugWindowState(state, preserveNavigation: false);
        oldWindow.Dispose();

        if (oldHost is not null)
            TrackRetiringHost(oldHost.DisposeAsync().AsTask());
    }

    private async Task RebuildShowcaseForLanguageAsync(string targetLanguage)
    {
        ShowcaseHost? nextHost = null;
        try
        {
            nextHost = await ShowcaseHost.CreateAndSeedAsync(targetLanguage, showcaseAvatars).ConfigureAwait(false);
            await framework
                .RunOnFrameworkThread(() =>
                {
                    var oldWindow = showcaseWindow;
                    var oldHost = activeHost;
                    if (disposed || oldWindow is null || oldHost is null)
                    {
                        TrackRetiringHost(nextHost.DisposeAsync().AsTask());
                        nextHost = null;
                        showcaseTransitioning = false;
                        return;
                    }

                    var nextWindow = nextHost.CreateWindow(config, saveConfig, textures, log);
                    nextWindow.AttachDebugPromoController(this);
                    nextWindow.PreloadAssets();

                    var state = oldWindow.CaptureDebugWindowState();
                    oldWindow.PrepareForShowcaseHandoff();
                    RemoveWindowIfPresent(oldWindow);
                    windows.AddWindow(nextWindow);

                    activeHost = nextHost;
                    showcaseWindow = nextWindow;
                    nextHost = null;

                    nextWindow.ApplyDebugWindowState(state, preserveNavigation: true);
                    oldWindow.Dispose();
                    TrackRetiringHost(oldHost.DisposeAsync().AsTask());
                    showcaseTransitioning = false;
                })
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            log.Error(exception, "Failed to rebuild Showcase sandbox for language change.");
            if (nextHost is not null)
                TrackRetiringHost(nextHost.DisposeAsync().AsTask());
            showcaseTransitioning = false;
        }
    }

    private void RemoveWindowIfPresent(Window window)
    {
        if (windows.Windows.Contains(window))
            windows.RemoveWindow(window);
    }

    private void TrackRetiringHost(Task disposeTask)
    {
        lock (retireGate)
            retiringHosts.Add(disposeTask);

        _ = disposeTask.ContinueWith(
            completed =>
            {
                if (completed.Exception is { } ex)
                    log.Debug("Showcase sandbox cleanup encountered an error ({FailureType}).", ex.GetType().Name);

                lock (retireGate)
                    retiringHosts.Remove(completed);
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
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
