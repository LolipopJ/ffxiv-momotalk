using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Utility;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const string DefaultAboutDeveloper = "LolipopJ";
    private const string DefaultAboutRepoUrl = "https://github.com/LolipopJ/ffxiv-momotalk";
    private const int PhrenapatesTriggerClicks = 5;
    private const double PhrenapatesClickWindowSeconds = 2.0;

    private readonly Stopwatch aboutLogoClickTimer = new();
    private int aboutLogoClickCount;

    private void ResetAboutLogoClicks()
    {
        aboutLogoClickCount = 0;
        aboutLogoClickTimer.Reset();
    }

    private readonly record struct AboutSettingsMetrics(
        float InnerWidth,
        float UiScale,
        float FontScale,
        float HeaderHeight,
        float SectionGap,
        float IntroFontSize,
        float IntroPadX,
        float IntroPadY,
        float IntroWrapWidth,
        float IntroCardHeight,
        float RowHeight,
        string IntroText,
        string Developer,
        string DeveloperUrl,
        string Version,
        string ChangelogUrl,
        string RepoUrl,
        float BodyHeight
    );

    private static string GetAboutDeveloper()
    {
        var author = Plugin.PluginInterface?.Manifest.Author;
        return string.IsNullOrWhiteSpace(author) ? DefaultAboutDeveloper : author.Trim();
    }

    private static string GetAboutVersion()
    {
        var version = Plugin.PluginInterface?.Manifest.AssemblyVersion ?? typeof(Plugin).Assembly.GetName().Version;
        return version is not null ? $"v{version}" : "v0.0.0.0";
    }

    private static string GetAboutRepoUrl()
    {
        var url = Plugin.PluginInterface?.Manifest.RepoUrl;
        return string.IsNullOrWhiteSpace(url) ? DefaultAboutRepoUrl : url.Trim();
    }

    private static string GetAboutDeveloperUrl(string developer) => $"https://github.com/{developer}";

    private static string GetAboutChangelogUrl(string repoUrl)
    {
        var isChinese = Loc.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        var file = isChinese ? "CHANGELOG.zh.md" : "CHANGELOG.md";
        return $"{repoUrl.TrimEnd('/')}/blob/main/{file}";
    }

    private static AboutSettingsMetrics MeasureAboutSettings(float innerWidth, float fontScale, float uiScale)
    {
        var headerHeight = 44f * uiScale;
        var sectionGap = 14f * uiScale;
        var introFontSize = ImGui.GetFontSize() * 0.92f * fontScale;
        var introPadX = 12f * uiScale;
        var introPadY = 11f * uiScale;
        var introWrapWidth = MathF.Max(80f * uiScale, innerWidth - introPadX * 2f);
        var introText = Loc.Text("AboutIntro");
        var introTextHeight = ChatVisuals.CalcTextSize(introText, introFontSize, introWrapWidth).Y;
        var introCardHeight = introTextHeight + introPadY * 2f;
        var rowHeight = 32f * uiScale;
        var contentHeight = headerHeight + sectionGap + introCardHeight + sectionGap + rowHeight * 2f;
        var bodyHeight = MeasureSettingsSectionCardHeight(null, contentHeight, introFontSize, uiScale);
        var developer = GetAboutDeveloper();
        var repoUrl = GetAboutRepoUrl();

        return new AboutSettingsMetrics(
            innerWidth,
            uiScale,
            fontScale,
            headerHeight,
            sectionGap,
            introFontSize,
            introPadX,
            introPadY,
            introWrapWidth,
            introCardHeight,
            rowHeight,
            introText,
            developer,
            GetAboutDeveloperUrl(developer),
            GetAboutVersion(),
            GetAboutChangelogUrl(repoUrl),
            repoUrl,
            bodyHeight
        );
    }

    private float DrawAboutSettings(
        ImDrawListPtr draw,
        float cardLeftX,
        float cardWidth,
        float cursorY,
        in AboutSettingsMetrics m,
        float alpha,
        bool interactive
    )
    {
        var cardTop = cursorY;
        var contentPos = DrawSettingsSectionCard(
            draw,
            new Vector2(cardLeftX, cardTop),
            cardWidth,
            m.BodyHeight,
            null,
            m.IntroFontSize,
            m.UiScale,
            alpha
        );
        var leftX = contentPos.X;
        cursorY = contentPos.Y;

        var ink = ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha));
        var dividerCol = ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ModalDivider, alpha));

        // Header: logo badge + project title + GitHub icon button
        var badgeSize = 40f * m.UiScale;
        var badgePos = new Vector2(leftX, cursorY + (m.HeaderHeight - badgeSize) * 0.5f);
        draw.AddRectFilled(
            badgePos,
            badgePos + new Vector2(badgeSize),
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.HeaderPink, alpha)),
            10f * m.UiScale
        );
        if (logoTexture.GetWrapOrDefault() is { } logoWrap)
        {
            var logoPad = 6f * m.UiScale;
            draw.AddImage(
                logoWrap.Handle,
                badgePos + new Vector2(logoPad),
                badgePos + new Vector2(badgeSize - logoPad),
                Vector2.Zero,
                Vector2.One,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha))
            );
        }

        if (interactive)
        {
            ImGui.SetCursorScreenPos(badgePos);
            if (ImGui.InvisibleButton("##about-logo-secret", new Vector2(badgeSize)))
            {
                if (aboutLogoClickCount > 0 && aboutLogoClickTimer.Elapsed.TotalSeconds > PhrenapatesClickWindowSeconds)
                    aboutLogoClickCount = 0;

                aboutLogoClickCount++;
                aboutLogoClickTimer.Restart();
                if (aboutLogoClickCount >= PhrenapatesTriggerClicks)
                {
                    ResetAboutLogoClicks();
                    TriggerPhrenapatesEasterEgg();
                }
            }
            else if (!ImGui.IsItemHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                ResetAboutLogoClicks();
            }
        }

        var githubBtnSize = 36f * m.UiScale;
        var githubBtnPos = new Vector2(
            leftX + m.InnerWidth - githubBtnSize,
            cursorY + (m.HeaderHeight - githubBtnSize) * 0.5f
        );
        var githubHovered = false;
        var githubActive = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(githubBtnPos);
            if (ImGui.InvisibleButton("##about-github", new Vector2(githubBtnSize)))
                Util.OpenLink(m.RepoUrl);

            githubHovered = ImGui.IsItemHovered();
            githubActive = ImGui.IsItemActive();
            if (githubHovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                ChatVisuals.SetTooltip($"{Loc.Text("AboutOpenGitHub")}\n{m.RepoUrl}");
            }
        }

        var githubBgVec =
            githubActive ? ChatVisuals.ModalButtonActive
            : githubHovered ? ChatVisuals.ModalButtonHover
            : ChatVisuals.ModalButtonBg;
        var githubBorderVec =
            githubHovered || githubActive ? ChatVisuals.ModalButtonHoverBorder : ChatVisuals.ModalButtonBorder;
        var githubBg = ChatVisuals.Color(ChatVisuals.ScaleAlpha(githubBgVec, alpha));
        var githubVtxStart = draw.VtxBuffer.Size;
        draw.AddRectFilled(githubBtnPos, githubBtnPos + new Vector2(githubBtnSize), githubBg, 8f * m.UiScale);
        draw.AddRect(
            githubBtnPos,
            githubBtnPos + new Vector2(githubBtnSize),
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(githubBorderVec, alpha)),
            8f * m.UiScale,
            ImDrawFlags.None,
            MathF.Max(1f, m.UiScale)
        );
        ChatVisuals.DrawGitHubIcon(
            draw,
            githubBtnPos + new Vector2(githubBtnSize * 0.5f),
            22f * m.UiScale,
            ink,
            githubBg
        );
        ChatVisuals.ApplyPressScale(
            draw,
            githubVtxStart,
            githubBtnPos + new Vector2(githubBtnSize * 0.5f),
            ChatVisuals.UpdatePressScale("##about-github", interactive, githubActive)
        );

        var titleX = badgePos.X + badgeSize + 12f * m.UiScale;
        var titleMaxW = MathF.Max(40f * m.UiScale, githubBtnPos.X - titleX - 10f * m.UiScale);
        var titleFontSize = ImGui.GetFontSize() * 1.16f * m.FontScale;
        var titleText = ChatVisuals.TruncateSingleLine("FFXIV MomoTalk", titleFontSize, titleMaxW);
        var titleSize = ChatVisuals.CalcTextSize(titleText, titleFontSize);
        var titlePos = new Vector2(titleX, cursorY + (m.HeaderHeight - titleSize.Y) * 0.5f);
        ChatVisuals.AddBoldText(draw, titlePos, titleFontSize, ink, titleText, m.UiScale);

        cursorY += m.HeaderHeight + m.SectionGap;

        // Project introduction card
        var cardPos = new Vector2(leftX, cursorY);
        var cardEnd = new Vector2(leftX + m.InnerWidth, cursorY + m.IntroCardHeight);
        draw.AddRectFilled(
            cardPos,
            cardEnd,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ListBg, alpha)),
            8f * m.UiScale
        );
        draw.AddRect(cardPos, cardEnd, dividerCol, 8f * m.UiScale, ImDrawFlags.None, MathF.Max(1f, m.UiScale));
        ChatVisuals.AddText(
            draw,
            new Vector2(leftX + m.IntroPadX, cursorY + m.IntroPadY),
            m.IntroFontSize,
            ink,
            m.IntroText,
            m.IntroWrapWidth
        );

        cursorY += m.IntroCardHeight + m.SectionGap;

        // Metadata rows: Developer & Version (both clickable with dotted underline)
        DrawAboutLinkRow(
            draw,
            "##about-developer",
            new Vector2(leftX, cursorY),
            m.InnerWidth,
            m.RowHeight,
            Loc.Text("AboutDeveloper"),
            m.Developer,
            m.DeveloperUrl,
            Loc.Text("AboutOpenDeveloper"),
            m.FontScale,
            m.UiScale,
            alpha,
            interactive
        );
        cursorY += m.RowHeight;

        draw.AddLine(
            new Vector2(leftX, MathF.Round(cursorY)),
            new Vector2(leftX + m.InnerWidth, MathF.Round(cursorY)),
            dividerCol,
            MathF.Max(1f, m.UiScale)
        );

        DrawAboutLinkRow(
            draw,
            "##about-version",
            new Vector2(leftX, cursorY),
            m.InnerWidth,
            m.RowHeight,
            Loc.Text("AboutVersion"),
            m.Version,
            m.ChangelogUrl,
            Loc.Text("AboutOpenChangelog"),
            m.FontScale,
            m.UiScale,
            alpha,
            interactive
        );
        return cardTop + m.BodyHeight;
    }

    private static void DrawAboutLinkRow(
        ImDrawListPtr draw,
        string id,
        Vector2 pos,
        float width,
        float height,
        string label,
        string value,
        string url,
        string tooltip,
        float fontScale,
        float uiScale,
        float alpha,
        bool interactive
    )
    {
        var fontSize = ImGui.GetFontSize() * 0.96f * fontScale;
        var valueSize = ChatVisuals.CalcTextSize(value, fontSize);
        var maxLabelW = MathF.Max(40f * uiScale, width - valueSize.X - 12f * uiScale);
        var visibleLabel = ChatVisuals.TruncateSingleLine(label, fontSize, maxLabelW);
        var labelSize = ChatVisuals.CalcTextSize(visibleLabel, fontSize);

        var inkCol = ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha));
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(pos.X, pos.Y + (height - labelSize.Y) * 0.5f),
            fontSize,
            inkCol,
            visibleLabel,
            uiScale
        );

        var valuePos = new Vector2(pos.X + width - valueSize.X, pos.Y + (height - valueSize.Y) * 0.5f);
        var hovered = false;
        var active = false;
        if (interactive)
        {
            var padX = 4f * uiScale;
            var padY = 3f * uiScale;
            var hitMin = new Vector2(valuePos.X - padX, valuePos.Y - padY);
            var hitSize = new Vector2(valueSize.X + padX * 2f, valueSize.Y + padY * 2f + 2f * uiScale);
            ImGui.SetCursorScreenPos(hitMin);
            if (ImGui.InvisibleButton(id, hitSize))
                Util.OpenLink(url);

            hovered = ImGui.IsItemHovered();
            active = ImGui.IsItemActive();
            if (hovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                ChatVisuals.SetTooltip($"{tooltip}\n{url}");
            }
        }

        var valueColorVec =
            active ? ChatVisuals.HeaderPinkActive
            : hovered ? ChatVisuals.HeaderPink
            : ChatVisuals.Muted;
        var valueCol = ChatVisuals.Color(ChatVisuals.ScaleAlpha(valueColorVec, alpha));
        var underlineCol = ChatVisuals.Color(
            ChatVisuals.ScaleAlpha(valueColorVec, hovered || active ? alpha : alpha * 0.78f)
        );

        ChatVisuals.AddText(draw, valuePos, fontSize, valueCol, value);
        DrawDottedUnderline(
            draw,
            valuePos.X,
            valuePos.X + valueSize.X,
            valuePos.Y + valueSize.Y + 1.5f * uiScale,
            underlineCol,
            uiScale
        );
    }

    private static void DrawDottedUnderline(
        ImDrawListPtr draw,
        float startX,
        float endX,
        float y,
        uint col,
        float uiScale
    )
    {
        var lineY = MathF.Round(y);
        var dotSize = MathF.Max(1.2f, 1.35f * uiScale);
        var step = MathF.Max(3f, 3.6f * uiScale);
        for (var x = startX; x + dotSize * 0.5f <= endX; x += step)
        {
            draw.AddRectFilled(new Vector2(x, lineY), new Vector2(MathF.Min(x + dotSize, endX), lineY + dotSize), col);
        }
    }
}
