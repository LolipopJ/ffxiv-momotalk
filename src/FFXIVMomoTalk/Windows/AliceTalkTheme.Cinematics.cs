using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class AliceTalkTheme
{
    public static void DrawCrimsonFlash(ImDrawListPtr draw, Vector2 winPos, Vector2 winSize, float elapsed, float scale)
    {
        if (elapsed < 0f || elapsed >= CrimsonFlashDuration)
            return;

        var alpha = (1f - elapsed / CrimsonFlashDuration) * 0.58f;
        draw.AddRectFilled(winPos, winPos + winSize, ChatVisuals.Color(ChatVisuals.Hex(0x7A0612, alpha)), 10f * scale);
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

    public static void DrawAwakenedTransitionOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        EasterEggRenderFrame? firstFrame,
        EasterEggRenderFrame? secondFrame,
        float elapsed,
        float scale
    )
    {
        var bgT = Math.Clamp(elapsed / AwakenedTransitionFadeDuration, 0f, 1f);
        var bgAlpha = bgT * bgT * (3f - 2f * bgT);
        var max = winPos + winSize;
        draw.PushClipRect(winPos, max, true);
        draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0x000000, bgAlpha)), 10f * scale);

        var switched = elapsed >= AwakenedTransitionSwitchTime;
        var activeFrame = switched ? (secondFrame ?? firstFrame) : (firstFrame ?? secondFrame);
        if (activeFrame is { } f && f.Wrap.Width > 0 && f.Wrap.Height > 0)
        {
            var zoomT = Math.Clamp(elapsed / AwakenedTransitionZoomDuration, 0f, 1f);
            var zoomCurve = zoomT * zoomT * (2.2f - 1.2f * zoomT);
            var sizeMult = 0.14f + 0.94f * zoomCurve;
            if (elapsed > AwakenedTransitionZoomDuration)
            {
                var holdT = Math.Clamp(
                    (elapsed - AwakenedTransitionZoomDuration)
                        / (AwakenedTransitionTotalDuration - AwakenedTransitionZoomDuration),
                    0f,
                    1f
                );
                sizeMult += holdT * 0.08f;
            }

            var postSwitchT = switched
                ? Math.Clamp(
                    (elapsed - AwakenedTransitionSwitchTime)
                        / (AwakenedTransitionTotalDuration - AwakenedTransitionSwitchTime),
                    0f,
                    1f
                )
                : 0f;
            var tremorAmp = switched ? (7.5f + postSwitchT * 7.5f) * scale : (1.2f + zoomT * 5.8f) * scale;
            var freqX = switched ? 96f : 58f;
            var freqY = switched ? 119f : 71f;
            var tremor = new Vector2(MathF.Sin(elapsed * freqX) * tremorAmp, MathF.Cos(elapsed * freqY) * tremorAmp);
            var imgAlpha = Math.Clamp(elapsed / 0.20f, 0f, 1f);
            DrawCenteredFrame(draw, f, winPos, winSize, sizeMult, tremor, imgAlpha);
        }

        DrawEdgeVignette(
            draw,
            winPos,
            winSize,
            ChatVisuals.Hex(0x000000, bgAlpha * 0.72f),
            MathF.Min(winSize.X, winSize.Y) * 0.24f
        );
        DrawCrimsonFlash(draw, winPos, winSize, elapsed, scale);
        if (switched)
            DrawCrimsonFlash(draw, winPos, winSize, elapsed - AwakenedTransitionSwitchTime, scale);
        draw.PopClipRect();
    }

    public static void DrawBadEndingOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        EasterEggRenderFrame? stage1Frame,
        EasterEggRenderFrame? stage2Frame,
        EasterEggRenderFrame? stage3Frame,
        float elapsed,
        float scale
    )
    {
        var max = winPos + winSize;
        draw.PushClipRect(winPos, max, true);

        var bgT = Math.Clamp(elapsed / EndingFadeToBlackDuration, 0f, 1f);
        var bgAlpha = bgT * bgT * (3f - 2f * bgT);
        draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0x000000, bgAlpha)), 10f * scale);

        if (elapsed >= EndingFadeToBlackDuration)
        {
            EasterEggRenderFrame? active;
            float stageElapsed;
            float stageDur;
            float baseAmp;
            float extraAmp;
            float freqX;
            float freqY;
            float sizeMult;
            float flashElapsed;

            if (elapsed < BadEndingStage1End)
            {
                active = stage1Frame;
                stageElapsed = elapsed - EndingFadeToBlackDuration;
                stageDur = BadEndingStage1End - EndingFadeToBlackDuration;
                var p = Math.Clamp(stageElapsed / stageDur, 0f, 1f);
                baseAmp = 3.5f;
                extraAmp = 2.5f * p;
                freqX = 54f;
                freqY = 67f;
                sizeMult = 1.00f + 0.03f * p;
                flashElapsed = stageElapsed;
            }
            else if (elapsed < BadEndingStage2End)
            {
                active = stage2Frame ?? stage1Frame;
                stageElapsed = elapsed - BadEndingStage1End;
                stageDur = BadEndingStage2End - BadEndingStage1End;
                var p = Math.Clamp(stageElapsed / stageDur, 0f, 1f);
                baseAmp = 8.0f;
                extraAmp = 3.5f * p;
                freqX = 82f;
                freqY = 101f;
                sizeMult = 1.03f + 0.04f * p;
                flashElapsed = stageElapsed;
            }
            else
            {
                active = stage3Frame ?? stage2Frame ?? stage1Frame;
                stageElapsed = elapsed - BadEndingStage2End;
                stageDur = BadEndingTotalDuration - BadEndingStage2End;
                var p = Math.Clamp(stageElapsed / stageDur, 0f, 1f);
                baseAmp = 14.0f;
                extraAmp = 6.5f * p;
                freqX = 112f;
                freqY = 137f;
                sizeMult = 1.07f + 0.06f * p;
                flashElapsed = stageElapsed;
            }

            if (active is { } f)
            {
                var amp = (baseAmp + extraAmp) * scale;
                var tremor = new Vector2(
                    MathF.Sin(elapsed * freqX) * amp + MathF.Cos(elapsed * (freqX * 1.63f)) * amp * 0.25f,
                    MathF.Cos(elapsed * freqY) * amp + MathF.Sin(elapsed * (freqY * 1.47f)) * amp * 0.25f
                );
                var imgAlpha = Math.Clamp(stageElapsed / 0.06f, 0f, 1f);
                DrawCenteredFrame(draw, f, winPos, winSize, sizeMult, tremor, imgAlpha);
            }

            DrawEdgeVignette(
                draw,
                winPos,
                winSize,
                ChatVisuals.Hex(0x000000, 0.78f),
                MathF.Min(winSize.X, winSize.Y) * 0.24f
            );
            DrawCrimsonFlash(draw, winPos, winSize, flashElapsed, scale);
        }

        draw.PopClipRect();
    }

    public static void DrawTrueEndingOverlay(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        EasterEggRenderFrame? noAliceFrame,
        EasterEggRenderFrame? alice1Frame,
        EasterEggRenderFrame? alice2Frame,
        EasterEggRenderFrame? alice3Frame,
        float elapsed,
        float scale
    )
    {
        var max = winPos + winSize;
        draw.PushClipRect(winPos, max, true);

        if (elapsed < TrueEndingWhiteFadeEnd)
        {
            var bgT = Math.Clamp(elapsed / EndingFadeToBlackDuration, 0f, 1f);
            var bgAlpha = bgT * bgT * (3f - 2f * bgT);
            draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0x000000, bgAlpha)), 10f * scale);

            if (elapsed >= EndingFadeToBlackDuration && noAliceFrame is { } f)
            {
                var stageElapsed = elapsed - EndingFadeToBlackDuration;
                var amp = 5.5f * scale;
                var tremor = new Vector2(MathF.Sin(elapsed * 64f) * amp, MathF.Cos(elapsed * 79f) * amp);
                var imgAlpha = Math.Clamp(stageElapsed / 0.08f, 0f, 1f);
                DrawCenteredFrame(draw, f, winPos, winSize, 1.02f, tremor, imgAlpha);
                DrawCrimsonFlash(draw, winPos, winSize, stageElapsed, scale);
            }

            if (elapsed >= TrueEndingBlackHoldEnd)
            {
                var whiteT = Math.Clamp(
                    (elapsed - TrueEndingBlackHoldEnd) / (TrueEndingWhiteFadeEnd - TrueEndingBlackHoldEnd),
                    0f,
                    1f
                );
                var whiteAlpha = whiteT * whiteT * (3f - 2f * whiteT);
                draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0xFFFFFF, whiteAlpha)), 10f * scale);
            }
        }
        else
        {
            var exitFade =
                elapsed >= TrueEndingImage3End
                    ? 1f
                        - Math.Clamp(
                            (elapsed - TrueEndingImage3End) / (TrueEndingTotalDuration - TrueEndingImage3End),
                            0f,
                            1f
                        )
                    : 1f;
            var smoothExit = exitFade * exitFade * (3f - 2f * exitFade);
            draw.AddRectFilled(winPos, max, ChatVisuals.Color(ChatVisuals.Hex(0xFFFFFF, smoothExit)), 10f * scale);

            if (elapsed < TrueEndingImage1End && alice1Frame is { } f1)
            {
                var alpha = ComputeFadeWindow(elapsed, TrueEndingWhiteFadeEnd, TrueEndingImage1End, 0.42f, 0.38f);
                var p = Math.Clamp(
                    (elapsed - TrueEndingWhiteFadeEnd) / (TrueEndingImage1End - TrueEndingWhiteFadeEnd),
                    0f,
                    1f
                );
                var amp = (1.15f - 0.50f * p) * scale;
                var tremor = new Vector2(MathF.Sin(elapsed * 26f) * amp, MathF.Cos(elapsed * 31f) * amp);
                DrawCenteredFrame(draw, f1, winPos, winSize, 1.0f, tremor, alpha);
            }
            else if (elapsed < TrueEndingImage2End && alice2Frame is { } f2)
            {
                var alpha = ComputeFadeWindow(elapsed, TrueEndingImage1End, TrueEndingImage2End, 0.42f, 0.38f);
                var p = Math.Clamp(
                    (elapsed - TrueEndingImage1End) / (TrueEndingImage2End - TrueEndingImage1End),
                    0f,
                    1f
                );
                var amp = (0.48f - 0.36f * p) * scale;
                var tremor = new Vector2(MathF.Sin(elapsed * 18f) * amp, MathF.Cos(elapsed * 22f) * amp);
                DrawCenteredFrame(draw, f2, winPos, winSize, 1.0f, tremor, alpha);
            }
            else if (alice3Frame is { } f3)
            {
                var fadeIn = Math.Clamp((elapsed - TrueEndingImage2End) / 0.45f, 0f, 1f);
                var alpha = fadeIn * fadeIn * (3f - 2f * fadeIn) * smoothExit;
                DrawCenteredFrame(draw, f3, winPos, winSize, 1.0f, Vector2.Zero, alpha);
            }
        }

        draw.PopClipRect();
    }

    private static float ComputeFadeWindow(float elapsed, float start, float end, float fadeInDur, float fadeOutDur)
    {
        var inT = Math.Clamp((elapsed - start) / MathF.Max(0.01f, fadeInDur), 0f, 1f);
        var outT = Math.Clamp((end - elapsed) / MathF.Max(0.01f, fadeOutDur), 0f, 1f);
        var a = MathF.Min(inT, outT);
        return a * a * (3f - 2f * a);
    }

    private static void DrawCenteredFrame(
        ImDrawListPtr draw,
        EasterEggRenderFrame frame,
        Vector2 winPos,
        Vector2 winSize,
        float sizeMult,
        Vector2 offset,
        float alpha
    )
    {
        if (alpha <= 0.001f || frame.Wrap.Width == 0 || frame.Wrap.Height == 0)
            return;

        var imgW = (float)frame.Wrap.Width;
        var imgH = (float)frame.Wrap.Height;
        var fitScale = MathF.Min(winSize.X / imgW, winSize.Y / imgH);
        var drawSize = new Vector2(imgW, imgH) * (fitScale * sizeMult);
        var center = winPos + winSize * 0.5f + offset;
        var imgMin = center - drawSize * 0.5f;
        var imgMax = center + drawSize * 0.5f;
        var tint = ChatVisuals.Color(new Vector4(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f)));
        var halfTexel = new Vector2(0.5f / imgW, 0.5f / imgH);
        draw.AddImage(frame.Wrap.Handle, imgMin, imgMax, halfTexel, Vector2.One - halfTexel, tint);
    }
}
