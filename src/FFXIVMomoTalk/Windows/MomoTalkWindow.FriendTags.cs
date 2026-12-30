using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void UpdateFriendProfiles()
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        var tagEditor = state.TagEditor;
        var invalidateForSave = false;

        if (tagEditor.PendingSave is { Task.IsCompleted: true } pendingTag)
        {
            tagEditor.PendingSave = null;
            if (pendingTag.Task.IsCompletedSuccessfully)
            {
                tagEditor.FailedFriends.Remove(pendingTag.FriendId);
                if (pendingTag.Task.Result.Count == 0)
                    state.FriendTags.Remove(pendingTag.FriendId);
                else
                    state.FriendTags[pendingTag.FriendId] = [.. pendingTag.Task.Result];
                state.FriendTagsVersion++;

                if (pendingTag.ClearDraftOnSuccess && tagEditor.PopupFriendId == pendingTag.FriendId)
                {
                    tagEditor.Draft = string.Empty;
                    tagEditor.FocusInput = true;
                }

                if (state.FriendProfilesSync.Failed)
                    invalidateForSave = true;
            }
            else
            {
                _ = pendingTag.Task.Exception;
                tagEditor.FailedFriends.Add(pendingTag.FriendId);
                invalidateForSave = true;
                if (pendingTag.ClearDraftOnSuccess && tagEditor.PopupFriendId == pendingTag.FriendId)
                    tagEditor.FocusInput = true;
            }
        }

        if (state.ColorPicker.HarvestFriendSaves(out var colorFailed))
        {
            if (colorFailed || state.FriendProfilesSync.Failed)
                invalidateForSave = true;
        }

        if (invalidateForSave)
            state.FriendProfilesSync.Invalidate();

        var result = state.FriendProfilesSync.Poll(
            friendProfileStore.Revision,
            () => friendProfileStore.ReadAllAsync(active.ContentId),
            pauseQuery: tagEditor.IsSaving || state.ColorPicker.HasPendingFriendSaves,
            onQueryError: exception => log.Error(exception, "Failed to read friend profiles.")
        );
        if (result.HasValue)
        {
            state.FriendTags.Clear();
            foreach (var (cid, tags) in result.Value!.Tags)
                state.FriendTags[cid] = [.. tags];
            state.FriendTagsVersion++;

            state.FriendColors.Clear();
            foreach (var (cid, rgb) in result.Value.NameColors)
                state.FriendColors[cid] = rgb;
        }
    }

    private List<string>? GetFriendTags(ulong contentId) => sessionState.FriendTags.GetValueOrDefault(contentId);

    private FriendBadgeFlowLayout MeasureFriendBadgeFlow(
        ulong friendContentId,
        long? addedAt,
        float maxCardTextWidth,
        float scale
    )
    {
        var maxRowWidth = MathF.Min(360f * scale, maxCardTextWidth);
        var fontSize = ImGui.GetFontSize() * 0.90f;
        var padX = 11f * scale;
        var padY = 4.5f * scale;
        var itemHeight = ImGui.GetFontSize() * 0.96f + padY * 2f;
        var gap = 6f * scale;
        var items = new List<FriendBadgeItem>();

        if (addedAt is { } timestamp)
        {
            var addedDate = FriendDates.ToLocalDate(timestamp);
            var dateStr = addedDate.ToString("d", Loc.Culture);
            var durationTooltip = FormatFriendshipDuration(addedDate, DateOnly.FromDateTime(DateTime.Now));
            var iconSize = 13f * scale;
            var iconGap = 6f * scale;
            var textMaxW = MathF.Max(30f * scale, maxRowWidth - padX * 2f - iconSize - iconGap);
            var label = ChatVisuals.TruncateSingleLine(dateStr, fontSize, textMaxW);
            var textSize = ChatVisuals.CalcTextSize(label, fontSize);
            var width = MathF.Min(maxRowWidth, padX * 2f + iconSize + iconGap + textSize.X);
            items.Add(
                new FriendBadgeItem(FriendBadgeKind.AddedDate, label, durationTooltip, new Vector2(width, itemHeight))
            );
        }

        var tags = sessionState.FriendTags.GetValueOrDefault(friendContentId);
        if (tags is not null)
        {
            foreach (var tag in tags)
            {
                var textMaxW = MathF.Max(24f * scale, maxRowWidth - padX * 2f);
                var label = ChatVisuals.TruncateSingleLine(tag, fontSize, textMaxW);
                var textSize = ChatVisuals.CalcTextSize(label, fontSize);
                var width = MathF.Min(maxRowWidth, padX * 2f + textSize.X);
                items.Add(new FriendBadgeItem(FriendBadgeKind.Tag, label, tag, new Vector2(width, itemHeight)));
            }
        }

        var hasTags = tags is { Count: > 0 };
        var addLabel = hasTags ? "+" : $"+ {Loc.Text("AddTag")}";
        var addText = ChatVisuals.TruncateSingleLine(
            addLabel,
            fontSize,
            MathF.Max(20f * scale, maxRowWidth - padX * 2f)
        );
        var addTextSize = ChatVisuals.CalcTextSize(addText, fontSize);
        var addWidth = hasTags
            ? MathF.Max(itemHeight, addTextSize.X + 16f * scale)
            : MathF.Min(maxRowWidth, addTextSize.X + padX * 2f);
        items.Add(
            new FriendBadgeItem(
                FriendBadgeKind.AddButton,
                addText,
                Loc.Text("AddTag"),
                new Vector2(addWidth, itemHeight)
            )
        );

        var rowsList = new List<FriendBadgeRow>();
        var currentRow = new List<FriendBadgeItem>();
        var currentWidth = 0f;
        foreach (var item in items)
        {
            var needed = currentRow.Count == 0 ? item.Size.X : currentWidth + gap + item.Size.X;
            if (currentRow.Count > 0 && needed > maxRowWidth)
            {
                rowsList.Add(new FriendBadgeRow(currentRow, currentWidth));
                currentRow = [item];
                currentWidth = item.Size.X;
            }
            else
            {
                currentRow.Add(item);
                currentWidth = needed;
            }
        }

        if (currentRow.Count > 0)
            rowsList.Add(new FriendBadgeRow(currentRow, currentWidth));

        var flowHeight = rowsList.Count * itemHeight + Math.Max(0, rowsList.Count - 1) * gap;
        var errorHeight = sessionState.TagEditor.HasFailed(friendContentId) ? fontSize + 6f * scale : 0f;
        return new FriendBadgeFlowLayout(rowsList, fontSize, padX, gap, flowHeight + errorHeight);
    }

    private void DrawFriendBadgeFlow(
        ImDrawListPtr draw,
        ulong friendContentId,
        float centerX,
        float topY,
        FriendBadgeFlowLayout layout,
        float scale
    )
    {
        var y = topY;
        var borderThickness = MathF.Max(1.4f, 1.5f * scale);
        var tagIndex = 0;

        foreach (var row in layout.Rows)
        {
            var x = centerX - row.Width * 0.5f;
            var rowHeight = 0f;

            foreach (var item in row.Items)
            {
                var pos = new Vector2(x, y);
                var size = item.Size;
                var rounding = size.Y * 0.5f;
                rowHeight = MathF.Max(rowHeight, size.Y);

                switch (item.Kind)
                {
                    case FriendBadgeKind.AddedDate:
                        draw.AddRectFilled(pos, pos + size, ChatVisuals.Color(ChatVisuals.White), rounding);
                        draw.AddRect(
                            pos,
                            pos + size,
                            ChatVisuals.Color(ChatVisuals.BadgeBorder),
                            rounding,
                            ImDrawFlags.None,
                            borderThickness
                        );

                        var iconSize = 13f * scale;
                        var iconCenter = new Vector2(pos.X + layout.PadX + iconSize * 0.5f, pos.Y + size.Y * 0.5f);
                        ChatVisuals.DrawCalendarIcon(
                            draw,
                            iconCenter,
                            iconSize,
                            ChatVisuals.Color(ChatVisuals.BadgeText)
                        );

                        var dateTextSize = ChatVisuals.CalcTextSize(item.Label, layout.FontSize);
                        var dateTextPos = new Vector2(
                            pos.X + layout.PadX + iconSize + 6f * scale,
                            pos.Y + (size.Y - dateTextSize.Y) * 0.5f
                        );
                        ChatVisuals.AddText(
                            draw,
                            dateTextPos,
                            layout.FontSize,
                            ChatVisuals.Color(ChatVisuals.BadgeText),
                            item.Label
                        );

                        if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(pos, pos + size))
                            ChatVisuals.SetTooltip(item.FullValue);
                        break;

                    case FriendBadgeKind.Tag:
                        var tagId = $"##friend-tag-{tagIndex}";
                        ImGui.SetCursorScreenPos(pos);
                        ImGui.InvisibleButton(tagId, size);
                        var tagHovered = ImGui.IsItemHovered();
                        var tagRightClicked = tagHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right);
                        var isFiltered = HasActiveTagFilter(item.FullValue);
                        var menuOpenForTag =
                            ImGui.IsPopupOpen("##friend-tag-menu")
                            && sessionState.ContextTagFriendId == friendContentId
                            && StringComparer.OrdinalIgnoreCase.Equals(sessionState.ContextTagValue, item.FullValue);
                        var tagHighlighted = tagHovered || menuOpenForTag;
                        var tagHoverBlend = ChatVisuals.UpdateHoverBlend(
                            tagId,
                            tagHighlighted,
                            ChatVisuals.MenuHoverTransitionDurationSeconds
                        );

                        var (tagFill, tagBorder, tagTextColor) = ChatVisuals.GetTagChipColors(
                            isFiltered,
                            tagHoverBlend
                        );
                        var tagBorderThickness =
                            tagHighlighted || isFiltered ? MathF.Max(1.3f, 1.4f * scale) : MathF.Max(1f, 1.2f * scale);

                        draw.AddRectFilled(pos, pos + size, ChatVisuals.Color(tagFill), rounding);
                        draw.AddRect(
                            pos,
                            pos + size,
                            ChatVisuals.Color(tagBorder),
                            rounding,
                            ImDrawFlags.None,
                            tagBorderThickness
                        );

                        var tagTextSize = ChatVisuals.CalcTextSize(item.Label, layout.FontSize);
                        var tagTextPos = pos + (size - tagTextSize) * 0.5f;
                        ChatVisuals.AddText(
                            draw,
                            tagTextPos,
                            layout.FontSize,
                            ChatVisuals.Color(tagTextColor),
                            item.Label
                        );

                        if (tagHovered)
                        {
                            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                            if (!ImGui.IsPopupOpen("##friend-tag-menu"))
                            {
                                var hint = Loc.Text("TagRightClickHint");
                                ChatVisuals.SetTooltip(
                                    item.Label != item.FullValue ? $"{item.FullValue}\n{hint}" : hint
                                );
                            }
                        }

                        if (tagRightClicked)
                        {
                            CommitActiveNote();
                            sessionState.ContextTagFriendId = friendContentId;
                            sessionState.ContextTagValue = item.FullValue;
                            ImGui.OpenPopup("##friend-tag-menu");
                        }

                        tagIndex++;
                        break;

                    case FriendBadgeKind.AddButton:
                        ImGui.SetCursorScreenPos(pos);
                        var addClicked = ImGui.InvisibleButton("##open-add-friend-tag", size);
                        var addHovered = ImGui.IsItemHovered();
                        var addActive = ImGui.IsItemActive();
                        if (addHovered)
                        {
                            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                            ChatVisuals.SetTooltip(Loc.Text("AddTag"));
                        }

                        var btnFill =
                            addActive ? ChatVisuals.ListHover
                            : addHovered ? ChatVisuals.ListBg
                            : ChatVisuals.White;
                        var btnBorder =
                            addHovered || addActive ? ChatVisuals.ModalButtonHoverBorder : ChatVisuals.BadgeBorder;
                        draw.AddRectFilled(pos, pos + size, ChatVisuals.Color(btnFill), rounding);
                        draw.AddRect(
                            pos,
                            pos + size,
                            ChatVisuals.Color(btnBorder),
                            rounding,
                            ImDrawFlags.None,
                            MathF.Max(1.2f, 1.3f * scale)
                        );

                        var addTextSize = ChatVisuals.CalcTextSize(item.Label, layout.FontSize);
                        ChatVisuals.AddText(
                            draw,
                            pos + (size - addTextSize) * 0.5f,
                            layout.FontSize,
                            ChatVisuals.Color(ChatVisuals.BadgeText),
                            item.Label
                        );

                        if (addClicked)
                        {
                            CommitActiveNote();
                            sessionState.TagEditor.OpenPopup(
                                friendContentId,
                                new Vector2(pos.X, pos.Y + size.Y + 4f * scale)
                            );
                            ImGui.OpenPopup("##friend-add-tag-popup");
                        }
                        break;
                }

                x += size.X + layout.Gap;
            }

            y += rowHeight + layout.Gap;
        }

        if (sessionState.TagEditor.HasFailed(friendContentId))
        {
            var err = Loc.Text("SaveFailed");
            var errSize = ChatVisuals.CalcTextSize(err, layout.FontSize);
            ChatVisuals.AddText(
                draw,
                new Vector2(centerX - errSize.X * 0.5f, y),
                layout.FontSize,
                ChatVisuals.Color(ChatVisuals.AlertText),
                err
            );
        }
    }

    private void DrawAddTagPopup(ulong friendContentId, float scale)
    {
        var tagEditor = sessionState.TagEditor;
        if (tagEditor.PopupFriendId != friendContentId)
            return;

        var popupWidth = 236f * scale;
        ImGui.SetNextWindowPos(tagEditor.PopupAnchor, ImGuiCond.Appearing);
        ImGui.SetNextWindowSize(new Vector2(popupWidth, 0f));

        using var colors = ImRaii
            .PushColor(ImGuiCol.PopupBg, ChatVisuals.White)
            .Push(ImGuiCol.Border, ChatVisuals.InputBorder);
        using var style = ImRaii
            .PushStyle(ImGuiStyleVar.PopupRounding, 10f * scale)
            .Push(ImGuiStyleVar.PopupBorderSize, MathF.Max(1f, scale))
            .Push(ImGuiStyleVar.WindowPadding, new Vector2(10f * scale));
        using var popup = ImRaii.Popup("##friend-add-tag-popup");
        if (!popup)
        {
            tagEditor.PopupFriendId = null;
            tagEditor.FocusInput = false;
            return;
        }

        if (
            ImGui.IsWindowHovered(
                ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem
            )
        )
            ChatVisuals.NoteClickEffectSurfaceHovered();

        var draw = ImGui.GetWindowDrawList();
        var innerW = MathF.Max(80f * scale, ImGui.GetContentRegionAvail().X);
        var origin = ImGui.GetCursorScreenPos();
        var inputH = 30f * scale;
        var addBtnW = ChatVisuals.MeasureCompactModalButton(Loc.Text("AddTag"), scale, 74f * scale);
        var gap = 6f * scale;
        var inputW = MathF.Max(60f * scale, innerW - addBtnW - gap);

        draw.AddRectFilled(
            origin,
            origin + new Vector2(inputW, inputH),
            ChatVisuals.Color(ChatVisuals.White),
            7f * scale
        );
        var padY = MathF.Max(2f, (inputH - ImGui.GetFontSize()) * 0.5f);
        ImGui.SetCursorScreenPos(new Vector2(origin.X + 8f * scale, origin.Y));
        bool enter;
        using (ImRaii.Disabled(tagEditor.IsSaving))
        using (ImRaii.PushColor(ImGuiCol.FrameBg, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Vector4.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f))
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(2f * scale, padY)))
        {
            if (tagEditor.FocusInput)
            {
                ImGui.SetKeyboardFocusHere();
                tagEditor.FocusInput = false;
            }

            ImGui.SetNextItemWidth(MathF.Max(30f * scale, inputW - 14f * scale));
            enter = ImGui.InputTextWithHint(
                "##add-tag-input",
                Loc.Text("EnterTagName"),
                ref tagEditor.Draft,
                FriendProfileStore.MaxTagLength * 4,
                ImGuiInputTextFlags.EnterReturnsTrue
            );
        }

        var inputActive = ImGui.IsItemActive();
        draw.AddRect(
            origin,
            origin + new Vector2(inputW, inputH),
            ChatVisuals.Color(inputActive ? ChatVisuals.InputFocus : ChatVisuals.InputBorder),
            7f * scale,
            ImDrawFlags.None,
            MathF.Max(1.3f, 1.5f * scale)
        );

        var normalized = FriendProfileStore.NormalizeTag(tagEditor.Draft);
        var canAdd = !tagEditor.IsSaving && normalized.Length > 0;
        var addClicked = ChatVisuals.DrawModalButton(
            draw,
            "##confirm-add-tag",
            Loc.Text("AddTag"),
            new Vector2(origin.X + inputW + gap, origin.Y),
            new Vector2(addBtnW, inputH),
            primary: true,
            enabled: canAdd,
            scale
        );

        if (canAdd && (enter || addClicked))
            AddFriendTag(friendContentId, normalized, clearDraftOnSuccess: true);

        var cursorY = origin.Y + inputH;
        var allTags = CollectAllUniqueTags();
        if (allTags.Count > 0)
        {
            cursorY += 8f * scale;
            draw.AddLine(
                new Vector2(origin.X, cursorY),
                new Vector2(origin.X + innerW, cursorY),
                ChatVisuals.Color(ChatVisuals.ModalDivider),
                1f
            );
            cursorY += 8f * scale;

            var headerFontSize = ImGui.GetFontSize() * 0.84f;
            ChatVisuals.AddText(
                draw,
                new Vector2(origin.X, cursorY),
                headerFontSize,
                ChatVisuals.Color(ChatVisuals.Muted),
                Loc.Text("ExistingTags")
            );
            cursorY += headerFontSize + 6f * scale;

            var currentTags = sessionState.FriendTags.GetValueOrDefault(friendContentId);
            var chipFontSize = ImGui.GetFontSize() * 0.86f;
            var chipH = chipFontSize + 8f * scale;
            var chipX = origin.X;
            var chipGap = 5f * scale;

            var quickTagIndex = 0;
            foreach (var tag in allTags)
            {
                var assigned =
                    currentTags is not null
                    && currentTags.Any(existing => StringComparer.OrdinalIgnoreCase.Equals(existing, tag));
                var display = ChatVisuals.TruncateSingleLine(
                    assigned ? $"✓ {tag}" : tag,
                    chipFontSize,
                    innerW - 16f * scale
                );
                var chipW = MathF.Min(innerW, ChatVisuals.CalcTextSize(display, chipFontSize).X + 16f * scale);
                if (chipX > origin.X && chipX + chipW > origin.X + innerW)
                {
                    chipX = origin.X;
                    cursorY += chipH + chipGap;
                }

                var chipPos = new Vector2(chipX, cursorY);
                var chipSize = new Vector2(chipW, chipH);
                var quickTagId = $"##quick-tag-{quickTagIndex++}";
                ImGui.SetCursorScreenPos(chipPos);
                bool clicked;
                using (ImRaii.Disabled(tagEditor.IsSaving))
                    clicked = ImGui.InvisibleButton(quickTagId, chipSize);

                var hovered = !tagEditor.IsSaving && ImGui.IsItemHovered();
                if (hovered)
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

                var hoverBlend = ChatVisuals.UpdateHoverBlend(
                    quickTagId,
                    hovered,
                    ChatVisuals.MenuHoverTransitionDurationSeconds
                );
                var (bg, border, textCol) = ChatVisuals.GetTagChipColors(assigned, hoverBlend);
                draw.AddRectFilled(chipPos, chipPos + chipSize, ChatVisuals.Color(bg), chipH * 0.5f);
                draw.AddRect(
                    chipPos,
                    chipPos + chipSize,
                    ChatVisuals.Color(border),
                    chipH * 0.5f,
                    ImDrawFlags.None,
                    1f
                );
                var textSize = ChatVisuals.CalcTextSize(display, chipFontSize);
                ChatVisuals.AddText(
                    draw,
                    chipPos + (chipSize - textSize) * 0.5f,
                    chipFontSize,
                    ChatVisuals.Color(textCol),
                    display
                );

                if (clicked)
                {
                    if (assigned)
                        RemoveFriendTag(friendContentId, tag);
                    else
                        AddFriendTag(friendContentId, tag);
                }

                chipX += chipW + chipGap;
            }

            cursorY += chipH;
        }

        ImGui.SetCursorScreenPos(origin);
        ImGui.Dummy(new Vector2(innerW, MathF.Max(1f, cursorY - origin.Y)));
    }

    private void DrawFriendTagContextMenu(ulong friendContentId, float scale)
    {
        var state = sessionState;
        if (state.ContextTagFriendId != friendContentId || state.ContextTagValue is not { Length: > 0 } tag)
            return;

        using var menu = ChatVisuals.BeginContextMenu("##friend-tag-menu", scale);
        if (!menu.IsOpen)
        {
            state.ContextTagFriendId = null;
            state.ContextTagValue = null;
            return;
        }

        var isFiltered = HasActiveTagFilter(tag);
        var filterLabel = isFiltered ? Loc.Text("RemoveTagFilter") : Loc.Text("FilterByTag");
        var removeLabel = Loc.Text("RemoveTag");
        var menuWidth = MeasureMenuLabelWidth(140f * scale, filterLabel, scale, hasIcon: true);
        menuWidth = MeasureMenuLabelWidth(menuWidth, removeLabel, scale, hasIcon: true);

        if (
            ChatVisuals.ContextMenuItem(
                "##ctx-friend-tag-filter",
                filterLabel,
                menuWidth,
                scale,
                icon: isFiltered ? ContextMenuIcon.ClearFilter : ContextMenuIcon.Filter
            )
        )
        {
            if (isFiltered)
            {
                RemoveActiveTagFilter(tag);
            }
            else
            {
                AddActiveTagFilter(tag);
                state.NarrowShowingDetail = false;
            }
        }

        if (
            ChatVisuals.ContextMenuItem(
                "##ctx-friend-tag-remove",
                removeLabel,
                menuWidth,
                scale,
                danger: true,
                enabled: !state.TagEditor.IsSaving,
                icon: ContextMenuIcon.Delete
            )
        )
        {
            RemoveFriendTag(friendContentId, tag);
        }
    }

    private List<string> CollectAllUniqueTags()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var list in sessionState.FriendTags.Values)
        {
            foreach (var tag in list)
            {
                if (seen.Add(tag))
                    result.Add(tag);
            }
        }

        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    private void AddFriendTag(ulong friendContentId, string rawTag, bool clearDraftOnSuccess = false)
    {
        var state = sessionState;
        if (state.Session is not { } active || state.TagEditor.IsSaving)
            return;

        var normalized = FriendProfileStore.NormalizeTag(rawTag);
        if (normalized.Length == 0)
            return;

        state.TagEditor.FailedFriends.Remove(friendContentId);
        state.FriendProfilesSync.MarkLocalMutation();
        var task = friendProfileStore.AddTagAsync(active.ContentId, friendContentId, normalized);
        ObserveStoreTask(task, "Failed to add friend tag.");
        state.TagEditor.PendingSave = new PendingTagSave(friendContentId, task, clearDraftOnSuccess);
    }

    private void RemoveFriendTag(ulong friendContentId, string tag)
    {
        var state = sessionState;
        if (state.Session is not { } active || state.TagEditor.IsSaving)
            return;

        state.TagEditor.FailedFriends.Remove(friendContentId);
        state.FriendProfilesSync.MarkLocalMutation();
        var task = friendProfileStore.RemoveTagAsync(active.ContentId, friendContentId, tag);
        ObserveStoreTask(task, "Failed to remove friend tag.");
        state.TagEditor.PendingSave = new PendingTagSave(friendContentId, task, ClearDraftOnSuccess: false);
    }

    private enum FriendBadgeKind
    {
        AddedDate,
        Tag,
        AddButton,
    }

    private readonly record struct FriendBadgeItem(FriendBadgeKind Kind, string Label, string FullValue, Vector2 Size);

    private readonly record struct FriendBadgeRow(List<FriendBadgeItem> Items, float Width);

    private readonly record struct FriendBadgeFlowLayout(
        List<FriendBadgeRow> Rows,
        float FontSize,
        float PadX,
        float Gap,
        float TotalHeight
    );
}
