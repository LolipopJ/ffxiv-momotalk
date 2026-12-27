using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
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
        if (combo)
        {
            if (
                ImGui.IsWindowHovered(
                    ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem
                )
            )
                NoteClickEffectSurfaceHovered();
        }
        else if (ImGui.IsItemHovered())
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
                : hovered ? MenuHoverBg
                : ThemeSelectedRowBg();
            var bgMin = new Vector2(MathF.Max(rowMin.X, draw.GetClipRectMin().X), rowMin.Y);
            var bgMax = new Vector2(MathF.Min(rowMax.X, draw.GetClipRectMax().X), rowMax.Y);
            draw.AddRectFilled(bgMin, bgMax, Color(bg), 5f * scale);
            if (selected)
            {
                var barW = MathF.Max(2f, 2.5f * scale);
                var barInsetY = MathF.Min(4f * scale, (bgMax.Y - bgMin.Y) * 0.22f);
                draw.AddRectFilled(
                    new Vector2(bgMin.X + 1.5f * scale, bgMin.Y + barInsetY),
                    new Vector2(bgMin.X + 1.5f * scale + barW, bgMax.Y - barInsetY),
                    Color(ThemeAccentOnLight()),
                    barW * 0.5f
                );
            }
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

    public static ContextMenuScope BeginContextMenu(string id, float scale)
    {
        ImGui.PushStyleColor(ImGuiCol.PopupBg, White);
        ImGui.PushStyleColor(ImGuiCol.Border, InputBorder);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 8f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, MathF.Max(1f, scale));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(6f, 6f) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0f, 2f * scale));
        var isOpen = ImGui.BeginPopup(id);
        if (
            isOpen
            && ImGui.IsWindowHovered(
                ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem
            )
        )
            NoteClickEffectSurfaceHovered();

        return new ContextMenuScope(isOpen);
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
        var rowBg = hovered ? (danger ? DangerHoverBg : MenuHoverBg) : White;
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

        var rowBg = isOpen || hovered ? MenuHoverBg : White;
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
