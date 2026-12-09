#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private readonly record struct DebugSettingsMetrics(
        float InnerWidth,
        float LabelFontSize,
        float LabelHeight,
        float SubLabelFontSize,
        float SubLabelHeight,
        float InputHeight,
        float FieldGap,
        float UiScale,
        float BodyHeight
    );

    private static DebugSettingsMetrics MeasureDebugSettings(
        float innerWidth,
        float labelFontSize,
        float labelHeight,
        float subLabelFontSize,
        float subLabelHeight,
        float inputHeight,
        float fieldGap,
        float uiScale
    )
    {
        var bodyHeight =
            labelHeight + inputHeight + fieldGap + labelHeight + subLabelHeight + 6f * uiScale + inputHeight;
        return new DebugSettingsMetrics(
            innerWidth,
            labelFontSize,
            labelHeight,
            subLabelFontSize,
            subLabelHeight,
            inputHeight,
            fieldGap,
            uiScale,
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
        var preview = FormatEasterEggOption(selectedKey);
        using (ChatVisuals.PushSettingsComboColors())
        using (ChatVisuals.PushSettingsComboStyle(m.InputHeight, m.UiScale))
        using (
            var combo = ChatVisuals.BeginSettingsCombo(
                "##debug-next-easter-egg",
                preview,
                new Vector2(leftX, cursorY),
                m.InnerWidth
            )
        )
        {
            if ((bool)combo && interactive)
            {
                if (
                    ChatVisuals.SelectSettingsOption(
                        Loc.Text("DebugNone"),
                        "debug-egg-none",
                        selectedKey is null,
                        m.InputHeight
                    )
                )
                {
                    config.DebugNextEasterEgg = null;
                    saveConfig();
                }

                foreach (var egg in ThemeEasterEggs.All)
                {
                    if (
                        ChatVisuals.SelectSettingsOption(
                            FormatEasterEggOption(egg.Key),
                            $"debug-egg-{egg.Key}",
                            selectedKey == egg.Key,
                            m.InputHeight
                        )
                    )
                    {
                        config.DebugNextEasterEgg = egg.Key;
                        saveConfig();
                    }
                }
            }
        }

        cursorY += m.InputHeight + m.FieldGap;

        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, cursorY),
            m.LabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            Loc.Text("DebugUnlockedEasterEggs"),
            m.UiScale
        );
        cursorY += m.LabelHeight;

        var countText = Loc.Format("DebugUnlockedCount", config.UnlockedEasterEggs.Count, ThemeEasterEggs.All.Count);
        ChatVisuals.AddText(
            draw,
            new Vector2(leftX, cursorY),
            m.SubLabelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, alpha)),
            countText
        );
        cursorY += m.SubLabelHeight + 6f * m.UiScale;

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
            hoveredThemeEggMenu = null;
            saveConfig();
        }

        cursorY += m.InputHeight;
        return cursorY;
    }

    private static string FormatEasterEggOption(string? key)
    {
        if (ThemeEasterEggs.Find(key) is not { } egg)
            return Loc.Text("DebugNone");

        var theme = ChatVisuals.FindTheme(egg.BaseThemeKey);
        return $"{Loc.Text(theme.LocKey)} - {egg.DisplayName}";
    }
}
#endif
