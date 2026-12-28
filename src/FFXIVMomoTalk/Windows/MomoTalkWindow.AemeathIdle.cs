using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private double aemeathIdleSeconds;
    private AemeathIdleMode aemeathMode = AemeathIdleMode.Hidden;
    private Vector2 aemeathCenter;
    private Vector2 aemeathFlightStart;
    private Vector2 aemeathFlightControl;
    private Vector2 aemeathFlightEnd;
    private float aemeathFlightElapsed;
    private float aemeathFlightDuration;
    private float aemeathFlightWaveAmp;
    private float aemeathFlightWaveFreq;
    private float aemeathCurrentHeight;
    private float aemeathStartHeight;
    private float aemeathTargetHeight;
    private int aemeathClipRow = AemeathIdleTheme.RowActCool;
    private double aemeathClipElapsed;
    private float aemeathPoseRemaining;
    private int aemeathPoseChainRemaining;
    private Vector2 aemeathLastMousePos;
    private Vector2 aemeathLastWinPos;
    private Vector2 aemeathLastWinSize;
    private bool aemeathTrackingInitialized;
    private bool aemeathManualActive;
    private bool aemeathIconToggleRequested;
    private bool aemeathSpritePressTracking;
    private Vector2 aemeathSpritePressPos;
    private Vector2 aemeathLastHitMin;
    private Vector2 aemeathLastHitMax;
    private bool aemeathHasLastHitRect;

    private bool IsAemeathTalkActive() => GetActiveEasterEgg()?.Key == ThemeEasterEggs.AemeathKey;

    private bool IsAemeathOutOfHeader() => IsAemeathTalkActive() && aemeathMode != AemeathIdleMode.Hidden;

    private void RequestAemeathIconToggle()
    {
        if (IsAemeathTalkActive() && !windowCollapsed && !collapseTransitionActive)
            aemeathIconToggleRequested = true;
    }

    private void ResetAemeathIdleState()
    {
        aemeathIdleSeconds = 0.0;
        aemeathMode = AemeathIdleMode.Hidden;
        aemeathClipRow = AemeathIdleTheme.RowActCool;
        aemeathClipElapsed = 0.0;
        aemeathFlightElapsed = 0f;
        aemeathFlightDuration = 0f;
        aemeathPoseRemaining = 0f;
        aemeathPoseChainRemaining = 0;
        aemeathTrackingInitialized = false;
        aemeathManualActive = false;
        aemeathIconToggleRequested = false;
        aemeathSpritePressTracking = false;
        aemeathSpritePressPos = Vector2.Zero;
        aemeathHasLastHitRect = false;
    }

    private bool DetectAemeathWindowActivity(Vector2 winPos, Vector2 winSize)
    {
        var io = ImGui.GetIO();
        var mousePos = io.MousePos;
        if (!aemeathTrackingInitialized)
        {
            aemeathLastMousePos = mousePos;
            aemeathLastWinPos = winPos;
            aemeathLastWinSize = winSize;
            aemeathTrackingInitialized = true;
            return false;
        }

        var active = false;
        if ((winPos - aemeathLastWinPos).LengthSquared() > 1f || (winSize - aemeathLastWinSize).LengthSquared() > 1f)
            active = true;

        var hovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows);
        if (hovered)
        {
            if ((mousePos - aemeathLastMousePos).LengthSquared() > 4f)
                active = true;

            if (
                MathF.Abs(io.MouseWheel) > 0.01f
                || ImGui.IsMouseClicked(ImGuiMouseButton.Left)
                || ImGui.IsMouseClicked(ImGuiMouseButton.Right)
                || ImGui.IsMouseClicked(ImGuiMouseButton.Middle)
                || ImGui.IsMouseDown(ImGuiMouseButton.Left)
            )
                active = true;
        }

        if (
            ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows)
            && (io.InputQueueCharacters.Size > 0 || ImGui.IsAnyItemActive())
        )
            active = true;

        aemeathLastMousePos = mousePos;
        aemeathLastWinPos = winPos;
        aemeathLastWinSize = winSize;
        return active;
    }

    private Vector2 GetAemeathHeaderCenter(Vector2 winPos, float scale)
    {
        var size = lastHeaderEggLogoSize > 1f ? lastHeaderEggLogoSize : 28f * scale;
        var pos = lastHeaderEggLogoSize > 1f ? lastHeaderEggLogoPos : winPos + new Vector2(12f * scale, 10f * scale);
        return pos + new Vector2(size * 0.5f);
    }

    private void BeginAemeathLaunch(Vector2 winPos, Vector2 winSize, float headerH, float scale)
    {
        var headerSize = lastHeaderEggLogoSize > 1f ? lastHeaderEggLogoSize : 28f * scale;
        var startCenter = GetAemeathHeaderCenter(winPos, scale);
        var endCenter = winPos + new Vector2(winSize.X * 0.5f, headerH + (winSize.Y - headerH) * 0.5f);

        aemeathMode = AemeathIdleMode.Launching;
        aemeathCenter = startCenter;
        aemeathFlightStart = startCenter;
        aemeathFlightEnd = endCenter;
        aemeathFlightControl = (startCenter + endCenter) * 0.5f + new Vector2(12f * scale, -28f * scale);
        aemeathFlightElapsed = 0f;
        aemeathFlightDuration = AemeathIdleTheme.LaunchDuration;
        aemeathFlightWaveAmp = 0f;
        aemeathFlightWaveFreq = 0f;
        aemeathStartHeight = headerSize;
        aemeathCurrentHeight = headerSize;
        aemeathTargetHeight = AemeathIdleTheme.SpriteHeight * scale;
        aemeathClipRow = AemeathIdleTheme.GetFlightRow(endCenter.X >= startCenter.X);
        aemeathClipElapsed = 0.0;
    }

    private void BeginAemeathReturn(Vector2 winPos, float scale)
    {
        var headerSize = lastHeaderEggLogoSize > 1f ? lastHeaderEggLogoSize : 28f * scale;
        var endCenter = GetAemeathHeaderCenter(winPos, scale);

        aemeathMode = AemeathIdleMode.Returning;
        aemeathFlightStart = aemeathCenter;
        aemeathFlightEnd = endCenter;
        aemeathFlightControl = (aemeathCenter + endCenter) * 0.5f + new Vector2(-10f * scale, -22f * scale);
        aemeathFlightElapsed = 0f;
        aemeathFlightDuration = AemeathIdleTheme.ReturnDuration;
        aemeathFlightWaveAmp = 0f;
        aemeathFlightWaveFreq = 0f;
        aemeathStartHeight = aemeathCurrentHeight;
        aemeathTargetHeight = headerSize;
        aemeathClipRow = AemeathIdleTheme.GetFlightRow(endCenter.X >= aemeathCenter.X);
        aemeathClipElapsed = 0.0;
    }

    private void StartAemeathPoseChain()
    {
        aemeathPoseChainRemaining = AemeathIdleTheme.RollPoseChainCount(Random.Shared);
        StartNextAemeathPose();
    }

    private void StartNextAemeathPose()
    {
        aemeathMode = AemeathIdleMode.Posing;
        aemeathClipRow = AemeathIdleTheme.PickNextNonFlightRow(aemeathClipRow, Random.Shared);
        aemeathClipElapsed = 0.0;
        var clip = AemeathIdleTheme.GetClip(aemeathClipRow);
        var cycleSec = clip.FrameCount / MathF.Max(1f, clip.Fps);
        var cycles = 2.0f + (float)Random.Shared.NextDouble() * 1.8f;
        aemeathPoseRemaining = Math.Clamp(cycleSec * cycles, 2.2f, 4.5f);
        aemeathPoseChainRemaining = Math.Max(0, aemeathPoseChainRemaining - 1);
    }

    private static (float MinX, float MaxX, float MinY, float MaxY) ComputeAemeathBounds(
        Vector2 winPos,
        Vector2 winSize,
        float headerH,
        float scale
    )
    {
        var spriteH = AemeathIdleTheme.SpriteHeight * scale;
        var halfW = spriteH * AemeathIdleTheme.CellAspect * 0.5f;
        var halfH = spriteH * 0.5f;
        var marginX = AemeathIdleTheme.EdgeMargin * scale;
        var minX = winPos.X + marginX + halfW;
        var maxX = MathF.Max(minX, winPos.X + winSize.X - marginX - halfW);
        var minY = winPos.Y + headerH + 14f * scale + halfH;
        var maxY = MathF.Max(minY, winPos.Y + winSize.Y - AemeathIdleTheme.BottomMargin * scale - halfH);
        return (minX, maxX, minY, maxY);
    }

    private bool HandleAemeathSpriteClick(float scale)
    {
        if (
            !aemeathHasLastHitRect
            || aemeathMode is not (AemeathIdleMode.Launching or AemeathIdleMode.Flying or AemeathIdleMode.Posing)
            || easterEggIconPressTracking
            || ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup)
        )
        {
            aemeathSpritePressTracking = false;
            return false;
        }

        var io = ImGui.GetIO();
        var mousePos = io.MousePos;
        var inSprite =
            mousePos.X >= aemeathLastHitMin.X
            && mousePos.X <= aemeathLastHitMax.X
            && mousePos.Y >= aemeathLastHitMin.Y
            && mousePos.Y <= aemeathLastHitMax.Y;
        var inHeaderIcon =
            lastHeaderEggLogoSize > 1f
            && mousePos.X >= lastHeaderEggLogoPos.X
            && mousePos.X <= lastHeaderEggLogoPos.X + lastHeaderEggLogoSize
            && mousePos.Y >= lastHeaderEggLogoPos.Y
            && mousePos.Y <= lastHeaderEggLogoPos.Y + lastHeaderEggLogoSize;
        var threshold = 4f * scale;
        var thresholdSq = threshold * threshold;

        if (
            inSprite
            && !inHeaderIcon
            && ImGui.IsMouseClicked(ImGuiMouseButton.Left)
            && ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem)
        )
        {
            aemeathSpritePressTracking = true;
            aemeathSpritePressPos = mousePos;
        }

        if (!aemeathSpritePressTracking)
            return false;

        if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            if ((mousePos - aemeathSpritePressPos).LengthSquared() > thresholdSq)
                aemeathSpritePressTracking = false;
            return false;
        }

        var wasClick =
            ImGui.IsMouseReleased(ImGuiMouseButton.Left)
            && (mousePos - aemeathSpritePressPos).LengthSquared() <= thresholdSq;
        aemeathSpritePressTracking = false;
        return wasClick;
    }

    private void StartAemeathFlight(Vector2 winPos, Vector2 winSize, float headerH, float scale)
    {
        var spriteH = AemeathIdleTheme.SpriteHeight * scale;
        var (minX, maxX, minY, maxY) = ComputeAemeathBounds(winPos, winSize, headerH, scale);

        var targetX = minX + (float)Random.Shared.NextDouble() * (maxX - minX);
        var targetY = minY + (float)Random.Shared.NextDouble() * (maxY - minY);
        var spanX = maxX - minX;
        if (MathF.Abs(targetX - aemeathCenter.X) < spanX * 0.28f && spanX > 80f * scale)
        {
            targetX =
                aemeathCenter.X > (minX + maxX) * 0.5f
                    ? minX + (float)Random.Shared.NextDouble() * (spanX * 0.35f)
                    : maxX - (float)Random.Shared.NextDouble() * (spanX * 0.35f);
        }

        var endCenter = new Vector2(Math.Clamp(targetX, minX, maxX), Math.Clamp(targetY, minY, maxY));
        var dist = Vector2.Distance(aemeathCenter, endCenter);
        var speedRoll = Random.Shared.NextDouble();
        var speed = speedRoll switch
        {
            < 0.25 => 85f + (float)Random.Shared.NextDouble() * 25f, // leisurely float
            < 0.78 => 120f + (float)Random.Shared.NextDouble() * 35f, // normal cruise
            _ => 170f + (float)Random.Shared.NextDouble() * 35f, // playful dash
        };

        var arcSign = Random.Shared.Next(2) == 0 ? -1f : 1f;
        var arcHeight = (14f + (float)Random.Shared.NextDouble() * 26f) * scale * arcSign;
        var mid = (aemeathCenter + endCenter) * 0.5f;
        var control = new Vector2(mid.X, Math.Clamp(mid.Y + arcHeight, minY, maxY));

        aemeathMode = AemeathIdleMode.Flying;
        aemeathFlightStart = aemeathCenter;
        aemeathFlightEnd = endCenter;
        aemeathFlightControl = control;
        aemeathFlightElapsed = 0f;
        aemeathFlightDuration = Math.Clamp(dist / MathF.Max(1f, speed * scale), 0.75f, 3.2f);
        aemeathFlightWaveAmp = (3f + (float)Random.Shared.NextDouble() * 5f) * scale;
        aemeathFlightWaveFreq = 4.5f + (float)Random.Shared.NextDouble() * 3.5f;
        aemeathStartHeight = spriteH;
        aemeathCurrentHeight = spriteH;
        aemeathTargetHeight = spriteH;
        aemeathClipRow = AemeathIdleTheme.GetFlightRow(endCenter.X >= aemeathCenter.X);
        aemeathClipElapsed = 0.0;
    }

    private void UpdateAndDrawAemeathIdle(Vector2 winPos, Vector2 winSize, float headerH, float dt, float scale)
    {
        if (!IsAemeathTalkActive())
        {
            if (aemeathMode != AemeathIdleMode.Hidden)
                ResetAemeathIdleState();
            return;
        }

        dt = Math.Clamp(dt, 0f, 0.05f);

        var blocked =
            settingsOpen
            || IsStaticModalOpen
            || playingIntro
            || easterEggRevealActive
            || IsEdgeDockHiddenOrTransitioning;
        if (blocked)
        {
            aemeathIdleSeconds = 0.0;
            if (aemeathMode != AemeathIdleMode.Hidden)
                aemeathMode = AemeathIdleMode.Hidden;
            aemeathManualActive = false;
            aemeathIconToggleRequested = false;
            aemeathSpritePressTracking = false;
            aemeathHasLastHitRect = false;
            aemeathTrackingInitialized = false;
            return;
        }

        var wasTracking = aemeathTrackingInitialized;
        var prevWinPos = aemeathLastWinPos;
        var prevWinSize = aemeathLastWinSize;
        var hasActivity = DetectAemeathWindowActivity(winPos, winSize);

        if (wasTracking && aemeathMode != AemeathIdleMode.Hidden)
        {
            var winDelta = winPos - prevWinPos;
            if (winDelta.LengthSquared() > 0.0001f)
            {
                aemeathCenter += winDelta;
                aemeathFlightStart += winDelta;
                aemeathFlightControl += winDelta;
                aemeathFlightEnd += winDelta;
                if (aemeathHasLastHitRect)
                {
                    aemeathLastHitMin += winDelta;
                    aemeathLastHitMax += winDelta;
                }
            }

            if ((winSize - prevWinSize).LengthSquared() > 1f && aemeathMode == AemeathIdleMode.Flying)
            {
                var (minX, maxX, minY, maxY) = ComputeAemeathBounds(winPos, winSize, headerH, scale);
                aemeathFlightEnd = new Vector2(
                    Math.Clamp(aemeathFlightEnd.X, minX, maxX),
                    Math.Clamp(aemeathFlightEnd.Y, minY, maxY)
                );
                aemeathFlightControl = new Vector2(
                    Math.Clamp(aemeathFlightControl.X, minX, maxX),
                    Math.Clamp(aemeathFlightControl.Y, minY, maxY)
                );
            }
        }

        if (aemeathIconToggleRequested)
        {
            aemeathIconToggleRequested = false;
            if (aemeathMode == AemeathIdleMode.Hidden)
            {
                aemeathManualActive = true;
                aemeathIdleSeconds = 0.0;
                aemeathSpritePressTracking = false;
                aemeathHasLastHitRect = false;
                BeginAemeathLaunch(winPos, winSize, headerH, scale);
            }
            else if (aemeathMode is AemeathIdleMode.Launching or AemeathIdleMode.Flying or AemeathIdleMode.Posing)
            {
                aemeathManualActive = false;
                aemeathIdleSeconds = 0.0;
                aemeathSpritePressTracking = false;
                aemeathHasLastHitRect = false;
                BeginAemeathReturn(winPos, scale);
            }
        }
        else if (HandleAemeathSpriteClick(scale))
        {
            aemeathManualActive = false;
            aemeathIdleSeconds = 0.0;
            aemeathHasLastHitRect = false;
            BeginAemeathReturn(winPos, scale);
        }

        if (aemeathManualActive)
        {
            aemeathIdleSeconds = 0.0;
        }
        else if (hasActivity)
        {
            aemeathIdleSeconds = 0.0;
            if (aemeathMode is AemeathIdleMode.Launching or AemeathIdleMode.Flying or AemeathIdleMode.Posing)
            {
                aemeathHasLastHitRect = false;
                easterEggIconPressTracking = false;
                BeginAemeathReturn(winPos, scale);
            }
        }
        else if (aemeathMode != AemeathIdleMode.Returning)
        {
            aemeathIdleSeconds += dt;
        }

        if (aemeathMode == AemeathIdleMode.Hidden)
        {
            if (aemeathIdleSeconds >= AemeathIdleTheme.IdleTriggerSeconds)
                BeginAemeathLaunch(winPos, winSize, headerH, scale);
            else
                return;
        }

        aemeathClipElapsed += dt;
        var drawOffset = Vector2.Zero;

        if (aemeathMode is AemeathIdleMode.Launching or AemeathIdleMode.Flying or AemeathIdleMode.Returning)
        {
            aemeathFlightElapsed += dt;
            var rawT =
                aemeathFlightDuration > 0.001f ? Math.Clamp(aemeathFlightElapsed / aemeathFlightDuration, 0f, 1f) : 1f;
            var u = aemeathMode == AemeathIdleMode.Launching ? 1f - MathF.Pow(1f - rawT, 3f) : EaseInOutCubic(rawT);
            var inv = 1f - u;
            aemeathCenter =
                inv * inv * aemeathFlightStart + 2f * inv * u * aemeathFlightControl + u * u * aemeathFlightEnd;
            aemeathCurrentHeight = Lerp(aemeathStartHeight, aemeathTargetHeight, u);

            if (aemeathMode == AemeathIdleMode.Flying && aemeathFlightWaveAmp > 0.01f)
            {
                var envelope = MathF.Sin(rawT * MathF.PI);
                drawOffset.Y =
                    MathF.Sin(aemeathFlightElapsed * aemeathFlightWaveFreq) * aemeathFlightWaveAmp * envelope;
            }

            if (rawT >= 1f)
            {
                aemeathCenter = aemeathFlightEnd;
                aemeathCurrentHeight = aemeathTargetHeight;
                if (aemeathMode == AemeathIdleMode.Returning)
                {
                    aemeathMode = AemeathIdleMode.Hidden;
                    aemeathManualActive = false;
                    aemeathIdleSeconds = 0.0;
                    aemeathHasLastHitRect = false;
                    aemeathSpritePressTracking = false;
                    ResetEasterEggSpriteTimer();
                    return;
                }

                StartAemeathPoseChain();
            }
        }
        else if (aemeathMode == AemeathIdleMode.Posing)
        {
            var spriteH = AemeathIdleTheme.SpriteHeight * scale;
            var (minX, maxX, minY, maxY) = ComputeAemeathBounds(winPos, winSize, headerH, scale);
            aemeathCenter = new Vector2(
                Math.Clamp(aemeathCenter.X, minX, maxX),
                Math.Clamp(aemeathCenter.Y, minY, maxY)
            );
            aemeathCurrentHeight = spriteH;
            drawOffset = AemeathIdleTheme.GetPoseVisualOffset(aemeathClipRow, aemeathClipElapsed, scale);

            aemeathPoseRemaining -= dt;
            if (aemeathPoseRemaining <= 0f)
            {
                if (aemeathPoseChainRemaining > 0)
                    StartNextAemeathPose();
                else
                    StartAemeathFlight(winPos, winSize, headerH, scale);
            }
        }

        if (
            !easterEggTextures.TryGetStaticTexture(ThemeEasterEggs.AemeathSpriteSheetResourceName, out var sheetWrap)
            || sheetWrap is null
        )
        {
            aemeathHasLastHitRect = false;
            return;
        }

        var clip = AemeathIdleTheme.GetClip(aemeathClipRow);
        var frameIdx = AemeathIdleTheme.GetFrameIndex(clip, aemeathClipElapsed);
        var (uv0, uv1) = AemeathIdleTheme.GetFrameUv(
            clip.Row,
            frameIdx,
            flipHorizontal: false,
            sheetWrap.Width,
            sheetWrap.Height
        );

        var drawH = aemeathCurrentHeight;
        var drawW = drawH * AemeathIdleTheme.CellAspect;
        var center = aemeathCenter + drawOffset;
        var posMin = center - new Vector2(drawW * 0.5f, drawH * 0.5f);
        var posMax = center + new Vector2(drawW * 0.5f, drawH * 0.5f);

        var isHeaderTransition = aemeathMode is AemeathIdleMode.Launching or AemeathIdleMode.Returning;
        var draw = ImGui.GetForegroundDrawList();
        var clipMin = isHeaderTransition ? winPos : new Vector2(winPos.X, winPos.Y + headerH);
        var clipMax = winPos + winSize;
        if (aemeathMode is AemeathIdleMode.Launching or AemeathIdleMode.Flying or AemeathIdleMode.Posing)
        {
            var (hitMin, hitMax) = AemeathIdleTheme.GetSpriteHitRect(posMin, posMax, clip.Row, 6f * scale);
            aemeathLastHitMin = Vector2.Clamp(hitMin, clipMin, clipMax);
            aemeathLastHitMax = Vector2.Clamp(hitMax, clipMin, clipMax);
            aemeathHasLastHitRect =
                aemeathLastHitMax.X > aemeathLastHitMin.X && aemeathLastHitMax.Y > aemeathLastHitMin.Y;
        }
        else
        {
            aemeathHasLastHitRect = false;
        }
        draw.PushClipRect(clipMin, clipMax, true);
        draw.AddImage(sheetWrap.Handle, posMin, posMax, uv0, uv1, ChatVisuals.Color(ChatVisuals.White));
        draw.PopClipRect();
    }
}
