using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public static bool DrawModalButton(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 pos,
        Vector2 size,
        bool primary,
        bool enabled,
        float scale,
        float alpha = 1f,
        bool danger = false,
        bool loading = false
    )
    {
        var clicked = false;
        var hovered = false;
        var active = false;
        if (enabled)
        {
            ImGui.SetCursorScreenPos(pos);
            clicked = ImGui.InvisibleButton(id, size);
            hovered = ImGui.IsItemHovered();
            active = ImGui.IsItemActive();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var hoverBlend = UpdateHoverBlend(id, enabled && (hovered || active));
        Vector4 fill;
        Vector4 textCol;
        Vector4? borderCol = null;
        if (danger)
        {
            fill =
                !enabled ? ListBg
                : active ? Vector4.Lerp(DangerHoverBg, AlertText, 0.12f)
                : Vector4.Lerp(White, DangerHoverBg, hoverBlend);
            borderCol =
                !enabled ? ModalDivider
                : active ? AlertText
                : Vector4.Lerp(WithAlpha(AlertText, 0.55f), AlertText, hoverBlend);
            textCol = enabled ? AlertText : Muted;
        }
        else if (primary)
        {
            fill =
                !enabled ? SwitchOffBg
                : active ? HeaderPinkActive
                : Vector4.Lerp(HeaderPink, HeaderPinkHover, hoverBlend);
            textCol = enabled ? White : Muted;
        }
        else
        {
            fill =
                !enabled ? ListBg
                : active ? ModalButtonActive
                : Vector4.Lerp(ModalButtonBg, ModalButtonHover, hoverBlend);
            borderCol =
                !enabled ? ModalDivider
                : active ? ModalButtonHoverBorder
                : Vector4.Lerp(ModalButtonBorder, ModalButtonHoverBorder, hoverBlend);
            textCol = enabled ? Ink : Muted;
        }

        var vtxStart = draw.VtxBuffer.Size;
        var rounding = 7f * scale;
        if (enabled)
        {
            var shadowOffset = new Vector2(0f, 1.5f * scale);
            draw.AddRectFilled(
                pos + shadowOffset,
                pos + size + shadowOffset,
                Color(ScaleAlpha(Shadow, alpha * 0.72f)),
                rounding
            );
        }

        draw.AddRectFilled(pos, pos + size, Color(ScaleAlpha(fill, alpha)), rounding);

        if (enabled && !danger)
        {
            var facetCol = Color(ScaleAlpha(WithAlpha(White, primary ? 0.14f : 0.28f), alpha));
            draw.PushClipRect(pos, pos + size, true);
            draw.AddRectFilled(
                pos,
                pos + new Vector2(size.X, size.Y * 0.44f),
                facetCol,
                rounding,
                ImDrawFlags.RoundCornersTop
            );
            var triX = MathF.Min(size.X * 0.34f, 44f * scale);
            draw.AddTriangleFilled(
                pos + new Vector2(size.X - triX, 0f),
                pos + new Vector2(size.X, 0f),
                pos + new Vector2(size.X, size.Y * 0.72f),
                facetCol
            );
            draw.PopClipRect();
        }

        if (borderCol is { } border)
            draw.AddRect(
                pos,
                pos + size,
                Color(ScaleAlpha(border, alpha)),
                rounding,
                ImDrawFlags.None,
                MathF.Max(1f, scale)
            );

        var pressOffsetY = enabled && active ? 0.8f * scale : 0f;
        var fontSize = ImGui.GetFontSize() * 0.96f;
        var contentColor = Color(ScaleAlpha(textCol, alpha));
        if (loading)
        {
            var spinnerRadius = MathF.Min(5.5f * scale, size.Y * 0.22f);
            var spinnerGap = 6f * scale;
            var spinnerDiameter = spinnerRadius * 2f;
            var maxLabelW = MathF.Max(12f * scale, size.X - spinnerDiameter - spinnerGap - 14f * scale);
            var visibleLabel = TruncateSingleLine(label, fontSize, maxLabelW);
            var textSize = CalcTextSize(visibleLabel, fontSize);
            var contentW = spinnerDiameter + spinnerGap + textSize.X;
            var startX = pos.X + (size.X - contentW) * 0.5f;
            var centerY = pos.Y + size.Y * 0.5f + pressOffsetY;
            DrawMiniSpinner(
                draw,
                new Vector2(startX + spinnerRadius, centerY),
                spinnerRadius,
                contentColor,
                (float)ImGui.GetTime(),
                MathF.Max(1.5f, 1.75f * scale)
            );
            var textPos = new Vector2(startX + spinnerDiameter + spinnerGap, centerY - textSize.Y * 0.5f);
            if (primary || danger)
                AddBoldText(draw, textPos, fontSize, contentColor, visibleLabel, scale);
            else
                AddText(draw, textPos, fontSize, contentColor, visibleLabel);
        }
        else
        {
            var textSize = CalcTextSize(label, fontSize);
            var textPos = pos + (size - textSize) * 0.5f + new Vector2(0f, pressOffsetY);
            if (primary || danger)
                AddBoldText(draw, textPos, fontSize, contentColor, label, scale);
            else
                AddText(draw, textPos, fontSize, contentColor, label);
        }

        var pressScale = UpdatePressScale(id, enabled, active);
        ApplyPressScale(draw, vtxStart, pos + size * 0.5f, pressScale);
        return clicked;
    }

    public static void SetTooltip(string text)
    {
        using var tooltip = BeginTooltip();
        ImGui.TextUnformatted(text);
    }

    public static TooltipScope BeginTooltip()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10f * scale, 6f * scale));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 6f * scale);
        ImGui.BeginTooltip();
        return new TooltipScope();
    }

    public readonly struct TooltipScope : IDisposable
    {
        public void Dispose()
        {
            ImGui.EndTooltip();
            ImGui.PopStyleVar(2);
        }
    }

    public static float MeasureCompactModalButton(string label, float scale, float maxWidth) =>
        MathF.Min(maxWidth, CalcTextSize(label, ImGui.GetFontSize() * 0.96f).X + 20f * scale);

    public static bool DrawCompactModalButton(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 pos,
        Vector2 size,
        bool enabled,
        float scale,
        float alpha,
        bool loading = false
    )
    {
        var reserve = loading ? MathF.Min(5.5f * scale, size.Y * 0.22f) * 2f + 6f * scale : 0f;
        var visibleLabel = TruncateSingleLine(
            label,
            ImGui.GetFontSize() * 0.96f,
            MathF.Max(12f * scale, size.X - 12f * scale - reserve)
        );
        var clicked = DrawModalButton(
            draw,
            id,
            visibleLabel,
            pos,
            size,
            primary: false,
            enabled,
            scale,
            alpha,
            loading: loading
        );
        if (enabled && visibleLabel != label && ImGui.IsItemHovered())
            SetTooltip(label);

        return clicked;
    }

    public static bool DrawToggleSwitch(
        ImDrawListPtr draw,
        string id,
        Vector2 pos,
        bool value,
        ref float anim,
        float scale,
        float alpha = 1f,
        bool interactive = true,
        bool? hoveredOverride = null
    )
    {
        var width = 44f * scale;
        var height = 24f * scale;
        var size = new Vector2(width, height);

        var clicked = false;
        var hovered = hoveredOverride ?? false;
        if (interactive && hoveredOverride is null)
        {
            ImGui.SetCursorScreenPos(pos);
            clicked = ImGui.InvisibleButton(id, size);
            hovered = ImGui.IsItemHovered();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var target = value ? 1f : 0f;
        var step = MathF.Min(1f, MathF.Max(0.001f, ImGui.GetIO().DeltaTime) * 12f);
        anim = anim < target ? MathF.Min(target, anim + step) : MathF.Max(target, anim - step);

        var hoverBlend = UpdateHoverBlend(id, hovered && (interactive || hoveredOverride.HasValue));
        var trackColor = Vector4.Lerp(SwitchOffBg, HeaderPink, anim);
        if (hoverBlend > 0.001f)
            trackColor = Vector4.Lerp(trackColor, value ? HeaderPinkHover : Divider, 0.25f * hoverBlend);

        draw.AddRectFilled(pos, pos + size, Color(ScaleAlpha(trackColor, alpha)), height * 0.5f);
        var trackBorder = Vector4.Lerp(BadgeBorder, ThemeAccentOnLight(), anim);
        draw.AddRect(
            pos,
            pos + size,
            Color(ScaleAlpha(trackBorder, alpha)),
            height * 0.5f,
            ImDrawFlags.None,
            MathF.Max(1f, scale)
        );

        var thumbRadius = 9f * scale;
        var inset = 3f * scale + thumbRadius;
        var thumbX = pos.X + inset + (width - inset * 2f) * anim;
        var thumbCenter = new Vector2(thumbX, pos.Y + height * 0.5f);
        draw.AddCircleFilled(
            thumbCenter + new Vector2(0, 1.5f * scale),
            thumbRadius,
            Color(ScaleAlpha(Hex(0x000000, 0.18f), alpha)),
            24
        );
        draw.AddCircleFilled(thumbCenter, thumbRadius, Color(ScaleAlpha(White, alpha)), 24);
        return clicked;
    }

    public static float MeasureBaRadioBooleanGroup(
        string onLabel,
        string offLabel,
        float fontSize,
        float scale,
        out float onOptionWidth,
        out float offOptionWidth
    )
    {
        var diameter = 18f * scale;
        var labelGap = 6f * scale;
        var optionGap = 16f * scale;
        onOptionWidth = diameter + labelGap + CalcTextSize(onLabel, fontSize).X;
        offOptionWidth = diameter + labelGap + CalcTextSize(offLabel, fontSize).X;
        return onOptionWidth + optionGap + offOptionWidth;
    }

    public static bool DrawBaRadioBooleanGroup(
        ImDrawListPtr draw,
        string idPrefix,
        Vector2 pos,
        float height,
        string onLabel,
        string offLabel,
        float fontSize,
        bool value,
        ref float anim,
        float scale,
        float alpha,
        bool interactive,
        out bool newValue
    )
    {
        var target = value ? 1f : 0f;
        var step = MathF.Min(1f, MathF.Max(0.001f, ImGui.GetIO().DeltaTime) * 12f);
        anim = anim < target ? MathF.Min(target, anim + step) : MathF.Max(target, anim - step);

        _ = MeasureBaRadioBooleanGroup(onLabel, offLabel, fontSize, scale, out var onOptionW, out var offOptionW);
        var optionGap = 16f * scale;
        var onClicked = DrawBaRadioOption(
            draw,
            $"{idPrefix}-on",
            pos,
            new Vector2(onOptionW, height),
            onLabel,
            fontSize,
            anim,
            scale,
            alpha,
            interactive
        );
        var offClicked = DrawBaRadioOption(
            draw,
            $"{idPrefix}-off",
            new Vector2(pos.X + onOptionW + optionGap, pos.Y),
            new Vector2(offOptionW, height),
            offLabel,
            fontSize,
            1f - anim,
            scale,
            alpha,
            interactive
        );

        if (onClicked && !value)
        {
            newValue = true;
            return true;
        }

        if (offClicked && value)
        {
            newValue = false;
            return true;
        }

        newValue = value;
        return false;
    }

    private static bool DrawBaRadioOption(
        ImDrawListPtr draw,
        string id,
        Vector2 pos,
        Vector2 size,
        string label,
        float fontSize,
        float selectedAmount,
        float scale,
        float alpha,
        bool interactive
    )
    {
        var clicked = false;
        var hovered = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(pos);
            clicked = ImGui.InvisibleButton(id, size);
            hovered = ImGui.IsItemHovered();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var hoverBlend = UpdateHoverBlend(id, interactive && hovered);
        if (hoverBlend > 0.001f)
        {
            var padX = 4f * scale;
            draw.AddRectFilled(
                new Vector2(pos.X - padX, pos.Y),
                new Vector2(pos.X + size.X + padX, pos.Y + size.Y),
                Color(ScaleAlpha(MenuHoverBg, alpha * 0.55f * hoverBlend)),
                5f * scale
            );
        }

        var radius = 9f * scale;
        var labelGap = 6f * scale;
        var center = new Vector2(pos.X + radius, pos.Y + size.Y * 0.5f);
        DrawBaRadioCircle(draw, center, radius, selectedAmount, scale, alpha, hoverBlend);

        var textSize = CalcTextSize(label, fontSize);
        var textBlend = MathF.Max(selectedAmount, 0.55f * hoverBlend);
        var textCol = Vector4.Lerp(Hex(0x788590), Ink, textBlend);
        AddText(
            draw,
            new Vector2(pos.X + radius * 2f + labelGap, pos.Y + (size.Y - textSize.Y) * 0.5f),
            fontSize,
            Color(ScaleAlpha(textCol, alpha)),
            label
        );
        return clicked;
    }

    private static void DrawBaRadioCircle(
        ImDrawListPtr draw,
        Vector2 center,
        float radius,
        float selectedAmount,
        float scale,
        float alpha,
        float hoverBlend
    )
    {
        // BA circular radio: white outer ring with subtle border and 130deg cyan gradient center.
        draw.AddCircleFilled(center, radius, Color(ScaleAlpha(White, alpha)), 24);

        var borderCol = Vector4.Lerp(Hex(0xADB9BF), Hex(0x8BA6B4), selectedAmount);
        if (hoverBlend > 0.001f)
            borderCol = Vector4.Lerp(borderCol, Hex(0x699AAD), 0.45f * hoverBlend);
        draw.AddCircle(center, radius, Color(ScaleAlpha(borderCol, alpha)), 24, MathF.Max(1f, 1.15f * scale));

        if (selectedAmount > 0.01f)
        {
            var ringGap = MathF.Max(2.2f, 2.8f * scale);
            var dotRadius = MathF.Max(1.5f, (radius - ringGap) * selectedAmount);
            var gradTopLeft = Hex(0x96EFFF);
            var gradBottomRight = Hex(0x35B8EE);
            if (hoverBlend > 0.001f)
                gradTopLeft = Vector4.Lerp(gradTopLeft, White, 0.12f * hoverBlend);

            var vtxStart = draw.VtxBuffer.Size;
            draw.AddCircleFilled(center, dotRadius, Color(ScaleAlpha(White, alpha)), 24);
            var gradOffset = new Vector2(dotRadius * 0.77f, dotRadius * 0.64f);
            ShadeLinearGradient(
                draw,
                vtxStart,
                center - gradOffset,
                center + gradOffset,
                ScaleAlpha(gradTopLeft, alpha * selectedAmount),
                ScaleAlpha(gradBottomRight, alpha * selectedAmount)
            );
        }
    }

    public static bool DrawBaSlider(
        ImDrawListPtr draw,
        string id,
        Vector2 pos,
        Vector2 size,
        ref int value,
        int min,
        int max,
        float scale,
        float alpha,
        bool interactive,
        out bool isActive
    )
    {
        var clampedMin = Math.Min(min, max);
        var clampedMax = Math.Max(min, max);
        value = Math.Clamp(value, clampedMin, clampedMax);

        var capRadius = 6.5f * scale;
        var thumbRadius = 7.2f * scale;
        var edgeInset = MathF.Max(capRadius, thumbRadius) + 2f * scale;
        var trackStartX = pos.X + edgeInset;
        var trackEndX = MathF.Max(trackStartX + 1f, pos.X + size.X - edgeInset);
        var centerY = pos.Y + size.Y * 0.5f;

        var hovered = false;
        var focused = false;
        isActive = false;
        var changed = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(pos);
            _ = ImGui.InvisibleButton(id, size);
            hovered = ImGui.IsItemHovered();
            isActive = ImGui.IsItemActive();
            focused = ImGui.IsItemFocused();
            if (hovered || isActive)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

            if (isActive)
            {
                var mouseX = ImGui.GetIO().MousePos.X;
                var ratio = Math.Clamp((mouseX - trackStartX) / (trackEndX - trackStartX), 0f, 1f);
                var updated = (int)MathF.Round(clampedMin + ratio * (clampedMax - clampedMin));
                if (updated != value)
                {
                    value = updated;
                    changed = true;
                }
            }
            else if (focused && !ImGui.GetIO().WantTextInput)
            {
                var step = ImGui.GetIO().KeyShift ? 5 : 1;
                var updated = value;
                if (ImGui.IsKeyPressed(ImGuiKey.LeftArrow) || ImGui.IsKeyPressed(ImGuiKey.DownArrow))
                    updated = Math.Clamp(value - step, clampedMin, clampedMax);
                else if (ImGui.IsKeyPressed(ImGuiKey.RightArrow) || ImGui.IsKeyPressed(ImGuiKey.UpArrow))
                    updated = Math.Clamp(value + step, clampedMin, clampedMax);
                else if (ImGui.IsKeyPressed(ImGuiKey.Home))
                    updated = clampedMin;
                else if (ImGui.IsKeyPressed(ImGuiKey.End))
                    updated = clampedMax;

                if (updated != value)
                {
                    value = updated;
                    changed = true;
                }
            }
        }

        // BA volume-style slider: light gray track with circular gray end caps and cyan gradient thumb.
        var trackHalfH = 2.25f * scale;
        var trackColor = Color(ScaleAlpha(Hex(0xCDD5D9), alpha));
        var endCapColor = Color(ScaleAlpha(Hex(0xD0D7DA), alpha));
        draw.AddCircleFilled(new Vector2(trackStartX, centerY), capRadius, endCapColor, 20);
        draw.AddCircleFilled(new Vector2(trackEndX, centerY), capRadius, endCapColor, 20);
        draw.AddRectFilled(
            new Vector2(trackStartX, centerY - trackHalfH),
            new Vector2(trackEndX, centerY + trackHalfH),
            trackColor,
            trackHalfH
        );

        var t = clampedMax > clampedMin ? (float)(value - clampedMin) / (clampedMax - clampedMin) : 0f;
        var thumbCenter = new Vector2(float.Lerp(trackStartX, trackEndX, t), centerY);
        var emphasisBlend = UpdateHoverBlend(id, interactive && (hovered || isActive || focused));
        var haloRadius = thumbRadius + float.Lerp(2.2f, 3.2f, emphasisBlend) * scale;
        var haloAlpha = float.Lerp(0.67f, 0.85f, emphasisBlend);
        draw.AddCircleFilled(thumbCenter, haloRadius, Color(ScaleAlpha(Hex(0xCBD6DC, haloAlpha), alpha)), 24);

        var gradTopLeft = Hex(0x9AF0FF);
        var gradBottomRight = Hex(0x36B8EE);
        if (isActive)
        {
            gradTopLeft = Vector4.Lerp(gradTopLeft, White, 0.14f);
            gradBottomRight = Vector4.Lerp(gradBottomRight, Hex(0x28A7DF), 0.18f);
        }
        else if (emphasisBlend > 0.001f)
        {
            gradTopLeft = Vector4.Lerp(gradTopLeft, White, 0.10f * emphasisBlend);
        }

        var vtxStart = draw.VtxBuffer.Size;
        draw.AddCircleFilled(thumbCenter, thumbRadius, Color(ScaleAlpha(White, alpha)), 24);
        ShadeLinearGradient(
            draw,
            vtxStart,
            thumbCenter - new Vector2(thumbRadius * 0.75f, thumbRadius * 0.75f),
            thumbCenter + new Vector2(thumbRadius * 0.75f, thumbRadius * 0.75f),
            ScaleAlpha(gradTopLeft, alpha),
            ScaleAlpha(gradBottomRight, alpha)
        );

        var borderCol = Vector4.Lerp(Hex(0x699AAD), Hex(0x4F87A0), emphasisBlend);
        draw.AddCircle(thumbCenter, thumbRadius, Color(ScaleAlpha(borderCol, alpha)), 24, MathF.Max(1f, 1.1f * scale));
        return changed;
    }

    private static unsafe void ShadeLinearGradient(
        ImDrawListPtr draw,
        int vtxStart,
        Vector2 start,
        Vector2 end,
        Vector4 startColor,
        Vector4 endColor
    )
    {
        var safeStart = Math.Max(0, vtxStart);
        var safeEnd = draw.VtxBuffer.Size;
        if (safeStart >= safeEnd)
            return;

        var dir = end - start;
        var lenSq = dir.LengthSquared();
        if (lenSq <= 0.0001f)
            return;

        var data = draw.VtxBuffer.Data;
        for (var i = safeStart; i < safeEnd; i++)
        {
            var t = Math.Clamp(Vector2.Dot(data[i].Pos - start, dir) / lenSq, 0f, 1f);
            data[i].Col = Color(Vector4.Lerp(startColor, endColor, t));
        }
    }

    public static bool DrawProfileChatButton(ImDrawListPtr draw, string id, Vector2 center, float radius, float scale)
    {
        var topLeft = center - new Vector2(radius);
        ImGui.SetCursorScreenPos(topLeft);
        var clicked = ImGui.InvisibleButton(id, new Vector2(radius * 2f));
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var pressScale = UpdatePressScale(id, enabled: true, active);
        DrawProfileChatButtonVisuals(draw, center, radius, hovered, active, scale, pressScale);
        return clicked;
    }

    public static void DrawProfileChatButtonVisuals(
        ImDrawListPtr draw,
        Vector2 center,
        float radius,
        bool hovered,
        bool active,
        float scale,
        float pressScale = 1f
    )
    {
        var vtxStart = draw.VtxBuffer.Size;
        draw.AddCircleFilled(center + new Vector2(0, 2f * scale), radius, Color(Shadow), 32);
        var fill =
            active ? Vector4.Lerp(RailBg, Hex(0x000000), 0.16f)
            : hovered ? RailActive
            : RailBg;
        draw.AddCircleFilled(center, radius, Color(fill), 32);
        DrawChatIcon(draw, center + new Vector2(0, 0.5f * scale), radius * 1.15f, Color(White), Color(fill));
        ApplyPressScale(draw, vtxStart, center, pressScale);
    }

    public static bool SkewButton(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 position,
        Vector2 size,
        float scale,
        bool cornerIndicator = true,
        Vector4? indicatorColor = null
    )
    {
        ImGui.SetCursorScreenPos(position);
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var vtxStart = draw.VtxBuffer.Size;
        // Parallelogram matching MomoTalk CSS transform: skew(-15deg)
        const float skewSlope = 0.24f;
        var skew = size.Y * skewSlope;
        var p1 = position + new Vector2(skew, 0);
        var p2 = position + new Vector2(size.X, 0);
        var p3 = position + new Vector2(size.X - skew, size.Y);
        var p4 = position + new Vector2(0, size.Y);

        var shadowOffset = new Vector2(0, 2f * scale);
        draw.AddQuadFilled(p1 + shadowOffset, p2 + shadowOffset, p3 + shadowOffset, p4 + shadowOffset, Color(Shadow));

        var hoverBlend = UpdateRowHighlight(id, selected: false, hovered: hovered || active);
        var fill = Vector4.Lerp(White, ListHover, active ? 1f : hoverBlend);
        draw.AddQuadFilled(p1, p2, p3, p4, Color(fill));
        draw.AddQuad(p1, p2, p3, p4, Color(InputBorder), MathF.Max(1f, scale));

        if (cornerIndicator)
        {
            var insetX = 4.5f * scale;
            var insetY = 4.5f * scale;
            var tri = 7.5f * scale;
            var corner = p2 + new Vector2(-insetX - insetY * skewSlope, insetY);
            draw.AddTriangleFilled(
                corner + new Vector2(-tri, 0f),
                corner,
                corner + new Vector2(-tri * skewSlope, tri),
                Color(indicatorColor ?? RailBg)
            );
        }

        var fontSize = ImGui.GetFontSize() * 0.94f;
        var visibleLabel = TruncateSingleLine(label, fontSize, MathF.Max(16f * scale, size.X - skew * 2f - 8f * scale));
        var textSize = CalcTextSize(visibleLabel, fontSize);
        var textPos = position + (size - textSize) * 0.5f;
        AddBoldText(draw, textPos, fontSize, Color(Ink), visibleLabel, scale);
        ApplyPressScale(draw, vtxStart, position + size * 0.5f, UpdatePressScale(id, enabled: true, active));
        return clicked;
    }

    public static bool SkewSortOrderButton(
        ImDrawListPtr draw,
        string id,
        bool ascending,
        Vector2 position,
        Vector2 size,
        float scale
    )
    {
        ImGui.SetCursorScreenPos(position);
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var vtxStart = draw.VtxBuffer.Size;
        const float skewSlope = 0.24f;
        var skew = size.Y * skewSlope;
        var p1 = position + new Vector2(skew, 0);
        var p2 = position + new Vector2(size.X, 0);
        var p3 = position + new Vector2(size.X - skew, size.Y);
        var p4 = position + new Vector2(0, size.Y);

        var shadowOffset = new Vector2(0, 2f * scale);
        draw.AddQuadFilled(p1 + shadowOffset, p2 + shadowOffset, p3 + shadowOffset, p4 + shadowOffset, Color(Shadow));

        var hoverBlend = UpdateRowHighlight(id, selected: false, hovered: hovered || active);
        var fill = Vector4.Lerp(White, ListHover, active ? 1f : hoverBlend);
        draw.AddQuadFilled(p1, p2, p3, p4, Color(fill));
        draw.AddQuad(p1, p2, p3, p4, Color(InputBorder), MathF.Max(1f, scale));

        var col = Color(Ink);
        var center = position + size * 0.5f;
        var iconH = 12f * scale;
        var topY = center.Y - iconH * 0.5f;
        var barX = center.X - 8.5f * scale;
        var barW = 8.5f * scale;
        var barH = MathF.Max(1.8f, 2f * scale);

        draw.AddRectFilled(new Vector2(barX, topY), new Vector2(barX + barW, topY + barH), col);
        draw.AddRectFilled(
            new Vector2(barX, center.Y - barH * 0.5f),
            new Vector2(barX + barW, center.Y + barH * 0.5f),
            col
        );
        draw.AddRectFilled(new Vector2(barX, topY + iconH - barH), new Vector2(barX + barW, topY + iconH), col);

        var arrowX = center.X + 4.8f * scale;
        var shaftHalf = MathF.Max(0.9f, 1.0f * scale);
        var headW = 3.8f * scale;
        var headH = 4.6f * scale;
        if (ascending)
        {
            draw.AddTriangleFilled(
                new Vector2(arrowX, topY),
                new Vector2(arrowX - headW, topY + headH),
                new Vector2(arrowX + headW, topY + headH),
                col
            );
            draw.AddRectFilled(
                new Vector2(arrowX - shaftHalf, topY + headH - 0.5f),
                new Vector2(arrowX + shaftHalf, topY + iconH),
                col
            );
        }
        else
        {
            var bottomY = topY + iconH;
            draw.AddRectFilled(
                new Vector2(arrowX - shaftHalf, topY),
                new Vector2(arrowX + shaftHalf, bottomY - headH + 0.5f),
                col
            );
            draw.AddTriangleFilled(
                new Vector2(arrowX, bottomY),
                new Vector2(arrowX - headW, bottomY - headH),
                new Vector2(arrowX + headW, bottomY - headH),
                col
            );
        }

        ApplyPressScale(draw, vtxStart, position + size * 0.5f, UpdatePressScale(id, enabled: true, active));
        return clicked;
    }
}
