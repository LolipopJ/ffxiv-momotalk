using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private readonly Stopwatch easterEggAnimTimer = new();
    private readonly Stopwatch lastOpenTimer = new();
    private ThemeEasterEggInfo? sessionEasterEgg;
    private int easterEggSpriteIndex;
    private int previousEasterEggSpriteIndex = -1;
    private int pendingEasterEggSpriteIndex = -1;
    private bool easterEggNeedsPreload;
    private float easterEggSpriteTransition = 1f;
    private HoveredEggMenuState hoveredEggMenu;
    private Vector2 lastSettingsCardPos;
    private Vector2 lastSettingsCardSize;
    private float lastSettingsUiScale = 1f;
    private float lastSettingsAlpha;
    private bool isHoveringEggMenu;

    private void ClearHoveredEggMenu()
    {
        hoveredEggMenu = default;
        isHoveringEggMenu = false;
    }

    private void RestorePermanentEasterEgg()
    {
        if (
            ThemeEasterEggs.Find(config.ActiveEasterEgg) is { } egg
            && egg.MatchesTheme(ChatVisuals.CurrentTheme.Id)
            && config.IsEasterEggUnlocked(egg.Key)
        )
        {
            ActivateEasterEgg(egg, recordSeen: false);
        }
        else
        {
            ActivateEasterEgg(null);
        }
    }

    private void ActivateEasterEgg(
        ThemeEasterEggInfo? egg,
        bool playReveal = false,
        string? previousTitle = null,
        bool recordSeen = true
    )
    {
        var prevTitle = previousTitle ?? sessionEasterEgg?.HeaderTitle ?? Loc.Text("AppName");
        sessionEasterEgg = egg;
        ResetAliceTalkState();
        ResetAemeathIdleState();
        ChatVisuals.SetPaletteOverride(
            egg is null
                ? null
                : egg.CustomPalette ?? (egg.MatchesTheme(ChatVisuals.CurrentTheme.Id) ? null : egg.EffectivePalette)
        );
        previousEasterEggSpriteIndex = -1;
        pendingEasterEggSpriteIndex = -1;
        easterEggSpriteTransition = 1f;
        if (egg is null)
        {
            ResetEasterEggInteractions();
            easterEggNeedsPreload = false;
            CancelEasterEggReveal();
            easterEggSpriteIndex = 0;
            easterEggAnimTimer.Reset();
            return;
        }

        easterEggNeedsPreload = true;
        var iconCount = GetActiveEasterEggIconCount(egg);
        easterEggSpriteIndex = iconCount > 1 && !egg.StartWithFirstIcon ? Random.Shared.Next(iconCount) : 0;
        easterEggAnimTimer.Restart();
        RefreshEasterEggGreetingOnActivate(egg, recordSeen);
        if (playReveal)
            StartEasterEggReveal(prevTitle);
        else
            CancelEasterEggReveal();
    }

    private void ResolveEasterEggOnOpen()
    {
        double? secondsSinceLastOpen = lastOpenTimer.IsRunning ? lastOpenTimer.Elapsed.TotalSeconds : null;
        lastOpenTimer.Restart();
#if DEBUG
        if (
            debugPromoController?.Settings is { } debugSettings
            && ThemeEasterEggs.Find(debugSettings.NextEasterEgg) is { } forcedEgg
        )
        {
            if (
                !forcedEgg.MatchesTheme(ChatVisuals.CurrentTheme.Id)
                && forcedEgg.BaseTheme is { } baseTheme
                && forcedEgg.BaseThemeKey is { } baseThemeKey
            )
            {
                config.Theme = baseThemeKey;
                ChatVisuals.SetTheme(baseTheme);
            }

            config.UnlockEasterEgg(forcedEgg.Key);
            debugSettings.NextEasterEgg = null;
            debugSettings.Save();
            ActivateEasterEgg(forcedEgg, playReveal: true, previousTitle: Loc.Text("AppName"));
            SyncThemeAnimations(triggerPop: false);
            SaveConfig();
            return;
        }
#endif
        var triggerChance = ThemeEasterEggs.GetTriggerChance(secondsSinceLastOpen);
        var rolled = ThemeEasterEggs.RollOnOpen(
            config.IsEasterEggUnlocked,
            Random.Shared.NextDouble(),
            Random.Shared.Next(),
            triggerChance
        );
        if (rolled is not null)
        {
            ActivateEasterEgg(rolled, playReveal: true, previousTitle: Loc.Text("AppName"));
            if (config.UnlockEasterEgg(rolled.Key))
                SaveConfig();
            return;
        }

        if (
            ThemeEasterEggs.Find(config.ActiveEasterEgg) is { } permanentEgg
            && permanentEgg.MatchesTheme(ChatVisuals.CurrentTheme.Id)
            && config.IsEasterEggUnlocked(permanentEgg.Key)
        )
        {
            ActivateEasterEgg(permanentEgg);
            return;
        }

        ActivateEasterEgg(null);
    }

    private void TriggerPhrenapatesEasterEgg()
    {
        if (ThemeEasterEggs.Find(ThemeEasterEggs.PhrenapatesKey) is not { } egg)
            return;

        config.UnlockEasterEgg(egg.Key);
        config.ActiveEasterEgg = egg.Key;
        ActivateEasterEgg(egg, playReveal: true);
        SyncThemeAnimations(triggerPop: true);
        SaveConfig();
    }

    private ThemeEasterEggInfo? GetActiveEasterEgg() => sessionEasterEgg;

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

    private List<ThemeEasterEggInfo> GetUnlockedStandaloneEasterEggs()
    {
        var result = new List<ThemeEasterEggInfo>();
        foreach (var egg in ThemeEasterEggs.GetStandalone())
        {
            if (config.IsEasterEggUnlocked(egg.Key))
                result.Add(egg);
        }

        return result;
    }

    private bool HasUnseenEasterEggs(MomoThemeId themeId)
    {
        foreach (var egg in ThemeEasterEggs.GetForTheme(themeId))
        {
            if (config.IsEasterEggUnseen(egg.Key))
                return true;
        }

        return false;
    }

    private bool HasUnseenStandaloneEasterEggs()
    {
        foreach (var egg in ThemeEasterEggs.GetStandalone())
        {
            if (config.IsEasterEggUnseen(egg.Key))
                return true;
        }

        return false;
    }

    private static void DrawEasterEggFrame(
        ImDrawListPtr draw,
        EasterEggRenderFrame frame,
        Vector2 boxMin,
        float boxSize,
        float scaleFactor,
        Vector2 offset,
        float alpha,
        bool flipHorizontal = false
    ) =>
        ThemeEasterEggEffects.DrawFrame(
            draw,
            frame,
            boxMin,
            boxSize,
            scaleFactor,
            offset,
            new Vector4(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f)),
            flipHorizontal
        );

    private int GetActiveEasterEggIconCount(ThemeEasterEggInfo egg) =>
        egg.Key == ThemeEasterEggs.AemeathKey
            ? AemeathIdleTheme.NonFlightRows.Count
            : GetActiveEasterEggIcons(egg).Count;

    private bool TryGetActiveEasterEggFrame(
        ThemeEasterEggInfo egg,
        int spriteIndex,
        double elapsed,
        out EasterEggRenderFrame frame
    )
    {
        if (egg.Key == ThemeEasterEggs.AemeathKey)
        {
            var idx = Math.Clamp(spriteIndex, 0, AemeathIdleTheme.NonFlightRows.Count - 1);
            return easterEggTextures.TryGetAemeathClipFrame(AemeathIdleTheme.NonFlightRows[idx], elapsed, out frame);
        }

        return easterEggTextures.TryGetFrame(GetActiveEasterEggIcons(egg), spriteIndex, elapsed, out frame);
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
        if (activeEgg is not null && easterEggNeedsPreload)
        {
            easterEggNeedsPreload = false;
            easterEggTextures.Preload(activeEgg);
        }
        var elapsed = easterEggAnimTimer.Elapsed.TotalSeconds;
        var activeIconCount = activeEgg is not null ? GetActiveEasterEggIconCount(activeEgg) : 0;
        var spriteSwitchedThisFrame = false;
        if (
            activeEgg is not null
            && !easterEggRevealActive
            && !IsAemeathOutOfHeader()
            && activeIconCount > 1
            && easterEggSpriteElapsed >= TagVisibleDuration
        )
        {
            if (pendingEasterEggSpriteIndex < 0)
            {
                pendingEasterEggSpriteIndex = ThemeEasterEggs.NextDifferentSpriteIndex(
                    activeIconCount,
                    easterEggSpriteIndex,
                    Random.Shared
                );
            }

            if (TryGetActiveEasterEggFrame(activeEgg, pendingEasterEggSpriteIndex, elapsed, out _))
            {
                var overshoot = MathF.Max(0f, easterEggSpriteElapsed - TagVisibleDuration);
                previousEasterEggSpriteIndex = easterEggSpriteIndex;
                easterEggSpriteIndex = pendingEasterEggSpriteIndex;
                pendingEasterEggSpriteIndex = -1;
                easterEggSpriteTransition = MathF.Min(1f, overshoot / SpriteTransitionDuration);
                easterEggSpriteElapsed = 0f;
                spriteSwitchedThisFrame = true;
                if (GetEasterEggRevealTagProgress() > 0.001f)
                    easterEggGreetingPendingSilentRefresh = true;
                else
                    RefreshEasterEggGreetingSilentlyOnSpriteRotate(activeEgg);
            }
        }

        if (easterEggGreetingPendingSilentRefresh && activeEgg is not null && GetEasterEggRevealTagProgress() <= 0.001f)
        {
            easterEggGreetingPendingSilentRefresh = false;
            RefreshEasterEggGreetingSilentlyOnSpriteRotate(activeEgg);
        }

        if (!spriteSwitchedThisFrame && easterEggSpriteTransition < 1f)
            easterEggSpriteTransition = MathF.Min(1f, easterEggSpriteTransition + dt / SpriteTransitionDuration);

        var showEggInHeader = activeEgg is not null && !IsEasterEggRevealBeforeLanding && !IsAemeathOutOfHeader();
        var logoSize = 28f * scale;
        var logoPos = new Vector2(winPos.X + 12f * scale, winPos.Y + (height - logoSize) * 0.5f);
        lastHeaderEggLogoSize = logoSize;
        lastHeaderEggLogoPos = logoPos;
        HandleEasterEggIconClick(activeEgg, logoPos, logoSize, scale, headerHovered);
        if (
            showEggInHeader
            && activeEgg is not null
            && TryGetActiveEasterEggFrame(activeEgg, easterEggSpriteIndex, elapsed, out var currentFrame)
        )
        {
            if (IsEasterEggTagRevealStarted)
                ThemeEasterEggEffects.Update(ref easterEggEffectState, dt);
            var effectTransform = ThemeEasterEggEffects.EvaluateIconTransform(
                in easterEggEffectState,
                activeEgg.Key,
                scale
            );
            var landingScale = GetEasterEggLandingPopScale();
            draw.PushClipRect(winPos, new Vector2(settingsX, winPos.Y + height), true);
            ThemeEasterEggEffects.DrawIconPreEffect(draw, in easterEggEffectState, logoPos, logoSize, scale);
            if (easterEggSpriteTransition < 0.999f && previousEasterEggSpriteIndex >= 0)
            {
                var eased = ThemeMascotRenderer.SmoothStep(easterEggSpriteTransition);
                if (TryGetActiveEasterEggFrame(activeEgg, previousEasterEggSpriteIndex, elapsed, out var prevFrame))
                {
                    DrawEasterEggFrame(
                        draw,
                        prevFrame,
                        logoPos,
                        logoSize,
                        effectTransform.ScaleMultiplier,
                        effectTransform.Offset,
                        1f,
                        effectTransform.FlipHorizontal
                    );
                }

                DrawEasterEggFrame(
                    draw,
                    currentFrame,
                    logoPos,
                    logoSize,
                    effectTransform.ScaleMultiplier,
                    effectTransform.Offset,
                    eased,
                    effectTransform.FlipHorizontal
                );
            }
            else
            {
                previousEasterEggSpriteIndex = -1;
                DrawEasterEggFrame(
                    draw,
                    currentFrame,
                    logoPos,
                    logoSize,
                    landingScale * effectTransform.ScaleMultiplier,
                    effectTransform.Offset,
                    1f,
                    effectTransform.FlipHorizontal
                );
            }

            ThemeEasterEggEffects.DrawPhrenapatesChromaOverlay(
                draw,
                in easterEggEffectState,
                currentFrame,
                logoPos,
                logoSize,
                landingScale,
                scale
            );
            ThemeEasterEggEffects.DrawIconPostEffect(draw, in easterEggEffectState, logoPos, logoSize, scale);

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
                var previewDraw = ImGui.GetWindowDrawList();
                var previewJitter = PrepareHeaderIconPreviewHorror(previewDraw, previewOrigin, previewSize, scale);
                DrawEasterEggFrame(previewDraw, currentFrame, previewOrigin, previewSize, 1f, previewJitter, 1f);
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
            var nextTitle = GetActiveEasterEggHeaderTitle(activeEgg);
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
            var title = activeEgg is not null ? GetActiveEasterEggHeaderTitle(activeEgg) : Loc.Text("AppName");
            var titleSize = ChatVisuals.CalcTextSize(title, titleFontSize);
            var titlePos = new Vector2(titleBaseX, winPos.Y + (height - titleSize.Y) * 0.5f);
            DrawHeaderTitleText(draw, titlePos, titleFontSize, title, 1f, scale);
            tagCursorX = titlePos.X + titleSize.X + 8f * scale;
        }

#if DEBUG
        if (
            !(debugPromoController?.IsShowcaseActive ?? false)
            && DrawHeaderTag(draw, "DEV", tagCursorX, winPos.Y, height, tagMaxX, scale, 1f, out _, out var devMax)
        )
            tagCursorX = devMax.X + 6f * scale;
#endif
        if (showEggInHeader && activeEgg is not null)
        {
            var tagT = GetEasterEggRevealTagProgress();
            if (tagT > 0.001f)
            {
                var showingSanTag = ShouldShowAliceSanTag();
                var eggTag = showingSanTag ? GetAliceSanTagText() : GetActiveEasterEggTagText(activeEgg);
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
                        out var eggMax,
                        customTagEggKey: showingSanTag ? null : activeEgg.Key,
                        isSanTag: showingSanTag
                    )
                    && !showingSanTag
                    && !easterEggRevealActive
                    && tagT >= 0.999f
                    && GetActiveEasterEggTooltipText(activeEgg) is { Length: > 0 } eggTooltip
                    && headerHovered
                    && !headerActive
                    && ImGui.IsMouseHoveringRect(eggMin, eggMax)
                )
                {
                    ChatVisuals.SetTooltip(eggTooltip);
                }
            }
        }
    }

    private bool DrawHeaderTag(
        ImDrawListPtr draw,
        string text,
        float x,
        float headerY,
        float headerHeight,
        float maxX,
        float scale,
        float alpha,
        out Vector2 rectMin,
        out Vector2 rectMax,
        string? customTagEggKey = null,
        bool isSanTag = false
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

        if (
            !(
                isSanTag
                && TryDrawInvertedHeaderTag(
                    draw,
                    rectMin,
                    rectMax,
                    rectMin + new Vector2(padX, padY),
                    fontSize,
                    display,
                    alpha,
                    scale
                )
            )
            && !ThemeEasterEggEffects.TryDrawCustomHeaderTag(
                draw,
                in easterEggEffectState,
                customTagEggKey,
                rectMin,
                rectMax,
                rectMin + new Vector2(padX, padY),
                fontSize,
                display,
                alpha,
                scale
            )
        )
        {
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
        }
        return true;
    }

    private void DrawFloatingThemeEasterEggMenu()
    {
        isHoveringEggMenu = false;
        if (!settingsOpen || settingsTab != SettingsTab.General || hoveredEggMenu.Kind == HoveredEggMenuKind.None)
            return;

        var isStandaloneMenu = hoveredEggMenu.Kind == HoveredEggMenuKind.Standalone;
        var unlocked = isStandaloneMenu
            ? GetUnlockedStandaloneEasterEggs()
            : GetUnlockedEasterEggs(hoveredEggMenu.ThemeId);
        if (unlocked.Count == 0)
        {
            ClearHoveredEggMenu();
            return;
        }

        var scale = lastSettingsUiScale;
        var alpha = lastSettingsAlpha;
        var cardPos = lastSettingsCardPos;
        var cardSize = lastSettingsCardSize;
        if (alpha <= 0.01f || cardSize.X <= 0f)
            return;

        MomoThemeInfo? baseTheme = isStandaloneMenu ? null : ChatVisuals.FindTheme(hoveredEggMenu.ThemeId.ToString());
        var headerLabel = isStandaloneMenu ? Loc.Text("EasterEggThemes") : Loc.Text(baseTheme!.LocKey);
        var fontSize = ImGui.GetFontSize() * 0.88f;
        var headerFontSize = ImGui.GetFontSize() * 0.78f;
        var padX = 10f * scale;
        var padY = 6f * scale;
        var rowH = 26f * scale;
        var headerH = headerFontSize + 6f * scale;

        var defaultLabel = Loc.Text("DefaultThemeVariant");
        var maxTextW = ChatVisuals.CalcTextSize(headerLabel, headerFontSize).X;
        if (!isStandaloneMenu)
            maxTextW = MathF.Max(maxTextW, ChatVisuals.CalcTextSize(defaultLabel, fontSize).X);
        foreach (var egg in unlocked)
            maxTextW = MathF.Max(maxTextW, ChatVisuals.CalcTextSize(egg.DisplayName, fontSize).X);

        var anyUnseen = unlocked.Any(egg => config.IsEasterEggUnseen(egg.Key));
        var rowCount = isStandaloneMenu ? unlocked.Count : 1 + unlocked.Count;
        var menuW = MathF.Max(144f * scale, maxTextW + padX * 2f + 18f * scale + (anyUnseen ? 14f * scale : 0f));
        var menuH = padY * 2f + headerH + rowH * rowCount;
        var btnMin = hoveredEggMenu.ButtonMin;
        var btnMax = hoveredEggMenu.ButtonMax;
        var anchorCenterX = (btnMin.X + btnMax.X) * 0.5f;
        var menuX = Math.Clamp(
            anchorCenterX - menuW * 0.5f,
            cardPos.X + 8f * scale,
            cardPos.X + cardSize.X - menuW - 8f * scale
        );
        var menuY = btnMax.Y + 4f * scale;
        if (menuY + menuH > cardPos.Y + cardSize.Y - 6f * scale)
            menuY = btnMin.Y - menuH - 4f * scale;

        var menuMin = new Vector2(menuX, menuY);
        var menuMax = menuMin + new Vector2(menuW, menuH);
        var mouse = ImGui.GetIO().MousePos;
        var inBtn =
            mouse.X >= btnMin.X - 3f * scale
            && mouse.X <= btnMax.X + 3f * scale
            && mouse.Y >= btnMin.Y - 3f * scale
            && mouse.Y <= btnMax.Y + 8f * scale;
        var inMenu =
            mouse.X >= menuMin.X - 3f * scale
            && mouse.X <= menuMax.X + 3f * scale
            && mouse.Y >= menuMin.Y - 8f * scale
            && mouse.Y <= menuMax.Y + 3f * scale;
        var bridgeMinY = MathF.Min(btnMax.Y, menuMax.Y) - 2f * scale;
        var bridgeMaxY = MathF.Max(btnMin.Y, menuMin.Y) + 2f * scale;
        var inBridge =
            mouse.X >= MathF.Min(btnMin.X, menuMin.X)
            && mouse.X <= MathF.Max(btnMax.X, menuMax.X)
            && mouse.Y >= bridgeMinY
            && mouse.Y <= bridgeMaxY;
        if (!inBtn && !inMenu && !inBridge)
        {
            ClearHoveredEggMenu();
            return;
        }

        isHoveringEggMenu = inMenu || inBridge;

        var shadowPad = 4f * scale;
        ImGui.SetNextWindowPos(menuMin - new Vector2(shadowPad, shadowPad), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(menuW + shadowPad * 2f, menuH + shadowPad * 2f), ImGuiCond.Always);
        using var winPad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        using var winBorder = ImRaii.PushStyle(ImGuiStyleVar.WindowBorderSize, 0f);
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
            ImGui.SetNextWindowFocus();
        var menuOpen = ImGui.Begin(
            "##momotalk-theme-egg-menu",
            ImGuiWindowFlags.NoTitleBar
                | ImGuiWindowFlags.NoResize
                | ImGuiWindowFlags.NoMove
                | ImGuiWindowFlags.NoScrollbar
                | ImGuiWindowFlags.NoScrollWithMouse
                | ImGuiWindowFlags.NoSavedSettings
                | ImGuiWindowFlags.NoBackground
                | ImGuiWindowFlags.NoFocusOnAppearing
        );
        try
        {
            if (!menuOpen)
                return;

            if (
                ImGui.IsWindowHovered(
                    ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem
                )
            )
                ChatVisuals.NoteClickEffectSurfaceHovered();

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
                headerLabel,
                scale
            );
            y += headerH;

            if (!isStandaloneMenu && baseTheme is not null)
            {
                var isBaseActive =
                    config.Theme == baseTheme.Key && config.ActiveEasterEgg is null && GetActiveEasterEgg() is null;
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
                        baseTheme.Palette.Accent,
                        scale,
                        alpha
                    )
                )
                {
                    config.Theme = baseTheme.Key;
                    config.ActiveEasterEgg = null;
                    ChatVisuals.SetTheme(baseTheme.Id);
                    ActivateEasterEgg(null);
                    SyncThemeAnimations(triggerPop: true);
                    SaveConfig();
                    ClearHoveredEggMenu();
                    return;
                }

                y += rowH;
            }

            var activeEggKey = GetActiveEasterEgg()?.Key;
            foreach (var egg in unlocked)
            {
                var isEggActive =
                    activeEggKey == egg.Key
                    && (
                        isStandaloneMenu
                        || (
                            egg.AppliesToTheme(ChatVisuals.CurrentTheme.Id)
                                ? baseTheme!.Id == ChatVisuals.CurrentTheme.Id
                                : egg.BaseTheme == baseTheme!.Id
                        )
                    );
                var rowAccent = isStandaloneMenu ? egg.EffectivePalette.Accent : baseTheme!.Palette.Accent;
                var showRedDot = config.IsEasterEggUnseen(egg.Key);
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
                        rowAccent,
                        scale,
                        alpha,
                        showRedDot
                    )
                )
                {
                    if (!isStandaloneMenu && baseTheme is not null)
                    {
                        config.Theme = baseTheme.Key;
                        ChatVisuals.SetTheme(baseTheme.Id);
                    }

                    config.ActiveEasterEgg = egg.Key;
                    config.MarkEasterEggSeen(egg.Key);
                    ActivateEasterEgg(egg, playReveal: true);
                    SyncThemeAnimations(triggerPop: true);
                    SaveConfig();
                    ClearHoveredEggMenu();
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
        float alpha,
        bool showRedDot = false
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

        if (showRedDot)
        {
            var redDotCenter = new Vector2(x + w - 9f * scale, y + h * 0.5f);
            draw.AddCircleFilled(
                redDotCenter,
                2.6f * scale,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.NotificationDot, alpha)),
                12
            );
        }

        return clicked;
    }

    private enum HoveredEggMenuKind
    {
        None,
        Theme,
        Standalone,
    }

    private readonly record struct HoveredEggMenuState(
        HoveredEggMenuKind Kind,
        MomoThemeId ThemeId,
        Vector2 ButtonMin,
        Vector2 ButtonMax
    )
    {
        public static HoveredEggMenuState ForTheme(MomoThemeId themeId, Vector2 min, Vector2 max) =>
            new(HoveredEggMenuKind.Theme, themeId, min, max);

        public static HoveredEggMenuState ForStandalone(Vector2 min, Vector2 max) =>
            new(HoveredEggMenuKind.Standalone, default, min, max);
    }
}
