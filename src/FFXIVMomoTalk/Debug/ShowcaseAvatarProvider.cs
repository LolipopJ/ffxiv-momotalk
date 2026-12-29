#if DEBUG
using System.Diagnostics;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Debug;

internal sealed class ShowcaseAvatarProvider(
    string directory,
    ITextureProvider textures,
    IFramework? framework,
    IPluginLog log
) : IAvatarProvider, IDisposable
{
    private static readonly string[] SupportedExtensions = [".png", ".jpg", ".jpeg", ".webp"];

    private readonly Lock gate = new();
    private readonly Dictionary<string, SlotEntry> slots = new(StringComparer.Ordinal);
    private readonly List<IDalamudTextureWrap> retiredWraps = new();
    private CancellationTokenSource reloadCts = new();
    private int generation;
    private bool retiredDisposeScheduled;
    private bool disposed;

    public static string? ResolveAvatarFilePath(string avatarsDirectory, string slotName)
    {
        if (
            string.IsNullOrWhiteSpace(avatarsDirectory)
            || string.IsNullOrWhiteSpace(slotName)
            || !Directory.Exists(avatarsDirectory)
        )
            return null;

        foreach (var ext in SupportedExtensions)
        {
            var candidate = Path.Combine(avatarsDirectory, slotName + ext);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public void EnsureDirectoryAndReadme()
    {
        Directory.CreateDirectory(directory);
        var readmePath = Path.Combine(directory, "README.txt");
        if (File.Exists(readmePath))
            return;

        const string readmeContent = """
            FFXIV MomoTalk Showcase Avatars
            ===============================

            Place custom avatar images in this folder using the slot names below.
            Supported extensions (checked in order): .png, .jpg, .jpeg, .webp
            Click "Refresh Avatars" in Settings -> Debug after adding or replacing files.

            Slots:
              self      -> Aoi Hoshino @ Bahamut (You)
              friend-1  -> Kana Tachibana @ Bahamut
              friend-2  -> Ren Takahashi @ Chocobo
              friend-3  -> Mina Serizawa @ Tonberry
              friend-4  -> Leo Vance @ Ixion
              friend-5  -> Sora Kisaragi @ Carbuncle
              friend-6  -> Hana Fujimoto @ Titan
              friend-7  -> Elias Thorne @ Hades
              friend-8  -> Yuki Minase @ Asura
              friend-9 .. friend-32 -> Additional showcase friends in list order

            ---
            可将自定义头像放入此目录，按以下槽位命名（支持 .png / .jpg / .jpeg / .webp）：
            self、friend-1 至 friend-32。替换或新增文件后，在 设置 -> 调试 中点击「刷新头像」即可生效。
            未放置文件的角色会自动回退为默认圆形剪影头像。
            """;

        File.WriteAllText(readmePath, readmeContent);
    }

    public void OpenAvatarFolder()
    {
        try
        {
            EnsureDirectoryAndReadme();
            Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            log.Error(exception, "Failed to open showcase avatars folder.");
        }
    }

    public void Reload()
    {
        CancellationTokenSource oldCts;
        List<IDalamudTextureWrap>? immediateDispose = null;
        var scheduleDeferredDispose = false;

        lock (gate)
        {
            if (disposed)
                return;

            generation++;
            oldCts = reloadCts;
            reloadCts = new CancellationTokenSource();
            var wraps = DrainWrapsLocked();
            if (wraps.Count > 0)
            {
                if (framework is not null)
                {
                    retiredWraps.AddRange(wraps);
                    if (!retiredDisposeScheduled)
                    {
                        retiredDisposeScheduled = true;
                        scheduleDeferredDispose = true;
                    }
                }
                else
                {
                    immediateDispose = wraps;
                }
            }
        }

        oldCts.Cancel();
        oldCts.Dispose();
        if (scheduleDeferredDispose && framework is not null)
            _ = framework.RunOnTick(DisposeRetiredWraps);

        if (immediateDispose is not null)
        {
            foreach (var wrap in immediateDispose)
                wrap.Dispose();
        }
    }

    public IDalamudTextureWrap? GetTexture(PlayerIdentity player)
    {
        if (ShowcaseDataset.ResolveAvatarSlotName(player.ContentId) is not { } slotName)
            return null;

        lock (gate)
        {
            if (disposed)
                return null;

            if (!slots.TryGetValue(slotName, out var entry))
            {
                entry = new SlotEntry();
                slots[slotName] = entry;
            }

            if (entry.Texture is not null)
                return entry.Texture;

            if (!entry.Requested)
            {
                entry.Requested = true;
                var currentGen = generation;
                var token = reloadCts.Token;
                _ = Task.Run(() => LoadSlotAsync(slotName, currentGen, token));
            }

            return null;
        }
    }

    public string GetLodestoneUrl(PlayerIdentity player)
    {
        _ = player;
        return "https://na.finalfantasyxiv.com/lodestone/";
    }

    public string? TryGetCachedAvatarUrl(PlayerIdentity player, bool triggerWarmup)
    {
        _ = player;
        _ = triggerWarmup;
        return null;
    }

    public void Dispose()
    {
        CancellationTokenSource oldCts;
        List<IDalamudTextureWrap> wrapsToDispose;

        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            generation++;
            oldCts = reloadCts;
            wrapsToDispose = DrainWrapsLocked();
            if (retiredWraps.Count > 0)
            {
                wrapsToDispose.AddRange(retiredWraps);
                retiredWraps.Clear();
            }
            retiredDisposeScheduled = false;
        }

        oldCts.Cancel();
        oldCts.Dispose();
        foreach (var wrap in wrapsToDispose)
            wrap.Dispose();
    }

    private void DisposeRetiredWraps()
    {
        List<IDalamudTextureWrap> wrapsToDispose;
        lock (gate)
        {
            retiredDisposeScheduled = false;
            if (retiredWraps.Count == 0)
                return;

            wrapsToDispose = [.. retiredWraps];
            retiredWraps.Clear();
        }

        foreach (var wrap in wrapsToDispose)
            wrap.Dispose();
    }

    private async Task LoadSlotAsync(string slotName, int expectedGeneration, CancellationToken token)
    {
        IDalamudTextureWrap? wrap = null;
        try
        {
            var path = ResolveAvatarFilePath(directory, slotName);
            if (path is null)
                return;

            var bytes = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
            if (bytes.Length == 0)
                return;

            wrap = await textures
                .CreateFromImageAsync(bytes, $"MomoTalk.ShowcaseAvatar.{slotName}", token)
                .ConfigureAwait(false);

            lock (gate)
            {
                if (disposed || generation != expectedGeneration || !slots.TryGetValue(slotName, out var entry))
                {
                    wrap.Dispose();
                    wrap = null;
                    return;
                }

                entry.Texture?.Dispose();
                entry.Texture = wrap;
                wrap = null;
            }
        }
        catch (OperationCanceledException)
        {
            wrap?.Dispose();
        }
        catch (Exception exception)
        {
            wrap?.Dispose();
            log.Debug(
                "Showcase avatar load failed for slot {Slot} ({FailureType}).",
                slotName,
                exception.GetType().Name
            );
        }
    }

    private List<IDalamudTextureWrap> DrainWrapsLocked()
    {
        var list = new List<IDalamudTextureWrap>(slots.Count);
        foreach (var entry in slots.Values)
        {
            if (entry.Texture is { } wrap)
                list.Add(wrap);
        }

        slots.Clear();
        return list;
    }

    private sealed class SlotEntry
    {
        public bool Requested { get; set; }

        public IDalamudTextureWrap? Texture { get; set; }
    }
}
#endif
