using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Windows;

internal sealed class ThemeMascotRenderer
{
    private readonly Dictionary<MomoThemeId, (ISharedImmediateTexture? Off, ISharedImmediateTexture? On)> pngTextures =
        new();

    public ThemeMascotRenderer(ITextureProvider textures)
    {
        var assembly = typeof(Plugin).Assembly;
        foreach (var theme in ChatVisuals.Themes)
        {
            var off = assembly.GetManifestResourceInfo(theme.OffMascotResourceName) is not null
                ? textures.GetFromManifestResource(assembly, theme.OffMascotResourceName)
                : null;
            var on = assembly.GetManifestResourceInfo(theme.OnMascotResourceName) is not null
                ? textures.GetFromManifestResource(assembly, theme.OnMascotResourceName)
                : null;
            pngTextures[theme.Id] = (off, on);
        }
    }

    public void Preload()
    {
        foreach (var (off, on) in pngTextures.Values)
        {
            _ = off?.GetWrapOrDefault();
            _ = on?.GetWrapOrDefault();
        }
    }

    public static float EvaluatePopScale(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        if (t <= 0f)
            return 0f;

        var inv = 1f - t;
        return 1f - MathF.Pow(inv, 3f) * MathF.Cos(t * MathF.PI * 1.6f) * 0.72f;
    }

    public static float SmoothStep(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void DrawButtonSprite(
        ImDrawListPtr draw,
        MomoThemeInfo theme,
        Vector2 center,
        float baseSize,
        float selectBlend,
        float popProgress,
        bool hovered,
        float parentAlpha
    )
    {
        if (parentAlpha <= 0.001f)
            return;

        var easedSelect = SmoothStep(selectBlend);
        var popT = Math.Clamp(popProgress, 0f, 1f);
        var popWave = MathF.Sin(popT * MathF.PI);
        var popScale = popT < 1f ? 1f + popWave * 0.14f * easedSelect : 1f;
        var hoverScale = hovered && easedSelect < 0.5f ? 1.05f : 1f;
        var activeScale = (1f + 0.06f * easedSelect) * popScale * hoverScale;
        var hopOffsetY = -baseSize * 0.08f * popWave * easedSelect;
        var drawCenter = center + new Vector2(0f, hopOffsetY);
        var spriteSize = baseSize * activeScale;

        IDalamudTextureWrap? offWrap = null;
        IDalamudTextureWrap? onWrap = null;
        if (pngTextures.TryGetValue(theme.Id, out var pair))
        {
            offWrap = pair.Off?.GetWrapOrDefault();
            onWrap = pair.On?.GetWrapOrDefault();
        }

        if (offWrap is not null || onWrap is not null)
        {
            var offAlpha = (1f - easedSelect) * parentAlpha;
            var onAlpha = easedSelect * parentAlpha;

            if (offWrap is not null && (offAlpha > 0.001f || onWrap is null))
            {
                var a = onWrap is null ? parentAlpha : offAlpha;
                var offSize = spriteSize * (1f - 0.04f * easedSelect);
                DrawCenteredTexture(draw, offWrap, drawCenter, offSize, a);
            }

            if (onWrap is not null && onAlpha > 0.001f)
                DrawCenteredTexture(draw, onWrap, drawCenter, spriteSize, onAlpha);

            return;
        }

        DrawVectorFallback(draw, theme.Id, drawCenter, spriteSize, parentAlpha);
    }

    private static void DrawCenteredTexture(
        ImDrawListPtr draw,
        IDalamudTextureWrap wrap,
        Vector2 center,
        float maxSize,
        float alpha
    )
    {
        var w = (float)wrap.Width;
        var h = (float)wrap.Height;
        if (w <= 0f || h <= 0f)
            return;

        var ratio = MathF.Min(maxSize / w, maxSize / h);
        var half = new Vector2(w * ratio * 0.5f, h * ratio * 0.5f);
        var tint = ChatVisuals.Color(new Vector4(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f)));
        draw.AddImage(wrap.Handle, center - half, center + half, Vector2.Zero, Vector2.One, tint);
    }

    private static void DrawVectorFallback(ImDrawListPtr draw, MomoThemeId id, Vector2 center, float size, float alpha)
    {
        var r = size * 0.30f;
        var headCenter = center + new Vector2(0f, size * 0.07f);
        var outlineCol = Col(0x524247, alpha);
        var skinCol = Col(0xFFE9DD, alpha);
        var whiteCol = Col(0xFFFFFF, alpha);
        var stroke = MathF.Max(1f, size * 0.038f);

        var (hairCol, eyeCol, haloCol) = id switch
        {
            MomoThemeId.Momoi => (Col(0xF6D696, alpha), Col(0xEF6788, alpha), Col(0xFC7C99, alpha)),
            MomoThemeId.Midori => (Col(0xF6D696, alpha), Col(0x3DB67A, alpha), Col(0x45B97E, alpha)),
            MomoThemeId.Yuzu => (Col(0xA44552, alpha), Col(0xC95C46, alpha), Col(0xF28C52, alpha)),
            MomoThemeId.Aris => (Col(0x27385C, alpha), Col(0x49AAEE, alpha), Col(0x58B8FF, alpha)),
            MomoThemeId.Kei => (Col(0xE6ECF4, alpha), Col(0xD82B48, alpha), Col(0xD82B48, alpha)),
            MomoThemeId.Yuuka => (Col(0x3B4173, alpha), Col(0x6D66E0, alpha), Col(0x7A73E6, alpha)),
            _ => (Col(0xF6D696, alpha), Col(0xEF6788, alpha), Col(0xFC7C99, alpha)),
        };

        draw.AddCircleFilled(headCenter + new Vector2(0f, -r * 0.08f), r * 1.04f, hairCol, 24);
        draw.AddCircleFilled(headCenter + new Vector2(0f, r * 0.06f), r * 0.86f, skinCol, 24);
        draw.AddCircle(headCenter + new Vector2(0f, r * 0.06f), r * 0.86f, outlineCol, 24, stroke * 0.75f);

        var eyeY = headCenter.Y + r * 0.14f;
        var eyeDx = r * 0.34f;
        var eyeR = r * 0.18f;
        draw.AddCircleFilled(new Vector2(headCenter.X - eyeDx, eyeY), eyeR, eyeCol, 14);
        draw.AddCircleFilled(new Vector2(headCenter.X + eyeDx, eyeY), eyeR, eyeCol, 14);
        draw.AddCircleFilled(
            new Vector2(headCenter.X - eyeDx - eyeR * 0.25f, eyeY - eyeR * 0.32f),
            eyeR * 0.36f,
            whiteCol,
            10
        );
        draw.AddCircleFilled(
            new Vector2(headCenter.X + eyeDx - eyeR * 0.25f, eyeY - eyeR * 0.32f),
            eyeR * 0.36f,
            whiteCol,
            10
        );
        draw.AddCircle(
            headCenter + new Vector2(0f, -r * 1.32f),
            r * 0.28f,
            haloCol,
            18,
            MathF.Max(1.2f, stroke * 0.9f)
        );
    }

    private static uint Col(uint rgb, float alpha) => ChatVisuals.Color(ChatVisuals.Hex(rgb, alpha));
}
