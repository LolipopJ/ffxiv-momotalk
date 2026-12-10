using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Windows;

internal sealed record ThemeEasterEggInfo(
    string Key,
    MomoThemeId BaseTheme,
    string BaseThemeKey,
    string DisplayName,
    string HeaderTitle,
    string? StaticTagText,
    string? TagLocKey,
    string? TooltipLocKey,
    IReadOnlyList<string> IconResourceNames
)
{
    public string GetTagText() => StaticTagText ?? (TagLocKey is not null ? Loc.Text(TagLocKey) : string.Empty);

    public string? GetTooltipText() => TooltipLocKey is not null ? Loc.Text(TooltipLocKey) : null;
}

internal static class ThemeEasterEggs
{
    public const double TriggerChance = 0.01;
    public const double SpriteSwitchIntervalSeconds = 10.0;

    public static readonly IReadOnlyList<ThemeEasterEggInfo> All =
    [
        new(
            Key: "yuzusoft",
            BaseTheme: MomoThemeId.Yuzu,
            BaseThemeKey: "yuzu",
            DisplayName: "YuzuTalk (Ciallo)",
            HeaderTitle: "YuzuTalk",
            StaticTagText: "Ciallo～(∠・ω< )⌒☆",
            TagLocKey: null,
            TooltipLocKey: null,
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.yuzusoft.png"]
        ),
        new(
            Key: "yuuka-100kg",
            BaseTheme: MomoThemeId.Yuuka,
            BaseThemeKey: "yuuka",
            DisplayName: "YuukaTalk (100 KG)",
            HeaderTitle: "YuukaTalk",
            StaticTagText: "100 KG",
            TagLocKey: null,
            TooltipLocKey: null,
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.yuuka-100kg.png"]
        ),
        new(
            Key: "aemeath",
            BaseTheme: MomoThemeId.Aris,
            BaseThemeKey: "aris",
            DisplayName: "AemeathTalk",
            HeaderTitle: "AemeathTalk",
            StaticTagText: null,
            TagLocKey: "EggTagAemeath",
            TooltipLocKey: "EggTipAemeath",
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.aemeath.webp"]
        ),
        new(
            Key: "my-dearest-one",
            BaseTheme: MomoThemeId.Aris,
            BaseThemeKey: "aris",
            DisplayName: "AliceTalk",
            HeaderTitle: "AliceTalk",
            StaticTagText: null,
            TagLocKey: "EggTagMyDearestOne",
            TooltipLocKey: "EggTipMyDearestOne",
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.my-dearest-one.png"]
        ),
        new(
            Key: "kei-np0241",
            BaseTheme: MomoThemeId.Kei,
            BaseThemeKey: "kei",
            DisplayName: "KeiTalk (NP0241)",
            HeaderTitle: "KeiTalk",
            StaticTagText: "先生を殺して私も死にます！！",
            TagLocKey: null,
            TooltipLocKey: null,
            IconResourceNames:
            [
                "FFXIVMomoTalk.Assets.bonus.NP0241_spr_04.png",
                "FFXIVMomoTalk.Assets.bonus.NP0241_spr_11.png",
                "FFXIVMomoTalk.Assets.bonus.NP0241_spr_13.png",
                "FFXIVMomoTalk.Assets.bonus.NP0241_spr_17.png",
                "FFXIVMomoTalk.Assets.bonus.NP0241_spr_21.png",
            ]
        ),
        new(
            Key: "kei-np0269",
            BaseTheme: MomoThemeId.Kei,
            BaseThemeKey: "kei",
            DisplayName: "KeiTalk (NP0269)",
            HeaderTitle: "KeiTalk",
            StaticTagText: null,
            TagLocKey: "EggTagKeiNp0269",
            TooltipLocKey: "EggTipKeiNp0269",
            IconResourceNames:
            [
                "FFXIVMomoTalk.Assets.bonus.NP0269_spr_03.png",
                "FFXIVMomoTalk.Assets.bonus.NP0269_spr_05.png",
                "FFXIVMomoTalk.Assets.bonus.NP0269_spr_09.png",
                "FFXIVMomoTalk.Assets.bonus.NP0269_spr_11.png",
                "FFXIVMomoTalk.Assets.bonus.NP0269_spr_15.png",
                "FFXIVMomoTalk.Assets.bonus.NP0269_spr_17.png",
            ]
        ),
    ];

    public static ThemeEasterEggInfo? Find(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        var trimmed = key.Trim();
        foreach (var egg in All)
        {
            if (string.Equals(egg.Key, trimmed, StringComparison.OrdinalIgnoreCase))
                return egg;
        }

        return null;
    }

    public static string? NormalizeKey(string? key) => Find(key)?.Key;

    public static IReadOnlyList<ThemeEasterEggInfo> GetForTheme(MomoThemeId themeId)
    {
        List<ThemeEasterEggInfo>? list = null;
        foreach (var egg in All)
        {
            if (egg.BaseTheme == themeId)
                (list ??= []).Add(egg);
        }

        return list is null ? [] : list;
    }

    public static ThemeEasterEggInfo? RollForTheme(MomoThemeId themeId, double randomUnit, int pickIndex)
    {
        if (randomUnit >= TriggerChance)
            return null;

        var candidates = GetForTheme(themeId);
        if (candidates.Count == 0)
            return null;

        var idx = ((pickIndex % candidates.Count) + candidates.Count) % candidates.Count;
        return candidates[idx];
    }

    public static int NextDifferentSpriteIndex(int count, int currentIndex, Random random)
    {
        if (count <= 1)
            return 0;

        if (currentIndex < 0 || currentIndex >= count)
            return random.Next(count);

        var next = random.Next(count - 1);
        return next >= currentIndex ? next + 1 : next;
    }
}

internal readonly record struct EasterEggRenderFrame(IDalamudTextureWrap Wrap, Vector2 OffsetRatio, Vector2 SizeRatio);

internal sealed class ThemeEasterEggTextures : IDisposable
{
    private readonly Dictionary<string, ISharedImmediateTexture?> staticTextures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AnimatedWebpSequence> animatedTextures = new(StringComparer.Ordinal);
    private readonly ITextureProvider provider;
    private readonly CancellationTokenSource cts = new();
    private bool disposed;

    public ThemeEasterEggTextures(ITextureProvider provider)
    {
        this.provider = provider;
        var assembly = typeof(Plugin).Assembly;
        foreach (var egg in ThemeEasterEggs.All)
        {
            foreach (var resName in egg.IconResourceNames)
            {
                if (staticTextures.ContainsKey(resName))
                    continue;

                if (assembly.GetManifestResourceInfo(resName) is null)
                {
                    staticTextures[resName] = null;
                    continue;
                }

                staticTextures[resName] = provider.GetFromManifestResource(assembly, resName);

                if (resName.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                {
                    using var stream = assembly.GetManifestResourceStream(resName);
                    if (stream is not null)
                    {
                        using var ms = new MemoryStream();
                        stream.CopyTo(ms);
                        if (AnimatedWebpParser.TryParse(ms.ToArray(), out var parsed) && parsed is not null)
                            animatedTextures[resName] = new AnimatedWebpSequence(parsed);
                    }
                }
            }
        }
    }

    public void Preload()
    {
        foreach (var texture in staticTextures.Values)
            _ = texture?.GetWrapOrDefault();

        foreach (var (resName, seq) in animatedTextures)
            seq.EnsureStarted(provider, resName, cts.Token);
    }

    public bool TryGetFrame(
        ThemeEasterEggInfo egg,
        int spriteIndex,
        double elapsedSeconds,
        out EasterEggRenderFrame frame
    )
    {
        frame = default;
        if (egg.IconResourceNames.Count == 0)
            return false;

        var idx = Math.Clamp(spriteIndex, 0, egg.IconResourceNames.Count - 1);
        var resName = egg.IconResourceNames[idx];

        if (animatedTextures.TryGetValue(resName, out var seq))
        {
            seq.EnsureStarted(provider, resName, cts.Token);
            if (seq.TryGetFrame(elapsedSeconds, out frame))
                return true;
        }

        if (staticTextures.TryGetValue(resName, out var tex) && tex?.GetWrapOrDefault() is { } wrap)
        {
            var w = (float)wrap.Width;
            var h = (float)wrap.Height;
            if (w <= 0f || h <= 0f)
                return false;

            var maxDim = MathF.Max(w, h);
            var sizeRatio = new Vector2(w / maxDim, h / maxDim);
            var offsetRatio = (Vector2.One - sizeRatio) * 0.5f;
            frame = new EasterEggRenderFrame(wrap, offsetRatio, sizeRatio);
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        cts.Cancel();
        cts.Dispose();
        foreach (var seq in animatedTextures.Values)
            seq.Dispose();
    }

    private sealed class AnimatedWebpSequence(AnimatedWebpData data) : IDisposable
    {
        private readonly IDalamudTextureWrap?[] wraps = new IDalamudTextureWrap?[data.Frames.Count];
        private readonly object gate = new();
        private bool started;
        private bool disposed;

        public void EnsureStarted(ITextureProvider provider, string resName, CancellationToken ct)
        {
            lock (gate)
            {
                if (started || disposed)
                    return;

                started = true;
            }

            _ = LoadAllAsync(provider, resName, ct);
        }

        private async Task LoadAllAsync(ITextureProvider provider, string resName, CancellationToken ct)
        {
            for (var i = 0; i < data.Frames.Count; i++)
            {
                if (ct.IsCancellationRequested)
                    return;

                try
                {
                    var wrap = await provider
                        .CreateFromImageAsync(data.Frames[i].StandaloneWebpBytes, $"{resName}#{i}", ct)
                        .ConfigureAwait(false);
                    lock (gate)
                    {
                        if (disposed)
                        {
                            wrap.Dispose();
                            return;
                        }

                        wraps[i] = wrap;
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                    // Leave frame slot null and fall back to static texture.
                }
            }
        }

        public bool TryGetFrame(double elapsedSeconds, out EasterEggRenderFrame frame)
        {
            frame = default;
            var idx = AnimatedWebpParser.GetFrameIndexAt(data, elapsedSeconds);
            IDalamudTextureWrap? wrap;
            int selectedIdx;
            lock (gate)
            {
                if (disposed)
                    return false;

                if (wraps[idx] is { } targetWrap)
                {
                    wrap = targetWrap;
                    selectedIdx = idx;
                }
                else
                {
                    wrap = wraps[0];
                    selectedIdx = 0;
                }
            }

            if (wrap is null)
                return false;

            var meta = data.Frames[selectedIdx];
            var cw = (float)data.CanvasWidth;
            var ch = (float)data.CanvasHeight;
            var offsetRatio = new Vector2(meta.OffsetX / cw, meta.OffsetY / ch);
            var sizeRatio = new Vector2(meta.Width / cw, meta.Height / ch);
            frame = new EasterEggRenderFrame(wrap, offsetRatio, sizeRatio);
            return true;
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;

                disposed = true;
                for (var i = 0; i < wraps.Length; i++)
                {
                    wraps[i]?.Dispose();
                    wraps[i] = null;
                }
            }
        }
    }
}
