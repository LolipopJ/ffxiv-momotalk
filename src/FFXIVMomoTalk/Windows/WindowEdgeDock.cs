using System.Numerics;

namespace FFXIVMomoTalk.Windows;

internal enum EdgeDockTarget
{
    None,
    Top,
    Right,
    Bottom,
    Left,
    TopRight,
    BottomRight,
    BottomLeft,
    TopLeft,
}

internal enum EdgeDockState
{
    Free,
    DockedShown,
    Hiding,
    DockedHidden,
    Showing,
}

internal readonly record struct DockRect(Vector2 Min, Vector2 Max)
{
    public float Width => Max.X - Min.X;

    public float Height => Max.Y - Min.Y;

    public Vector2 Center => (Min + Max) * 0.5f;

    public bool Contains(Vector2 point) => point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y;
}

internal sealed class WindowEdgeDock
{
    public const float DefaultSnapThreshold = 18f;
    public const float RestoreSnapThreshold = 4f;
    public const float HideGraceSeconds = 0.26f;
    public const float WakeHoverConfirmSeconds = 0.08f;
    public const float SlideDurationSeconds = 0.22f;
    public const float SnapDurationSeconds = 0.14f;
    public const float HandleHoverFadeSeconds = 0.12f;
    public const float HiddenViewportMargin = 4f;
    public const float HandleLength = 84f;
    public const float HandleBaseThickness = 6f;
    public const float HandleHoverThickness = 8f;
    public const float HandleWakeLengthPad = 16f;
    public const float HandleWakeDepth = 12f;
    public const float EdgeOuterTolerance = 2f;
    public const float CornerBaseWing = 28f;
    public const float CornerHoverWing = 32f;
    public const float CornerWakeSize = 36f;
    public const float DragPreviewCornerWing = 44f;

    private float slideStartProgress;
    private float slideTargetProgress;
    private float slideElapsed;
    private float slideDuration;
    private float leaveGraceElapsed;
    private float wakeHoverElapsed;
    private bool snapActive;
    private Vector2 snapStartPos;
    private float snapElapsed;
    private bool manualHideBypassBlocked;

    public EdgeDockTarget Target { get; private set; } = EdgeDockTarget.None;

    public EdgeDockState State { get; private set; } = EdgeDockState.Free;

    public float AnchorRatio { get; private set; }

    public float HideProgress { get; private set; }

    public bool AwaitingArm { get; private set; }

    public float HandleHoverProgress { get; private set; }

    public bool IsDocked => State != EdgeDockState.Free;

    public bool IsHidden => State == EdgeDockState.DockedHidden;

    public bool IsHiddenOrTransitioning =>
        State is EdgeDockState.Hiding or EdgeDockState.DockedHidden or EdgeDockState.Showing;

    public bool IsSnapActive => snapActive;

    public bool UndockAfterShow { get; private set; }

    public static bool IsCorner(EdgeDockTarget target) =>
        target
            is EdgeDockTarget.TopRight
                or EdgeDockTarget.BottomRight
                or EdgeDockTarget.BottomLeft
                or EdgeDockTarget.TopLeft;

    public static bool IsBottomAnchored(EdgeDockTarget target) =>
        target is EdgeDockTarget.Bottom or EdgeDockTarget.BottomLeft or EdgeDockTarget.BottomRight;

    public static bool IsPointInsideRect(Vector2 point, Vector2 rectPos, Vector2 rectSize) =>
        point.X >= rectPos.X
        && point.X <= rectPos.X + rectSize.X
        && point.Y >= rectPos.Y
        && point.Y <= rectPos.Y + rectSize.Y;

    public static float EaseOutCubic(float t)
    {
        var clamped = Math.Clamp(t, 0f, 1f);
        return 1f - MathF.Pow(1f - clamped, 3f);
    }

    public static EdgeDockTarget ResolveTarget(
        Vector2 winPos,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float threshold = DefaultSnapThreshold
    )
    {
        if (winSize.X <= 0f || winSize.Y <= 0f || viewportSize.X <= 0f || viewportSize.Y <= 0f)
            return EdgeDockTarget.None;

        var vpLeft = viewportPos.X;
        var vpTop = viewportPos.Y;
        var vpRight = vpLeft + viewportSize.X;
        var vpBottom = vpTop + viewportSize.Y;

        if (
            winPos.X >= vpRight
            || winPos.X + winSize.X <= vpLeft
            || winPos.Y >= vpBottom
            || winPos.Y + winSize.Y <= vpTop
        )
            return EdgeDockTarget.None;

        var distTop = winPos.Y - vpTop;
        var distRight = vpRight - (winPos.X + winSize.X);
        var distBottom = vpBottom - (winPos.Y + winSize.Y);
        var distLeft = winPos.X - vpLeft;

        var hitTop = distTop <= threshold;
        var hitRight = distRight <= threshold;
        var hitBottom = distBottom <= threshold;
        var hitLeft = distLeft <= threshold;

        // Priority 1: Corners (TR > BR > BL > TL) covering adjacent pairs, all 3-edge and 4-edge combinations.
        if (hitTop && hitRight)
            return EdgeDockTarget.TopRight;
        if (hitBottom && hitRight)
            return EdgeDockTarget.BottomRight;
        if (hitBottom && hitLeft)
            return EdgeDockTarget.BottomLeft;
        if (hitTop && hitLeft)
            return EdgeDockTarget.TopLeft;

        // Priority 2: Single and opposite-pair fallback (T > R > B > L).
        if (hitTop)
            return EdgeDockTarget.Top;
        if (hitRight)
            return EdgeDockTarget.Right;
        if (hitBottom)
            return EdgeDockTarget.Bottom;
        if (hitLeft)
            return EdgeDockTarget.Left;

        return EdgeDockTarget.None;
    }

    public static float ComputeAnchorRatio(
        EdgeDockTarget target,
        Vector2 winPos,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize
    )
    {
        switch (target)
        {
            case EdgeDockTarget.Top:
            case EdgeDockTarget.Bottom:
            {
                var availX = MathF.Max(0f, viewportSize.X - winSize.X);
                return availX > 0.001f ? Math.Clamp((winPos.X - viewportPos.X) / availX, 0f, 1f) : 0f;
            }
            case EdgeDockTarget.Left:
            case EdgeDockTarget.Right:
            {
                return viewportSize.Y > 0.001f ? Math.Clamp((winPos.Y - viewportPos.Y) / viewportSize.Y, 0f, 1f) : 0f;
            }
            default:
                return 0f;
        }
    }

    public static Vector2 ComputeShownPos(
        EdgeDockTarget target,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float anchorRatio
    )
    {
        var vpLeft = viewportPos.X;
        var vpTop = viewportPos.Y;
        var vpRight = vpLeft + viewportSize.X;
        var vpBottom = vpTop + viewportSize.Y;
        var availX = MathF.Max(0f, viewportSize.X - winSize.X);
        var availY = MathF.Max(0f, viewportSize.Y - winSize.Y);
        var ratio = Math.Clamp(anchorRatio, 0f, 1f);

        return target switch
        {
            EdgeDockTarget.Top => new Vector2(vpLeft + availX * ratio, vpTop),
            EdgeDockTarget.Right => new Vector2(
                vpRight - winSize.X,
                vpTop + Math.Clamp(viewportSize.Y * ratio, 0f, availY)
            ),
            EdgeDockTarget.Bottom => new Vector2(vpLeft + availX * ratio, vpBottom - winSize.Y),
            EdgeDockTarget.Left => new Vector2(vpLeft, vpTop + Math.Clamp(viewportSize.Y * ratio, 0f, availY)),
            EdgeDockTarget.TopRight => new Vector2(vpRight - winSize.X, vpTop),
            EdgeDockTarget.BottomRight => new Vector2(vpRight - winSize.X, vpBottom - winSize.Y),
            EdgeDockTarget.BottomLeft => new Vector2(vpLeft, vpBottom - winSize.Y),
            EdgeDockTarget.TopLeft => new Vector2(vpLeft, vpTop),
            _ => viewportPos,
        };
    }

    public static Vector2 ComputeHiddenPos(
        EdgeDockTarget target,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float anchorRatio,
        float hiddenMargin = HiddenViewportMargin
    )
    {
        var shown = ComputeShownPos(target, winSize, viewportPos, viewportSize, anchorRatio);
        var vpLeft = viewportPos.X;
        var vpTop = viewportPos.Y;
        var vpRight = vpLeft + viewportSize.X;
        var vpBottom = vpTop + viewportSize.Y;
        var m = MathF.Max(0f, hiddenMargin);

        return target switch
        {
            EdgeDockTarget.Top => new Vector2(shown.X, vpTop - winSize.Y - m),
            EdgeDockTarget.Right => new Vector2(vpRight + m, shown.Y),
            EdgeDockTarget.Bottom => new Vector2(shown.X, vpBottom + m),
            EdgeDockTarget.Left => new Vector2(vpLeft - winSize.X - m, shown.Y),
            EdgeDockTarget.TopRight => new Vector2(vpRight + m, vpTop - winSize.Y - m),
            EdgeDockTarget.BottomRight => new Vector2(vpRight + m, vpBottom + m),
            EdgeDockTarget.BottomLeft => new Vector2(vpLeft - winSize.X - m, vpBottom + m),
            EdgeDockTarget.TopLeft => new Vector2(vpLeft - winSize.X - m, vpTop - winSize.Y - m),
            _ => shown,
        };
    }

    public static DockRect ComputeHandleRect(
        EdgeDockTarget target,
        Vector2 shownPos,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float scale = 1f,
        float hoverProgress = 0f
    )
    {
        var s = MathF.Max(0.5f, scale);
        var h = Math.Clamp(hoverProgress, 0f, 1f);
        var thickness = Lerp(HandleBaseThickness, HandleHoverThickness, h) * s;
        var vpLeft = viewportPos.X;
        var vpTop = viewportPos.Y;
        var vpRight = vpLeft + viewportSize.X;
        var vpBottom = vpTop + viewportSize.Y;
        var pad = 8f * s;

        switch (target)
        {
            case EdgeDockTarget.Top:
            case EdgeDockTarget.Bottom:
            {
                var maxLen = MathF.Max(24f * s, viewportSize.X - pad * 2f);
                var len = MathF.Min(HandleLength * s, maxLen);
                var centerX = shownPos.X + winSize.X * 0.5f;
                var minX = Math.Clamp(centerX - len * 0.5f, vpLeft + pad, MathF.Max(vpLeft + pad, vpRight - pad - len));
                var minY = target == EdgeDockTarget.Top ? vpTop : vpBottom - thickness;
                return new DockRect(new Vector2(minX, minY), new Vector2(minX + len, minY + thickness));
            }
            case EdgeDockTarget.Left:
            case EdgeDockTarget.Right:
            {
                var maxLen = MathF.Max(24f * s, viewportSize.Y - pad * 2f);
                var len = MathF.Min(HandleLength * s, maxLen);
                var centerY = shownPos.Y + winSize.Y * 0.5f;
                var minY = Math.Clamp(centerY - len * 0.5f, vpTop + pad, MathF.Max(vpTop + pad, vpBottom - pad - len));
                var minX = target == EdgeDockTarget.Left ? vpLeft : vpRight - thickness;
                return new DockRect(new Vector2(minX, minY), new Vector2(minX + thickness, minY + len));
            }
            case EdgeDockTarget.TopRight:
            {
                var wing = Lerp(CornerBaseWing, CornerHoverWing, h) * s;
                return new DockRect(new Vector2(vpRight - wing, vpTop), new Vector2(vpRight, vpTop + wing));
            }
            case EdgeDockTarget.BottomRight:
            {
                var wing = Lerp(CornerBaseWing, CornerHoverWing, h) * s;
                return new DockRect(new Vector2(vpRight - wing, vpBottom - wing), new Vector2(vpRight, vpBottom));
            }
            case EdgeDockTarget.BottomLeft:
            {
                var wing = Lerp(CornerBaseWing, CornerHoverWing, h) * s;
                return new DockRect(new Vector2(vpLeft, vpBottom - wing), new Vector2(vpLeft + wing, vpBottom));
            }
            case EdgeDockTarget.TopLeft:
            {
                var wing = Lerp(CornerBaseWing, CornerHoverWing, h) * s;
                return new DockRect(new Vector2(vpLeft, vpTop), new Vector2(vpLeft + wing, vpTop + wing));
            }
            default:
                return default;
        }
    }

    public static (DockRect HorizontalArm, DockRect VerticalArm) ComputeCornerArms(
        EdgeDockTarget target,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float scale = 1f,
        float hoverProgress = 0f
    )
    {
        var s = MathF.Max(0.5f, scale);
        var h = Math.Clamp(hoverProgress, 0f, 1f);
        var wing = Lerp(CornerBaseWing, CornerHoverWing, h) * s;
        var thickness = Lerp(HandleBaseThickness, HandleHoverThickness, h) * s;
        var vpLeft = viewportPos.X;
        var vpTop = viewportPos.Y;
        var vpRight = vpLeft + viewportSize.X;
        var vpBottom = vpTop + viewportSize.Y;

        return target switch
        {
            EdgeDockTarget.TopRight => (
                new DockRect(new Vector2(vpRight - wing, vpTop), new Vector2(vpRight, vpTop + thickness)),
                new DockRect(new Vector2(vpRight - thickness, vpTop), new Vector2(vpRight, vpTop + wing))
            ),
            EdgeDockTarget.BottomRight => (
                new DockRect(new Vector2(vpRight - wing, vpBottom - thickness), new Vector2(vpRight, vpBottom)),
                new DockRect(new Vector2(vpRight - thickness, vpBottom - wing), new Vector2(vpRight, vpBottom))
            ),
            EdgeDockTarget.BottomLeft => (
                new DockRect(new Vector2(vpLeft, vpBottom - thickness), new Vector2(vpLeft + wing, vpBottom)),
                new DockRect(new Vector2(vpLeft, vpBottom - wing), new Vector2(vpLeft + thickness, vpBottom))
            ),
            EdgeDockTarget.TopLeft => (
                new DockRect(new Vector2(vpLeft, vpTop), new Vector2(vpLeft + wing, vpTop + thickness)),
                new DockRect(new Vector2(vpLeft, vpTop), new Vector2(vpLeft + thickness, vpTop + wing))
            ),
            _ => (default, default),
        };
    }

    public static DockRect ComputeWakeZone(
        EdgeDockTarget target,
        Vector2 shownPos,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float scale = 1f
    )
    {
        var s = MathF.Max(0.5f, scale);
        var vpLeft = viewportPos.X;
        var vpTop = viewportPos.Y;
        var vpRight = vpLeft + viewportSize.X;
        var vpBottom = vpTop + viewportSize.Y;
        var outer = EdgeOuterTolerance * s;

        if (IsCorner(target))
        {
            var size = CornerWakeSize * s;
            return target switch
            {
                EdgeDockTarget.TopRight => new DockRect(
                    new Vector2(vpRight - size, vpTop - outer),
                    new Vector2(vpRight + outer, vpTop + size)
                ),
                EdgeDockTarget.BottomRight => new DockRect(
                    new Vector2(vpRight - size, vpBottom - size),
                    new Vector2(vpRight + outer, vpBottom + outer)
                ),
                EdgeDockTarget.BottomLeft => new DockRect(
                    new Vector2(vpLeft - outer, vpBottom - size),
                    new Vector2(vpLeft + size, vpBottom + outer)
                ),
                EdgeDockTarget.TopLeft => new DockRect(
                    new Vector2(vpLeft - outer, vpTop - outer),
                    new Vector2(vpLeft + size, vpTop + size)
                ),
                _ => default,
            };
        }

        var handle = ComputeHandleRect(target, shownPos, winSize, viewportPos, viewportSize, s, hoverProgress: 0f);
        var lenPad = HandleWakeLengthPad * s;
        var depth = HandleWakeDepth * s;

        return target switch
        {
            EdgeDockTarget.Top => new DockRect(
                new Vector2(handle.Min.X - lenPad, vpTop - outer),
                new Vector2(handle.Max.X + lenPad, vpTop + depth)
            ),
            EdgeDockTarget.Bottom => new DockRect(
                new Vector2(handle.Min.X - lenPad, vpBottom - depth),
                new Vector2(handle.Max.X + lenPad, vpBottom + outer)
            ),
            EdgeDockTarget.Left => new DockRect(
                new Vector2(vpLeft - outer, handle.Min.Y - lenPad),
                new Vector2(vpLeft + depth, handle.Max.Y + lenPad)
            ),
            EdgeDockTarget.Right => new DockRect(
                new Vector2(vpRight - depth, handle.Min.Y - lenPad),
                new Vector2(vpRight + outer, handle.Max.Y + lenPad)
            ),
            _ => default,
        };
    }

    public static bool ClampToViewportIfOutOfBounds(
        Vector2 winPos,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        out Vector2 clampedPos
    )
    {
        var vpLeft = viewportPos.X;
        var vpTop = viewportPos.Y;
        var vpRight = vpLeft + viewportSize.X;
        var vpBottom = vpTop + viewportSize.Y;

        var overlapLeft = MathF.Max(winPos.X, vpLeft);
        var overlapTop = MathF.Max(winPos.Y, vpTop);
        var overlapRight = MathF.Min(winPos.X + winSize.X, vpRight);
        var overlapBottom = MathF.Min(winPos.Y + winSize.Y, vpBottom);

        var visW = MathF.Max(0f, overlapRight - overlapLeft);
        var visH = MathF.Max(0f, overlapBottom - overlapTop);

        var minVisW = MathF.Min(winSize.X, MathF.Max(80f, winSize.X * 0.25f));
        var minVisH = MathF.Min(winSize.Y, MathF.Max(46f, winSize.Y * 0.25f));

        if (visW >= minVisW && visH >= minVisH)
        {
            clampedPos = winPos;
            return false;
        }

        var maxX = MathF.Max(vpLeft, vpRight - winSize.X);
        var maxY = MathF.Max(vpTop, vpBottom - winSize.Y);
        clampedPos = new Vector2(Math.Clamp(winPos.X, vpLeft, maxX), Math.Clamp(winPos.Y, vpTop, maxY));
        return true;
    }

    public EdgeDockTarget DockFromDragRelease(
        Vector2 winPos,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float threshold,
        bool enabled,
        bool allowSnap = true
    )
    {
        if (!enabled || !allowSnap)
        {
            UndockImmediate();
            return EdgeDockTarget.None;
        }

        var resolved = ResolveTarget(winPos, winSize, viewportPos, viewportSize, threshold);
        if (resolved == EdgeDockTarget.None)
        {
            UndockImmediate();
            return EdgeDockTarget.None;
        }

        Target = resolved;
        AnchorRatio = ComputeAnchorRatio(resolved, winPos, winSize, viewportPos, viewportSize);
        State = EdgeDockState.DockedShown;
        HideProgress = 0f;
        AwaitingArm = false;
        UndockAfterShow = false;
        manualHideBypassBlocked = false;
        leaveGraceElapsed = 0f;
        wakeHoverElapsed = 0f;
        HandleHoverProgress = 0f;
        snapActive = true;
        snapStartPos = winPos;
        snapElapsed = 0f;
        return resolved;
    }

    public EdgeDockTarget DockFromRestoredBounds(
        Vector2 winPos,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float threshold,
        bool enabled
    )
    {
        if (!enabled)
            return EdgeDockTarget.None;

        var resolved = ResolveTarget(winPos, winSize, viewportPos, viewportSize, threshold);
        if (resolved == EdgeDockTarget.None)
            return EdgeDockTarget.None;

        Target = resolved;
        AnchorRatio = ComputeAnchorRatio(resolved, winPos, winSize, viewportPos, viewportSize);
        State = EdgeDockState.DockedShown;
        HideProgress = 0f;
        AwaitingArm = true;
        UndockAfterShow = false;
        manualHideBypassBlocked = false;
        leaveGraceElapsed = 0f;
        wakeHoverElapsed = 0f;
        HandleHoverProgress = 0f;
        snapActive = false;
        snapStartPos = winPos;
        snapElapsed = 0f;
        return resolved;
    }

    public void UpdateAnchorFromBounds(Vector2 winPos, Vector2 winSize, Vector2 viewportPos, Vector2 viewportSize)
    {
        if (!IsDocked)
            return;

        AnchorRatio = ComputeAnchorRatio(Target, winPos, winSize, viewportPos, viewportSize);
        snapActive = false;
    }

    public bool TryRevealIfHidden()
    {
        if (State is not (EdgeDockState.DockedHidden or EdgeDockState.Hiding))
            return false;

        AwaitingArm = true;
        UndockAfterShow = false;
        manualHideBypassBlocked = false;
        leaveGraceElapsed = 0f;
        wakeHoverElapsed = 0f;
        BeginSlide(EdgeDockState.Showing, targetProgress: 0f);
        return true;
    }

    public bool TryHideIfShown()
    {
        if (State is not (EdgeDockState.DockedShown or EdgeDockState.Showing))
            return false;

        AwaitingArm = false;
        UndockAfterShow = false;
        manualHideBypassBlocked = true;
        leaveGraceElapsed = 0f;
        wakeHoverElapsed = 0f;
        snapActive = false;
        snapElapsed = 0f;
        BeginSlide(EdgeDockState.Hiding, targetProgress: 1f);
        return true;
    }

    public void OnExplicitReveal()
    {
        if (!IsDocked)
            return;

        AwaitingArm = true;
        UndockAfterShow = false;
        manualHideBypassBlocked = false;
        leaveGraceElapsed = 0f;
        wakeHoverElapsed = 0f;
        if (State is EdgeDockState.DockedHidden or EdgeDockState.Hiding)
            BeginSlide(EdgeDockState.Showing, targetProgress: 0f);
    }

    public void DisableAndReveal()
    {
        manualHideBypassBlocked = false;
        if (State is EdgeDockState.Hiding or EdgeDockState.DockedHidden or EdgeDockState.Showing)
        {
            UndockAfterShow = true;
            AwaitingArm = false;
            leaveGraceElapsed = 0f;
            wakeHoverElapsed = 0f;
            BeginSlide(EdgeDockState.Showing, targetProgress: 0f);
            return;
        }

        UndockImmediate();
    }

    public void UndockImmediate()
    {
        Target = EdgeDockTarget.None;
        State = EdgeDockState.Free;
        AnchorRatio = 0f;
        HideProgress = 0f;
        AwaitingArm = false;
        UndockAfterShow = false;
        manualHideBypassBlocked = false;
        HandleHoverProgress = 0f;
        slideStartProgress = 0f;
        slideTargetProgress = 0f;
        slideElapsed = 0f;
        slideDuration = 0f;
        leaveGraceElapsed = 0f;
        wakeHoverElapsed = 0f;
        snapActive = false;
        snapStartPos = Vector2.Zero;
        snapElapsed = 0f;
    }

    public bool TryGetRestorePosition(
        Vector2 restoreWinSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        out Vector2 restorePos
    )
    {
        if (IsHiddenOrTransitioning || (State == EdgeDockState.DockedShown && snapActive))
        {
            restorePos = ComputeShownPos(Target, restoreWinSize, viewportPos, viewportSize, AnchorRatio);
            return true;
        }

        restorePos = default;
        return false;
    }

    public void OnWindowClosed()
    {
        if (!IsDocked)
            return;

        State = EdgeDockState.DockedShown;
        HideProgress = 0f;
        AwaitingArm = true;
        UndockAfterShow = false;
        manualHideBypassBlocked = false;
        HandleHoverProgress = 0f;
        leaveGraceElapsed = 0f;
        wakeHoverElapsed = 0f;
        snapActive = false;
        snapElapsed = 0f;
    }

    public bool Update(
        float dt,
        Vector2 winSize,
        Vector2 viewportPos,
        Vector2 viewportSize,
        float scale,
        Vector2 mousePos,
        bool isMouseInWindow,
        bool blocked,
        bool anyCameraButtonDown,
        bool outsideClicked,
        out Vector2 currentPos
    )
    {
        if (State == EdgeDockState.Free)
        {
            currentPos = Vector2.Zero;
            return false;
        }

        var clampedDt = Math.Clamp(dt, 0f, 0.05f);
        var s = MathF.Max(0.5f, scale);
        var shownPos = ComputeShownPos(Target, winSize, viewportPos, viewportSize, AnchorRatio);
        var hiddenPos = ComputeHiddenPos(
            Target,
            winSize,
            viewportPos,
            viewportSize,
            AnchorRatio,
            HiddenViewportMargin * s
        );

        switch (State)
        {
            case EdgeDockState.DockedShown:
            {
                if (snapActive)
                {
                    snapElapsed += clampedDt;
                    if (snapElapsed >= SnapDurationSeconds)
                        snapActive = false;
                }

                if (AwaitingArm && (isMouseInWindow || (!blocked && outsideClicked)))
                    AwaitingArm = false;

                if (blocked || isMouseInWindow || AwaitingArm)
                {
                    leaveGraceElapsed = 0f;
                }
                else
                {
                    leaveGraceElapsed += clampedDt;
                    if (leaveGraceElapsed >= HideGraceSeconds)
                    {
                        leaveGraceElapsed = 0f;
                        snapActive = false;
                        BeginSlide(EdgeDockState.Hiding, targetProgress: 1f);
                        currentPos = Vector2.Lerp(shownPos, hiddenPos, HideProgress);
                        return true;
                    }
                }

                currentPos = snapActive
                    ? Vector2.Lerp(snapStartPos, shownPos, EaseOutCubic(snapElapsed / SnapDurationSeconds))
                    : shownPos;
                return true;
            }
            case EdgeDockState.Hiding:
            {
                var inWakeZone = ComputeWakeZone(Target, shownPos, winSize, viewportPos, viewportSize, s)
                    .Contains(mousePos);
                if (!manualHideBypassBlocked && (blocked || ((isMouseInWindow || inWakeZone) && !anyCameraButtonDown)))
                {
                    BeginSlide(EdgeDockState.Showing, targetProgress: 0f);
                }
                else if (AdvanceSlide(clampedDt))
                {
                    HideProgress = 1f;
                    State = EdgeDockState.DockedHidden;
                    manualHideBypassBlocked = false;
                    wakeHoverElapsed = 0f;
                }

                currentPos = Vector2.Lerp(shownPos, hiddenPos, HideProgress);
                return true;
            }
            case EdgeDockState.DockedHidden:
            {
                var inWakeZone = ComputeWakeZone(Target, shownPos, winSize, viewportPos, viewportSize, s)
                    .Contains(mousePos);
                var hoverActive = inWakeZone && !anyCameraButtonDown;
                var hoverStep = clampedDt / HandleHoverFadeSeconds;
                HandleHoverProgress = hoverActive
                    ? MathF.Min(1f, HandleHoverProgress + hoverStep)
                    : MathF.Max(0f, HandleHoverProgress - hoverStep);

                if (hoverActive)
                {
                    wakeHoverElapsed += clampedDt;
                    if (wakeHoverElapsed >= WakeHoverConfirmSeconds)
                    {
                        wakeHoverElapsed = 0f;
                        BeginSlide(EdgeDockState.Showing, targetProgress: 0f);
                    }
                }
                else
                {
                    wakeHoverElapsed = 0f;
                }

                currentPos = hiddenPos;
                return true;
            }
            case EdgeDockState.Showing:
            {
                HandleHoverProgress = MathF.Max(0f, HandleHoverProgress - clampedDt / HandleHoverFadeSeconds);
                if (AdvanceSlide(clampedDt))
                {
                    if (UndockAfterShow)
                    {
                        currentPos = shownPos;
                        UndockImmediate();
                        return true;
                    }

                    HideProgress = 0f;
                    State = EdgeDockState.DockedShown;
                    leaveGraceElapsed = 0f;
                    currentPos = shownPos;
                    return true;
                }

                currentPos = Vector2.Lerp(shownPos, hiddenPos, HideProgress);
                return true;
            }
            default:
                currentPos = Vector2.Zero;
                return false;
        }
    }

    private void BeginSlide(EdgeDockState nextState, float targetProgress)
    {
        State = nextState;
        slideStartProgress = HideProgress;
        slideTargetProgress = targetProgress;
        slideElapsed = 0f;
        slideDuration = MathF.Max(0.06f, SlideDurationSeconds * MathF.Abs(targetProgress - slideStartProgress));
    }

    private bool AdvanceSlide(float dt)
    {
        if (slideDuration <= 0.0001f)
        {
            HideProgress = slideTargetProgress;
            return true;
        }

        slideElapsed += dt;
        var u = Math.Clamp(slideElapsed / slideDuration, 0f, 1f);
        HideProgress = Lerp(slideStartProgress, slideTargetProgress, EaseOutCubic(u));
        return u >= 1f;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
