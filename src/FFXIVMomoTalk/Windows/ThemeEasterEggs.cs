using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Windows;

internal sealed record ThemeEasterEggInfo(
    string Key,
    MomoThemeId? BaseTheme,
    string? BaseThemeKey,
    string DisplayName,
    string HeaderTitle,
    string? StaticTagText,
    string? TagLocKey,
    string? TooltipLocKey,
    IReadOnlyList<string> IconResourceNames,
    MomoThemePalette? CustomPalette = null,
    bool RandomTrigger = true,
    IReadOnlyList<string>? CompanionUnlockKeys = null,
    bool StartWithFirstIcon = false,
    IReadOnlyList<string>? SecondaryIconResourceNames = null,
    bool AlwaysUnlocked = false,
    IReadOnlyList<MomoThemeId>? AdditionalBaseThemes = null
)
{
    public bool IsStandalone => BaseTheme is null;

    public IReadOnlyList<MomoThemeId> BaseThemes { get; } =
        BaseTheme is { } primary
            ? AdditionalBaseThemes is { Count: > 0 }
                ? [primary, .. AdditionalBaseThemes]
                : [primary]
            : [];

    public bool AppliesToTheme(MomoThemeId themeId) => BaseThemes.Contains(themeId);

    public bool MatchesTheme(MomoThemeId themeId) => IsStandalone || AppliesToTheme(themeId);

    public IReadOnlyList<string> CompanionUnlockKeys { get; } = CompanionUnlockKeys ?? [];

    public IReadOnlyList<string> SecondaryIconResourceNames { get; } = SecondaryIconResourceNames ?? [];

    public IEnumerable<string> AllIconResourceNames =>
        SecondaryIconResourceNames.Count == 0
            ? IconResourceNames
            : IconResourceNames.Concat(SecondaryIconResourceNames);

    public MomoThemePalette EffectivePalette => CustomPalette ?? ChatVisuals.FindTheme(BaseThemeKey).Palette;

    public string GetTagText() => StaticTagText ?? (TagLocKey is not null ? Loc.Text(TagLocKey) : string.Empty);

    public string? GetTooltipText() => TooltipLocKey is not null ? Loc.Text(TooltipLocKey) : null;
}

internal static class ThemeEasterEggs
{
    public const double MinTriggerChance = 0.0001;
    public const double TriggerChancePerSecond = 0.0001;
    public const double MaxTriggerChance = 0.01;
    public const double SpriteSwitchIntervalSeconds = 10.0;
    public const string AemeathKey = "aemeath";
    public const string AemeathSpriteSheetResourceName = "FFXIVMomoTalk.Assets.bonus.aemeath-spritesheet.webp";
    public const string AliceKey = "my-dearest-one";
    public const string AliceShakenCornerResourceName = "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-5.webp";
    public static readonly IReadOnlyList<string> AliceAwakenedTransitionResourceNames =
    [
        "FFXIVMomoTalk.Assets.bonus.back-to-reality-1.jpg",
        "FFXIVMomoTalk.Assets.bonus.back-to-reality-2.jpg",
    ];
    public static readonly IReadOnlyList<string> AliceBadEndingResourceNames =
    [
        "FFXIVMomoTalk.Assets.bonus.no-alice-here-1.jpg",
        "FFXIVMomoTalk.Assets.bonus.no-alice-here-2.jpg",
        "FFXIVMomoTalk.Assets.bonus.no-alice-here-3.jpg",
    ];
    public static readonly IReadOnlyList<string> AliceTrueEndingResourceNames =
    [
        "FFXIVMomoTalk.Assets.bonus.alice-is-here-1.jpg",
        "FFXIVMomoTalk.Assets.bonus.alice-is-here-2.jpg",
        "FFXIVMomoTalk.Assets.bonus.alice-is-here-3.jpg",
    ];
    public static readonly IReadOnlyList<string> AliceExtraResourceNames =
    [
        "FFXIVMomoTalk.Assets.bonus.back-to-reality-1.jpg",
        "FFXIVMomoTalk.Assets.bonus.back-to-reality-2.jpg",
        "FFXIVMomoTalk.Assets.bonus.no-alice-here-1.jpg",
        "FFXIVMomoTalk.Assets.bonus.no-alice-here-2.jpg",
        "FFXIVMomoTalk.Assets.bonus.no-alice-here-3.jpg",
        "FFXIVMomoTalk.Assets.bonus.alice-is-here-1.jpg",
        "FFXIVMomoTalk.Assets.bonus.alice-is-here-2.jpg",
        "FFXIVMomoTalk.Assets.bonus.alice-is-here-3.jpg",
    ];
    public const string AronaKey = "arona";
    public const string PlanaKey = "plana";
    public const string PhrenapatesKey = "phrenapates";
    public const string NamelessPriestsKey = "nameless-priests";

    public static readonly IReadOnlyList<ThemeEasterEggInfo> All =
    [
        new(
            Key: "doro",
            BaseTheme: MomoThemeId.Momoi,
            BaseThemeKey: "momoi",
            DisplayName: "DoroTalk",
            HeaderTitle: "DoroTalk",
            StaticTagText: null,
            TagLocKey: null,
            TooltipLocKey: null,
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.doro.png"],
            AdditionalBaseThemes: [MomoThemeId.Midori]
        ),
        new(
            Key: "elizabeth",
            BaseTheme: MomoThemeId.Momoi,
            BaseThemeKey: "momoi",
            DisplayName: "ElizabethTalk",
            HeaderTitle: "ElizabethTalk",
            StaticTagText: null,
            TagLocKey: null,
            TooltipLocKey: null,
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.elizabeth.jpg"],
            AdditionalBaseThemes: [MomoThemeId.Midori]
        ),
        new(
            Key: "phoebe",
            BaseTheme: MomoThemeId.Momoi,
            BaseThemeKey: "momoi",
            DisplayName: "PhoebeTalk",
            HeaderTitle: "PhoebeTalk",
            StaticTagText: "菲比啾比",
            TagLocKey: null,
            TooltipLocKey: null,
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.phoebe.png"],
            AdditionalBaseThemes: [MomoThemeId.Midori]
        ),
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
            Key: AemeathKey,
            BaseTheme: MomoThemeId.Aris,
            BaseThemeKey: "aris",
            DisplayName: "AemeathTalk",
            HeaderTitle: "AemeathTalk",
            StaticTagText: null,
            TagLocKey: "EggTagAemeath",
            TooltipLocKey: "EggTipAemeath",
            IconResourceNames: [AemeathSpriteSheetResourceName],
            StartWithFirstIcon: true,
            AlwaysUnlocked: true
        ),
        new(
            Key: AliceKey,
            BaseTheme: MomoThemeId.Aris,
            BaseThemeKey: "aris",
            DisplayName: "AliceTalk",
            HeaderTitle: "AliceTalk",
            StaticTagText: null,
            TagLocKey: "EggTagMyDearestOne",
            TooltipLocKey: "EggTipMyDearestOne",
            IconResourceNames:
            [
                "FFXIVMomoTalk.Assets.bonus.my-dearest-one.png",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-1.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-2.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-3.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-4.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-5.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-6.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-7.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-8.webp",
                "FFXIVMomoTalk.Assets.bonus.my-dearest-alice-9.webp",
            ],
            StartWithFirstIcon: true,
            AlwaysUnlocked: true,
            SecondaryIconResourceNames:
            [
                "FFXIVMomoTalk.Assets.bonus.where-is-my-alice-1.jpg",
                "FFXIVMomoTalk.Assets.bonus.where-is-my-alice-2.jpg",
                "FFXIVMomoTalk.Assets.bonus.where-is-my-alice-3.jpg",
                "FFXIVMomoTalk.Assets.bonus.where-is-my-alice-4.jpg",
                "FFXIVMomoTalk.Assets.bonus.where-is-my-alice-5.jpg",
            ]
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
        new(
            Key: AronaKey,
            BaseTheme: null,
            BaseThemeKey: null,
            DisplayName: "AronaTalk",
            HeaderTitle: "AronaTalk",
            StaticTagText: null,
            TagLocKey: "EggTagArona",
            TooltipLocKey: "EggTipArona",
            IconResourceNames:
            [
                "FFXIVMomoTalk.Assets.bonus.arona_spr_00.png",
                "FFXIVMomoTalk.Assets.bonus.arona_spr_02.png",
                "FFXIVMomoTalk.Assets.bonus.arona_spr_04.png",
                "FFXIVMomoTalk.Assets.bonus.arona_spr_08.png",
                "FFXIVMomoTalk.Assets.bonus.arona_spr_12.png",
                "FFXIVMomoTalk.Assets.bonus.arona_spr_13.png",
                "FFXIVMomoTalk.Assets.bonus.arona_spr_21.png",
            ],
            CustomPalette: ChatVisuals.AronaPalette,
            RandomTrigger: true
        ),
        new(
            Key: PlanaKey,
            BaseTheme: null,
            BaseThemeKey: null,
            DisplayName: "PlanaTalk",
            HeaderTitle: "PlanaTalk",
            StaticTagText: null,
            TagLocKey: "EggTagPlana",
            TooltipLocKey: "EggTipPlana",
            IconResourceNames:
            [
                "FFXIVMomoTalk.Assets.bonus.NP0035_spr_01.png",
                "FFXIVMomoTalk.Assets.bonus.NP0035_spr_09.png",
                "FFXIVMomoTalk.Assets.bonus.NP0035_spr_13.png",
                "FFXIVMomoTalk.Assets.bonus.NP0035_spr_14.png",
                "FFXIVMomoTalk.Assets.bonus.NP0035_spr_16.png",
                "FFXIVMomoTalk.Assets.bonus.NP0035_spr_18.png",
                "FFXIVMomoTalk.Assets.bonus.NP0035_spr_20.png",
            ],
            CustomPalette: ChatVisuals.ChromaPalette,
            RandomTrigger: true
        ),
        new(
            Key: PhrenapatesKey,
            BaseTheme: null,
            BaseThemeKey: null,
            DisplayName: "ΦΡΕΝΑΠΑΤΗΣTalk",
            HeaderTitle: "ΦΡΕΝΑΠΑΤΗΣTalk",
            StaticTagText: null,
            TagLocKey: null,
            TooltipLocKey: null,
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.phrenapates.png"],
            CustomPalette: ChatVisuals.ChromaPalette,
            RandomTrigger: false,
            CompanionUnlockKeys: [NamelessPriestsKey]
        ),
        new(
            Key: NamelessPriestsKey,
            BaseTheme: null,
            BaseThemeKey: null,
            DisplayName: "NamelessPriestsTalk",
            HeaderTitle: "NamelessPriestsTalk",
            StaticTagText: null,
            TagLocKey: "EggTagNamelessPriests",
            TooltipLocKey: "EggTipNamelessPriests",
            IconResourceNames: ["FFXIVMomoTalk.Assets.bonus.nameless-priests.png"],
            CustomPalette: ChatVisuals.NamelessPriestsPalette,
            RandomTrigger: false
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
            if (egg.AppliesToTheme(themeId))
                (list ??= []).Add(egg);
        }

        return list is null ? [] : list;
    }

    public static IReadOnlyList<ThemeEasterEggInfo> GetStandalone()
    {
        List<ThemeEasterEggInfo>? list = null;
        foreach (var egg in All)
        {
            if (egg.IsStandalone)
                (list ??= []).Add(egg);
        }

        return list is null ? [] : list;
    }

    public static IReadOnlyList<ThemeEasterEggInfo> GetRandomStandalone()
    {
        List<ThemeEasterEggInfo>? list = null;
        foreach (var egg in All)
        {
            if (egg.IsStandalone && egg.RandomTrigger)
                (list ??= []).Add(egg);
        }

        return list is null ? [] : list;
    }

    public static double GetTriggerChance(double? secondsSinceLastOpen)
    {
        if (secondsSinceLastOpen is not { } elapsed)
            return MaxTriggerChance;

        return Math.Clamp(
            MinTriggerChance + Math.Max(0.0, elapsed) * TriggerChancePerSecond,
            MinTriggerChance,
            MaxTriggerChance
        );
    }

    public static IReadOnlyList<ThemeEasterEggInfo> GetRandomForTheme(MomoThemeId themeId)
    {
        List<ThemeEasterEggInfo>? list = null;
        foreach (var egg in All)
        {
            if (egg.AppliesToTheme(themeId) && egg.RandomTrigger && !egg.AlwaysUnlocked)
                (list ??= []).Add(egg);
        }

        return list is null ? [] : list;
    }

    public static ThemeEasterEggInfo? RollForTheme(
        MomoThemeId themeId,
        double randomUnit,
        int pickIndex,
        double triggerChance = MaxTriggerChance
    )
    {
        if (randomUnit < 0.0 || randomUnit >= triggerChance)
            return null;

        var candidates = GetRandomForTheme(themeId);
        if (candidates.Count == 0)
            return null;

        var idx = ((pickIndex % candidates.Count) + candidates.Count) % candidates.Count;
        return candidates[idx];
    }

    public static ThemeEasterEggInfo? RollOnOpen(
        MomoThemeId themeId,
        double randomUnit,
        int pickIndex,
        double triggerChance = MaxTriggerChance
    )
    {
        if (randomUnit < 0.0 || triggerChance <= 0.0)
            return null;

        var slot = 0;
        var themeCandidates = GetRandomForTheme(themeId);
        if (themeCandidates.Count > 0)
        {
            slot++;
            if (randomUnit < slot * triggerChance)
            {
                var idx = ((pickIndex % themeCandidates.Count) + themeCandidates.Count) % themeCandidates.Count;
                return themeCandidates[idx];
            }
        }

        foreach (var egg in GetRandomStandalone())
        {
            slot++;
            if (randomUnit < slot * triggerChance)
                return egg;
        }

        return null;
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

internal readonly record struct EasterEggRenderFrame(
    IDalamudTextureWrap Wrap,
    Vector2 OffsetRatio,
    Vector2 SizeRatio,
    Vector2? Uv0 = null,
    Vector2? Uv1 = null
);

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
            foreach (var resName in egg.AllIconResourceNames)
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

        foreach (var resName in ThemeEasterEggs.AliceExtraResourceNames)
        {
            if (staticTextures.ContainsKey(resName))
                continue;

            staticTextures[resName] = assembly.GetManifestResourceInfo(resName) is not null
                ? provider.GetFromManifestResource(assembly, resName)
                : null;
        }
    }

    public void Preload()
    {
        foreach (var texture in staticTextures.Values)
            _ = texture?.GetWrapOrDefault();

        foreach (var (resName, seq) in animatedTextures)
            seq.EnsureStarted(provider, resName, cts.Token);
    }

    public void Preload(ThemeEasterEggInfo egg)
    {
        foreach (var resName in egg.AllIconResourceNames)
        {
            if (staticTextures.TryGetValue(resName, out var texture))
                _ = texture?.GetWrapOrDefault();

            if (animatedTextures.TryGetValue(resName, out var seq))
                seq.EnsureStarted(provider, resName, cts.Token);
        }

        if (egg.Key == ThemeEasterEggs.AliceKey)
        {
            foreach (var resName in ThemeEasterEggs.AliceExtraResourceNames)
            {
                if (staticTextures.TryGetValue(resName, out var extraTex))
                    _ = extraTex?.GetWrapOrDefault();
            }
        }
    }

    public bool TryGetFrame(
        ThemeEasterEggInfo egg,
        int spriteIndex,
        double elapsedSeconds,
        out EasterEggRenderFrame frame
    )
    {
        if (egg.Key == ThemeEasterEggs.AemeathKey)
        {
            var idx = Math.Clamp(spriteIndex, 0, AemeathIdleTheme.NonFlightRows.Count - 1);
            return TryGetAemeathClipFrame(AemeathIdleTheme.NonFlightRows[idx], elapsedSeconds, out frame);
        }

        return TryGetFrame(egg.IconResourceNames, spriteIndex, elapsedSeconds, out frame);
    }

    public bool TryGetFrame(
        IReadOnlyList<string> resourceNames,
        int spriteIndex,
        double elapsedSeconds,
        out EasterEggRenderFrame frame
    )
    {
        frame = default;
        if (resourceNames.Count == 0)
            return false;

        var idx = Math.Clamp(spriteIndex, 0, resourceNames.Count - 1);
        return TryGetFrame(resourceNames[idx], elapsedSeconds, out frame);
    }

    public bool TryGetAemeathClipFrame(int row, double elapsedSeconds, out EasterEggRenderFrame frame)
    {
        frame = default;
        if (!TryGetStaticTexture(ThemeEasterEggs.AemeathSpriteSheetResourceName, out var wrap) || wrap is null)
            return false;

        var clip = AemeathIdleTheme.GetClip(row);
        var frameIdx = AemeathIdleTheme.GetFrameIndex(clip, elapsedSeconds);
        var (uv0, uv1, offsetRatio, sizeRatio) = AemeathIdleTheme.GetTightFrameUv(
            clip.Row,
            frameIdx,
            flipHorizontal: false,
            wrap.Width,
            wrap.Height
        );
        frame = new EasterEggRenderFrame(wrap, offsetRatio, sizeRatio, uv0, uv1);
        return true;
    }

    public bool TryGetStaticTexture(string resName, out IDalamudTextureWrap? wrap)
    {
        wrap = null;
        if (staticTextures.TryGetValue(resName, out var tex) && tex?.GetWrapOrDefault() is { } resolved)
        {
            if (resolved.Width > 0 && resolved.Height > 0)
            {
                wrap = resolved;
                return true;
            }
        }

        return false;
    }

    public bool TryGetFrame(string resName, double elapsedSeconds, out EasterEggRenderFrame frame)
    {
        frame = default;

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
