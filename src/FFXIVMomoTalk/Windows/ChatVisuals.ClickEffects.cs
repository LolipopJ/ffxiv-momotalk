using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed class ClickEffectEngine
{
    public const int MaxClickBursts = 24;
    public const int MaxDragShards = 36;

    public const float DiskLifetimeSeconds = 0.20f;
    public const float RingLifetimeSeconds = 0.60f;
    public const float ShardClickLifetimeMinSeconds = 0.60f;
    public const float ShardClickLifetimeMaxSeconds = 0.70f;
    public const float ShardDragLifetimeMinSeconds = 0.20f;
    public const float ShardDragLifetimeMaxSeconds = 0.40f;
    public const float DragShardSpacing = 32f;

    public const float DiskBaseRadius = 34f;
    public const float RingRadiusMin = 36f;
    public const float RingRadiusMax = 42.5f;
    public const float RingBandToOuterRadius = 0.05985738f;
    public const float RingAngularVelocityMultiplier = 11.170107f;
    public const float ShardClickSpawnRadius = 26f;
    public const float ShardClickSpeedMin = 28f;
    public const float ShardClickSpeedMax = 38f;
    public const float ShardDragSpawnRadius = 12f;
    public const float ShardDragSpeedMin = 18f;
    public const float ShardDragSpeedMax = 28f;
    public const float ShardSizeMin = 9f;
    public const float ShardSizeMax = 16.5f;
    public const float DragShardSizeMin = 6.5f;
    public const float DragShardSizeMax = 11.5f;

    private const int RingsPerBurst = 2;
    private const int ShardsPerClick = 4;
    private const float RingRotationDirection = -1f;

    private static readonly HermiteKey[] DiskScaleKeys =
    [
        new(0f, 0.32583582f, 2.4004734f, 2.4004734f),
        new(0.21392822f, 0.7159773f, 0.9115745f, 0.9115745f),
        new(1f, 1f, 0f, 0f),
    ];

    private static readonly LinearKey[] DiskAlphaKeys = [new(0f, 1f), new(0.1088273f, 1f), new(1f, 0f)];

    private static readonly HermiteKey[] RingScaleKeys =
    [
        new(0.007209778f, 0.42050898f, 2.4004734f, 2.4004734f),
        new(0.21392822f, 0.7159773f, 0.9115745f, 0.9115745f),
        new(1f, 1f, 0f, 0f),
    ];

    private static readonly HermiteKey[] RingDissolveKeys =
    [
        new(0f, 1f, 0f, 0f),
        new(0.2f, 0f, 0f, 2.4249368f),
        new(1f, 1f, 0.27735636f, 0.27735636f),
    ];

    private static readonly LinearKey[] RingAngularVelocityMinKeys = [new(0.14903903f, 1f), new(1f, 0.45561826f)];

    private static readonly LinearKey[] RingAngularVelocityMaxKeys =
    [
        new(0.15865384f, 0.79881656f),
        new(1f, -0.06509134f),
    ];

    private static readonly HermiteKey[] ShardScaleKeys =
    [
        new(0f, 0f, 0f, 0f),
        new(0.15445095f, 1f, 0f, 0f),
        new(1f, 0f, -2.1621501f, -2.1621501f),
    ];

    private static readonly LinearKey[] ShardAlphaKeys =
    [
        new(0f, 1f),
        new(0.2882429f, 1f),
        new(0.3647059f, 0f),
        new(0.4705882f, 1f),
        new(0.5735256f, 0f),
        new(0.6676432f, 1f),
        new(0.7558862f, 0f),
        new(0.8529488f, 1f),
        new(1f, 1f),
    ];

    private readonly Random random;
    private readonly List<ClickBurst> bursts = new(MaxClickBursts);
    private readonly List<ShardParticle> dragShards = new(MaxDragShards);

    private bool trackingDrag;
    private Vector2 lastDragPosition;
    private float dragDistanceAccumulator;

    public ClickEffectEngine() => random = Random.Shared;

    public ClickEffectEngine(int seed) => random = new Random(seed);

    public IReadOnlyList<ClickBurst> Bursts => bursts;

    public IReadOnlyList<ShardParticle> DragShards => dragShards;

    public bool HasActiveEffects => bursts.Count > 0 || dragShards.Count > 0;

    public void SpawnClick(Vector2 position, float scale = 1f)
    {
        var safeScale = MathF.Max(0.25f, scale);
        var rings = new RingParticle[RingsPerBurst];
        for (var i = 0; i < RingsPerBurst; i++)
        {
            var angularBlend = NextFloat();
            rings[i] = new RingParticle
            {
                Radius = Range(RingRadiusMin, RingRadiusMax),
                Rotation = NextFloat() * MathF.Tau,
                AngularBlend = angularBlend,
                AngularVelocity = EvaluateRingAngularVelocity(angularBlend, 0f),
            };
        }

        var shards = new ShardParticle[ShardsPerClick];
        var maxLifetime = RingLifetimeSeconds;
        for (var i = 0; i < ShardsPerClick; i++)
        {
            var spawnAngle = NextFloat() * MathF.Tau;
            var heading = NextFloat() * MathF.Tau;
            var speed = Range(ShardClickSpeedMin, ShardClickSpeedMax) * safeScale;
            var lifetime = Range(ShardClickLifetimeMinSeconds, ShardClickLifetimeMaxSeconds);
            if (lifetime > maxLifetime)
                maxLifetime = lifetime;

            shards[i] = new ShardParticle
            {
                SpawnAngle = spawnAngle,
                Position =
                    position
                    + new Vector2(MathF.Cos(spawnAngle), MathF.Sin(spawnAngle)) * (ShardClickSpawnRadius * safeScale),
                Velocity = new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * speed,
                BaseSize = Range(ShardSizeMin, ShardSizeMax) * safeScale,
                Age = 0f,
                Lifetime = lifetime,
                Inverted = random.Next(2) == 1,
            };
        }

        if (bursts.Count >= MaxClickBursts)
            bursts.RemoveAt(0);

        bursts.Add(
            new ClickBurst
            {
                Origin = position,
                Scale = safeScale,
                Age = 0f,
                MaxLifetime = maxLifetime,
                Rings = rings,
                Shards = shards,
            }
        );
    }

    public void BeginDrag(Vector2 position)
    {
        trackingDrag = true;
        lastDragPosition = position;
        dragDistanceAccumulator = 0f;
    }

    public void UpdateDrag(Vector2 position, float scale = 1f)
    {
        if (!trackingDrag)
            return;

        var safeScale = MathF.Max(0.25f, scale);
        var delta = position - lastDragPosition;
        var segmentLength = delta.Length();
        if (segmentLength <= 0.001f)
            return;

        var spacing = MathF.Max(1f, DragShardSpacing * safeScale);
        var remaining = dragDistanceAccumulator + segmentLength;
        var emitted = 0;
        var distanceAlong = spacing - dragDistanceAccumulator;
        while (distanceAlong <= segmentLength && emitted < MaxDragShards)
        {
            var progress = distanceAlong / segmentLength;
            var emitPos = lastDragPosition + delta * progress;
            SpawnDragShard(emitPos, safeScale);
            distanceAlong += spacing;
            emitted++;
        }

        dragDistanceAccumulator = remaining % spacing;
        lastDragPosition = position;
    }

    public void EndDrag()
    {
        trackingDrag = false;
        dragDistanceAccumulator = 0f;
    }

    public void Update(float deltaSeconds)
    {
        if (deltaSeconds <= 0f || (!HasActiveEffects))
            return;

        var dt = deltaSeconds;
        for (var i = bursts.Count - 1; i >= 0; i--)
        {
            var burst = bursts[i];
            var prevAge = burst.Age;
            burst.Age += dt;
            if (burst.Age >= burst.MaxLifetime)
            {
                bursts.RemoveAt(i);
                continue;
            }

            if (prevAge < RingLifetimeSeconds)
            {
                var ringDt = MathF.Min(burst.Age, RingLifetimeSeconds) - prevAge;
                var sampleProgress = Math.Clamp((prevAge + burst.Age) * 0.5f / RingLifetimeSeconds, 0f, 1f);
                for (var r = 0; r < burst.Rings.Length; r++)
                {
                    var ring = burst.Rings[r];
                    var angularVelocity = EvaluateRingAngularVelocity(ring.AngularBlend, sampleProgress);
                    ring.AngularVelocity = angularVelocity;
                    ring.Rotation += angularVelocity * ringDt;
                    burst.Rings[r] = ring;
                }
            }

            for (var s = 0; s < burst.Shards.Length; s++)
            {
                var shard = burst.Shards[s];
                if (shard.Age < shard.Lifetime)
                {
                    shard.Age += dt;
                    shard.Position += shard.Velocity * dt;
                    burst.Shards[s] = shard;
                }
            }

            bursts[i] = burst;
        }

        for (var i = dragShards.Count - 1; i >= 0; i--)
        {
            var shard = dragShards[i];
            shard.Age += dt;
            if (shard.Age >= shard.Lifetime)
            {
                dragShards.RemoveAt(i);
                continue;
            }

            shard.Position += shard.Velocity * dt;
            dragShards[i] = shard;
        }
    }

    public void Clear()
    {
        bursts.Clear();
        dragShards.Clear();
        trackingDrag = false;
        dragDistanceAccumulator = 0f;
    }

    public static float EvaluateDiskScale(float progress) => EvaluateUnityHermiteCurve(DiskScaleKeys, progress);

    public static float EvaluateDiskAlpha(float progress) => EvaluateLinear(DiskAlphaKeys, progress);

    public static float EvaluateRingScale(float progress) => EvaluateUnityHermiteCurve(RingScaleKeys, progress);

    public static float EvaluateRingDissolveThreshold(float progress) =>
        Math.Clamp(EvaluateUnityHermiteCurve(RingDissolveKeys, progress), 0f, 1f);

    public static float EvaluateRingAngularVelocity(float angularBlend, float progress)
    {
        var minVel = EvaluateUnitySmoothCurve(RingAngularVelocityMinKeys, progress);
        var maxVel = EvaluateUnitySmoothCurve(RingAngularVelocityMaxKeys, progress);
        var velocity = minVel + (maxVel - minVel) * Math.Clamp(angularBlend, 0f, 1f);
        return velocity * RingAngularVelocityMultiplier * RingRotationDirection;
    }

    public static float EvaluateRingArcProfile(float u)
    {
        var wrapped = u - MathF.Floor(u);
        var primary = EvaluateLobe(wrapped, center: 0.26f, halfWidth: 0.19f, amplitude: 1.0f);
        var secondary = EvaluateLobe(wrapped, center: 0.75f, halfWidth: 0.14f, amplitude: 0.76f);
        return MathF.Max(primary, secondary);
    }

    public static float EvaluateShardScale(float progress) =>
        MathF.Max(0f, EvaluateUnityHermiteCurve(ShardScaleKeys, progress));

    public static float EvaluateShardAlpha(float progress) =>
        Math.Clamp(EvaluateLinear(ShardAlphaKeys, progress), 0f, 1f);

    private void SpawnDragShard(Vector2 position, float safeScale)
    {
        if (dragShards.Count >= MaxDragShards)
            dragShards.RemoveAt(0);

        var spawnAngle = NextFloat() * MathF.Tau;
        var heading = NextFloat() * MathF.Tau;
        var speed = Range(ShardDragSpeedMin, ShardDragSpeedMax) * safeScale;
        dragShards.Add(
            new ShardParticle
            {
                SpawnAngle = spawnAngle,
                Position =
                    position
                    + new Vector2(MathF.Cos(spawnAngle), MathF.Sin(spawnAngle)) * (ShardDragSpawnRadius * safeScale),
                Velocity = new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * speed,
                BaseSize = Range(DragShardSizeMin, DragShardSizeMax) * safeScale,
                Age = 0f,
                Lifetime = Range(ShardDragLifetimeMinSeconds, ShardDragLifetimeMaxSeconds),
                Inverted = random.Next(2) == 1,
            }
        );
    }

    private float NextFloat() => random.NextSingle();

    private float Range(float min, float max) => min + (max - min) * NextFloat();

    private static float EvaluateLobe(float u, float center, float halfWidth, float amplitude)
    {
        var dist = MathF.Abs(u - center);
        if (dist >= halfWidth)
            return 0f;

        var normalized = 1f - dist / halfWidth;
        var eased = normalized * normalized * (3f - 2f * normalized);
        return eased * amplitude;
    }

    private static float EvaluateLinear(ReadOnlySpan<LinearKey> keys, float progress)
    {
        var t = Math.Clamp(progress, 0f, 1f);
        if (t <= keys[0].Time)
            return keys[0].Value;

        for (var i = 1; i < keys.Length; i++)
        {
            var prev = keys[i - 1];
            var curr = keys[i];
            if (t <= curr.Time)
            {
                var span = curr.Time - prev.Time;
                var localT = span > 0f ? (t - prev.Time) / span : 1f;
                return prev.Value + (curr.Value - prev.Value) * localT;
            }
        }

        return keys[^1].Value;
    }

    private static float EvaluateUnitySmoothCurve(ReadOnlySpan<LinearKey> keys, float progress)
    {
        var t = Math.Clamp(progress, 0f, 1f);
        if (t <= keys[0].Time)
            return keys[0].Value;

        for (var i = 1; i < keys.Length; i++)
        {
            var prev = keys[i - 1];
            var curr = keys[i];
            if (t <= curr.Time)
            {
                var span = curr.Time - prev.Time;
                var localT = span > 0f ? (t - prev.Time) / span : 1f;
                var eased = localT * localT * (3f - 2f * localT);
                return prev.Value + (curr.Value - prev.Value) * eased;
            }
        }

        return keys[^1].Value;
    }

    private static float EvaluateUnityHermiteCurve(ReadOnlySpan<HermiteKey> keys, float progress)
    {
        var t = Math.Clamp(progress, 0f, 1f);
        if (t <= keys[0].Time)
            return keys[0].Value;

        for (var i = 1; i < keys.Length; i++)
        {
            var prev = keys[i - 1];
            var curr = keys[i];
            if (t <= curr.Time)
            {
                var span = curr.Time - prev.Time;
                var localT = span > 0f ? (t - prev.Time) / span : 1f;
                var sq = localT * localT;
                var cb = sq * localT;
                var h00 = 2f * cb - 3f * sq + 1f;
                var h10 = cb - 2f * sq + localT;
                var h01 = -2f * cb + 3f * sq;
                var h11 = cb - sq;
                return h00 * prev.Value + h10 * prev.OutTangent * span + h01 * curr.Value + h11 * curr.InTangent * span;
            }
        }

        return keys[^1].Value;
    }

    private readonly record struct LinearKey(float Time, float Value);

    private readonly record struct HermiteKey(float Time, float Value, float InTangent, float OutTangent);

    internal struct RingParticle
    {
        public float Radius;
        public float Rotation;
        public float AngularBlend;
        public float AngularVelocity;
    }

    internal struct ShardParticle
    {
        public float SpawnAngle;
        public Vector2 Position;
        public Vector2 Velocity;
        public float BaseSize;
        public float Age;
        public float Lifetime;
        public bool Inverted;
    }

    internal struct ClickBurst
    {
        public Vector2 Origin;
        public float Scale;
        public float Age;
        public float MaxLifetime;
        public RingParticle[] Rings;
        public ShardParticle[] Shards;
    }
}

internal static partial class ChatVisuals
{
    private const int ClickRingArcSegments = 72;

    private static readonly Vector4 ClickFxBlue = Hex(0x4CA7FF);
    private static readonly Vector4 ClickFxCyan = Hex(0x88DCFF);
    private static readonly Vector4 ClickFxShardBlue = Hex(0x5FC5FF);

    private static int clickEffectHoveredFrame = -1;

    public static void NoteClickEffectSurfaceHovered() => clickEffectHoveredFrame = ImGui.GetFrameCount();

    public static bool IsClickEffectSurfaceHoveredThisFrame() => clickEffectHoveredFrame == ImGui.GetFrameCount();

    public static void DrawClickEffects(ClickEffectEngine engine)
    {
        if (!engine.HasActiveEffects)
            return;

        var draw = ImGui.GetForegroundDrawList();
        var bursts = engine.Bursts;
        for (var i = 0; i < bursts.Count; i++)
        {
            var burst = bursts[i];
            if (burst.Age < ClickEffectEngine.DiskLifetimeSeconds)
                DrawClickDisk(draw, burst.Origin, burst.Age / ClickEffectEngine.DiskLifetimeSeconds, burst.Scale);

            if (burst.Age < ClickEffectEngine.RingLifetimeSeconds)
            {
                var ringProgress = burst.Age / ClickEffectEngine.RingLifetimeSeconds;
                for (var r = 0; r < burst.Rings.Length; r++)
                    DrawClickRing(draw, burst.Origin, burst.Rings[r], ringProgress, burst.Scale);
            }

            for (var s = 0; s < burst.Shards.Length; s++)
            {
                var shard = burst.Shards[s];
                if (shard.Age < shard.Lifetime)
                    DrawClickShard(draw, shard);
            }
        }

        var dragShards = engine.DragShards;
        for (var i = 0; i < dragShards.Count; i++)
            DrawClickShard(draw, dragShards[i]);
    }

    private static void DrawClickDisk(ImDrawListPtr draw, Vector2 origin, float progress, float scale)
    {
        var alpha = ClickEffectEngine.EvaluateDiskAlpha(progress);
        if (alpha <= 0.005f)
            return;

        var radius = ClickEffectEngine.DiskBaseRadius * ClickEffectEngine.EvaluateDiskScale(progress) * scale;
        if (radius <= 0.5f)
            return;

        var colorT = Math.Clamp(progress / 0.1205921f, 0f, 1f);
        var coreColor = Vector4.Lerp(White, ClickFxBlue, colorT);
        var haloColor = Vector4.Lerp(ClickFxCyan, ClickFxBlue, colorT);

        // Multi-layer soft radial fills approximating glow on ImGui's 2D foreground draw list.
        draw.AddCircleFilled(origin, radius * 1.18f, Color(WithAlpha(haloColor, alpha * 0.16f)), 32);
        draw.AddCircleFilled(origin, radius * 0.96f, Color(WithAlpha(haloColor, alpha * 0.30f)), 32);
        draw.AddCircleFilled(origin, radius * 0.68f, Color(WithAlpha(coreColor, alpha * 0.44f)), 28);
        draw.AddCircleFilled(origin, radius * 0.38f, Color(WithAlpha(White, alpha * 0.55f)), 20);
    }

    private static void DrawClickRing(
        ImDrawListPtr draw,
        Vector2 origin,
        ClickEffectEngine.RingParticle ring,
        float progress,
        float scale
    )
    {
        var threshold = ClickEffectEngine.EvaluateRingDissolveThreshold(progress);
        if (threshold >= 0.995f)
            return;

        var outerRadius = ring.Radius * ClickEffectEngine.EvaluateRingScale(progress) * scale;
        var bandWidth = MathF.Max(1.4f * scale, outerRadius * ClickEffectEngine.RingBandToOuterRadius * 1.25f);
        var radius = outerRadius - bandWidth * 0.5f;
        if (radius <= 1f)
            return;

        var colorT = Math.Clamp((progress - 0.1117723f) / (0.5000076f - 0.1117723f), 0f, 1f);
        var baseColor = Vector4.Lerp(White, ClickFxBlue, colorT);
        var arcStep = MathF.Tau / ClickRingArcSegments;

        for (var seg = 0; seg < ClickRingArcSegments; seg++)
        {
            var u = (seg + 0.5f) / ClickRingArcSegments;
            var profile = ClickEffectEngine.EvaluateRingArcProfile(u);
            var delta = profile - threshold;
            if (delta <= 0f)
                continue;

            var edgeAlpha = Math.Clamp(delta / MathF.Max(0.14f, 1f - threshold), 0f, 1f);
            var alpha = edgeAlpha * (0.85f - 0.25f * progress);
            if (alpha <= 0.01f)
                continue;

            var startAngle = ring.Rotation + seg * arcStep;
            var endAngle = startAngle + arcStep * 1.08f;

            // Outer soft glow pass + crisp ring core pass.
            draw.PathClear();
            draw.PathArcTo(origin, radius, startAngle, endAngle, 3);
            draw.PathStroke(Color(WithAlpha(ClickFxBlue, alpha * 0.30f)), ImDrawFlags.None, bandWidth * 2.1f);

            draw.PathClear();
            draw.PathArcTo(origin, radius, startAngle, endAngle, 3);
            draw.PathStroke(Color(WithAlpha(baseColor, alpha * 0.90f)), ImDrawFlags.None, bandWidth * edgeAlpha);
        }
    }

    private static void DrawClickShard(ImDrawListPtr draw, ClickEffectEngine.ShardParticle shard)
    {
        var life = Math.Clamp(shard.Age / shard.Lifetime, 0f, 1f);
        var alpha = ClickEffectEngine.EvaluateShardAlpha(life);
        if (alpha <= 0.02f)
            return;

        var size = shard.BaseSize * ClickEffectEngine.EvaluateShardScale(life);
        if (size <= 0.6f)
            return;

        var colorT = Math.Clamp((life - 0.1823606f) / (0.282353f - 0.1823606f), 0f, 1f);
        var coreColor = Vector4.Lerp(White, ClickFxShardBlue, colorT);
        var sign = shard.Inverted ? 1f : -1f;

        var outerHalfW = size * 0.68f;
        var outerTopY = size * 0.66f * sign;
        var outerBaseY = -size * 0.44f * sign;
        draw.AddTriangleFilled(
            shard.Position + new Vector2(0f, outerTopY),
            shard.Position + new Vector2(-outerHalfW, outerBaseY),
            shard.Position + new Vector2(outerHalfW, outerBaseY),
            Color(WithAlpha(ClickFxBlue, alpha * 0.28f))
        );

        var halfW = size * 0.48f;
        var topY = size * 0.46f * sign;
        var baseY = -size * 0.32f * sign;
        draw.AddTriangleFilled(
            shard.Position + new Vector2(0f, topY),
            shard.Position + new Vector2(-halfW, baseY),
            shard.Position + new Vector2(halfW, baseY),
            Color(WithAlpha(coreColor, alpha * 0.92f))
        );

        var innerHalfW = size * 0.25f;
        var innerTopY = size * 0.24f * sign;
        var innerBaseY = -size * 0.17f * sign;
        draw.AddTriangleFilled(
            shard.Position + new Vector2(0f, innerTopY),
            shard.Position + new Vector2(-innerHalfW, innerBaseY),
            shard.Position + new Vector2(innerHalfW, innerBaseY),
            Color(WithAlpha(White, alpha * 0.72f))
        );
    }
}
