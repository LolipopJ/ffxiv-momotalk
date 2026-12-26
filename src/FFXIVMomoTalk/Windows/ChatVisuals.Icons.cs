using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public static void Avatar(
        ImDrawListPtr draw,
        IAvatarProvider avatars,
        PlayerIdentity player,
        Vector2 position,
        float size,
        bool dropShadow = false
    )
    {
        var radius = size / 2f;
        var center = position + new Vector2(radius);
        if (dropShadow)
            draw.AddCircleFilled(center + new Vector2(0, 1.5f), radius + 1.5f, Color(Shadow), 36);

        if (avatars.GetTexture(player) is { } texture)
        {
            draw.AddImageRounded(
                texture.Handle,
                position,
                position + new Vector2(size),
                Vector2.Zero,
                Vector2.One,
                uint.MaxValue,
                radius
            );
            return;
        }

        draw.AddCircleFilled(center, radius, Color(AvatarFallbackBg), 32);
        var fg = Color(AvatarFallbackFg);
        draw.AddCircleFilled(center - new Vector2(0, size * 0.14f), size * 0.17f, fg, 24);
        draw.AddRectFilled(
            center + new Vector2(-size * 0.28f, size * 0.06f),
            center + new Vector2(size * 0.28f, size * 0.34f),
            fg,
            size * 0.15f
        );
    }

    public static void DrawGroupsIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        // Side silhouettes
        var sideOffsetX = size * 0.31f;
        var sideHeadR = size * 0.145f;
        var sideHeadY = center.Y - size * 0.13f;
        var sideBodyTop = center.Y + size * 0.06f;
        var sideBodyBottom = center.Y + size * 0.34f;
        var sideHalfW = size * 0.20f;

        draw.AddCircleFilled(new Vector2(center.X - sideOffsetX, sideHeadY), sideHeadR, col, 18);
        draw.AddRectFilled(
            new Vector2(center.X - sideOffsetX - sideHalfW, sideBodyTop),
            new Vector2(center.X - sideOffsetX + sideHalfW, sideBodyBottom),
            col,
            sideHalfW * 0.7f,
            ImDrawFlags.RoundCornersTop
        );

        draw.AddCircleFilled(new Vector2(center.X + sideOffsetX, sideHeadY), sideHeadR, col, 18);
        draw.AddRectFilled(
            new Vector2(center.X + sideOffsetX - sideHalfW, sideBodyTop),
            new Vector2(center.X + sideOffsetX + sideHalfW, sideBodyBottom),
            col,
            sideHalfW * 0.7f,
            ImDrawFlags.RoundCornersTop
        );

        // Background cutout around foreground center silhouette so figures separate cleanly
        var gap = MathF.Max(1.2f, size * 0.065f);
        var mainHeadCenter = new Vector2(center.X, center.Y - size * 0.21f);
        var mainHeadR = size * 0.18f;
        var mainHalfW = size * 0.27f;
        var mainBodyTop = center.Y + size * 0.02f;
        var mainBodyBottom = center.Y + size * 0.38f;

        draw.AddCircleFilled(mainHeadCenter, mainHeadR + gap, bgCol, 22);
        draw.AddRectFilled(
            new Vector2(center.X - mainHalfW - gap, mainBodyTop - gap),
            new Vector2(center.X + mainHalfW + gap, mainBodyBottom),
            bgCol,
            (mainHalfW + gap) * 0.7f,
            ImDrawFlags.RoundCornersTop
        );

        // Center foreground silhouette
        draw.AddCircleFilled(mainHeadCenter, mainHeadR, col, 20);
        draw.AddRectFilled(
            new Vector2(center.X - mainHalfW, mainBodyTop),
            new Vector2(center.X + mainHalfW, mainBodyBottom),
            col,
            mainHalfW * 0.7f,
            ImDrawFlags.RoundCornersTop
        );
    }

    public static void DrawContactsIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var headRadius = size * 0.22f;
        draw.AddCircleFilled(center + new Vector2(0, -size * 0.20f), headRadius, col, 24);
        var bodyTop = center.Y + size * 0.06f;
        var bodyBottom = center.Y + size * 0.42f;
        var halfWidth = size * 0.36f;
        draw.AddRectFilled(
            new Vector2(center.X - halfWidth, bodyTop),
            new Vector2(center.X + halfWidth, bodyBottom),
            col,
            halfWidth * 0.65f,
            ImDrawFlags.RoundCornersTop
        );
    }

    public static void DrawChatIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint dotCol)
    {
        var halfW = size * 0.44f;
        var halfH = size * 0.32f;
        var topLeft = center + new Vector2(-halfW, -halfH - size * 0.05f);
        var bottomRight = center + new Vector2(halfW, halfH - size * 0.05f);
        draw.AddRectFilled(topLeft, bottomRight, col, size * 0.14f);
        draw.AddTriangleFilled(
            new Vector2(center.X - halfW * 0.55f, bottomRight.Y - 1f),
            new Vector2(center.X - halfW * 0.10f, bottomRight.Y - 1f),
            new Vector2(center.X - halfW * 0.58f, bottomRight.Y + size * 0.20f),
            col
        );

        var dotR = MathF.Max(1.4f, size * 0.065f);
        var dotY = (topLeft.Y + bottomRight.Y) * 0.5f;
        var spacing = size * 0.20f;
        draw.AddCircleFilled(new Vector2(center.X - spacing, dotY), dotR, dotCol, 12);
        draw.AddCircleFilled(new Vector2(center.X, dotY), dotR, dotCol, 12);
        draw.AddCircleFilled(new Vector2(center.X + spacing, dotY), dotR, dotCol, 12);
    }

    public static void DrawSearchIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, float thickness)
    {
        var r = size * 0.30f;
        var circleCenter = center + new Vector2(-size * 0.08f, -size * 0.08f);
        draw.AddCircle(circleCenter, r, col, 20, thickness);
        var dir = Vector2.Normalize(new Vector2(1f, 1f));
        draw.AddLine(
            circleCenter + dir * (r * 0.92f),
            center + new Vector2(size * 0.38f, size * 0.38f),
            col,
            thickness
        );
    }

    public static void DrawCloseIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, float thickness)
    {
        var half = size * 0.32f;
        draw.AddLine(center + new Vector2(-half, -half), center + new Vector2(half, half), col, thickness);
        draw.AddLine(center + new Vector2(half, -half), center + new Vector2(-half, half), col, thickness);
    }

    public static void DrawCollapseIcon(
        ImDrawListPtr draw,
        Vector2 center,
        float size,
        uint col,
        float thickness,
        float collapseProgress
    )
    {
        var angle = Math.Clamp(collapseProgress, 0f, 1f) * MathF.PI;
        var cos = MathF.Cos(angle);
        var sin = MathF.Sin(angle);
        var dx = size * 0.36f;
        var dy = size * 0.20f;

        Vector2 Rotate(float x, float y) => new(center.X + x * cos - y * sin, center.Y + x * sin + y * cos);

        var left = Rotate(-dx, dy);
        var tip = Rotate(0f, -dy);
        var right = Rotate(dx, dy);
        draw.AddLine(left, tip, col, thickness);
        draw.AddLine(tip, right, col, thickness);
        draw.AddCircleFilled(tip, thickness * 0.48f, col, 8);
    }

    public static void DrawSettingsIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var ringRadius = size * 0.25f;
        var ringThickness = MathF.Max(1.8f, size * 0.13f);
        var toothInner = ringRadius + ringThickness * 0.30f;
        var toothOuter = size * 0.44f;
        var toothWidth = MathF.Max(2.2f, size * 0.16f);

        for (var i = 0; i < 6; i++)
        {
            var angle = i * (MathF.PI / 3f);
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            draw.AddLine(center + dir * toothInner, center + dir * toothOuter, col, toothWidth);
        }

        draw.AddCircle(center, ringRadius, col, 24, ringThickness);
    }

    public static void DrawBackIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, float thickness)
    {
        var dx = size * 0.18f;
        var dy = size * 0.30f;
        draw.AddLine(center + new Vector2(dx, -dy), center + new Vector2(-dx, 0), col, thickness);
        draw.AddLine(center + new Vector2(-dx, 0), center + new Vector2(dx, dy), col, thickness);
    }

    public static void DrawSendIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var halfW = size * 0.42f;
        var halfH = size * 0.36f;
        var tip = center + new Vector2(halfW, 0);
        var topLeft = center + new Vector2(-halfW, -halfH);
        var bottomLeft = center + new Vector2(-halfW, halfH);
        var innerLeft = center + new Vector2(-halfW * 0.55f, 0);
        draw.AddTriangleFilled(topLeft, tip, innerLeft, col);
        draw.AddTriangleFilled(bottomLeft, innerLeft, tip, col);
    }

    public static void DrawCalendarIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var halfW = size * 0.40f;
        var topY = center.Y - size * 0.34f;
        var bottomY = center.Y + size * 0.42f;
        var leftX = center.X - halfW;
        var rightX = center.X + halfW;
        var headerH = size * 0.24f;
        var thickness = MathF.Max(1.2f, size * 0.11f);
        var rounding = size * 0.12f;

        draw.AddRect(
            new Vector2(leftX, topY),
            new Vector2(rightX, bottomY),
            col,
            rounding,
            ImDrawFlags.None,
            thickness
        );
        draw.AddRectFilled(
            new Vector2(leftX, topY),
            new Vector2(rightX, topY + headerH),
            col,
            rounding,
            ImDrawFlags.RoundCornersTop
        );

        var ringOffsetX = halfW * 0.46f;
        var ringTop = topY - size * 0.12f;
        var ringBottom = topY + size * 0.08f;
        draw.AddLine(
            new Vector2(center.X - ringOffsetX, ringTop),
            new Vector2(center.X - ringOffsetX, ringBottom),
            col,
            thickness
        );
        draw.AddLine(
            new Vector2(center.X + ringOffsetX, ringTop),
            new Vector2(center.X + ringOffsetX, ringBottom),
            col,
            thickness
        );

        var dotSize = MathF.Max(2f, size * 0.16f);
        var dotCenter = new Vector2(center.X, (topY + headerH + bottomY) * 0.5f);
        draw.AddRectFilled(
            dotCenter - new Vector2(dotSize * 0.5f),
            dotCenter + new Vector2(dotSize * 0.5f),
            col,
            dotSize * 0.2f
        );
    }

    public static void DrawCakeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        draw.AddRectFilled(
            new Vector2(center.X - size * 0.38f, center.Y + size * 0.04f),
            new Vector2(center.X + size * 0.38f, center.Y + size * 0.40f),
            col,
            size * 0.08f
        );
        draw.AddRectFilled(
            new Vector2(center.X - size * 0.26f, center.Y - size * 0.14f),
            new Vector2(center.X + size * 0.26f, center.Y + size * 0.06f),
            col,
            size * 0.07f,
            ImDrawFlags.RoundCornersTop
        );
        draw.AddLine(
            new Vector2(center.X - size * 0.44f, center.Y + size * 0.42f),
            new Vector2(center.X + size * 0.44f, center.Y + size * 0.42f),
            col,
            MathF.Max(1.2f, size * 0.09f)
        );
        draw.AddLine(
            new Vector2(center.X, center.Y - size * 0.14f),
            new Vector2(center.X, center.Y - size * 0.30f),
            col,
            MathF.Max(1.3f, size * 0.10f)
        );

        var flameRadius = MathF.Max(1.4f, size * 0.09f);
        var flameCenter = new Vector2(center.X, center.Y - size * 0.38f);
        draw.AddCircleFilled(flameCenter, flameRadius, col, 12);
        draw.AddTriangleFilled(
            flameCenter + new Vector2(-flameRadius * 0.85f, 0f),
            flameCenter + new Vector2(flameRadius * 0.85f, 0f),
            new Vector2(center.X, center.Y - size * 0.49f),
            col
        );
    }

    public static void DrawAiSparkleIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        DrawFourPointStar(draw, center + new Vector2(-size * 0.10f, size * 0.08f), size * 0.36f, col);
        DrawFourPointStar(draw, center + new Vector2(size * 0.28f, -size * 0.26f), size * 0.16f, col);
    }

    public static void DrawHiddenChatsIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var halfLidW = size * 0.44f;
        var lidTop = center.Y - size * 0.34f;
        var lidBottom = center.Y - size * 0.14f;
        draw.AddRectFilled(
            new Vector2(center.X - halfLidW, lidTop),
            new Vector2(center.X + halfLidW, lidBottom),
            col,
            size * 0.08f
        );

        var halfBodyW = size * 0.38f;
        var bodyTop = center.Y - size * 0.08f;
        var bodyBottom = center.Y + size * 0.36f;
        draw.AddRectFilled(
            new Vector2(center.X - halfBodyW, bodyTop),
            new Vector2(center.X + halfBodyW, bodyBottom),
            col,
            size * 0.10f,
            ImDrawFlags.RoundCornersBottom
        );

        var slotHalfW = size * 0.16f;
        var slotHalfH = MathF.Max(1.4f, size * 0.06f);
        var slotCenterY = center.Y + size * 0.11f;
        draw.AddRectFilled(
            new Vector2(center.X - slotHalfW, slotCenterY - slotHalfH),
            new Vector2(center.X + slotHalfW, slotCenterY + slotHalfH),
            bgCol,
            slotHalfH
        );
    }

    public static void DrawRestoreIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, float thickness)
    {
        var halfT = thickness * 0.5f;
        var trayHalfW = size * 0.36f;
        var trayTop = center.Y + size * 0.08f;
        var trayBottom = center.Y + size * 0.34f;

        draw.AddLine(
            new Vector2(center.X - trayHalfW, trayTop),
            new Vector2(center.X - trayHalfW, trayBottom + halfT),
            col,
            thickness
        );
        draw.AddLine(
            new Vector2(center.X - trayHalfW - halfT, trayBottom),
            new Vector2(center.X + trayHalfW + halfT, trayBottom),
            col,
            thickness
        );
        draw.AddLine(
            new Vector2(center.X + trayHalfW, trayBottom + halfT),
            new Vector2(center.X + trayHalfW, trayTop),
            col,
            thickness
        );

        var arrowTip = new Vector2(center.X, center.Y - size * 0.34f);
        var arrowBottom = center.Y + size * 0.14f;
        var headSpan = size * 0.22f;

        draw.AddLine(new Vector2(center.X, arrowBottom), new Vector2(center.X, arrowTip.Y), col, thickness);
        draw.AddLine(arrowTip + new Vector2(-headSpan, headSpan), arrowTip, col, thickness);
        draw.AddLine(arrowTip + new Vector2(headSpan, headSpan), arrowTip, col, thickness);
        draw.AddCircleFilled(arrowTip, thickness * 0.45f, col, 8);
    }

    public static void DrawGitHubIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var r = size * 0.46f;
        draw.AddCircleFilled(center, r, col, 28);

        // Cat head silhouette
        var headHalfW = r * 0.54f;
        var headHalfH = r * 0.40f;
        var headCenter = new Vector2(center.X, center.Y - r * 0.06f);
        draw.AddRectFilled(
            headCenter - new Vector2(headHalfW, headHalfH),
            headCenter + new Vector2(headHalfW, headHalfH),
            bgCol,
            r * 0.38f
        );

        // Pointed ears
        draw.AddTriangleFilled(
            center + new Vector2(-r * 0.46f, -r * 0.20f),
            center + new Vector2(-r * 0.42f, -r * 0.60f),
            center + new Vector2(-r * 0.12f, -r * 0.38f),
            bgCol
        );
        draw.AddTriangleFilled(
            center + new Vector2(r * 0.46f, -r * 0.20f),
            center + new Vector2(r * 0.42f, -r * 0.60f),
            center + new Vector2(r * 0.12f, -r * 0.38f),
            bgCol
        );

        // Neck & torso extending to bottom rim
        draw.AddRectFilled(
            center + new Vector2(-r * 0.24f, r * 0.24f),
            center + new Vector2(r * 0.24f, r * 1.00f),
            bgCol,
            r * 0.18f,
            ImDrawFlags.RoundCornersTop
        );

        // Curled tail on bottom-left
        var tailThickness = MathF.Max(1.5f, r * 0.16f);
        var tailTip = center + new Vector2(-r * 0.62f, r * 0.44f);
        draw.AddBezierCubic(
            center + new Vector2(-r * 0.22f, r * 0.64f),
            center + new Vector2(-r * 0.46f, r * 0.68f),
            center + new Vector2(-r * 0.46f, r * 0.42f),
            tailTip,
            bgCol,
            tailThickness,
            12
        );
        draw.AddCircleFilled(tailTip, tailThickness * 0.48f, bgCol, 8);
    }

    private static void DrawFourPointStar(ImDrawListPtr draw, Vector2 center, float outerRadius, uint col)
    {
        var innerRadius = outerRadius * 0.28f;
        var top = center + new Vector2(0, -outerRadius);
        var right = center + new Vector2(outerRadius, 0);
        var bottom = center + new Vector2(0, outerRadius);
        var left = center + new Vector2(-outerRadius, 0);
        var ne = center + new Vector2(innerRadius, -innerRadius);
        var se = center + new Vector2(innerRadius, innerRadius);
        var sw = center + new Vector2(-innerRadius, innerRadius);
        var nw = center + new Vector2(-innerRadius, -innerRadius);

        draw.AddQuadFilled(ne, se, sw, nw, col);
        draw.AddTriangleFilled(top, ne, nw, col);
        draw.AddTriangleFilled(right, se, ne, col);
        draw.AddTriangleFilled(bottom, sw, se, col);
        draw.AddTriangleFilled(left, nw, sw, col);
    }

    public static void DrawContextMenuIcon(
        ImDrawListPtr draw,
        ContextMenuIcon icon,
        Vector2 center,
        float size,
        uint col,
        uint bgCol
    )
    {
        switch (icon)
        {
            case ContextMenuIcon.Lodestone:
            {
                var halfW = size * 0.36f;
                var halfH = size * 0.42f;
                var stroke = MathF.Max(1.2f, size * 0.10f);
                draw.AddRect(
                    center - new Vector2(halfW, halfH),
                    center + new Vector2(halfW, halfH),
                    col,
                    size * 0.12f,
                    ImDrawFlags.None,
                    stroke
                );
                draw.AddCircleFilled(center + new Vector2(0f, -size * 0.12f), size * 0.13f, col, 14);
                draw.AddRectFilled(
                    center + new Vector2(-size * 0.20f, size * 0.06f),
                    center + new Vector2(size * 0.20f, size * 0.24f),
                    col,
                    size * 0.10f,
                    ImDrawFlags.RoundCornersTop
                );
                break;
            }
            case ContextMenuIcon.Tomestone:
            {
                var stroke = MathF.Max(1.2f, size * 0.10f);
                var boxLeft = center.X - size * 0.40f;
                var boxBottom = center.Y + size * 0.38f;
                var boxTop = center.Y - size * 0.18f;
                var boxRight = center.X + size * 0.16f;
                draw.AddLine(new Vector2(boxRight - size * 0.16f, boxTop), new Vector2(boxLeft, boxTop), col, stroke);
                draw.AddLine(new Vector2(boxLeft, boxTop), new Vector2(boxLeft, boxBottom), col, stroke);
                draw.AddLine(new Vector2(boxLeft, boxBottom), new Vector2(boxRight, boxBottom), col, stroke);
                draw.AddLine(
                    new Vector2(boxRight, boxBottom),
                    new Vector2(boxRight, boxTop + size * 0.16f),
                    col,
                    stroke
                );

                var tip = center + new Vector2(size * 0.40f, -size * 0.38f);
                var start = center + new Vector2(-size * 0.08f, size * 0.10f);
                draw.AddLine(start, tip, col, stroke);
                draw.AddLine(tip, tip + new Vector2(-size * 0.28f, 0f), col, stroke);
                draw.AddLine(tip, tip + new Vector2(0f, size * 0.28f), col, stroke);
                break;
            }
            case ContextMenuIcon.FFLogs:
            {
                var baseY = center.Y + size * 0.38f;
                var barW = size * 0.20f;
                var gap = size * 0.09f;
                var totalW = barW * 3f + gap * 2f;
                var startX = center.X - totalW * 0.5f;
                draw.AddRectFilled(
                    new Vector2(startX, baseY - size * 0.48f),
                    new Vector2(startX + barW, baseY),
                    col,
                    size * 0.04f,
                    ImDrawFlags.RoundCornersTop
                );
                draw.AddRectFilled(
                    new Vector2(startX + barW + gap, baseY - size * 0.78f),
                    new Vector2(startX + barW * 2f + gap, baseY),
                    col,
                    size * 0.04f,
                    ImDrawFlags.RoundCornersTop
                );
                draw.AddRectFilled(
                    new Vector2(startX + (barW + gap) * 2f, baseY - size * 0.32f),
                    new Vector2(startX + totalW, baseY),
                    col,
                    size * 0.04f,
                    ImDrawFlags.RoundCornersTop
                );
                break;
            }
            case ContextMenuIcon.WorldTravel:
            {
                var r = size * 0.41f;
                var stroke = MathF.Max(1.1f, size * 0.095f);
                draw.AddCircle(center, r, col, 22, stroke);
                draw.AddLine(
                    new Vector2(center.X - r, center.Y),
                    new Vector2(center.X + r, center.Y),
                    col,
                    stroke * 0.85f
                );
                draw.AddLine(
                    new Vector2(center.X, center.Y - r),
                    new Vector2(center.X, center.Y + r),
                    col,
                    stroke * 0.85f
                );
                var merOff = r * 0.46f;
                draw.AddBezierCubic(
                    new Vector2(center.X, center.Y - r),
                    new Vector2(center.X - merOff, center.Y - r * 0.45f),
                    new Vector2(center.X - merOff, center.Y + r * 0.45f),
                    new Vector2(center.X, center.Y + r),
                    col,
                    stroke * 0.8f,
                    12
                );
                draw.AddBezierCubic(
                    new Vector2(center.X, center.Y - r),
                    new Vector2(center.X + merOff, center.Y - r * 0.45f),
                    new Vector2(center.X + merOff, center.Y + r * 0.45f),
                    new Vector2(center.X, center.Y + r),
                    col,
                    stroke * 0.8f,
                    12
                );
                break;
            }
            case ContextMenuIcon.House:
                DrawHomeIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.Apartment:
            {
                var halfW = size * 0.30f;
                var topY = center.Y - size * 0.40f;
                var botY = center.Y + size * 0.40f;
                draw.AddRectFilled(
                    new Vector2(center.X - halfW, topY),
                    new Vector2(center.X + halfW, botY),
                    col,
                    size * 0.06f,
                    ImDrawFlags.RoundCornersTop
                );
                var winW = MathF.Max(1.6f, size * 0.13f);
                var winH = MathF.Max(1.6f, size * 0.11f);
                var colOff = size * 0.13f;
                for (var row = 0; row < 3; row++)
                {
                    var y = topY + size * (0.14f + row * 0.22f);
                    draw.AddRectFilled(
                        new Vector2(center.X - colOff - winW * 0.5f, y),
                        new Vector2(center.X - colOff + winW * 0.5f, y + winH),
                        bgCol
                    );
                    draw.AddRectFilled(
                        new Vector2(center.X + colOff - winW * 0.5f, y),
                        new Vector2(center.X + colOff + winW * 0.5f, y + winH),
                        bgCol
                    );
                }
                break;
            }
            case ContextMenuIcon.FreeCompany:
                DrawFlagIcon(draw, center, size, col);
                break;
        }
    }

    public static void DrawPluginStatusIcon(ImDrawListPtr draw, Vector2 center, float size, bool loaded, float alpha)
    {
        var r = size * 0.46f;
        var stroke = MathF.Max(1.4f, size * 0.13f);
        if (loaded)
        {
            draw.AddCircleFilled(center, r, Color(ScaleAlpha(MatchSuccessText, alpha)), 20);
            var fg = Color(ScaleAlpha(White, alpha));
            draw.AddLine(
                center + new Vector2(-r * 0.46f, r * 0.02f),
                center + new Vector2(-r * 0.10f, r * 0.38f),
                fg,
                stroke
            );
            draw.AddLine(
                center + new Vector2(-r * 0.10f, r * 0.38f),
                center + new Vector2(r * 0.48f, -r * 0.32f),
                fg,
                stroke
            );
        }
        else
        {
            draw.AddCircleFilled(center, r, Color(ScaleAlpha(SystemBg, alpha)), 20);
            var border = Color(ScaleAlpha(SystemText, alpha));
            draw.AddCircle(center, r, border, 20, MathF.Max(1.1f, size * 0.09f));
            var arm = r * 0.36f;
            draw.AddLine(center + new Vector2(-arm, -arm), center + new Vector2(arm, arm), border, stroke * 0.9f);
            draw.AddLine(center + new Vector2(arm, -arm), center + new Vector2(-arm, arm), border, stroke * 0.9f);
        }
    }
}

internal enum ContextMenuIcon
{
    None,
    Lodestone,
    Tomestone,
    FFLogs,
    WorldTravel,
    House,
    Apartment,
    FreeCompany,
}
