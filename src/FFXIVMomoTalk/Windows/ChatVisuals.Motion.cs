using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    private const float PressTargetScale = 0.95f;
    private const float PressDurationSeconds = 0.167f;
    private const int PressPruneIntervalFrames = 600;
    private const float RowHighlightDurationSeconds = 0.40f;
    private const int RowHighlightPruneIntervalFrames = 600;
    private const float HoverTransitionDurationSeconds = 0.15f;
    public const float MenuHoverTransitionDurationSeconds = 0.11f;

    private static readonly Dictionary<uint, PressEntry> PressStates = new();
    private static readonly Dictionary<uint, RowHighlightEntry> RowHighlightStates = new();
    private static readonly Dictionary<uint, HoverEntry> HoverStates = new();
    private static int lastPressPruneFrame;
    private static int lastRowHighlightPruneFrame;
    private static int lastHoverPruneFrame;

    private struct HoverEntry
    {
        public float Blend;
        public int LastFrame;
    }

    private struct PressEntry
    {
        public float Scale;
        public int LastFrame;
    }

    private struct RowHighlightEntry
    {
        public float Blend;
        public int LastFrame;
        public bool WasSelected;
    }

    public static float UpdateRowHighlight(string id, bool selected, bool hovered)
    {
        var key = ImGui.GetID(id);
        var frame = ImGui.GetFrameCount();
        if (selected)
        {
            RowHighlightStates[key] = new RowHighlightEntry
            {
                Blend = 1f,
                LastFrame = frame,
                WasSelected = true,
            };
            MaybePruneRowHighlightStates(frame);
            return 1f;
        }

        var target = hovered ? 1f : 0f;
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0.0001f, 0.05f);
        var step = dt / RowHighlightDurationSeconds;

        if (!RowHighlightStates.TryGetValue(key, out var entry))
        {
            if (!hovered)
            {
                MaybePruneRowHighlightStates(frame);
                return 0f;
            }

            entry = new RowHighlightEntry { Blend = 0f, LastFrame = frame };
        }
        else if (entry.WasSelected)
        {
            if (!hovered)
            {
                RowHighlightStates.Remove(key);
                MaybePruneRowHighlightStates(frame);
                return 0f;
            }

            entry.WasSelected = false;
            entry.Blend = 1f;
        }

        if (entry.Blend < target)
            entry.Blend = MathF.Min(target, entry.Blend + step);
        else if (entry.Blend > target)
            entry.Blend = MathF.Max(target, entry.Blend - step);

        entry.LastFrame = frame;
        if (!hovered && entry.Blend <= 0.0005f)
            RowHighlightStates.Remove(key);
        else
            RowHighlightStates[key] = entry;

        MaybePruneRowHighlightStates(frame);
        var blend = entry.Blend;
        return blend * blend * (3f - 2f * blend);
    }

    private static void MaybePruneRowHighlightStates(int frame)
    {
        if (RowHighlightStates.Count == 0 || frame - lastRowHighlightPruneFrame < RowHighlightPruneIntervalFrames)
            return;

        lastRowHighlightPruneFrame = frame;
        List<uint>? expired = null;
        foreach (var (key, entry) in RowHighlightStates)
        {
            if (frame - entry.LastFrame > RowHighlightPruneIntervalFrames)
                (expired ??= []).Add(key);
        }

        if (expired is null)
            return;

        foreach (var key in expired)
            RowHighlightStates.Remove(key);
    }

    public static float UpdateHoverBlend(
        string id,
        bool hovered,
        float durationSeconds = HoverTransitionDurationSeconds
    )
    {
        var key = ImGui.GetID(id);
        var frame = ImGui.GetFrameCount();
        var target = hovered ? 1f : 0f;
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0.0001f, 0.05f);
        var step = dt / MathF.Max(0.01f, durationSeconds);

        if (!HoverStates.TryGetValue(key, out var entry))
        {
            if (!hovered)
            {
                MaybePruneHoverStates(frame);
                return 0f;
            }

            entry = new HoverEntry { Blend = 0f, LastFrame = frame };
        }

        if (entry.Blend < target)
            entry.Blend = MathF.Min(target, entry.Blend + step);
        else if (entry.Blend > target)
            entry.Blend = MathF.Max(target, entry.Blend - step);

        entry.LastFrame = frame;
        if (!hovered && entry.Blend <= 0.0005f)
            HoverStates.Remove(key);
        else
            HoverStates[key] = entry;

        MaybePruneHoverStates(frame);
        var blend = entry.Blend;
        return blend * blend * (3f - 2f * blend);
    }

    private static void MaybePruneHoverStates(int frame)
    {
        if (HoverStates.Count == 0 || frame - lastHoverPruneFrame < RowHighlightPruneIntervalFrames)
            return;

        lastHoverPruneFrame = frame;
        List<uint>? expired = null;
        foreach (var (key, entry) in HoverStates)
        {
            if (frame - entry.LastFrame > RowHighlightPruneIntervalFrames)
                (expired ??= []).Add(key);
        }

        if (expired is null)
            return;

        foreach (var key in expired)
            HoverStates.Remove(key);
    }

    public static float UpdatePressScale(string id, bool enabled, bool active)
    {
        var key = ImGui.GetID(id);
        var frame = ImGui.GetFrameCount();
        var isPressed = enabled && active;
        var target = isPressed ? PressTargetScale : 1f;
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0.0001f, 0.05f);
        var speed = (1f - PressTargetScale) / PressDurationSeconds;

        if (!PressStates.TryGetValue(key, out var entry))
        {
            if (!isPressed)
            {
                MaybePrunePressStates(frame);
                return 1f;
            }

            entry = new PressEntry { Scale = 1f, LastFrame = frame };
        }

        if (entry.Scale > target)
            entry.Scale = MathF.Max(target, entry.Scale - dt * speed);
        else if (entry.Scale < target)
            entry.Scale = MathF.Min(target, entry.Scale + dt * speed);

        entry.LastFrame = frame;
        if (entry.Scale >= 0.9995f && !isPressed)
            PressStates.Remove(key);
        else
            PressStates[key] = entry;

        MaybePrunePressStates(frame);
        return entry.Scale;
    }

    public static void ApplyPressScale(ImDrawListPtr draw, int vtxStart, Vector2 center, float pressScale)
    {
        if (pressScale < 0.9995f)
            TransformDrawVertices(draw, vtxStart, center, Vector2.Zero, pressScale, 1f);
    }

    public static void DrawMiniSpinner(
        ImDrawListPtr draw,
        Vector2 center,
        float radius,
        uint col,
        float timeSeconds,
        float thickness
    )
    {
        const float sweep = MathF.Tau * 0.68f;
        var startAngle = timeSeconds * (MathF.Tau / 0.85f);
        draw.PathClear();
        draw.PathArcTo(center, radius, startAngle, startAngle + sweep, 16);
        draw.PathStroke(col, ImDrawFlags.None, thickness);
    }

    private static void MaybePrunePressStates(int frame)
    {
        if (PressStates.Count == 0 || frame - lastPressPruneFrame < PressPruneIntervalFrames)
            return;

        lastPressPruneFrame = frame;
        List<uint>? expired = null;
        foreach (var (key, entry) in PressStates)
        {
            if (frame - entry.LastFrame > PressPruneIntervalFrames)
                (expired ??= []).Add(key);
        }

        if (expired is null)
            return;

        foreach (var key in expired)
            PressStates.Remove(key);
    }
}
