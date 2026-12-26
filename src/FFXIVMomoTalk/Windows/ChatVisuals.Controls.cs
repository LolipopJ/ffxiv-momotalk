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
        bool danger = false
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

        Vector4 fill;
        Vector4 textCol;
        Vector4? borderCol = null;
        if (danger && primary)
        {
            fill =
                !enabled ? SwitchOffBg
                : active ? DangerButtonActive
                : hovered ? DangerButtonHover
                : DangerButton;
            textCol = enabled ? White : Muted;
        }
        else if (danger)
        {
            fill =
                !enabled ? ListBg
                : active || hovered ? DangerHoverBg
                : White;
            borderCol =
                !enabled ? ModalDivider
                : hovered || active ? AlertText
                : WithAlpha(AlertText, 0.45f);
            textCol = enabled ? AlertText : Muted;
        }
        else if (primary)
        {
            fill =
                !enabled ? SwitchOffBg
                : active ? HeaderPinkActive
                : hovered ? HeaderPinkHover
                : HeaderPink;
            textCol = enabled ? White : Muted;
        }
        else
        {
            fill =
                !enabled ? ListBg
                : active ? ModalButtonActive
                : hovered ? ModalButtonHover
                : ModalButtonBg;
            borderCol =
                !enabled ? ModalDivider
                : hovered || active ? ModalButtonHoverBorder
                : ModalButtonBorder;
            textCol = enabled ? Ink : Muted;
        }

        var rounding = 7f * scale;
        draw.AddRectFilled(pos, pos + size, Color(ScaleAlpha(fill, alpha)), rounding);
        if (borderCol is { } border)
            draw.AddRect(
                pos,
                pos + size,
                Color(ScaleAlpha(border, alpha)),
                rounding,
                ImDrawFlags.None,
                MathF.Max(1f, scale)
            );

        var pressOffsetY = enabled && active ? 1f * scale : 0f;
        var fontSize = ImGui.GetFontSize() * 0.96f;
        var textSize = CalcTextSize(label, fontSize);
        var textPos = pos + (size - textSize) * 0.5f + new Vector2(0, pressOffsetY);
        if (primary)
            AddBoldText(draw, textPos, fontSize, Color(ScaleAlpha(textCol, alpha)), label, scale);
        else
            AddText(draw, textPos, fontSize, Color(ScaleAlpha(textCol, alpha)), label);

        return clicked;
    }

    public static ImRaii.ColorDisposable PushSettingsComboColors() =>
        ImRaii
            .PushColor(ImGuiCol.Text, Ink)
            .Push(ImGuiCol.FrameBg, ModalButtonBg)
            .Push(ImGuiCol.FrameBgHovered, ModalButtonHover)
            .Push(ImGuiCol.Button, ModalButtonBg)
            .Push(ImGuiCol.ButtonHovered, ModalButtonHover)
            .Push(ImGuiCol.ButtonActive, ModalButtonActive)
            .Push(ImGuiCol.Border, ModalButtonBorder)
            .Push(ImGuiCol.PopupBg, White)
            .Push(ImGuiCol.Header, ModalButtonBg)
            .Push(ImGuiCol.HeaderHovered, ModalButtonHover)
            .Push(ImGuiCol.HeaderActive, ModalButtonActive);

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

    public static ImRaii.StyleDisposable PushSettingsComboStyle(float height, float scale)
    {
        var paddingY = MathF.Max(0f, (height - ImGui.GetFontSize()) * 0.5f);
        return ImRaii
            .PushStyle(ImGuiStyleVar.FramePadding, new Vector2(10f * scale, paddingY))
            .Push(ImGuiStyleVar.FrameRounding, 7f * scale)
            .Push(ImGuiStyleVar.FrameBorderSize, MathF.Max(1f, scale))
            .Push(ImGuiStyleVar.WindowPadding, new Vector2(0f, 4f * scale))
            .Push(ImGuiStyleVar.ItemSpacing, new Vector2(0f, 2f * scale))
            .Push(ImGuiStyleVar.PopupRounding, 7f * scale)
            .Push(ImGuiStyleVar.PopupBorderSize, MathF.Max(1f, scale))
            .Push(ImGuiStyleVar.SelectableTextAlign, new Vector2(0f, 0.5f));
    }

    public static ImRaii.ComboDisposable BeginSettingsCombo(string id, string label, Vector2 pos, float width)
    {
        ImGui.SetCursorScreenPos(pos);
        ImGui.SetNextItemWidth(width);
        var frameWidth = ImGui.CalcItemWidth();
        ImGui.SetNextWindowSizeConstraints(new Vector2(frameWidth, 0), new Vector2(frameWidth, float.MaxValue));
        var labelWidth = frameWidth - ImGui.GetFrameHeight() - 2f * ImGui.GetStyle().FramePadding.X;
        var preview = TruncateSingleLine(label, ImGui.GetFontSize(), labelWidth);
        var combo = ImRaii.Combo(id, preview);
        if (!combo && ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (preview != label)
                SetTooltip(label);
        }

        return combo;
    }

    public static bool SelectSettingsOption(string label, string id, bool selected, float height)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var textPadX = 10f * scale;
        var winPos = ImGui.GetWindowPos();
        var winSize = ImGui.GetWindowSize();
        var scrollbarW = ImGui.GetScrollMaxY() > 0f ? ImGui.GetStyle().ScrollbarSize : 0f;
        var fullWidth = MathF.Max(1f, winSize.X - scrollbarW);
        var fontSize = ImGui.GetFontSize();
        var visibleLabel = TruncateSingleLine(label, fontSize, MathF.Max(0f, fullWidth - textPadX * 2f));

        bool clicked;
        using (
            ImRaii
                .PushColor(ImGuiCol.Header, Vector4.Zero)
                .Push(ImGuiCol.HeaderHovered, Vector4.Zero)
                .Push(ImGuiCol.HeaderActive, Vector4.Zero)
        )
            clicked = ImGui.Selectable($"###{id}", selected, ImGuiSelectableFlags.None, new Vector2(0f, height));

        var itemMin = ImGui.GetItemRectMin();
        var itemMax = ImGui.GetItemRectMax();
        var rowMin = new Vector2(winPos.X, itemMin.Y);
        var rowMax = new Vector2(winPos.X + fullWidth, itemMax.Y);
        var hovered = ImGui.IsItemHovered() || (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(rowMin, rowMax));
        var active = ImGui.IsItemActive() || (hovered && ImGui.IsMouseDown(ImGuiMouseButton.Left));
        if (!clicked && hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            clicked = true;
            ImGui.CloseCurrentPopup();
        }

        var draw = ImGui.GetWindowDrawList();
        if (active || hovered || selected)
        {
            var bg =
                active ? ModalButtonActive
                : hovered ? ModalButtonHover
                : ModalButtonBg;
            var bgMin = new Vector2(MathF.Max(rowMin.X, draw.GetClipRectMin().X), rowMin.Y);
            var bgMax = new Vector2(MathF.Min(rowMax.X, draw.GetClipRectMax().X), rowMax.Y);
            draw.AddRectFilled(bgMin, bgMax, Color(bg), 5f * scale);
        }

        var textSize = CalcTextSize(visibleLabel, fontSize);
        var textPos = new Vector2(rowMin.X + textPadX, rowMin.Y + ((rowMax.Y - rowMin.Y) - textSize.Y) * 0.5f);
        AddText(draw, textPos, fontSize, Color(Ink), visibleLabel);

        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (visibleLabel != label)
                SetTooltip(label);
        }

        if (selected)
            ImGui.SetItemDefaultFocus();

        return clicked;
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
        float alpha
    )
    {
        var visibleLabel = TruncateSingleLine(label, ImGui.GetFontSize() * 0.96f, size.X - 12f * scale);
        var clicked = DrawModalButton(draw, id, visibleLabel, pos, size, primary: false, enabled, scale, alpha);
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
        bool interactive = true
    )
    {
        var width = 44f * scale;
        var height = 24f * scale;
        var size = new Vector2(width, height);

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

        var target = value ? 1f : 0f;
        var step = MathF.Min(1f, MathF.Max(0.001f, ImGui.GetIO().DeltaTime) * 12f);
        anim = anim < target ? MathF.Min(target, anim + step) : MathF.Max(target, anim - step);

        var trackColor = Vector4.Lerp(SwitchOffBg, HeaderPink, anim);
        if (hovered)
            trackColor = Vector4.Lerp(trackColor, value ? HeaderPinkHover : Divider, 0.25f);

        draw.AddRectFilled(pos, pos + size, Color(ScaleAlpha(trackColor, alpha)), height * 0.5f);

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

    public static bool DrawProfileChatButton(ImDrawListPtr draw, string id, Vector2 center, float radius, float scale)
    {
        var topLeft = center - new Vector2(radius);
        ImGui.SetCursorScreenPos(topLeft);
        var clicked = ImGui.InvisibleButton(id, new Vector2(radius * 2f));
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();

        DrawProfileChatButtonVisuals(draw, center, radius, hovered, active, scale);
        return clicked;
    }

    public static void DrawProfileChatButtonVisuals(
        ImDrawListPtr draw,
        Vector2 center,
        float radius,
        bool hovered,
        bool active,
        float scale
    )
    {
        draw.AddCircleFilled(center + new Vector2(0, 2f * scale), radius, Color(Shadow), 32);
        var fill =
            active ? RailBg
            : hovered ? RailActive
            : RailBg;
        draw.AddCircleFilled(center, radius, Color(fill), 32);
        DrawChatIcon(draw, center + new Vector2(0, 0.5f * scale), radius * 1.15f, Color(White), Color(fill));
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

        // Parallelogram matching MomoTalk CSS transform: skew(-15deg)
        var skew = size.Y * 0.24f;
        var p1 = position + new Vector2(skew, 0);
        var p2 = position + new Vector2(size.X, 0);
        var p3 = position + new Vector2(size.X - skew, size.Y);
        var p4 = position + new Vector2(0, size.Y);

        var shadowOffset = new Vector2(0, 2f * scale);
        draw.AddQuadFilled(p1 + shadowOffset, p2 + shadowOffset, p3 + shadowOffset, p4 + shadowOffset, Color(Shadow));

        var fill =
            active ? Divider
            : hovered ? ListHover
            : White;
        draw.AddQuadFilled(p1, p2, p3, p4, Color(fill));
        draw.AddQuad(p1, p2, p3, p4, Color(InputBorder), MathF.Max(1f, scale));

        if (cornerIndicator)
        {
            var tri = 7f * scale;
            draw.AddTriangleFilled(
                p2 + new Vector2(-tri, 0),
                p2,
                p2 + new Vector2(-tri * 0.24f, tri),
                Color(indicatorColor ?? RailBg)
            );
        }

        var fontSize = ImGui.GetFontSize() * 0.94f;
        var visibleLabel = TruncateSingleLine(label, fontSize, MathF.Max(16f * scale, size.X - skew * 2f - 8f * scale));
        var textSize = CalcTextSize(visibleLabel, fontSize);
        var textPos = position + (size - textSize) * 0.5f;
        AddBoldText(draw, textPos, fontSize, Color(Ink), visibleLabel, scale);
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

        var skew = size.Y * 0.24f;
        var p1 = position + new Vector2(skew, 0);
        var p2 = position + new Vector2(size.X, 0);
        var p3 = position + new Vector2(size.X - skew, size.Y);
        var p4 = position + new Vector2(0, size.Y);

        var shadowOffset = new Vector2(0, 2f * scale);
        draw.AddQuadFilled(p1 + shadowOffset, p2 + shadowOffset, p3 + shadowOffset, p4 + shadowOffset, Color(Shadow));

        var fill =
            active ? Divider
            : hovered ? ListHover
            : White;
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

        return clicked;
    }

    public static ContextMenuScope BeginContextMenu(string id, float scale)
    {
        ImGui.PushStyleColor(ImGuiCol.PopupBg, White);
        ImGui.PushStyleColor(ImGuiCol.Border, InputBorder);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 8f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, MathF.Max(1f, scale));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(6f, 6f) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0f, 2f * scale));
        return new ContextMenuScope(ImGui.BeginPopup(id));
    }

    private const float ContextMenuIconSlot = 14f;
    private const float ContextMenuIconGap = 8f;

    public static float ContextMenuItemExtraWidth(float scale, bool hasIcon = false, bool hasSubMenu = false) =>
        24f * scale
        + (hasIcon ? (ContextMenuIconSlot + ContextMenuIconGap) * scale : 0f)
        + (hasSubMenu ? 22f * scale : 0f);

    public static bool ContextMenuItem(
        string id,
        string label,
        float width,
        float scale,
        bool danger = false,
        bool enabled = true,
        string? disabledTooltip = null,
        ContextMenuIcon icon = ContextMenuIcon.None
    )
    {
        var height = 30f * scale;
        var fontSize = ImGui.GetFontSize() * 0.96f;
        var textSize = CalcTextSize(label, fontSize);
        var hasIcon = icon != ContextMenuIcon.None;
        var origin = ImGui.GetCursorScreenPos();
        var size = new Vector2(MathF.Max(width, textSize.X + ContextMenuItemExtraWidth(scale, hasIcon)), height);
        bool clicked;
        using (ImRaii.Disabled(!enabled))
            clicked = ImGui.InvisibleButton(id, size);
        var rawHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
        var hovered = enabled && rawHovered;

        var draw = ImGui.GetWindowDrawList();
        var rowBg = hovered ? (danger ? DangerHoverBg : ListHover) : White;
        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            draw.AddRectFilled(origin, origin + size, Color(rowBg), 6f * scale);
        }
        else if (!enabled && rawHovered && !string.IsNullOrEmpty(disabledTooltip))
        {
            SetTooltip(disabledTooltip);
        }

        var textCol = Color(
            !enabled ? Muted
            : danger ? AlertText
            : Ink
        );
        var textX = origin.X + 12f * scale;
        if (hasIcon)
        {
            var iconCenter = new Vector2(textX + ContextMenuIconSlot * 0.5f * scale, origin.Y + height * 0.5f);
            DrawContextMenuIcon(draw, icon, iconCenter, 13.5f * scale, textCol, Color(rowBg));
            textX += (ContextMenuIconSlot + ContextMenuIconGap) * scale;
        }

        var textPos = new Vector2(textX, origin.Y + (height - textSize.Y) * 0.5f);
        AddText(draw, textPos, fontSize, textCol, label);

        if (clicked && enabled)
            ImGui.CloseCurrentPopup();

        return clicked && enabled;
    }

    public static void ContextMenuSeparator(float width, float scale)
    {
        var height = 9f * scale;
        var origin = ImGui.GetCursorScreenPos();
        var availW = MathF.Max(width, ImGui.GetContentRegionAvail().X);
        var lineY = MathF.Round(origin.Y + height * 0.5f);
        var insetX = 6f * scale;
        ImGui
            .GetWindowDrawList()
            .AddLine(
                new Vector2(origin.X + insetX, lineY),
                new Vector2(origin.X + availW - insetX, lineY),
                Color(Divider),
                MathF.Max(1f, scale)
            );
        ImGui.Dummy(new Vector2(availW, height));
    }

    public static ContextSubMenuScope BeginContextSubMenu(
        string id,
        string label,
        float width,
        float scale,
        bool enabled = true,
        string? disabledTooltip = null,
        ContextMenuIcon icon = ContextMenuIcon.None
    )
    {
        var height = 30f * scale;
        var fontSize = ImGui.GetFontSize() * 0.96f;
        var textSize = CalcTextSize(label, fontSize);
        var hasIcon = icon != ContextMenuIcon.None;
        var itemWidth = MathF.Max(width, textSize.X + ContextMenuItemExtraWidth(scale, hasIcon, hasSubMenu: true));
        var origin = ImGui.GetCursorScreenPos();
        var parentDraw = ImGui.GetWindowDrawList();

        // Reserve minimum width on frame 1 so the parent popup auto-sizes cleanly before drawing BeginMenu.
        ImGui.Dummy(new Vector2(itemWidth, 0f));
        ImGui.SetCursorScreenPos(origin);
        var rowWidth = MathF.Max(itemWidth, ImGui.GetContentRegionAvail().X);

        var extraY = MathF.Max(0f, height - ImGui.GetFontSize());
        ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + extraY * 0.5f));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0f, extraY));
        ImGui.PushStyleColor(ImGuiCol.Text, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Header, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, Vector4.Zero);
        var isOpen = ImGui.BeginMenu($"###{id}", enabled);
        ImGui.PopStyleColor(5);
        ImGui.PopStyleVar(1);

        var rawHovered = !isOpen && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
        var hovered = enabled && rawHovered;
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        else if (!enabled && rawHovered && !string.IsNullOrEmpty(disabledTooltip))
            SetTooltip(disabledTooltip);

        var rowBg = isOpen || hovered ? ListHover : White;
        if (isOpen || hovered)
            parentDraw.AddRectFilled(origin, origin + new Vector2(rowWidth, height), Color(rowBg), 6f * scale);

        var fgCol = Color(enabled ? Ink : Muted);
        var textX = origin.X + 12f * scale;
        if (hasIcon)
        {
            var iconCenter = new Vector2(textX + ContextMenuIconSlot * 0.5f * scale, origin.Y + height * 0.5f);
            DrawContextMenuIcon(parentDraw, icon, iconCenter, 13.5f * scale, fgCol, Color(rowBg));
            textX += (ContextMenuIconSlot + ContextMenuIconGap) * scale;
        }

        var textPos = new Vector2(textX, origin.Y + (height - textSize.Y) * 0.5f);
        AddText(parentDraw, textPos, fontSize, fgCol, label);

        var chevronCenter = new Vector2(origin.X + rowWidth - 13f * scale, origin.Y + height * 0.5f);
        var halfH = 4f * scale;
        var halfW = 3f * scale;
        var stroke = MathF.Max(1.3f, 1.5f * scale);
        parentDraw.AddLine(
            chevronCenter + new Vector2(-halfW * 0.6f, -halfH),
            chevronCenter + new Vector2(halfW * 0.8f, 0f),
            fgCol,
            stroke
        );
        parentDraw.AddLine(
            chevronCenter + new Vector2(halfW * 0.8f, 0f),
            chevronCenter + new Vector2(-halfW * 0.6f, halfH),
            fgCol,
            stroke
        );

        return new ContextSubMenuScope(isOpen, origin, rowWidth, height);
    }

    public readonly struct ContextSubMenuScope(bool isOpen, Vector2 origin, float rowWidth, float height) : IDisposable
    {
        public bool IsOpen { get; } = isOpen;

        public void Dispose()
        {
            if (IsOpen)
                ImGui.EndMenu();

            ImGui.SetCursorScreenPos(origin);
            ImGui.Dummy(new Vector2(rowWidth, height));
        }
    }

    public readonly struct ContextMenuScope(bool isOpen) : IDisposable
    {
        public bool IsOpen { get; } = isOpen;

        public void Dispose()
        {
            if (IsOpen)
                ImGui.EndPopup();

            ImGui.PopStyleVar(4);
            ImGui.PopStyleColor(2);
        }
    }
}
