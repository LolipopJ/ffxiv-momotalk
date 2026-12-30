using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public static void DrawCheckbox(
        ImDrawListPtr draw,
        Vector2 pos,
        float boxSize,
        bool isChecked,
        float hoverBlend,
        bool disabled,
        float scale,
        float alpha = 1f
    )
    {
        var rounding = 4f * scale;
        var accent = ThemeAccentOnLight();
        var clampedHover = disabled ? 0f : Math.Clamp(hoverBlend, 0f, 1f);
        var bg = isChecked
            ? (disabled ? WithAlpha(HeaderPink, 0.42f) : Vector4.Lerp(HeaderPink, HeaderPinkHover, clampedHover))
            : (disabled ? ModalInsetBg : Vector4.Lerp(White, MenuHoverBg, clampedHover));
        var border = isChecked ? bg : (disabled ? ModalDivider : Vector4.Lerp(BadgeBorder, accent, clampedHover));

        draw.AddRectFilled(pos, pos + new Vector2(boxSize), Color(ScaleAlpha(bg, alpha)), rounding);
        draw.AddRect(
            pos,
            pos + new Vector2(boxSize),
            Color(ScaleAlpha(border, alpha)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1.2f, 1.35f * scale)
        );

        if (isChecked)
        {
            var p1 = pos + new Vector2(boxSize * 0.22f, boxSize * 0.54f);
            var p2 = pos + new Vector2(boxSize * 0.44f, boxSize * 0.74f);
            var p3 = pos + new Vector2(boxSize * 0.78f, boxSize * 0.28f);
            var tickCol = Color(ScaleAlpha(White, alpha));
            var tickWidth = MathF.Max(1.6f, 1.85f * scale);
            draw.AddLine(p1, p2, tickCol, tickWidth);
            draw.AddLine(p2, p3, tickCol, tickWidth);
        }
    }

    public static (Vector4 Bg, Vector4 Border, Vector4 Text) GetTagChipColors(bool selected, float hoverBlend)
    {
        var t = Math.Clamp(hoverBlend, 0f, 1f);
        if (selected)
        {
            var baseBg = ThemeChipBg();
            return (
                Bg: Vector4.Lerp(baseBg, Vector4.Lerp(baseBg, ActivePalette.Accent, 0.10f), t),
                Border: Vector4.Lerp(ThemeAccentOnLight(), HeaderPinkHover, t),
                Text: Ink
            );
        }

        return (
            Bg: Vector4.Lerp(White, MenuHoverBg, t),
            Border: Vector4.Lerp(BadgeBorder, ModalButtonHoverBorder, t),
            Text: Vector4.Lerp(BadgeText, Ink, t)
        );
    }

    public static bool DrawIntStepper(
        ImDrawListPtr draw,
        string id,
        Vector2 pos,
        float width,
        float height,
        ref int value,
        int min,
        int max,
        string tooltip,
        float uiScale,
        float alpha,
        bool interactive,
        out bool inputActive,
        out bool deactivatedAfterEdit
    )
    {
        var gap = MathF.Max(2f, 2.5f * uiScale);
        var btnW = MathF.Min(height, MathF.Max(20f * uiScale, width * 0.28f));
        var inputW = MathF.Max(26f * uiScale, width - btnW * 2f - gap * 2f);
        var totalBtnOffset = btnW + gap;
        var rounding = 6f * uiScale;
        var shift = ImGui.GetIO().KeyShift;
        var step = shift ? 5 : 1;
        var changed = false;

        var decPos = pos;
        var decSize = new Vector2(btnW, height);
        var decEnabled = interactive && value > min;
        var decClicked = DrawStepperButton(
            draw,
            $"{id}-dec",
            decPos,
            decSize,
            isIncrement: false,
            decEnabled,
            rounding,
            uiScale,
            alpha
        );
        var decHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);

        var inputPos = new Vector2(pos.X + totalBtnOffset, pos.Y);
        var inputSize = new Vector2(inputW, height);
        draw.AddRectFilled(
            inputPos,
            inputPos + inputSize,
            Color(ScaleAlpha(interactive ? White : ListBg, alpha)),
            rounding
        );

        var inputPadY = MathF.Max(2f, (height - ImGui.GetFontSize()) * 0.5f);
        var inputPadX = MathF.Min(4f * uiScale, MathF.Max(1f, inputW * 0.08f));
        ImGui.SetCursorScreenPos(new Vector2(inputPos.X + inputPadX, inputPos.Y));
        bool inputChanged;
        using (ImRaii.PushColor(ImGuiCol.FrameBg, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Vector4.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f))
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(1f * uiScale, inputPadY)))
        {
            ImGui.SetNextItemWidth(MathF.Max(16f * uiScale, inputW - inputPadX * 2f));
            var flags = interactive ? ImGuiInputTextFlags.None : ImGuiInputTextFlags.ReadOnly;
            inputChanged = ImGui.InputInt(id, ref value, 0, 0, "%d", flags);
        }

        inputActive = interactive && ImGui.IsItemActive();
        deactivatedAfterEdit = interactive && ImGui.IsItemDeactivatedAfterEdit();
        var inputHovered = interactive && ImGui.IsItemHovered();
        var borderCol =
            inputActive ? InputFocus
            : inputHovered ? ModalButtonHoverBorder
            : InputBorder;
        draw.AddRect(
            inputPos,
            inputPos + inputSize,
            Color(ScaleAlpha(borderCol, alpha)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1.2f, 1.4f * uiScale)
        );
        if (inputChanged)
            changed = true;

        if (decClicked)
        {
            value = Math.Clamp(value - step, min, max);
            changed = true;
        }

        var incPos = new Vector2(inputPos.X + inputW + gap, pos.Y);
        var incSize = new Vector2(btnW, height);
        var incEnabled = interactive && value < max;
        if (
            DrawStepperButton(
                draw,
                $"{id}-inc",
                incPos,
                incSize,
                isIncrement: true,
                incEnabled,
                rounding,
                uiScale,
                alpha
            )
        )
        {
            value = Math.Clamp(value + step, min, max);
            changed = true;
        }
        var incHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);

        if (interactive && !string.IsNullOrEmpty(tooltip) && (inputHovered || decHovered || incHovered))
            SetTooltip(tooltip);

        return changed;
    }

    private static bool DrawStepperButton(
        ImDrawListPtr draw,
        string id,
        Vector2 pos,
        Vector2 size,
        bool isIncrement,
        bool enabled,
        float rounding,
        float uiScale,
        float alpha
    )
    {
        var clicked = false;
        var hovered = false;
        var active = false;
        ImGui.SetCursorScreenPos(pos);
        using (ImRaii.Disabled(!enabled))
        {
            clicked = ImGui.InvisibleButton(id, size);
            hovered = enabled && ImGui.IsItemHovered();
            active = enabled && ImGui.IsItemActive();
        }

        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var hoverBlend = UpdateHoverBlend(id, enabled && (hovered || active));
        var fill =
            !enabled ? ListBg
            : active ? ModalButtonActive
            : Vector4.Lerp(ModalButtonBg, ModalButtonHover, hoverBlend);
        var border =
            !enabled ? ModalDivider
            : active ? ModalButtonHoverBorder
            : Vector4.Lerp(ModalButtonBorder, ModalButtonHoverBorder, hoverBlend);
        var glyphCol = Color(ScaleAlpha(enabled ? Ink : Placeholder, alpha));

        var vtxStart = draw.VtxBuffer.Size;
        draw.AddRectFilled(pos, pos + size, Color(ScaleAlpha(fill, alpha)), rounding);
        draw.AddRect(
            pos,
            pos + size,
            Color(ScaleAlpha(border, alpha)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1f, uiScale)
        );

        var center = pos + size * 0.5f;
        var arm = MathF.Min(size.X, size.Y) * 0.22f;
        var thickness = MathF.Max(1.4f, 1.6f * uiScale);
        draw.AddLine(new Vector2(center.X - arm, center.Y), new Vector2(center.X + arm, center.Y), glyphCol, thickness);
        if (isIncrement)
            draw.AddLine(
                new Vector2(center.X, center.Y - arm),
                new Vector2(center.X, center.Y + arm),
                glyphCol,
                thickness
            );

        ApplyPressScale(draw, vtxStart, center, UpdatePressScale(id, enabled, active));
        return clicked;
    }
}
