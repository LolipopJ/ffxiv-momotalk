#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const int DebugEggGridColumns = 5;
    private float debugForceAliceTrueEndingAnim;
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
        float EggButtonSize,
        float EggButtonGap,
        float EggGridHeight,
        bool ShowAliceTrueEndingToggle,
        float BodyHeight
    );

    private bool ShouldShowDebugAliceTrueEndingToggle()
    {
        if (IsAliceTalkActive())
            return true;

        return config.DebugNextEasterEgg == ThemeEasterEggs.AliceKey;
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
        var showAliceTrueEndingToggle = ShouldShowDebugAliceTrueEndingToggle();
        var bodyHeight =
            labelHeight
            + gridHeight
            + fieldGap
            + (showAliceTrueEndingToggle ? inputHeight + fieldGap : 0f)
            + inputHeight;
        return new DebugSettingsMetrics(
            innerWidth,
            labelFontSize,
            labelHeight,
            inputHeight,
            fieldGap,
            uiScale,
            btnSize,
            gap,
            gridHeight,
            showAliceTrueEndingToggle,
            bodyHeight
        );
    }

    private float DrawDebugSettings(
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
            Loc.Text("DebugNextEasterEgg"),
            m.UiScale
        );
        cursorY += m.LabelHeight;

        var selectedKey = config.DebugNextEasterEgg;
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
                && ImGui.InvisibleButton($"##debug-egg-btn-{egg.Key}", new Vector2(m.EggButtonSize, m.EggButtonSize));
            var hovered = interactive && ImGui.IsItemHovered();

            if (clicked)
            {
                config.DebugNextEasterEgg = isSelected ? null : egg.Key;
                saveConfig();
            }

            if (hovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                ImGui.SetTooltip(FormatEasterEggOption(egg.Key));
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

        if (m.ShowAliceTrueEndingToggle)
        {
            var switchWidth = 44f * m.UiScale;
            var switchHeight = 24f * m.UiScale;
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
            if (
                ChatVisuals.DrawToggleSwitch(
                    draw,
                    "##debug-force-alice-true-ending",
                    switchPos,
                    config.DebugForceAliceTrueEnding,
                    ref debugForceAliceTrueEndingAnim,
                    m.UiScale,
                    alpha,
                    interactive
                )
            )
            {
                config.DebugForceAliceTrueEnding = !config.DebugForceAliceTrueEnding;
                saveConfig();
            }

            cursorY += m.InputHeight + m.FieldGap;
        }

        var canClear = interactive && (config.UnlockedEasterEggs.Count > 0 || config.ActiveEasterEgg is not null);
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
            saveConfig();
        }

        cursorY += m.InputHeight;
        return cursorY;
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
}
#endif
