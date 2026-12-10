using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class AliceTalkTheme
{
    public static void DrawBottomRightDecoration(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        AliceSanTier tier,
        float time,
        float scale
    )
    {
        var max = winPos + winSize;
        draw.PushClipRect(winPos, max, true);
        switch (tier)
        {
            case AliceSanTier.Submerged:
                DrawFairytaleCornerFlourish(draw, max, time, scale);
                break;
            case AliceSanTier.Awakened:
                DrawBottomRightMosaic(draw, max, time, scale);
                break;
        }
        draw.PopClipRect();
    }

    public static void DrawWindowOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        int san,
        AliceSanTier tier,
        float time,
        float shakenPulseElapsed,
        float scale
    )
    {
        if (tier == AliceSanTier.Submerged)
            return;

        var max = winPos + winSize;
        draw.PushClipRect(winPos, max, true);
        if (tier == AliceSanTier.Shaken)
            DrawShakenVertigoOverlay(draw, winPos, winSize, san, time, shakenPulseElapsed, scale);
        else
            DrawAwakenedNightmareOverlay(draw, winPos, winSize, san, time, scale);
        draw.PopClipRect();
    }

    public static void DrawCrimsonFlash(ImDrawListPtr draw, Vector2 winPos, Vector2 winSize, float elapsed, float scale)
    {
        if (elapsed < 0f || elapsed >= CrimsonFlashDuration)
            return;

        var alpha = (1f - elapsed / CrimsonFlashDuration) * 0.58f;
        draw.AddRectFilled(winPos, winPos + winSize, ChatVisuals.Color(ChatVisuals.Hex(0x7A0612, alpha)), 10f * scale);
    }

    public static void DrawBlackoutOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        EasterEggRenderFrame? firstFrame,
        EasterEggRenderFrame? nanFrame,
        float elapsed,
        float scale
    )
    {
        var bgT = Math.Clamp(elapsed / BlackoutFadeDuration, 0f, 1f);
        var bgAlpha = bgT * bgT * (3f - 2f * bgT);
        var max = winPos + winSize;
        draw.PushClipRect(winPos, max, true);
        draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0x000000, bgAlpha)), 10f * scale);

        var switchedToNan = elapsed >= BlackoutSwitchTime;
        var activeFrame = switchedToNan ? (nanFrame ?? firstFrame) : (firstFrame ?? nanFrame);
        if (activeFrame is { } f && f.Wrap.Width > 0 && f.Wrap.Height > 0)
        {
            var imgW = (float)f.Wrap.Width;
            var imgH = (float)f.Wrap.Height;
            var fullFitScale = MathF.Min(winSize.X / imgW, winSize.Y / imgH);

            var zoomT = Math.Clamp(elapsed / BlackoutZoomDuration, 0f, 1f);
            var zoomCurve = zoomT * zoomT * (2.2f - 1.2f * zoomT);
            var sizeMult = 0.14f + 0.94f * zoomCurve;
            if (elapsed > BlackoutZoomDuration)
            {
                var holdT = Math.Clamp(
                    (elapsed - BlackoutZoomDuration) / (BlackoutTotalDuration - BlackoutZoomDuration),
                    0f,
                    1f
                );
                sizeMult += holdT * 0.08f;
            }

            var postSwitchT = switchedToNan
                ? Math.Clamp((elapsed - BlackoutSwitchTime) / (BlackoutTotalDuration - BlackoutSwitchTime), 0f, 1f)
                : 0f;
            var tremorAmp = switchedToNan ? (7.5f + postSwitchT * 7.5f) * scale : (1.2f + zoomT * 5.8f) * scale;
            var freqX = switchedToNan ? 96f : 58f;
            var freqY = switchedToNan ? 119f : 71f;
            var tremor = new Vector2(MathF.Sin(elapsed * freqX) * tremorAmp, MathF.Cos(elapsed * freqY) * tremorAmp);

            var drawSize = new Vector2(imgW, imgH) * (fullFitScale * sizeMult);
            var center = winPos + winSize * 0.5f + tremor;
            var imgMin = center - drawSize * 0.5f;
            var imgMax = center + drawSize * 0.5f;
            var imgAlpha = Math.Clamp(elapsed / 0.20f, 0f, 1f);
            var tint = ChatVisuals.Color(new Vector4(1f, 1f, 1f, imgAlpha));
            var halfTexel = new Vector2(0.5f / imgW, 0.5f / imgH);
            draw.AddImage(f.Wrap.Handle, imgMin, imgMax, halfTexel, Vector2.One - halfTexel, tint);
        }

        DrawEdgeVignette(
            draw,
            winPos,
            winSize,
            ChatVisuals.Hex(0x000000, bgAlpha * 0.72f),
            MathF.Min(winSize.X, winSize.Y) * 0.24f
        );
        DrawCrimsonFlash(draw, winPos, winSize, elapsed, scale);
        if (switchedToNan)
            DrawCrimsonFlash(draw, winPos, winSize, elapsed - BlackoutSwitchTime, scale);
        draw.PopClipRect();
    }

    public static void DrawFullScreenFrame(
        ImDrawListPtr draw,
        EasterEggRenderFrame frame,
        Vector2 winPos,
        Vector2 winSize,
        float alpha
    )
    {
        if (alpha <= 0.001f || frame.Wrap.Width == 0 || frame.Wrap.Height == 0)
            return;

        var imgW = (float)frame.Wrap.Width;
        var imgH = (float)frame.Wrap.Height;
        var fitScale = MathF.Min(winSize.X / imgW, winSize.Y / imgH);
        var drawSize = new Vector2(imgW * fitScale, imgH * fitScale);
        var imgMin = winPos + (winSize - drawSize) * 0.5f;
        var imgMax = imgMin + drawSize;
        var tint = ChatVisuals.Color(new Vector4(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f)));
        var halfTexel = new Vector2(0.5f / imgW, 0.5f / imgH);
        draw.AddImage(frame.Wrap.Handle, imgMin, imgMax, halfTexel, Vector2.One - halfTexel, tint);
    }

    private static void DrawFairytaleCornerFlourish(ImDrawListPtr draw, Vector2 cornerMax, float time, float scale)
    {
        var pad = 10f * scale;
        var anchor = cornerMax - new Vector2(pad, pad);
        var vineCol = ChatVisuals.Color(ChatVisuals.Hex(0x6EB7E8, 0.30f));
        var goldCol = ChatVisuals.Color(ChatVisuals.Hex(0xE8C468, 0.36f));
        var pinkCol = ChatVisuals.Color(ChatVisuals.Hex(0xF59BC1, 0.36f));
        var stroke = MathF.Max(1.2f, 1.5f * scale);

        draw.AddBezierCubic(
            anchor - new Vector2(108f * scale, 2f * scale),
            anchor - new Vector2(68f * scale, 2f * scale),
            anchor - new Vector2(24f * scale, 18f * scale),
            anchor - new Vector2(4f * scale, 82f * scale),
            vineCol,
            stroke
        );
        draw.AddBezierCubic(
            anchor - new Vector2(82f * scale, 14f * scale),
            anchor - new Vector2(48f * scale, 18f * scale),
            anchor - new Vector2(24f * scale, 42f * scale),
            anchor - new Vector2(16f * scale, 96f * scale),
            goldCol,
            stroke * 0.85f
        );

        for (var i = 0; i < 6; i++)
        {
            var angle = MathF.PI + (i + 0.5f) * (MathF.PI * 0.5f / 6f);
            draw.AddCircleFilled(
                anchor + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (32f * scale),
                2.2f * scale,
                goldCol
            );
        }

        DrawMiniBlossom(draw, anchor - new Vector2(22f * scale, 22f * scale), 6.2f * scale, pinkCol, goldCol);
        DrawMiniBlossom(draw, anchor - new Vector2(56f * scale, 14f * scale), 4.6f * scale, vineCol, goldCol);
        DrawMiniBlossom(draw, anchor - new Vector2(15f * scale, 56f * scale), 4.6f * scale, pinkCol, goldCol);

        var twinkle = 0.65f + 0.35f * MathF.Sin(time * 2.4f);
        var starCol = ChatVisuals.Color(ChatVisuals.Hex(0xF5D27A, 0.45f * twinkle));
        DrawFourPointStar(draw, anchor - new Vector2(44f * scale, 40f * scale), 5.0f * scale, starCol);
        DrawFourPointStar(draw, anchor - new Vector2(78f * scale, 28f * scale), 3.6f * scale, starCol);
        DrawFourPointStar(draw, anchor - new Vector2(30f * scale, 78f * scale), 3.6f * scale, starCol);
    }

    private static void DrawMiniBlossom(
        ImDrawListPtr draw,
        Vector2 center,
        float radius,
        uint petalColor,
        uint centerColor
    )
    {
        for (var p = 0; p < 5; p++)
        {
            var angle = p * (MathF.PI * 2f / 5f);
            draw.AddCircleFilled(
                center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (radius * 0.68f),
                radius * 0.45f,
                petalColor
            );
        }
        draw.AddCircleFilled(center, radius * 0.30f, centerColor);
    }

    private static void DrawFourPointStar(ImDrawListPtr draw, Vector2 center, float size, uint color)
    {
        var inner = size * 0.28f;
        draw.AddQuadFilled(
            center + new Vector2(0f, -size),
            center + new Vector2(inner, 0f),
            center + new Vector2(0f, size),
            center + new Vector2(-inner, 0f),
            color
        );
        draw.AddQuadFilled(
            center + new Vector2(-size, 0f),
            center + new Vector2(0f, -inner),
            center + new Vector2(size, 0f),
            center + new Vector2(0f, inner),
            color
        );
    }

    private static void DrawBottomRightMosaic(ImDrawListPtr draw, Vector2 cornerMax, float time, float scale)
    {
        var tileSize = MathF.Max(6f, 9f * scale);
        const int gridCols = 13;
        const int gridRows = 11;
        var tick = (int)MathF.Floor(time * 6.0f);

        for (var r = 0; r < gridRows; r++)
        {
            for (var c = 0; c < gridCols; c++)
            {
                var normDist = MathF.Sqrt(
                    (c / (float)gridCols) * (c / (float)gridCols) + (r / (float)gridRows) * (r / (float)gridRows)
                );
                if (normDist > 1.05f)
                    continue;
                var h = Mix64((ulong)(c * 131 + r * 977) ^ 0xA24BAED4963EE407UL);
                if ((int)(h % 10UL) > (int)((1.08f - normDist) * 10f))
                    continue;
                var animHash = Mix64(h ^ (ulong)(tick + ((c + r) % 4)));
                var writheX = MathF.Sin(time * 4.8f + (h & 63UL)) * 2.6f * scale;
                var writheY = MathF.Cos(time * 4.1f + ((h >> 6) & 63UL)) * 2.6f * scale;
                var sz = tileSize * (0.78f + 0.45f * ((animHash & 15UL) / 15f));
                var cellMax = new Vector2(cornerMax.X - c * tileSize + writheX, cornerMax.Y - r * tileSize + writheY);
                var baseCol = MosaicColors[(int)((animHash >> 4) % (ulong)MosaicColors.Length)];
                var alpha =
                    (0.34f + 0.34f * (((animHash >> 8) & 15UL) / 15f)) * Math.Clamp(1.12f - normDist * 0.6f, 0.25f, 1f);
                draw.AddRectFilled(
                    cellMax - new Vector2(sz, sz),
                    cellMax,
                    ChatVisuals.Color(ChatVisuals.WithAlpha(baseCol, alpha))
                );
            }
        }
    }

    private static void DrawShakenVertigoOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        int san,
        float time,
        float shakenPulseElapsed,
        float scale
    )
    {
        var max = winPos + winSize;
        var severity = Math.Clamp((SubmergedMinSan - san) / 30f, 0.03f, 1f);

        // Asymmetric deep-breath / tinnitus tide: slow oppressive inhale, sharper release.
        var breathFreq = 1.15f + severity * 1.95f;
        var rawWave = 0.5f + 0.5f * MathF.Sin(time * breathFreq);
        var breath = MathF.Pow(rawWave, 2.2f);

        // Instantaneous vertigo jolt on every tab switch within SAN 1-30.
        var tabPulse = 0f;
        if (shakenPulseElapsed >= 0f && shakenPulseElapsed < ShakenPulseDuration)
        {
            var pt = shakenPulseElapsed / ShakenPulseDuration;
            tabPulse = pt < 0.24f ? pt / 0.24f : 1f - ((pt - 0.24f) / 0.76f);
            tabPulse *= tabPulse;
        }

        DrawDriftingWitheredFlowers(draw, winPos, winSize, san, severity, time, scale);

        var veilAlpha = 0.055f + severity * 0.085f + (0.025f + severity * 0.035f) * breath + tabPulse * 0.11f;
        draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0x3D1E42, veilAlpha)), 10f * scale);

        var vigAlpha = Math.Clamp(0.18f + severity * 0.24f + 0.08f * breath + tabPulse * 0.22f, 0.18f, 0.68f);
        var vigSpan = MathF.Min(winSize.X, winSize.Y) * (0.14f + severity * 0.12f + tabPulse * 0.08f);
        DrawEdgeVignette(draw, winPos, winSize, ChatVisuals.Hex(0x281330, vigAlpha), vigSpan);

        // Subtle diplopia (double-vision) drifting ghost borders along the window perimeter.
        var ghostAmp = (1.6f + severity * 4.2f + tabPulse * 3.5f) * scale;
        var ghostOffset = new Vector2(
            MathF.Sin(time * (1.4f + severity * 1.6f)) * ghostAmp,
            MathF.Cos(time * (1.1f + severity * 1.3f)) * ghostAmp * 0.7f
        );
        var inset = new Vector2(4f * scale, 4f * scale);
        var ghostAlpha = 0.11f + severity * 0.14f + tabPulse * 0.12f;
        var borderThick = MathF.Max(1f, 1.1f * scale);
        draw.AddRect(
            winPos + inset + ghostOffset,
            max - inset + ghostOffset,
            ChatVisuals.Color(ChatVisuals.Hex(0xD8B4E8, ghostAlpha)),
            8f * scale,
            ImDrawFlags.None,
            borderThick
        );
        draw.AddRect(
            winPos + inset - ghostOffset,
            max - inset - ghostOffset,
            ChatVisuals.Color(ChatVisuals.Hex(0x6E2E68, ghostAlpha * 0.9f)),
            8f * scale,
            ImDrawFlags.None,
            borderThick
        );
    }

    private static void DrawDriftingWitheredFlowers(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        int san,
        float severity,
        float time,
        float scale
    )
    {
        ReadOnlySpan<uint> yellowHues = [0xC9A44Cu, 0xB88F3Eu, 0xD4B45Cu, 0xA68246u, 0x9E7B3Bu];
        var flowerCount = Math.Clamp(10 + (int)MathF.Round(severity * 12f), 10, 22);
        var ashCount = (int)MathF.Round(severity * 18f);
        var w = MathF.Max(1f, winSize.X);
        var h = MathF.Max(1f, winSize.Y);
        var speedMult = 0.85f + severity * 0.95f;

        // Below SAN 15, occasional gravity hiccups briefly stall falling or push flowers sideways.
        var hiccupCycle = time % 4.6f;
        var inHiccup = san <= ShakenTwitchSanThreshold && hiccupCycle < 0.42f;
        var effectiveTime = inHiccup ? time - hiccupCycle * 0.75f : time;
        var crosswind = inHiccup ? MathF.Sin((hiccupCycle / 0.42f) * MathF.PI) * 16f * scale : 0f;

        for (var i = 0; i < flowerCount; i++)
        {
            var seed = Mix64((ulong)(i * 263 + 41) ^ 0xBB67AE8584CAA73BUL);
            var startX = ((seed >> 4) & 255UL) / 255f;
            var startY = ((seed >> 12) & 255UL) / 255f;
            var fallSpeed = (0.045f + ((seed >> 20) & 15UL) * 0.0045f) * speedMult;
            var driftSpeed = (0.018f + ((seed >> 24) & 7UL) * 0.0035f) * speedMult * ((seed & 1UL) == 0 ? 1f : -1f);
            var swayPhase = ((seed >> 28) & 63UL) * 0.1f;
            var swayAmp = (14f + ((seed >> 34) & 15UL) * 1.6f) * scale;
            var fy = ((startY + effectiveTime * fallSpeed) % 1.16f) - 0.08f;
            var fx = ((startX + effectiveTime * driftSpeed) % 1.12f + 1.12f) % 1.12f - 0.06f;
            var windDir = (i % 2 == 0 ? 1f : -0.6f) * crosswind;
            var center = new Vector2(
                winPos.X + fx * w + MathF.Sin(effectiveTime * (1.1f + (i % 4) * 0.25f) + swayPhase) * swayAmp + windDir,
                winPos.Y + fy * h
            );
            var radius = (4.8f + ((seed >> 38) & 7UL) * 0.65f) * scale;
            var alpha = 0.26f + severity * 0.18f + (((seed >> 42) & 7UL) / 7f) * 0.12f;
            var petalCol = ChatVisuals.Color(ChatVisuals.Hex(yellowHues[i % yellowHues.Length], alpha));
            var coreCol = ChatVisuals.Color(ChatVisuals.Hex(0x5A3F26, alpha * 1.15f));
            var spin = effectiveTime * ((i % 2 == 0 ? 0.55f : -0.55f) * speedMult) + swayPhase;

            if (i % 3 == 0)
            {
                var ax = new Vector2(MathF.Cos(spin), MathF.Sin(spin)) * (radius * 0.85f);
                var ay = new Vector2(-MathF.Sin(spin), MathF.Cos(spin)) * (radius * 0.42f);
                draw.AddQuadFilled(center - ax, center + ay, center + ax, center - ay, petalCol);
            }
            else
            {
                for (var p = 0; p < 4; p++)
                {
                    var angle = spin + p * (MathF.PI * 0.5f) + (p % 2 == 0 ? 0.12f : -0.14f);
                    var pCenter = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (radius * 0.62f);
                    var ax = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (radius * 0.56f);
                    var ay = new Vector2(-MathF.Sin(angle), MathF.Cos(angle)) * (radius * 0.28f);
                    draw.AddQuadFilled(pCenter - ax, pCenter + ay, pCenter + ax, pCenter - ay, petalCol);
                }

                draw.AddCircleFilled(center, radius * 0.28f, coreCol);
            }
        }

        // Dark brown soot/ash flecks mixed in increasingly as SAN approaches 1.
        for (var a = 0; a < ashCount; a++)
        {
            var seed = Mix64((ulong)(a * 521 + 97) ^ 0x3C6EF372FE94F82BUL);
            var sx = ((seed >> 4) & 255UL) / 255f;
            var sy = ((seed >> 12) & 255UL) / 255f;
            var fSpeed = (0.06f + ((seed >> 20) & 15UL) * 0.006f) * speedMult;
            var fy = ((sy + effectiveTime * fSpeed) % 1.12f) - 0.06f;
            var fx = ((sx + MathF.Sin(effectiveTime * 0.9f + a) * 0.04f) % 1f + 1f) % 1f;
            var pos = new Vector2(winPos.X + fx * w + crosswind * 0.7f, winPos.Y + fy * h);
            var sz = (1.6f + ((seed >> 26) & 3UL) * 0.6f) * scale;
            var ashCol = ChatVisuals.Color(
                ChatVisuals.Hex(a % 2 == 0 ? 0x4A3830u : 0x2F221Eu, 0.24f + severity * 0.24f)
            );
            draw.AddRectFilled(pos, pos + new Vector2(sz, sz * 1.3f), ashCol);
        }
    }

    private static void DrawAwakenedNightmareOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        int san,
        float time,
        float scale
    )
    {
        var max = winPos + winSize;
        var deadSilence = ShouldUseDeadSilence(san);
        var depth = Math.Clamp(-san / 60f, 0f, 1.5f);
        var motionScale = deadSilence ? 0.08f : 1f;
        var pulse = 0.5f + 0.5f * MathF.Sin(time * (deadSilence ? 0.45f : 2.6f + depth * 1.6f));
        var veilAlpha = Math.Clamp((deadSilence ? 0.34f : 0.16f + depth * 0.12f) + 0.04f * pulse, 0.16f, 0.46f);
        draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0x220408, veilAlpha)), 10f * scale);

        var vignetteAlpha = Math.Clamp((deadSilence ? 0.88f : 0.46f + depth * 0.24f) + 0.05f * pulse, 0.46f, 0.94f);
        var vignetteSpan = MathF.Min(winSize.X, winSize.Y) * (deadSilence ? 0.44f : 0.26f + depth * 0.13f);
        DrawEdgeVignette(draw, winPos, winSize, ChatVisuals.Hex(0x0B0103, vignetteAlpha), vignetteSpan);

        if (ShouldUseRollingMosaicOverlay(san))
            DrawRollingMosaicOverlay(draw, winPos, winSize, san, time, motionScale, scale);

        var bandCount = Math.Clamp(5 + (int)MathF.Round(depth * 14f), 5, 26);
        var speedMult = (1f + depth * 2.2f) * motionScale;
        for (var i = 0; i < bandCount; i++)
        {
            var bandSpeed = (0.07f + (i % 7) * 0.022f) * speedMult;
            var yFrac = ((time * bandSpeed + i * 0.173f) % 1f);
            var y = winPos.Y + yFrac * winSize.Y;
            var h = (2.0f + (i % 3) * 1.4f + depth * 0.8f) * scale;
            var bandAlpha = Math.Clamp(0.11f + depth * 0.06f, 0.11f, 0.22f);
            var bandCol = ChatVisuals.Color(ChatVisuals.Hex(i % 2 == 0 ? 0x6E0B14u : 0x100204u, bandAlpha));
            draw.AddRectFilled(new Vector2(winPos.X, y), new Vector2(max.X, y + h), bandCol);
        }
    }

    private static void DrawRollingMosaicOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        int san,
        float time,
        float motionScale,
        float scale
    )
    {
        var extra = Math.Clamp((RollingMosaicSanThreshold - san) / 50f, 0f, 1.2f);
        var clusterCount = Math.Clamp(14 + (int)MathF.Round(extra * 16f), 14, 34);
        var tileSize = MathF.Max(6f, 8.5f * scale);
        var tick = (int)MathF.Floor(time * (6.5f + extra * 4.5f) * motionScale);
        var speedMult = (1f + extra * 1.4f) * motionScale;
        var w = MathF.Max(1f, winSize.X);
        var h = MathF.Max(1f, winSize.Y);

        for (var i = 0; i < clusterCount; i++)
        {
            var seed = Mix64((ulong)(i * 409 + 77) ^ 0x6A09E667F3BCC909UL);
            var dirMode = (int)(seed % 4UL);
            var vx = dirMode switch
            {
                0 => (0.14f + ((seed >> 4) & 7UL) * 0.03f) * speedMult,
                1 => -(0.14f + ((seed >> 4) & 7UL) * 0.03f) * speedMult,
                2 => (0.09f + ((seed >> 4) & 7UL) * 0.02f) * speedMult,
                _ => -(0.09f + ((seed >> 4) & 7UL) * 0.02f) * speedMult,
            };
            var vy = dirMode switch
            {
                0 => (((seed >> 8) & 7UL) / 7f - 0.5f) * 0.10f * speedMult,
                1 => (((seed >> 8) & 7UL) / 7f - 0.5f) * 0.10f * speedMult,
                2 => (0.13f + ((seed >> 8) & 7UL) * 0.025f) * speedMult,
                _ => -(0.13f + ((seed >> 8) & 7UL) * 0.025f) * speedMult,
            };
            var fx = ((((seed >> 12) & 255UL) / 255f + time * vx) % 1f + 1f) % 1f;
            var fy = ((((seed >> 20) & 255UL) / 255f + time * vy) % 1f + 1f) % 1f;
            var basePos = new Vector2(winPos.X + fx * w, winPos.Y + fy * h);
            var cols = 2 + (int)((seed >> 28) % 4UL);
            var rows = 2 + (int)((seed >> 31) % 3UL);
            for (var r = 0; r < rows; r++)
            {
                for (var c = 0; c < cols; c++)
                {
                    var cellHash = Mix64(seed ^ (ulong)(r * 31 + c * 17 + tick));
                    if ((cellHash & 3UL) == 0UL)
                        continue;
                    var jitterX = MathF.Sin(time * 5.2f * motionScale + (cellHash & 31UL)) * 2.2f * scale;
                    var jitterY = MathF.Cos(time * 4.6f * motionScale + ((cellHash >> 5) & 31UL)) * 2.2f * scale;
                    var sz = tileSize * (0.72f + 0.45f * (((cellHash >> 10) & 15UL) / 15f));
                    var p0 = basePos + new Vector2(c * tileSize + jitterX, r * tileSize + jitterY);
                    var col = MosaicColors[(int)((cellHash >> 14) % (ulong)MosaicColors.Length)];
                    var alpha = Math.Clamp(
                        0.24f + extra * 0.12f + 0.18f * (((cellHash >> 18) & 15UL) / 15f),
                        0.24f,
                        0.62f
                    );
                    draw.AddRectFilled(
                        p0,
                        p0 + new Vector2(sz, sz),
                        ChatVisuals.Color(ChatVisuals.WithAlpha(col, alpha))
                    );
                }
            }
        }
    }

    private static void DrawEdgeVignette(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        Vector4 edgeColor,
        float thickness
    )
    {
        var max = winPos + winSize;
        var edge = ChatVisuals.Color(edgeColor);
        var clear = ChatVisuals.Color(ChatVisuals.WithAlpha(edgeColor, 0f));
        var t = MathF.Max(1f, thickness);
        draw.AddRectFilledMultiColor(winPos, new Vector2(max.X, winPos.Y + t), edge, edge, clear, clear);
        draw.AddRectFilledMultiColor(new Vector2(winPos.X, max.Y - t), max, clear, clear, edge, edge);
        draw.AddRectFilledMultiColor(winPos, new Vector2(winPos.X + t, max.Y), edge, clear, clear, edge);
        draw.AddRectFilledMultiColor(new Vector2(max.X - t, winPos.Y), max, clear, edge, edge, clear);
    }
}
