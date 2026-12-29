using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private static readonly uint[] PresetIconColors =
    [
        0xFFFFFF, // White
        0x2D3A4B, // Ink
        0xFDE047, // Sun Gold
        0xFB923C, // Warm Orange
        0xFB7185, // Coral Pink
        0xE11D48, // Crimson Rose
        0x34D399, // Mint Emerald
        0x2DD4BF, // Bright Teal
        0x38BDF8, // Sky Blue
        0x3B82F6, // Vivid Blue
        0xA78BFA, // Lavender Violet
        0xF472B6, // Blossom Pink
    ];

    private Vector4 GetGroupAvatarColor(ConversationKey groupKey, string displayName)
    {
        var picker = sessionState.ColorPicker;
        if (
            picker.IsOpen
            && picker.LivePreview
            && picker.Target.Kind == ColorPickerKind.GroupAvatar
            && picker.AvatarTab == GroupAvatarTab.Background
            && picker.Target.GroupKey == groupKey
        )
        {
            return new Vector4(picker.Rgb, 1f);
        }

        var rgb = sessionState.GroupAvatarColors.TryGetValue(groupKey, out var custom)
            ? custom
            : GroupProfileStore.GenerateAvatarColorRgb(displayName, groupKey.Kind);
        return ChatVisuals.Hex(rgb);
    }

    private GroupAvatarIcon? GetGroupAvatarIcon(ConversationKey groupKey) =>
        sessionState.GroupAvatarIcons.TryGetValue(groupKey, out var icon) ? icon : null;

    private Vector4? GetGroupAvatarIconColor(ConversationKey groupKey)
    {
        var picker = sessionState.ColorPicker;
        if (
            picker.IsOpen
            && picker.LivePreview
            && picker.Target.Kind == ColorPickerKind.GroupAvatar
            && picker.AvatarTab == GroupAvatarTab.IconColor
            && picker.Target.GroupKey == groupKey
        )
        {
            return new Vector4(picker.Rgb, 1f);
        }

        return sessionState.GroupAvatarIconColors.TryGetValue(groupKey, out var rgb) ? ChatVisuals.Hex(rgb) : null;
    }

    private void DrawInteractiveGroupAvatar(
        ImDrawListPtr draw,
        ConversationDescriptor group,
        string displayName,
        Vector2 avatarPos,
        float avatarSize,
        float scale,
        Action? onRightClick = null
    )
    {
        var actionRadius = MathF.Max(15f * scale, avatarSize * 0.20f);
        var actionCenter = avatarPos + new Vector2(avatarSize * 0.84f, avatarSize * 0.84f);
        var chatTopLeft = actionCenter - new Vector2(actionRadius);

        ImGui.SetCursorScreenPos(chatTopLeft);
        var chatClicked = ImGui.InvisibleButton("##group-start-chat", new Vector2(actionRadius * 2f));
        var chatHovered = ImGui.IsItemHovered();
        var chatActive = ImGui.IsItemActive();

        ImGui.SetCursorScreenPos(avatarPos);
        var avatarRawClicked = ImGui.InvisibleButton("##open-group-avatar-color", new Vector2(avatarSize));
        var avatarRadius = avatarSize * 0.5f;
        var avatarCenter = avatarPos + new Vector2(avatarRadius);
        var inCircle = Vector2.DistanceSquared(ImGui.GetIO().MousePos, avatarCenter) <= avatarRadius * avatarRadius;
        var avatarHovered = ImGui.IsItemHovered() && inCircle && !chatHovered;
        var avatarClicked = avatarRawClicked && inCircle && !chatHovered;
        if (avatarHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            onRightClick?.Invoke();

        var avatarBg = GetGroupAvatarColor(group.Key, displayName);
        ChatVisuals.GroupAvatar(
            draw,
            group.Key.Kind,
            avatarPos,
            avatarSize,
            avatarBg,
            dropShadow: true,
            icon: GetGroupAvatarIcon(group.Key),
            iconColor: GetGroupAvatarIconColor(group.Key)
        );
        if (avatarHovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            draw.AddCircle(
                avatarCenter,
                avatarRadius + 1.5f * scale,
                ChatVisuals.Color(ChatVisuals.ModalButtonHoverBorder),
                36,
                MathF.Max(1.6f, 1.8f * scale)
            );
        }

        if (chatHovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        ChatVisuals.DrawProfileChatButtonVisuals(
            draw,
            actionCenter,
            actionRadius,
            chatHovered,
            chatActive,
            scale,
            ChatVisuals.UpdatePressScale("##group-start-chat", enabled: true, chatActive)
        );

        if (chatHovered)
            ChatVisuals.SetTooltip(Loc.Text("OpenChat"));
        else if (avatarHovered)
            ChatVisuals.SetTooltip(Loc.Text("EditAvatarStyle"));

        if (chatClicked)
        {
            CommitActiveNote();
            CloseColorPicker();
            OpenConversation(group);
        }
        else if (avatarClicked)
        {
            CommitActiveNote();
            CommitPendingColor();
            var defaultRgb = GroupProfileStore.GenerateAvatarColorRgb(displayName, group.Key.Kind);
            uint? storedRgb = sessionState.GroupAvatarColors.TryGetValue(group.Key, out var custom) ? custom : null;
            sessionState.ColorPicker.Open(
                new ColorPickerTarget(ColorPickerKind.GroupAvatar, GroupKey: group.Key),
                storedRgb,
                defaultRgb,
                new Vector2(avatarPos.X, avatarPos.Y + avatarSize + 6f * scale),
                GroupAvatarTab.Background,
                ImGui.GetFrameCount()
            );
            ImGui.OpenPopup(ColorPickerPopupId);
        }
    }

    private void DrawGroupAvatarPopup(ConversationKey groupKey, string displayName, float scale)
    {
        var state = sessionState;
        var picker = state.ColorPicker;
        var target = new ColorPickerTarget(ColorPickerKind.GroupAvatar, GroupKey: groupKey);
        if (picker.Target != target)
            return;

        var popupWidth = 244f * scale;
        ImGui.SetNextWindowPos(picker.PopupAnchor, ImGuiCond.Appearing);
        ImGui.SetNextWindowSize(new Vector2(popupWidth, 0f));

        using var colors = ImRaii
            .PushColor(ImGuiCol.PopupBg, ChatVisuals.White)
            .Push(ImGuiCol.Border, ChatVisuals.InputBorder);
        using var style = ImRaii
            .PushStyle(ImGuiStyleVar.PopupRounding, 10f * scale)
            .Push(ImGuiStyleVar.PopupBorderSize, MathF.Max(1f, scale))
            .Push(ImGuiStyleVar.WindowPadding, new Vector2(10f * scale));
        using var popup = ImRaii.Popup(ColorPickerPopupId);
        if (!popup)
        {
            if (picker.Phase == ColorPickerPhase.Open)
            {
                CommitPendingColor();
                picker.Close();
            }
            else if (picker.Phase == ColorPickerPhase.Opening && ImGui.GetFrameCount() > picker.OpenedFrame)
            {
                picker.Close();
            }

            return;
        }

        if (
            ImGui.IsWindowHovered(
                ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem
            )
        )
            ChatVisuals.NoteClickEffectSurfaceHovered();

        picker.Phase = ColorPickerPhase.Open;
        var draw = ImGui.GetWindowDrawList();
        var origin = ImGui.GetCursorScreenPos();
        var innerW = MathF.Max(100f * scale, ImGui.GetContentRegionAvail().X);
        var isSaving = picker.IsSavingGroupAvatar(groupKey);

        var defaultBgRgb = GroupProfileStore.GenerateAvatarColorRgb(displayName, groupKey.Kind);
        var currentBg = GetGroupAvatarColor(groupKey, displayName);
        var adaptiveIconVec = ChatVisuals.AdaptiveGroupIconColor(currentBg);
        var defaultIconRgb = Vec3ToRgb(new Vector3(adaptiveIconVec.X, adaptiveIconVec.Y, adaptiveIconVec.Z));

        var hasCustom = picker.AvatarTab switch
        {
            GroupAvatarTab.Background => state.GroupAvatarColors.ContainsKey(groupKey) || picker.LivePreview,
            GroupAvatarTab.Icon => state.GroupAvatarIcons.ContainsKey(groupKey),
            GroupAvatarTab.IconColor => state.GroupAvatarIconColors.ContainsKey(groupKey) || picker.LivePreview,
            _ => false,
        };

        var cursorY = DrawColorPopupHeader(
            draw,
            origin,
            innerW,
            Loc.Text("AvatarStyle"),
            hasCustom,
            isSaving,
            scale,
            out var resetClicked
        );
        if (resetClicked)
        {
            switch (picker.AvatarTab)
            {
                case GroupAvatarTab.Background:
                    picker.LoadColor(null, defaultBgRgb);
                    SaveColor(ColorSaveTarget.GroupAvatar(groupKey, GroupAvatarTab.Background), null);
                    break;
                case GroupAvatarTab.Icon:
                    SaveGroupAvatarIcon(groupKey, null);
                    break;
                case GroupAvatarTab.IconColor:
                    picker.LoadColor(null, defaultIconRgb);
                    SaveColor(ColorSaveTarget.GroupAvatar(groupKey, GroupAvatarTab.IconColor), null);
                    break;
            }
        }

        cursorY = DrawGroupAvatarTabs(draw, origin, innerW, cursorY, groupKey, displayName, isSaving, scale);

        switch (picker.AvatarTab)
        {
            case GroupAvatarTab.Background:
                DrawColorPickerBody(
                    draw,
                    origin,
                    innerW,
                    cursorY,
                    target,
                    ColorSaveTarget.GroupAvatar(groupKey, GroupAvatarTab.Background),
                    PresetNameColors,
                    defaultBgRgb,
                    isSaving,
                    scale
                );
                break;
            case GroupAvatarTab.Icon:
                DrawGroupIconPickerBody(draw, origin, innerW, cursorY, groupKey, isSaving, scale);
                break;
            case GroupAvatarTab.IconColor:
                DrawColorPickerBody(
                    draw,
                    origin,
                    innerW,
                    cursorY,
                    target,
                    ColorSaveTarget.GroupAvatar(groupKey, GroupAvatarTab.IconColor),
                    PresetIconColors,
                    defaultIconRgb,
                    isSaving,
                    scale
                );
                break;
        }
    }

    private float DrawGroupAvatarTabs(
        ImDrawListPtr draw,
        Vector2 origin,
        float innerW,
        float cursorY,
        ConversationKey groupKey,
        string displayName,
        bool isSaving,
        float scale
    )
    {
        var barH = 26f * scale;
        var pad = 2f * scale;
        var barPos = new Vector2(origin.X, cursorY);
        var barSize = new Vector2(innerW, barH);
        draw.AddRectFilled(barPos, barPos + barSize, ChatVisuals.Color(ChatVisuals.ListBg), 7f * scale);

        var tabW = (innerW - pad * 2f) / 3f;
        var tabH = barH - pad * 2f;
        var tabFont = ImGui.GetFontSize() * 0.82f;
        ReadOnlySpan<(GroupAvatarTab Tab, string Label)> tabs =
        [
            (GroupAvatarTab.Background, Loc.Text("AvatarTabBackground")),
            (GroupAvatarTab.Icon, Loc.Text("AvatarTabIcon")),
            (GroupAvatarTab.IconColor, Loc.Text("AvatarTabIconColor")),
        ];

        for (var i = 0; i < tabs.Length; i++)
        {
            var (tab, label) = tabs[i];
            var tabPos = new Vector2(barPos.X + pad + i * tabW, barPos.Y + pad);
            var tabSize = new Vector2(tabW, tabH);
            var active = sessionState.ColorPicker.AvatarTab == tab;

            ImGui.SetCursorScreenPos(tabPos);
            bool clicked;
            using (ImRaii.Disabled(isSaving))
                clicked = ImGui.InvisibleButton($"##group-avatar-tab-{i}", tabSize);

            var hovered = !isSaving && ImGui.IsItemHovered();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

            if (active)
            {
                draw.AddRectFilled(tabPos, tabPos + tabSize, ChatVisuals.Color(ChatVisuals.ThemeChipBg()), 5f * scale);
                draw.AddRect(
                    tabPos,
                    tabPos + tabSize,
                    ChatVisuals.Color(ChatVisuals.ThemeAccentOnLight()),
                    5f * scale,
                    ImDrawFlags.None,
                    MathF.Max(1.3f, 1.4f * scale)
                );
            }
            else if (hovered)
            {
                draw.AddRectFilled(tabPos, tabPos + tabSize, ChatVisuals.Color(ChatVisuals.MenuHoverBg), 5f * scale);
            }

            var text = ChatVisuals.TruncateSingleLine(label, tabFont, MathF.Max(20f * scale, tabW - 6f * scale));
            var textSize = ChatVisuals.CalcTextSize(text, tabFont);
            var textPos = tabPos + (tabSize - textSize) * 0.5f;
            var textCol =
                active ? ChatVisuals.Ink
                : hovered ? ChatVisuals.Ink
                : ChatVisuals.Muted;
            if (active)
                ChatVisuals.AddBoldText(draw, textPos, tabFont, ChatVisuals.Color(textCol), text, scale);
            else
                ChatVisuals.AddText(draw, textPos, tabFont, ChatVisuals.Color(textCol), text);

            if (clicked && !active)
            {
                CommitPendingColor();
                SwitchGroupAvatarTab(tab, groupKey, displayName);
            }
        }

        return cursorY + barH + 10f * scale;
    }

    private void SwitchGroupAvatarTab(GroupAvatarTab nextTab, ConversationKey groupKey, string displayName)
    {
        var state = sessionState;
        var picker = state.ColorPicker;
        picker.AvatarTab = nextTab;
        if (nextTab == GroupAvatarTab.Background)
        {
            var defaultBgRgb = GroupProfileStore.GenerateAvatarColorRgb(displayName, groupKey.Kind);
            uint? storedBgRgb = state.GroupAvatarColors.TryGetValue(groupKey, out var custom) ? custom : null;
            picker.LoadColor(storedBgRgb, defaultBgRgb);
        }
        else if (nextTab == GroupAvatarTab.Icon)
        {
            picker.Dirty = false;
            picker.LivePreview = false;
            picker.HexInvalid = false;
            picker.ClearFailure(ColorSaveTarget.GroupAvatar(groupKey, GroupAvatarTab.Icon));
        }
        else if (nextTab == GroupAvatarTab.IconColor)
        {
            var currentBg = GetGroupAvatarColor(groupKey, displayName);
            var adaptiveVec = ChatVisuals.AdaptiveGroupIconColor(currentBg);
            var defaultIconRgb = Vec3ToRgb(new Vector3(adaptiveVec.X, adaptiveVec.Y, adaptiveVec.Z));
            uint? storedIconRgb = state.GroupAvatarIconColors.TryGetValue(groupKey, out var custom) ? custom : null;
            picker.LoadColor(storedIconRgb, defaultIconRgb);
        }
    }

    private void DrawGroupIconPickerBody(
        ImDrawListPtr draw,
        Vector2 origin,
        float innerW,
        float cursorY,
        ConversationKey groupKey,
        bool isSaving,
        float scale
    )
    {
        var subLabelFont = ImGui.GetFontSize() * 0.84f;
        ChatVisuals.AddText(
            draw,
            new Vector2(origin.X, cursorY),
            subLabelFont,
            ChatVisuals.Color(ChatVisuals.Muted),
            Loc.Text("AvatarIconPresets")
        );
        cursorY += subLabelFont + 6f * scale;

        const int columns = 6;
        var tileGap = 6f * scale;
        var tileSide = MathF.Min(32f * scale, MathF.Floor((innerW - tileGap * (columns - 1)) / columns));
        var gridWidth = columns * tileSide + (columns - 1) * tileGap;
        var gridStartX = origin.X + (innerW - gridWidth) * 0.5f;
        var defaultIcon = GroupProfileStore.GetDefaultIcon(groupKey.Kind);
        var activeIcon = GetGroupAvatarIcon(groupKey) ?? defaultIcon;
        var icons = GroupProfileStore.SelectableIcons;

        for (var i = 0; i < icons.Count; i++)
        {
            var icon = icons[i];
            var col = i % columns;
            var row = i / columns;
            var tilePos = new Vector2(gridStartX + col * (tileSide + tileGap), cursorY + row * (tileSide + tileGap));
            var tileSize = new Vector2(tileSide);

            ImGui.SetCursorScreenPos(tilePos);
            bool picked;
            using (ImRaii.Disabled(isSaving))
                picked = ImGui.InvisibleButton($"##group-icon-preset-{i}", tileSize);

            var hovered = !isSaving && ImGui.IsItemHovered();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

            var isSelected = icon == activeIcon;
            var tileBg =
                isSelected ? ChatVisuals.ReplyOptionActive
                : hovered ? ChatVisuals.ListHover
                : ChatVisuals.ListBg;
            draw.AddRectFilled(tilePos, tilePos + tileSize, ChatVisuals.Color(tileBg), 7f * scale);
            if (isSelected)
                draw.AddRect(
                    tilePos,
                    tilePos + tileSize,
                    ChatVisuals.Color(ChatVisuals.HeaderPinkActive),
                    7f * scale,
                    ImDrawFlags.None,
                    MathF.Max(1.6f, 1.8f * scale)
                );
            else if (hovered)
                draw.AddRect(
                    tilePos,
                    tilePos + tileSize,
                    ChatVisuals.Color(ChatVisuals.ModalButtonHoverBorder),
                    7f * scale,
                    ImDrawFlags.None,
                    MathF.Max(1.2f, 1.3f * scale)
                );

            var iconCenter = tilePos + tileSize * 0.5f;
            var iconSize = tileSide * 0.58f;
            var iconCol = isSelected ? ChatVisuals.Ink : ChatVisuals.SystemText;
            ChatVisuals.DrawGroupIcon(
                draw,
                icon,
                iconCenter,
                iconSize,
                ChatVisuals.Color(iconCol),
                ChatVisuals.Color(tileBg)
            );

            if (picked)
            {
                GroupAvatarIcon? next = icon == defaultIcon ? null : icon;
                SaveGroupAvatarIcon(groupKey, next);
            }
        }

        var rows = (icons.Count + columns - 1) / columns;
        var gridBottomY = cursorY + rows * tileSide + Math.Max(0, rows - 1) * tileGap;
        ImGui.SetCursorScreenPos(new Vector2(origin.X, gridBottomY));
        ImGui.Dummy(new Vector2(innerW, 2f * scale));

        if (sessionState.ColorPicker.HasFailed(ColorSaveTarget.GroupAvatar(groupKey, GroupAvatarTab.Icon)))
        {
            ImGui.Dummy(new Vector2(innerW, 4f * scale));
            var errPos = ImGui.GetCursorScreenPos();
            var errText = Loc.Text("SaveFailed");
            var errSize = ChatVisuals.CalcTextSize(errText, subLabelFont, innerW);
            ChatVisuals.AddText(draw, errPos, subLabelFont, ChatVisuals.Color(ChatVisuals.AlertText), errText, innerW);
            ImGui.Dummy(new Vector2(innerW, errSize.Y));
        }
    }

    private void SaveGroupAvatarIcon(ConversationKey groupKey, GroupAvatarIcon? icon)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        if (icon is { } value)
            state.GroupAvatarIcons[groupKey] = value;
        else
            state.GroupAvatarIcons.Remove(groupKey);

        state.GroupProfilesSync.MarkLocalMutation();
        var next = groupProfileStore.SaveAvatarIconAsync(active.ContentId, groupKey, icon);
        ObserveStoreTask(next, "Failed to save group avatar icon.");
        state.ColorPicker.TrackGroupSave(ColorSaveTarget.GroupAvatar(groupKey, GroupAvatarTab.Icon), next);
    }
}
