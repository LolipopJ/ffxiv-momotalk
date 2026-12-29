using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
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
            case ContextMenuIcon.OpenChat:
                DrawChatIcon(draw, center, size * 0.96f, col, bgCol);
                break;
            case ContextMenuIcon.ViewProfile:
                DrawContactsIcon(draw, center, size * 0.92f, col);
                break;
            case ContextMenuIcon.ViewGroupProfile:
                DrawGroupsIcon(draw, center, size * 1.02f, col, bgCol);
                break;
            case ContextMenuIcon.Pin:
                DrawPinIcon(draw, center, size, col, bgCol, crossed: false);
                break;
            case ContextMenuIcon.Unpin:
                DrawPinIcon(draw, center, size, col, bgCol, crossed: true);
                break;
            case ContextMenuIcon.Rename:
                DrawPencilIcon(draw, center, size, col);
                break;
            case ContextMenuIcon.Archive:
                DrawHiddenChatsIcon(draw, center, size * 0.96f, col, bgCol);
                break;
            case ContextMenuIcon.Hide:
                DrawEyeOffIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.Close:
                DrawCloseIcon(draw, center, size * 0.86f, col, MathF.Max(1.35f, size * 0.115f));
                break;
            case ContextMenuIcon.Restore:
                DrawRestoreIcon(draw, center, size * 0.96f, col, MathF.Max(1.3f, size * 0.105f));
                break;
            case ContextMenuIcon.Delete:
                DrawTrashIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.Filter:
                DrawFilterIcon(draw, center, size, col, bgCol, crossed: false);
                break;
            case ContextMenuIcon.ClearFilter:
                DrawFilterIcon(draw, center, size, col, bgCol, crossed: true);
                break;
            case ContextMenuIcon.Copy:
                DrawCopyIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.CopyDetails:
                DrawCopyDetailsIcon(draw, center, size, col);
                break;
            case ContextMenuIcon.CopyTranslation:
                DrawCopyTranslationIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.Translate:
                DrawTranslateIcon(draw, center, size, col);
                break;
            case ContextMenuIcon.AiTranslate:
                DrawAiSparkleIcon(draw, center, size * 1.04f, col);
                break;
            case ContextMenuIcon.Language:
            case ContextMenuIcon.WorldTravel:
                DrawGlobeIcon(draw, center, size, col);
                break;
            case ContextMenuIcon.Lodestone:
                DrawLodestoneMenuIcon(draw, center, size, col);
                break;
            case ContextMenuIcon.Tomestone:
                DrawTomestoneMenuIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.FFLogs:
                DrawFFLogsMenuIcon(draw, center, size, col);
                break;
            case ContextMenuIcon.House:
                DrawHomeIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.Apartment:
                DrawApartmentMenuIcon(draw, center, size, col, bgCol);
                break;
            case ContextMenuIcon.FreeCompany:
                DrawFlagIcon(draw, center, size, col);
                break;
            case ContextMenuIcon.DiscordSync:
                DrawDiscordSyncIcon(draw, center, size, col, bgCol);
                break;
        }
    }

    private static void DrawDiagonalSlash(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var start = center + new Vector2(-size * 0.42f, -size * 0.42f);
        var end = center + new Vector2(size * 0.42f, size * 0.42f);
        draw.AddLine(start, end, bgCol, MathF.Max(2.8f, size * 0.22f));
        draw.AddLine(start, end, col, MathF.Max(1.25f, size * 0.095f));
    }

    private static void DrawPinIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol, bool crossed)
    {
        var dir = Vector2.Normalize(new Vector2(1f, -1f));
        var perp = new Vector2(-dir.Y, dir.X);
        Vector2 P(float along, float across) => center + dir * (along * size) + perp * (across * size);

        var stroke = MathF.Max(1.2f, size * 0.09f);
        var barStroke = MathF.Max(1.6f, size * 0.115f);
        draw.AddLine(P(-0.14f, 0f), P(-0.44f, 0f), col, stroke);
        draw.AddLine(P(-0.14f, -0.24f), P(-0.14f, 0.24f), col, barStroke);
        draw.AddQuadFilled(P(-0.12f, -0.14f), P(-0.12f, 0.14f), P(0.22f, 0.10f), P(0.22f, -0.10f), col);
        draw.AddLine(P(0.24f, -0.19f), P(0.24f, 0.19f), col, barStroke);

        if (crossed)
            DrawDiagonalSlash(draw, center, size, col, bgCol);
    }

    private static void DrawPencilIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var dir = Vector2.Normalize(new Vector2(1f, -1f));
        var perp = new Vector2(-dir.Y, dir.X);
        Vector2 P(float along, float across) => center + dir * (along * size) + perp * (across * size);

        draw.AddTriangleFilled(P(-0.44f, 0f), P(-0.22f, -0.12f), P(-0.22f, 0.12f), col);
        draw.AddQuadFilled(P(-0.18f, -0.12f), P(-0.18f, 0.12f), P(0.20f, 0.12f), P(0.20f, -0.12f), col);
        draw.AddQuadFilled(P(0.26f, -0.12f), P(0.26f, 0.12f), P(0.41f, 0.12f), P(0.41f, -0.12f), col);
    }

    private static void DrawEyeOffIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var stroke = MathF.Max(1.15f, size * 0.09f);
        var left = center + new Vector2(-size * 0.44f, 0f);
        var right = center + new Vector2(size * 0.44f, 0f);
        draw.AddBezierCubic(
            left,
            center + new Vector2(-size * 0.20f, -size * 0.32f),
            center + new Vector2(size * 0.20f, -size * 0.32f),
            right,
            col,
            stroke,
            12
        );
        draw.AddBezierCubic(
            left,
            center + new Vector2(-size * 0.20f, size * 0.32f),
            center + new Vector2(size * 0.20f, size * 0.32f),
            right,
            col,
            stroke,
            12
        );
        draw.AddCircleFilled(center, size * 0.135f, col, 16);
        DrawDiagonalSlash(draw, center, size, col, bgCol);
    }

    private static void DrawTrashIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var handleStroke = MathF.Max(1.1f, size * 0.085f);
        draw.AddRect(
            center + new Vector2(-size * 0.15f, -size * 0.42f),
            center + new Vector2(size * 0.15f, -size * 0.28f),
            col,
            size * 0.06f,
            ImDrawFlags.RoundCornersTop,
            handleStroke
        );
        draw.AddRectFilled(
            center + new Vector2(-size * 0.40f, -size * 0.28f),
            center + new Vector2(size * 0.40f, -size * 0.17f),
            col,
            size * 0.04f
        );
        draw.AddRectFilled(
            center + new Vector2(-size * 0.30f, -size * 0.13f),
            center + new Vector2(size * 0.30f, size * 0.42f),
            col,
            size * 0.09f,
            ImDrawFlags.RoundCornersBottom
        );

        var fluteStroke = MathF.Max(1.1f, size * 0.08f);
        var fluteOffset = size * 0.11f;
        draw.AddLine(
            center + new Vector2(-fluteOffset, -size * 0.02f),
            center + new Vector2(-fluteOffset, size * 0.30f),
            bgCol,
            fluteStroke
        );
        draw.AddLine(
            center + new Vector2(fluteOffset, -size * 0.02f),
            center + new Vector2(fluteOffset, size * 0.30f),
            bgCol,
            fluteStroke
        );
    }

    private static void DrawFilterIcon(
        ImDrawListPtr draw,
        Vector2 center,
        float size,
        uint col,
        uint bgCol,
        bool crossed
    )
    {
        draw.AddQuadFilled(
            center + new Vector2(-size * 0.42f, -size * 0.36f),
            center + new Vector2(size * 0.42f, -size * 0.36f),
            center + new Vector2(size * 0.12f, size * 0.02f),
            center + new Vector2(-size * 0.12f, size * 0.02f),
            col
        );
        draw.AddQuadFilled(
            center + new Vector2(-size * 0.11f, 0f),
            center + new Vector2(size * 0.11f, 0f),
            center + new Vector2(size * 0.11f, size * 0.24f),
            center + new Vector2(-size * 0.11f, size * 0.40f),
            col
        );

        if (crossed)
            DrawDiagonalSlash(draw, center, size, col, bgCol);
    }

    private static void DrawCopyIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var stroke = MathF.Max(1.15f, size * 0.09f);
        var rounding = size * 0.09f;
        draw.AddRect(
            center + new Vector2(-size * 0.36f, -size * 0.42f),
            center + new Vector2(size * 0.16f, size * 0.18f),
            col,
            rounding,
            ImDrawFlags.None,
            stroke
        );

        var frontMin = center + new Vector2(-size * 0.14f, -size * 0.18f);
        var frontMax = center + new Vector2(size * 0.38f, size * 0.42f);
        draw.AddRectFilled(frontMin, frontMax, bgCol, rounding);
        draw.AddRect(frontMin, frontMax, col, rounding, ImDrawFlags.None, stroke);
    }

    private static void DrawCopyDetailsIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var stroke = MathF.Max(1.15f, size * 0.09f);
        draw.AddRect(
            center + new Vector2(-size * 0.34f, -size * 0.42f),
            center + new Vector2(size * 0.34f, size * 0.42f),
            col,
            size * 0.10f,
            ImDrawFlags.None,
            stroke
        );
        var lineStroke = MathF.Max(1.05f, size * 0.08f);
        draw.AddLine(
            center + new Vector2(-size * 0.18f, -size * 0.18f),
            center + new Vector2(size * 0.18f, -size * 0.18f),
            col,
            lineStroke
        );
        draw.AddLine(center + new Vector2(-size * 0.18f, 0f), center + new Vector2(size * 0.18f, 0f), col, lineStroke);
        draw.AddLine(
            center + new Vector2(-size * 0.18f, size * 0.18f),
            center + new Vector2(size * 0.06f, size * 0.18f),
            col,
            lineStroke
        );
    }

    private static void DrawCopyTranslationIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        var stroke = MathF.Max(1.15f, size * 0.09f);
        var rounding = size * 0.09f;
        draw.AddRectFilled(
            center + new Vector2(-size * 0.38f, -size * 0.42f),
            center + new Vector2(size * 0.14f, size * 0.16f),
            col,
            rounding
        );

        var frontMin = center + new Vector2(-size * 0.14f, -size * 0.16f);
        var frontMax = center + new Vector2(size * 0.38f, size * 0.42f);
        draw.AddRectFilled(frontMin, frontMax, bgCol, rounding);
        draw.AddRect(frontMin, frontMax, col, rounding, ImDrawFlags.None, stroke);

        var lineStroke = MathF.Max(1.0f, size * 0.075f);
        draw.AddLine(
            center + new Vector2(0f, size * 0.06f),
            center + new Vector2(size * 0.24f, size * 0.06f),
            col,
            lineStroke
        );
        draw.AddLine(
            center + new Vector2(0f, size * 0.22f),
            center + new Vector2(size * 0.18f, size * 0.22f),
            col,
            lineStroke
        );
    }

    private static void DrawTranslateIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var stroke = MathF.Max(1.1f, size * 0.088f);

        // 文 (top-left)
        draw.AddLine(
            center + new Vector2(-size * 0.19f, -size * 0.42f),
            center + new Vector2(-size * 0.19f, -size * 0.32f),
            col,
            stroke
        );
        draw.AddLine(
            center + new Vector2(-size * 0.42f, -size * 0.28f),
            center + new Vector2(size * 0.04f, -size * 0.28f),
            col,
            stroke
        );
        draw.AddLine(
            center + new Vector2(-size * 0.06f, -size * 0.28f),
            center + new Vector2(-size * 0.38f, size * 0.12f),
            col,
            stroke
        );
        draw.AddLine(
            center + new Vector2(-size * 0.32f, -size * 0.20f),
            center + new Vector2(0f, size * 0.06f),
            col,
            stroke
        );

        // A (bottom-right)
        var apex = center + new Vector2(size * 0.19f, -size * 0.06f);
        draw.AddLine(apex, center + new Vector2(-size * 0.02f, size * 0.42f), col, stroke);
        draw.AddLine(apex, center + new Vector2(size * 0.40f, size * 0.42f), col, stroke);
        draw.AddLine(
            center + new Vector2(size * 0.06f, size * 0.26f),
            center + new Vector2(size * 0.32f, size * 0.26f),
            col,
            stroke
        );
    }

    private static void DrawGlobeIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var r = size * 0.41f;
        var stroke = MathF.Max(1.1f, size * 0.095f);
        draw.AddCircle(center, r, col, 22, stroke);
        draw.AddLine(new Vector2(center.X - r, center.Y), new Vector2(center.X + r, center.Y), col, stroke * 0.85f);
        draw.AddLine(new Vector2(center.X, center.Y - r), new Vector2(center.X, center.Y + r), col, stroke * 0.85f);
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
    }

    private static void DrawLodestoneMenuIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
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
    }

    private static void DrawTomestoneMenuIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        // Beveled Allagan monolith tablet
        var halfW = size * 0.31f;
        var halfH = size * 0.44f;
        var bevel = size * 0.14f;
        draw.PathClear();
        draw.PathLineTo(new Vector2(center.X - halfW + bevel, center.Y - halfH));
        draw.PathLineTo(new Vector2(center.X + halfW - bevel, center.Y - halfH));
        draw.PathLineTo(new Vector2(center.X + halfW, center.Y - halfH + bevel));
        draw.PathLineTo(new Vector2(center.X + halfW, center.Y + halfH - bevel));
        draw.PathLineTo(new Vector2(center.X + halfW - bevel, center.Y + halfH));
        draw.PathLineTo(new Vector2(center.X - halfW + bevel, center.Y + halfH));
        draw.PathLineTo(new Vector2(center.X - halfW, center.Y + halfH - bevel));
        draw.PathLineTo(new Vector2(center.X - halfW, center.Y - halfH + bevel));
        draw.PathFillConvex(col);

        // Carved diamond core
        var diamondCenter = new Vector2(center.X, center.Y - size * 0.08f);
        var dx = size * 0.15f;
        var dy = size * 0.19f;
        draw.AddQuadFilled(
            diamondCenter + new Vector2(0f, -dy),
            diamondCenter + new Vector2(dx, 0f),
            diamondCenter + new Vector2(0f, dy),
            diamondCenter + new Vector2(-dx, 0f),
            bgCol
        );

        // Carved lower Allagan circuit bar
        var barY = center.Y + size * 0.24f;
        var barHalfW = size * 0.14f;
        draw.AddLine(
            new Vector2(center.X - barHalfW, barY),
            new Vector2(center.X + barHalfW, barY),
            bgCol,
            MathF.Max(1.2f, size * 0.09f)
        );
    }

    private static void DrawFFLogsMenuIcon(ImDrawListPtr draw, Vector2 center, float size, uint col)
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
    }

    private static void DrawApartmentMenuIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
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
    }
}

internal enum ContextMenuIcon
{
    None,
    OpenChat,
    ViewProfile,
    ViewGroupProfile,
    Pin,
    Unpin,
    Rename,
    Archive,
    Hide,
    Close,
    Restore,
    Delete,
    Filter,
    ClearFilter,
    Copy,
    CopyDetails,
    CopyTranslation,
    Translate,
    AiTranslate,
    Language,
    Lodestone,
    Tomestone,
    FFLogs,
    WorldTravel,
    House,
    Apartment,
    FreeCompany,
    DiscordSync,
}
