using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const string ColorPickerPopupId = "##color-picker-popup";

    private static readonly uint DefaultInkRgb = Vec3ToRgb(
        new Vector3(ChatVisuals.Ink.X, ChatVisuals.Ink.Y, ChatVisuals.Ink.Z)
    );

    private static readonly uint[] PresetNameColors =
    [
        0xD9536F, // Coral Rose
        0xC0392B, // Crimson
        0xD97706, // Amber
        0x9A7B0A, // Ochre Gold
        0x1F8A5B, // Emerald
        0x14848B, // Teal
        0x2E7AC5, // Cobalt
        0x4F46E5, // Indigo
        0x7C3AED, // Violet
        0xC0267A, // Magenta
        0x8B5A2B, // Chestnut
        0x4B5A6F, // Slate
    ];

    private void UpdateGroupProfiles()
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        if (state.ColorPicker.HarvestGroupSaves(out var saveFailed) && (saveFailed || state.GroupProfilesSync.Failed))
            state.GroupProfilesSync.Invalidate();

        var result = state.GroupProfilesSync.Poll(
            groupProfileStore.Revision,
            () => groupProfileStore.ReadAllAsync(active.ContentId),
            pauseQuery: state.ColorPicker.HasPendingGroupSaves,
            onQueryError: exception => log.Error(exception, "Failed to read group profiles.")
        );
        if (!result.HasValue)
            return;

        state.GroupNameColors.Clear();
        foreach (var (key, rgb) in result.Value!.NameColors)
            state.GroupNameColors[key] = rgb;

        state.GroupAvatarColors.Clear();
        foreach (var (key, rgb) in result.Value.AvatarColors)
            state.GroupAvatarColors[key] = rgb;

        state.GroupAvatarIcons.Clear();
        foreach (var (key, icon) in result.Value.AvatarIcons)
            state.GroupAvatarIcons[key] = icon;

        state.GroupAvatarIconColors.Clear();
        foreach (var (key, rgb) in result.Value.AvatarIconColors)
            state.GroupAvatarIconColors[key] = rgb;
    }

    private Vector4 GetFriendNameColor(ulong contentId)
    {
        var picker = sessionState.ColorPicker;
        if (
            picker.IsOpen
            && picker.LivePreview
            && picker.Target.Kind == ColorPickerKind.FriendName
            && picker.Target.FriendContentId == contentId
        )
        {
            return new Vector4(picker.Rgb, 1f);
        }

        return sessionState.FriendColors.TryGetValue(contentId, out var rgb) ? ChatVisuals.Hex(rgb) : ChatVisuals.Ink;
    }

    private Vector4 GetGroupSpeakerNameColor(SocialSnapshot snapshot, PlayerIdentity author)
    {
        if (author.ContentId != 0)
            return GetFriendNameColor(author.ContentId);

        if (snapshot.Friends is null)
            return ChatVisuals.Ink;

        var world = string.IsNullOrEmpty(author.World) ? null : author.World;
        var matched = snapshot.ResolveTellPeer(new TellPeer(author.Name, author.WorldId, world));
        return matched is not null ? GetFriendNameColor(matched.ContentId) : ChatVisuals.Ink;
    }

    private Vector4 GetGroupNameColor(ConversationKey groupKey)
    {
        var picker = sessionState.ColorPicker;
        if (
            picker.IsOpen
            && picker.LivePreview
            && picker.Target.Kind == ColorPickerKind.GroupName
            && picker.Target.GroupKey == groupKey
        )
        {
            return new Vector4(picker.Rgb, 1f);
        }

        return sessionState.GroupNameColors.TryGetValue(groupKey, out var rgb) ? ChatVisuals.Hex(rgb) : ChatVisuals.Ink;
    }

    private void DrawInteractiveFriendName(
        ImDrawListPtr draw,
        ulong contentId,
        string nameText,
        float nameFontSize,
        Vector2 namePos,
        Vector2 nameSize,
        float maxWidth,
        float scale,
        Func<string?>? extraTooltip = null,
        Action? onRightClick = null
    )
    {
        var target = new ColorPickerTarget(ColorPickerKind.FriendName, FriendContentId: contentId);
        uint? stored = sessionState.FriendColors.TryGetValue(contentId, out var rgb) ? rgb : null;
        DrawInteractiveNameColor(
            draw,
            target,
            stored,
            DefaultInkRgb,
            GetFriendNameColor(contentId),
            nameText,
            nameFontSize,
            namePos,
            nameSize,
            maxWidth,
            scale,
            extraTooltip,
            onRightClick
        );
    }

    private void DrawInteractiveGroupName(
        ImDrawListPtr draw,
        ConversationKey groupKey,
        string nameText,
        float nameFontSize,
        Vector2 namePos,
        Vector2 nameSize,
        float maxWidth,
        float scale,
        Action? onRightClick = null
    )
    {
        var target = new ColorPickerTarget(ColorPickerKind.GroupName, GroupKey: groupKey);
        uint? stored = sessionState.GroupNameColors.TryGetValue(groupKey, out var rgb) ? rgb : null;
        DrawInteractiveNameColor(
            draw,
            target,
            stored,
            DefaultInkRgb,
            GetGroupNameColor(groupKey),
            nameText,
            nameFontSize,
            namePos,
            nameSize,
            maxWidth,
            scale,
            onRightClick: onRightClick
        );
    }

    private void DrawInteractiveNameColor(
        ImDrawListPtr draw,
        ColorPickerTarget target,
        uint? storedRgb,
        uint defaultRgb,
        Vector4 nameColor,
        string nameText,
        float nameFontSize,
        Vector2 namePos,
        Vector2 nameSize,
        float maxWidth,
        float scale,
        Func<string?>? extraTooltip = null,
        Action? onRightClick = null
    )
    {
        var pad = new Vector2(8f, 3f) * scale;
        var boxWidth = MathF.Min(maxWidth, nameSize.X + pad.X * 2f);
        var boxSize = new Vector2(boxWidth, nameSize.Y + pad.Y * 2f);
        var boxPos = new Vector2(namePos.X + (nameSize.X - boxWidth) * 0.5f, namePos.Y - pad.Y);

        ImGui.SetCursorScreenPos(boxPos);
        var clicked = ImGui.InvisibleButton("##open-name-color", boxSize);
        var hovered = ImGui.IsItemHovered();
        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            onRightClick?.Invoke();

        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            draw.AddRectFilled(boxPos, boxPos + boxSize, ChatVisuals.Color(ChatVisuals.ListBg), 8f * scale);
            if (!ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup))
            {
                var extra = extraTooltip?.Invoke();
                if (string.IsNullOrEmpty(extra))
                {
                    ChatVisuals.SetTooltip(Loc.Text("EditNameColor"));
                }
                else
                {
                    using var tooltip = ChatVisuals.BeginTooltip();
                    ImGui.TextUnformatted(Loc.Text("EditNameColor"));
                    ImGui.Separator();
                    ImGui.TextUnformatted(extra);
                }
            }
        }

        ChatVisuals.AddBoldText(draw, namePos, nameFontSize, ChatVisuals.Color(nameColor), nameText, scale);

        if (clicked)
        {
            CommitActiveNote();
            CommitPendingColor();
            sessionState.ColorPicker.Open(
                target,
                storedRgb,
                defaultRgb,
                new Vector2(namePos.X, boxPos.Y + boxSize.Y + 4f * scale),
                openedFrame: ImGui.GetFrameCount()
            );
            ImGui.OpenPopup(ColorPickerPopupId);
        }
    }

    private void DrawFriendColorPopup(ulong friendContentId, float scale)
    {
        var target = new ColorPickerTarget(ColorPickerKind.FriendName, FriendContentId: friendContentId);
        var saveTarget = ColorSaveTarget.FriendName(friendContentId);
        DrawColorPopup(
            target,
            saveTarget,
            Loc.Text("NameColor"),
            DefaultInkRgb,
            sessionState.FriendColors.ContainsKey(friendContentId),
            sessionState.ColorPicker.IsSaving(saveTarget),
            scale
        );
    }

    private void DrawGroupColorPopup(ConversationKey groupKey, string displayName, float scale)
    {
        var picker = sessionState.ColorPicker;
        if (picker.Target.GroupKey != groupKey)
            return;

        if (picker.Target.Kind == ColorPickerKind.GroupName)
        {
            var saveTarget = ColorSaveTarget.GroupName(groupKey);
            DrawColorPopup(
                picker.Target,
                saveTarget,
                Loc.Text("NameColor"),
                DefaultInkRgb,
                sessionState.GroupNameColors.ContainsKey(groupKey),
                picker.IsSaving(saveTarget),
                scale
            );
        }
        else if (picker.Target.Kind == ColorPickerKind.GroupAvatar)
        {
            DrawGroupAvatarPopup(groupKey, displayName, scale);
        }
    }

    private void DrawColorPopup(
        ColorPickerTarget target,
        ColorSaveTarget saveTarget,
        string title,
        uint defaultRgb,
        bool hasStoredCustom,
        bool isSaving,
        float scale
    )
    {
        var picker = sessionState.ColorPicker;
        if (picker.Target != target || target.Kind == ColorPickerKind.None)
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
        var hasCustom = hasStoredCustom || picker.LivePreview;
        var cursorY = DrawColorPopupHeader(
            draw,
            origin,
            innerW,
            title,
            hasCustom,
            isSaving,
            scale,
            out var resetClicked
        );
        if (resetClicked)
        {
            picker.LoadColor(null, defaultRgb);
            SaveColor(saveTarget, null);
        }

        DrawColorPickerBody(
            draw,
            origin,
            innerW,
            cursorY,
            target,
            saveTarget,
            PresetNameColors,
            defaultRgb,
            isSaving,
            scale
        );
    }

    private static float DrawColorPopupHeader(
        ImDrawListPtr draw,
        Vector2 origin,
        float innerW,
        string title,
        bool hasCustom,
        bool isSaving,
        float scale,
        out bool resetClicked
    )
    {
        var headerH = 24f * scale;
        var titleFont = ImGui.GetFontSize() * 0.94f;
        var resetFont = ImGui.GetFontSize() * 0.84f;

        var resetLabel = Loc.Text("ResetColor");
        var resetSize = ChatVisuals.CalcTextSize(resetLabel, resetFont);
        var resetBtnSize = new Vector2(resetSize.X + 12f * scale, headerH);
        var resetPos = new Vector2(origin.X + innerW - resetBtnSize.X, origin.Y);

        var titleText = ChatVisuals.TruncateSingleLine(
            title,
            titleFont,
            MathF.Max(40f * scale, innerW - resetBtnSize.X - 6f * scale)
        );
        var titleSize = ChatVisuals.CalcTextSize(titleText, titleFont);
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(origin.X, origin.Y + (headerH - titleSize.Y) * 0.5f),
            titleFont,
            ChatVisuals.Color(ChatVisuals.Ink),
            titleText,
            scale
        );

        var resetEnabled = hasCustom && !isSaving;
        ImGui.SetCursorScreenPos(resetPos);
        using (ImRaii.Disabled(!resetEnabled))
            resetClicked = ImGui.InvisibleButton("##color-reset-btn", resetBtnSize);

        var resetHovered = resetEnabled && ImGui.IsItemHovered();
        if (resetHovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            draw.AddRectFilled(resetPos, resetPos + resetBtnSize, ChatVisuals.Color(ChatVisuals.ListHover), 5f * scale);
        }

        ChatVisuals.AddText(
            draw,
            resetPos + (resetBtnSize - resetSize) * 0.5f,
            resetFont,
            ChatVisuals.Color(resetEnabled ? ChatVisuals.HeaderPinkActive : ChatVisuals.Placeholder),
            resetLabel
        );

        var cursorY = origin.Y + headerH + 6f * scale;
        draw.AddLine(
            new Vector2(origin.X, cursorY),
            new Vector2(origin.X + innerW, cursorY),
            ChatVisuals.Color(ChatVisuals.ModalDivider),
            1f
        );
        return cursorY + 8f * scale;
    }

    private void DrawColorPickerBody(
        ImDrawListPtr draw,
        Vector2 origin,
        float innerW,
        float cursorY,
        ColorPickerTarget target,
        ColorSaveTarget saveTarget,
        ReadOnlySpan<uint> presets,
        uint defaultRgb,
        bool isSaving,
        float scale
    )
    {
        var picker = sessionState.ColorPicker;
        var subLabelFont = ImGui.GetFontSize() * 0.84f;
        ChatVisuals.AddText(
            draw,
            new Vector2(origin.X, cursorY),
            subLabelFont,
            ChatVisuals.Color(ChatVisuals.Muted),
            Loc.Text("ColorPresets")
        );
        cursorY += subLabelFont + 5f * scale;

        const int columns = 6;
        var swatchGap = 6f * scale;
        var swatchSide = MathF.Min(28f * scale, MathF.Floor((innerW - swatchGap * (columns - 1)) / columns));
        var gridWidth = columns * swatchSide + (columns - 1) * swatchGap;
        var gridStartX = origin.X + (innerW - gridWidth) * 0.5f;
        var activeRgb = Vec3ToRgb(picker.Rgb);

        for (var i = 0; i < presets.Length; i++)
        {
            var col = i % columns;
            var row = i / columns;
            var swatchPos = new Vector2(
                gridStartX + col * (swatchSide + swatchGap),
                cursorY + row * (swatchSide + swatchGap)
            );
            var swatchSize = new Vector2(swatchSide);
            var presetRgb = presets[i];

            ImGui.SetCursorScreenPos(swatchPos);
            bool picked;
            using (ImRaii.Disabled(isSaving))
                picked = ImGui.InvisibleButton($"##color-preset-{i}", swatchSize);
            var hovered = !isSaving && ImGui.IsItemHovered();
            if (hovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                ChatVisuals.SetTooltip(FriendProfileStore.FormatHexColor(presetRgb));
            }

            var isCurrent = picker.LivePreview && activeRgb == presetRgb;
            var center = swatchPos + swatchSize * 0.5f;
            var radius = swatchSide * 0.5f - 1.5f * scale;
            var swatchVec = ChatVisuals.Hex(presetRgb);
            draw.AddCircleFilled(center, radius, ChatVisuals.Color(swatchVec), 24);
            if (GroupProfileStore.RelativeLuminance(swatchVec.X, swatchVec.Y, swatchVec.Z) > 0.85f)
                draw.AddCircle(center, radius, ChatVisuals.Color(ChatVisuals.BadgeBorder), 24, 1f);
            if (isCurrent)
                draw.AddCircle(
                    center,
                    radius + 1.5f * scale,
                    ChatVisuals.Color(ChatVisuals.Ink),
                    24,
                    MathF.Max(1.6f, 1.8f * scale)
                );
            else if (hovered)
                draw.AddCircle(
                    center,
                    radius + 1.2f * scale,
                    ChatVisuals.Color(ChatVisuals.ModalButtonHoverBorder),
                    24,
                    MathF.Max(1.3f, 1.4f * scale)
                );

            if (picked)
            {
                picker.LoadColor(presetRgb, defaultRgb);
                SaveColor(saveTarget, presetRgb);
            }
        }

        var rows = (presets.Length + columns - 1) / columns;
        cursorY += rows * swatchSide + Math.Max(0, rows - 1) * swatchGap + 10f * scale;

        ChatVisuals.AddText(
            draw,
            new Vector2(origin.X, cursorY),
            subLabelFont,
            ChatVisuals.Color(ChatVisuals.Muted),
            Loc.Text("CustomColor")
        );
        cursorY += subLabelFont + 5f * scale;

        ImGui.SetCursorScreenPos(new Vector2(origin.X, cursorY));
        ImGui.SetNextItemWidth(innerW);
        const ImGuiColorEditFlags pickerFlags =
            ImGuiColorEditFlags.NoAlpha
            | ImGuiColorEditFlags.NoSidePreview
            | ImGuiColorEditFlags.NoSmallPreview
            | ImGuiColorEditFlags.NoInputs
            | ImGuiColorEditFlags.NoLabel
            | ImGuiColorEditFlags.NoOptions
            | ImGuiColorEditFlags.PickerHueBar;

        using (ImRaii.Disabled(isSaving))
        {
            if (ImGui.ColorPicker3("##color-picker-wheel", ref picker.Rgb, pickerFlags))
            {
                picker.Hex = FriendProfileStore.FormatHexColor(Vec3ToRgb(picker.Rgb));
                picker.HexInvalid = false;
                picker.LivePreview = true;
                picker.Dirty = true;
            }
        }

        if (ImGui.IsItemDeactivatedAfterEdit() && picker.Dirty)
        {
            picker.Dirty = false;
            SaveColor(saveTarget, Vec3ToRgb(picker.Rgb));
        }

        ImGui.Dummy(new Vector2(innerW, 6f * scale));
        var hexRowPos = ImGui.GetCursorScreenPos();
        var hexH = 30f * scale;
        var previewSq = hexH;
        var hexGap = 8f * scale;
        var previewRgbVec = picker.LivePreview ? new Vector4(picker.Rgb, 1f) : ChatVisuals.Hex(defaultRgb);

        draw.AddRectFilled(hexRowPos, hexRowPos + new Vector2(previewSq), ChatVisuals.Color(previewRgbVec), 6f * scale);
        draw.AddRect(
            hexRowPos,
            hexRowPos + new Vector2(previewSq),
            ChatVisuals.Color(ChatVisuals.BadgeBorder),
            6f * scale,
            ImDrawFlags.None,
            1f
        );

        var hexInputPos = new Vector2(hexRowPos.X + previewSq + hexGap, hexRowPos.Y);
        var hexInputW = MathF.Max(60f * scale, innerW - previewSq - hexGap);
        draw.AddRectFilled(
            hexInputPos,
            hexInputPos + new Vector2(hexInputW, hexH),
            ChatVisuals.Color(ChatVisuals.White),
            7f * scale
        );

        var padY = MathF.Max(2f, (hexH - ImGui.GetFontSize()) * 0.5f);
        ImGui.SetCursorScreenPos(new Vector2(hexInputPos.X + 8f * scale, hexInputPos.Y));
        var previousHex = picker.Hex;
        bool hexEnter;
        using (ImRaii.Disabled(isSaving))
        using (ImRaii.PushColor(ImGuiCol.FrameBg, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgHovered, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.FrameBgActive, Vector4.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.FrameBorderSize, 0f))
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(2f * scale, padY)))
        {
            ImGui.SetNextItemWidth(MathF.Max(30f * scale, hexInputW - 14f * scale));
            hexEnter = ImGui.InputTextWithHint(
                "##color-picker-hex",
                Loc.Text("ColorHexHint"),
                ref picker.Hex,
                16,
                ImGuiInputTextFlags.EnterReturnsTrue
            );
        }

        var hexActive = ImGui.IsItemActive();
        var hexCommitted = hexEnter || ImGui.IsItemDeactivatedAfterEdit();
        if (!hexEnter && !StringComparer.Ordinal.Equals(picker.Hex, previousHex))
        {
            if (FriendProfileStore.TryParseHexColor(picker.Hex, allowShortForm: false, out var liveRgb))
            {
                picker.Rgb = ColorPickerState.RgbToVec3(liveRgb);
                picker.LivePreview = true;
                picker.HexInvalid = false;
                picker.Dirty = true;
            }
        }

        if (hexCommitted)
        {
            if (FriendProfileStore.TryParseHexColor(picker.Hex, allowShortForm: true, out var parsedRgb))
            {
                picker.LoadColor(parsedRgb, defaultRgb);
                SaveColor(saveTarget, parsedRgb);
            }
            else
            {
                picker.Dirty = false;
                picker.HexInvalid = true;
            }
        }

        var borderCol =
            picker.HexInvalid ? ChatVisuals.AlertText
            : hexActive ? ChatVisuals.InputFocus
            : ChatVisuals.InputBorder;
        draw.AddRect(
            hexInputPos,
            hexInputPos + new Vector2(hexInputW, hexH),
            ChatVisuals.Color(borderCol),
            7f * scale,
            ImDrawFlags.None,
            MathF.Max(1.3f, 1.5f * scale)
        );

        ImGui.SetCursorScreenPos(hexRowPos);
        ImGui.Dummy(new Vector2(innerW, hexH));

        if (picker.HexInvalid)
        {
            ImGui.Dummy(new Vector2(innerW, 4f * scale));
            var errPos = ImGui.GetCursorScreenPos();
            var errText = Loc.Text("InvalidHexColor");
            var errSize = ChatVisuals.CalcTextSize(errText, subLabelFont, innerW);
            ChatVisuals.AddText(draw, errPos, subLabelFont, ChatVisuals.Color(ChatVisuals.AlertText), errText, innerW);
            ImGui.Dummy(new Vector2(innerW, errSize.Y));
        }
        else if (picker.HasFailed(saveTarget))
        {
            ImGui.Dummy(new Vector2(innerW, 4f * scale));
            var errPos = ImGui.GetCursorScreenPos();
            var errText = Loc.Text("SaveFailed");
            var errSize = ChatVisuals.CalcTextSize(errText, subLabelFont, innerW);
            ChatVisuals.AddText(draw, errPos, subLabelFont, ChatVisuals.Color(ChatVisuals.AlertText), errText, innerW);
            ImGui.Dummy(new Vector2(innerW, errSize.Y));
        }
    }

    private void CommitPendingColor()
    {
        var picker = sessionState.ColorPicker;
        if (!picker.Dirty || picker.Target.Kind == ColorPickerKind.None)
            return;

        if (
            picker.HexInvalid
            || (picker.Target.Kind == ColorPickerKind.GroupAvatar && picker.AvatarTab == GroupAvatarTab.Icon)
        )
        {
            picker.Dirty = false;
            return;
        }

        picker.Dirty = false;
        SaveColor(picker.CurrentSaveTarget, Vec3ToRgb(picker.Rgb));
    }

    private void CloseColorPicker()
    {
        CommitPendingColor();
        sessionState.ColorPicker.Close();
    }

    private void SaveColor(ColorSaveTarget saveTarget, uint? colorRgb)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        var picker = state.ColorPicker;
        switch (saveTarget.Kind)
        {
            case ColorPickerKind.FriendName:
            {
                if (colorRgb is { } friendRgb)
                    state.FriendColors[saveTarget.FriendContentId] = friendRgb & 0xFFFFFF;
                else
                    state.FriendColors.Remove(saveTarget.FriendContentId);

                state.FriendProfilesSync.MarkLocalMutation();
                var nextFriendColorSave = friendProfileStore.SaveColorAsync(
                    active.ContentId,
                    saveTarget.FriendContentId,
                    colorRgb
                );
                ObserveStoreTask(nextFriendColorSave, "Failed to save friend name color.");
                picker.TrackFriendSave(saveTarget, nextFriendColorSave);
                break;
            }

            case ColorPickerKind.GroupName:
            {
                if (colorRgb is { } groupNameRgb)
                    state.GroupNameColors[saveTarget.GroupKey] = groupNameRgb & 0xFFFFFF;
                else
                    state.GroupNameColors.Remove(saveTarget.GroupKey);

                state.GroupProfilesSync.MarkLocalMutation();
                var nextGroupNameSave = groupProfileStore.SaveNameColorAsync(
                    active.ContentId,
                    saveTarget.GroupKey,
                    colorRgb
                );
                ObserveStoreTask(nextGroupNameSave, "Failed to save group name color.");
                picker.TrackGroupSave(saveTarget, nextGroupNameSave);
                break;
            }

            case ColorPickerKind.GroupAvatar:
            {
                if (saveTarget.AvatarTab == GroupAvatarTab.Icon)
                    return;

                state.GroupProfilesSync.MarkLocalMutation();
                if (saveTarget.AvatarTab == GroupAvatarTab.IconColor)
                {
                    if (colorRgb is { } iconRgb)
                        state.GroupAvatarIconColors[saveTarget.GroupKey] = iconRgb & 0xFFFFFF;
                    else
                        state.GroupAvatarIconColors.Remove(saveTarget.GroupKey);

                    var nextIconColorSave = groupProfileStore.SaveAvatarIconColorAsync(
                        active.ContentId,
                        saveTarget.GroupKey,
                        colorRgb
                    );
                    ObserveStoreTask(nextIconColorSave, "Failed to save group avatar icon color.");
                    picker.TrackGroupSave(saveTarget, nextIconColorSave);
                }
                else
                {
                    if (colorRgb is { } groupAvatarRgb)
                        state.GroupAvatarColors[saveTarget.GroupKey] = groupAvatarRgb & 0xFFFFFF;
                    else
                        state.GroupAvatarColors.Remove(saveTarget.GroupKey);

                    var nextAvatarColorSave = groupProfileStore.SaveAvatarColorAsync(
                        active.ContentId,
                        saveTarget.GroupKey,
                        colorRgb
                    );
                    ObserveStoreTask(nextAvatarColorSave, "Failed to save group avatar color.");
                    picker.TrackGroupSave(saveTarget, nextAvatarColorSave);
                }

                break;
            }
        }
    }

    private static uint Vec3ToRgb(Vector3 rgb)
    {
        var r = (uint)Math.Clamp((int)MathF.Round(rgb.X * 255f), 0, 255);
        var g = (uint)Math.Clamp((int)MathF.Round(rgb.Y * 255f), 0, 255);
        var b = (uint)Math.Clamp((int)MathF.Round(rgb.Z * 255f), 0, 255);
        return (r << 16) | (g << 8) | b;
    }
}
