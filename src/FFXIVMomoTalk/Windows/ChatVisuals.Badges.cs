using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public static readonly Vector4 PinBadgeBg = Hex(0xFFD340);
    public static readonly Vector4 DiscordSyncActiveBg = Hex(0x22A8D8);
    public static readonly Vector4 DiscordSyncErrorBg = Hex(0xE8533F);
    public static readonly Vector4 DiscordSyncPausedFg = Hex(0x5A6B7C);

    public static void DrawListAvatarCornerBadges(
        ImDrawListPtr draw,
        Vector2 avatarPos,
        Vector4 rowBg,
        bool isPinned,
        DiscordSyncStatusSnapshot syncStatus,
        float scale,
        out Vector2 syncBadgeCenter,
        out float syncBadgeRadius
    )
    {
        var showSync = syncStatus.VisualState is DiscordSyncVisualState.Active or DiscordSyncVisualState.Error;
        syncBadgeCenter = Vector2.Zero;
        syncBadgeRadius = 0f;

        if (!isPinned && !showSync)
            return;

        var badgeRadius = 6.5f * scale;
        var ringPad = 1.6f * scale;
        var ringCol = Color(rowBg);

        if (isPinned && showSync)
        {
            var pinCenter = new Vector2(avatarPos.X + 2.0f * scale, avatarPos.Y + 3.5f * scale);
            syncBadgeCenter = new Vector2(avatarPos.X + 0.5f * scale, avatarPos.Y + 20.5f * scale);
            syncBadgeRadius = badgeRadius + ringPad;
            DrawPinCornerBadge(draw, pinCenter, badgeRadius, ringPad, ringCol);
            DrawSyncCornerBadge(
                draw,
                syncBadgeCenter,
                badgeRadius,
                ringPad,
                ringCol,
                syncStatus.VisualState == DiscordSyncVisualState.Error
            );
        }
        else if (isPinned)
        {
            var pinCenter = new Vector2(avatarPos.X + 1.5f * scale, avatarPos.Y + 4.5f * scale);
            DrawPinCornerBadge(draw, pinCenter, badgeRadius, ringPad, ringCol);
        }
        else
        {
            syncBadgeCenter = new Vector2(avatarPos.X + 1.5f * scale, avatarPos.Y + 4.5f * scale);
            syncBadgeRadius = badgeRadius + ringPad;
            DrawSyncCornerBadge(
                draw,
                syncBadgeCenter,
                badgeRadius,
                ringPad,
                ringCol,
                syncStatus.VisualState == DiscordSyncVisualState.Error
            );
        }
    }

    private static void DrawPinCornerBadge(
        ImDrawListPtr draw,
        Vector2 center,
        float radius,
        float ringPad,
        uint ringCol
    )
    {
        var bgCol = Color(PinBadgeBg);
        draw.AddCircleFilled(center, radius + ringPad, ringCol, 20);
        draw.AddCircleFilled(center, radius, bgCol, 20);
        DrawPinIcon(draw, center, radius * 1.28f, Color(Ink), bgCol, crossed: false);
    }

    private static void DrawSyncCornerBadge(
        ImDrawListPtr draw,
        Vector2 center,
        float radius,
        float ringPad,
        uint ringCol,
        bool isError
    )
    {
        var bg = isError ? DiscordSyncErrorBg : DiscordSyncActiveBg;
        var bgCol = Color(bg);
        var fgCol = Color(White);
        draw.AddCircleFilled(center, radius + ringPad, ringCol, 20);
        draw.AddCircleFilled(center, radius, bgCol, 20);

        if (isError)
        {
            DrawExclamationGlyph(draw, center, radius * 1.28f, fgCol);
        }
        else
        {
            DrawDiscordSyncIcon(draw, center, radius * 1.22f, fgCol, bgCol);
        }
    }

    public static void DrawDiscordSyncIcon(ImDrawListPtr draw, Vector2 center, float size, uint col, uint bgCol)
    {
        _ = bgCol;
        var stroke = MathF.Max(1.1f, size * 0.115f);
        var nodeR = MathF.Max(1.1f, size * 0.13f);

        // Broadcast relay glyph: three connected webhook nodes in an outward arc.
        var hub = center + new Vector2(-size * 0.22f, size * 0.16f);
        var top = center + new Vector2(size * 0.10f, -size * 0.28f);
        var right = center + new Vector2(size * 0.32f, size * 0.18f);

        draw.AddLine(hub, top, col, stroke);
        draw.AddLine(hub, right, col, stroke);
        draw.AddCircleFilled(hub, nodeR, col, 12);
        draw.AddCircleFilled(top, nodeR, col, 12);
        draw.AddCircleFilled(right, nodeR, col, 12);
    }

    public static void DrawDiscordSyncStatusBadgeIcon(
        ImDrawListPtr draw,
        Vector2 center,
        float size,
        DiscordSyncVisualState state,
        float alpha = 1f
    )
    {
        var radius = size * 0.46f;
        switch (state)
        {
            case DiscordSyncVisualState.Active:
            {
                var bg = Color(ScaleAlpha(DiscordSyncActiveBg, alpha));
                draw.AddCircleFilled(center, radius, bg, 20);
                DrawDiscordSyncIcon(draw, center, size * 0.58f, Color(ScaleAlpha(White, alpha)), bg);
                break;
            }
            case DiscordSyncVisualState.Error:
            {
                var bg = Color(ScaleAlpha(DiscordSyncErrorBg, alpha));
                draw.AddCircleFilled(center, radius, bg, 20);
                DrawExclamationGlyph(draw, center, size * 0.60f, Color(ScaleAlpha(White, alpha)));
                break;
            }
            case DiscordSyncVisualState.Paused:
            {
                var fg = Color(ScaleAlpha(DiscordSyncPausedFg, alpha));
                draw.AddCircle(center, radius, fg, 20, MathF.Max(1.2f, size * 0.08f));
                var barW = MathF.Max(1.5f, size * 0.10f);
                var barHalfH = size * 0.20f;
                var offset = size * 0.13f;
                draw.AddRectFilled(
                    new Vector2(center.X - offset - barW * 0.5f, center.Y - barHalfH),
                    new Vector2(center.X - offset + barW * 0.5f, center.Y + barHalfH),
                    fg,
                    barW * 0.35f
                );
                draw.AddRectFilled(
                    new Vector2(center.X + offset - barW * 0.5f, center.Y - barHalfH),
                    new Vector2(center.X + offset + barW * 0.5f, center.Y + barHalfH),
                    fg,
                    barW * 0.35f
                );
                break;
            }
        }
    }

    private static void DrawExclamationGlyph(ImDrawListPtr draw, Vector2 center, float size, uint col)
    {
        var barW = MathF.Max(1.5f, size * 0.22f);
        draw.AddRectFilled(
            new Vector2(center.X - barW * 0.5f, center.Y - size * 0.42f),
            new Vector2(center.X + barW * 0.5f, center.Y + size * 0.10f),
            col,
            barW * 0.45f
        );
        draw.AddCircleFilled(new Vector2(center.X, center.Y + size * 0.34f), MathF.Max(1.0f, barW * 0.55f), col, 12);
    }
}
