using System.Numerics;

namespace FFXIVMomoTalk.Windows;

internal enum MomoThemeId
{
    Momoi,
    Midori,
    Yuzu,
    Aris,
    Kei,
    Yuuka,
}

internal sealed record MomoThemeInfo(
    MomoThemeId Id,
    string Key,
    string LocKey,
    string OffMascotResourceName,
    string OnMascotResourceName,
    MomoThemePalette Palette
);

internal sealed record MomoThemePalette(
    Vector4 Accent,
    Vector4 AccentHover,
    Vector4 AccentActive,
    Vector4 RailBg,
    Vector4 RailActive,
    Vector4 InputFocus,
    Vector4 IncomingBubble,
    Vector4 OutgoingBubble,
    Vector4 PartyBannerBg,
    Vector4 PartyBannerHover,
    Vector4 PartyBannerDivider,
    Vector4 AnniversaryHeaderBg,
    Vector4 AnniversaryRowBg,
    Vector4 AnniversaryRowHover,
    Vector4 AnniversaryAccent,
    Vector4 AnniversaryDivider,
    Vector4 AnniversaryBadgeBg,
    Vector4 PinnedRowBg,
    Vector4 PinnedRowHover,
    Vector4 PinnedRowSelected,
    Vector4 ReplyCardBg,
    Vector4 ReplyCardBorder,
    Vector4 ReplyCardAccent,
    Vector4 ReplyCardDivider,
    Vector4 ReplyCardGeoLight,
    Vector4 ReplyCardGeoMid,
    Vector4 ReplyCardGeoDeep,
    Vector4 ReplyOptionHover,
    Vector4 ReplyOptionActive
);

internal static partial class ChatVisuals
{
    public static readonly IReadOnlyList<MomoThemeInfo> Themes =
    [
        new(
            MomoThemeId.Momoi,
            "momoi",
            "ThemeMomoi",
            "FFXIVMomoTalk.Assets.buttons.momoi-off.png",
            "FFXIVMomoTalk.Assets.buttons.momoi-on.png",
            new MomoThemePalette(
                Accent: Hex(0xFC96AB),
                AccentHover: Hex(0xF27D96),
                AccentActive: Hex(0xE26A84),
                RailBg: Hex(0x4B5A6F),
                RailActive: Hex(0x68788F),
                InputFocus: Hex(0xFFB342),
                IncomingBubble: Hex(0x4B5A6F),
                OutgoingBubble: Hex(0x4A8AC6),
                PartyBannerBg: Hex(0xEDF5FB),
                PartyBannerHover: Hex(0xE1EEF8),
                PartyBannerDivider: Hex(0xCFE2F0),
                AnniversaryHeaderBg: Hex(0xFFF0F4),
                AnniversaryRowBg: Hex(0xFFF9FB),
                AnniversaryRowHover: Hex(0xFCEAF0),
                AnniversaryAccent: Hex(0xE56A87),
                AnniversaryDivider: Hex(0xF5D5DF),
                AnniversaryBadgeBg: Hex(0xFDE2EA),
                PinnedRowBg: Hex(0xFFF5F8),
                PinnedRowHover: Hex(0xFCE8EF),
                PinnedRowSelected: Hex(0xF8D9E4),
                ReplyCardBg: Hex(0xEFF5F8),
                ReplyCardBorder: Hex(0xD9E2E8),
                ReplyCardAccent: Hex(0x3E95E8),
                ReplyCardDivider: Hex(0xCBD5E1),
                ReplyCardGeoLight: Hex(0xDCEEF9, 0.72f),
                ReplyCardGeoMid: Hex(0xCBE2F0, 0.55f),
                ReplyCardGeoDeep: Hex(0xB9D8EC, 0.40f),
                ReplyOptionHover: Hex(0xF4F8FB),
                ReplyOptionActive: Hex(0xE6F0F8)
            )
        ),
        new(
            MomoThemeId.Midori,
            "midori",
            "ThemeMidori",
            "FFXIVMomoTalk.Assets.buttons.midori-off.png",
            "FFXIVMomoTalk.Assets.buttons.midori-on.png",
            new MomoThemePalette(
                Accent: Hex(0x4FB884),
                AccentHover: Hex(0x3FA371),
                AccentActive: Hex(0x318D5F),
                RailBg: Hex(0x385552),
                RailActive: Hex(0x4E706C),
                InputFocus: Hex(0xF5B841),
                IncomingBubble: Hex(0x385552),
                OutgoingBubble: Hex(0x3B8FB8),
                PartyBannerBg: Hex(0xECF7F8),
                PartyBannerHover: Hex(0xDEF0F2),
                PartyBannerDivider: Hex(0xC6E3E7),
                AnniversaryHeaderBg: Hex(0xEFFAF4),
                AnniversaryRowBg: Hex(0xF7FCF9),
                AnniversaryRowHover: Hex(0xE4F5EC),
                AnniversaryAccent: Hex(0x2E875B),
                AnniversaryDivider: Hex(0xCFEAD9),
                AnniversaryBadgeBg: Hex(0xDCF3E6),
                PinnedRowBg: Hex(0xF2FBF6),
                PinnedRowHover: Hex(0xE2F4EA),
                PinnedRowSelected: Hex(0xCEEBD9),
                ReplyCardBg: Hex(0xEEF6F7),
                ReplyCardBorder: Hex(0xD4E5E7),
                ReplyCardAccent: Hex(0x2F86B3),
                ReplyCardDivider: Hex(0xC4D9DC),
                ReplyCardGeoLight: Hex(0xD8F0F3, 0.72f),
                ReplyCardGeoMid: Hex(0xC5E5EA, 0.55f),
                ReplyCardGeoDeep: Hex(0xB0D9E0, 0.40f),
                ReplyOptionHover: Hex(0xF3FAFA),
                ReplyOptionActive: Hex(0xE4F2F4)
            )
        ),
        new(
            MomoThemeId.Yuzu,
            "yuzu",
            "ThemeYuzu",
            "FFXIVMomoTalk.Assets.buttons.yuzu-off.png",
            "FFXIVMomoTalk.Assets.buttons.yuzu-on.png",
            new MomoThemePalette(
                Accent: Hex(0xF28C52),
                AccentHover: Hex(0xE3783E),
                AccentActive: Hex(0xCE652D),
                RailBg: Hex(0x7D5260),
                RailActive: Hex(0x966978),
                InputFocus: Hex(0xFFD166),
                IncomingBubble: Hex(0x7D5260),
                OutgoingBubble: Hex(0x4E7EB5),
                PartyBannerBg: Hex(0xEFF4FA),
                PartyBannerHover: Hex(0xE3ECF6),
                PartyBannerDivider: Hex(0xCFDEEE),
                AnniversaryHeaderBg: Hex(0xFFF3EB),
                AnniversaryRowBg: Hex(0xFFF9F5),
                AnniversaryRowHover: Hex(0xFDE9DC),
                AnniversaryAccent: Hex(0xC95C24),
                AnniversaryDivider: Hex(0xF6D8C5),
                AnniversaryBadgeBg: Hex(0xFDE3D2),
                PinnedRowBg: Hex(0xFFF5EE),
                PinnedRowHover: Hex(0xFCE7D9),
                PinnedRowSelected: Hex(0xF8D6C0),
                ReplyCardBg: Hex(0xF1F4F8),
                ReplyCardBorder: Hex(0xD9E0EA),
                ReplyCardAccent: Hex(0x4378B5),
                ReplyCardDivider: Hex(0xCAD4E2),
                ReplyCardGeoLight: Hex(0xDFEAF6, 0.72f),
                ReplyCardGeoMid: Hex(0xCEDEEF, 0.55f),
                ReplyCardGeoDeep: Hex(0xBBD1E8, 0.40f),
                ReplyOptionHover: Hex(0xF5F8FC),
                ReplyOptionActive: Hex(0xE8EFF7)
            )
        ),
        new(
            MomoThemeId.Aris,
            "aris",
            "ThemeAris",
            "FFXIVMomoTalk.Assets.buttons.aris-off.png",
            "FFXIVMomoTalk.Assets.buttons.aris-on.png",
            new MomoThemePalette(
                Accent: Hex(0x58ADE8),
                AccentHover: Hex(0x4299D6),
                AccentActive: Hex(0x2F84C2),
                RailBg: Hex(0x2E3E5C),
                RailActive: Hex(0x43577D),
                InputFocus: Hex(0x4EE2EC),
                IncomingBubble: Hex(0x2E3E5C),
                OutgoingBubble: Hex(0x3E8CE0),
                PartyBannerBg: Hex(0xECF5FE),
                PartyBannerHover: Hex(0xDFEEFC),
                PartyBannerDivider: Hex(0xC9E0F7),
                AnniversaryHeaderBg: Hex(0xEFF7FD),
                AnniversaryRowBg: Hex(0xF7FBFE),
                AnniversaryRowHover: Hex(0xE2F0FA),
                AnniversaryAccent: Hex(0x2C79B2),
                AnniversaryDivider: Hex(0xCBE2F3),
                AnniversaryBadgeBg: Hex(0xDAECF9),
                PinnedRowBg: Hex(0xF2F8FD),
                PinnedRowHover: Hex(0xE1EFF9),
                PinnedRowSelected: Hex(0xCCE3F5),
                ReplyCardBg: Hex(0xEDF5FC),
                ReplyCardBorder: Hex(0xD4E3F2),
                ReplyCardAccent: Hex(0x2E96E8),
                ReplyCardDivider: Hex(0xC4D8EC),
                ReplyCardGeoLight: Hex(0xD6ECFC, 0.72f),
                ReplyCardGeoMid: Hex(0xC1E1F8, 0.55f),
                ReplyCardGeoDeep: Hex(0xAAD4F4, 0.40f),
                ReplyOptionHover: Hex(0xF3F9FE),
                ReplyOptionActive: Hex(0xE3F0FC)
            )
        ),
        new(
            MomoThemeId.Kei,
            "kei",
            "ThemeKei",
            "FFXIVMomoTalk.Assets.buttons.kei-off.png",
            "FFXIVMomoTalk.Assets.buttons.kei-on.png",
            new MomoThemePalette(
                Accent: Hex(0xC93B52),
                AccentHover: Hex(0xB32D43),
                AccentActive: Hex(0x9A2135),
                RailBg: Hex(0x343844),
                RailActive: Hex(0x4B5060),
                InputFocus: Hex(0xFF5A75),
                IncomingBubble: Hex(0x343844),
                OutgoingBubble: Hex(0xB03A52),
                PartyBannerBg: Hex(0xFAF0F2),
                PartyBannerHover: Hex(0xF5E3E7),
                PartyBannerDivider: Hex(0xE9CCD2),
                AnniversaryHeaderBg: Hex(0xFDF0F2),
                AnniversaryRowBg: Hex(0xFFF8F9),
                AnniversaryRowHover: Hex(0xFAE3E7),
                AnniversaryAccent: Hex(0xA4283D),
                AnniversaryDivider: Hex(0xF1CBD2),
                AnniversaryBadgeBg: Hex(0xF8DCE1),
                PinnedRowBg: Hex(0xFDF2F4),
                PinnedRowHover: Hex(0xF9E2E6),
                PinnedRowSelected: Hex(0xF2CDD4),
                ReplyCardBg: Hex(0xF6F2F4),
                ReplyCardBorder: Hex(0xE5D8DC),
                ReplyCardAccent: Hex(0xC43E58),
                ReplyCardDivider: Hex(0xD9C8CD),
                ReplyCardGeoLight: Hex(0xF3DCE1, 0.72f),
                ReplyCardGeoMid: Hex(0xEBCBD2, 0.55f),
                ReplyCardGeoDeep: Hex(0xE2B8C2, 0.40f),
                ReplyOptionHover: Hex(0xFAF6F7),
                ReplyOptionActive: Hex(0xF3E6E9)
            )
        ),
        new(
            MomoThemeId.Yuuka,
            "yuuka",
            "ThemeYuuka",
            "FFXIVMomoTalk.Assets.buttons.yuuka-off.png",
            "FFXIVMomoTalk.Assets.buttons.yuuka-on.png",
            new MomoThemePalette(
                Accent: Hex(0x7A73E6),
                AccentHover: Hex(0x6860D8),
                AccentActive: Hex(0x554DC4),
                RailBg: Hex(0x383B66),
                RailActive: Hex(0x4F5387),
                InputFocus: Hex(0x5EC4F2),
                IncomingBubble: Hex(0x383B66),
                OutgoingBubble: Hex(0x5865C8),
                PartyBannerBg: Hex(0xF1F2FC),
                PartyBannerHover: Hex(0xE6E8FA),
                PartyBannerDivider: Hex(0xD2D6F3),
                AnniversaryHeaderBg: Hex(0xF3F2FE),
                AnniversaryRowBg: Hex(0xF9F8FF),
                AnniversaryRowHover: Hex(0xEAE8FC),
                AnniversaryAccent: Hex(0x5850C2),
                AnniversaryDivider: Hex(0xD7D4F5),
                AnniversaryBadgeBg: Hex(0xE4E2FA),
                PinnedRowBg: Hex(0xF4F3FE),
                PinnedRowHover: Hex(0xE8E6FB),
                PinnedRowSelected: Hex(0xD8D5F7),
                ReplyCardBg: Hex(0xF1F2FA),
                ReplyCardBorder: Hex(0xD9DCF0),
                ReplyCardAccent: Hex(0x5264D4),
                ReplyCardDivider: Hex(0xC9CEE8),
                ReplyCardGeoLight: Hex(0xE1E4FA, 0.72f),
                ReplyCardGeoMid: Hex(0xD1D5F5, 0.55f),
                ReplyCardGeoDeep: Hex(0xBFC5F0, 0.40f),
                ReplyOptionHover: Hex(0xF6F7FD),
                ReplyOptionActive: Hex(0xE9ECFA)
            )
        ),
    ];

    public static MomoThemeInfo CurrentTheme { get; private set; } = Themes[0];

    public static MomoThemePalette ActivePalette => CurrentTheme.Palette;

    public static string NormalizeThemeKey(string? key)
    {
        if (!string.IsNullOrWhiteSpace(key))
        {
            var trimmed = key.Trim();
            foreach (var theme in Themes)
            {
                if (string.Equals(theme.Key, trimmed, StringComparison.OrdinalIgnoreCase))
                    return theme.Key;
            }
        }

        return Themes[0].Key;
    }

    public static MomoThemeInfo FindTheme(string? key)
    {
        var normalized = NormalizeThemeKey(key);
        foreach (var theme in Themes)
        {
            if (theme.Key == normalized)
                return theme;
        }

        return Themes[0];
    }

    public static void SetTheme(string? key) => CurrentTheme = FindTheme(key);

    public static void SetTheme(MomoThemeId id)
    {
        foreach (var theme in Themes)
        {
            if (theme.Id == id)
            {
                CurrentTheme = theme;
                return;
            }
        }

        CurrentTheme = Themes[0];
    }
}
