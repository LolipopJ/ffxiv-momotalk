using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const float HeaderLogicalHeight = 46f;
    private const float MinExpandedWidth = 340f;
    private const float MinExpandedHeight = 360f;
    private const float DefaultExpandedWidth = 840f;
    private const float DefaultExpandedHeight = 560f;
#if DEBUG
    private const float DefaultNarrowWidth = 400f;
    private const float DefaultNarrowHeight = 600f;
#endif
    private const float CollapseTransitionDuration = 0.24f;
    private const ImGuiWindowFlags BaseWindowFlags =
        ImGuiWindowFlags.NoTitleBar
        | ImGuiWindowFlags.NoBackground
        | ImGuiWindowFlags.NoScrollbar
        | ImGuiWindowFlags.NoScrollWithMouse
        | ImGuiWindowFlags.NoMove;

    private static readonly WindowSizeConstraints ExpandedSizeConstraints = new()
    {
        MinimumSize = new Vector2(MinExpandedWidth, MinExpandedHeight),
        MaximumSize = new Vector2(float.MaxValue),
    };

    private bool windowCollapsed;
    private bool collapseTransitionActive;
    private float collapseAnim;
    private float collapseAnimStart;
    private float collapseAnimTarget;
    private float collapseTransitionElapsed;
    private float expandedLogicalHeight = DefaultExpandedHeight;
    private float lastLogicalWidth = DefaultExpandedWidth;
    private bool hasObservedWindowSize;
    private bool applyRestoredSizeOnce;
    private bool collapseAppliedRestoredSizeThisFrame;
    private float currentWindowBottom;

    private bool IsFullyCollapsed => windowCollapsed && !collapseTransitionActive;

    private bool IsCollapseDrivingSize =>
        collapseTransitionActive || windowCollapsed || collapseAppliedRestoredSizeThisFrame;

    private Vector2 GetCurrentFrameTargetPixelSize(float scale, Vector2 fallbackPixelSize) =>
        SizeCondition == ImGuiCond.Always && Size is { } logicalSize ? logicalSize * scale : fallbackPixelSize;

    private Vector2 GetExpandedPixelSize(float scale) =>
        new(
            MathF.Max(MinExpandedWidth, lastLogicalWidth) * scale,
            MathF.Max(MinExpandedHeight, expandedLogicalHeight) * scale
        );

    internal static float EvaluateCollapseProgress(float start, float target, float elapsed, float duration)
    {
        if (duration <= 0f)
            return target;

        var u = Math.Clamp(elapsed / duration, 0f, 1f);
        var eased = 1f - MathF.Pow(1f - u, 3f);
        return Lerp(start, target, eased);
    }

    internal static float ComputeAnimatedWindowHeight(float expandedHeight, float headerHeight, float progress) =>
        Lerp(MathF.Max(headerHeight, expandedHeight), headerHeight, Math.Clamp(progress, 0f, 1f));

    private void UpdateCollapseBeforeDraw()
    {
        collapseAppliedRestoredSizeThisFrame = false;
        if (collapseTransitionActive)
        {
            var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0.0001f, 0.05f);
            var duration = MathF.Max(
                0.08f,
                CollapseTransitionDuration * MathF.Abs(collapseAnimTarget - collapseAnimStart)
            );
            collapseTransitionElapsed += dt;
            collapseAnim = EvaluateCollapseProgress(
                collapseAnimStart,
                collapseAnimTarget,
                collapseTransitionElapsed,
                duration
            );
            if (collapseTransitionElapsed >= duration)
            {
                collapseAnim = collapseAnimTarget;
                collapseTransitionActive = false;
                if (!windowCollapsed)
                    applyRestoredSizeOnce = true;
            }
        }

        if (collapseTransitionActive)
        {
            var currentHeight = ComputeAnimatedWindowHeight(expandedLogicalHeight, HeaderLogicalHeight, collapseAnim);
            Flags = BaseWindowFlags | ImGuiWindowFlags.NoResize;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(MinExpandedWidth, HeaderLogicalHeight),
                MaximumSize = new Vector2(float.MaxValue),
            };
            Size = new Vector2(lastLogicalWidth, currentHeight);
            SizeCondition = ImGuiCond.Always;
        }
        else if (windowCollapsed)
        {
            Flags = BaseWindowFlags | ImGuiWindowFlags.NoResize;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(MinExpandedWidth, HeaderLogicalHeight),
                MaximumSize = new Vector2(float.MaxValue, HeaderLogicalHeight),
            };
            Size = new Vector2(lastLogicalWidth, HeaderLogicalHeight);
            SizeCondition = ImGuiCond.Always;
        }
        else if (applyRestoredSizeOnce)
        {
            applyRestoredSizeOnce = false;
            collapseAppliedRestoredSizeThisFrame = true;
            Flags = BaseWindowFlags;
            SizeConstraints = ExpandedSizeConstraints;
            Size = new Vector2(lastLogicalWidth, expandedLogicalHeight);
            SizeCondition = ImGuiCond.Always;
        }
        else
        {
            Flags = BaseWindowFlags;
            SizeConstraints = ExpandedSizeConstraints;
            Size = new Vector2(DefaultExpandedWidth, DefaultExpandedHeight);
            SizeCondition = ImGuiCond.FirstUseEver;
        }
    }

    private void SyncExpandedWindowSize(Vector2 winSize, float scale)
    {
        if (windowCollapsed || collapseTransitionActive)
            return;

        var invScale = scale > 0f ? 1f / scale : 1f;
        lastLogicalWidth = MathF.Max(MinExpandedWidth, winSize.X * invScale);
        expandedLogicalHeight = MathF.Max(MinExpandedHeight, winSize.Y * invScale);
        hasObservedWindowSize = true;
    }

    private void ToggleWindowCollapsed() => SetWindowCollapsed(!windowCollapsed);

    public void ExpandFromToggle()
    {
        SetWindowCollapsed(false);
        BringToFront();
    }

    private void SetWindowCollapsed(bool collapsed)
    {
        if (windowCollapsed == collapsed && !collapseTransitionActive)
            return;

        if (collapsed)
        {
            CommitActiveNote();
            CloseColorPicker();
            CloseSettings(immediate: true);
            CloseStaticModal();
            CancelAliceCinematics();
            ResetAemeathIdleState();
            ResetCompletionState();
            sessionState.ClearComposerFocus();
        }

        windowCollapsed = collapsed;
        collapseAnimStart = collapseAnim;
        collapseAnimTarget = collapsed ? 1f : 0f;
        collapseTransitionElapsed = 0f;
        collapseTransitionActive = true;
        applyRestoredSizeOnce = false;
    }

    private void ExpandWindowImmediate()
    {
        if (!windowCollapsed && !collapseTransitionActive)
            return;

        windowCollapsed = false;
        collapseTransitionActive = false;
        collapseAnim = 0f;
        applyRestoredSizeOnce = hasObservedWindowSize;
    }

#if DEBUG
    private void ResetLogicalSize(float width, float height)
    {
        ExpandWindowImmediate();
        lastLogicalWidth = MathF.Max(MinExpandedWidth, width);
        expandedLogicalHeight = MathF.Max(MinExpandedHeight, height);
        hasObservedWindowSize = true;
        applyRestoredSizeOnce = true;
    }
#endif

    private void DrawCollapseHeaderButton(ImDrawListPtr draw, Vector2 pos, float btnSize, float scale)
    {
        ImGui.SetCursorScreenPos(pos);
        if (ImGui.InvisibleButton("##window-collapse", new Vector2(btnSize)))
            ToggleWindowCollapsed();

        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var vtxStart = draw.VtxBuffer.Size;
        var hoverBlend = ChatVisuals.UpdateHoverBlend("##window-collapse", hovered || active);
        if (active || hoverBlend > 0.001f)
        {
            var bg = active
                ? ChatVisuals.HeaderPinkActive
                : ChatVisuals.ScaleAlpha(ChatVisuals.HeaderPinkHover, hoverBlend);
            draw.AddRectFilled(pos, pos + new Vector2(btnSize), ChatVisuals.Color(bg), 6f * scale);
        }

        ChatVisuals.DrawCollapseIcon(
            draw,
            pos + new Vector2(btnSize * 0.5f),
            14f * scale,
            ChatVisuals.Color(ChatVisuals.White),
            MathF.Max(1.6f, 1.8f * scale),
            collapseAnim
        );
        ChatVisuals.ApplyPressScale(
            draw,
            vtxStart,
            pos + new Vector2(btnSize * 0.5f),
            ChatVisuals.UpdatePressScale("##window-collapse", enabled: true, active)
        );
        if (hovered)
            ChatVisuals.SetTooltip(Loc.Text(windowCollapsed ? "ExpandWindow" : "CollapseWindow"));
    }
}
