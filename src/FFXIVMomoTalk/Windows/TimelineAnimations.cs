using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed class TimelineAnimations
{
    internal const float TypingEnterDuration = 0.22f;
    internal const float TypingExitDuration = 0.16f;
    internal const float MessageEnterDuration = 0.26f;
    internal const float MessageStaggerDelay = 0.045f;
    internal const float MaxMessageStaggerDelay = 0.135f;
    internal const double ContinuityThresholdSeconds = 0.35;

    private readonly List<MessagePopEntry> messageAnims = new();
    private ConversationKey? activeConversation;
    private double? lastFrameTime;
    private float typingProgress;
    private bool typingEntering;

    public BubblePopVisual TypingVisual { get; private set; }

    public bool HasActiveLayoutAnimation => (typingProgress > 0f && typingProgress < 1f) || messageAnims.Count > 0;

    public bool HasActiveMessageAnimations => messageAnims.Count > 0;

    public void Reset()
    {
        activeConversation = null;
        lastFrameTime = null;
        typingProgress = 0f;
        typingEntering = false;
        TypingVisual = default;
        messageAnims.Clear();
    }

    public void RemoveMessage(long messageId)
    {
        for (var i = messageAnims.Count - 1; i >= 0; i--)
        {
            if (messageAnims[i].MessageId == messageId)
                messageAnims.RemoveAt(i);
        }
    }

    public void BeginFrame(
        double nowSeconds,
        ConversationKey conversation,
        bool showTyping,
        bool snapHideTyping,
        bool canAnimateIncoming,
        IReadOnlyList<long> arrivedIncomingIds,
        float scale
    )
    {
        var continuous =
            activeConversation == conversation
            && lastFrameTime is { } prevTime
            && nowSeconds >= prevTime
            && nowSeconds - prevTime <= ContinuityThresholdSeconds;

        if (!continuous)
        {
            activeConversation = conversation;
            lastFrameTime = nowSeconds;
            typingProgress = showTyping ? 1f : 0f;
            typingEntering = showTyping;
            messageAnims.Clear();
            TypingVisual = EvaluateTypingVisual(typingProgress, typingEntering, scale);
            return;
        }

        var dt = Math.Clamp((float)(nowSeconds - lastFrameTime!.Value), 0.0001f, 0.05f);
        lastFrameTime = nowSeconds;

        if (showTyping)
        {
            typingEntering = true;
            typingProgress = MathF.Min(1f, typingProgress + dt / TypingEnterDuration);
        }
        else if (snapHideTyping)
        {
            typingEntering = false;
            typingProgress = 0f;
        }
        else
        {
            typingEntering = false;
            typingProgress = MathF.Max(0f, typingProgress - dt / TypingExitDuration);
        }

        for (var i = messageAnims.Count - 1; i >= 0; i--)
        {
            var next = messageAnims[i].Elapsed + dt;
            if (next >= MessageEnterDuration)
                messageAnims.RemoveAt(i);
            else
                messageAnims[i] = messageAnims[i] with { Elapsed = next };
        }

        if (canAnimateIncoming && arrivedIncomingIds.Count > 0)
        {
            var staggerIndex = 0;
            foreach (var id in arrivedIncomingIds)
            {
                if (ContainsMessage(id))
                    continue;

                var delay = MathF.Min(staggerIndex * MessageStaggerDelay, MaxMessageStaggerDelay);
                var initialElapsed = MathF.Min(dt, 0.016f) - delay;
                messageAnims.Add(new MessagePopEntry(id, initialElapsed));
                staggerIndex++;
            }
        }

        TypingVisual = EvaluateTypingVisual(typingProgress, typingEntering, scale);
    }

    public bool TryGetMessageVisual(long messageId, float scale, out BubblePopVisual visual)
    {
        for (var i = 0; i < messageAnims.Count; i++)
        {
            if (messageAnims[i].MessageId == messageId)
            {
                visual = EvaluateMessageVisual(messageAnims[i].Elapsed, scale);
                return true;
            }
        }

        visual = BubblePopVisual.Full;
        return false;
    }

    private bool ContainsMessage(long messageId)
    {
        for (var i = 0; i < messageAnims.Count; i++)
        {
            if (messageAnims[i].MessageId == messageId)
                return true;
        }

        return false;
    }

    internal static BubblePopVisual EvaluateTypingVisual(float progress, bool entering, float scale)
    {
        var t = Math.Clamp(progress, 0f, 1f);
        if (t <= 0f)
            return default;
        if (t >= 1f)
            return BubblePopVisual.Full;

        var ease = EaseOutCubic(t);
        var alpha = EaseOutCubic(Math.Clamp(t / 0.72f, 0f, 1f));
        var bubbleScale = entering ? Lerp(0.84f, 1f, EaseOutBack(t, 1.15f)) : Lerp(0.88f, 1f, ease);
        var avatarScale = Lerp(0.88f, 1f, ease);
        var slideY = (1f - ease) * 8f * scale;
        return new BubblePopVisual(ease, alpha, bubbleScale, avatarScale, slideY);
    }

    internal static BubblePopVisual EvaluateMessageVisual(float elapsed, float scale)
    {
        if (elapsed <= 0f)
            return default;
        if (elapsed >= MessageEnterDuration)
            return BubblePopVisual.Full;

        var t = Math.Clamp(elapsed / MessageEnterDuration, 0f, 1f);
        var ease = EaseOutCubic(t);
        var alpha = EaseOutCubic(Math.Clamp(t / 0.65f, 0f, 1f));
        var bubbleScale = Lerp(0.86f, 1f, EaseOutBack(t, 1.05f));
        var avatarScale = Lerp(0.88f, 1f, ease);
        var slideY = (1f - ease) * 10f * scale;
        return new BubblePopVisual(ease, alpha, bubbleScale, avatarScale, slideY);
    }

    private static float EaseOutCubic(float t)
    {
        var inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        var u = t - 1f;
        return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private readonly record struct MessagePopEntry(long MessageId, float Elapsed);

    internal readonly record struct BubblePopVisual(
        float HeightFactor,
        float Alpha,
        float BubbleScale,
        float AvatarScale,
        float SlideY
    )
    {
        public static readonly BubblePopVisual Full = new(1f, 1f, 1f, 1f, 0f);

        public bool IsVisible => HeightFactor > 0.0005f || Alpha > 0.0005f;

        public bool NeedsTransform =>
            Alpha < 0.999f
            || MathF.Abs(BubbleScale - 1f) > 0.0005f
            || MathF.Abs(AvatarScale - 1f) > 0.0005f
            || SlideY > 0.0005f;
    }
}
