#!/usr/bin/env dotnet
// dotnet run --file tests/VirtualizationAndAvatarKey.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Reflection;
using System.Runtime.Loader;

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

VerifyListRowHeightAndVisibleRowRange(plugin);
VerifyFindVisibleTimelineRange(plugin);
VerifyAvatarKeyComparer(plugin);

Console.WriteLine("Virtualization range math and AvatarKeyComparer checks passed.");

static void VerifyListRowHeightAndVisibleRowRange(Assembly plugin)
{
    var windowType = plugin.GetType("FFXIVMomoTalk.Windows.MomoTalkWindow", throwOnError: true)!;
    var rowHeightMethod = windowType.GetMethod("ListRowHeight", BindingFlags.Static | BindingFlags.NonPublic)!;
    var rangeMethod = windowType.GetMethod(
        "ComputeVisibleRowRange",
        BindingFlags.Static | BindingFlags.NonPublic,
        [typeof(int), typeof(float), typeof(float), typeof(float), typeof(float)]
    )!;

    // Fractional Dalamud UI scales (e.g. 16px, 18px, 20px vs 17px default) must snap to exact integer pixels.
    foreach (var scale in new[] { 1f, 16f / 17f, 18f / 17f, 20f / 17f, 1.33f })
    {
        var height = (float)rowHeightMethod.Invoke(null, [scale])!;
        Check(
            height == MathF.Floor(height) && height >= 60f * scale,
            $"ListRowHeight({scale}) must be an integer >= 60*scale (got {height})."
        );
    }

    (int Start, int End) Range(int count, float rowH, float topY, float scrollY, float winH) =>
        ((int, int))rangeMethod.Invoke(null, [count, rowH, topY, scrollY, winH])!;

    Check(Range(0, 60f, 0f, 0f, 300f) == (0, 0), "Empty list must return (0, 0).");
    Check(Range(10, 0f, 0f, 0f, 300f) == (0, 0), "Non-positive row height must return (0, 0).");
    Check(Range(100, 60f, 0f, 0f, 300f) == (0, 6), "Top of list must include 1-row bottom buffer.");
    Check(Range(100, 60f, 0f, 600f, 300f) == (9, 16), "Mid-list viewport must include 1-row overscan above and below.");
    Check(
        Range(35, 60f, 930f, 0f, 500f) == (0, 0),
        "List completely below viewport (e.g. below tall anniversary section) must return empty slice."
    );
    Check(
        Range(5, 60f, 0f, 5000f, 300f) == (5, 5),
        "Scroll past filtered list end must clamp safely to (count, count)."
    );
    Check(
        Range(10, 60f, 0f, 0f, 20f) == (0, 2),
        "Viewport shorter than one row must still cover at least one row plus buffer."
    );
}

static void VerifyFindVisibleTimelineRange(Assembly plugin)
{
    var windowType = plugin.GetType("FFXIVMomoTalk.Windows.MomoTalkWindow", throwOnError: true)!;
    var cacheType = windowType.GetNestedType("TimelineLayoutCache", BindingFlags.NonPublic)!;
    var keyType = windowType.GetNestedType("TimelineLayoutCacheKey", BindingFlags.NonPublic)!;
    var itemType = windowType.GetNestedType("TimelineItemLayout", BindingFlags.NonPublic)!;
    var senderKeyType = windowType.GetNestedType("SenderGroupKey", BindingFlags.NonPublic)!;
    var findMethod = windowType.GetMethod("FindVisibleTimelineRange", BindingFlags.Static | BindingFlags.NonPublic)!;

    object MakeCache((float Top, float Bottom)[] baseSpans, (float Top, float Bottom)[]? animSpans = null)
    {
        var items = Array.CreateInstance(itemType, baseSpans.Length);
        var itemCtor = itemType.GetConstructors()[0];
        var itemParams = itemCtor.GetParameters();
        for (var i = 0; i < baseSpans.Length; i++)
        {
            var args = new object?[itemParams.Length];
            for (var p = 0; p < itemParams.Length; p++)
            {
                var pt = itemParams[p].ParameterType;
                args[p] = pt.IsValueType ? Activator.CreateInstance(pt) : null;
            }
            args[itemParams.Length - 3] = baseSpans[i].Top;
            args[itemParams.Length - 2] = baseSpans[i].Bottom;
            items.SetValue(itemCtor.Invoke(args), i);
        }

        var cacheCtor = cacheType.GetConstructors()[0];
        var cache = cacheCtor.Invoke([
            Activator.CreateInstance(keyType),
            items,
            new Dictionary<long, int>(),
            baseSpans.Length > 0 ? baseSpans[^1].Bottom : 0f,
            Activator.CreateInstance(typeof(Nullable<>).MakeGenericType(senderKeyType)),
            false,
        ])!;

        if (animSpans is not null)
        {
            cacheType.GetField("AnimTopY")!.SetValue(cache, animSpans.Select(s => s.Top).ToArray());
            cacheType.GetField("AnimBottomY")!.SetValue(cache, animSpans.Select(s => s.Bottom).ToArray());
        }

        return cache;
    }

    (int First, int End) Find(object cache, bool animated, float min, float max) =>
        ((int, int))findMethod.Invoke(null, [cache, animated, min, max])!;

    var emptyCache = MakeCache([]);
    Check(Find(emptyCache, false, 0f, 500f) == (0, 0), "Empty timeline must return (0, 0).");

    var baseCache = MakeCache([(0f, 50f), (50f, 120f), (120f, 200f), (200f, 260f)]);
    Check(Find(baseCache, false, 500f, 800f) == (4, 4), "Viewport past last item must return (count, count).");
    Check(Find(baseCache, false, -200f, -10f) == (0, 0), "Viewport above first item must return (0, 0).");
    Check(Find(baseCache, false, 60f, 150f) == (1, 3), "Viewport overlapping middle items must return [1, 3).");
    Check(Find(baseCache, false, 0f, 260f) == (0, 4), "Viewport covering all items must return [0, 4).");

    // Zero-height staggered incoming message at the end must still be included when its boundary is in view.
    var animCache = MakeCache([(0f, 50f), (50f, 120f), (120f, 200f)], animSpans: [(0f, 50f), (50f, 85f), (85f, 85f)]);
    Check(
        Find(animCache, true, 60f, 120f) == (1, 3),
        "Animated timeline range must use animated Y bounds and include zero-height incoming item in view."
    );
    Check(
        Find(animCache, true, 0f, 40f) == (0, 1),
        "Animated timeline range must exclude items starting after visibleMax."
    );
}

static void VerifyAvatarKeyComparer(Assembly plugin)
{
    var avatarCacheType = plugin.GetType("FFXIVMomoTalk.Chat.AvatarCache", throwOnError: true)!;
    var identityType = plugin.GetType("FFXIVMomoTalk.Chat.PlayerIdentity", throwOnError: true)!;
    var keyType = avatarCacheType.GetNestedType("AvatarKey", BindingFlags.NonPublic)!;
    var comparerType = avatarCacheType.GetNestedType("AvatarKeyComparer", BindingFlags.NonPublic)!;
    var fromPlayer = keyType.GetMethod("FromPlayer", BindingFlags.Static | BindingFlags.Public)!;
    var comparer = comparerType.GetField("Instance", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
    var equals = comparerType.GetMethod("Equals", [keyType, keyType])!;
    var hashCode = comparerType.GetMethod("GetHashCode", [keyType])!;

    object Key(ulong cid, string name, uint worldId, string world)
    {
        var player = Activator.CreateInstance(identityType, cid, name, worldId, world)!;
        return fromPlayer.Invoke(null, [player])!;
    }

    bool Eq(object a, object b) => (bool)equals.Invoke(comparer, [a, b])!;
    int Hash(object a) => (int)hashCode.Invoke(comparer, [a])!;

    // ContentId != 0 keys match solely on ContentId regardless of name/world differences.
    var cidA = Key(42UL, "Alice", 1U, "Gilgamesh");
    var cidB = Key(42UL, "Renamed", 99U, "Balmung");
    var cidC = Key(43UL, "Alice", 1U, "Gilgamesh");
    Check(Eq(cidA, cidB) && Hash(cidA) == Hash(cidB), "Non-zero ContentId keys must match by ContentId alone.");
    Check(!Eq(cidA, cidC), "Different ContentIds must not be equal.");

    // ContentId == 0 with WorldId != 0 ignores World text and compares trimmed case-insensitive Name.
    var widA = Key(0UL, "  Alice  ", 73U, "Adamantoise");
    var widB = Key(0UL, "ALICE", 73U, "Different");
    var widC = Key(0UL, "Alice", 74U, "Adamantoise");
    Check(
        Eq(widA, widB) && Hash(widA) == Hash(widB),
        "WorldId != 0 keys must match trimmed case-insensitive Name with identical hash."
    );
    Check(!Eq(widA, widC), "Different WorldIds must not be equal.");

    // ContentId == 0 with WorldId == 0 compares both trimmed case-insensitive World and Name.
    var nameA = Key(0UL, "  Alice ", 0U, "  Gilgamesh  ");
    var nameB = Key(0UL, "alice", 0U, "GILGAMESH");
    var nameC = Key(0UL, "alice", 0U, "Balmung");
    Check(
        Eq(nameA, nameB) && Hash(nameA) == Hash(nameB),
        "WorldId == 0 keys must match trimmed case-insensitive World and Name with identical hash."
    );
    Check(!Eq(nameA, nameC), "Different Worlds with WorldId == 0 must not be equal.");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
