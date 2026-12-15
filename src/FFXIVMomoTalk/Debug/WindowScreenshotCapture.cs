#if DEBUG
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Debug;

internal readonly record struct ScreenshotResult(bool Succeeded, string Value);

internal sealed class WindowScreenshotCapture(
    string screenshotsDirectory,
    ITextureProvider textures,
    ITextureReadbackProvider readback,
    IPluginLog log
) : IAsyncDisposable
{
    private const int DxgiFormatB8G8R8A8Unorm = 87;
    private readonly Lock gate = new();
    private readonly CancellationTokenSource disposeCts = new();
    private Task activeCapture = Task.CompletedTask;
    private bool disposed;

    public void OpenScreenshotsFolder()
    {
        try
        {
            Directory.CreateDirectory(screenshotsDirectory);
            Process.Start(new ProcessStartInfo(screenshotsDirectory) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            log.Error(exception, "Failed to open screenshots folder.");
        }
    }

    public void BeginCapture(
        uint viewportId,
        Vector2 uv0,
        Vector2 uv1,
        float windowPixelWidth,
        float logicalCornerRadiusPx,
        Action<ScreenshotResult> onCompleted
    )
    {
        lock (gate)
        {
            if (disposed || !activeCapture.IsCompleted)
                return;

            var args = new ImGuiViewportTextureArgs
            {
                ViewportId = viewportId,
                AutoUpdate = false,
                TakeBeforeImGuiRender = false,
                KeepTransparency = false,
                Uv0 = uv0,
                Uv1 = uv1,
            };
            activeCapture = CaptureAsync(
                args,
                logicalCornerRadiusPx / MathF.Max(1f, windowPixelWidth),
                onCompleted,
                disposeCts.Token
            );
        }
    }

    public async ValueTask DisposeAsync()
    {
        Task pending;
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            pending = activeCapture;
            disposeCts.Cancel();
        }

        await pending.ConfigureAwait(false);
        disposeCts.Dispose();
    }

    private async Task CaptureAsync(
        ImGuiViewportTextureArgs args,
        float radiusToWidth,
        Action<ScreenshotResult> onCompleted,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var viewport = await textures
                .CreateFromImGuiViewportAsync(args, "MomoTalk.DebugScreenshot", cancellationToken)
                .ConfigureAwait(false);
            var (spec, pixels) = await readback
                .GetRawImageAsync(
                    viewport,
                    new TextureModificationArgs { DxgiFormat = DxgiFormatB8G8R8A8Unorm },
                    leaveWrapOpen: true,
                    cancellationToken
                )
                .ConfigureAwait(false);

            ApplyRoundedCornersAlpha(pixels, spec.Width, spec.Height, spec.Pitch, radiusToWidth * spec.Width);
            using var rounded = await textures
                .CreateFromRawAsync(spec, pixels, "MomoTalk.RoundedScreenshot", cancellationToken)
                .ConfigureAwait(false);

            var png = readback.GetSupportedImageEncoderInfos().First(codec => codec.MimeTypes.Contains("image/png"));
            var fileName = $"momotalk-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}.png";
            Directory.CreateDirectory(screenshotsDirectory);
            var path = Path.Combine(screenshotsDirectory, fileName);
            await readback
                .SaveToFileAsync(
                    rounded,
                    png.ContainerGuid,
                    path,
                    leaveWrapOpen: true,
                    cancellationToken: cancellationToken
                )
                .ConfigureAwait(false);

            log.Information("Saved debug screenshot to {Path}", path);
            onCompleted(new ScreenshotResult(true, fileName));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            log.Error(exception, "Failed to capture MomoTalk window screenshot.");
            onCompleted(new ScreenshotResult(false, exception.Message));
        }
    }

    internal static void ApplyRoundedCornersAlpha(byte[] pixels, int width, int height, int pitch, float cornerRadiusPx)
    {
        var radius = MathF.Min(cornerRadiusPx, Math.Min(width, height) * 0.5f);
        for (var y = 0; y + 0.5f < radius; y++)
        {
            var dy = radius - y - 0.5f;
            for (var x = 0; x + 0.5f < radius; x++)
            {
                var dx = radius - x - 0.5f;
                var coverage = Math.Clamp(radius + 0.5f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                var alpha = (byte)MathF.Round(255f * coverage);
                SetAlpha(x, y, alpha);
                SetAlpha(width - 1 - x, y, alpha);
                SetAlpha(x, height - 1 - y, alpha);
                SetAlpha(width - 1 - x, height - 1 - y, alpha);
            }
        }

        void SetAlpha(int x, int y, byte alpha)
        {
            var offset = y * pitch + x * 4;
            if (alpha == 0)
                pixels.AsSpan(offset, 4).Clear();
            else
                pixels[offset + 3] = alpha;
        }
    }
}
#endif
