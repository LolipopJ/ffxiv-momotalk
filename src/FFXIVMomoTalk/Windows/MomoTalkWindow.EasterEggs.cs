using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private readonly Stopwatch easterEggSpriteTimer = new();
    private readonly Stopwatch easterEggAnimTimer = new();
    private ThemeEasterEggInfo? sessionEasterEgg;
    private int easterEggSpriteIndex;
    private int previousEasterEggSpriteIndex = -1;
    private float easterEggSpriteTransition = 1f;
    private MomoThemeId? hoveredThemeEggMenu;
    private Vector2 hoveredThemeEggBtnMin;
    private Vector2 hoveredThemeEggBtnMax;
    private Vector2 lastSettingsCardPos;
    private Vector2 lastSettingsCardSize;
    private float lastSettingsUiScale = 1f;
    private float lastSettingsAlpha;
    private bool isHoveringEggMenu;

    private void RestorePermanentEasterEgg()
    {
        if (
            ThemeEasterEggs.Find(config.ActiveEasterEgg) is { } egg
            && egg.BaseTheme == ChatVisuals.CurrentTheme.Id
            && config.IsEasterEggUnlocked(egg.Key)
        )
        {
            ActivateEasterEgg(egg);
        }
        else
        {
            ActivateEasterEgg(null);
        }
    }

    private void ActivateEasterEgg(ThemeEasterEggInfo? egg, bool playReveal = false, string? previousTitle = null)
    {
        var prevTitle = previousTitle ?? sessionEasterEgg?.HeaderTitle ?? Loc.Text("AppName");
        sessionEasterEgg = egg;
        previousEasterEggSpriteIndex = -1;
        easterEggSpriteTransition = 1f;
        if (egg is null)
        {
            CancelEasterEggReveal();
            easterEggSpriteIndex = 0;
            easterEggSpriteTimer.Reset();
            easterEggAnimTimer.Reset();
            return;
        }

        easterEggSpriteIndex = egg.IconResourceNames.Count > 1 ? Random.Shared.Next(egg.IconResourceNames.Count) : 0;
        easterEggSpriteTimer.Restart();
        easterEggAnimTimer.Restart();
        if (playReveal)
            StartEasterEggReveal(prevTitle);
        else
            CancelEasterEggReveal();
    }

    private void ResolveEasterEggOnOpen()
    {
#if DEBUG
        if (ThemeEasterEggs.Find(config.DebugNextEasterEgg) is { } forcedEgg)
        {
            config.Theme = forcedEgg.BaseThemeKey;
            ChatVisuals.SetTheme(forcedEgg.BaseTheme);
            SyncThemeAnimations(triggerPop: false);
            config.UnlockEasterEgg(forcedEgg.Key);
            config.DebugNextEasterEgg = null;
            ActivateEasterEgg(forcedEgg, playReveal: true, previousTitle: Loc.Text("AppName"));
            saveConfig();
            return;
        }
#endif
        if (
            ThemeEasterEggs.Find(config.ActiveEasterEgg) is { } permanentEgg
            && permanentEgg.BaseTheme == ChatVisuals.CurrentTheme.Id
            && config.IsEasterEggUnlocked(permanentEgg.Key)
        )
        {
            ActivateEasterEgg(permanentEgg);
            return;
        }

        var candidates = ThemeEasterEggs.GetForTheme(ChatVisuals.CurrentTheme.Id);
        var rolled =
            candidates.Count > 0
                ? ThemeEasterEggs.RollForTheme(
                    ChatVisuals.CurrentTheme.Id,
                    Random.Shared.NextDouble(),
                    Random.Shared.Next(candidates.Count)
                )
                : null;
        ActivateEasterEgg(rolled, playReveal: rolled is not null, previousTitle: Loc.Text("AppName"));
        if (rolled is not null && config.UnlockEasterEgg(rolled.Key))
            saveConfig();
    }

    private ThemeEasterEggInfo? GetActiveEasterEgg()
    {
        if (sessionEasterEgg is { } egg && egg.BaseTheme == ChatVisuals.CurrentTheme.Id)
            return egg;

        return null;
    }

    private List<ThemeEasterEggInfo> GetUnlockedEasterEggs(MomoThemeId themeId)
    {
        var result = new List<ThemeEasterEggInfo>();
        foreach (var egg in ThemeEasterEggs.GetForTheme(themeId))
        {
            if (config.IsEasterEggUnlocked(egg.Key))
                result.Add(egg);
        }

        return result;
    }

    private static void DrawEasterEggFrame(
        ImDrawListPtr draw,
        EasterEggRenderFrame frame,
        Vector2 boxMin,
        float boxSize,
        float scaleFactor,
        Vector2 offset,
        float alpha
    )
    {
        if (alpha <= 0.001f)
            return;

        var center = boxMin + new Vector2(boxSize * 0.5f) + offset;
        var scaledBox = boxSize * scaleFactor;
        var scaledOrigin = center - new Vector2(scaledBox * 0.5f);
        var imgMin = scaledOrigin + frame.OffsetRatio * scaledBox;
        var imgMax = imgMin + frame.SizeRatio * scaledBox;
        var tint = ChatVisuals.Color(new Vector4(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f)));
        draw.AddImage(frame.Wrap.Handle, imgMin, imgMax, Vector2.Zero, Vector2.One, tint);
    }

    private void DrawHeaderIdentity(
        ImDrawListPtr draw,
        Vector2 winPos,
        float height,
        float settingsX,
        float scale,
        bool headerHovered,
        bool headerActive
    )
    {
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.05f);
        var activeEgg = GetActiveEasterEgg();
        if (
            activeEgg is not null
            && !easterEggRevealActive
            && activeEgg.IconResourceNames.Count > 1
            && easterEggSpriteTimer.Elapsed.TotalSeconds >= ThemeEasterEggs.SpriteSwitchIntervalSeconds
        )
        {
            previousEasterEggSpriteIndex = easterEggSpriteIndex;
            easterEggSpriteIndex = ThemeEasterEggs.NextDifferentSpriteIndex(
                activeEgg.IconResourceNames.Count,
                easterEggSpriteIndex,
                Random.Shared
            );
            easterEggSpriteTransition = 0f;
            easterEggSpriteTimer.Restart();
        }

        if (easterEggSpriteTransition < 1f)
            easterEggSpriteTransition = MathF.Min(1f, easterEggSpriteTransition + dt / 0.36f);

        var showEggInHeader = activeEgg is not null && !IsEasterEggRevealBeforeLanding;
        var eggLogoSize = 28f * scale;
        lastHeaderEggLogoSize = eggLogoSize;
        lastHeaderEggLogoPos = new Vector2(winPos.X + 12f * scale, winPos.Y + (height - eggLogoSize) * 0.5f);

        var logoSize = (showEggInHeader ? 28f : 26f) * scale;
        var logoPos = new Vector2(winPos.X + 12f * scale, winPos.Y + (height - logoSize) * 0.5f);
        var elapsed = easterEggAnimTimer.Elapsed.TotalSeconds;
        if (
            showEggInHeader
            && activeEgg is not null
            && easterEggTextures.TryGetFrame(activeEgg, easterEggSpriteIndex, elapsed, out var currentFrame)
        )
        {
            var landingScale = GetEasterEggLandingPopScale();
            draw.PushClipRect(winPos, new Vector2(settingsX, winPos.Y + height), true);
            if (easterEggSpriteTransition < 0.999f && previousEasterEggSpriteIndex >= 0)
            {
                var eased = ThemeMascotRenderer.SmoothStep(easterEggSpriteTransition);
                if (easterEggTextures.TryGetFrame(activeEgg, previousEasterEggSpriteIndex, elapsed, out var prevFrame))
                {
                    DrawEasterEggFrame(draw, prevFrame, logoPos, logoSize, 1f, Vector2.Zero, 1f);
                }

                DrawEasterEggFrame(draw, currentFrame, logoPos, logoSize, 1f, Vector2.Zero, eased);
            }
            else
            {
                previousEasterEggSpriteIndex = -1;
                DrawEasterEggFrame(draw, currentFrame, logoPos, logoSize, landingScale, Vector2.Zero, 1f);
            }

            draw.PopClipRect();

            if (
                !easterEggRevealActive
                && headerHovered
                && !headerActive
                && ImGui.IsMouseHoveringRect(logoPos, logoPos + new Vector2(logoSize))
            )
            {
                using var tipBg = ImRaii.PushColor(ImGuiCol.PopupBg, ChatVisuals.White);
                using var tipBorder = ImRaii.PushColor(ImGuiCol.Border, ChatVisuals.ModalDivider);
                using var tipPad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(8f * scale));
                using var tipRound = ImRaii.PushStyle(ImGuiStyleVar.WindowRounding, 8f * scale);
                using var tooltip = ImRaii.Tooltip();
                var previewSize = EasterEggPreviewSize * scale;
                var previewOrigin = ImGui.GetCursorScreenPos();
                ImGui.Dummy(new Vector2(previewSize));
                DrawEasterEggFrame(
                    ImGui.GetWindowDrawList(),
                    currentFrame,
                    previewOrigin,
                    previewSize,
                    1f,
                    Vector2.Zero,
                    1f
                );
            }
        }
        else if (logoTexture.GetWrapOrDefault() is { } logoWrap)
        {
            draw.AddImage(logoWrap.Handle, logoPos, logoPos + new Vector2(logoSize));
        }

        var titleFontSize = ImGui.GetFontSize() * 1.42f;
        var titleBaseX = logoPos.X + logoSize + 6f * scale;
        var tagMaxX = settingsX - 8f * scale;
        float tagCursorX;

        if (activeEgg is not null && easterEggRevealActive)
        {
            var prevTitle = string.IsNullOrEmpty(easterEggRevealPrevTitle)
                ? Loc.Text("AppName")
                : easterEggRevealPrevTitle;
            var nextTitle = activeEgg.HeaderTitle;
            var prevSize = ChatVisuals.CalcTextSize(prevTitle, titleFontSize);
            var nextSize = ChatVisuals.CalcTextSize(nextTitle, titleFontSize);
            var titleT = GetEasterEggRevealTitleProgress();

            draw.PushClipRect(winPos, new Vector2(settingsX, winPos.Y + height), true);
            if (titleT <= 0.001f)
            {
                var prevPos = new Vector2(titleBaseX, winPos.Y + (height - prevSize.Y) * 0.5f);
                ChatVisuals.AddBoldText(
                    draw,
                    prevPos,
                    titleFontSize,
                    ChatVisuals.Color(ChatVisuals.White),
                    prevTitle,
                    scale
                );
            }
            else
            {
                if (titleT < 0.45f)
                {
                    var outT = titleT / 0.45f;
                    var prevPos = new Vector2(titleBaseX, winPos.Y + (height - prevSize.Y) * 0.5f - 4f * scale * outT);
                    ChatVisuals.AddBoldText(
                        draw,
                        prevPos,
                        titleFontSize,
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, 1f - outT)),
                        prevTitle,
                        scale
                    );
                }

                var nextPos = new Vector2(
                    titleBaseX - 8f * scale * (1f - titleT),
                    winPos.Y + (height - nextSize.Y) * 0.5f + 3f * scale * (1f - titleT)
                );
                ChatVisuals.AddBoldText(
                    draw,
                    nextPos,
                    titleFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, titleT)),
                    nextTitle,
                    scale
                );
            }
            draw.PopClipRect();

            tagCursorX = titleBaseX + Lerp(prevSize.X, nextSize.X, titleT) + 8f * scale;
        }
        else
        {
            var title = activeEgg?.HeaderTitle ?? Loc.Text("AppName");
            var titleSize = ChatVisuals.CalcTextSize(title, titleFontSize);
            var titlePos = new Vector2(titleBaseX, winPos.Y + (height - titleSize.Y) * 0.5f);
            ChatVisuals.AddBoldText(draw, titlePos, titleFontSize, ChatVisuals.Color(ChatVisuals.White), title, scale);
            tagCursorX = titlePos.X + titleSize.X + 8f * scale;
        }

#if DEBUG
        if (DrawHeaderTag(draw, "DEV", tagCursorX, winPos.Y, height, tagMaxX, scale, 1f, out _, out var devMax))
            tagCursorX = devMax.X + 6f * scale;
#endif
        if (showEggInHeader && activeEgg is not null)
        {
            var tagT = GetEasterEggRevealTagProgress();
            if (tagT > 0.001f)
            {
                var eggTag = activeEgg.GetTagText();
                var tagX = tagCursorX - 10f * scale * (1f - tagT);
                if (
                    DrawHeaderTag(
                        draw,
                        eggTag,
                        tagX,
                        winPos.Y,
                        height,
                        tagMaxX,
                        scale,
                        tagT,
                        out var eggMin,
                        out var eggMax
                    )
                    && !easterEggRevealActive
                    && activeEgg.GetTooltipText() is { Length: > 0 } eggTooltip
                    && headerHovered
                    && !headerActive
                    && ImGui.IsMouseHoveringRect(eggMin, eggMax)
                )
                {
                    ImGui.SetTooltip(eggTooltip);
                }
            }
        }
    }

    private static bool DrawHeaderTag(
        ImDrawListPtr draw,
        string text,
        float x,
        float headerY,
        float headerHeight,
        float maxX,
        float scale,
        float alpha,
        out Vector2 rectMin,
        out Vector2 rectMax
    )
    {
        rectMin = Vector2.Zero;
        rectMax = Vector2.Zero;
        var available = maxX - x;
        if (string.IsNullOrEmpty(text) || available < 24f * scale)
            return false;

        var fontSize = ImGui.GetFontSize() * 0.78f;
        var padX = 6f * scale;
        var padY = 2.5f * scale;
        var display = ChatVisuals.TruncateSingleLine(text, fontSize, MathF.Max(12f * scale, available - padX * 2f));
        var textSize = ChatVisuals.CalcTextSize(display, fontSize);
        var pillW = textSize.X + padX * 2f;
        var pillH = textSize.Y + padY * 2f;
        rectMin = new Vector2(x, headerY + (headerHeight - pillH) * 0.5f);
        rectMax = rectMin + new Vector2(pillW, pillH);

        draw.AddRectFilled(
            rectMin,
            rectMax,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
            4.5f * scale
        );
        ChatVisuals.AddBoldText(
            draw,
            rectMin + new Vector2(padX, padY),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.HeaderPink, alpha)),
            display,
            scale
        );
        return true;
    }

    private void DrawFloatingThemeEasterEggMenu()
    {
        isHoveringEggMenu = false;
        if (!settingsOpen || settingsTab != SettingsTab.General || hoveredThemeEggMenu is not { } themeId)
            return;

        var unlocked = GetUnlockedEasterEggs(themeId);
        if (unlocked.Count == 0)
        {
            hoveredThemeEggMenu = null;
            return;
        }

        var scale = lastSettingsUiScale;
        var alpha = lastSettingsAlpha;
        var cardPos = lastSettingsCardPos;
        var cardSize = lastSettingsCardSize;
        if (alpha <= 0.01f || cardSize.X <= 0f)
            return;

        var theme = ChatVisuals.FindTheme(themeId.ToString());
        var fontSize = ImGui.GetFontSize() * 0.88f;
        var headerFontSize = ImGui.GetFontSize() * 0.78f;
        var padX = 10f * scale;
        var padY = 6f * scale;
        var rowH = 26f * scale;
        var headerH = headerFontSize + 6f * scale;

        var defaultLabel = Loc.Text("DefaultThemeVariant");
        var maxTextW = MathF.Max(
            ChatVisuals.CalcTextSize(Loc.Text(theme.LocKey), headerFontSize).X,
            ChatVisuals.CalcTextSize(defaultLabel, fontSize).X
        );
        foreach (var egg in unlocked)
            maxTextW = MathF.Max(maxTextW, ChatVisuals.CalcTextSize(egg.DisplayName, fontSize).X);

        var menuW = MathF.Max(144f * scale, maxTextW + padX * 2f + 18f * scale);
        var menuH = padY * 2f + headerH + rowH * (1 + unlocked.Count);
        var anchorCenterX = (hoveredThemeEggBtnMin.X + hoveredThemeEggBtnMax.X) * 0.5f;
        var menuX = Math.Clamp(
            anchorCenterX - menuW * 0.5f,
            cardPos.X + 8f * scale,
            cardPos.X + cardSize.X - menuW - 8f * scale
        );
        var menuY = hoveredThemeEggBtnMax.Y + 4f * scale;
        if (menuY + menuH > cardPos.Y + cardSize.Y - 6f * scale)
            menuY = hoveredThemeEggBtnMin.Y - menuH - 4f * scale;

        var menuMin = new Vector2(menuX, menuY);
        var menuMax = menuMin + new Vector2(menuW, menuH);
        var mouse = ImGui.GetIO().MousePos;
        var inBtn =
            mouse.X >= hoveredThemeEggBtnMin.X - 3f * scale
            && mouse.X <= hoveredThemeEggBtnMax.X + 3f * scale
            && mouse.Y >= hoveredThemeEggBtnMin.Y - 3f * scale
            && mouse.Y <= hoveredThemeEggBtnMax.Y + 8f * scale;
        var inMenu =
            mouse.X >= menuMin.X - 3f * scale
            && mouse.X <= menuMax.X + 3f * scale
            && mouse.Y >= menuMin.Y - 8f * scale
            && mouse.Y <= menuMax.Y + 3f * scale;
        var bridgeMinY = MathF.Min(hoveredThemeEggBtnMax.Y, menuMax.Y) - 2f * scale;
        var bridgeMaxY = MathF.Max(hoveredThemeEggBtnMin.Y, menuMin.Y) + 2f * scale;
        var inBridge =
            mouse.X >= MathF.Min(hoveredThemeEggBtnMin.X, menuMin.X)
            && mouse.X <= MathF.Max(hoveredThemeEggBtnMax.X, menuMax.X)
            && mouse.Y >= bridgeMinY
            && mouse.Y <= bridgeMaxY;
        if (!inBtn && !inMenu && !inBridge)
        {
            hoveredThemeEggMenu = null;
            return;
        }

        isHoveringEggMenu = inMenu || inBridge;

        var shadowPad = 4f * scale;
        ImGui.SetNextWindowPos(menuMin - new Vector2(shadowPad, shadowPad), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(menuW + shadowPad * 2f, menuH + shadowPad * 2f), ImGuiCond.Always);
        using var winPad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        using var winBorder = ImRaii.PushStyle(ImGuiStyleVar.WindowBorderSize, 0f);
        var menuOpen = ImGui.Begin(
            "##momotalk-theme-egg-menu",
            ImGuiWindowFlags.NoTitleBar
                | ImGuiWindowFlags.NoResize
                | ImGuiWindowFlags.NoMove
                | ImGuiWindowFlags.NoScrollbar
                | ImGuiWindowFlags.NoScrollWithMouse
                | ImGuiWindowFlags.NoSavedSettings
                | ImGuiWindowFlags.NoBackground
        );
        try
        {
            if (!menuOpen)
                return;

            var menuDraw = ImGui.GetWindowDrawList();
            var rounding = 8f * scale;
            menuDraw.AddRectFilled(
                menuMin + new Vector2(0f, 2f * scale),
                menuMax + new Vector2(0f, 2f * scale),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Shadow, alpha)),
                rounding
            );
            menuDraw.AddRectFilled(
                menuMin,
                menuMax,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
                rounding
            );
            menuDraw.AddRect(
                menuMin,
                menuMax,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ModalDivider, alpha)),
                rounding,
                ImDrawFlags.None,
                MathF.Max(1f, scale)
            );

            var y = menuMin.Y + padY;
            ChatVisuals.AddBoldText(
                menuDraw,
                new Vector2(menuMin.X + padX, y + 1f * scale),
                headerFontSize,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, alpha)),
                Loc.Text(theme.LocKey),
                scale
            );
            y += headerH;

            var isBaseActive = config.Theme == theme.Key && config.ActiveEasterEgg is null;
            if (
                DrawEggMenuRow(
                    menuDraw,
                    "##egg-menu-default",
                    defaultLabel,
                    menuMin.X + 4f * scale,
                    y,
                    menuW - 8f * scale,
                    rowH,
                    fontSize,
                    isBaseActive,
                    theme.Palette.Accent,
                    scale,
                    alpha
                )
            )
            {
                config.Theme = theme.Key;
                config.ActiveEasterEgg = null;
                ChatVisuals.SetTheme(theme.Id);
                ActivateEasterEgg(null);
                SyncThemeAnimations(triggerPop: true);
                saveConfig();
                hoveredThemeEggMenu = null;
                return;
            }

            y += rowH;
            foreach (var egg in unlocked)
            {
                var isEggActive = config.Theme == theme.Key && config.ActiveEasterEgg == egg.Key;
                if (
                    DrawEggMenuRow(
                        menuDraw,
                        $"##egg-menu-{egg.Key}",
                        egg.DisplayName,
                        menuMin.X + 4f * scale,
                        y,
                        menuW - 8f * scale,
                        rowH,
                        fontSize,
                        isEggActive,
                        theme.Palette.Accent,
                        scale,
                        alpha
                    )
                )
                {
                    config.Theme = egg.BaseThemeKey;
                    config.ActiveEasterEgg = egg.Key;
                    ChatVisuals.SetTheme(egg.BaseTheme);
                    ActivateEasterEgg(egg, playReveal: true);
                    SyncThemeAnimations(triggerPop: true);
                    saveConfig();
                    hoveredThemeEggMenu = null;
                    return;
                }

                y += rowH;
            }
        }
        finally
        {
            ImGui.End();
        }
    }

    private static bool DrawEggMenuRow(
        ImDrawListPtr draw,
        string id,
        string label,
        float x,
        float y,
        float w,
        float h,
        float fontSize,
        bool active,
        Vector4 accent,
        float scale,
        float alpha
    )
    {
        var min = new Vector2(x, y);
        var max = new Vector2(x + w, y + h);
        ImGui.SetCursorScreenPos(min);
        var clicked = ImGui.InvisibleButton(id, new Vector2(w, h));
        var hovered = ImGui.IsItemHovered();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        if (hovered || active)
        {
            var fill = hovered ? ChatVisuals.ListHover : ChatVisuals.WithAlpha(accent, 0.14f);
            draw.AddRectFilled(min, max, ChatVisuals.Color(ChatVisuals.ScaleAlpha(fill, alpha)), 5f * scale);
        }

        var dotR = 3f * scale;
        var dotCenter = new Vector2(x + 9f * scale, y + h * 0.5f);
        if (active)
            draw.AddCircleFilled(dotCenter, dotR, ChatVisuals.Color(ChatVisuals.ScaleAlpha(accent, alpha)), 12);

        var textCol = active ? accent : ChatVisuals.Ink;
        var textPos = new Vector2(x + 17f * scale, y + (h - fontSize) * 0.5f);
        if (active)
            ChatVisuals.AddBoldText(
                draw,
                textPos,
                fontSize,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(textCol, alpha)),
                label,
                scale
            );
        else
            ChatVisuals.AddText(
                draw,
                textPos,
                fontSize,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(textCol, alpha)),
                label
            );

        return clicked;
    }
}
