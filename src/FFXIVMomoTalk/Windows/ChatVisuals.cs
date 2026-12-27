using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public const long TimeDividerGapMs = 5L * 60 * 1000;

    // Default MomoTalk palette extracted from u1805/momotalk
    public static Vector4 HeaderPink => ActivePalette.Accent;
    public static Vector4 HeaderPinkHover => ActivePalette.AccentHover;
    public static Vector4 HeaderPinkActive => ActivePalette.AccentActive;
    public static Vector4 CoverPink => ActivePalette.Accent;
    public static readonly Vector4 BaYellow = Hex(0xFFEE00, 0.937f);
    public static readonly Vector4 ModalBackdrop = Hex(0x000000, 0.50f);
    public static readonly Vector4 ModalHeaderBg = Hex(0xEEF3F4);
    public static readonly Vector4 ModalInsetBg = Hex(0xEFF3F5);
    public static readonly Vector4 ModalDivider = Hex(0xE7EBEC);
    public static readonly Vector4 ModalButtonBg = Hex(0xEAF4FF);
    public static readonly Vector4 ModalButtonHover = Hex(0xD8EEFD);
    public static readonly Vector4 ModalButtonActive = Hex(0xC4E4FA);
    public static readonly Vector4 ModalButtonBorder = Hex(0xB9D4E6);
    public static readonly Vector4 ModalButtonHoverBorder = Hex(0x8FB8D6);
    public static readonly Vector4 MenuHoverBg = Hex(0xE3F3FC);
    public static readonly Vector4 OptionNoteBg = Hex(0xE8F6FE);
    public static readonly Vector4 OptionNoteBorder = Hex(0xB9DCEE);
    public static readonly Vector4 SwitchOffBg = Hex(0xE7EBEC);
    public static Vector4 RailBg => ActivePalette.RailBg;
    public static Vector4 RailActive => ActivePalette.RailActive;
    public static readonly Vector4 ListBg = Hex(0xF3F7F8);
    public static readonly Vector4 ListHover = Hex(0xE1E7EC);
    public static readonly Vector4 Divider = Hex(0xE1E7EC);
    public static readonly Vector4 InputBorder = Hex(0xDCE5EC);
    public static Vector4 InputFocus => ActivePalette.InputFocus;
    public static readonly Vector4 White = Hex(0xFFFFFF);
    public static readonly Vector4 Navy = Hex(0x2D4C72);
    public static readonly Vector4 Ink = Hex(0x2D4664);
    public static readonly Vector4 Muted = Hex(0x5A6B7C);
    public static readonly Vector4 Placeholder = Hex(0x9E9EA7);
    public static Vector4 IncomingBubble => ActivePalette.IncomingBubble;
    public static Vector4 OutgoingBubble => ActivePalette.OutgoingBubble;
    public static readonly Vector4 BubbleText = Hex(0xECF2FB);
    public static readonly Vector4 BubbleTranslationText = Hex(0xFDEBC8);
    public static readonly Vector4 BubbleTranslationDivider = Hex(0xFFFFFF, 0.28f);
    public static readonly Vector4 SystemBg = Hex(0xE1E7EC);
    public static readonly Vector4 SystemText = Hex(0x5D6B7A);
    public static readonly Vector4 AlertText = Hex(0xA6324C);
    public static readonly Vector4 NotificationDot = Hex(0xE8455A);
    public static readonly Vector4 DangerHoverBg = Hex(0xFDECEF);
    public static Vector4 PartyBannerBg => ActivePalette.PartyBannerBg;
    public static Vector4 PartyBannerHover => ActivePalette.PartyBannerHover;
    public static Vector4 PartyBannerDivider => ActivePalette.PartyBannerDivider;
    public static readonly Vector4 SendBarBg = Hex(0xEEEEEE);
    public static readonly Vector4 SendIconIdle = Hex(0xBDBDBD);
    public static readonly Vector4 BadgeText = Hex(0x5D7C8C);
    public static readonly Vector4 BadgeBorder = Hex(0xC2CFD6);
    public static Vector4 AnniversaryHeaderBg => ActivePalette.AnniversaryHeaderBg;
    public static Vector4 AnniversaryRowBg => ActivePalette.AnniversaryRowBg;
    public static Vector4 AnniversaryRowHover => ActivePalette.AnniversaryRowHover;
    public static Vector4 AnniversaryAccent => ActivePalette.AnniversaryAccent;
    public static Vector4 AnniversaryDivider => ActivePalette.AnniversaryDivider;
    public static Vector4 AnniversaryBadgeBg => ActivePalette.AnniversaryBadgeBg;
    public static Vector4 PinnedRowBg => ActivePalette.PinnedRowBg;
    public static Vector4 PinnedRowHover => ActivePalette.PinnedRowHover;
    public static Vector4 PinnedRowSelected => ActivePalette.PinnedRowSelected;
    public static readonly Vector4 AvatarFallbackBg = Hex(0xD5DEE6);
    public static readonly Vector4 AvatarFallbackFg = Hex(0x7B8998);
    public static readonly Vector4 GroupFcBg = Hex(
        GroupProfileStore.GetDefaultKindColorRgb(ConversationKind.FreeCompany)
    );
    public static readonly Vector4 GroupCwlsBg = Hex(
        GroupProfileStore.GetDefaultKindColorRgb(ConversationKind.CrossWorldLinkshell)
    );
    public static readonly Vector4 GroupLsBg = Hex(
        GroupProfileStore.GetDefaultKindColorRgb(ConversationKind.Linkshell)
    );
    public static readonly Vector4 GroupStaticBg = Hex(
        GroupProfileStore.GetDefaultKindColorRgb(ConversationKind.Static)
    );
    public static readonly Vector4 GroupTempPartyBg = Hex(
        GroupProfileStore.GetDefaultKindColorRgb(ConversationKind.TempParty)
    );
    public static readonly Vector4 GroupTempAllianceBg = Hex(
        GroupProfileStore.GetDefaultKindColorRgb(ConversationKind.TempAlliance)
    );
    public static readonly Vector4 MatchSuccessBg = Hex(0xE4F2EC);
    public static readonly Vector4 MatchSuccessText = Hex(0x2F7B58);
    public static Vector4 ReplyCardBg => ActivePalette.ReplyCardBg;
    public static Vector4 ReplyCardBorder => ActivePalette.ReplyCardBorder;
    public static Vector4 ReplyCardAccent => ActivePalette.ReplyCardAccent;
    public static Vector4 ReplyCardDivider => ActivePalette.ReplyCardDivider;
    public static Vector4 ReplyCardGeoLight => ActivePalette.ReplyCardGeoLight;
    public static Vector4 ReplyCardGeoMid => ActivePalette.ReplyCardGeoMid;
    public static Vector4 ReplyCardGeoDeep => ActivePalette.ReplyCardGeoDeep;
    public static Vector4 ReplyOptionHover => ActivePalette.ReplyOptionHover;
    public static Vector4 ReplyOptionActive => ActivePalette.ReplyOptionActive;
    public static readonly Vector4 ReplyOptionBorder = Hex(0xDCE5EC);
    public static readonly Vector4 ReplyOptionShadow = Hex(0x2D3A4B, 0.10f);
    public static readonly Vector4 Shadow = Hex(0x2D4C72, 0.16f);
    public static readonly Vector4 WindowBorder = Hex(0x2D4C72, 0.20f);

    public static Vector4 Hex(uint rgb, float alpha = 1f) =>
        new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

    public static Vector4 WithAlpha(Vector4 rgba, float alpha) => new(rgba.X, rgba.Y, rgba.Z, alpha);

    public static Vector4 ScaleAlpha(Vector4 rgba, float factor) => new(rgba.X, rgba.Y, rgba.Z, rgba.W * factor);

    public static uint Color(Vector4 rgba) => ImGui.ColorConvertFloat4ToU32(rgba);

    public static unsafe void TransformDrawVertices(
        ImDrawListPtr draw,
        int vtxStart,
        Vector2 anchor,
        Vector2 offset,
        float scale,
        float alpha
    )
    {
        var safeStart = Math.Max(0, vtxStart);
        var safeEnd = draw.VtxBuffer.Size;
        if (safeStart >= safeEnd)
            return;

        var clampedAlpha = Math.Clamp(alpha, 0f, 1f);
        var transformPos = MathF.Abs(scale - 1f) > 0.0001f || offset != Vector2.Zero;
        var transformAlpha = clampedAlpha < 0.999f;
        if (!transformPos && !transformAlpha)
            return;

        var data = draw.VtxBuffer.Data;
        for (var i = safeStart; i < safeEnd; i++)
        {
            if (transformPos)
                data[i].Pos = anchor + (data[i].Pos - anchor) * scale + offset;

            if (transformAlpha)
            {
                var col = data[i].Col;
                var origA = (col >> 24) & 0xFFu;
                var newA = (uint)MathF.Round(origA * clampedAlpha);
                data[i].Col = (col & 0x00FFFFFFu) | (newA << 24);
            }
        }
    }

    public static Vector4 AdaptiveGroupIconColor(Vector4 background) =>
        GroupProfileStore.RelativeLuminance(background.X, background.Y, background.Z)
        > GroupProfileStore.DarkForegroundLuminanceThreshold
            ? Ink
            : White;

    public static Vector2 CalcTextSize(string text, float fontSize, float wrapWidth = 0f)
    {
        if (string.IsNullOrEmpty(text))
            return new Vector2(0, fontSize);

        var font = ImGui.GetFont();
        var display = wrapWidth > 0f ? WrapText(text, font, fontSize, wrapWidth) : text;
        return ImGui.CalcTextSizeA(font, fontSize, float.MaxValue, 0f, display, out _);
    }

    public static void AddText(
        ImDrawListPtr draw,
        Vector2 pos,
        float fontSize,
        uint col,
        string text,
        float wrapWidth = 0f
    )
    {
        var font = ImGui.GetFont();
        var display = wrapWidth > 0f ? WrapText(text, font, fontSize, wrapWidth) : text;
        var vtxStart = draw.VtxBuffer.Size;
        draw.AddText(font, fontSize, pos, col, display, 0f);
        RecolorSpecialSymbols(draw, vtxStart, draw.VtxBuffer.Size, font, display, col);
    }

    public static void AddBoldText(ImDrawListPtr draw, Vector2 pos, float fontSize, uint col, string text, float scale)
    {
        var font = ImGui.GetFont();
        var offset = MathF.Max(0.55f, 0.6f * scale);
        var vtxStart = draw.VtxBuffer.Size;
        draw.AddText(font, fontSize, pos, col, text);
        draw.AddText(font, fontSize, pos + new Vector2(offset, 0), col, text);
        RecolorSpecialSymbols(draw, vtxStart, draw.VtxBuffer.Size, font, text, col);
    }

    private static readonly TwoGenTextCache TruncateCache = new(TextCacheLimit);

    private static unsafe nint GetCurrentFontHandle() => (nint)ImGui.GetFont().Handle;

    public static string TruncateSingleLine(string text, float fontSize, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0)
            return string.Empty;

        var key = new WrapCacheKey(
            GetCurrentFontHandle(),
            (int)MathF.Round(fontSize * 100f),
            (int)MathF.Round(maxWidth * 10f),
            text
        );
        if (TruncateCache.TryGet(key, out var cached))
            return cached;

        var result = TruncateSingleLineCore(text, fontSize, maxWidth);
        TruncateCache.Set(key, result);
        return result;
    }

    private static string TruncateSingleLineCore(string text, float fontSize, float maxWidth)
    {
        var singleLine = NormalizeSingleLine(text);
        if (singleLine.Length == 0)
            return string.Empty;

        if (CalcTextSize(singleLine, fontSize).X <= maxWidth)
            return singleLine;

        const string ellipsis = "...";
        var ellipsisWidth = CalcTextSize(ellipsis, fontSize).X;
        if (ellipsisWidth >= maxWidth)
            return ellipsis;

        var low = 0;
        var high = singleLine.Length;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            var probe = mid;
            if (probe < singleLine.Length && char.IsLowSurrogate(singleLine[probe]))
                probe--;
            if (probe <= low)
            {
                probe = mid;
                if (probe < singleLine.Length && char.IsLowSurrogate(singleLine[probe]))
                    probe++;
            }

            if (CalcTextSize(singleLine[..probe], fontSize).X + ellipsisWidth <= maxWidth)
                low = probe;
            else
                high = mid - 1;
        }

        while (low > 0 && char.IsHighSurrogate(singleLine[low - 1]))
            low--;

        return low == 0 ? ellipsis : singleLine[..low].TrimEnd() + ellipsis;
    }

    internal static string NormalizeSingleLine(string text)
    {
        if (text.Length == 0)
            return string.Empty;

        var needsNormalization = char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1]);
        if (!needsNormalization)
        {
            var previousWasSpace = false;
            foreach (var ch in text)
            {
                if (ch == ' ')
                {
                    if (previousWasSpace)
                    {
                        needsNormalization = true;
                        break;
                    }

                    previousWasSpace = true;
                }
                else if (char.IsWhiteSpace(ch))
                {
                    needsNormalization = true;
                    break;
                }
                else
                {
                    previousWasSpace = false;
                }
            }
        }

        if (!needsNormalization)
            return text;

        Span<char> buffer = text.Length <= 256 ? stackalloc char[text.Length] : new char[text.Length];
        var length = 0;
        var lastWasSpace = true;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace)
                {
                    buffer[length++] = ' ';
                    lastWasSpace = true;
                }
            }
            else
            {
                buffer[length++] = ch;
                lastWasSpace = false;
            }
        }

        while (length > 0 && buffer[length - 1] == ' ')
            length--;

        return new string(buffer[..length]);
    }
}
