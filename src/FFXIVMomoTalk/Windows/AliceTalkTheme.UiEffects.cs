using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal static partial class AliceTalkTheme
{
    private static readonly Vector4[] SubmergedFlowerColors =
    [
        ChatVisuals.Hex(0xFFD1E3),
        ChatVisuals.Hex(0xFFF0A6),
        ChatVisuals.Hex(0xE2C9FF),
        ChatVisuals.Hex(0xB8F5DC),
        ChatVisuals.Hex(0xFFD8B8),
        ChatVisuals.Hex(0xD9F4FF),
    ];

    private static readonly Vector4[] WitheredFlowerColors =
    [
        ChatVisuals.Hex(0x8E756B),
        ChatVisuals.Hex(0x9E7895),
        ChatVisuals.Hex(0xA89468),
        ChatVisuals.Hex(0x7A666E),
        ChatVisuals.Hex(0x876E5D),
    ];

    private static readonly Vector4[] MosaicColors =
    [
        ChatVisuals.Hex(0x0D0507),
        ChatVisuals.Hex(0x4A0A12),
        ChatVisuals.Hex(0x8F121D),
        ChatVisuals.Hex(0x2A1016),
        ChatVisuals.Hex(0x631924),
        ChatVisuals.Hex(0x4B3D42),
    ];

    public static void DrawHeaderDecoration(
        ImDrawListPtr draw,
        Vector2 winPos,
        float width,
        float height,
        AliceSanTier tier,
        float time,
        float scale
    )
    {
        var max = winPos + new Vector2(width, height);
        draw.PushClipRect(winPos, max, true);
        switch (tier)
        {
            case AliceSanTier.Submerged:
                DrawHeaderFlowers(draw, winPos, width, height, time, scale, withered: false);
                break;
            case AliceSanTier.Shaken:
                DrawHeaderFlowers(draw, winPos, width, height, time, scale, withered: true);
                break;
            case AliceSanTier.Awakened:
                DrawHeaderMosaic(draw, winPos, width, height, time, scale);
                break;
        }
        draw.PopClipRect();
    }

    public static void DrawGlitchedTitle(
        ImDrawListPtr draw,
        Vector2 pos,
        float fontSize,
        string text,
        int san,
        float time,
        float alpha,
        float scale
    )
    {
        var cycle = san <= RollingMosaicSanThreshold ? 3.8f : 5.8f;
        var phase = time % cycle;
        var glitching = san <= 0 && phase < 0.15f;
        if (!glitching)
        {
            ChatVisuals.AddBoldText(
                draw,
                pos,
                fontSize,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
                text,
                scale
            );
            return;
        }

        var jitter = MathF.Sin(time * 140f) * (2.6f * scale);
        var redCol = ChatVisuals.Color(ChatVisuals.Hex(0xFF1F38, 0.72f * alpha));
        var cyanCol = ChatVisuals.Color(ChatVisuals.Hex(0x4EE8FF, 0.52f * alpha));
        ChatVisuals.AddBoldText(
            draw,
            pos + new Vector2(jitter + 1.8f * scale, -0.8f * scale),
            fontSize,
            redCol,
            text,
            scale
        );
        ChatVisuals.AddBoldText(
            draw,
            pos + new Vector2(-jitter - 1.5f * scale, 0.7f * scale),
            fontSize,
            cyanCol,
            text,
            scale
        );
        ChatVisuals.AddBoldText(
            draw,
            pos + new Vector2(jitter * 0.5f, 0f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
            text,
            scale
        );
    }

    public static void DrawShakenSanTag(
        ImDrawListPtr draw,
        Vector2 rectMin,
        Vector2 rectMax,
        Vector2 textPos,
        float fontSize,
        string text,
        int san,
        float time,
        float alpha,
        float scale
    )
    {
        var severity = Math.Clamp((SubmergedMinSan - san) / 30f, 0f, 1f);
        var offset = Vector2.Zero;
        if (san <= ShakenTwitchSanThreshold)
        {
            var phase = time % 2.4f;
            if (phase < 0.12f)
            {
                var amp = (0.75f + (ShakenTwitchSanThreshold - san) / 15f * 0.85f) * scale;
                offset = new Vector2(MathF.Sin(time * 75f) * amp, MathF.Cos(time * 91f) * amp * 0.6f);
            }
        }

        var textColor = Vector4.Lerp(ChatVisuals.HeaderPink, ChatVisuals.Hex(0x9E1B2B), severity * 0.88f);
        draw.AddRectFilled(
            rectMin + offset,
            rectMax + offset,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
            4.5f * scale
        );
        ChatVisuals.AddBoldText(
            draw,
            textPos + offset,
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(textColor, alpha)),
            text,
            scale
        );
    }

    public static void DrawInvertedSanTag(
        ImDrawListPtr draw,
        Vector2 rectMin,
        Vector2 rectMax,
        Vector2 textPos,
        float fontSize,
        string text,
        int san,
        float time,
        float alpha,
        float scale
    )
    {
        var tremorAmp = san <= RollingMosaicSanThreshold ? 1.4f * scale : 0.65f * scale;
        var offset = new Vector2(MathF.Sin(time * 47f) * tremorAmp, MathF.Cos(time * 59f) * tremorAmp * 0.7f);
        draw.AddRectFilled(
            rectMin + offset,
            rectMax + offset,
            ChatVisuals.Color(ChatVisuals.Hex(0x0B0204, 0.94f * alpha)),
            4.5f * scale
        );
        draw.AddRect(
            rectMin + offset,
            rectMax + offset,
            ChatVisuals.Color(ChatVisuals.Hex(0xA81624, 0.80f * alpha)),
            4.5f * scale,
            ImDrawFlags.None,
            MathF.Max(1f, 1.1f * scale)
        );
        ChatVisuals.AddBoldText(
            draw,
            textPos + offset,
            fontSize,
            ChatVisuals.Color(ChatVisuals.Hex(0xE82538, alpha)),
            text,
            scale
        );
    }

    public static void DrawHorrorCloseButton(
        ImDrawListPtr draw,
        Vector2 closePos,
        float btnSize,
        bool hovered,
        bool active,
        float time,
        float scale
    )
    {
        var bg = active ? ChatVisuals.Hex(0x4A050C, 0.96f) : ChatVisuals.Hex(0x7A0C18, 0.92f);
        draw.AddRectFilled(closePos, closePos + new Vector2(btnSize), ChatVisuals.Color(bg), 6f * scale);
        var tremor =
            hovered || active
                ? new Vector2(MathF.Sin(time * 68f) * 1.6f * scale, MathF.Cos(time * 79f) * 1.6f * scale)
                : Vector2.Zero;
        ChatVisuals.DrawCloseIcon(
            draw,
            closePos + new Vector2(btnSize * 0.5f) + tremor,
            14f * scale,
            ChatVisuals.Color(ChatVisuals.Hex(0xFF4252)),
            MathF.Max(1.6f, 1.9f * scale)
        );
    }

    public static void DrawIconPreviewHorrorFrame(
        ImDrawListPtr draw,
        Vector2 origin,
        float size,
        float time,
        float scale,
        out Vector2 jitterOffset
    )
    {
        jitterOffset = new Vector2(MathF.Sin(time * 52f) * 1.8f * scale, MathF.Cos(time * 61f) * 1.8f * scale);
        var pulse = 0.5f + 0.5f * MathF.Sin(time * 7.5f);
        draw.AddRectFilled(
            origin - new Vector2(4f * scale),
            origin + new Vector2(size + 4f * scale),
            ChatVisuals.Color(ChatVisuals.Hex(0x6E0A14, 0.22f + 0.16f * pulse)),
            6f * scale
        );
    }

    public static void DrawPhantomTypingBubble(
        ImDrawListPtr draw,
        Vector2 bubblePos,
        Vector2 bubbleSize,
        float time,
        float scale
    )
    {
        draw.AddRectFilled(
            bubblePos,
            bubblePos + bubbleSize,
            ChatVisuals.Color(ChatVisuals.Hex(0x2B1418, 0.94f)),
            9f * scale
        );
        var dotRadius = 3.2f * scale;
        var spacing = 11f * scale;
        var centerY = bubblePos.Y + bubbleSize.Y * 0.5f;
        var startX = bubblePos.X + bubbleSize.X * 0.5f - spacing;
        for (var i = 0; i < 3; i++)
        {
            var wave = MathF.Sin(time * 5.2f - i * 0.85f);
            var bounce = wave * 2.4f * scale;
            var alpha = 0.55f + 0.45f * MathF.Max(0f, wave);
            draw.AddCircleFilled(
                new Vector2(startX + i * spacing, centerY - bounce),
                dotRadius,
                ChatVisuals.Color(ChatVisuals.Hex(0xE84A5A, alpha))
            );
        }
    }

    public static void DrawBubbleBloodShadow(ImDrawListPtr draw, Vector2 bubblePos, Vector2 bubbleSize, float scale)
    {
        var spread = 2.6f * scale;
        draw.AddRectFilled(
            bubblePos - new Vector2(spread, spread * 0.6f),
            bubblePos + bubbleSize + new Vector2(spread, spread),
            ChatVisuals.Color(ChatVisuals.Hex(0x7A0914, 0.24f)),
            11f * scale
        );
    }

    private static void DrawHeaderFlowers(
        ImDrawListPtr draw,
        Vector2 winPos,
        float width,
        float height,
        float time,
        float scale,
        bool withered
    )
    {
        var usableWidth = MathF.Max(1f, width - 86f * scale);
        var count = Math.Clamp((int)(usableWidth / (76f * scale)), 4, 10);
        var colors = withered ? WitheredFlowerColors : SubmergedFlowerColors;
        var leafColor = withered ? ChatVisuals.Hex(0x6D6354, 0.42f) : ChatVisuals.Hex(0xA4E8B6, 0.50f);
        var centerColor = withered ? ChatVisuals.Hex(0x523E38, 0.62f) : ChatVisuals.Hex(0xFFE37A, 0.78f);

        for (var i = 0; i < count; i++)
        {
            var t = (i + 0.55f) / count;
            var baseX = winPos.X + 42f * scale + t * MathF.Max(1f, usableWidth - 54f * scale);
            var rowOffset = (i % 3) switch
            {
                0 => 0.28f,
                1 => 0.70f,
                _ => 0.46f,
            };
            var phase = i * 1.37f;
            var swayX = MathF.Sin(time * (withered ? 0.75f : 1.35f) + phase) * (withered ? 1.5f : 2.6f) * scale;
            var swayY = MathF.Cos(time * (withered ? 0.60f : 1.15f) + phase) * (withered ? 1.2f : 2.0f) * scale;
            var center = new Vector2(baseX + swayX, winPos.Y + height * rowOffset + swayY);
            var radius = (i % 2 == 0 ? 5.6f : 4.4f) * scale;
            var petalColor = ChatVisuals.WithAlpha(colors[i % colors.Length], withered ? 0.54f : 0.60f);

            if (!withered)
            {
                var leafAngle = phase + 0.4f;
                var leafDir = new Vector2(MathF.Cos(leafAngle), MathF.Sin(leafAngle));
                draw.AddCircleFilled(center + leafDir * (radius * 1.18f), radius * 0.42f, ChatVisuals.Color(leafColor));
                draw.AddCircleFilled(center - leafDir * (radius * 1.12f), radius * 0.36f, ChatVisuals.Color(leafColor));
                for (var p = 0; p < 5; p++)
                {
                    var angle = phase + p * (MathF.PI * 2f / 5f) + time * 0.18f;
                    var petalPos = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (radius * 0.72f);
                    draw.AddCircleFilled(petalPos, radius * 0.52f, ChatVisuals.Color(petalColor));
                }
                draw.AddCircleFilled(center, radius * 0.36f, ChatVisuals.Color(centerColor));
            }
            else
            {
                draw.AddLine(
                    center + new Vector2(0f, radius * 0.4f),
                    center + new Vector2(radius * 0.35f, radius * 1.65f),
                    ChatVisuals.Color(leafColor),
                    MathF.Max(1f, 1.2f * scale)
                );
                for (var p = 0; p < 4; p++)
                {
                    var droopAngle = 0.25f + p * 0.72f;
                    var petalOffset = new Vector2(
                        MathF.Cos(droopAngle) * radius * 0.85f,
                        MathF.Abs(MathF.Sin(droopAngle)) * radius * 0.95f + radius * 0.15f
                    );
                    var petalCenter = center + petalOffset;
                    var a = droopAngle + 0.5f;
                    var axisX = new Vector2(MathF.Cos(a), MathF.Sin(a)) * (radius * 0.54f);
                    var axisY = new Vector2(-MathF.Sin(a), MathF.Cos(a)) * (radius * 0.28f);
                    draw.AddQuadFilled(
                        petalCenter - axisX,
                        petalCenter + axisY,
                        petalCenter + axisX,
                        petalCenter - axisY,
                        ChatVisuals.Color(petalColor)
                    );
                }
                draw.AddCircleFilled(center, radius * 0.32f, ChatVisuals.Color(centerColor));
                if (i % 2 == 0)
                {
                    var fall = ((time * 0.28f + i * 0.31f) % 1f);
                    var fallenPos = center + new Vector2(MathF.Sin(time + i) * 6f * scale, fall * height * 0.65f);
                    draw.AddCircleFilled(
                        fallenPos,
                        radius * 0.24f,
                        ChatVisuals.Color(ChatVisuals.WithAlpha(colors[i % colors.Length], (1f - fall) * 0.45f))
                    );
                }
            }
        }
    }

    private static void DrawHeaderMosaic(
        ImDrawListPtr draw,
        Vector2 winPos,
        float width,
        float height,
        float time,
        float scale
    )
    {
        var tileSize = MathF.Max(5f, 7.5f * scale);
        var cols = Math.Clamp((int)(width / tileSize), 12, 96);
        var rows = Math.Clamp((int)(height / tileSize), 3, 8);
        var tick = (int)MathF.Floor(time * 5.5f);

        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < cols; c++)
            {
                var h = Mix64((ulong)(c * 73 + r * 313) ^ 0x517CC1B727220A95UL);
                if ((h & 7UL) > 2UL)
                    continue;
                var animHash = Mix64(h ^ (ulong)(tick + (c % 5)));
                var writheX = MathF.Sin(time * 4.2f + (h & 31UL)) * 2.2f * scale;
                var writheY = MathF.Cos(time * 3.7f + ((h >> 5) & 31UL)) * 1.8f * scale;
                var w = tileSize * (0.72f + 0.48f * ((animHash & 15UL) / 15f));
                var cellMin = new Vector2(winPos.X + c * tileSize + writheX, winPos.Y + r * tileSize + writheY);
                var baseCol = MosaicColors[(int)((animHash >> 4) % (ulong)MosaicColors.Length)];
                var alpha = 0.24f + 0.30f * (((animHash >> 8) & 15UL) / 15f);
                draw.AddRectFilled(
                    cellMin,
                    cellMin + new Vector2(w, w),
                    ChatVisuals.Color(ChatVisuals.WithAlpha(baseCol, alpha))
                );
            }
        }
    }
}
