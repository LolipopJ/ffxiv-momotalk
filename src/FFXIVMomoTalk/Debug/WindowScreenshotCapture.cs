#if DEBUG
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Debug;

internal readonly record struct ScreenshotResult(bool Succeeded, string Value);

internal sealed class WindowScreenshotCapture(
    string screenshotsDirectory,
    ITextureProvider textures,
    IUiBuilder uiBuilder,
    IPluginLog log
) : IAsyncDisposable
{
    private const uint DxgiFormatR8G8B8A8Unorm = 28;
    private const uint DxgiFormatR8G8B8A8UnormSrgb = 29;
    private const uint DxgiFormatB8G8R8A8Unorm = 87;
    private const uint DxgiFormatB8G8R8A8UnormSrgb = 91;
    private const uint D3D11UsageStaging = 3;
    private const uint D3D11CpuAccessRead = 0x20000;
    private const uint D3D11MapRead = 1;

    private static readonly Guid IidId3d11Device = new("db6f6ddb-ac77-4e88-8253-819df9bbf140");
    private static readonly Guid IidId3d11Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    private static readonly Guid IidId3d11ShaderResourceView = new("b0e06fe0-8192-4e1a-b1ca-36d7414710b2");

    private readonly Lock pendingGate = new();
    private readonly Queue<PendingWork> pendingPresentWork = new();
    private readonly CancellationTokenSource disposeCts = new();
    private Task activeCaptureTask = Task.CompletedTask;
    private int capturing;
    private bool disposed;

    public bool IsCapturing => Volatile.Read(ref capturing) != 0;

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

    public bool TryBeginCapture(
        uint viewportId,
        Vector2 uv0,
        Vector2 uv1,
        float windowPixelWidth,
        float logicalCornerRadiusPx,
        Action<ScreenshotResult> onCompleted
    )
    {
        lock (pendingGate)
        {
            if (disposed || Interlocked.CompareExchange(ref capturing, 1, 0) != 0)
                return false;

            var token = disposeCts.Token;
            activeCaptureTask = CaptureAsync(
                viewportId,
                uv0,
                uv1,
                windowPixelWidth,
                logicalCornerRadiusPx,
                onCompleted,
                token
            );
            return true;
        }
    }

    public void ProcessPresentThreadWork()
    {
        List<PendingWork> work;
        lock (pendingGate)
        {
            if (pendingPresentWork.Count == 0)
                return;

            work = [.. pendingPresentWork];
            pendingPresentWork.Clear();
        }

        foreach (var item in work)
            item.Execute();
    }

    public void CancelPending()
    {
        List<PendingWork> drained;
        lock (pendingGate)
        {
            disposed = true;
            drained = [.. pendingPresentWork];
            pendingPresentWork.Clear();
        }

        try
        {
            disposeCts.Cancel();
        }
        catch (ObjectDisposedException) { }

        foreach (var item in drained)
            item.Cancel();
    }

    public async ValueTask DisposeAsync()
    {
        CancelPending();

        Task inFlight;
        lock (pendingGate)
            inFlight = activeCaptureTask;

        try
        {
            await inFlight.ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }

        disposeCts.Dispose();
    }

    private Task<T> RunOnPresentThreadAsync<T>(Func<T> action)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (pendingGate)
        {
            if (disposed)
            {
                tcs.SetCanceled();
                return tcs.Task;
            }

            pendingPresentWork.Enqueue(
                new PendingWork(
                    () =>
                    {
                        try
                        {
                            tcs.TrySetResult(action());
                        }
                        catch (Exception ex)
                        {
                            tcs.TrySetException(ex);
                        }
                    },
                    () => tcs.TrySetCanceled()
                )
            );
        }

        return tcs.Task;
    }

    private async Task CaptureAsync(
        uint viewportId,
        Vector2 uv0,
        Vector2 uv1,
        float windowPixelWidth,
        float logicalCornerRadiusPx,
        Action<ScreenshotResult> onCompleted,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var args = new ImGuiViewportTextureArgs
            {
                ViewportId = viewportId,
                AutoUpdate = false,
                TakeBeforeImGuiRender = false,
                KeepTransparency = false,
                Uv0 = uv0,
                Uv1 = uv1,
            };

            using var wrap = await textures
                .CreateFromImGuiViewportAsync(args, "MomoTalk.DebugScreenshot", cancellationToken)
                .ConfigureAwait(false);

            // D3D11 immediate context is not thread-safe against FFXIV's RenderThread;
            // run staging CopyResource/Map/Unmap strictly inside IDXGISwapChain::Present (UiBuilder.Draw).
            var readback = await RunOnPresentThreadAsync(() => ReadTexturePixels(uiBuilder.DeviceHandle, wrap))
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            var fileName = $"momotalk-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}.png";
            var finalPath = Path.Combine(screenshotsDirectory, fileName);

            await Task.Run(
                    () =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var cornerRadiusPx = logicalCornerRadiusPx * (readback.Width / MathF.Max(1f, windowPixelWidth));
                        PngEncoder.ApplyRoundedCornersAlpha(
                            readback.Rgba,
                            readback.Width,
                            readback.Height,
                            cornerRadiusPx
                        );
                        var pngBytes = PngEncoder.EncodeRgba(readback.Rgba, readback.Width, readback.Height);

                        Directory.CreateDirectory(screenshotsDirectory);
                        var tempPath = finalPath + ".tmp";
                        File.WriteAllBytes(tempPath, pngBytes);
                        File.Move(tempPath, finalPath, overwrite: true);
                    },
                    cancellationToken
                )
                .ConfigureAwait(false);

            log.Information("Saved debug screenshot to {Path}", finalPath);
            onCompleted(new ScreenshotResult(true, fileName));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            log.Error(exception, "Failed to capture MomoTalk window screenshot.");
            onCompleted(new ScreenshotResult(false, exception.Message));
        }
        finally
        {
            Interlocked.Exchange(ref capturing, 0);
        }
    }

    private readonly record struct PendingWork(Action Execute, Action Cancel);

    private static unsafe (byte[] Rgba, int Width, int Height) ReadTexturePixels(
        nint deviceHandle,
        IDalamudTextureWrap wrap
    )
    {
        var rawDevice = (void*)deviceHandle;
        var rawSrv = (void*)(nuint)wrap.Handle.Handle;
        if (rawDevice is null || rawSrv is null)
            throw new InvalidOperationException("D3D11 device or captured texture handle is unavailable.");

        void* device = null;
        void* context = null;
        void* srv = null;
        void* resource = null;
        void* srcTexture = null;
        void* staging = null;
        var mapped = false;

        try
        {
            ThrowIfFailed(QueryInterface(rawDevice, IidId3d11Device, out device), "QueryInterface(ID3D11Device)");
            ThrowIfFailed(
                QueryInterface(rawSrv, IidId3d11ShaderResourceView, out srv),
                "QueryInterface(ID3D11ShaderResourceView)"
            );

            GetSrvResource(srv, out resource);
            if (resource is null)
                throw new InvalidOperationException("Captured SRV returned a null resource.");

            ThrowIfFailed(
                QueryInterface(resource, IidId3d11Texture2D, out srcTexture),
                "QueryInterface(ID3D11Texture2D)"
            );

            D3D11Texture2DDesc srcDesc;
            GetTexture2DDesc(srcTexture, &srcDesc);

            if (srcDesc.Width == 0 || srcDesc.Height == 0)
                throw new InvalidOperationException("Captured texture has zero dimensions.");
            if (srcDesc.SampleCount != 1)
                throw new NotSupportedException(
                    $"Multisampled textures (SampleCount={srcDesc.SampleCount}) are unsupported."
                );

            var isBgra = srcDesc.Format switch
            {
                DxgiFormatB8G8R8A8Unorm or DxgiFormatB8G8R8A8UnormSrgb => true,
                DxgiFormatR8G8B8A8Unorm or DxgiFormatR8G8B8A8UnormSrgb => false,
                _ => throw new NotSupportedException($"Unsupported DXGI_FORMAT ({srcDesc.Format})."),
            };

            var stagingDesc = srcDesc;
            stagingDesc.Usage = D3D11UsageStaging;
            stagingDesc.BindFlags = 0;
            stagingDesc.CpuAccessFlags = D3D11CpuAccessRead;
            stagingDesc.MiscFlags = 0;

            ThrowIfFailed(CreateTexture2D(device, &stagingDesc, out staging), "CreateTexture2D(Staging)");
            GetImmediateContext(device, out context);
            CopyResource(context, staging, srcTexture);

            D3D11MappedSubresource map;
            ThrowIfFailed(Map(context, staging, 0, D3D11MapRead, 0, &map), "ID3D11DeviceContext.Map");
            mapped = true;

            var width = checked((int)srcDesc.Width);
            var height = checked((int)srcDesc.Height);
            var rgba = new byte[checked(width * height * 4)];
            var dstStride = width * 4;
            var srcBase = (byte*)map.Data;

            for (var y = 0; y < height; y++)
            {
                var srcRow = srcBase + (nuint)y * map.RowPitch;
                var dstOffset = y * dstStride;
                for (var x = 0; x < width; x++)
                {
                    var s = x * 4;
                    var d = dstOffset + s;
                    if (isBgra)
                    {
                        rgba[d] = srcRow[s + 2];
                        rgba[d + 1] = srcRow[s + 1];
                        rgba[d + 2] = srcRow[s];
                    }
                    else
                    {
                        rgba[d] = srcRow[s];
                        rgba[d + 1] = srcRow[s + 1];
                        rgba[d + 2] = srcRow[s + 2];
                    }

                    rgba[d + 3] = 255;
                }
            }

            return (rgba, width, height);
        }
        finally
        {
            if (mapped && context is not null && staging is not null)
                Unmap(context, staging, 0);

            Release(staging);
            Release(srcTexture);
            Release(resource);
            Release(srv);
            Release(context);
            Release(device);
        }
    }

    private static unsafe int QueryInterface(void* unknown, Guid iid, out void* result)
    {
        void* ppv = null;
        var vtbl = *(void***)unknown;
        var fn = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)vtbl[0];
        var hr = fn(unknown, &iid, &ppv);
        result = ppv;
        return hr;
    }

    private static unsafe void Release(void* unknown)
    {
        if (unknown is null)
            return;

        var vtbl = *(void***)unknown;
        var fn = (delegate* unmanaged[Stdcall]<void*, uint>)vtbl[2];
        _ = fn(unknown);
    }

    private static unsafe int CreateTexture2D(void* device, D3D11Texture2DDesc* desc, out void* texture)
    {
        void* ppTex = null;
        var vtbl = *(void***)device;
        var fn = (delegate* unmanaged[Stdcall]<void*, D3D11Texture2DDesc*, void*, void**, int>)vtbl[5];
        var hr = fn(device, desc, null, &ppTex);
        texture = ppTex;
        return hr;
    }

    private static unsafe void GetImmediateContext(void* device, out void* context)
    {
        void* ppCtx = null;
        var vtbl = *(void***)device;
        var fn = (delegate* unmanaged[Stdcall]<void*, void**, void>)vtbl[40];
        fn(device, &ppCtx);
        context = ppCtx;
    }

    private static unsafe void GetSrvResource(void* srv, out void* resource)
    {
        void* ppRes = null;
        var vtbl = *(void***)srv;
        var fn = (delegate* unmanaged[Stdcall]<void*, void**, void>)vtbl[7];
        fn(srv, &ppRes);
        resource = ppRes;
    }

    private static unsafe void GetTexture2DDesc(void* texture, D3D11Texture2DDesc* desc)
    {
        var vtbl = *(void***)texture;
        var fn = (delegate* unmanaged[Stdcall]<void*, D3D11Texture2DDesc*, void>)vtbl[10];
        fn(texture, desc);
    }

    private static unsafe int Map(
        void* context,
        void* resource,
        uint subresource,
        uint mapType,
        uint mapFlags,
        D3D11MappedSubresource* mappedResource
    )
    {
        var vtbl = *(void***)context;
        var fn = (delegate* unmanaged[Stdcall]<void*, void*, uint, uint, uint, D3D11MappedSubresource*, int>)vtbl[14];
        return fn(context, resource, subresource, mapType, mapFlags, mappedResource);
    }

    private static unsafe void Unmap(void* context, void* resource, uint subresource)
    {
        var vtbl = *(void***)context;
        var fn = (delegate* unmanaged[Stdcall]<void*, void*, uint, void>)vtbl[15];
        fn(context, resource, subresource);
    }

    private static unsafe void CopyResource(void* context, void* dstResource, void* srcResource)
    {
        var vtbl = *(void***)context;
        var fn = (delegate* unmanaged[Stdcall]<void*, void*, void*, void>)vtbl[47];
        fn(context, dstResource, srcResource);
    }

    private static void ThrowIfFailed(int hr, string operation)
    {
        if (hr < 0)
            throw new InvalidOperationException($"{operation} failed with HRESULT 0x{hr:X8}.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3D11Texture2DDesc
    {
        public uint Width;
        public uint Height;
        public uint MipLevels;
        public uint ArraySize;
        public uint Format;
        public uint SampleCount;
        public uint SampleQuality;
        public uint Usage;
        public uint BindFlags;
        public uint CpuAccessFlags;
        public uint MiscFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3D11MappedSubresource
    {
        public unsafe void* Data;
        public uint RowPitch;
        public uint DepthPitch;
    }
}
#endif
