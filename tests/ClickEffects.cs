#!/usr/bin/env dotnet
// dotnet run --file tests/ClickEffects.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Numerics;
using System.Reflection;
using System.Runtime.Loader;

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static bool Approx(float a, float b, float eps = 0.002f) => MathF.Abs(a - b) <= eps;

var pluginPath = Path.GetFullPath("src/FFXIVMomoTalk/bin/Debug/FFXIVMomoTalk.dll");
var dalamudPath = Environment.GetEnvironmentVariable("DALAMUD_HOME")
    ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "XIVLauncher",
        "addon",
        "Hooks",
        "dev"
    );
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var path = Path.Combine(Path.GetDirectoryName(pluginPath)!, $"{name.Name}.dll");
    if (!File.Exists(path))
        path = Path.Combine(dalamudPath, $"{name.Name}.dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(Path.GetFullPath(path)) : null;
};

var plugin = Assembly.LoadFrom(pluginPath);
var visualsType = plugin.GetType("FFXIVMomoTalk.Windows.ChatVisuals", throwOnError: true)!;
var engineType = plugin.GetType("FFXIVMomoTalk.Windows.ClickEffectEngine", throwOnError: true)!;
var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;
var locType = plugin.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;

// 1. BaYellow token check
var baYellowField = visualsType.GetField("BaYellow", BindingFlags.Static | BindingFlags.Public)!;
var baYellow = (Vector4)baYellowField.GetValue(null)!;
Assert(
    Approx(baYellow.X, 1f) && Approx(baYellow.Y, 0xEE / 255f) && Approx(baYellow.Z, 0f),
    "BaYellow RGB must be #FFEE00."
);
Assert(Approx(baYellow.W, 0.937f), "BaYellow alpha must be 0.937.");

// 2. Curve keypoints & ring dissolve arc profile
var evalDiskScale = engineType
    .GetMethod("EvaluateDiskScale", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Func<float, float>>();
var evalDiskAlpha = engineType
    .GetMethod("EvaluateDiskAlpha", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Func<float, float>>();
var evalRingScale = engineType
    .GetMethod("EvaluateRingScale", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Func<float, float>>();
var evalRingDissolve = engineType
    .GetMethod("EvaluateRingDissolveThreshold", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Func<float, float>>();
var evalRingArc = engineType
    .GetMethod("EvaluateRingArcProfile", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Func<float, float>>();
var evalShardScale = engineType
    .GetMethod("EvaluateShardScale", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Func<float, float>>();
var evalShardAlpha = engineType
    .GetMethod("EvaluateShardAlpha", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Func<float, float>>();

Assert(Approx(evalDiskScale(0f), 0.32583582f), "Disk scale t=0 mismatch.");
Assert(Approx(evalDiskScale(0.21392822f), 0.7159773f), "Disk scale t=0.214 mismatch.");
Assert(Approx(evalDiskScale(1f), 1f), "Disk scale t=1 mismatch.");
Assert(
    Approx(evalDiskAlpha(0f), 1f) && Approx(evalDiskAlpha(0.1088273f), 1f) && Approx(evalDiskAlpha(1f), 0f),
    "Disk alpha keypoints mismatch."
);

Assert(Approx(evalRingScale(0.007209778f), 0.42050898f), "Ring scale start mismatch.");
Assert(Approx(evalRingScale(0.21392822f), 0.7159773f), "Ring scale mid mismatch.");
Assert(Approx(evalRingScale(1f), 1f), "Ring scale end mismatch.");

Assert(
    Approx(evalRingDissolve(0f), 1f) && Approx(evalRingDissolve(0.2f), 0f) && Approx(evalRingDissolve(1f), 1f),
    "Ring dissolve must follow 1 -> 0 -> 1."
);

var minArc = float.MaxValue;
var maxArc = float.MinValue;
var zeroSamples = 0;
for (var i = 0; i < 100; i++)
{
    var sample = evalRingArc(i / 100f);
    if (sample < minArc)
        minArc = sample;
    if (sample > maxArc)
        maxArc = sample;
    if (sample <= 0.0001f)
        zeroSamples++;
}
Assert(minArc <= 0.0001f && zeroSamples >= 15, "Ring arc profile must contain broken zero gaps.");
Assert(maxArc >= 0.99f, "Ring arc profile must reach peak lobe strength.");

Assert(
    Approx(evalShardScale(0f), 0f) && Approx(evalShardScale(0.15445095f), 1f) && Approx(evalShardScale(1f), 0f),
    "Shard scale peak mismatch."
);
Assert(
    Approx(evalShardAlpha(0.2882429f), 1f)
        && Approx(evalShardAlpha(0.3647059f), 0f)
        && Approx(evalShardAlpha(0.4705882f), 1f),
    "Shard alpha shimmer mismatch."
);

// 3. Deterministic seeded lifecycle & fixed random sampling
var seededCtor = engineType.GetConstructor([typeof(int)])!;
var spawnClick = engineType.GetMethod("SpawnClick")!;
var beginDrag = engineType.GetMethod("BeginDrag")!;
var updateDrag = engineType.GetMethod("UpdateDrag")!;
var endDrag = engineType.GetMethod("EndDrag")!;
var update = engineType.GetMethod("Update")!;
var clear = engineType.GetMethod("Clear")!;
var burstsProp = engineType.GetProperty("Bursts")!;
var dragShardsProp = engineType.GetProperty("DragShards")!;
var hasActiveProp = engineType.GetProperty("HasActiveEffects")!;

var engine1 = seededCtor.Invoke([12345]);
var engine2 = seededCtor.Invoke([12345]);
spawnClick.Invoke(engine1, [new Vector2(100f, 120f), 1f]);
spawnClick.Invoke(engine2, [new Vector2(100f, 120f), 1f]);

var bursts1 = (System.Collections.IList)burstsProp.GetValue(engine1)!;
var bursts2 = (System.Collections.IList)burstsProp.GetValue(engine2)!;
Assert(bursts1.Count == 1 && bursts2.Count == 1, "Single click must create 1 burst.");

var burstType = bursts1[0]!.GetType();
var ringsField = burstType.GetField("Rings")!;
var shardsField = burstType.GetField("Shards")!;
var ageField = burstType.GetField("Age")!;
var rings1 = (Array)ringsField.GetValue(bursts1[0])!;
var rings2 = (Array)ringsField.GetValue(bursts2[0])!;
var shards1 = (Array)shardsField.GetValue(bursts1[0])!;
Assert(rings1.Length == 2, "Burst must have 2 rings.");
Assert(shards1.Length == 4, "Burst must have 4 click shards.");

var ringType = rings1.GetValue(0)!.GetType();
var shardType = shards1.GetValue(0)!.GetType();
var rotField = ringType.GetField("Rotation")!;
var spawnAngleField = shardType.GetField("SpawnAngle")!;
var posField = shardType.GetField("Position")!;
var lifeField = shardType.GetField("Lifetime")!;
Assert(
    Approx((float)rotField.GetValue(rings1.GetValue(0)!)!, (float)rotField.GetValue(rings2.GetValue(0)!)!),
    "Seeded ring rotation must be deterministic."
);

// Shard random angles must remain fixed across updates and within 600-700ms lifetime
var initialAngles = new float[shards1.Length];
for (var i = 0; i < shards1.Length; i++)
{
    var s = shards1.GetValue(i)!;
    initialAngles[i] = (float)spawnAngleField.GetValue(s)!;
    var life = (float)lifeField.GetValue(s)!;
    Assert(life >= 0.60f && life <= 0.70f, $"Click shard lifetime {life} out of [0.60, 0.70].");
}

update.Invoke(engine1, [0.10f]);
bursts1 = (System.Collections.IList)burstsProp.GetValue(engine1)!;
var shardsAfter = (Array)shardsField.GetValue(bursts1[0])!;
for (var i = 0; i < shardsAfter.Length; i++)
{
    var s = shardsAfter.GetValue(i)!;
    Assert(
        Approx((float)spawnAngleField.GetValue(s)!, initialAngles[i]),
        "Shard spawn angle must never re-randomize per frame."
    );
}

// Verify non-quadrant-locked sampling across multiple clicks
var quadrantLocked = true;
var probeEngine = seededCtor.Invoke([9876]);
for (var c = 0; c < 6; c++)
    spawnClick.Invoke(probeEngine, [Vector2.Zero, 1f]);
var probeBursts = (System.Collections.IList)burstsProp.GetValue(probeEngine)!;
var baseAngles = new List<float>();
foreach (var b in probeBursts)
{
    foreach (var s in (Array)shardsField.GetValue(b)!)
        baseAngles.Add((float)spawnAngleField.GetValue(s)!);
}
for (var i = 1; i < baseAngles.Count; i++)
{
    var distToRightAngle = MathF.Abs(((baseAngles[i] / (MathF.PI * 0.5f)) + 0.5f) % 1f - 0.5f);
    if (distToRightAngle > 0.05f)
    {
        quadrantLocked = false;
        break;
    }
}
Assert(!quadrantLocked, "Click shards must be sampled randomly on circumference, not fixed quadrants.");

// Full expiration by 0.75s
update.Invoke(engine1, [0.65f]);
Assert(!((bool)hasActiveProp.GetValue(engine1)!), "Click burst must expire completely within 0.75s.");

// 4. Concurrency caps
var maxBursts = (int)engineType.GetField("MaxClickBursts", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
var maxDragShards = (int)
    engineType.GetField("MaxDragShards", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
var originField = burstType.GetField("Origin")!;
for (var i = 0; i < maxBursts + 10; i++)
    spawnClick.Invoke(engine1, [new Vector2(i, 0f), 1f]);
bursts1 = (System.Collections.IList)burstsProp.GetValue(engine1)!;
Assert(bursts1.Count == maxBursts, $"Click bursts must cap at {maxBursts}.");
Assert(Approx(((Vector2)originField.GetValue(bursts1[0])!).X, 10f), "Oldest bursts must be evicted on overflow.");

// 5. Drag emission requires BeginDrag, uses distance spacing, caps, and expires
clear.Invoke(engine1, null);
Assert(!((bool)hasActiveProp.GetValue(engine1)!), "Clear must immediately remove active effects.");
updateDrag.Invoke(engine1, [new Vector2(200f, 0f), 1f]);
Assert(
    ((System.Collections.IList)dragShardsProp.GetValue(engine1)!).Count == 0,
    "UpdateDrag without BeginDrag must not emit."
);

beginDrag.Invoke(engine1, [Vector2.Zero]);
updateDrag.Invoke(engine1, [new Vector2(100f, 0f), 1f]); // spacing 32 -> 3 shards
var dragList = (System.Collections.IList)dragShardsProp.GetValue(engine1)!;
Assert(dragList.Count == 3, $"Expected 3 drag shards for 100px drag at 32px spacing, got {dragList.Count}.");

for (var i = 0; i < 60; i++)
    updateDrag.Invoke(engine1, [new Vector2(100f + (i + 1) * 40f, 0f), 1f]);
dragList = (System.Collections.IList)dragShardsProp.GetValue(engine1)!;
Assert(dragList.Count == maxDragShards, $"Drag shards must cap at {maxDragShards}.");

update.Invoke(engine1, [0.45f]);
Assert(
    ((System.Collections.IList)dragShardsProp.GetValue(engine1)!).Count == 0,
    "Drag shards must expire within 0.45s."
);
endDrag.Invoke(engine1, null);
updateDrag.Invoke(engine1, [new Vector2(3000f, 0f), 1f]);
Assert(
    ((System.Collections.IList)dragShardsProp.GetValue(engine1)!).Count == 0,
    "UpdateDrag after EndDrag must not emit."
);

// 6. Configuration backward compatibility (v2 missing field defaults to true)
var currentVersion = (int)
    configType.GetField("CurrentVersion", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
Assert(currentVersion == 2, "Configuration.CurrentVersion must stay 2.");
var defaultConfig = Activator.CreateInstance(configType)!;
var showClickProp = configType.GetProperty("ShowClickEffects", BindingFlags.Instance | BindingFlags.Public)!;
Assert((bool)showClickProp.GetValue(defaultConfig)!, "ShowClickEffects must default to true.");

var deserializeMethod = configType.GetMethod("DeserializeCurrent", BindingFlags.Static | BindingFlags.NonPublic)!;
var jObjectType = deserializeMethod.GetParameters()[0].ParameterType;
var parseMethod = jObjectType.GetMethod("Parse", [typeof(string)])!;
var legacyV2Json = parseMethod.Invoke(null, ["""{"Version":2,"Theme":"momoi"}"""])!;
var legacyConfig = deserializeMethod.Invoke(null, [legacyV2Json])!;
Assert((bool)showClickProp.GetValue(legacyConfig)!, "Missing ShowClickEffects in v2 config must deserialize as true.");

var disabledV2Json = parseMethod.Invoke(null, ["""{"Version":2,"Theme":"momoi","ShowClickEffects":false}"""])!;
var disabledConfig = deserializeMethod.Invoke(null, [disabledV2Json])!;
Assert(!(bool)showClickProp.GetValue(disabledConfig)!, "Explicit ShowClickEffects=false must deserialize as false.");

// 7. Fullwidth ＡＩ in zh-Hans / zh-Hant and glyph atlas coverage
var setLang = locType
    .GetMethod("SetLanguage", BindingFlags.Static | BindingFlags.Public)!
    .CreateDelegate<Action<string, string?>>();
var text = locType.GetMethod("Text", BindingFlags.Static | BindingFlags.Public)!.CreateDelegate<Func<string, string>>();
var chineseGlyphs = (
    (string)locType.GetMethod("ChineseGlyphs", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, null)!
).ToHashSet();

foreach (var lang in new[] { "zh-Hans", "zh-Hant" })
{
    setLang("en", lang);
    Assert(text("AiSettings") == "\uFF21\uFF29", $"{lang} AiSettings must be fullwidth ＡＩ.");
}
Assert(
    chineseGlyphs.Contains('\uFF21') && chineseGlyphs.Contains('\uFF29'),
    "Loc.ChineseGlyphs() must include fullwidth Ａ and Ｉ."
);

Console.WriteLine(
    "BaYellow token, BA click-fx curves/lifecycle/caps/drag/clear, Configuration.ShowClickEffects, and fullwidth ＡＩ checks passed."
);
