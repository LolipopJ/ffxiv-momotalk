using System.Numerics;
using FFXIVMomoTalk.Chat;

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

    public static readonly MomoThemePalette AronaPalette = new(
        Accent: Hex(0x3DB9DF),
        AccentHover: Hex(0x2AA5CC),
        AccentActive: Hex(0x1E8FB5),
        RailBg: Hex(0x2F5266),
        RailActive: Hex(0x436C84),
        InputFocus: Hex(0xFF9EBA),
        IncomingBubble: Hex(0x2F5266),
        OutgoingBubble: Hex(0x2A9BC4),
        PartyBannerBg: Hex(0xEBF8FC),
        PartyBannerHover: Hex(0xDDF2FA),
        PartyBannerDivider: Hex(0xC3E6F4),
        AnniversaryHeaderBg: Hex(0xEFFAFE),
        AnniversaryRowBg: Hex(0xF6FCFF),
        AnniversaryRowHover: Hex(0xE2F4FA),
        AnniversaryAccent: Hex(0x1E87AC),
        AnniversaryDivider: Hex(0xC6E8F4),
        AnniversaryBadgeBg: Hex(0xD8F1FA),
        PinnedRowBg: Hex(0xF1FAFD),
        PinnedRowHover: Hex(0xE0F3FA),
        PinnedRowSelected: Hex(0xC9E8F5),
        ReplyCardBg: Hex(0xECF7FB),
        ReplyCardBorder: Hex(0xCFE5EE),
        ReplyCardAccent: Hex(0x2299C4),
        ReplyCardDivider: Hex(0xBFD9E5),
        ReplyCardGeoLight: Hex(0xD3EFF9, 0.72f),
        ReplyCardGeoMid: Hex(0xBDE5F4, 0.55f),
        ReplyCardGeoDeep: Hex(0xA4D9EE, 0.40f),
        ReplyOptionHover: Hex(0xF2FAFD),
        ReplyOptionActive: Hex(0xE1F2F9)
    );

    // Shared Chroma palette derived from Plana (midnight slate/lavender) and Phrenapates (obsidian plum/crimson).
    public static readonly MomoThemePalette ChromaPalette = new(
        Accent: Hex(0x473E5C),
        AccentHover: Hex(0x3B334E),
        AccentActive: Hex(0x2F283F),
        RailBg: Hex(0x231E2E),
        RailActive: Hex(0x393149),
        InputFocus: Hex(0xD84B6E),
        IncomingBubble: Hex(0x2A2438),
        OutgoingBubble: Hex(0x6D4A7A),
        PartyBannerBg: Hex(0xF2F0F7),
        PartyBannerHover: Hex(0xE8E4F1),
        PartyBannerDivider: Hex(0xD6CFE6),
        AnniversaryHeaderBg: Hex(0xF6F2F8),
        AnniversaryRowBg: Hex(0xFAF8FC),
        AnniversaryRowHover: Hex(0xEEE6F3),
        AnniversaryAccent: Hex(0x8C3D5E),
        AnniversaryDivider: Hex(0xDFD3E7),
        AnniversaryBadgeBg: Hex(0xEAE1F0),
        PinnedRowBg: Hex(0xF5F3F9),
        PinnedRowHover: Hex(0xEAE5F3),
        PinnedRowSelected: Hex(0xDCD4EA),
        ReplyCardBg: Hex(0xF3F1F7),
        ReplyCardBorder: Hex(0xDDD7E8),
        ReplyCardAccent: Hex(0x7B4C8A),
        ReplyCardDivider: Hex(0xCFC7DD),
        ReplyCardGeoLight: Hex(0xE6DFF2, 0.72f),
        ReplyCardGeoMid: Hex(0xD9CFE9, 0.55f),
        ReplyCardGeoDeep: Hex(0xC9BCDF, 0.40f),
        ReplyOptionHover: Hex(0xF7F5FA),
        ReplyOptionActive: Hex(0xEBE6F4)
    );

    public static readonly MomoThemePalette NamelessPriestsPalette = new(
        Accent: Hex(0xA68246),
        AccentHover: Hex(0x916F38),
        AccentActive: Hex(0x7C5D2C),
        RailBg: Hex(0x4E4234),
        RailActive: Hex(0x695A48),
        InputFocus: Hex(0xE8BD68),
        IncomingBubble: Hex(0x4E4234),
        OutgoingBubble: Hex(0x8C6B35),
        PartyBannerBg: Hex(0xF9F6EF),
        PartyBannerHover: Hex(0xF2ECDF),
        PartyBannerDivider: Hex(0xE4D8C1),
        AnniversaryHeaderBg: Hex(0xFBF8F0),
        AnniversaryRowBg: Hex(0xFDFBF6),
        AnniversaryRowHover: Hex(0xF5EEDC),
        AnniversaryAccent: Hex(0x8C6830),
        AnniversaryDivider: Hex(0xE8DCC3),
        AnniversaryBadgeBg: Hex(0xF2E8D2),
        PinnedRowBg: Hex(0xFAF7F0),
        PinnedRowHover: Hex(0xF3ECDC),
        PinnedRowSelected: Hex(0xE8DCC2),
        ReplyCardBg: Hex(0xF8F5EE),
        ReplyCardBorder: Hex(0xE5DCCB),
        ReplyCardAccent: Hex(0x9A763B),
        ReplyCardDivider: Hex(0xD9CEB8),
        ReplyCardGeoLight: Hex(0xF1E8D5, 0.72f),
        ReplyCardGeoMid: Hex(0xE6D9BE, 0.55f),
        ReplyCardGeoDeep: Hex(0xD9C8A6, 0.40f),
        ReplyOptionHover: Hex(0xFBF9F4),
        ReplyOptionActive: Hex(0xF2EBDD)
    );

    // AliceTalk SAN 1-30 (Shaken): feverish bruised violet and tarnished ochre for vertigo and cracking illusion.
    public static readonly MomoThemePalette AliceShakenPalette = new(
        Accent: Hex(0x7A4B6E),
        AccentHover: Hex(0x683D5E),
        AccentActive: Hex(0x55304D),
        RailBg: Hex(0x34283A),
        RailActive: Hex(0x4C3954),
        InputFocus: Hex(0xC9973E),
        IncomingBubble: Hex(0x3E3046),
        OutgoingBubble: Hex(0x7B5642),
        PartyBannerBg: Hex(0xF3EEF4),
        PartyBannerHover: Hex(0xEAE1EC),
        PartyBannerDivider: Hex(0xD8CADC),
        AnniversaryHeaderBg: Hex(0xF5EFF2),
        AnniversaryRowBg: Hex(0xFAF6F8),
        AnniversaryRowHover: Hex(0xEFE5EA),
        AnniversaryAccent: Hex(0x8A4E6F),
        AnniversaryDivider: Hex(0xDECED7),
        AnniversaryBadgeBg: Hex(0xEBDEE5),
        PinnedRowBg: Hex(0xF4F0F5),
        PinnedRowHover: Hex(0xEAE2EC),
        PinnedRowSelected: Hex(0xDDD0E1),
        ReplyCardBg: Hex(0xF2EEF3),
        ReplyCardBorder: Hex(0xDDD4E0),
        ReplyCardAccent: Hex(0x88536F),
        ReplyCardDivider: Hex(0xCFC3D4),
        ReplyCardGeoLight: Hex(0xE6DCE9, 0.72f),
        ReplyCardGeoMid: Hex(0xD8C9DD, 0.55f),
        ReplyCardGeoDeep: Hex(0xC7B4CE, 0.40f),
        ReplyOptionHover: Hex(0xF7F3F8),
        ReplyOptionActive: Hex(0xECE3EF)
    );

    // AliceTalk SAN <= 0 (Awakened): twisted dried-blood crimson and obsidian abyss.
    public static readonly MomoThemePalette AliceAwakenedPalette = new(
        Accent: Hex(0x7A1620),
        AccentHover: Hex(0x631018),
        AccentActive: Hex(0x4C0A11),
        RailBg: Hex(0x1F0F13),
        RailActive: Hex(0x3B1820),
        InputFocus: Hex(0xD92B3A),
        IncomingBubble: Hex(0x2B1418),
        OutgoingBubble: Hex(0x8F1D28),
        PartyBannerBg: Hex(0xF5ECEE),
        PartyBannerHover: Hex(0xECDDE0),
        PartyBannerDivider: Hex(0xDEC5CA),
        AnniversaryHeaderBg: Hex(0xF6EBED),
        AnniversaryRowBg: Hex(0xFAF4F5),
        AnniversaryRowHover: Hex(0xF0DFE2),
        AnniversaryAccent: Hex(0x941E2B),
        AnniversaryDivider: Hex(0xE0C2C8),
        AnniversaryBadgeBg: Hex(0xEDD4D9),
        PinnedRowBg: Hex(0xF6ECEE),
        PinnedRowHover: Hex(0xEEDCE0),
        PinnedRowSelected: Hex(0xE2C7CD),
        ReplyCardBg: Hex(0xF5EBED),
        ReplyCardBorder: Hex(0xE0CCD0),
        ReplyCardAccent: Hex(0x8C1D29),
        ReplyCardDivider: Hex(0xD2B8BE),
        ReplyCardGeoLight: Hex(0xEBD4D9, 0.72f),
        ReplyCardGeoMid: Hex(0xDFBDC4, 0.55f),
        ReplyCardGeoDeep: Hex(0xCFA1AB, 0.40f),
        ReplyOptionHover: Hex(0xF9F2F3),
        ReplyOptionActive: Hex(0xEFE0E3)
    );
    public static MomoThemeInfo CurrentTheme { get; private set; } = Themes[0];

    public static MomoThemePalette? ActivePaletteOverride { get; private set; }

    public static MomoThemePalette ActivePalette => ActivePaletteOverride ?? CurrentTheme.Palette;

    public static void SetPaletteOverride(MomoThemePalette? palette) => ActivePaletteOverride = palette;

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

    public static Vector4 ThemeTint(float t) => Vector4.Lerp(White, ActivePalette.Accent, Math.Clamp(t, 0f, 1f));

    public static Vector4 ThemeSidebarBg() => Vector4.Lerp(ModalButtonBg, ActivePalette.Accent, 0.08f);

    public static Vector4 ThemeSelectedRowBg() => Vector4.Lerp(White, ActivePalette.Accent, 0.14f);

    public static Vector4 ThemeChipBg() => Vector4.Lerp(White, ActivePalette.Accent, 0.14f);

    public static Vector4 ThemeAccentOnLight()
    {
        var accent = ActivePalette.Accent;
        var lum = GroupProfileStore.RelativeLuminance(accent.X, accent.Y, accent.Z);
        if (lum <= 0.42f)
            return accent;

        var darker = ActivePalette.AccentActive;
        var darkerLum = GroupProfileStore.RelativeLuminance(darker.X, darker.Y, darker.Z);
        return darkerLum > 0.34f ? Vector4.Lerp(darker, Ink, 0.25f) : darker;
    }
}
