using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const float EasterEggPreviewSize = 100f;
    private const float RevealPopInDuration = 0.22f;
    private const float RevealHoldDuration = 1.0f;
    private const float RevealFlyDuration = 0.48f;
    private const float RevealFlyEnd = RevealHoldDuration + RevealFlyDuration;
    private const float RevealLandingPopDuration = 0.18f;
    private const float RevealTitleDuration = 0.30f;
    private const float RevealTagDelay = 0.08f;
    private const float RevealTagDuration = 0.30f;
    private const float RevealTotalDuration = RevealFlyEnd + RevealTagDelay + RevealTagDuration + 0.06f;
    private const float TagVisibleDuration = 10.0f;

    private bool easterEggRevealActive;
    private float easterEggRevealElapsed;
    private float easterEggTagElapsed;
    private string easterEggRevealPrevTitle = string.Empty;
    private Vector2 lastHeaderEggLogoPos;
    private float lastHeaderEggLogoSize;

    private bool IsEasterEggRevealBeforeLanding => easterEggRevealActive && easterEggRevealElapsed < RevealFlyEnd;

    private bool IsEasterEggRevealRefreshingText => easterEggRevealActive && easterEggRevealElapsed >= RevealFlyEnd;

    private void StartEasterEggReveal(string previousTitle)
    {
        easterEggRevealActive = true;
        easterEggRevealElapsed = 0f;
        easterEggTagElapsed = 0f;
        easterEggRevealPrevTitle = previousTitle;
    }

    private void CancelEasterEggReveal(bool resetTagTimer = true)
    {
        easterEggRevealActive = false;
        easterEggRevealElapsed = 0f;
        easterEggRevealPrevTitle = string.Empty;
        if (resetTagTimer)
            easterEggTagElapsed = 0f;
    }

    private void UpdateEasterEggReveal(float dt)
    {
        var clampedDt = Math.Clamp(dt, 0f, 0.05f);
        if (GetActiveEasterEgg() is null)
        {
            if (easterEggRevealActive)
                CancelEasterEggReveal();
            easterEggTagElapsed = 0f;
            return;
        }

        if (easterEggRevealActive)
        {
            easterEggRevealElapsed += clampedDt;
            if (easterEggRevealElapsed >= RevealTotalDuration)
                CancelEasterEggReveal(resetTagTimer: true);
            return;
        }

        if (easterEggTagElapsed < TagVisibleDuration + RevealTagDuration)
            easterEggTagElapsed += clampedDt;
    }

    private float GetEasterEggLandingPopScale()
    {
        if (!IsEasterEggRevealRefreshingText)
            return 1f;

        var t = Math.Clamp((easterEggRevealElapsed - RevealFlyEnd) / RevealLandingPopDuration, 0f, 1f);
        return 1f + MathF.Sin(t * MathF.PI) * 0.12f * (1f - t * 0.4f);
    }

    private float GetEasterEggRevealTitleProgress()
    {
        if (!easterEggRevealActive)
            return 1f;
        if (easterEggRevealElapsed < RevealFlyEnd)
            return 0f;

        var t = Math.Clamp((easterEggRevealElapsed - RevealFlyEnd) / RevealTitleDuration, 0f, 1f);
        return ThemeMascotRenderer.SmoothStep(t);
    }

    private float GetEasterEggRevealTagProgress()
    {
        if (easterEggRevealActive)
        {
            var start = RevealFlyEnd + RevealTagDelay;
            if (easterEggRevealElapsed < start)
                return 0f;

            var t = Math.Clamp((easterEggRevealElapsed - start) / RevealTagDuration, 0f, 1f);
            return ThemeMascotRenderer.SmoothStep(t);
        }

        if (easterEggTagElapsed <= TagVisibleDuration)
            return 1f;

        var outT = Math.Clamp((easterEggTagElapsed - TagVisibleDuration) / RevealTagDuration, 0f, 1f);
        return 1f - ThemeMascotRenderer.SmoothStep(outT);
    }

    private void DrawEasterEggRevealOverlay(Vector2 winPos, Vector2 winSize, float scale)
    {
        if (!IsEasterEggRevealBeforeLanding || lastHeaderEggLogoSize <= 0f)
            return;

        var activeEgg = GetActiveEasterEgg();
        if (activeEgg is null)
            return;

        var elapsed = easterEggAnimTimer.Elapsed.TotalSeconds;
        if (!easterEggTextures.TryGetFrame(activeEgg, easterEggSpriteIndex, elapsed, out var frame))
            return;

        var startSize = EasterEggPreviewSize * scale;
        var endSize = lastHeaderEggLogoSize;
        var startCenter = winPos + winSize * 0.5f;
        var endCenter = lastHeaderEggLogoPos + new Vector2(endSize * 0.5f);

        Vector2 center;
        float boxSize;
        float scaleFactor;
        float alpha;

        if (easterEggRevealElapsed < RevealHoldDuration)
        {
            center = startCenter;
            boxSize = startSize;
            var popT = Math.Clamp(easterEggRevealElapsed / RevealPopInDuration, 0f, 1f);
            var eased = ThemeMascotRenderer.SmoothStep(popT);
            var pop = ThemeMascotRenderer.EvaluatePopScale(popT);
            scaleFactor = 0.68f + 0.32f * pop;
            alpha = eased;
        }
        else
        {
            var flyT = Math.Clamp((easterEggRevealElapsed - RevealHoldDuration) / RevealFlyDuration, 0f, 1f);
            var u = EaseInOutCubic(flyT);
            var control = (startCenter + endCenter) * 0.5f + new Vector2(18f * scale, -28f * scale);
            var inv = 1f - u;
            center = inv * inv * startCenter + 2f * inv * u * control + u * u * endCenter;
            boxSize = Lerp(startSize, endSize, u);
            scaleFactor = 1f;
            alpha = 1f;
        }

        var draw = ImGui.GetForegroundDrawList();
        draw.PushClipRect(winPos, winPos + winSize, true);
        DrawEasterEggFrame(
            draw,
            frame,
            center - new Vector2(boxSize * 0.5f),
            boxSize,
            scaleFactor,
            Vector2.Zero,
            alpha
        );
        draw.PopClipRect();
    }

    private static float EaseInOutCubic(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
}
