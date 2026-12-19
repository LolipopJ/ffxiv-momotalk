using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public static void GroupAvatar(
        ImDrawListPtr draw,
        ConversationKind kind,
        Vector2 position,
        float size,
        Vector4? backgroundColor = null,
        bool dropShadow = false,
        GroupAvatarIcon? icon = null,
        Vector4? iconColor = null
    )
    {
        var radius = size / 2f;
        var center = position + new Vector2(radius);
        if (dropShadow)
            draw.AddCircleFilled(center + new Vector2(0, 1.5f), radius + 1.5f, Color(Shadow), 36);

        var bg = backgroundColor
            ?? (
                kind switch
                {
                    ConversationKind.FreeCompany => GroupFcBg,
                    ConversationKind.CrossWorldLinkshell => GroupCwlsBg,
                    ConversationKind.Linkshell => GroupLsBg,
                    ConversationKind.Static => GroupStaticBg,
                    ConversationKind.TempParty => GroupTempPartyBg,
                    ConversationKind.TempAlliance => GroupTempAllianceBg,
                    _ => AvatarFallbackBg,
                }
            );
        draw.AddCircleFilled(center, radius, Color(bg), 36);
        if (GroupProfileStore.RelativeLuminance(bg.X, bg.Y, bg.Z) > 0.85f)
            draw.AddCircle(center, radius, Color(BadgeBorder), 36, 1f);

        var fg = Color(iconColor ?? AdaptiveGroupIconColor(bg));
        var resolvedIcon = icon ?? GroupProfileStore.GetDefaultIcon(kind);
        DrawGroupIcon(draw, resolvedIcon, center, size * 0.54f, fg, Color(bg));
    }

    public static void DrawGroupIcon(
        ImDrawListPtr draw,
        GroupAvatarIcon icon,
        Vector2 center,
        float size,
        uint col,
        uint bgCol
    )
    {
        switch (icon)
        {
            case GroupAvatarIcon.Shield:
                DrawShieldIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.CrossWorld:
                DrawCrossWorldPearlIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Linkshell:
                DrawLinkshellIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Groups:
                DrawGroupsIcon(draw, center, size * 1.06f, col, bgCol);
                break;
            case GroupAvatarIcon.Home:
                DrawHomeIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Chat:
                DrawChatIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Crown:
                DrawCrownIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Trophy:
                DrawTrophyIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Flag:
                DrawFlagIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Star:
                DrawStarIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Sparkle:
                DrawAiSparkleIcon(draw, center, size * 1.06f, col);
                break;
            case GroupAvatarIcon.Diamond:
                DrawDiamondIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Sword:
                DrawSwordIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Axe:
                DrawAxeIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Bow:
                DrawBowIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Skull:
                DrawSkullIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Potion:
                DrawPotionIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Crystal:
                DrawCrystalIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Gear:
                DrawGearIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Hammer:
                DrawHammerIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Pickaxe:
                DrawPickaxeIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Palette:
                DrawPaletteIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Rocket:
                DrawRocketIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Envelope:
                DrawEnvelopeIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Compass:
                DrawCompassIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Anchor:
                DrawAnchorIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Key:
                DrawKeyIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Book:
                DrawBookIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Hourglass:
                DrawHourglassIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Lantern:
                DrawLanternIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Sun:
                DrawSunIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Moon:
                DrawMoonIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Cloud:
                DrawCloudIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Lightning:
                DrawLightningIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Flame:
                DrawFlameIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Droplet:
                DrawDropletIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Snowflake:
                DrawSnowflakeIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Umbrella:
                DrawUmbrellaIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Leaf:
                DrawLeafIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Clover:
                DrawCloverIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Flower:
                DrawFlowerIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Feather:
                DrawFeatherIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Paw:
                DrawPawIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Fish:
                DrawFishIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Heart:
                DrawHeartIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Ribbon:
                DrawRibbonIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Gift:
                DrawGiftIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Cake:
                DrawCakeIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Coffee:
                DrawCoffeeIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Music:
                DrawMusicIcon(draw, center, size, col);
                break;
            case GroupAvatarIcon.Camera:
                DrawCameraIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Gamepad:
                DrawGamepadIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Dice:
                DrawDiceIcon(draw, center, size, col, bgCol);
                break;
            case GroupAvatarIcon.Bell:
                DrawBellIcon(draw, center, size, col);
                break;
        }
    }

    private static void DrawShieldIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var halfW = size * 0.38f;
        var topY = center.Y - size * 0.42f;
        var midY = center.Y + size * 0.06f;
        var botY = center.Y + size * 0.46f;
        draw.AddRectFilled(
            new Vector2(center.X - halfW, topY),
            new Vector2(center.X + halfW, midY),
            col,
            size * 0.10f,
            ImDrawFlags.RoundCornersTop
        );
        draw.AddTriangleFilled(
            new Vector2(center.X - halfW, midY - 1f),
            new Vector2(center.X + halfW, midY - 1f),
            new Vector2(center.X, botY),
            col
        );
    }

    private static void DrawCrossWorldPearlIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var r = size * 0.42f;
        var thickness = MathF.Max(1.5f, size * 0.11f);
        draw.AddCircle(center, r, col, 28, thickness);
        draw.AddLine(new Vector2(center.X - r, center.Y), new Vector2(center.X + r, center.Y), col, thickness * 0.85f);
        draw.AddLine(new Vector2(center.X, center.Y - r), new Vector2(center.X, center.Y + r), col, thickness * 0.85f);
        draw.AddCircleFilled(center, size * 0.14f, col, 18);
    }

    private static void DrawLinkshellIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var thickness = MathF.Max(1.5f, size * 0.11f);
        draw.AddCircle(center, size * 0.40f, col, 28, thickness);
        draw.AddCircle(center, size * 0.22f, col, 22, thickness * 0.85f);
        draw.AddCircleFilled(center, size * 0.09f, col, 14);
    }

    private static void DrawCrownIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var leftX = center.X - size * 0.42f;
        var rightX = center.X + size * 0.42f;
        var baseTopY = center.Y + size * 0.18f;
        var baseBotY = center.Y + size * 0.36f;
        var valleyY = center.Y + size * 0.02f;
        var sidePeakY = center.Y - size * 0.24f;
        var centerPeakY = center.Y - size * 0.34f;
        var leftValleyX = center.X - size * 0.19f;
        var rightValleyX = center.X + size * 0.19f;

        draw.AddRectFilled(new Vector2(leftX, baseTopY), new Vector2(rightX, baseBotY), col, size * 0.06f);
        draw.AddQuadFilled(
            new Vector2(leftX, sidePeakY),
            new Vector2(leftValleyX, valleyY),
            new Vector2(leftValleyX, baseTopY + 1f),
            new Vector2(leftX, baseTopY + 1f),
            col
        );
        draw.AddQuadFilled(
            new Vector2(rightValleyX, valleyY),
            new Vector2(rightX, sidePeakY),
            new Vector2(rightX, baseTopY + 1f),
            new Vector2(rightValleyX, baseTopY + 1f),
            col
        );
        draw.AddTriangleFilled(
            new Vector2(center.X, centerPeakY),
            new Vector2(rightValleyX + size * 0.03f, baseTopY + 1f),
            new Vector2(leftValleyX - size * 0.03f, baseTopY + 1f),
            col
        );

        var jewelR = MathF.Max(1.3f, size * 0.065f);
        draw.AddCircleFilled(new Vector2(leftX, sidePeakY - jewelR * 0.3f), jewelR, col, 12);
        draw.AddCircleFilled(new Vector2(center.X, centerPeakY - jewelR * 0.3f), jewelR, col, 12);
        draw.AddCircleFilled(new Vector2(rightX, sidePeakY - jewelR * 0.3f), jewelR, col, 12);
    }

    private static void DrawSwordIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var tip = center + new Vector2(size * 0.40f, -size * 0.40f);
        var bladeBase = center + new Vector2(-size * 0.12f, size * 0.12f);
        var dir = Vector2.Normalize(tip - bladeBase);
        var perp = new Vector2(-dir.Y, dir.X);
        var halfBlade = MathF.Max(1.4f, size * 0.095f);
        var shoulder = tip - dir * (size * 0.14f);

        draw.AddQuadFilled(
            bladeBase + perp * halfBlade,
            shoulder + perp * halfBlade,
            shoulder - perp * halfBlade,
            bladeBase - perp * halfBlade,
            col
        );
        draw.AddTriangleFilled(tip, shoulder + perp * halfBlade, shoulder - perp * halfBlade, col);

        var guardHalf = size * 0.23f;
        var guardThickness = MathF.Max(1.8f, size * 0.105f);
        draw.AddLine(bladeBase - perp * guardHalf, bladeBase + perp * guardHalf, col, guardThickness);

        var pommel = center + new Vector2(-size * 0.36f, size * 0.36f);
        draw.AddLine(bladeBase, pommel, col, MathF.Max(1.6f, size * 0.09f));
        draw.AddCircleFilled(pommel, MathF.Max(1.6f, size * 0.085f), col, 14);
    }

    private static void DrawCrystalIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var top = new Vector2(center.X, center.Y - size * 0.46f);
        var bot = new Vector2(center.X, center.Y + size * 0.46f);
        var halfW = size * 0.30f;
        var upperY = center.Y - size * 0.14f;
        var lowerY = center.Y + size * 0.14f;
        var ul = new Vector2(center.X - halfW, upperY);
        var ur = new Vector2(center.X + halfW, upperY);
        var ll = new Vector2(center.X - halfW, lowerY);
        var lr = new Vector2(center.X + halfW, lowerY);

        draw.AddTriangleFilled(top, ur, ul, col);
        draw.AddQuadFilled(ul, ur, lr, ll, col);
        draw.AddTriangleFilled(bot, ll, lr, col);

        var lineT = MathF.Max(1.1f, size * 0.055f);
        draw.AddLine(
            new Vector2(center.X, center.Y - size * 0.26f),
            new Vector2(center.X, center.Y + size * 0.26f),
            bgCol,
            lineT
        );
        draw.AddLine(
            new Vector2(center.X - halfW * 0.62f, center.Y),
            new Vector2(center.X + halfW * 0.62f, center.Y),
            bgCol,
            lineT
        );
    }

    private static void DrawStarIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var outerR = size * 0.45f;
        var innerR = size * 0.19f;
        Span<Vector2> outer = stackalloc Vector2[5];
        Span<Vector2> inner = stackalloc Vector2[5];
        for (var i = 0; i < 5; i++)
        {
            var outerAngle = -MathF.PI * 0.5f + i * (MathF.Tau / 5f);
            var innerAngle = outerAngle + MathF.PI / 5f;
            outer[i] = center + new Vector2(MathF.Cos(outerAngle), MathF.Sin(outerAngle)) * outerR;
            inner[i] = center + new Vector2(MathF.Cos(innerAngle), MathF.Sin(innerAngle)) * innerR;
        }

        for (var i = 0; i < 5; i++)
        {
            var prevInner = inner[(i + 4) % 5];
            draw.AddTriangleFilled(center, outer[i], inner[i], col);
            draw.AddTriangleFilled(center, prevInner, outer[i], col);
        }
    }

    private static void DrawHeartIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var lobeR = size * 0.225f;
        var lobeY = center.Y - size * 0.13f;
        var lobeOffsetX = size * 0.185f;
        var leftLobe = new Vector2(center.X - lobeOffsetX, lobeY);
        var rightLobe = new Vector2(center.X + lobeOffsetX, lobeY);
        var tip = new Vector2(center.X, center.Y + size * 0.41f);

        draw.AddCircleFilled(leftLobe, lobeR, col, 20);
        draw.AddCircleFilled(rightLobe, lobeR, col, 20);
        draw.AddQuadFilled(
            new Vector2(leftLobe.X - lobeR * 0.90f, lobeY + lobeR * 0.36f),
            new Vector2(center.X, lobeY - lobeR * 0.10f),
            new Vector2(rightLobe.X + lobeR * 0.90f, lobeY + lobeR * 0.36f),
            tip,
            col
        );
    }

    private static void DrawMusicIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var stemT = MathF.Max(1.6f, size * 0.095f);
        var headR = size * 0.135f;
        var leftHead = new Vector2(center.X - size * 0.24f, center.Y + size * 0.26f);
        var rightHead = new Vector2(center.X + size * 0.22f, center.Y + size * 0.18f);
        var leftStemX = leftHead.X + headR * 0.72f;
        var rightStemX = rightHead.X + headR * 0.72f;
        var leftTopY = center.Y - size * 0.24f;
        var rightTopY = center.Y - size * 0.34f;

        draw.AddCircleFilled(leftHead, headR, col, 18);
        draw.AddCircleFilled(rightHead, headR, col, 18);
        draw.AddLine(new Vector2(leftStemX, leftHead.Y), new Vector2(leftStemX, leftTopY), col, stemT);
        draw.AddLine(new Vector2(rightStemX, rightHead.Y), new Vector2(rightStemX, rightTopY), col, stemT);

        var beamH = MathF.Max(2.2f, size * 0.14f);
        draw.AddQuadFilled(
            new Vector2(leftStemX - stemT * 0.5f, leftTopY),
            new Vector2(rightStemX + stemT * 0.5f, rightTopY),
            new Vector2(rightStemX + stemT * 0.5f, rightTopY + beamH),
            new Vector2(leftStemX - stemT * 0.5f, leftTopY + beamH),
            col
        );
    }

    private static void DrawFlameIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var baseCenter = new Vector2(center.X, center.Y + size * 0.13f);
        var baseR = size * 0.29f;
        var peak = new Vector2(center.X + size * 0.02f, center.Y - size * 0.45f);
        draw.AddCircleFilled(baseCenter, baseR, col, 24);
        draw.AddTriangleFilled(
            new Vector2(baseCenter.X - baseR * 0.94f, baseCenter.Y - baseR * 0.18f),
            new Vector2(baseCenter.X + baseR * 0.94f, baseCenter.Y - baseR * 0.18f),
            peak,
            col
        );

        var innerCenter = new Vector2(center.X, center.Y + size * 0.22f);
        var innerR = size * 0.13f;
        draw.AddCircleFilled(innerCenter, innerR, bgCol, 18);
        draw.AddTriangleFilled(
            new Vector2(innerCenter.X - innerR * 0.90f, innerCenter.Y - innerR * 0.15f),
            new Vector2(innerCenter.X + innerR * 0.90f, innerCenter.Y - innerR * 0.15f),
            new Vector2(center.X, center.Y - size * 0.08f),
            bgCol
        );
    }

    private static void DrawMoonIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var r = size * 0.40f;
        draw.AddCircleFilled(center + new Vector2(-size * 0.03f, 0f), r, col, 28);
        draw.AddCircleFilled(center + new Vector2(size * 0.17f, -size * 0.10f), r * 0.84f, bgCol, 28);
    }

    private static void DrawSunIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        draw.AddCircleFilled(center, size * 0.21f, col, 24);
        var inner = size * 0.30f;
        var outer = size * 0.44f;
        var rayT = MathF.Max(1.5f, size * 0.09f);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * (MathF.PI / 4f);
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            draw.AddLine(center + dir * inner, center + dir * outer, col, rayT);
        }
    }

    private static void DrawCloverIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var leafCenter = center + new Vector2(0f, -size * 0.05f);
        var offset = size * 0.17f;
        var leafR = size * 0.175f;
        draw.AddCircleFilled(leafCenter + new Vector2(-offset, -offset), leafR, col, 18);
        draw.AddCircleFilled(leafCenter + new Vector2(offset, -offset), leafR, col, 18);
        draw.AddCircleFilled(leafCenter + new Vector2(-offset, offset), leafR, col, 18);
        draw.AddCircleFilled(leafCenter + new Vector2(offset, offset), leafR, col, 18);
        draw.AddCircleFilled(leafCenter, size * 0.12f, col, 16);

        var stemT = MathF.Max(1.5f, size * 0.095f);
        draw.AddLine(
            leafCenter + new Vector2(0f, size * 0.14f),
            center + new Vector2(size * 0.12f, size * 0.43f),
            col,
            stemT
        );
    }

    private static void DrawPawIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var padR = size * 0.20f;
        var padCenter = new Vector2(center.X, center.Y + size * 0.17f);
        draw.AddCircleFilled(padCenter + new Vector2(-size * 0.09f, size * 0.03f), padR * 0.82f, col, 18);
        draw.AddCircleFilled(padCenter + new Vector2(size * 0.09f, size * 0.03f), padR * 0.82f, col, 18);
        draw.AddCircleFilled(padCenter + new Vector2(0f, -size * 0.06f), padR * 0.85f, col, 18);

        var toeR = size * 0.105f;
        draw.AddCircleFilled(center + new Vector2(-size * 0.30f, -size * 0.05f), toeR, col, 16);
        draw.AddCircleFilled(center + new Vector2(-size * 0.12f, -size * 0.26f), toeR, col, 16);
        draw.AddCircleFilled(center + new Vector2(size * 0.12f, -size * 0.26f), toeR, col, 16);
        draw.AddCircleFilled(center + new Vector2(size * 0.30f, -size * 0.05f), toeR, col, 16);
    }

    private static void DrawFlagIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var poleX = center.X - size * 0.28f;
        var topY = center.Y - size * 0.40f;
        var botY = center.Y + size * 0.42f;
        var poleT = MathF.Max(1.8f, size * 0.10f);
        draw.AddLine(new Vector2(poleX, topY), new Vector2(poleX, botY), col, poleT);
        draw.AddCircleFilled(new Vector2(poleX, topY), poleT * 0.55f, col, 12);

        var flagMidY = center.Y - size * 0.12f;
        var flagBotY = center.Y + size * 0.14f;
        var flagRightX = center.X + size * 0.38f;
        draw.AddTriangleFilled(
            new Vector2(poleX, topY + size * 0.02f),
            new Vector2(flagRightX, flagMidY),
            new Vector2(poleX, flagBotY),
            col
        );
    }

    private static void DrawHomeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var roofPeak = new Vector2(center.X, center.Y - size * 0.42f);
        var roofY = center.Y - size * 0.04f;
        var roofHalfW = size * 0.46f;
        draw.AddTriangleFilled(
            roofPeak,
            new Vector2(center.X + roofHalfW, roofY),
            new Vector2(center.X - roofHalfW, roofY),
            col
        );

        var bodyHalfW = size * 0.33f;
        var bodyBotY = center.Y + size * 0.40f;
        draw.AddRectFilled(
            new Vector2(center.X - bodyHalfW, roofY - 1f),
            new Vector2(center.X + bodyHalfW, bodyBotY),
            col,
            size * 0.06f,
            ImDrawFlags.RoundCornersBottom
        );

        var doorHalfW = size * 0.11f;
        draw.AddRectFilled(
            new Vector2(center.X - doorHalfW, center.Y + size * 0.10f),
            new Vector2(center.X + doorHalfW, bodyBotY + 0.5f),
            bgCol,
            size * 0.05f,
            ImDrawFlags.RoundCornersTop
        );
    }

    private static void DrawTrophyIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var cupHalfW = size * 0.28f;
        var cupTopY = center.Y - size * 0.40f;
        var cupBotY = center.Y + size * 0.04f;
        draw.AddRectFilled(
            new Vector2(center.X - cupHalfW, cupTopY),
            new Vector2(center.X + cupHalfW, cupBotY),
            col,
            size * 0.14f,
            ImDrawFlags.RoundCornersBottom
        );

        var handleT = MathF.Max(1.4f, size * 0.08f);
        var handleR = size * 0.14f;
        var handleY = center.Y - size * 0.22f;
        draw.AddCircle(new Vector2(center.X - cupHalfW - handleR * 0.35f, handleY), handleR, col, 18, handleT);
        draw.AddCircle(new Vector2(center.X + cupHalfW + handleR * 0.35f, handleY), handleR, col, 18, handleT);

        var stemW = size * 0.09f;
        var baseTopY = center.Y + size * 0.24f;
        draw.AddRectFilled(
            new Vector2(center.X - stemW, cupBotY - 1f),
            new Vector2(center.X + stemW, baseTopY + 1f),
            col
        );
        draw.AddRectFilled(
            new Vector2(center.X - size * 0.26f, baseTopY),
            new Vector2(center.X + size * 0.26f, center.Y + size * 0.39f),
            col,
            size * 0.06f
        );
    }

    private static void DrawLightningIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var top = new Vector2(center.X + size * 0.10f, center.Y - size * 0.46f);
        var midLeft = new Vector2(center.X - size * 0.32f, center.Y + size * 0.04f);
        var midCenter = new Vector2(center.X + size * 0.04f, center.Y + size * 0.04f);
        var midRight = new Vector2(center.X + size * 0.32f, center.Y - size * 0.04f);
        var midInner = new Vector2(center.X - size * 0.04f, center.Y - size * 0.04f);
        var bot = new Vector2(center.X - size * 0.10f, center.Y + size * 0.46f);

        draw.AddTriangleFilled(top, midCenter, midLeft, col);
        draw.AddTriangleFilled(midInner, midRight, bot, col);
    }

    private static void DrawSnowflakeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var armR = size * 0.43f;
        var branchStart = size * 0.25f;
        var branchLen = size * 0.14f;
        var lineT = MathF.Max(1.4f, size * 0.085f);

        for (var i = 0; i < 6; i++)
        {
            var angle = -MathF.PI * 0.5f + i * (MathF.PI / 3f);
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            draw.AddLine(center, center + dir * armR, col, lineT);

            var pivot = center + dir * branchStart;
            var leftAngle = angle - 0.72f;
            var rightAngle = angle + 0.72f;
            draw.AddLine(
                pivot,
                pivot + new Vector2(MathF.Cos(leftAngle), MathF.Sin(leftAngle)) * branchLen,
                col,
                lineT * 0.8f
            );
            draw.AddLine(
                pivot,
                pivot + new Vector2(MathF.Cos(rightAngle), MathF.Sin(rightAngle)) * branchLen,
                col,
                lineT * 0.8f
            );
        }

        draw.AddCircleFilled(center, size * 0.09f, col, 14);
    }

    private static void DrawDropletIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var baseCenter = new Vector2(center.X, center.Y + size * 0.13f);
        var baseR = size * 0.30f;
        var tip = new Vector2(center.X, center.Y - size * 0.44f);
        draw.AddCircleFilled(baseCenter, baseR, col, 26);
        draw.AddTriangleFilled(
            new Vector2(baseCenter.X - baseR * 0.94f, baseCenter.Y - baseR * 0.22f),
            new Vector2(baseCenter.X + baseR * 0.94f, baseCenter.Y - baseR * 0.22f),
            tip,
            col
        );

        var shineT = MathF.Max(1.3f, size * 0.075f);
        draw.AddLine(
            new Vector2(center.X - baseR * 0.42f, baseCenter.Y + baseR * 0.08f),
            new Vector2(center.X - baseR * 0.18f, baseCenter.Y + baseR * 0.42f),
            bgCol,
            shineT
        );
    }

    private static void DrawLeafIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var tip = center + new Vector2(size * 0.38f, -size * 0.38f);
        var basePt = center + new Vector2(-size * 0.28f, size * 0.28f);
        var leftArc = center + new Vector2(-size * 0.26f, -size * 0.22f);
        var rightArc = center + new Vector2(size * 0.22f, size * 0.26f);

        draw.AddQuadFilled(tip, rightArc, basePt, leftArc, col);
        draw.AddCircleFilled(center + new Vector2(-size * 0.04f, size * 0.04f), size * 0.27f, col, 22);

        var stemT = MathF.Max(1.5f, size * 0.085f);
        draw.AddLine(basePt, center + new Vector2(-size * 0.42f, size * 0.42f), col, stemT);
        draw.AddLine(
            basePt + new Vector2(size * 0.06f, -size * 0.06f),
            center + new Vector2(size * 0.20f, -size * 0.20f),
            bgCol,
            MathF.Max(1.2f, size * 0.06f)
        );
    }

    private static void DrawFlowerIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var ringR = size * 0.24f;
        var petalR = size * 0.185f;
        for (var i = 0; i < 5; i++)
        {
            var angle = -MathF.PI * 0.5f + i * (MathF.Tau / 5f);
            var p = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ringR;
            draw.AddCircleFilled(p, petalR, col, 18);
        }

        draw.AddCircleFilled(center, size * 0.14f, bgCol, 18);
        draw.AddCircleFilled(center, size * 0.065f, col, 14);
    }

    private static void DrawDiamondIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var topY = center.Y - size * 0.36f;
        var midY = center.Y - size * 0.08f;
        var botY = center.Y + size * 0.42f;
        var topHalfW = size * 0.28f;
        var midHalfW = size * 0.45f;

        var tl = new Vector2(center.X - topHalfW, topY);
        var tr = new Vector2(center.X + topHalfW, topY);
        var ml = new Vector2(center.X - midHalfW, midY);
        var mr = new Vector2(center.X + midHalfW, midY);
        var bot = new Vector2(center.X, botY);

        draw.AddQuadFilled(tl, tr, mr, ml, col);
        draw.AddTriangleFilled(ml, mr, bot, col);

        var facetT = MathF.Max(1.1f, size * 0.055f);
        draw.AddLine(ml, mr, bgCol, facetT);
        draw.AddLine(new Vector2(center.X - topHalfW * 0.45f, midY), bot, bgCol, facetT);
        draw.AddLine(new Vector2(center.X + topHalfW * 0.45f, midY), bot, bgCol, facetT);
    }

    private static void DrawBellIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var domeCenter = new Vector2(center.X, center.Y - size * 0.06f);
        var domeR = size * 0.27f;
        draw.AddCircleFilled(new Vector2(center.X, center.Y - size * 0.37f), size * 0.075f, col, 14);
        draw.AddCircleFilled(domeCenter, domeR, col, 24);
        draw.AddQuadFilled(
            new Vector2(center.X - domeR, domeCenter.Y),
            new Vector2(center.X + domeR, domeCenter.Y),
            new Vector2(center.X + size * 0.38f, center.Y + size * 0.25f),
            new Vector2(center.X - size * 0.38f, center.Y + size * 0.25f),
            col
        );
        draw.AddRectFilled(
            new Vector2(center.X - size * 0.40f, center.Y + size * 0.20f),
            new Vector2(center.X + size * 0.40f, center.Y + size * 0.29f),
            col,
            size * 0.045f
        );
        draw.AddCircleFilled(new Vector2(center.X, center.Y + size * 0.35f), size * 0.10f, col, 16);
    }

    private static void DrawKeyIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var bowCenter = new Vector2(center.X - size * 0.22f, center.Y);
        var bowR = size * 0.22f;
        draw.AddCircleFilled(bowCenter, bowR, col, 22);
        draw.AddCircleFilled(bowCenter, bowR * 0.48f, bgCol, 16);

        var shaftT = MathF.Max(1.7f, size * 0.10f);
        var shaftStart = new Vector2(bowCenter.X + bowR * 0.78f, center.Y);
        var shaftEnd = new Vector2(center.X + size * 0.42f, center.Y);
        draw.AddLine(shaftStart, shaftEnd, col, shaftT);

        var toothT = MathF.Max(1.5f, size * 0.09f);
        var t1X = center.X + size * 0.20f;
        var t2X = center.X + size * 0.36f;
        draw.AddLine(new Vector2(t1X, center.Y), new Vector2(t1X, center.Y + size * 0.20f), col, toothT);
        draw.AddLine(new Vector2(t2X, center.Y), new Vector2(t2X, center.Y + size * 0.15f), col, toothT);
    }

    private static void DrawBookIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var halfW = size * 0.43f;
        var topY = center.Y - size * 0.28f;
        var botY = center.Y + size * 0.30f;
        var dip = size * 0.07f;

        draw.AddQuadFilled(
            new Vector2(center.X - halfW, topY),
            new Vector2(center.X - size * 0.02f, topY + dip),
            new Vector2(center.X - size * 0.02f, botY + dip),
            new Vector2(center.X - halfW, botY),
            col
        );
        draw.AddQuadFilled(
            new Vector2(center.X + size * 0.02f, topY + dip),
            new Vector2(center.X + halfW, topY),
            new Vector2(center.X + halfW, botY),
            new Vector2(center.X + size * 0.02f, botY + dip),
            col
        );
        draw.AddLine(
            new Vector2(center.X, topY + dip),
            new Vector2(center.X, botY + dip),
            bgCol,
            MathF.Max(1.3f, size * 0.065f)
        );
    }

    private static void DrawCoffeeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var cupLeft = center.X - size * 0.34f;
        var cupRight = center.X + size * 0.20f;
        var cupTop = center.Y - size * 0.16f;
        var cupBot = center.Y + size * 0.30f;
        draw.AddRectFilled(
            new Vector2(cupLeft, cupTop),
            new Vector2(cupRight, cupBot),
            col,
            size * 0.12f,
            ImDrawFlags.RoundCornersBottom
        );

        var handleR = size * 0.125f;
        var handleT = MathF.Max(1.5f, size * 0.085f);
        draw.AddCircle(new Vector2(cupRight + handleR * 0.45f, center.Y + size * 0.05f), handleR, col, 18, handleT);

        var saucerT = MathF.Max(1.6f, size * 0.085f);
        draw.AddLine(
            new Vector2(center.X - size * 0.38f, center.Y + size * 0.38f),
            new Vector2(center.X + size * 0.30f, center.Y + size * 0.38f),
            col,
            saucerT
        );

        var steamT = MathF.Max(1.3f, size * 0.07f);
        draw.AddLine(
            new Vector2(center.X - size * 0.17f, cupTop - size * 0.08f),
            new Vector2(center.X - size * 0.13f, center.Y - size * 0.40f),
            col,
            steamT
        );
        draw.AddLine(
            new Vector2(center.X + size * 0.03f, cupTop - size * 0.08f),
            new Vector2(center.X + size * 0.07f, center.Y - size * 0.40f),
            col,
            steamT
        );
    }

    private static void DrawGamepadIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var halfW = size * 0.44f;
        var halfH = size * 0.25f;
        draw.AddRectFilled(
            new Vector2(center.X - halfW, center.Y - halfH),
            new Vector2(center.X + halfW, center.Y + halfH),
            col,
            halfH * 0.92f
        );

        var dpadX = center.X - size * 0.21f;
        var dpadArm = size * 0.11f;
        var dpadT = MathF.Max(1.4f, size * 0.075f);
        draw.AddLine(new Vector2(dpadX - dpadArm, center.Y), new Vector2(dpadX + dpadArm, center.Y), bgCol, dpadT);
        draw.AddLine(new Vector2(dpadX, center.Y - dpadArm), new Vector2(dpadX, center.Y + dpadArm), bgCol, dpadT);

        var btnR = MathF.Max(1.3f, size * 0.06f);
        draw.AddCircleFilled(new Vector2(center.X + size * 0.16f, center.Y + size * 0.06f), btnR, bgCol, 12);
        draw.AddCircleFilled(new Vector2(center.X + size * 0.28f, center.Y - size * 0.06f), btnR, bgCol, 12);
    }

    private static void DrawCameraIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var halfW = size * 0.42f;
        var topY = center.Y - size * 0.22f;
        var botY = center.Y + size * 0.34f;
        draw.AddRectFilled(new Vector2(center.X - halfW, topY), new Vector2(center.X + halfW, botY), col, size * 0.11f);
        draw.AddQuadFilled(
            new Vector2(center.X - size * 0.20f, topY + 1f),
            new Vector2(center.X - size * 0.13f, center.Y - size * 0.36f),
            new Vector2(center.X + size * 0.13f, center.Y - size * 0.36f),
            new Vector2(center.X + size * 0.20f, topY + 1f),
            col
        );

        var lensCenter = new Vector2(center.X, center.Y + size * 0.06f);
        draw.AddCircleFilled(lensCenter, size * 0.19f, bgCol, 22);
        draw.AddCircleFilled(lensCenter, size * 0.105f, col, 18);
    }

    private static void DrawAnchorIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var lineT = MathF.Max(1.6f, size * 0.095f);
        var ringCenter = new Vector2(center.X, center.Y - size * 0.31f);
        var ringR = size * 0.11f;
        draw.AddCircleFilled(ringCenter, ringR, col, 18);
        draw.AddCircleFilled(ringCenter, ringR * 0.45f, bgCol, 14);

        var shaftTop = ringCenter.Y + ringR * 0.7f;
        var shaftBot = center.Y + size * 0.38f;
        draw.AddLine(new Vector2(center.X, shaftTop), new Vector2(center.X, shaftBot), col, lineT);
        draw.AddLine(
            new Vector2(center.X - size * 0.20f, center.Y - size * 0.10f),
            new Vector2(center.X + size * 0.20f, center.Y - size * 0.10f),
            col,
            lineT * 0.9f
        );

        var leftTip = new Vector2(center.X - size * 0.36f, center.Y + size * 0.16f);
        var rightTip = new Vector2(center.X + size * 0.36f, center.Y + size * 0.16f);
        var leftMid = new Vector2(center.X - size * 0.22f, center.Y + size * 0.34f);
        var rightMid = new Vector2(center.X + size * 0.22f, center.Y + size * 0.34f);
        draw.AddLine(leftTip, leftMid, col, lineT);
        draw.AddLine(leftMid, new Vector2(center.X, shaftBot), col, lineT);
        draw.AddLine(new Vector2(center.X, shaftBot), rightMid, col, lineT);
        draw.AddLine(rightMid, rightTip, col, lineT);
        draw.AddCircleFilled(leftTip, lineT * 0.65f, col, 12);
        draw.AddCircleFilled(rightTip, lineT * 0.65f, col, 12);
    }

    private static void DrawFeatherIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var tip = center + new Vector2(size * 0.40f, -size * 0.40f);
        var basePt = center + new Vector2(-size * 0.24f, size * 0.24f);
        var dir = Vector2.Normalize(tip - basePt);
        var perp = new Vector2(-dir.Y, dir.X);
        var w = size * 0.21f;

        draw.AddQuadFilled(
            basePt + perp * (w * 0.55f),
            center + dir * (size * 0.24f) + perp * w,
            tip,
            center + dir * (size * 0.16f) - perp * (w * 0.72f),
            col
        );
        draw.AddTriangleFilled(
            basePt + perp * (w * 0.55f),
            basePt - perp * (w * 0.45f),
            center + dir * (size * 0.16f) - perp * (w * 0.72f),
            col
        );

        var quillT = MathF.Max(1.4f, size * 0.08f);
        draw.AddLine(basePt, center + new Vector2(-size * 0.42f, size * 0.42f), col, quillT);
        draw.AddLine(basePt + dir * (size * 0.06f), tip - dir * (size * 0.18f), bgCol, MathF.Max(1.1f, size * 0.055f));
    }

    private static void DrawDiceIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var half = size * 0.37f;
        draw.AddRectFilled(
            new Vector2(center.X - half, center.Y - half),
            new Vector2(center.X + half, center.Y + half),
            col,
            size * 0.14f
        );

        var pipOffset = size * 0.175f;
        var pipR = MathF.Max(1.4f, size * 0.068f);
        draw.AddCircleFilled(center, pipR, bgCol, 12);
        draw.AddCircleFilled(center + new Vector2(-pipOffset, -pipOffset), pipR, bgCol, 12);
        draw.AddCircleFilled(center + new Vector2(pipOffset, -pipOffset), pipR, bgCol, 12);
        draw.AddCircleFilled(center + new Vector2(-pipOffset, pipOffset), pipR, bgCol, 12);
        draw.AddCircleFilled(center + new Vector2(pipOffset, pipOffset), pipR, bgCol, 12);
    }

    private static void DrawPotionIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var bodyCenter = new Vector2(center.X, center.Y + size * 0.14f);
        var bodyR = size * 0.30f;
        draw.AddCircleFilled(bodyCenter, bodyR, col, 26);

        var neckHalfW = size * 0.10f;
        draw.AddRectFilled(
            new Vector2(center.X - neckHalfW, center.Y - size * 0.32f),
            new Vector2(center.X + neckHalfW, bodyCenter.Y - bodyR * 0.55f),
            col
        );
        draw.AddRectFilled(
            new Vector2(center.X - size * 0.15f, center.Y - size * 0.40f),
            new Vector2(center.X + size * 0.15f, center.Y - size * 0.29f),
            col,
            size * 0.045f
        );

        var cutT = MathF.Max(1.3f, size * 0.07f);
        draw.AddLine(
            new Vector2(bodyCenter.X - bodyR * 0.68f, bodyCenter.Y - size * 0.02f),
            new Vector2(bodyCenter.X + bodyR * 0.68f, bodyCenter.Y - size * 0.02f),
            bgCol,
            cutT
        );
        draw.AddCircleFilled(bodyCenter + new Vector2(-bodyR * 0.26f, bodyR * 0.34f), size * 0.05f, bgCol, 12);
    }

    private static void DrawSkullIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var headCenter = new Vector2(center.X, center.Y - size * 0.08f);
        var headR = size * 0.34f;
        draw.AddCircleFilled(headCenter, headR, col, 26);
        draw.AddRectFilled(
            new Vector2(center.X - size * 0.20f, center.Y + size * 0.14f),
            new Vector2(center.X + size * 0.20f, center.Y + size * 0.39f),
            col,
            size * 0.07f
        );

        var eyeR = MathF.Max(1.6f, size * 0.095f);
        var eyeY = center.Y - size * 0.07f;
        var eyeOffset = size * 0.14f;
        draw.AddCircleFilled(new Vector2(center.X - eyeOffset, eyeY), eyeR, bgCol, 14);
        draw.AddCircleFilled(new Vector2(center.X + eyeOffset, eyeY), eyeR, bgCol, 14);

        draw.AddTriangleFilled(
            new Vector2(center.X, center.Y + size * 0.03f),
            new Vector2(center.X + size * 0.055f, center.Y + size * 0.14f),
            new Vector2(center.X - size * 0.055f, center.Y + size * 0.14f),
            bgCol
        );

        var toothT = MathF.Max(1.1f, size * 0.05f);
        draw.AddLine(
            new Vector2(center.X - size * 0.07f, center.Y + size * 0.28f),
            new Vector2(center.X - size * 0.07f, center.Y + size * 0.40f),
            bgCol,
            toothT
        );
        draw.AddLine(
            new Vector2(center.X + size * 0.07f, center.Y + size * 0.28f),
            new Vector2(center.X + size * 0.07f, center.Y + size * 0.40f),
            bgCol,
            toothT
        );
    }

    private static void DrawHourglassIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var barHalfW = size * 0.34f;
        var barH = MathF.Max(1.8f, size * 0.10f);
        var topY = center.Y - size * 0.40f;
        var botY = center.Y + size * 0.40f;

        draw.AddRectFilled(
            new Vector2(center.X - barHalfW, topY),
            new Vector2(center.X + barHalfW, topY + barH),
            col,
            size * 0.04f
        );
        draw.AddRectFilled(
            new Vector2(center.X - barHalfW, botY - barH),
            new Vector2(center.X + barHalfW, botY),
            col,
            size * 0.04f
        );

        var glassHalfW = size * 0.26f;
        draw.AddTriangleFilled(
            new Vector2(center.X - glassHalfW, topY + barH * 0.8f),
            new Vector2(center.X + glassHalfW, topY + barH * 0.8f),
            new Vector2(center.X, center.Y + size * 0.02f),
            col
        );
        draw.AddTriangleFilled(
            new Vector2(center.X, center.Y - size * 0.02f),
            new Vector2(center.X + glassHalfW, botY - barH * 0.8f),
            new Vector2(center.X - glassHalfW, botY - barH * 0.8f),
            col
        );

        draw.AddTriangleFilled(
            new Vector2(center.X - glassHalfW * 0.50f, topY + barH + size * 0.04f),
            new Vector2(center.X + glassHalfW * 0.50f, topY + barH + size * 0.04f),
            new Vector2(center.X, center.Y - size * 0.08f),
            bgCol
        );
    }

    private static void DrawCompassIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var r = size * 0.42f;
        var ringT = MathF.Max(1.5f, size * 0.095f);
        draw.AddCircle(center, r, col, 28, ringT);

        var nTip = center + new Vector2(size * 0.25f, -size * 0.25f);
        var sTip = center + new Vector2(-size * 0.25f, size * 0.25f);
        var side1 = center + new Vector2(-size * 0.11f, -size * 0.11f);
        var side2 = center + new Vector2(size * 0.11f, size * 0.11f);
        draw.AddTriangleFilled(nTip, side2, side1, col);
        draw.AddTriangleFilled(sTip, side1, side2, col);
        draw.AddCircleFilled(center, MathF.Max(1.4f, size * 0.065f), bgCol, 14);
    }

    private static void DrawGiftIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var lidHalfW = size * 0.40f;
        var lidTopY = center.Y - size * 0.16f;
        var lidBotY = center.Y + size * 0.01f;
        var boxHalfW = size * 0.35f;
        var boxBotY = center.Y + size * 0.39f;

        draw.AddRectFilled(
            new Vector2(center.X - lidHalfW, lidTopY),
            new Vector2(center.X + lidHalfW, lidBotY),
            col,
            size * 0.06f
        );
        draw.AddRectFilled(
            new Vector2(center.X - boxHalfW, lidBotY - 1f),
            new Vector2(center.X + boxHalfW, boxBotY),
            col,
            size * 0.07f,
            ImDrawFlags.RoundCornersBottom
        );

        var bowR = size * 0.115f;
        var bowT = MathF.Max(1.4f, size * 0.08f);
        draw.AddCircle(new Vector2(center.X - bowR * 1.05f, lidTopY - bowR * 0.72f), bowR, col, 16, bowT);
        draw.AddCircle(new Vector2(center.X + bowR * 1.05f, lidTopY - bowR * 0.72f), bowR, col, 16, bowT);

        var cutT = MathF.Max(1.4f, size * 0.08f);
        draw.AddLine(new Vector2(center.X, lidTopY - 0.5f), new Vector2(center.X, boxBotY + 0.5f), bgCol, cutT);
        draw.AddLine(
            new Vector2(center.X - lidHalfW, lidBotY),
            new Vector2(center.X + lidHalfW, lidBotY),
            bgCol,
            MathF.Max(1.2f, size * 0.06f)
        );
    }

    private static void DrawCakeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var baseHalfW = size * 0.40f;
        var topY = center.Y - size * 0.02f;
        var botY = center.Y + size * 0.39f;
        draw.AddRectFilled(
            new Vector2(center.X - baseHalfW, topY),
            new Vector2(center.X + baseHalfW, botY),
            col,
            size * 0.08f
        );
        draw.AddLine(
            new Vector2(center.X - baseHalfW, center.Y + size * 0.16f),
            new Vector2(center.X + baseHalfW, center.Y + size * 0.16f),
            bgCol,
            MathF.Max(1.3f, size * 0.07f)
        );

        var candleW = MathF.Max(1.6f, size * 0.085f);
        draw.AddLine(new Vector2(center.X, topY), new Vector2(center.X, center.Y - size * 0.22f), col, candleW);
        draw.AddCircleFilled(new Vector2(center.X, center.Y - size * 0.34f), size * 0.075f, col, 14);
        draw.AddTriangleFilled(
            new Vector2(center.X - size * 0.07f, center.Y - size * 0.35f),
            new Vector2(center.X + size * 0.07f, center.Y - size * 0.35f),
            new Vector2(center.X, center.Y - size * 0.46f),
            col
        );
    }

    private static void DrawCloudIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var botY = center.Y + size * 0.26f;
        draw.AddCircleFilled(new Vector2(center.X - size * 0.21f, center.Y + size * 0.07f), size * 0.19f, col, 20);
        draw.AddCircleFilled(new Vector2(center.X + size * 0.21f, center.Y + size * 0.09f), size * 0.17f, col, 20);
        draw.AddCircleFilled(new Vector2(center.X - size * 0.01f, center.Y - size * 0.07f), size * 0.24f, col, 24);
        draw.AddRectFilled(
            new Vector2(center.X - size * 0.23f, center.Y + size * 0.07f),
            new Vector2(center.X + size * 0.23f, botY),
            col
        );
    }

    private static void DrawUmbrellaIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var canopyR = size * 0.42f;
        var canopyCenter = new Vector2(center.X, center.Y + size * 0.04f);
        draw.AddCircleFilled(canopyCenter, canopyR, col, 28);
        draw.AddRectFilled(
            new Vector2(center.X - canopyR - 1f, canopyCenter.Y),
            new Vector2(center.X + canopyR + 1f, canopyCenter.Y + canopyR + 1f),
            bgCol
        );

        var shaftT = MathF.Max(1.6f, size * 0.09f);
        draw.AddLine(
            new Vector2(center.X, center.Y - size * 0.44f),
            new Vector2(center.X, center.Y + size * 0.34f),
            col,
            shaftT
        );
        var hookR = size * 0.10f;
        draw.AddLine(
            new Vector2(center.X, center.Y + size * 0.33f),
            new Vector2(center.X - hookR, center.Y + size * 0.41f),
            col,
            shaftT
        );
        draw.AddLine(
            new Vector2(center.X - hookR, center.Y + size * 0.41f),
            new Vector2(center.X - hookR * 1.9f, center.Y + size * 0.33f),
            col,
            shaftT
        );
    }

    private static void DrawAxeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var top = center + new Vector2(size * 0.32f, -size * 0.36f);
        var bot = center + new Vector2(-size * 0.34f, size * 0.38f);
        var dir = Vector2.Normalize(top - bot);
        var perp = new Vector2(-dir.Y, dir.X);
        var shaftT = MathF.Max(1.8f, size * 0.105f);
        draw.AddLine(bot, top, col, shaftT);

        var headPivot = top - dir * (size * 0.14f);
        draw.AddQuadFilled(
            headPivot + dir * (size * 0.10f),
            headPivot + dir * (size * 0.24f) + perp * (size * 0.32f),
            headPivot - dir * (size * 0.18f) + perp * (size * 0.30f),
            headPivot - dir * (size * 0.12f),
            col
        );
        draw.AddQuadFilled(
            headPivot + dir * (size * 0.08f),
            headPivot + dir * (size * 0.18f) - perp * (size * 0.24f),
            headPivot - dir * (size * 0.14f) - perp * (size * 0.22f),
            headPivot - dir * (size * 0.10f),
            col
        );
    }

    private static void DrawBowIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var lineT = MathF.Max(1.6f, size * 0.095f);
        var topEnd = center + new Vector2(-size * 0.08f, -size * 0.38f);
        var botEnd = center + new Vector2(size * 0.38f, size * 0.08f);
        var arcMid = center + new Vector2(size * 0.30f, -size * 0.30f);
        var arcQ1 = center + new Vector2(size * 0.14f, -size * 0.39f);
        var arcQ2 = center + new Vector2(size * 0.39f, -size * 0.14f);

        draw.AddLine(topEnd, arcQ1, col, lineT);
        draw.AddLine(arcQ1, arcMid, col, lineT);
        draw.AddLine(arcMid, arcQ2, col, lineT);
        draw.AddLine(arcQ2, botEnd, col, lineT);
        draw.AddLine(topEnd, botEnd, col, MathF.Max(1.1f, size * 0.055f));

        var arrowTail = center + new Vector2(-size * 0.38f, size * 0.38f);
        var arrowTip = center + new Vector2(size * 0.36f, -size * 0.36f);
        draw.AddLine(arrowTail, arrowTip, col, lineT * 0.85f);
        draw.AddTriangleFilled(
            arrowTip + new Vector2(size * 0.04f, -size * 0.04f),
            arrowTip + new Vector2(-size * 0.18f, -size * 0.02f),
            arrowTip + new Vector2(size * 0.02f, size * 0.18f),
            col
        );
    }

    private static void DrawFishIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var bodyCenter = new Vector2(center.X - size * 0.08f, center.Y);
        var nose = new Vector2(center.X - size * 0.44f, center.Y);
        var bodyTop = new Vector2(center.X - size * 0.10f, center.Y - size * 0.27f);
        var bodyBot = new Vector2(center.X - size * 0.10f, center.Y + size * 0.27f);
        var tailPinch = new Vector2(center.X + size * 0.22f, center.Y);

        draw.AddQuadFilled(nose, bodyTop, tailPinch, bodyBot, col);
        draw.AddCircleFilled(bodyCenter, size * 0.22f, col, 22);
        draw.AddTriangleFilled(
            tailPinch - new Vector2(size * 0.04f, 0f),
            new Vector2(center.X + size * 0.44f, center.Y - size * 0.24f),
            new Vector2(center.X + size * 0.44f, center.Y + size * 0.24f),
            col
        );
        draw.AddCircleFilled(
            new Vector2(center.X - size * 0.24f, center.Y - size * 0.05f),
            MathF.Max(1.5f, size * 0.065f),
            bgCol,
            12
        );
    }

    private static void DrawLanternIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var capHalfW = size * 0.18f;
        var topCapY = center.Y - size * 0.34f;
        var botCapY = center.Y + size * 0.26f;
        var lineT = MathF.Max(1.4f, size * 0.075f);

        draw.AddLine(new Vector2(center.X, center.Y - size * 0.45f), new Vector2(center.X, topCapY), col, lineT);
        draw.AddRectFilled(
            new Vector2(center.X - capHalfW, topCapY),
            new Vector2(center.X + capHalfW, topCapY + size * 0.09f),
            col,
            size * 0.03f
        );
        draw.AddRectFilled(
            new Vector2(center.X - capHalfW, botCapY - size * 0.08f),
            new Vector2(center.X + capHalfW, botCapY),
            col,
            size * 0.03f
        );

        var bodyTop = topCapY + size * 0.07f;
        var bodyBot = botCapY - size * 0.06f;
        var bodyHalfW = size * 0.32f;
        draw.AddRectFilled(
            new Vector2(center.X - bodyHalfW, bodyTop),
            new Vector2(center.X + bodyHalfW, bodyBot),
            col,
            size * 0.22f
        );

        var ribT = MathF.Max(1.1f, size * 0.055f);
        draw.AddLine(
            new Vector2(center.X - size * 0.11f, bodyTop + size * 0.03f),
            new Vector2(center.X - size * 0.11f, bodyBot - size * 0.03f),
            bgCol,
            ribT
        );
        draw.AddLine(
            new Vector2(center.X + size * 0.11f, bodyTop + size * 0.03f),
            new Vector2(center.X + size * 0.11f, bodyBot - size * 0.03f),
            bgCol,
            ribT
        );

        draw.AddLine(new Vector2(center.X, botCapY), new Vector2(center.X, center.Y + size * 0.44f), col, lineT);
    }

    private static void DrawRibbonIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var knotCenter = new Vector2(center.X, center.Y - size * 0.06f);
        var wingW = size * 0.42f;
        var wingTopY = knotCenter.Y - size * 0.25f;
        var wingBotY = knotCenter.Y + size * 0.23f;

        draw.AddTriangleFilled(
            knotCenter,
            new Vector2(center.X - wingW, wingTopY),
            new Vector2(center.X - wingW, wingBotY),
            col
        );
        draw.AddTriangleFilled(
            knotCenter,
            new Vector2(center.X + wingW, wingTopY),
            new Vector2(center.X + wingW, wingBotY),
            col
        );
        draw.AddCircleFilled(knotCenter, size * 0.12f, col, 16);

        var tailT = MathF.Max(2.0f, size * 0.115f);
        draw.AddLine(knotCenter, new Vector2(center.X - size * 0.24f, center.Y + size * 0.38f), col, tailT);
        draw.AddLine(knotCenter, new Vector2(center.X + size * 0.24f, center.Y + size * 0.38f), col, tailT);
    }

    private static void DrawGearIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var bodyR = size * 0.30f;
        var outerR = size * 0.43f;
        var toothW = size * 0.14f;
        for (var i = 0; i < 8; i++)
        {
            var angle = i * (MathF.PI / 4f);
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var perp = new Vector2(-dir.Y, dir.X);
            var inner = center + dir * (bodyR * 0.72f);
            var outer = center + dir * outerR;
            draw.AddQuadFilled(
                inner + perp * (toothW * 0.55f),
                outer + perp * (toothW * 0.42f),
                outer - perp * (toothW * 0.42f),
                inner - perp * (toothW * 0.55f),
                col
            );
        }

        draw.AddCircleFilled(center, bodyR, col, 24);
        draw.AddCircleFilled(center, size * 0.135f, bgCol, 18);
    }

    private static void DrawHammerIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var top = center + new Vector2(size * 0.24f, -size * 0.24f);
        var bot = center + new Vector2(-size * 0.38f, size * 0.38f);
        var dir = Vector2.Normalize(top - bot);
        var perp = new Vector2(-dir.Y, dir.X);
        var shaftT = MathF.Max(1.8f, size * 0.11f);
        draw.AddLine(bot, top, col, shaftT);

        var headCenter = top - dir * (size * 0.04f);
        var halfLen = size * 0.26f;
        var halfThick = size * 0.115f;
        draw.AddQuadFilled(
            headCenter - perp * halfLen + dir * halfThick,
            headCenter + perp * halfLen + dir * halfThick,
            headCenter + perp * halfLen - dir * halfThick,
            headCenter - perp * halfLen - dir * halfThick,
            col
        );
    }

    private static void DrawPickaxeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var top = center + new Vector2(size * 0.28f, -size * 0.28f);
        var bot = center + new Vector2(-size * 0.38f, size * 0.38f);
        var dir = Vector2.Normalize(top - bot);
        var perp = new Vector2(-dir.Y, dir.X);
        var shaftT = MathF.Max(1.7f, size * 0.10f);
        draw.AddLine(bot, top, col, shaftT);

        var headPivot = top - dir * (size * 0.07f);
        var tipLeft = headPivot - perp * (size * 0.36f) - dir * (size * 0.16f);
        var tipRight = headPivot + perp * (size * 0.36f) - dir * (size * 0.16f);
        var thickness = dir * (size * 0.11f);
        draw.AddTriangleFilled(headPivot + thickness, headPivot - thickness * 0.35f, tipLeft, col);
        draw.AddTriangleFilled(headPivot + thickness, tipRight, headPivot - thickness * 0.35f, col);
    }

    private static void DrawPaletteIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var r = size * 0.40f;
        draw.AddCircleFilled(center, r, col, 28);
        draw.AddCircleFilled(center + new Vector2(size * 0.18f, size * 0.16f), size * 0.15f, bgCol, 18);

        var dotR = MathF.Max(1.4f, size * 0.068f);
        draw.AddCircleFilled(center + new Vector2(-size * 0.18f, -size * 0.14f), dotR, bgCol, 12);
        draw.AddCircleFilled(center + new Vector2(size * 0.04f, -size * 0.23f), dotR, bgCol, 12);
        draw.AddCircleFilled(center + new Vector2(-size * 0.20f, size * 0.10f), dotR, bgCol, 12);
    }

    private static void DrawRocketIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var tip = center + new Vector2(size * 0.41f, -size * 0.41f);
        var tail = center + new Vector2(-size * 0.20f, size * 0.20f);
        var dir = Vector2.Normalize(tip - tail);
        var perp = new Vector2(-dir.Y, dir.X);
        var halfW = size * 0.17f;
        var shoulder = tip - dir * (size * 0.22f);

        draw.AddTriangleFilled(tip, shoulder + perp * halfW, shoulder - perp * halfW, col);
        draw.AddQuadFilled(
            shoulder + perp * halfW,
            tail + perp * (halfW * 0.78f),
            tail - perp * (halfW * 0.78f),
            shoulder - perp * halfW,
            col
        );

        var finBase = tail + dir * (size * 0.16f);
        draw.AddTriangleFilled(
            finBase + perp * (halfW * 0.75f),
            tail + perp * (size * 0.32f),
            tail - dir * (size * 0.02f) + perp * (halfW * 0.4f),
            col
        );
        draw.AddTriangleFilled(
            finBase - perp * (halfW * 0.75f),
            tail - perp * (size * 0.32f),
            tail - dir * (size * 0.02f) - perp * (halfW * 0.4f),
            col
        );

        draw.AddCircleFilled(center + dir * (size * 0.05f), MathF.Max(1.5f, size * 0.08f), bgCol, 14);
        draw.AddTriangleFilled(
            tail + perp * (halfW * 0.48f),
            tail - perp * (halfW * 0.48f),
            center + new Vector2(-size * 0.41f, size * 0.41f),
            col
        );
    }

    private static void DrawEnvelopeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var halfW = size * 0.43f;
        var halfH = size * 0.29f;
        var tl = new Vector2(center.X - halfW, center.Y - halfH);
        var tr = new Vector2(center.X + halfW, center.Y - halfH);
        var br = new Vector2(center.X + halfW, center.Y + halfH);
        draw.AddRectFilled(tl, br, col, size * 0.08f);

        var flapT = MathF.Max(1.4f, size * 0.075f);
        var apex = new Vector2(center.X, center.Y + size * 0.06f);
        draw.AddLine(tl + new Vector2(size * 0.03f, size * 0.03f), apex, bgCol, flapT);
        draw.AddLine(tr + new Vector2(-size * 0.03f, size * 0.03f), apex, bgCol, flapT);
    }
}
