using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class ChatVisuals
{
    public static void DrawEdgeDockDragPreview(
        ImDrawListPtr draw,
        EdgeDockTarget target,
        Vector2 winPos,
        Vector2 winSize,
        Vector2 vpPos,
        Vector2 vpSize,
        float scale
    )
    {
        var vpLeft = vpPos.X;
        var vpTop = vpPos.Y;
        var vpRight = vpLeft + vpSize.X;
        var vpBottom = vpTop + vpSize.Y;
        var haloThickness = 12f * scale;
        var coreThickness = 4f * scale;
        var glintThickness = MathF.Max(1f, scale);
        var minSpan = WindowEdgeDock.HandleLength * scale;
        var cornerWing = WindowEdgeDock.DragPreviewCornerWing * scale;

        var accent = HeaderPink;
        var haloCol = Color(WithAlpha(accent, 0.16f));
        var coreCol = Color(WithAlpha(accent, 0.78f));
        var glintCol = Color(WithAlpha(White, 0.55f));

        if (WindowEdgeDock.IsCorner(target))
        {
            // Trim the vertical arm away from the horizontal arm to avoid double-blending at the corner square.
            var (hMin, hMax, vMin, vMax, chMin, chMax, cvMin, cvMax, hGlintA, hGlintB, vGlintA, vGlintB) = target switch
            {
                EdgeDockTarget.TopRight => (
                    new Vector2(vpRight - cornerWing, vpTop),
                    new Vector2(vpRight, vpTop + haloThickness),
                    new Vector2(vpRight - haloThickness, vpTop + haloThickness),
                    new Vector2(vpRight, vpTop + cornerWing),
                    new Vector2(vpRight - cornerWing, vpTop),
                    new Vector2(vpRight, vpTop + coreThickness),
                    new Vector2(vpRight - coreThickness, vpTop + coreThickness),
                    new Vector2(vpRight, vpTop + cornerWing),
                    new Vector2(vpRight - cornerWing, vpTop + coreThickness),
                    new Vector2(vpRight - coreThickness, vpTop + coreThickness),
                    new Vector2(vpRight - coreThickness, vpTop + coreThickness),
                    new Vector2(vpRight - coreThickness, vpTop + cornerWing)
                ),
                EdgeDockTarget.BottomRight => (
                    new Vector2(vpRight - cornerWing, vpBottom - haloThickness),
                    new Vector2(vpRight, vpBottom),
                    new Vector2(vpRight - haloThickness, vpBottom - cornerWing),
                    new Vector2(vpRight, vpBottom - haloThickness),
                    new Vector2(vpRight - cornerWing, vpBottom - coreThickness),
                    new Vector2(vpRight, vpBottom),
                    new Vector2(vpRight - coreThickness, vpBottom - cornerWing),
                    new Vector2(vpRight, vpBottom - coreThickness),
                    new Vector2(vpRight - cornerWing, vpBottom - coreThickness),
                    new Vector2(vpRight - coreThickness, vpBottom - coreThickness),
                    new Vector2(vpRight - coreThickness, vpBottom - cornerWing),
                    new Vector2(vpRight - coreThickness, vpBottom - coreThickness)
                ),
                EdgeDockTarget.BottomLeft => (
                    new Vector2(vpLeft, vpBottom - haloThickness),
                    new Vector2(vpLeft + cornerWing, vpBottom),
                    new Vector2(vpLeft, vpBottom - cornerWing),
                    new Vector2(vpLeft + haloThickness, vpBottom - haloThickness),
                    new Vector2(vpLeft, vpBottom - coreThickness),
                    new Vector2(vpLeft + cornerWing, vpBottom),
                    new Vector2(vpLeft, vpBottom - cornerWing),
                    new Vector2(vpLeft + coreThickness, vpBottom - coreThickness),
                    new Vector2(vpLeft + coreThickness, vpBottom - coreThickness),
                    new Vector2(vpLeft + cornerWing, vpBottom - coreThickness),
                    new Vector2(vpLeft + coreThickness, vpBottom - cornerWing),
                    new Vector2(vpLeft + coreThickness, vpBottom - coreThickness)
                ),
                _ => (
                    new Vector2(vpLeft, vpTop),
                    new Vector2(vpLeft + cornerWing, vpTop + haloThickness),
                    new Vector2(vpLeft, vpTop + haloThickness),
                    new Vector2(vpLeft + haloThickness, vpTop + cornerWing),
                    new Vector2(vpLeft, vpTop),
                    new Vector2(vpLeft + cornerWing, vpTop + coreThickness),
                    new Vector2(vpLeft, vpTop + coreThickness),
                    new Vector2(vpLeft + coreThickness, vpTop + cornerWing),
                    new Vector2(vpLeft + coreThickness, vpTop + coreThickness),
                    new Vector2(vpLeft + cornerWing, vpTop + coreThickness),
                    new Vector2(vpLeft + coreThickness, vpTop + coreThickness),
                    new Vector2(vpLeft + coreThickness, vpTop + cornerWing)
                ),
            };

            draw.AddRectFilled(hMin, hMax, haloCol);
            draw.AddRectFilled(vMin, vMax, haloCol);
            draw.AddRectFilled(chMin, chMax, coreCol);
            draw.AddRectFilled(cvMin, cvMax, coreCol);
            draw.AddLine(hGlintA, hGlintB, glintCol, glintThickness);
            draw.AddLine(vGlintA, vGlintB, glintCol, glintThickness);
            return;
        }

        if (target is EdgeDockTarget.Top or EdgeDockTarget.Bottom)
        {
            var span = MathF.Max(minSpan, MathF.Min(vpSize.X, winSize.X));
            var startX = Math.Clamp(winPos.X + (winSize.X - span) * 0.5f, vpLeft, MathF.Max(vpLeft, vpRight - span));
            var endX = MathF.Min(vpRight, startX + span);
            if (target == EdgeDockTarget.Top)
            {
                draw.AddRectFilled(
                    new Vector2(startX, vpTop),
                    new Vector2(endX, vpTop + haloThickness),
                    haloCol,
                    4f * scale,
                    ImDrawFlags.RoundCornersBottom
                );
                draw.AddRectFilled(
                    new Vector2(startX, vpTop),
                    new Vector2(endX, vpTop + coreThickness),
                    coreCol,
                    2f * scale,
                    ImDrawFlags.RoundCornersBottom
                );
                draw.AddLine(
                    new Vector2(startX + 2f * scale, vpTop + coreThickness),
                    new Vector2(endX - 2f * scale, vpTop + coreThickness),
                    glintCol,
                    glintThickness
                );
            }
            else
            {
                draw.AddRectFilled(
                    new Vector2(startX, vpBottom - haloThickness),
                    new Vector2(endX, vpBottom),
                    haloCol,
                    4f * scale,
                    ImDrawFlags.RoundCornersTop
                );
                draw.AddRectFilled(
                    new Vector2(startX, vpBottom - coreThickness),
                    new Vector2(endX, vpBottom),
                    coreCol,
                    2f * scale,
                    ImDrawFlags.RoundCornersTop
                );
                draw.AddLine(
                    new Vector2(startX + 2f * scale, vpBottom - coreThickness),
                    new Vector2(endX - 2f * scale, vpBottom - coreThickness),
                    glintCol,
                    glintThickness
                );
            }

            return;
        }

        {
            var span = MathF.Max(minSpan, MathF.Min(vpSize.Y, winSize.Y));
            var startY = Math.Clamp(winPos.Y + (winSize.Y - span) * 0.5f, vpTop, MathF.Max(vpTop, vpBottom - span));
            var endY = MathF.Min(vpBottom, startY + span);
            if (target == EdgeDockTarget.Left)
            {
                draw.AddRectFilled(
                    new Vector2(vpLeft, startY),
                    new Vector2(vpLeft + haloThickness, endY),
                    haloCol,
                    4f * scale,
                    ImDrawFlags.RoundCornersRight
                );
                draw.AddRectFilled(
                    new Vector2(vpLeft, startY),
                    new Vector2(vpLeft + coreThickness, endY),
                    coreCol,
                    2f * scale,
                    ImDrawFlags.RoundCornersRight
                );
                draw.AddLine(
                    new Vector2(vpLeft + coreThickness, startY + 2f * scale),
                    new Vector2(vpLeft + coreThickness, endY - 2f * scale),
                    glintCol,
                    glintThickness
                );
            }
            else
            {
                draw.AddRectFilled(
                    new Vector2(vpRight - haloThickness, startY),
                    new Vector2(vpRight, endY),
                    haloCol,
                    4f * scale,
                    ImDrawFlags.RoundCornersLeft
                );
                draw.AddRectFilled(
                    new Vector2(vpRight - coreThickness, startY),
                    new Vector2(vpRight, endY),
                    coreCol,
                    2f * scale,
                    ImDrawFlags.RoundCornersLeft
                );
                draw.AddLine(
                    new Vector2(vpRight - coreThickness, startY + 2f * scale),
                    new Vector2(vpRight - coreThickness, endY - 2f * scale),
                    glintCol,
                    glintThickness
                );
            }
        }
    }

    public static void DrawEdgeDockHandle(
        ImDrawListPtr draw,
        EdgeDockTarget target,
        Vector2 shownPos,
        Vector2 winSize,
        Vector2 vpPos,
        Vector2 vpSize,
        float scale,
        float hoverProgress,
        float alpha
    )
    {
        var hover = Math.Clamp(hoverProgress, 0f, 1f);
        var baseFill = Vector4.Lerp(HeaderPink, HeaderPinkHover, hover);
        var fillVec = Vector4.Lerp(baseFill, White, hover * 0.16f);
        var fillCol = Color(ScaleAlpha(fillVec, alpha * float.Lerp(0.92f, 1f, hover)));
        var shadowCol = Color(ScaleAlpha(Shadow, alpha * float.Lerp(1f, 1.35f, hover)));
        var rimCol = Color(ScaleAlpha(White, alpha * float.Lerp(0.48f, 0.78f, hover)));
        var rimThickness = MathF.Max(1f, scale);
        var shadowOff = 1.5f * scale;

        if (WindowEdgeDock.IsCorner(target))
        {
            var (hArm, vArm) = WindowEdgeDock.ComputeCornerArms(target, vpPos, vpSize, scale, hover);
            var rounding = MathF.Min(3f * scale, hArm.Height * 0.5f);

            // Trim vertical arm away from horizontal arm and round only free inward tips so the outer vertex is flush and color is uniform.
            switch (target)
            {
                case EdgeDockTarget.TopRight:
                {
                    var vTrim = new DockRect(new Vector2(vArm.Min.X, hArm.Max.Y), vArm.Max);
                    var tipRound = ImDrawFlags.RoundCornersBottomLeft;
                    draw.AddRectFilled(
                        new Vector2(hArm.Min.X, hArm.Max.Y),
                        new Vector2(vTrim.Min.X - shadowOff, hArm.Max.Y + shadowOff),
                        shadowCol
                    );
                    draw.AddRectFilled(
                        new Vector2(vTrim.Min.X - shadowOff, vTrim.Min.Y),
                        new Vector2(vTrim.Min.X, vTrim.Max.Y),
                        shadowCol
                    );
                    draw.AddRectFilled(hArm.Min, hArm.Max, fillCol, rounding, tipRound);
                    draw.AddRectFilled(vTrim.Min, vTrim.Max, fillCol, rounding, tipRound);
                    draw.AddLine(
                        new Vector2(hArm.Min.X + rounding, hArm.Max.Y),
                        new Vector2(vTrim.Min.X, hArm.Max.Y),
                        rimCol,
                        rimThickness
                    );
                    draw.AddLine(
                        new Vector2(vTrim.Min.X, hArm.Max.Y),
                        new Vector2(vTrim.Min.X, vTrim.Max.Y - rounding),
                        rimCol,
                        rimThickness
                    );
                    break;
                }
                case EdgeDockTarget.BottomRight:
                {
                    var vTrim = new DockRect(vArm.Min, new Vector2(vArm.Max.X, hArm.Min.Y));
                    var tipRound = ImDrawFlags.RoundCornersTopLeft;
                    draw.AddRectFilled(
                        new Vector2(hArm.Min.X, hArm.Min.Y - shadowOff),
                        new Vector2(vTrim.Min.X - shadowOff, hArm.Min.Y),
                        shadowCol
                    );
                    draw.AddRectFilled(
                        new Vector2(vTrim.Min.X - shadowOff, vTrim.Min.Y),
                        new Vector2(vTrim.Min.X, vTrim.Max.Y),
                        shadowCol
                    );
                    draw.AddRectFilled(hArm.Min, hArm.Max, fillCol, rounding, tipRound);
                    draw.AddRectFilled(vTrim.Min, vTrim.Max, fillCol, rounding, tipRound);
                    draw.AddLine(
                        new Vector2(hArm.Min.X + rounding, hArm.Min.Y),
                        new Vector2(vTrim.Min.X, hArm.Min.Y),
                        rimCol,
                        rimThickness
                    );
                    draw.AddLine(
                        new Vector2(vTrim.Min.X, hArm.Min.Y),
                        new Vector2(vTrim.Min.X, vTrim.Min.Y + rounding),
                        rimCol,
                        rimThickness
                    );
                    break;
                }
                case EdgeDockTarget.BottomLeft:
                {
                    var vTrim = new DockRect(vArm.Min, new Vector2(vArm.Max.X, hArm.Min.Y));
                    var tipRound = ImDrawFlags.RoundCornersTopRight;
                    draw.AddRectFilled(
                        new Vector2(vTrim.Max.X + shadowOff, hArm.Min.Y - shadowOff),
                        new Vector2(hArm.Max.X, hArm.Min.Y),
                        shadowCol
                    );
                    draw.AddRectFilled(
                        new Vector2(vTrim.Max.X, vTrim.Min.Y),
                        new Vector2(vTrim.Max.X + shadowOff, vTrim.Max.Y),
                        shadowCol
                    );
                    draw.AddRectFilled(hArm.Min, hArm.Max, fillCol, rounding, tipRound);
                    draw.AddRectFilled(vTrim.Min, vTrim.Max, fillCol, rounding, tipRound);
                    draw.AddLine(
                        new Vector2(vTrim.Max.X, hArm.Min.Y),
                        new Vector2(hArm.Max.X - rounding, hArm.Min.Y),
                        rimCol,
                        rimThickness
                    );
                    draw.AddLine(
                        new Vector2(vTrim.Max.X, hArm.Min.Y),
                        new Vector2(vTrim.Max.X, vTrim.Min.Y + rounding),
                        rimCol,
                        rimThickness
                    );
                    break;
                }
                case EdgeDockTarget.TopLeft:
                {
                    var vTrim = new DockRect(new Vector2(vArm.Min.X, hArm.Max.Y), vArm.Max);
                    var tipRound = ImDrawFlags.RoundCornersBottomRight;
                    draw.AddRectFilled(
                        new Vector2(vTrim.Max.X + shadowOff, hArm.Max.Y),
                        new Vector2(hArm.Max.X, hArm.Max.Y + shadowOff),
                        shadowCol
                    );
                    draw.AddRectFilled(
                        new Vector2(vTrim.Max.X, vTrim.Min.Y),
                        new Vector2(vTrim.Max.X + shadowOff, vTrim.Max.Y),
                        shadowCol
                    );
                    draw.AddRectFilled(hArm.Min, hArm.Max, fillCol, rounding, tipRound);
                    draw.AddRectFilled(vTrim.Min, vTrim.Max, fillCol, rounding, tipRound);
                    draw.AddLine(
                        new Vector2(vTrim.Max.X, hArm.Max.Y),
                        new Vector2(hArm.Max.X - rounding, hArm.Max.Y),
                        rimCol,
                        rimThickness
                    );
                    draw.AddLine(
                        new Vector2(vTrim.Max.X, hArm.Max.Y),
                        new Vector2(vTrim.Max.X, vTrim.Max.Y - rounding),
                        rimCol,
                        rimThickness
                    );
                    break;
                }
            }

            return;
        }

        var rect = WindowEdgeDock.ComputeHandleRect(target, shownPos, winSize, vpPos, vpSize, scale, hover);
        var (roundFlags, shadowVec, rimA, rimB, pillRound) = target switch
        {
            EdgeDockTarget.Top => (
                ImDrawFlags.RoundCornersBottom,
                new Vector2(0f, shadowOff),
                new Vector2(rect.Min.X + rect.Height * 0.5f, rect.Max.Y),
                new Vector2(rect.Max.X - rect.Height * 0.5f, rect.Max.Y),
                rect.Height * 0.5f
            ),
            EdgeDockTarget.Bottom => (
                ImDrawFlags.RoundCornersTop,
                new Vector2(0f, -shadowOff),
                new Vector2(rect.Min.X + rect.Height * 0.5f, rect.Min.Y),
                new Vector2(rect.Max.X - rect.Height * 0.5f, rect.Min.Y),
                rect.Height * 0.5f
            ),
            EdgeDockTarget.Left => (
                ImDrawFlags.RoundCornersRight,
                new Vector2(shadowOff, 0f),
                new Vector2(rect.Max.X, rect.Min.Y + rect.Width * 0.5f),
                new Vector2(rect.Max.X, rect.Max.Y - rect.Width * 0.5f),
                rect.Width * 0.5f
            ),
            _ => (
                ImDrawFlags.RoundCornersLeft,
                new Vector2(-shadowOff, 0f),
                new Vector2(rect.Min.X, rect.Min.Y + rect.Width * 0.5f),
                new Vector2(rect.Min.X, rect.Max.Y - rect.Width * 0.5f),
                rect.Width * 0.5f
            ),
        };

        draw.AddRectFilled(rect.Min + shadowVec, rect.Max + shadowVec, shadowCol, pillRound, roundFlags);
        draw.AddRectFilled(rect.Min, rect.Max, fillCol, pillRound, roundFlags);
        if ((rimB - rimA).LengthSquared() > 4f)
            draw.AddLine(rimA, rimB, rimCol, rimThickness);
    }
}
