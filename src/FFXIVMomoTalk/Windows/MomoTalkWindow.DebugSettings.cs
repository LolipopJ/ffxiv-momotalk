#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const int DebugEggGridColumns = 5;
    private float debugForceAliceTrueEndingAnim;
    private float debugShowcaseSwitchAnim;
    private static readonly Vector4 DebugUnlockedBg = new(0.831f, 0.949f, 0.875f, 1f);
    private static readonly Vector4 DebugUnlockedHoverBg = new(0.749f, 0.918f, 0.816f, 1f);
    private static readonly Vector4 DebugUnlockedSelectedBg = new(0.706f, 0.902f, 0.784f, 1f);
    private static readonly Vector4 DebugUnlockedBorder = new(0.424f, 0.780f, 0.604f, 1f);

    private readonly record struct DebugSettingsMetrics(
        float InnerWidth,
        float LabelFontSize,
        float LabelHeight,
        float InputHeight,
        float FieldGap,
        float UiScale,
        float DividerHeight,
        string ScreenshotHintText,
        float ScreenshotHintFontSize,
        float ScreenshotHintHeight,
        float EggButtonSize,
        float EggButtonGap,
        float EggGridHeight,
        bool ShowAliceTrueEndingToggle,
        float PromoCardHeight,
        float EggCardHeight,
        float CardGap,
        float BodyHeight
    );

    private bool ShouldShowDebugAliceTrueEndingToggle()
    {
        if (IsAliceTalkActive())
            return true;

        return debugPromoController?.Settings.NextEasterEgg == ThemeEasterEggs.AliceKey;
    }

    private DebugSettingsMetrics MeasureDebugSettings(
        float innerWidth,
        float labelFontSize,
        float labelHeight,
        float inputHeight,
        float fieldGap,
        float uiScale
    )
    {
        var count = ThemeEasterEggs.All.Count;
        var cols = Math.Max(1, Math.Min(DebugEggGridColumns, count));
        var rows = Math.Max(1, (count + cols - 1) / cols);
        var gap = 8f * uiScale;
        var btnSize = MathF.Min(48f * uiScale, MathF.Max(28f * uiScale, (innerWidth - (cols - 1) * gap) / cols));
        var gridHeight = rows * btnSize + Math.Max(0, rows - 1) * gap;
        var dividerHeight = 16f * uiScale;
        var screenshotHintText = Loc.Text("DebugScreenshotHint");
        var screenshotHintFontSize = labelFontSize * 0.90f;
        var screenshotHintHeight = ChatVisuals.CalcTextSize(screenshotHintText, screenshotHintFontSize, innerWidth).Y;
        var promoContentHeight =
            inputHeight
            + fieldGap
            + inputHeight
            + fieldGap
            + labelHeight
            + inputHeight
            + fieldGap
            + inputHeight
            + fieldGap
            + labelHeight
            + screenshotHintHeight
            + 6f * uiScale
            + inputHeight;
        var showAliceTrueEndingToggle = ShouldShowDebugAliceTrueEndingToggle();
        var eggContentHeight =
            labelHeight
            + gridHeight
            + fieldGap
            + labelHeight
            + inputHeight
            + fieldGap
            + labelHeight
            + inputHeight
            + fieldGap
            + (showAliceTrueEndingToggle ? inputHeight + fieldGap : 0f)
            + inputHeight
            + fieldGap
            + inputHeight;
        var promoCardHeight = MeasureSettingsSectionCardHeight(null, promoContentHeight, labelFontSize, uiScale);
        var eggCardHeight = MeasureSettingsSectionCardHeight(null, eggContentHeight, labelFontSize, uiScale);
        var cardGap = SettingsCardGap * uiScale;
        var bodyHeight = promoCardHeight + cardGap + eggCardHeight;
        return new DebugSettingsMetrics(
            innerWidth,
            labelFontSize,
            labelHeight,
            inputHeight,
            fieldGap,
            uiScale,
            dividerHeight,
            screenshotHintText,
            screenshotHintFontSize,
            screenshotHintHeight,
            btnSize,
            gap,
            gridHeight,
            showAliceTrueEndingToggle,
            promoCardHeight,
            eggCardHeight,
            cardGap,
            bodyHeight
        );
    }

    private float DrawDebugSettings(
        ImDrawListPtr draw,
        float cardLeftX,
        float cardWidth,
        float cursorY,
        DebugSettingsMetrics m,
        float alpha,
        bool interactive
    )
    {
        var promoCardTop = cursorY;
        var promoContentPos = DrawSettingsSectionCard(
            draw,
            new Vector2(cardLeftX, promoCardTop),
            cardWidth,
            m.PromoCardHeight,
            null,
            m.LabelFontSize,
            m.UiScale,
            alpha
        );
        DrawDebugPromoSection(draw, promoContentPos.X, promoContentPos.Y, m, alpha, interactive);

        var eggCardTop = promoCardTop + m.PromoCardHeight + m.CardGap;
        var eggContentPos = DrawSettingsSectionCard(
            draw,
            new Vector2(cardLeftX, eggCardTop),
            cardWidth,
            m.EggCardHeight,
            null,
            m.LabelFontSize,
            m.UiScale,
            alpha
        );
        var leftX = eggContentPos.X;
        cursorY = eggContentPos.Y;

        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            m.LabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            Loc.Text("DebugNextEasterEgg"),
            m.UiScale
        );
        cursorY += m.LabelHeight;

        var debugSettings = debugPromoController?.Settings;
        var selectedKey = debugSettings?.NextEasterEgg;
        var eggs = ThemeEasterEggs.All;
        var cols = Math.Max(1, Math.Min(DebugEggGridColumns, eggs.Count));
        var rounding = 10f * m.UiScale;

        for (var i = 0; i < eggs.Count; i++)
        {
            var egg = eggs[i];
            var col = i % cols;
            var row = i / cols;
            var btnPos = new Vector2(
                leftX + col * (m.EggButtonSize + m.EggButtonGap),
                cursorY + row * (m.EggButtonSize + m.EggButtonGap)
            );
            var btnMax = btnPos + new Vector2(m.EggButtonSize, m.EggButtonSize);
            var btnCenter = btnPos + new Vector2(m.EggButtonSize * 0.5f, m.EggButtonSize * 0.5f);
            var isSelected = selectedKey == egg.Key;
            var isUnlocked = config.IsEasterEggUnlocked(egg.Key);
            var palette = egg.EffectivePalette;

            ImGui.SetCursorScreenPos(btnPos);
            var clicked =
                interactive
                && debugSettings is not null
                && ImGui.InvisibleButton($"##debug-egg-btn-{egg.Key}", new Vector2(m.EggButtonSize, m.EggButtonSize));
            var hovered = interactive && debugSettings is not null && ImGui.IsItemHovered();

            if (clicked && debugSettings is not null)
            {
                debugSettings.NextEasterEgg = isSelected ? null : egg.Key;
                debugSettings.Save();
            }

            if (hovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                ChatVisuals.SetTooltip(FormatEasterEggOption(egg.Key));
            }

            if (isSelected)
            {
                var glowPad = 3.0f * m.UiScale;
                draw.AddRectFilled(
                    btnPos - new Vector2(glowPad, glowPad),
                    btnMax + new Vector2(glowPad, glowPad),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(palette.Accent, alpha * 0.24f)),
                    rounding + glowPad * 0.8f
                );
            }

            var bg = isUnlocked
                ? isSelected
                    ? DebugUnlockedSelectedBg
                    : hovered
                        ? DebugUnlockedHoverBg
                        : DebugUnlockedBg
                : isSelected
                    ? palette.AnniversaryBadgeBg
                    : hovered
                        ? palette.PinnedRowBg
                        : ChatVisuals.ListBg;
            draw.AddRectFilled(btnPos, btnMax, ChatVisuals.Color(ChatVisuals.ScaleAlpha(bg, alpha)), rounding);

            if (
                easterEggTextures.TryGetFrame(
                    egg,
                    0,
                    egg.Key == ThemeEasterEggs.AemeathKey ? ImGui.GetTime() : 0.0,
                    out var frame
                )
            )
            {
                var iconPad = 5f * m.UiScale;
                var iconBox = m.EggButtonSize - iconPad * 2f;
                DrawEasterEggFrame(
                    draw,
                    frame,
                    btnPos + new Vector2(iconPad, iconPad),
                    iconBox,
                    hovered && !isSelected ? 1.06f : 1f,
                    Vector2.Zero,
                    alpha
                );
            }

            if (isSelected)
            {
                var innerInset = 1.4f * m.UiScale;
                draw.AddRect(
                    btnPos + new Vector2(innerInset, innerInset),
                    btnMax - new Vector2(innerInset, innerInset),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha * 0.92f)),
                    MathF.Max(2f, rounding - innerInset),
                    ImDrawFlags.None,
                    MathF.Max(1f, 1.2f * m.UiScale)
                );
                draw.AddRect(
                    btnPos,
                    btnMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(palette.AccentActive, alpha)),
                    rounding,
                    ImDrawFlags.None,
                    MathF.Max(1.6f, 2.1f * m.UiScale)
                );

                var pillW = 14f * m.UiScale;
                var pillH = 2.8f * m.UiScale;
                var pillMin = new Vector2(btnCenter.X - pillW * 0.5f, btnMax.Y - pillH * 0.5f);
                var pillMax = new Vector2(btnCenter.X + pillW * 0.5f, btnMax.Y + pillH * 0.5f);
                draw.AddRectFilled(
                    pillMin,
                    pillMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(palette.AccentActive, alpha)),
                    pillH * 0.5f
                );
            }
            else
            {
                var borderCol =
                    hovered ? palette.Accent
                    : isUnlocked ? DebugUnlockedBorder
                    : ChatVisuals.ModalButtonBorder;
                draw.AddRect(
                    btnPos,
                    btnMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(borderCol, alpha * (hovered ? 0.85f : 0.75f))),
                    rounding,
                    ImDrawFlags.None,
                    MathF.Max(1f, 1.15f * m.UiScale)
                );
            }
        }

        cursorY += m.EggGridHeight + m.FieldGap;

        DrawDebugSimulatedTimeSlotCombo(draw, leftX, cursorY, m, alpha, interactive);
        cursorY += m.LabelHeight + m.InputHeight + m.FieldGap;

        DrawDebugSimulatedHolidayCombo(draw, leftX, cursorY, m, alpha, interactive);
        cursorY += m.LabelHeight + m.InputHeight + m.FieldGap;

        if (m.ShowAliceTrueEndingToggle)
        {
            var switchWidth = 44f * m.UiScale;
            var switchHeight = 24f * m.UiScale;
            var toggleRowClicked = false;
            var toggleRowHovered = false;
            if (interactive)
            {
                ImGui.SetCursorScreenPos(new Vector2(leftX, cursorY));
                toggleRowClicked = ImGui.InvisibleButton(
                    "##debug-force-alice-true-ending",
                    new Vector2(m.InnerWidth, m.InputHeight)
                );
                toggleRowHovered = ImGui.IsItemHovered();
                if (toggleRowHovered)
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            }

            if (toggleRowHovered)
            {
                var pad = 4f * m.UiScale;
                draw.AddRectFilled(
                    new Vector2(leftX - pad, cursorY),
                    new Vector2(leftX + m.InnerWidth + pad, cursorY + m.InputHeight),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, alpha * 0.55f)),
                    6f * m.UiScale
                );
            }

            var toggleLabelMaxW = MathF.Max(40f * m.UiScale, m.InnerWidth - switchWidth - 14f * m.UiScale);
            var toggleLabel = ChatVisuals.TruncateSingleLine(
                Loc.Text("DebugForceAliceTrueEnding"),
                m.LabelFontSize,
                toggleLabelMaxW
            );
            var toggleLabelSize = ChatVisuals.CalcTextSize(toggleLabel, m.LabelFontSize);
            ChatVisuals.AddBoldText(
                draw,
                new Vector2(leftX, cursorY + (m.InputHeight - toggleLabelSize.Y) * 0.5f),
                m.LabelFontSize,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
                toggleLabel,
                m.UiScale
            );
            var switchPos = new Vector2(
                leftX + m.InnerWidth - switchWidth,
                cursorY + (m.InputHeight - switchHeight) * 0.5f
            );
            ChatVisuals.DrawToggleSwitch(
                draw,
                "##debug-force-alice-true-ending-sw",
                switchPos,
                debugSettings?.ForceAliceTrueEnding == true,
                ref debugForceAliceTrueEndingAnim,
                m.UiScale,
                alpha,
                interactive: false,
                hoveredOverride: toggleRowHovered
            );
            if (toggleRowClicked && debugSettings is not null)
            {
                debugSettings.ForceAliceTrueEnding = !debugSettings.ForceAliceTrueEnding;
                debugSettings.Save();
            }

            cursorY += m.InputHeight + m.FieldGap;
        }

        var canClearHolidaySeen = interactive && config.EasterEggHolidaySeenDates.Count > 0;
        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-clear-holiday-seen",
                Loc.Text("DebugClearHolidaySeenDates"),
                new Vector2(leftX, cursorY),
                new Vector2(m.InnerWidth, m.InputHeight),
                primary: false,
                enabled: canClearHolidaySeen,
                m.UiScale,
                alpha
            )
        )
        {
            if (config.ClearEasterEggHolidaySeenDates())
                SaveConfig();

            RefreshActiveEasterEggForDebugSimulation();
        }

        cursorY += m.InputHeight + m.FieldGap;

        var canClear =
            interactive
            && (
                config.UnlockedEasterEggs.Count > 0
                || config.UnseenEasterEggs.Count > 0
                || config.ActiveEasterEgg is not null
            );
        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-clear-easter-eggs",
                Loc.Text("DebugClearEasterEggs"),
                new Vector2(leftX, cursorY),
                new Vector2(m.InnerWidth, m.InputHeight),
                primary: false,
                enabled: canClear,
                m.UiScale,
                alpha,
                danger: true
            )
        )
        {
            config.ClearUnlockedEasterEggs();
            ActivateEasterEgg(null);
            ClearHoveredEggMenu();
            SyncThemeAnimations(triggerPop: false);
            SaveConfig();
        }

        return eggCardTop + m.EggCardHeight;
    }

    private static string FormatEasterEggOption(string? key)
    {
        if (ThemeEasterEggs.Find(key) is not { } egg)
            return Loc.Text("DebugNone");

        if (egg.IsStandalone)
            return egg.DisplayName;

        var themeNames = string.Join(
            " / ",
            egg.BaseThemes.Select(id => Loc.Text(ChatVisuals.FindTheme(id.ToString()).LocKey))
        );
        return $"{themeNames} - {egg.DisplayName}";
    }

    private void DrawDebugSimulatedTimeSlotCombo(
        ImDrawListPtr draw,
        float leftX,
        float cursorY,
        DebugSettingsMetrics m,
        float alpha,
        bool interactive
    )
    {
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            m.LabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            Loc.Text("DebugSimulatedTimeSlot"),
            m.UiScale
        );

        var preview = debugSimulatedTimeSlot switch
        {
            EasterEggTimeSlot.Morning => Loc.Text("DebugTimeMorning"),
            EasterEggTimeSlot.Afternoon => Loc.Text("DebugTimeAfternoon"),
            EasterEggTimeSlot.Evening => Loc.Text("DebugTimeEvening"),
            EasterEggTimeSlot.LateNight => Loc.Text("DebugTimeLateNight"),
            _ => Loc.Text("DebugSimAuto"),
        };
        var comboPos = new Vector2(leftX, cursorY + m.LabelHeight);
        using var colors = ChatVisuals.PushSettingsComboColors();
        using var style = ChatVisuals.PushSettingsComboStyle(m.InputHeight, m.UiScale);
        using var combo = ChatVisuals.BeginSettingsCombo("##debug-sim-timeslot", preview, comboPos, m.InnerWidth);
        if (!combo || !interactive)
            return;

        var previous = debugSimulatedTimeSlot;
        if (ChatVisuals.SelectSettingsOption(Loc.Text("DebugSimAuto"), "auto", previous is null, m.InputHeight))
            debugSimulatedTimeSlot = null;

        ReadOnlySpan<(EasterEggTimeSlot Slot, string LocKey)> options =
        [
            (EasterEggTimeSlot.Morning, "DebugTimeMorning"),
            (EasterEggTimeSlot.Afternoon, "DebugTimeAfternoon"),
            (EasterEggTimeSlot.Evening, "DebugTimeEvening"),
            (EasterEggTimeSlot.LateNight, "DebugTimeLateNight"),
        ];
        foreach (var (slot, locKey) in options)
        {
            if (ChatVisuals.SelectSettingsOption(Loc.Text(locKey), locKey, previous == slot, m.InputHeight))
                debugSimulatedTimeSlot = slot;
        }

        if (debugSimulatedTimeSlot != previous)
            RefreshActiveEasterEggForDebugSimulation();
    }

    private void DrawDebugSimulatedHolidayCombo(
        ImDrawListPtr draw,
        float leftX,
        float cursorY,
        DebugSettingsMetrics m,
        float alpha,
        bool interactive
    )
    {
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            m.LabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            Loc.Text("DebugSimulatedHoliday"),
            m.UiScale
        );

        var preview = (debugSimulatedHoliday, debugSimulatedSpecialDate) switch
        {
            (EasterEggHolidayKind.NewYear, _) => Loc.Text("DebugHolidayNewYear"),
            (EasterEggHolidayKind.LunarNewYear, _) => Loc.Text("DebugHolidayLunarNewYear"),
            (EasterEggHolidayKind.Valentines, _) => Loc.Text("DebugHolidayValentines"),
            (EasterEggHolidayKind.AprilFools, _) => Loc.Text("DebugHolidayAprilFools"),
            (EasterEggHolidayKind.Halloween, _) => Loc.Text("DebugHolidayHalloween"),
            (EasterEggHolidayKind.Christmas, _) => Loc.Text("DebugHolidayChristmas"),
            (_, EasterEggSpecialDateKind.MonthBoundary) => Loc.Text("DebugSpecialMonthBoundary"),
            (_, EasterEggSpecialDateKind.SchaleAnniversary) => Loc.Text("DebugSpecialSchaleAnniversary"),
            _ => Loc.Text("DebugSimAuto"),
        };
        var comboPos = new Vector2(leftX, cursorY + m.LabelHeight);
        using var colors = ChatVisuals.PushSettingsComboColors();
        using var style = ChatVisuals.PushSettingsComboStyle(m.InputHeight, m.UiScale);
        using var combo = ChatVisuals.BeginSettingsCombo("##debug-sim-holiday", preview, comboPos, m.InnerWidth);
        if (!combo || !interactive)
            return;

        var prevHoliday = debugSimulatedHoliday;
        var prevSpecial = debugSimulatedSpecialDate;
        var isAuto = prevHoliday is null && prevSpecial is null;
        if (ChatVisuals.SelectSettingsOption(Loc.Text("DebugSimAuto"), "auto", isAuto, m.InputHeight))
        {
            debugSimulatedHoliday = null;
            debugSimulatedSpecialDate = null;
        }

        ReadOnlySpan<(EasterEggHolidayKind Holiday, string LocKey)> holidayOptions =
        [
            (EasterEggHolidayKind.NewYear, "DebugHolidayNewYear"),
            (EasterEggHolidayKind.LunarNewYear, "DebugHolidayLunarNewYear"),
            (EasterEggHolidayKind.Valentines, "DebugHolidayValentines"),
            (EasterEggHolidayKind.AprilFools, "DebugHolidayAprilFools"),
            (EasterEggHolidayKind.Halloween, "DebugHolidayHalloween"),
            (EasterEggHolidayKind.Christmas, "DebugHolidayChristmas"),
        ];
        foreach (var (holiday, locKey) in holidayOptions)
        {
            if (ChatVisuals.SelectSettingsOption(Loc.Text(locKey), locKey, prevHoliday == holiday, m.InputHeight))
            {
                debugSimulatedHoliday = holiday;
                debugSimulatedSpecialDate = null;
            }
        }

        ReadOnlySpan<(EasterEggSpecialDateKind Special, string LocKey)> specialOptions =
        [
            (EasterEggSpecialDateKind.MonthBoundary, "DebugSpecialMonthBoundary"),
            (EasterEggSpecialDateKind.SchaleAnniversary, "DebugSpecialSchaleAnniversary"),
        ];
        foreach (var (special, locKey) in specialOptions)
        {
            if (ChatVisuals.SelectSettingsOption(Loc.Text(locKey), locKey, prevSpecial == special, m.InputHeight))
            {
                debugSimulatedHoliday = null;
                debugSimulatedSpecialDate = special;
            }
        }

        if (debugSimulatedHoliday != prevHoliday || debugSimulatedSpecialDate != prevSpecial)
            RefreshActiveEasterEggForDebugSimulation();
    }

    private float DrawDebugPromoSection(
        ImDrawListPtr draw,
        float leftX,
        float cursorY,
        DebugSettingsMetrics m,
        float alpha,
        bool interactive
    )
    {
        var colGap = 8f * m.UiScale;
        var halfW = MathF.Max(60f * m.UiScale, (m.InnerWidth - colGap) * 0.5f);

        var showcaseActive = debugPromoController?.IsShowcaseActive ?? false;
        var showcaseInteractive =
            interactive && debugPromoController is not null && !debugPromoController.IsShowcaseTransitioning;
        var switchWidth = 44f * m.UiScale;
        var switchHeight = 24f * m.UiScale;
        var showcaseRowClicked = false;
        var showcaseRowHovered = false;
        if (showcaseInteractive)
        {
            ImGui.SetCursorScreenPos(new Vector2(leftX, cursorY));
            showcaseRowClicked = ImGui.InvisibleButton(
                "##debug-showcase-mode",
                new Vector2(m.InnerWidth, m.InputHeight)
            );
            showcaseRowHovered = ImGui.IsItemHovered();
            if (showcaseRowHovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        if (showcaseRowHovered)
        {
            var pad = 4f * m.UiScale;
            draw.AddRectFilled(
                new Vector2(leftX - pad, cursorY),
                new Vector2(leftX + m.InnerWidth + pad, cursorY + m.InputHeight),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, alpha * 0.55f)),
                6f * m.UiScale
            );
        }

        var showcaseLabelMaxW = MathF.Max(40f * m.UiScale, m.InnerWidth - switchWidth - 14f * m.UiScale);
        var showcaseLabel = ChatVisuals.TruncateSingleLine(
            Loc.Text("DebugShowcaseMode"),
            m.LabelFontSize,
            showcaseLabelMaxW
        );
        var showcaseLabelSize = ChatVisuals.CalcTextSize(showcaseLabel, m.LabelFontSize);
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY + (m.InputHeight - showcaseLabelSize.Y) * 0.5f),
            m.LabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            showcaseLabel,
            m.UiScale
        );
        var showcaseSwitchPos = new Vector2(
            leftX + m.InnerWidth - switchWidth,
            cursorY + (m.InputHeight - switchHeight) * 0.5f
        );
        ChatVisuals.DrawToggleSwitch(
            draw,
            "##debug-showcase-mode-sw",
            showcaseSwitchPos,
            showcaseActive,
            ref debugShowcaseSwitchAnim,
            m.UiScale,
            alpha,
            interactive: false,
            hoveredOverride: showcaseRowHovered
        );
        if (showcaseRowClicked)
            debugPromoController!.SetShowcaseEnabled(!showcaseActive);
        cursorY += m.InputHeight + m.FieldGap;

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-open-showcase-avatars",
                Loc.Text("DebugOpenShowcaseAvatars"),
                new Vector2(leftX, cursorY),
                new Vector2(halfW, m.InputHeight),
                primary: false,
                enabled: interactive && debugPromoController is not null,
                m.UiScale,
                alpha
            )
        )
        {
            debugPromoController!.OpenAvatarFolder();
        }

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-refresh-showcase-avatars",
                Loc.Text("DebugRefreshShowcaseAvatars"),
                new Vector2(leftX + halfW + colGap, cursorY),
                new Vector2(m.InnerWidth - halfW - colGap, m.InputHeight),
                primary: false,
                enabled: interactive && showcaseActive && debugPromoController is not null,
                m.UiScale,
                alpha
            )
        )
        {
            debugPromoController!.RefreshAvatars();
        }
        cursorY += m.InputHeight + m.FieldGap;

        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            m.LabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            Loc.Text("DebugWindowPresets"),
            m.UiScale
        );
        cursorY += m.LabelHeight;

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-size-wide",
                Loc.Text("DebugResetWideSize"),
                new Vector2(leftX, cursorY),
                new Vector2(halfW, m.InputHeight),
                primary: false,
                enabled: interactive,
                m.UiScale,
                alpha
            )
        )
        {
            ResetLogicalSize(DefaultExpandedWidth, DefaultExpandedHeight);
        }

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-size-narrow",
                Loc.Text("DebugResetNarrowSize"),
                new Vector2(leftX + halfW + colGap, cursorY),
                new Vector2(m.InnerWidth - halfW - colGap, m.InputHeight),
                primary: false,
                enabled: interactive,
                m.UiScale,
                alpha
            )
        )
        {
            ResetLogicalSize(DefaultNarrowWidth, DefaultNarrowHeight);
        }
        cursorY += m.InputHeight + m.FieldGap;

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-replay-intro",
                Loc.Text("DebugReplayIntro"),
                new Vector2(leftX, cursorY),
                new Vector2(m.InnerWidth, m.InputHeight),
                primary: false,
                enabled: interactive,
                m.UiScale,
                alpha
            )
        )
        {
            ReplayIntroAnimation();
        }
        cursorY += m.InputHeight + m.FieldGap;

        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            m.LabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            Loc.Text("DebugScreenshotSection"),
            m.UiScale
        );
        cursorY += m.LabelHeight;

        ChatVisuals.AddText(
            draw,
            new Vector2(leftX, cursorY),
            m.ScreenshotHintFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, alpha)),
            m.ScreenshotHintText,
            m.InnerWidth
        );
        cursorY += m.ScreenshotHintHeight + 6f * m.UiScale;

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##debug-open-screenshots",
                Loc.Text("DebugOpenScreenshotsFolder"),
                new Vector2(leftX, cursorY),
                new Vector2(m.InnerWidth, m.InputHeight),
                primary: false,
                enabled: interactive && debugPromoController is not null,
                m.UiScale,
                alpha
            )
        )
        {
            debugPromoController!.OpenScreenshotsFolder();
        }
        cursorY += m.InputHeight;

        return cursorY;
    }
}
#endif
