using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private bool HasActiveTagFilter(string tag) =>
        sessionState.ActiveTagFilters.Any(existing => StringComparer.OrdinalIgnoreCase.Equals(existing, tag));

    private void AddActiveTagFilter(string tag)
    {
        if (!HasActiveTagFilter(tag))
        {
            sessionState.ActiveTagFilters.Add(tag);
            sessionState.TagFiltersVersion++;
        }
    }

    private void RemoveActiveTagFilter(string tag)
    {
        if (
            sessionState.ActiveTagFilters.RemoveAll(existing => StringComparer.OrdinalIgnoreCase.Equals(existing, tag))
            > 0
        )
            sessionState.TagFiltersVersion++;
    }

    private void ToggleActiveTagFilter(string tag)
    {
        if (HasActiveTagFilter(tag))
        {
            RemoveActiveTagFilter(tag);
        }
        else
        {
            sessionState.ActiveTagFilters.Add(tag);
            sessionState.TagFiltersVersion++;
        }
    }

    private int GetActiveTagFilterOrder(string tag)
    {
        var activeFilters = sessionState.ActiveTagFilters;
        for (var i = 0; i < activeFilters.Count; i++)
        {
            if (StringComparer.OrdinalIgnoreCase.Equals(activeFilters[i], tag))
                return i;
        }

        return int.MaxValue;
    }

    private bool MatchesFriendTagFilter(ulong contentId)
    {
        var activeFilters = sessionState.ActiveTagFilters;
        if (activeFilters.Count == 0)
            return true;

        if (!sessionState.FriendTags.TryGetValue(contentId, out var tags) || tags.Count == 0)
            return false;

        foreach (var filter in activeFilters)
        {
            if (!tags.Any(tag => StringComparer.OrdinalIgnoreCase.Equals(tag, filter)))
                return false;
        }

        return true;
    }

    private List<(string Tag, int Count)> CollectFriendTagCounts(SocialSnapshot snapshot)
    {
        var counts = new Dictionary<string, (string Display, int Count)>(StringComparer.OrdinalIgnoreCase);
        if (snapshot.Friends is not null)
        {
            foreach (var cid in snapshot.Friends.Keys)
            {
                if (!MatchesFriendTagFilter(cid))
                    continue;

                if (!sessionState.FriendTags.TryGetValue(cid, out var list))
                    continue;

                foreach (var tag in list)
                {
                    if (counts.TryGetValue(tag, out var existing))
                        counts[tag] = (existing.Display, existing.Count + 1);
                    else
                        counts[tag] = (tag, 1);
                }
            }
        }

        return counts
            .Values.OrderBy(entry => GetActiveTagFilterOrder(entry.Display))
            .ThenBy(entry => entry.Display, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void DrawContactsTagFilterPopup(SocialSnapshot snapshot, float scale)
    {
        var state = sessionState;
        var popupWidth = 228f * scale;
        ImGui.SetNextWindowPos(state.FilterPopupAnchor, ImGuiCond.Appearing);
        ImGui.SetNextWindowSize(new Vector2(popupWidth, 0f));

        using var colors = ImRaii
            .PushColor(ImGuiCol.PopupBg, ChatVisuals.White)
            .Push(ImGuiCol.Border, ChatVisuals.InputBorder);
        using var style = ImRaii
            .PushStyle(ImGuiStyleVar.PopupRounding, 10f * scale)
            .Push(ImGuiStyleVar.PopupBorderSize, MathF.Max(1f, scale))
            .Push(ImGuiStyleVar.WindowPadding, new Vector2(10f * scale));
        using var popup = ImRaii.Popup("##contacts-tag-filter-popup");
        if (!popup)
            return;

        if (
            ImGui.IsWindowHovered(
                ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem
            )
        )
            ChatVisuals.NoteClickEffectSurfaceHovered();

        var draw = ImGui.GetWindowDrawList();
        var origin = ImGui.GetCursorScreenPos();
        var innerW = MathF.Max(80f * scale, ImGui.GetContentRegionAvail().X);
        var headerH = 24f * scale;
        var winPos = ImGui.GetWindowPos();
        var winWidth = ImGui.GetWindowSize().X;
        var headerBandH = (origin.Y - winPos.Y) + headerH + 6f * scale;
        draw.AddRectFilled(
            winPos,
            new Vector2(winPos.X + winWidth, winPos.Y + headerBandH),
            ChatVisuals.Color(ChatVisuals.ModalHeaderBg),
            10f * scale,
            ImDrawFlags.RoundCornersTop
        );

        var titleFontSize = ImGui.GetFontSize() * 0.94f;
        var clearFontSize = ImGui.GetFontSize() * 0.86f;
        var clearLabel = Loc.Text("Clear");
        var clearSize = ChatVisuals.CalcTextSize(clearLabel, clearFontSize);
        var clearBtnSize = new Vector2(clearSize.X + 12f * scale, headerH);
        var clearPos = new Vector2(origin.X + innerW - clearBtnSize.X, origin.Y);

        var titleText = ChatVisuals.TruncateSingleLine(
            Loc.Text("FilterByTags"),
            titleFontSize,
            MathF.Max(40f * scale, innerW - clearBtnSize.X - 6f * scale)
        );
        var titleSize = ChatVisuals.CalcTextSize(titleText, titleFontSize);
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(origin.X, origin.Y + (headerH - titleSize.Y) * 0.5f),
            titleFontSize,
            ChatVisuals.Color(ChatVisuals.Ink),
            titleText,
            scale
        );

        var hasFilters = state.ActiveTagFilters.Count > 0;
        ImGui.SetCursorScreenPos(clearPos);
        bool clearClicked;
        using (ImRaii.Disabled(!hasFilters))
            clearClicked = ImGui.InvisibleButton("##filter-popup-clear", clearBtnSize);

        var clearHovered = hasFilters && ImGui.IsItemHovered();
        if (clearHovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            draw.AddRectFilled(
                clearPos,
                clearPos + clearBtnSize,
                ChatVisuals.Color(ChatVisuals.MenuHoverBg),
                5f * scale
            );
        }

        ChatVisuals.AddText(
            draw,
            clearPos + (clearBtnSize - clearSize) * 0.5f,
            clearFontSize,
            ChatVisuals.Color(hasFilters ? ChatVisuals.ThemeAccentOnLight() : ChatVisuals.Placeholder),
            clearLabel
        );
        if (clearClicked)
        {
            state.ActiveTagFilters.Clear();
            state.TagFiltersVersion++;
        }

        var dividerY = origin.Y + headerH + 6f * scale;
        draw.AddLine(
            new Vector2(winPos.X, dividerY),
            new Vector2(winPos.X + winWidth, dividerY),
            ChatVisuals.Color(ChatVisuals.ModalDivider),
            1f
        );

        var tagCounts = CollectFriendTagCounts(snapshot);
        var bodyY = dividerY + 6f * scale;
        ImGui.SetCursorScreenPos(new Vector2(origin.X, bodyY));

        if (tagCounts.Count == 0)
        {
            var emptyText = state.ActiveTagFilters.Count > 0 ? Loc.Text("NoMatchingFriends") : Loc.Text("NoTagsYet");
            var emptyFont = ImGui.GetFontSize() * 0.90f;
            var emptySize = ChatVisuals.CalcTextSize(emptyText, emptyFont, innerW);
            ChatVisuals.AddText(
                draw,
                new Vector2(origin.X, bodyY + 4f * scale),
                emptyFont,
                ChatVisuals.Color(ChatVisuals.Muted),
                emptyText,
                innerW
            );
            ImGui.Dummy(new Vector2(innerW, emptySize.Y + 10f * scale));
            return;
        }

        var hasChecked = tagCounts.Any(entry => HasActiveTagFilter(entry.Tag));
        var hasUnchecked = tagCounts.Any(entry => !HasActiveTagFilter(entry.Tag));
        var hasSectionDivider = hasChecked && hasUnchecked;
        var dividerBlockH = 9f * scale;
        var rowH = 28f * scale;
        var totalListH = tagCounts.Count * rowH + (hasSectionDivider ? dividerBlockH : 0f);
        var listH = MathF.Min(210f * scale, totalListH);

        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var listChild = ImRaii.Child("##tag-filter-list", new Vector2(innerW, listH), false);
        if (!listChild)
            return;

        var listDraw = ImGui.GetWindowDrawList();
        var itemW = ImGui.GetContentRegionAvail().X;
        var itemFontSize = ImGui.GetFontSize() * 0.92f;
        var countFontSize = ImGui.GetFontSize() * 0.84f;
        var drewSectionDivider = false;
        string? toggledTag = null;
        var filterTagIndex = 0;

        foreach (var (tag, count) in tagCounts)
        {
            var isChecked = HasActiveTagFilter(tag);
            if (hasSectionDivider && !drewSectionDivider && !isChecked)
            {
                drewSectionDivider = true;
                var sepOrigin = ImGui.GetCursorScreenPos();
                ImGui.Dummy(new Vector2(itemW, dividerBlockH));
                var sepY = sepOrigin.Y + dividerBlockH * 0.5f;
                listDraw.AddLine(
                    new Vector2(sepOrigin.X + 4f * scale, sepY),
                    new Vector2(sepOrigin.X + itemW - 4f * scale, sepY),
                    ChatVisuals.Color(ChatVisuals.ModalDivider),
                    1f
                );
            }

            var rowOrigin = ImGui.GetCursorScreenPos();
            var rowSize = new Vector2(itemW, rowH);
            var filterTagId = $"##filter-tag-{filterTagIndex++}";
            var clicked = ImGui.InvisibleButton(filterTagId, rowSize);
            var hovered = ImGui.IsItemHovered();
            var hoverBlend = ChatVisuals.UpdateHoverBlend(
                filterTagId,
                hovered,
                ChatVisuals.MenuHoverTransitionDurationSeconds
            );

            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (hoverBlend > 0.001f)
            {
                listDraw.AddRectFilled(
                    rowOrigin,
                    rowOrigin + rowSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, hoverBlend)),
                    6f * scale
                );
            }

            var boxSize = 16f * scale;
            var boxPos = new Vector2(rowOrigin.X + 6f * scale, rowOrigin.Y + (rowH - boxSize) * 0.5f);
            ChatVisuals.DrawCheckbox(listDraw, boxPos, boxSize, isChecked, hoverBlend, disabled: false, scale);

            var countText = count.ToString(CultureInfo.InvariantCulture);
            var countSize = ChatVisuals.CalcTextSize(countText, countFontSize);
            var countX = rowOrigin.X + itemW - 8f * scale - countSize.X;
            listDraw.AddText(
                ImGui.GetFont(),
                countFontSize,
                new Vector2(countX, rowOrigin.Y + (rowH - countSize.Y) * 0.5f),
                ChatVisuals.Color(ChatVisuals.Muted),
                countText
            );

            var textX = boxPos.X + boxSize + 8f * scale;
            var textMaxW = MathF.Max(20f * scale, countX - 6f * scale - textX);
            var label = ChatVisuals.TruncateSingleLine(tag, itemFontSize, textMaxW);
            var labelSize = ChatVisuals.CalcTextSize(label, itemFontSize);
            ChatVisuals.AddText(
                listDraw,
                new Vector2(textX, rowOrigin.Y + (rowH - labelSize.Y) * 0.5f),
                itemFontSize,
                ChatVisuals.Color(ChatVisuals.Ink),
                label
            );

            if (clicked)
                toggledTag = tag;
        }

        if (toggledTag is not null)
            ToggleActiveTagFilter(toggledTag);
    }

    private float DrawContactsTagFilterBar(ImDrawListPtr draw, Vector2 pos, float width, float scale)
    {
        var layout = BuildContactsFilterBarLayout(width, scale);
        draw.AddRectFilled(pos, pos + new Vector2(width, layout.TotalHeight), ChatVisuals.Color(ChatVisuals.ListBg));

        var x = pos.X + layout.PadX;
        var y = pos.Y + layout.PadY;
        var maxX = pos.X + width - layout.PadX;

        string? removeFilter = null;
        var clearAll = false;
        var idx = 0;

        foreach (var chip in layout.ActiveChips)
        {
            if (x > pos.X + layout.PadX && x + chip.Width > maxX)
            {
                x = pos.X + layout.PadX;
                y += layout.ChipHeight + layout.GapY;
            }

            var chipPos = new Vector2(x, y);
            var chipSize = new Vector2(chip.Width, layout.ChipHeight);
            var chipId = $"##active-filter-chip-{idx++}";
            ImGui.SetCursorScreenPos(chipPos);
            var clicked = ImGui.InvisibleButton(chipId, chipSize);
            var hovered = ImGui.IsItemHovered();
            var hoverBlend = ChatVisuals.UpdateHoverBlend(
                chipId,
                hovered,
                ChatVisuals.MenuHoverTransitionDurationSeconds
            );
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

            if (chip.IsClear)
            {
                if (hoverBlend > 0.001f)
                    draw.AddRectFilled(
                        chipPos,
                        chipPos + chipSize,
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ListHover, hoverBlend)),
                        layout.ChipHeight * 0.5f
                    );

                var clearSize = ChatVisuals.CalcTextSize(chip.Label, layout.ChipFontSize);
                ChatVisuals.AddText(
                    draw,
                    chipPos + (chipSize - clearSize) * 0.5f,
                    layout.ChipFontSize,
                    ChatVisuals.Color(ChatVisuals.HeaderPinkActive),
                    chip.Label
                );
                if (clicked)
                    clearAll = true;
            }
            else
            {
                var (chipBg, chipBorder, chipText) = ChatVisuals.GetTagChipColors(selected: true, hoverBlend);
                draw.AddRectFilled(chipPos, chipPos + chipSize, ChatVisuals.Color(chipBg), layout.ChipHeight * 0.5f);
                draw.AddRect(
                    chipPos,
                    chipPos + chipSize,
                    ChatVisuals.Color(chipBorder),
                    layout.ChipHeight * 0.5f,
                    ImDrawFlags.None,
                    1.2f
                );

                var labelSize = ChatVisuals.CalcTextSize(chip.Label, layout.ChipFontSize);
                var textPos = new Vector2(chipPos.X + 8f * scale, chipPos.Y + (layout.ChipHeight - labelSize.Y) * 0.5f);
                ChatVisuals.AddText(draw, textPos, layout.ChipFontSize, ChatVisuals.Color(chipText), chip.Label);

                var closeSize = 10f * scale;
                var closeCenter = new Vector2(
                    chipPos.X + chip.Width - 7f * scale - closeSize * 0.5f,
                    chipPos.Y + layout.ChipHeight * 0.5f
                );
                ChatVisuals.DrawCloseIcon(
                    draw,
                    closeCenter,
                    closeSize * 0.75f,
                    ChatVisuals.Color(hovered ? ChatVisuals.AlertText : ChatVisuals.Muted),
                    MathF.Max(1.1f, 1.2f * scale)
                );

                if (hovered && chip.Label != chip.FullTag)
                    ChatVisuals.SetTooltip(chip.FullTag);

                if (clicked)
                    removeFilter = chip.FullTag;
            }

            x += chip.Width + layout.GapX;
        }

        if (clearAll)
        {
            sessionState.ActiveTagFilters.Clear();
            sessionState.TagFiltersVersion++;
        }
        else if (removeFilter is not null)
            RemoveActiveTagFilter(removeFilter);

        var lineY = pos.Y + layout.TotalHeight - MathF.Max(1f, scale);
        draw.AddLine(
            new Vector2(pos.X, lineY),
            new Vector2(pos.X + width, lineY),
            ChatVisuals.Color(ChatVisuals.Divider),
            MathF.Max(1f, scale)
        );
        return layout.TotalHeight;
    }

    private ContactsFilterBarLayout BuildContactsFilterBarLayout(float width, float scale)
    {
        var padX = 10f * scale;
        var padY = 6f * scale;
        var innerW = MathF.Max(40f * scale, width - padX * 2f);
        var chipFontSize = ImGui.GetFontSize() * 0.84f;
        var chipHeight = chipFontSize + 7f * scale;
        var gapY = 4f * scale;
        var gapX = 5f * scale;
        var closeReserve = 16f * scale;

        var activeFilters = sessionState.ActiveTagFilters;
        var activeChips = new List<ActiveFilterChip>(activeFilters.Count + 1);
        foreach (var tag in activeFilters)
        {
            var label = ChatVisuals.TruncateSingleLine(
                tag,
                chipFontSize,
                MathF.Max(20f * scale, innerW - 14f * scale - closeReserve)
            );
            var chipW = MathF.Min(innerW, ChatVisuals.CalcTextSize(label, chipFontSize).X + 14f * scale + closeReserve);
            activeChips.Add(new ActiveFilterChip(label, tag, false, chipW));
        }

        var clearLabel = Loc.Text("Clear");
        var clearW = MathF.Min(innerW, ChatVisuals.CalcTextSize(clearLabel, chipFontSize).X + 14f * scale);
        activeChips.Add(new ActiveFilterChip(clearLabel, string.Empty, true, clearW));

        var activeRows = CountWrappedChipRows(activeChips.Select(c => c.Width), innerW, gapX);
        var activeHeight = activeRows * chipHeight + Math.Max(0, activeRows - 1) * gapY;
        var totalHeight = padY * 2f + activeHeight + MathF.Max(1f, scale);

        return new ContactsFilterBarLayout(activeChips, chipFontSize, chipHeight, padX, padY, gapX, gapY, totalHeight);
    }

    private static int CountWrappedChipRows(IEnumerable<float> widths, float innerW, float gapX)
    {
        var rows = 1;
        var currentX = 0f;
        foreach (var width in widths)
        {
            if (currentX > 0f && currentX + width > innerW)
            {
                rows++;
                currentX = width + gapX;
            }
            else
            {
                currentX += width + gapX;
            }
        }

        return rows;
    }

    private readonly record struct ActiveFilterChip(string Label, string FullTag, bool IsClear, float Width);

    private readonly record struct ContactsFilterBarLayout(
        List<ActiveFilterChip> ActiveChips,
        float ChipFontSize,
        float ChipHeight,
        float PadX,
        float PadY,
        float GapX,
        float GapY,
        float TotalHeight
    );
}
