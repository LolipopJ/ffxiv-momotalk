using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private AdvancedSettingsMetrics MeasureAdvancedSettings(
        float innerWidth,
        float labelFontSize,
        float sectionFontSize,
        float labelHeight,
        float inputHeight,
        float fieldGap,
        float uiScale
    )
    {
        var sectionTitle = Loc.Text("SettingsSectionMessageFilter");
        var hintText = Loc.Text("MessageFilterHint");
        var hintFontSize = labelFontSize * 0.92f;
        var hintHeight = ChatVisuals.MeasureOptionNoteHeight(hintText, innerWidth, hintFontSize, uiScale);

        var senderError = config.SenderFilterRegexError is { } senderErr ? Loc.Format("InvalidRegex", senderErr) : null;
        var senderBanner = senderError is not null
            ? ChatVisuals.MeasureSystemBanner(senderError, innerWidth, uiScale)
            : (ChatVisuals.BannerLayout?)null;

        var messageError = config.MessageFilterRegexError is { } messageErr
            ? Loc.Format("InvalidRegex", messageErr)
            : null;
        var messageBanner = messageError is not null
            ? ChatVisuals.MeasureSystemBanner(messageError, innerWidth, uiScale)
            : (ChatVisuals.BannerLayout?)null;

        var bannerGap = 6f * uiScale;
        var contentHeight =
            hintHeight
            + fieldGap
            + labelHeight
            + inputHeight
            + (senderBanner is { } sb ? bannerGap + sb.Height : 0f)
            + fieldGap
            + labelHeight
            + inputHeight
            + (messageBanner is { } mb ? bannerGap + mb.Height : 0f);
        var cardHeight = MeasureSettingsSectionCardHeight(sectionTitle, contentHeight, sectionFontSize, uiScale);

        return new AdvancedSettingsMetrics(
            innerWidth,
            labelFontSize,
            sectionFontSize,
            labelHeight,
            inputHeight,
            fieldGap,
            uiScale,
            sectionTitle,
            hintText,
            hintFontSize,
            hintHeight,
            senderError,
            senderBanner,
            messageError,
            messageBanner,
            cardHeight
        );
    }

    private float DrawAdvancedSettings(
        ImDrawListPtr draw,
        float cardLeftX,
        float cardWidth,
        float cursorY,
        in AdvancedSettingsMetrics metrics,
        float alpha,
        bool interactive
    )
    {
        var cardTop = cursorY;
        var contentPos = DrawSettingsSectionCard(
            draw,
            new Vector2(cardLeftX, cardTop),
            cardWidth,
            metrics.BodyHeight,
            metrics.SectionTitle,
            metrics.SectionFontSize,
            metrics.UiScale,
            alpha
        );
        var leftX = contentPos.X;
        cursorY = contentPos.Y;

        var ink = ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha));
        var bannerGap = 6f * metrics.UiScale;

        cursorY += ChatVisuals.DrawOptionNote(
            draw,
            new Vector2(leftX, cursorY),
            metrics.InnerWidth,
            metrics.HintText,
            metrics.HintFontSize,
            metrics.UiScale,
            alpha
        );
        cursorY += metrics.FieldGap;

        ChatVisuals.AddText(
            draw,
            new Vector2(leftX, cursorY),
            metrics.LabelFontSize,
            ink,
            Loc.Text("SenderFilterRegex")
        );
        cursorY += metrics.LabelHeight;

        var senderPattern = config.SenderFilterRegex;
        if (
            DrawSettingTextField(
                draw,
                "##adv-sender-filter",
                "^\\[CT\\]",
                new Vector2(leftX, cursorY),
                metrics.InnerWidth,
                metrics.InputHeight,
                ref senderPattern,
                512,
                ImGuiInputTextFlags.None,
                metrics.UiScale,
                alpha,
                interactive,
                out var senderDeactivated
            )
        )
        {
            config.SenderFilterRegex = senderPattern;
            SaveConfigDebounced();
        }

        if (senderDeactivated)
            FlushConfig();

        cursorY += metrics.InputHeight;
        if (metrics.SenderBanner is { } senderBanner && !string.IsNullOrEmpty(metrics.SenderError))
        {
            cursorY += bannerGap;
            ChatVisuals.DrawSystemBanner(
                draw,
                new Vector2(leftX, cursorY),
                metrics.InnerWidth,
                metrics.SenderError,
                isAlert: true,
                metrics.UiScale,
                senderBanner,
                alpha
            );
            cursorY += senderBanner.Height;
        }

        cursorY += metrics.FieldGap;
        ChatVisuals.AddText(
            draw,
            new Vector2(leftX, cursorY),
            metrics.LabelFontSize,
            ink,
            Loc.Text("MessageFilterRegex")
        );
        cursorY += metrics.LabelHeight;

        var messagePattern = config.MessageFilterRegex;
        if (
            DrawSettingTextField(
                draw,
                "##adv-message-filter",
                "^\\[CT\\]|spam",
                new Vector2(leftX, cursorY),
                metrics.InnerWidth,
                metrics.InputHeight,
                ref messagePattern,
                512,
                ImGuiInputTextFlags.None,
                metrics.UiScale,
                alpha,
                interactive,
                out var messageDeactivated
            )
        )
        {
            config.MessageFilterRegex = messagePattern;
            SaveConfigDebounced();
        }

        if (messageDeactivated)
            FlushConfig();

        cursorY += metrics.InputHeight;
        if (metrics.MessageBanner is { } messageBanner && !string.IsNullOrEmpty(metrics.MessageError))
        {
            cursorY += bannerGap;
            ChatVisuals.DrawSystemBanner(
                draw,
                new Vector2(leftX, cursorY),
                metrics.InnerWidth,
                metrics.MessageError,
                isAlert: true,
                metrics.UiScale,
                messageBanner,
                alpha
            );
        }

        return cardTop + metrics.BodyHeight;
    }

    private readonly record struct AdvancedSettingsMetrics(
        float InnerWidth,
        float LabelFontSize,
        float SectionFontSize,
        float LabelHeight,
        float InputHeight,
        float FieldGap,
        float UiScale,
        string SectionTitle,
        string HintText,
        float HintFontSize,
        float HintHeight,
        string? SenderError,
        ChatVisuals.BannerLayout? SenderBanner,
        string? MessageError,
        ChatVisuals.BannerLayout? MessageBanner,
        float BodyHeight
    );
}
