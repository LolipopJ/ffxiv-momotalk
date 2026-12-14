using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal enum EasterEggHeaderEffectKind
{
    None,
    AronaHalo,
    AronaRainbowHalo,
    PlanaScanline,
    KeiNp0241Jitter,
    KeiNp0269Shake,
    KeiNp0269Tickle,
    YuukaHeavyDrop,
    YuzusoftSparkle,
    DoroBounce,
    PhoebeHalo,
    PhrenapatesChroma,
}

internal struct EasterEggHeaderEffectState
{
    public EasterEggHeaderEffectKind Kind;
    public float Elapsed;
    public float Duration;
    public bool DoroFlipped;
    public float TagDecodeElapsed;
}

internal readonly record struct EasterEggIconVisualTransform(
    Vector2 Offset,
    float ScaleMultiplier,
    bool FlipHorizontal
);

internal static class ThemeEasterEggEffects
{
    private const string DecodeAlphabet = "░▒▓█◇◈◆※†‡§≡≠∞";
    private const float DecodeDuration = 0.22f;
    private const float PlanaLeadInDuration = 0.36f;
    private const float PlanaCharInterval = 0.045f;
    private const float PlanaMinTypeDuration = 0.25f;
    private const float PlanaMaxTypeDuration = 0.75f;
    private const float PlanaSettleHoldDuration = 0.10f;
    private const float MaxTagAnimationDuration = 2.0f;

    public static void Reset(ref EasterEggHeaderEffectState state) => state = default;

    public static void Update(ref EasterEggHeaderEffectState state, float dt)
    {
        var clampedDt = Math.Clamp(dt, 0f, 0.05f);
        if (state.Kind != EasterEggHeaderEffectKind.None)
        {
            state.Elapsed += clampedDt;
            if (state.Elapsed >= state.Duration)
            {
                state.Kind = EasterEggHeaderEffectKind.None;
                state.Elapsed = 0f;
                state.Duration = 0f;
            }
        }

        if (state.TagDecodeElapsed < MaxTagAnimationDuration)
            state.TagDecodeElapsed += clampedDt;
    }

    public static void TriggerTagAppear(ref EasterEggHeaderEffectState state, string? eggKey)
    {
        state.TagDecodeElapsed = 0f;
        if (eggKey == ThemeEasterEggs.PlanaKey && state.Kind == EasterEggHeaderEffectKind.None)
        {
            state.Kind = EasterEggHeaderEffectKind.PlanaScanline;
            state.Elapsed = 0f;
            state.Duration = 0.48f;
        }
    }

    public static void TriggerIconClick(
        ref EasterEggHeaderEffectState state,
        string? eggKey,
        bool isRainbow = false,
        bool isTickle = false
    )
    {
        state.TagDecodeElapsed = 0f;
        switch (eggKey)
        {
            case ThemeEasterEggs.AronaKey:
                state.Kind = isRainbow
                    ? EasterEggHeaderEffectKind.AronaRainbowHalo
                    : EasterEggHeaderEffectKind.AronaHalo;
                state.Duration = 0.40f;
                break;
            case ThemeEasterEggs.PlanaKey:
                state.Kind = EasterEggHeaderEffectKind.PlanaScanline;
                state.Duration = 0.48f;
                break;
            case ThemeEasterEggs.KeiNp0241Key:
                state.Kind = EasterEggHeaderEffectKind.KeiNp0241Jitter;
                state.Duration = 0.28f;
                break;
            case ThemeEasterEggs.KeiNp0269Key:
                state.Kind = isTickle
                    ? EasterEggHeaderEffectKind.KeiNp0269Tickle
                    : EasterEggHeaderEffectKind.KeiNp0269Shake;
                state.Duration = isTickle ? 0.45f : 0.22f;
                break;
            case ThemeEasterEggs.YuukaKey:
                state.Kind = EasterEggHeaderEffectKind.YuukaHeavyDrop;
                state.Duration = 0.35f;
                break;
            case ThemeEasterEggs.YuzuSoftKey:
                state.Kind = EasterEggHeaderEffectKind.YuzusoftSparkle;
                state.Duration = 0.50f;
                break;
            case ThemeEasterEggs.DoroKey:
                state.DoroFlipped = !state.DoroFlipped;
                state.Kind = EasterEggHeaderEffectKind.DoroBounce;
                state.Duration = 0.30f;
                break;
            case ThemeEasterEggs.PhoebeKey:
                state.Kind = EasterEggHeaderEffectKind.PhoebeHalo;
                state.Duration = 0.45f;
                break;
            case ThemeEasterEggs.PhrenapatesKey:
                state.Kind = EasterEggHeaderEffectKind.PhrenapatesChroma;
                state.Duration = 0.45f;
                break;
            default:
                state.Kind = EasterEggHeaderEffectKind.None;
                state.Duration = 0f;
                break;
        }

        state.Elapsed = 0f;
    }

    public static EasterEggIconVisualTransform EvaluateIconTransform(
        in EasterEggHeaderEffectState state,
        string? eggKey,
        float scale
    )
    {
        var flip = eggKey == ThemeEasterEggs.DoroKey && state.DoroFlipped;
        if (state.Kind == EasterEggHeaderEffectKind.None || state.Duration <= 0.0001f)
            return new EasterEggIconVisualTransform(Vector2.Zero, 1f, flip);

        var t = Math.Clamp(state.Elapsed / state.Duration, 0f, 1f);
        var decay = 1f - t;

        return state.Kind switch
        {
            EasterEggHeaderEffectKind.PlanaScanline => new EasterEggIconVisualTransform(
                Vector2.Zero,
                1f - (1f - EaseOutCubic(Math.Clamp(t / 0.38f, 0f, 1f))) * 0.045f,
                flip
            ),
            EasterEggHeaderEffectKind.KeiNp0241Jitter => new EasterEggIconVisualTransform(
                new Vector2(MathF.Sin(state.Elapsed * 70f) * 2.2f * scale * decay, 0f),
                1f,
                flip
            ),
            EasterEggHeaderEffectKind.KeiNp0269Shake => new EasterEggIconVisualTransform(
                new Vector2(MathF.Sin(state.Elapsed * 42f) * 1.6f * scale * decay, 0f),
                1f + MathF.Sin(t * MathF.PI) * 0.05f,
                flip
            ),
            EasterEggHeaderEffectKind.KeiNp0269Tickle => new EasterEggIconVisualTransform(
                new Vector2(
                    MathF.Sin(state.Elapsed * 95f) * 2.8f * scale * decay,
                    MathF.Cos(state.Elapsed * 118f) * 1.4f * scale * decay
                ),
                1f + MathF.Sin(t * MathF.PI) * 0.08f,
                flip
            ),
            EasterEggHeaderEffectKind.YuukaHeavyDrop => new EasterEggIconVisualTransform(
                new Vector2(0f, EvaluateYuukaDropY(t) * scale),
                1f - MathF.Sin(Math.Clamp(t / 0.35f, 0f, 1f) * MathF.PI) * 0.06f,
                flip
            ),
            EasterEggHeaderEffectKind.YuzusoftSparkle => new EasterEggIconVisualTransform(
                new Vector2(0f, -MathF.Sin(Math.Clamp(t / 0.65f, 0f, 1f) * MathF.PI) * 3.5f * scale),
                1f + MathF.Sin(Math.Clamp(t / 0.65f, 0f, 1f) * MathF.PI) * 0.08f,
                flip
            ),
            EasterEggHeaderEffectKind.DoroBounce => new EasterEggIconVisualTransform(
                new Vector2(0f, -MathF.Sin(t * MathF.PI) * 3.2f * scale),
                1f + MathF.Sin(t * MathF.PI) * 0.07f,
                flip
            ),
            _ => new EasterEggIconVisualTransform(Vector2.Zero, 1f, flip),
        };
    }

    public static void DrawIconPreEffect(
        ImDrawListPtr draw,
        in EasterEggHeaderEffectState state,
        Vector2 logoPos,
        float logoSize,
        float scale
    )
    {
        if (state.Kind == EasterEggHeaderEffectKind.None || state.Duration <= 0.0001f)
            return;

        var t = Math.Clamp(state.Elapsed / state.Duration, 0f, 1f);
        var center = logoPos + new Vector2(logoSize * 0.5f);

        if (state.Kind == EasterEggHeaderEffectKind.YuukaHeavyDrop)
        {
            var ringT = Math.Clamp((t - 0.12f) / 0.88f, 0f, 1f);
            if (ringT > 0f)
            {
                var ringAlpha = (1f - ringT) * 0.45f;
                var rx = logoSize * (0.45f + ringT * 0.36f);
                var ry = MathF.Max(2f * scale, 4f * scale * (1f - ringT * 0.4f));
                var bottom = new Vector2(center.X, logoPos.Y + logoSize + 1f * scale);
                const int segments = 20;
                var step = MathF.Tau / segments;
                var col = ChatVisuals.Color(ChatVisuals.Hex(0xFFFFFF, ringAlpha));
                var thickness = MathF.Max(1f, 1.4f * scale);
                for (var i = 0; i < segments; i++)
                {
                    var a0 = i * step;
                    var a1 = (i + 1) * step;
                    draw.AddLine(
                        bottom + new Vector2(MathF.Cos(a0) * rx, MathF.Sin(a0) * ry),
                        bottom + new Vector2(MathF.Cos(a1) * rx, MathF.Sin(a1) * ry),
                        col,
                        thickness
                    );
                }
            }
        }
        else if (state.Kind == EasterEggHeaderEffectKind.PlanaScanline)
        {
            var rise = MathF.Sin(MathF.Min(1f, t * 2.5f) * MathF.PI * 0.5f);
            var washAlpha = 0.18f * (1f - t) * rise;
            draw.AddCircleFilled(center, logoSize * 0.56f, ChatVisuals.Color(ChatVisuals.Hex(0xD9CFE9, washAlpha)), 24);
        }
        else if (state.Kind == EasterEggHeaderEffectKind.PhoebeHalo)
        {
            var haloAlpha = (1f - t) * 0.72f;
            var radius = logoSize * (0.48f + t * 0.34f);
            draw.AddCircle(
                center,
                radius,
                ChatVisuals.Color(ChatVisuals.Hex(0xFFE07D, haloAlpha)),
                24,
                MathF.Max(1.2f, 2.0f * scale * (1f - t * 0.5f))
            );
            draw.AddCircleFilled(
                center,
                logoSize * 0.54f,
                ChatVisuals.Color(ChatVisuals.Hex(0xFFF3B8, (1f - t) * 0.24f)),
                24
            );
        }
    }

    public static void DrawPhrenapatesChromaOverlay(
        ImDrawListPtr draw,
        in EasterEggHeaderEffectState state,
        EasterEggRenderFrame frame,
        Vector2 logoPos,
        float logoSize,
        float landingScale,
        float scale
    )
    {
        if (state.Kind != EasterEggHeaderEffectKind.PhrenapatesChroma || state.Duration <= 0.0001f)
            return;

        var t = Math.Clamp(state.Elapsed / state.Duration, 0f, 1f);
        var decay = 1f - t;
        var shift = (2.8f * decay + MathF.Sin(state.Elapsed * 48f) * 0.9f * decay) * scale;
        var alpha = 0.44f * decay;
        if (alpha <= 0.005f)
            return;

        DrawFrame(
            draw,
            frame,
            logoPos,
            logoSize,
            landingScale,
            new Vector2(-shift, 0f),
            new Vector4(0.55f, 0.38f, 1f, alpha)
        );
        DrawFrame(
            draw,
            frame,
            logoPos,
            logoSize,
            landingScale,
            new Vector2(shift, 0f),
            new Vector4(1f, 0.22f, 0.42f, alpha)
        );
    }

    public static void DrawIconPostEffect(
        ImDrawListPtr draw,
        in EasterEggHeaderEffectState state,
        Vector2 logoPos,
        float logoSize,
        float scale
    )
    {
        if (state.Kind == EasterEggHeaderEffectKind.None || state.Duration <= 0.0001f)
            return;

        var t = Math.Clamp(state.Elapsed / state.Duration, 0f, 1f);
        var center = logoPos + new Vector2(logoSize * 0.5f);

        switch (state.Kind)
        {
            case EasterEggHeaderEffectKind.AronaHalo:
                draw.AddCircle(
                    center,
                    logoSize * (0.50f + t * 0.18f),
                    ChatVisuals.Color(ChatVisuals.Hex(0x70C8FF, (1f - t) * 0.85f)),
                    24,
                    MathF.Max(1.2f, 2.0f * scale)
                );
                break;

            case EasterEggHeaderEffectKind.AronaRainbowHalo:
            {
                const int segments = 16;
                var radius = logoSize * (0.50f + t * 0.22f);
                var thickness = MathF.Max(1.4f, 2.4f * scale);
                var step = MathF.Tau / segments;
                for (var i = 0; i < segments; i++)
                {
                    var a0 = i * step + t * MathF.Tau;
                    var a1 = (i + 1) * step + t * MathF.Tau;
                    var hue = ((float)i / segments + t) % 1f;
                    var rgb = HsvToRgb(hue, 0.72f, 1f);
                    var col = ChatVisuals.Color(new Vector4(rgb.X, rgb.Y, rgb.Z, (1f - t) * 0.90f));
                    draw.AddLine(
                        center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius,
                        center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius,
                        col,
                        thickness
                    );
                }
                break;
            }

            case EasterEggHeaderEffectKind.PlanaScanline:
                DrawPlanaOpticalHud(draw, logoPos, logoSize, t, scale);
                break;

            case EasterEggHeaderEffectKind.KeiNp0241Jitter:
                draw.AddRect(
                    logoPos - new Vector2(1.5f * scale),
                    logoPos + new Vector2(logoSize + 1.5f * scale),
                    ChatVisuals.Color(ChatVisuals.Hex(0xC92A42, (1f - t) * 0.78f)),
                    5f * scale,
                    ImDrawFlags.None,
                    MathF.Max(1.1f, 1.6f * scale)
                );
                break;

            case EasterEggHeaderEffectKind.YuzusoftSparkle:
                DrawYuzuSparkles(draw, center, logoSize, t, scale);
                break;
        }
    }

    public static string FormatHeaderTagText(
        in EasterEggHeaderEffectState state,
        string? eggKey,
        string rawTag,
        double time
    )
    {
        if (string.IsNullOrEmpty(rawTag))
            return rawTag;

        if (eggKey == ThemeEasterEggs.NamelessPriestsKey && state.TagDecodeElapsed < DecodeDuration)
        {
            var progress = Math.Clamp(state.TagDecodeElapsed / DecodeDuration, 0f, 1f);
            var revealed = (int)MathF.Floor(progress * rawTag.Length);
            var bucket = (int)MathF.Floor((float)time * 28f);
            return string.Create(rawTag.Length, (rawTag, revealed, bucket), static (span, arg) =>
            {
                for (var i = 0; i < arg.rawTag.Length; i++)
                {
                    var ch = arg.rawTag[i];
                    if (i < arg.revealed || char.IsWhiteSpace(ch))
                    {
                        span[i] = ch;
                    }
                    else
                    {
                        var idx = (i * 17 + arg.bucket) % DecodeAlphabet.Length;
                        span[i] = DecodeAlphabet[Math.Abs(idx)];
                    }
                }
            });
        }

        if (eggKey == ThemeEasterEggs.PlanaKey)
        {
            var typeDuration = Math.Clamp(
                rawTag.Length * PlanaCharInterval,
                PlanaMinTypeDuration,
                PlanaMaxTypeDuration
            );
            if (state.TagDecodeElapsed < PlanaLeadInDuration)
                return "_";

            if (state.TagDecodeElapsed < PlanaLeadInDuration + typeDuration)
            {
                var progress = (state.TagDecodeElapsed - PlanaLeadInDuration) / typeDuration;
                var typed = Math.Clamp(1 + (int)MathF.Floor(progress * rawTag.Length), 1, rawTag.Length);
                return string.Concat(rawTag.AsSpan(0, typed), "_");
            }

            if (state.TagDecodeElapsed < PlanaLeadInDuration + typeDuration + PlanaSettleHoldDuration)
                return string.Concat(rawTag, "_");

            return rawTag;
        }

        return rawTag;
    }

    public static bool TryDrawCustomHeaderTag(
        ImDrawListPtr draw,
        in EasterEggHeaderEffectState state,
        string? eggKey,
        Vector2 rectMin,
        Vector2 rectMax,
        Vector2 textPos,
        float fontSize,
        string display,
        float alpha,
        float scale
    )
    {
        if (eggKey == ThemeEasterEggs.PlanaKey && state.TagDecodeElapsed < PlanaLeadInDuration)
        {
            draw.AddRectFilled(
                rectMin,
                rectMax,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
                4.5f * scale
            );
            var cursorOn =
                state.TagDecodeElapsed < 0.10f || (state.TagDecodeElapsed >= 0.18f && state.TagDecodeElapsed < 0.28f);
            if (cursorOn)
            {
                ChatVisuals.AddBoldText(
                    draw,
                    textPos,
                    fontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.HeaderPink, alpha)),
                    display,
                    scale
                );
            }

            return true;
        }

        if (eggKey != ThemeEasterEggs.ElizabethKey)
            return false;

        var rounding = 4f * scale;
        draw.AddRectFilled(
            rectMin,
            rectMax,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
            rounding
        );
        draw.AddRect(
            rectMin,
            rectMax,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Hex(0x2F2722), alpha)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1f, 1.4f * scale)
        );

        var handleW = MathF.Max(4f * scale, MathF.Min(6f * scale, (rectMax.X - rectMin.X) * 0.18f));
        var handleH = 4.2f * scale;
        var handleCenterX = (rectMin.X + rectMax.X) * 0.5f;
        var handleMin = new Vector2(handleCenterX - handleW * 0.5f, rectMax.Y);
        var handleMax = new Vector2(handleCenterX + handleW * 0.5f, rectMax.Y + handleH);
        draw.AddRectFilled(
            handleMin,
            handleMax,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Hex(0xA67B51), alpha)),
            1.2f * scale
        );
        draw.AddRect(
            handleMin,
            handleMax,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Hex(0x5A3F28), alpha)),
            1.2f * scale,
            ImDrawFlags.None,
            MathF.Max(0.8f, 1.0f * scale)
        );

        ChatVisuals.AddBoldText(
            draw,
            textPos,
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            display,
            scale
        );
        return true;
    }

    public static void DrawFrame(
        ImDrawListPtr draw,
        EasterEggRenderFrame frame,
        Vector2 boxMin,
        float boxSize,
        float scaleFactor,
        Vector2 offset,
        Vector4 tint,
        bool flipHorizontal = false
    )
    {
        if (tint.W <= 0.001f)
            return;

        var center = boxMin + new Vector2(boxSize * 0.5f) + offset;
        var scaledBox = boxSize * scaleFactor;
        var scaledOrigin = center - new Vector2(scaledBox * 0.5f);
        var imgMin = scaledOrigin + frame.OffsetRatio * scaledBox;
        var imgMax = imgMin + frame.SizeRatio * scaledBox;
        var halfTexel = new Vector2(0.5f / MathF.Max(1f, frame.Wrap.Width), 0.5f / MathF.Max(1f, frame.Wrap.Height));
        var uv0 = frame.Uv0 ?? halfTexel;
        var uv1 = frame.Uv1 ?? (Vector2.One - halfTexel);
        if (flipHorizontal)
            (uv0.X, uv1.X) = (uv1.X, uv0.X);

        draw.AddImage(frame.Wrap.Handle, imgMin, imgMax, uv0, uv1, ChatVisuals.Color(tint));
    }

    private static float EaseOutCubic(float t)
    {
        var inv = 1f - Math.Clamp(t, 0f, 1f);
        return 1f - inv * inv * inv;
    }

    private static void DrawPlanaOpticalHud(ImDrawListPtr draw, Vector2 logoPos, float logoSize, float t, float scale)
    {
        // 1. Hair-thin silver-lavender feathered optical scan veil clipped inside the icon square.
        if (t >= 0.08f && t <= 0.68f)
        {
            var sweepT = (t - 0.08f) / 0.60f;
            var easedSweep = ThemeMascotRenderer.SmoothStep(sweepT);
            var sweepFade = MathF.Sin(sweepT * MathF.PI);
            var lineY = logoPos.Y + logoSize * easedSweep;
            var trailHeight = 5.0f * scale;

            draw.PushClipRect(logoPos, logoPos + new Vector2(logoSize), true);
            ReadOnlySpan<float> bandAlphas = [0.16f, 0.08f, 0.03f];
            ReadOnlySpan<uint> bandColors = [0xD9CFE9u, 0xA892CEu, 0x8A74B5u];
            var bandStep = trailHeight / bandAlphas.Length;
            for (var i = 0; i < bandAlphas.Length; i++)
            {
                var yMax = lineY - i * bandStep;
                var yMin = yMax - bandStep;
                draw.AddRectFilled(
                    new Vector2(logoPos.X, yMin),
                    new Vector2(logoPos.X + logoSize, yMax),
                    ChatVisuals.Color(ChatVisuals.Hex(bandColors[i], bandAlphas[i] * sweepFade))
                );
            }

            draw.AddLine(
                new Vector2(logoPos.X, lineY),
                new Vector2(logoPos.X + logoSize, lineY),
                ChatVisuals.Color(ChatVisuals.Hex(0xF5F2FC, 0.52f * sweepFade)),
                MathF.Max(0.8f, 1.0f * scale)
            );
            draw.PopClipRect();
        }

        // 2. Four razor-thin L-shaped viewfinder corner brackets locking onto the icon perimeter.
        var lockT = EaseOutCubic(Math.Clamp(t / 0.46f, 0f, 1f));
        var bracketFade =
            t < 0.14f ? t / 0.14f
            : t > 0.58f ? 1f - (t - 0.58f) / 0.42f
            : 1f;
        var bracketAlpha = 0.78f * Math.Clamp(bracketFade, 0f, 1f);
        if (bracketAlpha > 0.01f)
        {
            var pad = (3.5f - 2.5f * lockT) * scale;
            var min = logoPos - new Vector2(pad);
            var max = logoPos + new Vector2(logoSize + pad);
            var arm = 5.5f * scale;
            var thickness = MathF.Max(0.9f, 1.1f * scale);
            var bracketCol = ChatVisuals.Color(ChatVisuals.Hex(0xEFEAF8, bracketAlpha));

            // Top-left
            draw.AddLine(min, new Vector2(min.X + arm, min.Y), bracketCol, thickness);
            draw.AddLine(min, new Vector2(min.X, min.Y + arm), bracketCol, thickness);
            // Top-right
            draw.AddLine(new Vector2(max.X, min.Y), new Vector2(max.X - arm, min.Y), bracketCol, thickness);
            draw.AddLine(new Vector2(max.X, min.Y), new Vector2(max.X, min.Y + arm), bracketCol, thickness);
            // Bottom-left
            draw.AddLine(new Vector2(min.X, max.Y), new Vector2(min.X + arm, max.Y), bracketCol, thickness);
            draw.AddLine(new Vector2(min.X, max.Y), new Vector2(min.X, max.Y - arm), bracketCol, thickness);
            // Bottom-right
            draw.AddLine(max, new Vector2(max.X - arm, max.Y), bracketCol, thickness);
            draw.AddLine(max, new Vector2(max.X, max.Y - arm), bracketCol, thickness);

            // 3. Subtle Chroma rose-crimson lock-in status tick near the top-right bracket.
            if (t >= 0.24f && t <= 0.72f)
            {
                var tickPhase = (t - 0.24f) / 0.48f;
                var tickAlpha = 0.90f * MathF.Sin(tickPhase * MathF.PI);
                var tickCenter = new Vector2(max.X - 0.5f * scale, min.Y + 0.5f * scale);
                draw.AddCircleFilled(
                    tickCenter,
                    1.1f * scale,
                    ChatVisuals.Color(ChatVisuals.Hex(0xE05A7E, tickAlpha)),
                    10
                );
            }
        }
    }

    private static float EvaluateYuukaDropY(float t)
    {
        if (t < 0.28f)
        {
            var u = t / 0.28f;
            return MathF.Sin(u * MathF.PI * 0.5f) * 3.0f;
        }

        var r = (t - 0.28f) / 0.72f;
        return MathF.Cos(r * MathF.PI * 1.5f) * (1f - r) * 3.0f;
    }

    private static void DrawYuzuSparkles(ImDrawListPtr draw, Vector2 center, float logoSize, float t, float scale)
    {
        ReadOnlySpan<Vector2> dirs = [new(-0.92f, -0.78f), new(0.95f, -0.68f), new(-0.85f, 0.72f), new(0.92f, 0.62f)];

        var starSize = MathF.Max(8f * scale, ImGui.GetFontSize() * 0.65f);
        var col = ChatVisuals.Color(ChatVisuals.Hex(0xFFF6A8, (1f - t) * 0.92f));
        for (var i = 0; i < dirs.Length; i++)
        {
            var dist = logoSize * (0.40f + 0.42f * t);
            var pos = center + dirs[i] * dist - new Vector2(starSize * 0.45f, starSize * 0.5f);
            ChatVisuals.AddText(draw, pos, starSize, col, "☆");
        }
    }

    private static Vector3 HsvToRgb(float h, float s, float v)
    {
        var i = (int)MathF.Floor(h * 6f);
        var f = h * 6f - i;
        var p = v * (1f - s);
        var q = v * (1f - f * s);
        var t = v * (1f - (1f - f) * s);
        return (i % 6) switch
        {
            0 => new Vector3(v, t, p),
            1 => new Vector3(q, v, p),
            2 => new Vector3(p, v, t),
            3 => new Vector3(p, q, v),
            4 => new Vector3(t, p, v),
            _ => new Vector3(v, p, q),
        };
    }
}
