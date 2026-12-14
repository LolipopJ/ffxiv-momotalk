using System.Numerics;

namespace FFXIVMomoTalk.Windows;

internal readonly record struct AemeathSpriteClip(
    int Row,
    int FrameCount,
    float Fps,
    int ContentX,
    int ContentY,
    int ContentW,
    int ContentH
);

internal enum AemeathIdleMode
{
    Hidden,
    Launching,
    Flying,
    Posing,
    Returning,
}

internal static class AemeathIdleTheme
{
    public const int Columns = 8;
    public const int Rows = 15;
    public const int CellWidth = 60;
    public const int CellHeight = 65;
    public const float CellAspect = (float)CellWidth / CellHeight;

    // Semantic row indices (0-based, matching rows 1..15 of aemeath-spritesheet.webp).
    public const int RowIdleStand = 0; // 1. 原地站立
    public const int RowFlyRight = 1; // 2. 向右飞翔
    public const int RowFlyLeft = 2; // 3. 向左飞翔
    public const int RowFlustered = 3; // 4. 原地不知所措
    public const int RowExercise = 4; // 5. 原地体操
    public const int RowEmoteQuestion = 5; // 6. 小表情问号
    public const int RowEmoteSweat = 6; // 7. 小表情流汗
    public const int RowActCool = 7; // 8. 原地耍酷
    public const int RowHappy = 8; // 9. 原地高兴
    public const int RowSuperExcited = 9; // 10. 原地超激动
    public const int RowEmoteHeart = 10; // 11. 小表情爱心
    public const int RowEmoteWink = 11; // 12. 小表情Wink
    public const int RowEmoteSorry = 12; // 13. 小表情对不起
    public const int RowEmoteSuperSorry = 13; // 14. 小表情超抱歉
    public const int RowEmotePressButton = 14; // 15. 小表情按按钮

    public const double IdleTriggerSeconds = 10.0;
    public const float LaunchDuration = 0.55f;
    public const float ReturnDuration = 0.36f;
    public const float SpriteHeight = 76f;
    public const float EdgeMargin = 14f;
    public const float BottomMargin = 12f;
    public const int MinPoseChainCount = 1;
    public const int MaxPoseChainCount = 3;

    public static readonly EasterEggGreetingLine DefaultGreeting = new(
        EasterEggLocalizedText.Localized(
            "Aemeath rules the internet",
            "ネットではエイメスが最強",
            "爱弥斯在网上就是爹",
            "愛彌斯在網上就是爹"
        ),
        EasterEggLocalizedText.Localized(
            "Aemeath does whatever she wants",
            "エイメスはやりたいことをやる",
            "爱弥斯想干什么就干什么",
            "愛彌斯想幹什麼就幹什麼"
        )
    );

    // Each row in aemeath-spritesheet.webp (480x975, 8x15 cells of 60x65) is one animation clip
    // with its own valid frame count; trailing empty cells are never sampled.
    public static readonly IReadOnlyList<AemeathSpriteClip> Clips =
    [
        new(RowIdleStand, 6, 5f, 1, 11, 58, 53),
        new(RowFlyRight, 8, 7f, 3, 2, 54, 62),
        new(RowFlyLeft, 8, 7f, 3, 2, 54, 62),
        new(RowFlustered, 4, 5f, 1, 10, 58, 54),
        new(RowExercise, 5, 5.5f, 1, 0, 58, 65),
        new(RowEmoteQuestion, 8, 5.5f, 10, 22, 40, 43),
        new(RowEmoteSweat, 6, 5f, 10, 24, 40, 41),
        new(RowActCool, 6, 5.5f, 1, 19, 58, 45),
        new(RowHappy, 6, 6f, 1, 2, 58, 62),
        new(RowSuperExcited, 8, 7f, 0, 3, 60, 60),
        new(RowEmoteHeart, 8, 5.5f, 11, 28, 39, 37),
        new(RowEmoteWink, 8, 5.5f, 11, 28, 39, 37),
        new(RowEmoteSorry, 8, 5.5f, 11, 30, 39, 35),
        new(RowEmoteSuperSorry, 8, 5.5f, 11, 35, 38, 30),
        new(RowEmotePressButton, 8, 6.5f, 11, 28, 39, 37),
    ];

    // All 13 non-flight animations; RowActCool (8. 原地耍酷) is index 0 so it serves as the entry icon.
    public static readonly IReadOnlyList<int> NonFlightRows =
    [
        RowActCool,
        RowIdleStand,
        RowFlustered,
        RowExercise,
        RowEmoteQuestion,
        RowEmoteSweat,
        RowHappy,
        RowSuperExcited,
        RowEmoteHeart,
        RowEmoteWink,
        RowEmoteSorry,
        RowEmoteSuperSorry,
        RowEmotePressButton,
    ];

    public static AemeathSpriteClip GetClip(int row) => Clips[Math.Clamp(row, 0, Clips.Count - 1)];

    public static int GetFlightRow(bool movingRight) => movingRight ? RowFlyRight : RowFlyLeft;

    public static int RollPoseChainCount(Random random) => random.Next(MinPoseChainCount, MaxPoseChainCount + 1);

    public static int GetFrameIndex(AemeathSpriteClip clip, double elapsedSeconds)
    {
        if (clip.FrameCount <= 1 || clip.Fps <= 0f)
            return 0;

        var raw = (int)Math.Floor(Math.Max(0.0, elapsedSeconds) * clip.Fps);
        return raw % clip.FrameCount;
    }

    public static (Vector2 Uv0, Vector2 Uv1) GetFrameUv(
        int row,
        int frameIndex,
        bool flipHorizontal,
        int textureWidth,
        int textureHeight
    )
    {
        var clip = GetClip(row);
        var col = clip.FrameCount > 1 ? ((frameIndex % clip.FrameCount) + clip.FrameCount) % clip.FrameCount : 0;
        var cellU = 1f / Columns;
        var cellV = 1f / Rows;
        var insetX = textureWidth > 0 ? 0.5f / textureWidth : 0f;
        var insetY = textureHeight > 0 ? 0.5f / textureHeight : 0f;

        var u0 = col * cellU + insetX;
        var u1 = (col + 1) * cellU - insetX;
        var v0 = clip.Row * cellV + insetY;
        var v1 = (clip.Row + 1) * cellV - insetY;

        return flipHorizontal ? (new Vector2(u1, v0), new Vector2(u0, v1)) : (new Vector2(u0, v0), new Vector2(u1, v1));
    }

    public static (Vector2 Uv0, Vector2 Uv1, Vector2 OffsetRatio, Vector2 SizeRatio) GetTightFrameUv(
        int row,
        int frameIndex,
        bool flipHorizontal,
        int textureWidth,
        int textureHeight
    )
    {
        var clip = GetClip(row);
        var col = clip.FrameCount > 1 ? ((frameIndex % clip.FrameCount) + clip.FrameCount) % clip.FrameCount : 0;
        var sheetW = (float)(Columns * CellWidth);
        var sheetH = (float)(Rows * CellHeight);
        var insetX = textureWidth > 0 ? 0.5f / textureWidth : 0f;
        var insetY = textureHeight > 0 ? 0.5f / textureHeight : 0f;

        var u0 = (col * CellWidth + clip.ContentX) / sheetW + insetX;
        var u1 = (col * CellWidth + clip.ContentX + clip.ContentW) / sheetW - insetX;
        var v0 = (clip.Row * CellHeight + clip.ContentY) / sheetH + insetY;
        var v1 = (clip.Row * CellHeight + clip.ContentY + clip.ContentH) / sheetH - insetY;

        var maxDim = MathF.Max(clip.ContentW, clip.ContentH);
        var sizeRatio = new Vector2(clip.ContentW / maxDim, clip.ContentH / maxDim);
        var offsetRatio = (Vector2.One - sizeRatio) * 0.5f;

        var uv0 = flipHorizontal ? new Vector2(u1, v0) : new Vector2(u0, v0);
        var uv1 = flipHorizontal ? new Vector2(u0, v1) : new Vector2(u1, v1);
        return (uv0, uv1, offsetRatio, sizeRatio);
    }

    public static (Vector2 Min, Vector2 Max) GetSpriteHitRect(Vector2 posMin, Vector2 posMax, int row, float padding)
    {
        var clip = GetClip(row);
        var size = posMax - posMin;
        var scaleX = size.X / CellWidth;
        var scaleY = size.Y / CellHeight;
        var pad = MathF.Max(0f, padding);
        var min = new Vector2(
            MathF.Max(posMin.X, posMin.X + clip.ContentX * scaleX - pad),
            MathF.Max(posMin.Y, posMin.Y + clip.ContentY * scaleY - pad)
        );
        var max = new Vector2(
            MathF.Min(posMax.X, posMin.X + (clip.ContentX + clip.ContentW) * scaleX + pad),
            MathF.Min(posMax.Y, posMin.Y + (clip.ContentY + clip.ContentH) * scaleY + pad)
        );
        return (min, max);
    }

    public static int PickNextNonFlightRow(int currentRow, Random random)
    {
        var count = NonFlightRows.Count;
        if (count <= 1)
            return NonFlightRows.Count == 1 ? NonFlightRows[0] : RowActCool;

        var currentIdx = -1;
        for (var i = 0; i < count; i++)
        {
            if (NonFlightRows[i] == currentRow)
            {
                currentIdx = i;
                break;
            }
        }

        if (currentIdx < 0)
            return NonFlightRows[random.Next(count)];

        var nextIdx = random.Next(count - 1);
        if (nextIdx >= currentIdx)
            nextIdx++;

        return NonFlightRows[nextIdx];
    }

    public static Vector2 GetPoseVisualOffset(int row, double elapsedSeconds, float scale)
    {
        var t = (float)Math.Max(0.0, elapsedSeconds);
        return row switch
        {
            RowHappy => new Vector2(0f, -MathF.Abs(MathF.Sin(t * 6.5f)) * 4.5f * scale),
            RowSuperExcited => new Vector2(
                MathF.Sin(t * 14f) * 1.4f * scale,
                -MathF.Abs(MathF.Sin(t * 9.5f)) * 6f * scale
            ),
            RowFlustered or RowEmoteSweat => new Vector2(MathF.Sin(t * 26f) * 1.6f * scale, 0f),
            RowExercise => new Vector2(
                MathF.Sin(t * 4.2f) * 2.2f * scale,
                -MathF.Abs(MathF.Sin(t * 4.2f)) * 2.6f * scale
            ),
            RowEmoteHeart or RowEmoteWink or RowActCool => new Vector2(0f, MathF.Sin(t * 3.2f) * 2.6f * scale),
            RowEmoteSorry or RowEmoteSuperSorry => new Vector2(0f, MathF.Abs(MathF.Sin(t * 4.8f)) * 1.8f * scale),
            RowEmotePressButton => Vector2.Zero,
            _ => new Vector2(0f, MathF.Sin(t * 2.2f) * 1.4f * scale),
        };
    }
}
