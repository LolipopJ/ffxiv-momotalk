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
    private const float TagVisibleDuration = (float)ThemeEasterEggs.SpriteSwitchIntervalSeconds;
    private const float SpriteTransitionDuration = RevealTagDuration;

    private bool easterEggRevealActive;
    private float easterEggRevealElapsed;
    private float easterEggTagElapsed;
    private float easterEggSpriteElapsed;
    private string easterEggRevealPrevTitle = string.Empty;
    private Vector2 lastHeaderEggLogoPos;
    private float lastHeaderEggLogoSize;

    private bool IsEasterEggRevealBeforeLanding => easterEggRevealActive && easterEggRevealElapsed < RevealFlyEnd;

    private bool IsEasterEggRevealRefreshingText => easterEggRevealActive && easterEggRevealElapsed >= RevealFlyEnd;

    private bool IsEasterEggTagRevealStarted =>
        !easterEggRevealActive || easterEggRevealElapsed >= RevealFlyEnd + RevealTagDelay;

    private void ResetEasterEggSpriteTimer() => easterEggSpriteElapsed = 0f;

    private void ResetEasterEggCycleTimers()
    {
        easterEggTagElapsed = 0f;
        easterEggSpriteElapsed = 0f;
    }

    private void ResetEasterEggTagFadeTimer() => ResetEasterEggCycleTimers();

    private void StartEasterEggReveal(string previousTitle)
    {
        easterEggRevealActive = true;
        easterEggRevealElapsed = 0f;
        ResetEasterEggCycleTimers();
        easterEggRevealPrevTitle = previousTitle;
    }

    private void CancelEasterEggReveal(bool resetTagTimer = true)
    {
        easterEggRevealActive = false;
        easterEggRevealElapsed = 0f;
        easterEggRevealPrevTitle = string.Empty;
        if (resetTagTimer)
            ResetEasterEggCycleTimers();
    }

    private void UpdateEasterEggReveal(float dt)
    {
        var clampedDt = Math.Clamp(dt, 0f, 0.05f);
        var activeEgg = GetActiveEasterEgg();
        if (activeEgg is null)
        {
            if (easterEggRevealActive)
                CancelEasterEggReveal();
            ResetEasterEggCycleTimers();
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

        if (!IsAemeathOutOfHeader() && GetActiveEasterEggIconCount(activeEgg) > 1)
            easterEggSpriteElapsed += clampedDt;
        else
            easterEggSpriteElapsed = 0f;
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

        if (ShouldShowAliceSanTag())
            return 1f;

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
        if (!TryGetActiveEasterEggFrame(activeEgg, easterEggSpriteIndex, elapsed, out var frame))
            return;

        var draw = ImGui.GetForegroundDrawList();
        draw.PushClipRect(winPos, winPos + winSize, true);

        var previewStartSize = EasterEggPreviewSize * scale;
        var logoEndSize = lastHeaderEggLogoSize;
        var previewStartCenter = winPos + winSize * 0.5f;
        var logoEndCenter = lastHeaderEggLogoPos + new Vector2(logoEndSize * 0.5f);

        Vector2 previewCenter;
        float previewBoxSize;
        float scaleFactor;
        float alpha;

        if (easterEggRevealElapsed < RevealHoldDuration)
        {
            previewCenter = previewStartCenter;
            previewBoxSize = previewStartSize;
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
            var control = (previewStartCenter + logoEndCenter) * 0.5f + new Vector2(18f * scale, -28f * scale);
            var inv = 1f - u;
            previewCenter = inv * inv * previewStartCenter + 2f * inv * u * control + u * u * logoEndCenter;
            previewBoxSize = Lerp(previewStartSize, logoEndSize, u);
            scaleFactor = 1f;
            alpha = 1f;
        }

        DrawEasterEggFrame(
            draw,
            frame,
            previewCenter - new Vector2(previewBoxSize * 0.5f),
            previewBoxSize,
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
