using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace FFXIVMomoTalk.Windows;

internal enum MainWindowToggleAction
{
    Open,
    Close,
    Expand,
    RevealFromEdge,
    HideToEdge,
}

internal sealed partial class MomoTalkWindow
{
    private readonly WindowEdgeDock edgeDock = new();
    private bool isHeaderDragging;
    private bool hasDraggedHeader;
    private bool isWindowResizing;
    private bool lastFrameWindowFocused;
    private bool edgeDockNeedsViewportClamp;
    private bool edgeDockNeedsInitialRestore = true;
    private Vector2? pendingClampedWindowPos;
    private bool forceApplyDockedPosOnce;
    private Vector2 lastObservedWinPos;
    private Vector2 lastObservedWinSize;
    private Vector2 lastObservedViewportPos;
    private Vector2 lastObservedViewportSize;
    private bool hasObservedWindowBounds;
    private int explicitRevealFrame = -1;
    private EdgeDockTarget dragPreviewTarget;
    private Vector2 dragPreviewWinPos;
    private Vector2 dragPreviewWinSize;
    private bool suppressEdgeDockOverlayThisFrame;

    internal bool IsEdgeDockHidden => edgeDock.IsHidden;

    internal bool IsEdgeDockHiddenOrTransitioning => edgeDock.IsHiddenOrTransitioning;

    public MainWindowToggleAction GetToggleAction()
    {
        if (!IsOpen)
            return MainWindowToggleAction.Open;

        if (edgeDock.IsDocked)
            return edgeDock.State is EdgeDockState.DockedHidden or EdgeDockState.Hiding
                ? MainWindowToggleAction.RevealFromEdge
                : MainWindowToggleAction.HideToEdge;

        return windowCollapsed ? MainWindowToggleAction.Expand : MainWindowToggleAction.Close;
    }

    public bool RevealIfDockedHidden()
    {
        if (!edgeDock.TryRevealIfHidden())
            return false;

        if (windowCollapsed)
            SetWindowCollapsed(false);

        explicitRevealFrame = ImGui.GetFrameCount();
        BringToFront();
        return true;
    }

    public bool HideIfDockedShown()
    {
        if (!edgeDock.TryHideIfShown())
            return false;

        CommitActiveNote();
        CloseColorPicker();
        ResetCompletionState();
        sessionState.ClearComposerFocus();
        sessionState.TagEditor.PopupFriendId = null;
        sessionState.TagEditor.FocusInput = false;
        sessionState.ContextTagFriendId = null;
        sessionState.ContextTagValue = null;
        isHoveringEggMenu = false;
        hoveredEggMenu = default;
        return true;
    }

    internal void RevealOnExplicitOpen()
    {
        if (!edgeDock.IsDocked)
            return;

        edgeDock.OnExplicitReveal();
        explicitRevealFrame = ImGui.GetFrameCount();
    }

    private void DisableEdgeAutoHideAndReveal()
    {
        dragPreviewTarget = EdgeDockTarget.None;
        edgeDock.DisableAndReveal();
    }

    private void OnEdgeDockWindowClosed()
    {
        isHeaderDragging = false;
        hasDraggedHeader = false;
        isWindowResizing = false;
        dragPreviewTarget = EdgeDockTarget.None;
        pendingClampedWindowPos = null;
        forceApplyDockedPosOnce = false;
        suppressEdgeDockOverlayThisFrame = false;
        RestorePositionIfHiddenOrSnapping();
        edgeDock.OnWindowClosed();
    }

    internal void RestorePositionBeforeUnload() => RestorePositionIfHiddenOrSnapping();

    private void RestorePositionIfHiddenOrSnapping()
    {
        if (!edgeDock.IsDocked || ImGui.GetCurrentContext().IsNull)
            return;

        var scale = ImGuiHelpers.GlobalScale;
        var vp = ImGui.GetMainViewport();
        if (vp.IsNull || vp.Size.X <= 0f || vp.Size.Y <= 0f)
            return;

        var restoreSize = GetExpandedPixelSize(scale);
        if (!edgeDock.TryGetRestorePosition(restoreSize, vp.Pos, vp.Size, out var restorePos))
            return;

        ImGui.SetWindowPos(WindowName, restorePos, ImGuiCond.Always);
    }

#if DEBUG
    private void ResetEdgeDockForHandoff()
    {
        isHeaderDragging = false;
        hasDraggedHeader = false;
        isWindowResizing = false;
        dragPreviewTarget = EdgeDockTarget.None;
        suppressEdgeDockOverlayThisFrame = false;
        edgeDockNeedsInitialRestore = false;
        edgeDock.UndockImmediate();
    }
#endif

    private void UpdateEdgeDockBeforeDraw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var vp = ImGui.GetMainViewport();
        var vpPos = vp.Pos;
        var vpSize = vp.Size;

        if (!config.EnableEdgeAutoHide && edgeDock.IsDocked && !edgeDock.UndockAfterShow)
            edgeDock.DisableAndReveal();

        var fallbackSize = hasObservedWindowBounds ? lastObservedWinSize : GetExpandedPixelSize(scale);
        var targetWinSize = GetCurrentFrameTargetPixelSize(scale, fallbackSize);

        if (vpPos != lastObservedViewportPos || vpSize != lastObservedViewportSize)
        {
            if (hasObservedWindowBounds)
                forceApplyDockedPosOnce = true;
            lastObservedViewportPos = vpPos;
            lastObservedViewportSize = vpSize;
        }

        if (pendingClampedWindowPos is { } clamped)
        {
            ImGui.SetNextWindowPos(clamped, ImGuiCond.Always);
            pendingClampedWindowPos = null;
        }

        var io = ImGui.GetIO();
        var mousePos = io.MousePos;
        var isMouseInWindow =
            hasObservedWindowBounds
            && WindowEdgeDock.IsPointInsideRect(mousePos, lastObservedWinPos, lastObservedWinSize);
        var anyTextInput = (io.WantTextInput && lastFrameWindowFocused) || sessionState.EditingNoteFor is not null;
        var anyPopupOrOverlay =
            ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup)
            || sessionState.ColorPicker.IsOpen
            || completionPopup.IsOpen
            || isHoveringEggMenu
            || hoveredEggMenu.Kind != HoveredEggMenuKind.None
            || settingsOpen
            || settingsAnim > 0.001f
            || IsStaticModalOpen;
        var anyCinematic = playingIntro || easterEggRevealActive || IsAliceCinematicActive;
        var blocked = isHeaderDragging || isWindowResizing || anyTextInput || anyPopupOrOverlay || anyCinematic;
        var anyCameraBtn = ImGui.IsMouseDown(ImGuiMouseButton.Left) || ImGui.IsMouseDown(ImGuiMouseButton.Right);
        var outsideClicked =
            !isMouseInWindow
            && !anyPopupOrOverlay
            && explicitRevealFrame != ImGui.GetFrameCount()
            && (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right));

        if (edgeDock.IsDocked && !isHeaderDragging && !isWindowResizing)
        {
            var prevState = edgeDock.State;
            var wasSnapActive = edgeDock.IsSnapActive;
            var dt = Math.Clamp(io.DeltaTime, 0.0001f, 0.05f);
            if (
                edgeDock.Update(
                    dt,
                    targetWinSize,
                    vpPos,
                    vpSize,
                    scale,
                    mousePos,
                    isMouseInWindow,
                    blocked,
                    anyCameraBtn,
                    outsideClicked,
                    out var desiredPos
                )
            )
            {
                if (
                    prevState == EdgeDockState.DockedHidden
                    && edgeDock.State == EdgeDockState.Showing
                    && windowCollapsed
                )
                    SetWindowCollapsed(false);

                var shouldPushPos =
                    edgeDock.State != EdgeDockState.DockedShown
                    || edgeDock.IsSnapActive
                    || wasSnapActive
                    || prevState != edgeDock.State
                    || IsCollapseDrivingSize
                    || forceApplyDockedPosOnce;
                if (shouldPushPos)
                    ImGui.SetNextWindowPos(desiredPos, ImGuiCond.Always);
            }

            forceApplyDockedPosOnce = false;
        }

        ForceMainWindow = edgeDock.IsDocked && !isHeaderDragging;
        if (edgeDock.IsHidden)
            Flags |= ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoFocusOnAppearing;
        else if (edgeDock.IsHiddenOrTransitioning)
            Flags |= ImGuiWindowFlags.NoResize;
    }

    private void OnHeaderDragStarted(Vector2 winPos)
    {
        isHeaderDragging = true;
        hasDraggedHeader = false;
        dragPreviewTarget = EdgeDockTarget.None;
        dragPreviewWinPos = winPos;
    }

    private void OnHeaderDragMoved(Vector2 newWinPos, Vector2 winSize, float scale)
    {
        if (!hasDraggedHeader)
        {
            var threshold = 3f * scale;
            if ((ImGui.GetIO().MousePos - dragMouseOrigin).LengthSquared() < threshold * threshold)
                return;

            hasDraggedHeader = true;
        }

        if (!config.EnableEdgeAutoHide)
        {
            dragPreviewTarget = EdgeDockTarget.None;
            return;
        }

        var vp = ImGui.GetMainViewport();
        var mouseInVp = WindowEdgeDock.IsPointInsideRect(ImGui.GetIO().MousePos, vp.Pos, vp.Size);
        var centerInVp = WindowEdgeDock.IsPointInsideRect(newWinPos + winSize * 0.5f, vp.Pos, vp.Size);
        if (!mouseInVp && !centerInVp)
        {
            dragPreviewTarget = EdgeDockTarget.None;
            return;
        }

        dragPreviewTarget = WindowEdgeDock.ResolveTarget(
            newWinPos,
            winSize,
            vp.Pos,
            vp.Size,
            WindowEdgeDock.DefaultSnapThreshold * scale
        );
        dragPreviewWinPos = newWinPos;
        dragPreviewWinSize = winSize;
    }

    private void OnHeaderDragEnded(Vector2 finalWinPos, Vector2 winSize, float scale)
    {
        if (hasDraggedHeader)
        {
            var vp = ImGui.GetMainViewport();
            var mouseInVp = WindowEdgeDock.IsPointInsideRect(ImGui.GetIO().MousePos, vp.Pos, vp.Size);
            var centerInVp = WindowEdgeDock.IsPointInsideRect(finalWinPos + winSize * 0.5f, vp.Pos, vp.Size);
            var allowSnap = mouseInVp || centerInVp;
            edgeDock.DockFromDragRelease(
                finalWinPos,
                winSize,
                vp.Pos,
                vp.Size,
                WindowEdgeDock.DefaultSnapThreshold * scale,
                config.EnableEdgeAutoHide,
                allowSnap
            );
        }

        isHeaderDragging = false;
        hasDraggedHeader = false;
        dragPreviewTarget = EdgeDockTarget.None;
    }

    private Vector2 ObserveWindowBoundsInDraw(Vector2 winPos, Vector2 winSize, float scale)
    {
        var vp = ImGui.GetMainViewport();
        var clampedOutOfBounds = false;
        if (edgeDockNeedsViewportClamp)
        {
            edgeDockNeedsViewportClamp = false;
            if (
                !edgeDock.IsDocked
                && WindowEdgeDock.ClampToViewportIfOutOfBounds(winPos, winSize, vp.Pos, vp.Size, out var clamped)
            )
            {
                ImGui.SetWindowPos(clamped, ImGuiCond.Always);
                pendingClampedWindowPos = clamped;
                winPos = clamped;
                clampedOutOfBounds = true;
            }
        }

        if (edgeDockNeedsInitialRestore)
        {
            edgeDockNeedsInitialRestore = false;
            if (
                !edgeDock.IsDocked
                && !clampedOutOfBounds
                && config.EnableEdgeAutoHide
                && WindowEdgeDock.IsPointInsideRect(winPos + winSize * 0.5f, vp.Pos, vp.Size)
                && edgeDock.DockFromRestoredBounds(
                    winPos,
                    winSize,
                    vp.Pos,
                    vp.Size,
                    WindowEdgeDock.RestoreSnapThreshold * scale,
                    enabled: true
                ) != EdgeDockTarget.None
            )
            {
                explicitRevealFrame = ImGui.GetFrameCount();
                forceApplyDockedPosOnce = true;
            }
        }

        var mouseLeftDown = ImGui.IsMouseDown(ImGuiMouseButton.Left);
        if (isWindowResizing && !mouseLeftDown)
        {
            isWindowResizing = false;
            if (!isHeaderDragging && !IsCollapseDrivingSize && !edgeDock.IsHiddenOrTransitioning && edgeDock.IsDocked)
            {
                edgeDock.UpdateAnchorFromBounds(winPos, winSize, vp.Pos, vp.Size);
                forceApplyDockedPosOnce = true;
            }
        }
        else if (
            !isHeaderDragging
            && !IsCollapseDrivingSize
            && !edgeDock.IsHiddenOrTransitioning
            && hasObservedWindowBounds
            && mouseLeftDown
            && (winSize - lastObservedWinSize).LengthSquared() > 0.25f
        )
        {
            isWindowResizing = true;
        }

        lastObservedWinPos = winPos;
        lastObservedWinSize = winSize;
        hasObservedWindowBounds = true;
        lastFrameWindowFocused = !edgeDock.IsHidden && ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows);

        if (isHeaderDragging && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
            OnHeaderDragEnded(winPos, winSize, scale);

        return winPos;
    }

    private void DrawEdgeDockForeground()
    {
        if (suppressEdgeDockOverlayThisFrame)
        {
            suppressEdgeDockOverlayThisFrame = false;
            return;
        }

        var scale = ImGuiHelpers.GlobalScale;
        var vp = ImGui.GetMainViewport();
        if (vp.IsNull || vp.Size.X <= 0f || vp.Size.Y <= 0f)
            return;

        if (
            isHeaderDragging
            && hasDraggedHeader
            && config.EnableEdgeAutoHide
            && dragPreviewTarget != EdgeDockTarget.None
        )
        {
            ChatVisuals.DrawEdgeDockDragPreview(
                ImGui.GetForegroundDrawList(vp),
                dragPreviewTarget,
                dragPreviewWinPos,
                dragPreviewWinSize,
                vp.Pos,
                vp.Size,
                scale
            );
            return;
        }

        if (!edgeDock.IsHiddenOrTransitioning || edgeDock.HideProgress <= 0.65f)
            return;

        var handleOpacity = config.EdgeDockHandleOpacity / 100f;
        if (handleOpacity <= 0f)
            return;

        var hideAlpha = edgeDock.IsHidden ? 1f : Math.Clamp((edgeDock.HideProgress - 0.65f) / 0.35f, 0f, 1f);
        var alpha = hideAlpha * handleOpacity;
        if (alpha <= 0.004f)
            return;

        var fallbackSize = hasObservedWindowBounds ? lastObservedWinSize : GetExpandedPixelSize(scale);
        var winSize = GetCurrentFrameTargetPixelSize(scale, fallbackSize);
        var shownPos = WindowEdgeDock.ComputeShownPos(edgeDock.Target, winSize, vp.Pos, vp.Size, edgeDock.AnchorRatio);
        ChatVisuals.DrawEdgeDockHandle(
            ImGui.GetForegroundDrawList(vp),
            edgeDock.Target,
            shownPos,
            winSize,
            vp.Pos,
            vp.Size,
            scale,
            edgeDock.HandleHoverProgress,
            alpha
        );
    }
}
