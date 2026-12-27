using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public static void DrawFadingCornerTriangles(
        ImDrawListPtr draw,
        Vector2 rectMin,
        Vector2 rectMax,
        float scale,
        float alpha,
        bool bottomRight
    )
    {
        var width = rectMax.X - rectMin.X;
        var height = rectMax.Y - rectMin.Y;
        if (width <= 8f || height <= 8f)
            return;

        draw.PushClipRect(rectMin + new Vector2(1f), rectMax - new Vector2(1f), true);
        var geoLight = Color(ScaleAlpha(ReplyCardGeoLight, alpha * 0.55f));
        var geoMid = Color(ScaleAlpha(ReplyCardGeoMid, alpha * 0.52f));
        var geoDeep = Color(ScaleAlpha(ReplyCardGeoDeep, alpha * 0.45f));

        if (!bottomRight)
        {
            var x = rectMin.X + 1f;
            var y = rectMin.Y + 1f;
            var geoW = MathF.Min(width * 0.52f, 170f * scale);
            var geoH = height - 2f;

            var pTopLeft = new Vector2(x, y);
            var pTopMid = new Vector2(x + geoW * 0.46f, y);
            var pTopFar = new Vector2(x + geoW, y);
            var pLeftMid = new Vector2(x, y + geoH * 0.62f);
            var pLeftBot = new Vector2(x, y + geoH);
            var pBotMid = new Vector2(x + geoW * 0.58f, y + geoH);
            var pInner1 = new Vector2(x + geoW * 0.24f, y + geoH * 0.48f);
            var pInner2 = new Vector2(x + geoW * 0.54f, y + geoH * 0.36f);
            var pInner3 = new Vector2(x + geoW * 0.38f, y + geoH * 0.86f);

            draw.AddTriangleFilled(pTopLeft, pTopMid, pInner1, geoDeep);
            draw.AddTriangleFilled(pTopLeft, pInner1, pLeftMid, geoMid);
            draw.AddTriangleFilled(pLeftMid, pInner1, pLeftBot, geoMid);
            draw.AddTriangleFilled(pTopMid, pInner2, pInner1, geoMid);
            draw.AddTriangleFilled(pTopMid, pTopFar, pInner2, geoLight);
            draw.AddTriangleFilled(pInner1, pInner2, pInner3, geoLight);
            draw.AddTriangleFilled(pLeftBot, pInner1, pInner3, geoLight);
            draw.AddTriangleFilled(pInner3, pInner2, pBotMid, geoLight);
        }
        else
        {
            var x = rectMax.X - 1f;
            var y = rectMax.Y - 1f;
            var geoW = MathF.Min(width * 0.46f, 176f * scale);
            var geoH = MathF.Min(height * 0.48f, 128f * scale);

            var pBotRight = new Vector2(x, y);
            var pBotMid = new Vector2(x - geoW * 0.46f, y);
            var pBotFar = new Vector2(x - geoW, y);
            var pRightMid = new Vector2(x, y - geoH * 0.58f);
            var pRightTop = new Vector2(x, y - geoH);
            var pInner1 = new Vector2(x - geoW * 0.26f, y - geoH * 0.42f);
            var pInner2 = new Vector2(x - geoW * 0.58f, y - geoH * 0.30f);
            var pInner3 = new Vector2(x - geoW * 0.36f, y - geoH * 0.78f);

            draw.AddTriangleFilled(pBotRight, pBotMid, pInner1, geoDeep);
            draw.AddTriangleFilled(pBotRight, pInner1, pRightMid, geoMid);
            draw.AddTriangleFilled(pRightMid, pInner1, pRightTop, geoLight);
            draw.AddTriangleFilled(pBotMid, pInner2, pInner1, geoMid);
            draw.AddTriangleFilled(pBotMid, pBotFar, pInner2, geoLight);
            draw.AddTriangleFilled(pInner1, pInner2, pInner3, geoLight);
            draw.AddTriangleFilled(pRightTop, pInner1, pInner3, geoLight);
        }

        draw.PopClipRect();
    }

    public static void DrawModalBackdrop(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        float rounding,
        float alpha = 1f
    ) => draw.AddRectFilled(winPos, winPos + winSize, Color(ScaleAlpha(ModalBackdrop, alpha)), rounding);

    public static void DrawModalCardShell(
        ImDrawListPtr draw,
        Vector2 cardPos,
        Vector2 cardSize,
        float rounding,
        float scale,
        float alpha = 1f,
        Vector4? bodyBg = null
    )
    {
        var shadowOffset = new Vector2(0f, 3f * scale);
        draw.AddRectFilled(
            cardPos + shadowOffset,
            cardPos + cardSize + shadowOffset,
            Color(ScaleAlpha(Shadow, alpha)),
            rounding
        );
        draw.AddRectFilled(cardPos, cardPos + cardSize, Color(ScaleAlpha(bodyBg ?? White, alpha)), rounding);
        DrawFadingCornerTriangles(draw, cardPos, cardPos + cardSize, scale, alpha * 0.85f, bottomRight: true);
        draw.AddRect(
            cardPos,
            cardPos + cardSize,
            Color(ScaleAlpha(ModalDivider, alpha)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1f, scale)
        );
    }

    public static void DrawModalHeaderBand(
        ImDrawListPtr draw,
        Vector2 cardPos,
        float width,
        float height,
        string title,
        string closeId,
        bool closeEnabled,
        float scale,
        float fontScale,
        float alpha,
        out bool closeHovered,
        out bool closeClicked,
        bool interactive = true
    )
    {
        var headerMax = cardPos + new Vector2(width, height);
        var rounding = 11f * scale;
        draw.AddRectFilled(
            cardPos,
            headerMax,
            Color(ScaleAlpha(ModalHeaderBg, alpha)),
            rounding,
            ImDrawFlags.RoundCornersTop
        );
        DrawFadingCornerTriangles(draw, cardPos, headerMax, scale, alpha, bottomRight: false);

        var closeSize = 34f * scale;
        var closeMargin = 10f * scale;
        var closePos = new Vector2(
            cardPos.X + width - closeMargin - closeSize,
            cardPos.Y + (height - closeSize) * 0.5f
        );

        closeHovered = false;
        closeClicked = false;
        var closeActive = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(closePos);
            using (ImRaii.Disabled(!closeEnabled))
            {
                closeClicked = ImGui.InvisibleButton(closeId, new Vector2(closeSize));
                closeHovered = closeEnabled && ImGui.IsItemHovered();
                closeActive = closeEnabled && ImGui.IsItemActive();
            }

            if (closeHovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var accent = ThemeAccentOnLight();
        var titleFontSize = ImGui.GetFontSize() * 1.14f * fontScale;
        var maxTitleW = MathF.Max(60f * scale, width - (closeMargin + closeSize + 8f * scale) * 2f);
        var visibleTitle = TruncateSingleLine(title, titleFontSize, maxTitleW);
        var titleSize = CalcTextSize(visibleTitle, titleFontSize);
        var titlePos = new Vector2(
            cardPos.X + (width - titleSize.X) * 0.5f,
            cardPos.Y + (height - titleSize.Y) * 0.5f - 2.5f * scale
        );
        AddBoldText(draw, titlePos, titleFontSize, Color(ScaleAlpha(Ink, alpha)), visibleTitle, scale);

        var barW = MathF.Min(36f * scale, MathF.Max(22f * scale, titleSize.X * 0.45f));
        var barH = MathF.Max(2.5f, 3f * scale);
        var barPos = new Vector2(
            cardPos.X + (width - barW) * 0.5f,
            MathF.Min(headerMax.Y - barH - 4f * scale, titlePos.Y + titleSize.Y + 4f * scale)
        );
        draw.AddRectFilled(barPos, barPos + new Vector2(barW, barH), Color(ScaleAlpha(BaYellow, alpha)), barH * 0.5f);

        var iconScale =
            closeActive ? 0.95f
            : closeHovered ? 1.10f
            : 1f;
        var iconColor =
            !closeEnabled ? Muted
            : closeHovered || closeActive ? accent
            : Ink;
        DrawCloseIcon(
            draw,
            closePos + new Vector2(closeSize * 0.5f),
            14f * scale * iconScale,
            Color(ScaleAlpha(iconColor, alpha)),
            MathF.Max(1.6f, 1.9f * scale)
        );

        draw.AddLine(
            new Vector2(cardPos.X, headerMax.Y),
            headerMax,
            Color(ScaleAlpha(ModalDivider, alpha)),
            MathF.Max(1f, scale)
        );
    }

    public static void DrawModalFooterBar(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        float rounding,
        float scale,
        float alpha = 1f
    )
    {
        var max = pos + new Vector2(width, height);
        draw.AddRectFilled(pos, max, Color(ScaleAlpha(ModalHeaderBg, alpha)), rounding, ImDrawFlags.RoundCornersBottom);
        draw.AddLine(pos, new Vector2(max.X, pos.Y), Color(ScaleAlpha(ModalDivider, alpha)), MathF.Max(1f, scale));
    }

    public static float MeasureSectionCardHeaderHeight(float fontSize, float scale) =>
        MathF.Max(19f * scale, fontSize) + 9f * scale;

    public static float DrawSectionCardHeader(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        string title,
        float fontSize,
        float scale,
        float alpha = 1f
    )
    {
        var rowH = MathF.Max(19f * scale, fontSize);
        var barW = MathF.Max(2.6f, 3f * scale);
        var barH = MathF.Max(13f * scale, fontSize * 0.92f);
        var barPos = new Vector2(pos.X, pos.Y + (rowH - barH) * 0.5f);
        draw.AddRectFilled(
            barPos,
            barPos + new Vector2(barW, barH),
            Color(ScaleAlpha(ThemeAccentOnLight(), alpha)),
            barW * 0.5f
        );

        var maxTitleW = MathF.Max(20f * scale, width - barW - 8f * scale);
        var visible = TruncateSingleLine(title, fontSize, maxTitleW);
        var textSize = CalcTextSize(visible, fontSize);
        AddBoldText(
            draw,
            new Vector2(pos.X + barW + 8f * scale, pos.Y + (rowH - textSize.Y) * 0.5f),
            fontSize,
            Color(ScaleAlpha(Ink, alpha)),
            visible,
            scale
        );

        var lineY = MathF.Round(pos.Y + rowH + 5f * scale);
        var dash = MathF.Max(3.5f, 4f * scale);
        var gap = MathF.Max(2.5f, 3f * scale);
        var dashCol = Color(ScaleAlpha(ModalDivider, alpha));
        var thickness = MathF.Max(1f, scale);
        for (var x = pos.X; x < pos.X + width; x += dash + gap)
            draw.AddLine(
                new Vector2(x, lineY),
                new Vector2(MathF.Min(x + dash, pos.X + width), lineY),
                dashCol,
                thickness
            );

        return rowH + 9f * scale;
    }

    public static float MeasureOptionNoteHeight(string text, float width, float fontSize, float scale)
    {
        var padX = 10f * scale;
        var padY = 7f * scale;
        var wrapW = MathF.Max(40f * scale, width - padX * 2f);
        var textH = CalcTextSize(text, fontSize, wrapW).Y;
        return textH + padY * 2f;
    }

    public static float DrawOptionNote(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        string text,
        float fontSize,
        float scale,
        float alpha = 1f
    )
    {
        var padX = 10f * scale;
        var padY = 7f * scale;
        var wrapW = MathF.Max(40f * scale, width - padX * 2f);
        var textH = CalcTextSize(text, fontSize, wrapW).Y;
        var height = textH + padY * 2f;
        var rounding = 7f * scale;
        draw.AddRectFilled(pos, pos + new Vector2(width, height), Color(ScaleAlpha(OptionNoteBg, alpha)), rounding);
        draw.AddRect(
            pos,
            pos + new Vector2(width, height),
            Color(ScaleAlpha(OptionNoteBorder, alpha)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1f, scale)
        );
        AddText(draw, pos + new Vector2(padX, padY), fontSize, Color(ScaleAlpha(Ink, alpha)), text, wrapW);
        return height;
    }

    public static void DrawQuartetMotifs(
        ImDrawListPtr draw,
        Vector2 origin,
        float width,
        float height,
        float scale,
        float alpha = 1f
    )
    {
        var groupW = MathF.Min(width, 56f * scale);
        var step = groupW / 4f;
        var r = MathF.Min(3.4f * scale, MathF.Min(step * 0.28f, height * 0.28f));
        var startX = origin.X + (width - groupW) * 0.5f + step * 0.5f;
        var cy = origin.Y + height * 0.5f;
        var stroke = MathF.Max(1.1f, 1.25f * scale);
        var col = Color(ScaleAlpha(WithAlpha(Navy, 0.44f), alpha));

        // Triangle
        var c0 = new Vector2(startX, cy);
        draw.AddTriangle(
            c0 + new Vector2(0f, -r),
            c0 + new Vector2(-r, r * 0.85f),
            c0 + new Vector2(r, r * 0.85f),
            col,
            stroke
        );

        // Cross (x)
        var c1 = new Vector2(startX + step, cy);
        var xr = r * 0.85f;
        draw.AddLine(c1 + new Vector2(-xr, -xr), c1 + new Vector2(xr, xr), col, stroke);
        draw.AddLine(c1 + new Vector2(-xr, xr), c1 + new Vector2(xr, -xr), col, stroke);

        // Plus (+)
        var c2 = new Vector2(startX + step * 2f, cy);
        draw.AddLine(c2 + new Vector2(-r, 0f), c2 + new Vector2(r, 0f), col, stroke);
        draw.AddLine(c2 + new Vector2(0f, -r), c2 + new Vector2(0f, r), col, stroke);

        // Circle (o)
        var c3 = new Vector2(startX + step * 3f, cy);
        draw.AddCircle(c3, r * 0.92f, col, 16, stroke);
    }

    public static void DrawEmptyCanvasBackdrop(
        ImDrawListPtr draw,
        Vector2 pos,
        Vector2 size,
        float scale,
        ImDrawFlags bottomCorners
    )
    {
        if (size.X <= 1f || size.Y <= 1f)
            return;

        var max = pos + size;
        var rounding = 10f * scale;
        draw.AddRectFilled(pos, max, Color(White), rounding, bottomCorners);

        draw.PushClipRect(pos, max, true);
        DrawFadingCornerTriangles(draw, pos, max, scale, 0.65f, bottomRight: true);
        draw.PopClipRect();
    }
}
