using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    private const float GlyphUvEpsilon = 1e-6f;

    internal static readonly Vector4 AutoTranslateOpenLightBgColor = Hex(0x2EB857);
    internal static readonly Vector4 AutoTranslateCloseLightBgColor = Hex(0xDC4747);
    private static readonly Vector4 AutoTranslateOpenDarkBgColor = Hex(0x5CE070);
    private static readonly Vector4 AutoTranslateCloseDarkBgColor = Hex(0xFF6464);

    private static readonly Vector4 LinkMarkerLightBgColor = Hex(0xD97E14);
    private static readonly Vector4 LinkMarkerDarkBgColor = Hex(0xFFA838);
    private static readonly Vector4 CrossWorldLightBgColor = Hex(0x2E86C1);
    private static readonly Vector4 CrossWorldDarkBgColor = Hex(0x6EC6FF);

    private static readonly Vector4 HighQualityLightBgColor = Hex(0x3B79B8);
    private static readonly Vector4 HighQualityDarkBgColor = Hex(0xB8DCFF);
    private static readonly Vector4 CollectibleLightBgColor = Hex(0xB87A14);
    private static readonly Vector4 CollectibleDarkBgColor = Hex(0xF5C451);
    private static readonly Vector4 GlamouredLightBgColor = Hex(0x7E57C2);
    private static readonly Vector4 GlamouredDarkBgColor = Hex(0xC3A6FF);
    private static readonly Vector4 GlamouredDyedLightBgColor = Hex(0xC24E9A);
    private static readonly Vector4 GlamouredDyedDarkBgColor = Hex(0xFF96D6);
    private static readonly Vector4 SproutLightBgColor = Hex(0x389B4D);
    private static readonly Vector4 SproutDarkBgColor = Hex(0x6EE084);
    private static readonly Vector4 ClockLightBgColor = Hex(0x4B7B9D);
    private static readonly Vector4 ClockDarkBgColor = Hex(0x8AC4EA);
    private static readonly Vector4 ItemLevelLightBgColor = Hex(0xB8861A);
    private static readonly Vector4 ItemLevelDarkBgColor = Hex(0xF2CA6B);
    private static readonly Vector4 EurekaLevelLightBgColor = Hex(0x2D8EA8);
    private static readonly Vector4 EurekaLevelDarkBgColor = Hex(0x72D6F0);
    private static readonly Vector4 DiceLightBgColor = Hex(0x5C6F84);
    private static readonly Vector4 DiceDarkBgColor = Hex(0xCBD8E6);

    private static readonly Vector4 PsCircleLightBgColor = Hex(0xD94A4A);
    private static readonly Vector4 PsCircleDarkBgColor = Hex(0xFF7070);
    private static readonly Vector4 PsSquareLightBgColor = Hex(0xC752AA);
    private static readonly Vector4 PsSquareDarkBgColor = Hex(0xF284D4);
    private static readonly Vector4 PsCrossLightBgColor = Hex(0x3A78C9);
    private static readonly Vector4 PsCrossDarkBgColor = Hex(0x7AB4FF);
    private static readonly Vector4 PsTriangleLightBgColor = Hex(0x359E62);
    private static readonly Vector4 PsTriangleDarkBgColor = Hex(0x64D68E);

    private static readonly Vector4 GilLightBgColor = Hex(0xB8861A);
    private static readonly Vector4 GilDarkBgColor = Hex(0xF5D06B);
    private static readonly Vector4 ProhibitedLightBgColor = Hex(0xD94343);
    private static readonly Vector4 ProhibitedDarkBgColor = Hex(0xFF6B6B);
    private static readonly Vector4 HydaelynLightBgColor = Hex(0x2B8AC6);
    private static readonly Vector4 HydaelynDarkBgColor = Hex(0x7AD8FF);
    private static readonly Vector4 DebuffLightBgColor = Hex(0x9B42BD);
    private static readonly Vector4 DebuffDarkBgColor = Hex(0xD680FF);
    private static readonly Vector4 BuffLightBgColor = Hex(0x2E82C9);
    private static readonly Vector4 BuffDarkBgColor = Hex(0x74C6FF);
    private static readonly Vector4 ExperienceLightBgColor = Hex(0xC4831D);
    private static readonly Vector4 ExperienceDarkBgColor = Hex(0xF7C663);
    private static readonly Vector4 QuestLightBgColor = Hex(0x2E88C7);
    private static readonly Vector4 QuestDarkBgColor = Hex(0x6CC4FF);
    private static readonly Vector4 BoxedStarLightBgColor = Hex(0xC98B14);
    private static readonly Vector4 BoxedStarDarkBgColor = Hex(0xFFD45E);
    private static readonly Vector4 BoxedPlusLightBgColor = Hex(0x2E8E5A);
    private static readonly Vector4 BoxedPlusDarkBgColor = Hex(0x66DC96);
    private static readonly Vector4 InstanceLightBgColor = Hex(0x2E7EB8);
    private static readonly Vector4 InstanceDarkBgColor = Hex(0x72BFFF);
    private static readonly Vector4 LocalTimeLightBgColor = Hex(0x388E56);
    private static readonly Vector4 LocalTimeDarkBgColor = Hex(0x74DB96);
    private static readonly Vector4 ServerTimeLightBgColor = Hex(0x2E7EB8);
    private static readonly Vector4 ServerTimeDarkBgColor = Hex(0x72BFFF);
    private static readonly Vector4 EorzeaTimeLightBgColor = Hex(0xB8861A);
    private static readonly Vector4 EorzeaTimeDarkBgColor = Hex(0xF5CE6C);

    public static bool IsColoredSpecialSymbol(char ch) => TryGetSpecialSymbolColor(ch, onDarkBackground: false, out _);

    public static bool ContainsColoredSpecialSymbol(ReadOnlySpan<char> text)
    {
        foreach (var ch in text)
        {
            if (ch is >= '\uE020' and <= '\uE0FF' && IsColoredSpecialSymbol(ch))
                return true;
        }

        return false;
    }

    public static bool TryGetSpecialSymbolColor(char ch, bool onDarkBackground, out Vector4 color)
    {
        switch ((SeIconChar)ch)
        {
            case SeIconChar.AutoTranslateOpen:
                color = onDarkBackground ? AutoTranslateOpenDarkBgColor : AutoTranslateOpenLightBgColor;
                return true;
            case SeIconChar.AutoTranslateClose:
                color = onDarkBackground ? AutoTranslateCloseDarkBgColor : AutoTranslateCloseLightBgColor;
                return true;
            case SeIconChar.LinkMarker:
                color = onDarkBackground ? LinkMarkerDarkBgColor : LinkMarkerLightBgColor;
                return true;
            case SeIconChar.CrossWorld:
                color = onDarkBackground ? CrossWorldDarkBgColor : CrossWorldLightBgColor;
                return true;
            case SeIconChar.HighQuality:
                color = onDarkBackground ? HighQualityDarkBgColor : HighQualityLightBgColor;
                return true;
            case SeIconChar.Collectible:
                color = onDarkBackground ? CollectibleDarkBgColor : CollectibleLightBgColor;
                return true;
            case SeIconChar.Glamoured:
                color = onDarkBackground ? GlamouredDarkBgColor : GlamouredLightBgColor;
                return true;
            case SeIconChar.GlamouredDyed:
                color = onDarkBackground ? GlamouredDyedDarkBgColor : GlamouredDyedLightBgColor;
                return true;
            case SeIconChar.BotanistSprout:
                color = onDarkBackground ? SproutDarkBgColor : SproutLightBgColor;
                return true;
            case SeIconChar.Clock:
                color = onDarkBackground ? ClockDarkBgColor : ClockLightBgColor;
                return true;
            case SeIconChar.ItemLevel:
                color = onDarkBackground ? ItemLevelDarkBgColor : ItemLevelLightBgColor;
                return true;
            case SeIconChar.EurekaLevel:
                color = onDarkBackground ? EurekaLevelDarkBgColor : EurekaLevelLightBgColor;
                return true;
            case SeIconChar.Dice:
                color = onDarkBackground ? DiceDarkBgColor : DiceLightBgColor;
                return true;
            case SeIconChar.Circle:
                color = onDarkBackground ? PsCircleDarkBgColor : PsCircleLightBgColor;
                return true;
            case SeIconChar.Square:
                color = onDarkBackground ? PsSquareDarkBgColor : PsSquareLightBgColor;
                return true;
            case SeIconChar.Cross:
                color = onDarkBackground ? PsCrossDarkBgColor : PsCrossLightBgColor;
                return true;
            case SeIconChar.Triangle:
                color = onDarkBackground ? PsTriangleDarkBgColor : PsTriangleLightBgColor;
                return true;
            case SeIconChar.Gil:
                color = onDarkBackground ? GilDarkBgColor : GilLightBgColor;
                return true;
            case SeIconChar.Prohibited:
                color = onDarkBackground ? ProhibitedDarkBgColor : ProhibitedLightBgColor;
                return true;
            case SeIconChar.Hydaelyn:
                color = onDarkBackground ? HydaelynDarkBgColor : HydaelynLightBgColor;
                return true;
            case SeIconChar.Debuff:
                color = onDarkBackground ? DebuffDarkBgColor : DebuffLightBgColor;
                return true;
            case SeIconChar.Buff:
                color = onDarkBackground ? BuffDarkBgColor : BuffLightBgColor;
                return true;
            case SeIconChar.Experience:
            case SeIconChar.ExperienceFilled:
                color = onDarkBackground ? ExperienceDarkBgColor : ExperienceLightBgColor;
                return true;
            case SeIconChar.QuestSync:
            case SeIconChar.QuestRepeatable:
                color = onDarkBackground ? QuestDarkBgColor : QuestLightBgColor;
                return true;
            case SeIconChar.BoxedStar:
                color = onDarkBackground ? BoxedStarDarkBgColor : BoxedStarLightBgColor;
                return true;
            case SeIconChar.BoxedPlus:
                color = onDarkBackground ? BoxedPlusDarkBgColor : BoxedPlusLightBgColor;
                return true;
            case >= SeIconChar.Instance1 and <= SeIconChar.InstanceMerged:
                color = onDarkBackground ? InstanceDarkBgColor : InstanceLightBgColor;
                return true;
            case SeIconChar.LocalTimeEn:
            case SeIconChar.LocalTimeDe:
            case SeIconChar.LocalTimeFr:
            case SeIconChar.LocalTimeJa:
                color = onDarkBackground ? LocalTimeDarkBgColor : LocalTimeLightBgColor;
                return true;
            case SeIconChar.ServerTimeEn:
            case SeIconChar.ServerTimeDe:
            case SeIconChar.ServerTimeFr:
            case SeIconChar.ServerTimeJa:
                color = onDarkBackground ? ServerTimeDarkBgColor : ServerTimeLightBgColor;
                return true;
            case SeIconChar.EorzeaTimeEn:
            case SeIconChar.EorzeaTimeDe:
            case SeIconChar.EorzeaTimeFr:
            case SeIconChar.EorzeaTimeJa:
                color = onDarkBackground ? EorzeaTimeDarkBgColor : EorzeaTimeLightBgColor;
                return true;
            default:
                color = default;
                return false;
        }
    }

    public static bool IsLightTextColor(uint col)
    {
        var r = (col & 0xFFu) / 255f;
        var g = ((col >> 8) & 0xFFu) / 255f;
        var b = ((col >> 16) & 0xFFu) / 255f;
        return GroupProfileStore.RelativeLuminance(r, g, b) > 0.5f;
    }

    public static uint ApplySymbolColorAlpha(Vector4 symbolColor, uint baseCol)
    {
        var baseAlpha = ((baseCol >> 24) & 0xFFu) / 255f;
        return Color(new Vector4(symbolColor.X, symbolColor.Y, symbolColor.Z, symbolColor.W * baseAlpha));
    }

    public static unsafe void RecolorSpecialSymbols(
        ImDrawListPtr draw,
        int vtxStart,
        int vtxEnd,
        ImFontPtr font,
        ReadOnlySpan<char> text,
        uint baseCol
    )
    {
        if (vtxEnd <= vtxStart || text.IsEmpty || font.Handle == null || !ContainsColoredSpecialSymbol(text))
            return;

        var onDarkBackground = IsLightTextColor(baseCol);
        Span<SymbolUvRule> rules = stackalloc SymbolUvRule[32];
        var ruleCount = 0;

        foreach (var ch in text)
        {
            if (ch is < '\uE020' or > '\uE0FF')
                continue;
            if (!TryGetSpecialSymbolColor(ch, onDarkBackground, out var symbolColor))
                continue;

            var duplicate = false;
            for (var i = 0; i < ruleCount; i++)
            {
                if (rules[i].Char == ch)
                {
                    duplicate = true;
                    break;
                }
            }

            if (duplicate || ruleCount >= rules.Length)
                continue;

            var glyph = font.FindGlyphNoFallback(ch);
            if (glyph == null)
                continue;

            rules[ruleCount++] = new SymbolUvRule(
                ch,
                glyph->U0 - GlyphUvEpsilon,
                glyph->V0 - GlyphUvEpsilon,
                glyph->U1 + GlyphUvEpsilon,
                glyph->V1 + GlyphUvEpsilon,
                symbolColor
            );
        }

        if (ruleCount == 0)
            return;

        var data = draw.VtxBuffer.Data;
        var safeEnd = Math.Min(vtxEnd, draw.VtxBuffer.Size);
        for (var i = Math.Max(0, vtxStart); i < safeEnd; i++)
        {
            var uv = data[i].Uv;
            for (var r = 0; r < ruleCount; r++)
            {
                var rule = rules[r];
                if (uv.X >= rule.U0 && uv.X <= rule.U1 && uv.Y >= rule.V0 && uv.Y <= rule.V1)
                {
                    data[i].Col = ApplySymbolColorAlpha(rule.Color, data[i].Col);
                    break;
                }
            }
        }
    }

    private readonly record struct SymbolUvRule(char Char, float U0, float V0, float U1, float V1, Vector4 Color);
}
