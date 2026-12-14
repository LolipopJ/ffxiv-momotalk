using System.Numerics;

namespace FFXIVMomoTalk.Windows;

internal enum AliceSanTier
{
    Submerged,
    Shaken,
    Awakened,
}

internal enum AliceEndingKind
{
    None,
    Bad,
    True,
}

internal static partial class AliceTalkTheme
{
    public const int InitialSan = 100;
    public const int SanTagThreshold = 50;
    public const int SubmergedMinSan = 31;
    public const int ShakenMinSan = 1;
    public const int RollingMosaicSanThreshold = -50;
    public const int DeadSilenceSanThreshold = -90;
    public const int BlackoutSanThreshold = -100;
    public const string AwakenedHeaderTitle = "???Talk";
    public const float AwakenedTransitionFadeDuration = 0.18f;
    public const float AwakenedTransitionZoomDuration = 0.36f;
    public const float AwakenedTransitionSwitchDelay = 0.95f;
    public const float AwakenedTransitionSwitchTime = AwakenedTransitionZoomDuration + AwakenedTransitionSwitchDelay;
    public const float AwakenedTransitionTotalDuration = 2.65f;
    public const double TrueEndingChance = 0.10;
    public const float EndingFadeToBlackDuration = 0.30f;
    public const float BadEndingStage1End = 1.45f;
    public const float BadEndingStage2End = 2.60f;
    public const float BadEndingTotalDuration = 3.90f;
    public const float TrueEndingBlackHoldEnd = 1.75f;
    public const float TrueEndingWhiteFadeEnd = 2.35f;
    public const float TrueEndingImage1End = 4.55f;
    public const float TrueEndingImage2End = 6.75f;
    public const float TrueEndingImage3End = 9.15f;
    public const float TrueEndingTotalDuration = 9.55f;
    public const int ShakenTwitchSanThreshold = 15;
    public const float ShakenPulseDuration = 0.38f;
    public const float CrimsonFlashDuration = 0.07f;
    public const int MinTabSanLoss = 2;
    public const int MaxTabSanLoss = 8;
    public const double ShakenGarbleChance = 0.20;
    public const double AwakenedGarbleChance = 0.80;
    public const double AwakenedWhisperRatio = 0.12;

    private const string GarbleAlphabet =
        "锟斤拷烫屯縺繧繝ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉﾊﾋﾌﾍﾎﾏﾐﾑﾒﾓﾔﾕﾖﾗﾘﾙﾚﾛﾜﾝ#@%&?!*~/\\|+=;:[]{}<>^■□◆◇※†‡§¶¿¡";

    private static readonly EasterEggLocalizedText[] Whispers =
    [
        EasterEggLocalizedText.Localized("Where is Alice?", "アリスはどこ？", "爱丽丝在哪？", "愛麗絲在哪？"),
        EasterEggLocalizedText.Localized("Who are you looking at?", "誰を見ているの？", "你在看谁？", "你在看誰？"),
        EasterEggLocalizedText.Localized("Don't close it.", "閉じないで", "不要关掉", "不要關掉"),
        EasterEggLocalizedText.Localized("Find her.", "見つけて", "找到她", "找到她"),
        EasterEggLocalizedText.Localized("Don't look back.", "後ろを見ないで", "不要回头", "不要回頭"),
        EasterEggLocalizedText.Localized(
            "My dearest Alice...",
            "愛しのアリス……",
            "我心爱的爱丽丝……",
            "我心愛的愛麗絲……"
        ),
        EasterEggLocalizedText.Localized("Have you seen her?", "彼女を見た？", "你看到她了吗？", "你看到她了嗎？"),
    ];

    private static readonly EasterEggLocalizedText TimeDividerEllipsis = EasterEggLocalizedText.Localized(
        "...",
        "……",
        "……",
        "……"
    );

    private static readonly EasterEggLocalizedText TimeDividerJustNow = EasterEggLocalizedText.Localized(
        "just now...",
        "さっき……",
        "刚才……",
        "剛才……"
    );

    private static readonly EasterEggLocalizedText TimeDividerYesterday = EasterEggLocalizedText.Localized(
        "yesterday?",
        "昨日？",
        "昨天？",
        "昨天？"
    );

    private static readonly EasterEggLocalizedText ShakenComposerPlaceholder = EasterEggLocalizedText.Localized(
        "...who is it?",
        "……誰？",
        "……是谁？",
        "……是誰？"
    );

    private static readonly EasterEggLocalizedText AwakenedComposerPlaceholder = EasterEggLocalizedText.Localized(
        "Where is Alice?",
        "アリスはどこにいるの？",
        "爱丽丝在哪里？",
        "愛麗絲在哪裡？"
    );

    public static readonly EasterEggGreetingLine DefaultGreeting = new(
        EasterEggLocalizedText.Localized(
            "Where is my dearest Alice?",
            "愛しのアリス、どこにいるの？",
            "我心爱的爱丽丝，在哪里？",
            "我心愛的愛麗絲，在哪裡？"
        ),
        EasterEggLocalizedText.Localized(
            "Ah, I must find her quickly...",
            "ああ、早く見つけないと......",
            "啊啊，不快点找到可不行......",
            "啊啊，不快點找到可不行......"
        )
    );

    public static IEnumerable<EasterEggLocalizedText> EnumerateInternalLocalizedTexts()
    {
        foreach (var whisper in Whispers)
            yield return whisper;

        yield return TimeDividerEllipsis;
        yield return TimeDividerJustNow;
        yield return TimeDividerYesterday;
        yield return ShakenComposerPlaceholder;
        yield return AwakenedComposerPlaceholder;
    }

    public static AliceSanTier GetTier(int san) =>
        san >= SubmergedMinSan ? AliceSanTier.Submerged
        : san >= ShakenMinSan ? AliceSanTier.Shaken
        : AliceSanTier.Awakened;

    public static bool ShouldShowSanTag(int san) => san <= SanTagThreshold;

    public static bool ShouldUseInvertedSanTag(int san) => san <= 0;

    public static bool ShouldUseRollingMosaicOverlay(int san) => san <= RollingMosaicSanThreshold;

    public static bool ShouldUseDeadSilence(int san) => san <= DeadSilenceSanThreshold && san > BlackoutSanThreshold;

    public static bool ShouldTriggerBlackout(int san) => san <= BlackoutSanThreshold;

    public static AliceEndingKind RollEnding(double randomUnit) =>
        randomUnit >= 0.0 && randomUnit < TrueEndingChance ? AliceEndingKind.True : AliceEndingKind.Bad;

    public static float GetShakenCornerOpacity(int san)
    {
        if (san < ShakenMinSan || san >= SubmergedMinSan)
            return 0f;

        var severity = Math.Clamp((SubmergedMinSan - san) / 30f, 0.03f, 1f);
        return 0.16f + severity * 0.62f;
    }

    public static float GetShakenCornerDistortion(int san)
    {
        if (san < ShakenMinSan || san > ShakenTwitchSanThreshold)
            return 0f;

        return Math.Clamp((ShakenTwitchSanThreshold + 1 - san) / (float)ShakenTwitchSanThreshold, 0f, 1f);
    }

    public static bool ShouldUseSevereHorror(int san) => san <= RollingMosaicSanThreshold;

    public static string FormatSanTag(int san) => $"SAN: {san}";

    public static string GetHeaderTitle(AliceSanTier tier, string defaultTitle) =>
        tier == AliceSanTier.Awakened ? AwakenedHeaderTitle : defaultTitle;

    public static string GetDisplayHeaderTitle(AliceSanTier tier, int san, double time, string defaultTitle)
    {
        if (tier == AliceSanTier.Awakened)
            return AwakenedHeaderTitle;
        if (tier != AliceSanTier.Shaken)
            return defaultTitle;

        var cycle = san <= ShakenTwitchSanThreshold ? 6.5 : 8.5;
        var phase = ((time % cycle) + cycle) % cycle;
        if (phase >= 0.11)
            return defaultTitle;

        var bucket = (long)Math.Floor(time / cycle);
        var idx = (int)(Mix64((ulong)bucket ^ 0x9B05688C2B3E6C1FUL) % 3UL);
        return idx switch
        {
            0 => "A1iceTalk",
            1 => "Alice...?",
            _ => "Alice?alk",
        };
    }

    public static string MaybeDistortTimeDivider(string label, long sentAt, int sessionSeed, int san)
    {
        if (san < ShakenMinSan || san >= SubmergedMinSan || string.IsNullOrEmpty(label))
            return label;

        var severity = Math.Clamp((SubmergedMinSan - san) / 30.0, 0.03, 1.0);
        var chance = 0.16 + severity * 0.22;
        var h = Mix64(((ulong)(uint)sessionSeed << 32) ^ (ulong)sentAt ^ 0x5BE0CD19137E2179UL);
        var unit = (h >> 11) * (1.0 / (1UL << 53));
        if (unit >= chance)
            return label;

        return ((h >> 4) % 3UL) switch
        {
            0 => $"{label}{TimeDividerEllipsis.Resolve()}",
            1 => TimeDividerJustNow.Resolve(),
            _ => TimeDividerYesterday.Resolve(),
        };
    }

    public static string GetSanTagText(int san, double time)
    {
        if (san > RollingMosaicSanThreshold)
            return FormatSanTag(san);

        // Briefly flash SAN: NaN or SAN: ??? for 1-2 frames every few seconds to foreshadow -100.
        var slot = (long)Math.Floor(time * 9.0);
        var h = Mix64((ulong)slot ^ 0x428A2F98D728AE22UL);
        if ((h % 37UL) == 0UL)
            return ((h >> 8) & 1UL) == 0UL ? "SAN: NaN" : "SAN: ???";

        return FormatSanTag(san);
    }

    public static string GetComposerPlaceholder(AliceSanTier tier, string defaultHint) =>
        tier switch
        {
            AliceSanTier.Shaken => ShakenComposerPlaceholder.Resolve(),
            AliceSanTier.Awakened => AwakenedComposerPlaceholder.Resolve(),
            _ => defaultHint,
        };

    public static int RollTabSanLoss(Random random) => random.Next(MinTabSanLoss, MaxTabSanLoss + 1);

    public static MomoThemePalette? GetPaletteOverride(AliceSanTier tier) =>
        tier switch
        {
            AliceSanTier.Shaken => ChatVisuals.AliceShakenPalette,
            AliceSanTier.Awakened => ChatVisuals.AliceAwakenedPalette,
            _ => null,
        };

    public static double GetGarbleChance(AliceSanTier tier) =>
        tier switch
        {
            AliceSanTier.Shaken => ShakenGarbleChance,
            AliceSanTier.Awakened => AwakenedGarbleChance,
            _ => 0.0,
        };

    public static string MaybeGarbleMessage(string text, long messageId, int sessionSeed, AliceSanTier tier)
    {
        if (tier == AliceSanTier.Submerged || string.IsNullOrEmpty(text))
            return text;

        var chance = GetGarbleChance(tier);
        var rollState = Mix64(((ulong)(uint)sessionSeed << 32) ^ (ulong)messageId ^ 0x9E3779B97F4A7C15UL);
        var unit = (rollState >> 11) * (1.0 / (1UL << 53));
        if (unit >= chance)
            return text;

        // In Awakened tier, a fraction of corrupted messages become eerie Alice whispers.
        if (tier == AliceSanTier.Awakened && unit < chance * AwakenedWhisperRatio)
        {
            var wIdx = (int)(Mix64(rollState ^ 0x7137449123EF65CDUL) % (ulong)Whispers.Length);
            return Whispers[wIdx].Resolve();
        }

        return GarbleText(text, rollState ^ ((ulong)tier * 0xBF58476D1CE4E5B9UL));
    }

    public static bool IsPhantomTypingActive(int san, double time)
    {
        if (san > 0)
            return false;

        var cycle = san <= RollingMosaicSanThreshold ? 9.5 : 14.0;
        var activeWindow = san <= RollingMosaicSanThreshold ? 2.2 : 1.7;
        var phase = ((time % cycle) + cycle) % cycle;
        return phase >= cycle - activeWindow;
    }

    public static bool TryGetPeripheralGlitch(
        int rowHash,
        int san,
        double time,
        out string? glitchedSubtitle,
        out string? glitchedTag
    )
    {
        glitchedSubtitle = null;
        glitchedTag = null;
        if (san > 0)
            return false;

        // Rotate peripheral corruption subtly every ~1.4s on a small fraction of unfocused rows.
        var bucket = (long)Math.Floor(time / 1.4);
        var h = Mix64((ulong)(uint)rowHash ^ ((ulong)bucket * 0x9E3779B97F4A7C15UL));
        var mod = san <= RollingMosaicSanThreshold ? 6UL : 11UL;
        if ((h % mod) != 0UL)
            return false;

        glitchedTag = ((h >> 5) & 1UL) == 0UL ? "??:??" : "NaN";
        glitchedSubtitle =
            ((h >> 7) & 3UL) == 0UL
                ? Whispers[(int)((h >> 10) % (ulong)Whispers.Length)].Resolve()
                : GarbleText("............", h ^ 0xB5C0FBCFEC4D3B2FUL);
        return true;
    }

    public static Vector2 GetBubbleHorrorOffset(
        long messageId,
        int sessionSeed,
        int san,
        float scale,
        out bool hasBloodShadow
    )
    {
        hasBloodShadow = false;
        if (san > RollingMosaicSanThreshold)
            return Vector2.Zero;

        var h = Mix64(((ulong)(uint)sessionSeed << 32) ^ (ulong)messageId ^ 0xE9B5DBA58189DBBCUL);
        if ((h % 3UL) != 0UL)
            return Vector2.Zero;

        hasBloodShadow = true;
        var dir = ((h >> 4) & 1UL) == 0UL ? 1f : -1f;
        var mag = (2.2f + ((h >> 6) & 7UL) * 0.45f) * scale;
        return new Vector2(dir * mag, 0f);
    }

    private static string GarbleText(string text, ulong seed)
    {
        var state = seed == 0 ? 0xD1B54A32D192ED03UL : seed;
        return string.Create(text.Length, (text, state), static (span, arg) =>
        {
            var src = arg.text;
            var s = arg.state;
            var alphabet = GarbleAlphabet;
            for (var i = 0; i < src.Length; i++)
            {
                var ch = src[i];
                if (ch is '\n' or '\r')
                {
                    span[i] = ch;
                    continue;
                }

                s = Mix64(s + (ulong)i + 0x9E3779B97F4A7C15UL);
                if (char.IsWhiteSpace(ch) && (s & 3UL) == 0UL)
                {
                    span[i] = ' ';
                    continue;
                }

                span[i] = alphabet[(int)(s % (ulong)alphabet.Length)];
            }
        });
    }

    private static ulong Mix64(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }
}
