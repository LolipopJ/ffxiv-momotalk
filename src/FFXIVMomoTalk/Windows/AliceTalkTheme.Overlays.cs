using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class AliceTalkTheme
{
    public static void DrawBottomRightDecoration(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        int san,
        AliceSanTier tier,
        EasterEggRenderFrame? shakenCornerFrame,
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
            case AliceSanTier.Shaken:
                if (shakenCornerFrame is { } cornerFrame)
                    DrawShakenCornerAlice(draw, winPos, winSize, cornerFrame, san, time, scale);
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

    private static void DrawShakenCornerAlice(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        EasterEggRenderFrame frame,
        int san,
        float time,
        float scale
    )
    {
        if (frame.Wrap.Width == 0 || frame.Wrap.Height == 0)
            return;

        var opacity = GetShakenCornerOpacity(san);
        if (opacity <= 0.001f)
            return;

        var severity = Math.Clamp((SubmergedMinSan - san) / 30f, 0.03f, 1f);
        var distort = GetShakenCornerDistortion(san);
        var imgW = (float)frame.Wrap.Width;
        var imgH = (float)frame.Wrap.Height;
        var targetBox = Math.Clamp(MathF.Min(winSize.X, winSize.Y) * 0.20f, 72f * scale, 136f * scale);
        var fitScale = MathF.Min(targetBox / imgW, targetBox / imgH);
        var drawW = imgW * fitScale;
        var drawH = imgH * fitScale;
        var margin = 10f * scale;
        var baseMin = new Vector2(winPos.X + winSize.X - drawW - margin, winPos.Y + winSize.Y - drawH - margin);
        var baseMax = baseMin + new Vector2(drawW, drawH);

        var uvMin = new Vector2(0.5f / imgW, 0.5f / imgH);
        var uvMax = Vector2.One - uvMin;
        var uv1 = uvMin;
        var uv2 = new Vector2(uvMax.X, uvMin.Y);
        var uv3 = uvMax;
        var uv4 = new Vector2(uvMin.X, uvMax.Y);

        // Randomly triggered brief rapid spasm (0.14s) across the Shaken tier.
        const float twitchSlotDur = 1.05f;
        const float twitchBurstDur = 0.14f;
        var slot = (long)MathF.Floor(time / twitchSlotDur);
        var slotHash = Mix64((ulong)slot ^ 0xA54FF53A5F1D36F1UL);
        var triggerChance = 0.20f + severity * 0.24f;
        var slotRoll = ((slotHash >> 8) & 1023UL) / 1024f;
        var twitchOffset = Vector2.Zero;
        var twitchSkew = 0f;
        var twitchActive = false;
        if (slotRoll < triggerChance)
        {
            var localT = time - slot * twitchSlotDur;
            var startOffset = 0.12f + (((slotHash >> 20) & 255UL) / 255f) * (twitchSlotDur - twitchBurstDur - 0.18f);
            if (localT >= startOffset && localT < startOffset + twitchBurstDur)
            {
                twitchActive = true;
                var burstT = (localT - startOffset) / twitchBurstDur;
                var subStep = (int)MathF.Floor(burstT * 5f);
                var stepHash = Mix64(slotHash ^ (ulong)(subStep * 131 + 17));
                var dirX = ((stepHash & 1UL) == 0UL ? 1f : -1f) * (0.65f + (((stepHash >> 2) & 7UL) / 7f) * 0.55f);
                var dirY =
                    (((stepHash >> 6) & 1UL) == 0UL ? 1f : -1f) * (0.45f + (((stepHash >> 8) & 7UL) / 7f) * 0.55f);
                var envelope = MathF.Sin(burstT * MathF.PI);
                var twitchAmp = (5.0f + severity * 10.5f) * envelope * scale;
                twitchOffset = new Vector2(dirX * twitchAmp, dirY * twitchAmp * 0.65f);
                twitchSkew = dirX * (6.5f + severity * 13.0f) * envelope * scale;
            }
        }

        if (distort <= 0.001f && !twitchActive)
        {
            var tint = ChatVisuals.Color(new Vector4(1f, 1f, 1f, opacity));
            draw.AddImage(frame.Wrap.Handle, baseMin, baseMax, uvMin, uvMax, tint);
            return;
        }

        // Smooth corner warping at SAN <= 15 combined with any active random rapid twitch.
        var amp = distort > 0.001f ? (2.4f + distort * 10.0f) * scale : 0f;
        var skew =
            (distort > 0.001f ? MathF.Sin(time * (1.9f + distort * 2.1f)) * (3.5f + distort * 12.0f) * scale : 0f)
            + twitchSkew;

        var p1 =
            new Vector2(
                baseMin.X + skew + MathF.Sin(time * 2.3f) * amp * 0.55f,
                baseMin.Y + MathF.Cos(time * 2.7f) * amp * 0.45f
            ) + twitchOffset;
        var p2 =
            new Vector2(
                baseMax.X + skew * 0.85f + MathF.Cos(time * 2.1f) * amp * 0.55f,
                baseMin.Y + MathF.Sin(time * 2.9f) * amp * 0.50f
            ) + twitchOffset;
        var p3 =
            new Vector2(
                baseMax.X - skew * 0.65f + MathF.Sin(time * 2.5f + 1.4f) * amp * 0.45f,
                baseMax.Y + MathF.Cos(time * 2.2f + 0.9f) * amp * 0.40f
            ) + twitchOffset;
        var p4 =
            new Vector2(
                baseMin.X - skew * 0.80f + MathF.Cos(time * 2.6f + 2.1f) * amp * 0.50f,
                baseMax.Y + MathF.Sin(time * 2.0f + 1.7f) * amp * 0.45f
            ) + twitchOffset;

        var ghostShift = twitchActive
            ? -twitchOffset * 1.15f
            : new Vector2(MathF.Sin(time * 1.7f) * (2.5f + distort * 4.5f) * scale, 0f);
        var ghostAlpha = opacity * (twitchActive ? 0.42f : 0.24f + distort * 0.20f);
        var ghostTint = ChatVisuals.Color(new Vector4(0.85f, 0.25f, 0.45f, ghostAlpha));
        draw.AddImageQuad(
            frame.Wrap.Handle,
            p1 + ghostShift,
            p2 + ghostShift,
            p3 + ghostShift,
            p4 + ghostShift,
            uv1,
            uv2,
            uv3,
            uv4,
            ghostTint
        );

        var mainTint = ChatVisuals.Color(new Vector4(1f, 1f - distort * 0.12f, 1f - distort * 0.10f, opacity));
        draw.AddImageQuad(frame.Wrap.Handle, p1, p2, p3, p4, uv1, uv2, uv3, uv4, mainTint);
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

        DrawTvGlitchScanlines(draw, winPos, winSize, depth, time, motionScale, scale);
    }

    private static void DrawTvGlitchScanlines(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        float depth,
        float time,
        float motionScale,
        float scale
    )
    {
        var max = winPos + winSize;
        var w = MathF.Max(1f, winSize.X);
        var h = MathF.Max(1f, winSize.Y);

        // Subtle CRT dead-channel scanline texture across the window.
        var scanStep = MathF.Max(3.5f, 4.5f * scale);
        var scanAlpha = Math.Clamp(0.055f + depth * 0.035f, 0.055f, 0.11f);
        var scanCol = ChatVisuals.Color(ChatVisuals.Hex(0x070102, scanAlpha));
        for (var sy = winPos.Y; sy < max.Y; sy += scanStep)
            draw.AddRectFilled(
                new Vector2(winPos.X, sy),
                new Vector2(max.X, sy + MathF.Max(1f, 1.1f * scale)),
                scanCol
            );

        // Analog TV snow / horizontal tearing glitch bands with chromatic split + static dashes.
        var bandCount = Math.Clamp(6 + (int)MathF.Round(depth * 11f), 6, 22);
        var tick = (long)MathF.Floor(time * (15f + depth * 9f) * motionScale);
        for (var i = 0; i < bandCount; i++)
        {
            var seed = Mix64((ulong)(i * 353 + 19) ^ ((ulong)tick * 0x9E3779B97F4A7C15UL));
            if ((seed % 5UL) == 0UL)
                continue;

            var drift = ((time * (0.04f + (i % 5) * 0.018f) * motionScale) + ((seed >> 4) & 255UL) / 255f) % 1f;
            var y = winPos.Y + drift * h;
            var bandH = (1.6f + ((seed >> 12) & 3UL) * 1.3f + depth * 0.9f) * scale;
            var startFrac = ((seed >> 16) & 63UL) / 140f;
            var spanFrac = 0.25f + ((seed >> 22) & 63UL) / 84f;
            var x0 = winPos.X + startFrac * w;
            var x1 = MathF.Min(max.X, x0 + spanFrac * w);
            var baseAlpha = Math.Clamp(0.14f + depth * 0.09f, 0.14f, 0.30f);

            // Chromatic RGB tear hairlines above and below the glitch tear.
            var chromaShift = (2.2f + ((seed >> 28) & 7UL) * 1.1f) * scale;
            var hairH = MathF.Max(1f, 1.2f * scale);
            draw.AddRectFilled(
                new Vector2(MathF.Max(winPos.X, x0 - chromaShift), y - hairH),
                new Vector2(MathF.Min(max.X, x1 - chromaShift * 0.5f), y),
                ChatVisuals.Color(ChatVisuals.Hex(0x4EE8EA, baseAlpha * 0.52f))
            );
            draw.AddRectFilled(
                new Vector2(MathF.Max(winPos.X, x0 + chromaShift * 0.5f), y + bandH),
                new Vector2(MathF.Min(max.X, x1 + chromaShift), y + bandH + hairH),
                ChatVisuals.Color(ChatVisuals.Hex(0xD6122E, baseAlpha * 0.78f))
            );

            // Segmented TV static snow granules packed inside the tear band.
            var segCount = 6 + (int)((seed >> 32) % 9UL);
            var segSpan = MathF.Max(1f, x1 - x0) / segCount;
            for (var s = 0; s < segCount; s++)
            {
                var sh = Mix64(seed ^ (ulong)(s * 97 + 13));
                if ((sh & 3UL) == 0UL)
                    continue;

                var sx0 = x0 + s * segSpan + (((sh >> 3) & 7UL) / 16f) * segSpan;
                var sx1 = MathF.Min(x1, sx0 + segSpan * (0.35f + (((sh >> 7) & 7UL) / 10f)));
                var sy0 = y + (((sh >> 11) & 3UL) * 0.25f) * bandH;
                var sy1 = MathF.Min(y + bandH, sy0 + MathF.Max(1.2f, bandH * (0.45f + (((sh >> 14) & 3UL) * 0.18f))));
                var tone = ((sh >> 17) % 5UL) switch
                {
                    0UL => ChatVisuals.Hex(0xF0E6E8, baseAlpha * 1.15f),
                    1UL => ChatVisuals.Hex(0x8C0B1B, baseAlpha * 1.20f),
                    2UL => ChatVisuals.Hex(0xB8AAB0, baseAlpha * 0.90f),
                    3UL => ChatVisuals.Hex(0x140306, baseAlpha * 1.35f),
                    _ => ChatVisuals.Hex(0x4D0812, baseAlpha * 1.05f),
                };
                draw.AddRectFilled(new Vector2(sx0, sy0), new Vector2(sx1, sy1), ChatVisuals.Color(tone));
            }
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
