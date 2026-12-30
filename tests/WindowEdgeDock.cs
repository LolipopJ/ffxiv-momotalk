#!/usr/bin/env dotnet
// dotnet run --file tests/WindowEdgeDock.cs after building the plugin in Debug.
#:property PublishAot=false

using System.Numerics;
using System.Reflection;
using System.Runtime.Loader;

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static bool Approx(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

static void AssertVec(Vector2 actual, Vector2 expected, string message, float eps = 0.01f)
{
    Assert(
        Approx(actual.X, expected.X, eps) && Approx(actual.Y, expected.Y, eps),
        $"{message}: expected ({expected.X:0.##}, {expected.Y:0.##}), got ({actual.X:0.##}, {actual.Y:0.##})."
    );
}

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
var dockType = plugin.GetType("FFXIVMomoTalk.Windows.WindowEdgeDock", throwOnError: true)!;
var targetType = plugin.GetType("FFXIVMomoTalk.Windows.EdgeDockTarget", throwOnError: true)!;
var stateType = plugin.GetType("FFXIVMomoTalk.Windows.EdgeDockState", throwOnError: true)!;
var configType = plugin.GetType("FFXIVMomoTalk.Configuration", throwOnError: true)!;

string Resolve(Vector2 winPos, Vector2 winSize, Vector2 vpPos, Vector2 vpSize, float threshold = 18f) =>
    dockType.GetMethod("ResolveTarget")!.Invoke(null, [winPos, winSize, vpPos, vpSize, threshold])!.ToString()!;

Vector2 ComputeShown(string target, Vector2 winSize, Vector2 vpPos, Vector2 vpSize, float ratio) =>
    (Vector2)
        dockType
            .GetMethod("ComputeShownPos")!
            .Invoke(null, [Enum.Parse(targetType, target), winSize, vpPos, vpSize, ratio])!;

Vector2 ComputeHidden(string target, Vector2 winSize, Vector2 vpPos, Vector2 vpSize, float ratio, float margin = 4f) =>
    (Vector2)
        dockType
            .GetMethod("ComputeHiddenPos")!
            .Invoke(null, [Enum.Parse(targetType, target), winSize, vpPos, vpSize, ratio, margin])!;

bool WakeContains(
    string target,
    Vector2 shownPos,
    Vector2 winSize,
    Vector2 vpPos,
    Vector2 vpSize,
    float scale,
    Vector2 point
)
{
    var zone = dockType
        .GetMethod("ComputeWakeZone")!
        .Invoke(null, [Enum.Parse(targetType, target), shownPos, winSize, vpPos, vpSize, scale])!;
    return (bool)zone.GetType().GetMethod("Contains")!.Invoke(zone, [point])!;
}

bool TryClamp(Vector2 winPos, Vector2 winSize, Vector2 vpPos, Vector2 vpSize, out Vector2 clamped)
{
    object?[] callArgs = [winPos, winSize, vpPos, vpSize, Vector2.Zero];
    var changed = (bool)dockType.GetMethod("ClampToViewportIfOutOfBounds")!.Invoke(null, callArgs)!;
    clamped = (Vector2)callArgs[4]!;
    return changed;
}

(bool Active, Vector2 Pos) Tick(
    object dock,
    float dt,
    Vector2 winSize,
    Vector2 vpPos,
    Vector2 vpSize,
    float scale,
    Vector2 mousePos,
    bool inWin,
    bool blocked,
    bool camDown,
    bool outClick
)
{
    object?[] callArgs = [dt, winSize, vpPos, vpSize, scale, mousePos, inWin, blocked, camDown, outClick, Vector2.Zero];
    var active = (bool)dockType.GetMethod("Update")!.Invoke(dock, callArgs)!;
    return (active, (Vector2)callArgs[10]!);
}

string GetState(object dock) => dockType.GetProperty("State")!.GetValue(dock)!.ToString()!;
string GetTarget(object dock) => dockType.GetProperty("Target")!.GetValue(dock)!.ToString()!;
bool GetAwaitingArm(object dock) => (bool)dockType.GetProperty("AwaitingArm")!.GetValue(dock)!;

void Advance(
    object dock,
    float totalSeconds,
    Vector2 winSize,
    Vector2 vpPos,
    Vector2 vpSize,
    Vector2 mousePos,
    bool inWin = false,
    bool blocked = false,
    bool camDown = false,
    bool outClick = false
)
{
    const float step = 0.02f;
    var elapsed = 0f;
    while (elapsed < totalSeconds - 0.0001f)
    {
        var dt = MathF.Min(step, totalSeconds - elapsed);
        _ = Tick(dock, dt, winSize, vpPos, vpSize, 1f, mousePos, inWin, blocked, camDown, outClick);
        outClick = false;
        elapsed += dt;
    }
}

var vpPos = new Vector2(100f, 50f);
var vpSize = new Vector2(1920f, 1080f);
var threshold = 18f;

// 1. All 16 edge-hit combinations (TR > BR > BL > TL, then T > R > B > L), including negative overflow.
var cases = new (bool T, bool R, bool B, bool L, string Expected)[]
{
    (false, false, false, false, "None"),
    (true, false, false, false, "Top"),
    (false, true, false, false, "Right"),
    (false, false, true, false, "Bottom"),
    (false, false, false, true, "Left"),
    (true, false, true, false, "Top"), // opposite T+B -> Top
    (false, true, false, true, "Right"), // opposite L+R -> Right
    (true, true, false, false, "TopRight"),
    (false, true, true, false, "BottomRight"),
    (false, false, true, true, "BottomLeft"),
    (true, false, false, true, "TopLeft"),
    (true, true, true, false, "TopRight"), // 3-edge
    (false, true, true, true, "BottomRight"), // 3-edge
    (true, false, true, true, "BottomLeft"), // 3-edge
    (true, true, false, true, "TopRight"), // 3-edge
    (true, true, true, true, "TopRight"), // 4-edge
};

foreach (var (t, r, b, l, expected) in cases)
{
    var x = l ? vpPos.X - 10f : vpPos.X + 200f;
    var y = t ? vpPos.Y - 12f : vpPos.Y + 200f;
    var right = r ? vpPos.X + vpSize.X + 10f : vpPos.X + 600f;
    var bottom = b ? vpPos.Y + vpSize.Y + 12f : vpPos.Y + 500f;
    var size = new Vector2(right - x, bottom - y);
    var actual = Resolve(new Vector2(x, y), size, vpPos, vpSize, threshold);
    Assert(actual == expected, $"Combo T={t} R={r} B={b} L={l}: expected {expected}, got {actual}.");
}

// Completely outside viewport (e.g., parked on second monitor) must return None.
Assert(
    Resolve(new Vector2(vpPos.X + vpSize.X + 50f, vpPos.Y + 100f), new Vector2(400f, 300f), vpPos, vpSize) == "None",
    "Window entirely outside viewport must resolve to None."
);

// 2. Shown & hidden positions for all 8 targets (orthogonal for single edges, diagonal for corners).
var stdSize = new Vector2(400f, 300f);
foreach (var target in new[] { "Top", "Right", "Bottom", "Left", "TopRight", "BottomRight", "BottomLeft", "TopLeft" })
{
    var shown = ComputeShown(target, stdSize, vpPos, vpSize, 0.5f);
    var hidden = ComputeHidden(target, stdSize, vpPos, vpSize, 0.5f, 4f);
    var overlapX = MathF.Min(hidden.X + stdSize.X, vpPos.X + vpSize.X) - MathF.Max(hidden.X, vpPos.X);
    var overlapY = MathF.Min(hidden.Y + stdSize.Y, vpPos.Y + vpSize.Y) - MathF.Max(hidden.Y, vpPos.Y);
    Assert(overlapX <= 0f || overlapY <= 0f, $"{target} hidden position must not overlap viewport.");

    if (target is "TopRight" or "BottomRight" or "BottomLeft" or "TopLeft")
        Assert(
            MathF.Abs(hidden.X - shown.X) > 1f && MathF.Abs(hidden.Y - shown.Y) > 1f,
            $"{target} must hide diagonally."
        );
    else
        Assert(
            MathF.Abs(hidden.X - shown.X) < 0.01f || MathF.Abs(hidden.Y - shown.Y) < 0.01f,
            $"{target} must hide orthogonally."
        );
}

// 3. Bottom-edge anchor stability across collapse/expand height changes.
var vpBottom = vpPos.Y + vpSize.Y;
foreach (var target in new[] { "Bottom", "BottomLeft", "BottomRight" })
{
    foreach (var height in new[] { 560f, 200f, 46f, 560f })
    {
        var size = new Vector2(840f, height);
        var shown = ComputeShown(target, size, vpPos, vpSize, 0.35f);
        Assert(
            Approx(shown.Y + size.Y, vpBottom),
            $"{target} height {height} must keep bottom edge anchored to viewport bottom."
        );
    }
}

// 3b. Left/Right top-edge anchor stability across collapse/expand height changes.
foreach (var target in new[] { "Left", "Right" })
{
    var expandedSize = new Vector2(840f, 560f);
    var startPos = new Vector2(target == "Left" ? vpPos.X : vpPos.X + vpSize.X - expandedSize.X, vpPos.Y + 400f);
    var ratio = (float)
        dockType
            .GetMethod("ComputeAnchorRatio")!
            .Invoke(null, [Enum.Parse(targetType, target), startPos, expandedSize, vpPos, vpSize])!;
    foreach (var height in new[] { 560f, 240f, 46f, 560f })
    {
        var size = new Vector2(840f, height);
        var shown = ComputeShown(target, size, vpPos, vpSize, ratio);
        Assert(
            Approx(shown.Y, startPos.Y),
            $"{target} height {height} must keep top header bar at Y={startPos.Y}, got {shown.Y}."
        );
    }

    // If a collapsed bar was parked near the viewport bottom, expanding must clamp cleanly within the viewport.
    var bottomCollapsedPos = new Vector2(startPos.X, vpBottom - 46f);
    var bottomRatio = (float)
        dockType
            .GetMethod("ComputeAnchorRatio")!
            .Invoke(null, [Enum.Parse(targetType, target), bottomCollapsedPos, new Vector2(840f, 46f), vpPos, vpSize])!;
    var expandedFromBottom = ComputeShown(target, expandedSize, vpPos, vpSize, bottomRatio);
    Assert(
        Approx(expandedFromBottom.Y + expandedSize.Y, vpBottom),
        $"{target} expanding from near bottom must clamp within viewport bottom."
    );
}

// 4. Wake zones (single-edge padded handle vs corner diagonal zone).
var rightShown = ComputeShown("Right", stdSize, vpPos, vpSize, 0.5f);
var rightCenterY = rightShown.Y + stdSize.Y * 0.5f;
var vpRight = vpPos.X + vpSize.X;
Assert(
    WakeContains("Right", rightShown, stdSize, vpPos, vpSize, 1f, new Vector2(vpRight - 3f, rightCenterY)),
    "Right handle center must hit wake zone."
);
Assert(
    WakeContains("Right", rightShown, stdSize, vpPos, vpSize, 1f, new Vector2(vpRight - 10f, rightCenterY + 42f + 14f)),
    "Right handle length pad & depth must hit wake zone."
);
Assert(
    !WakeContains("Right", rightShown, stdSize, vpPos, vpSize, 1f, new Vector2(vpRight - 3f, vpPos.Y + 40f)),
    "Far along right edge away from handle must miss wake zone."
);

var trShown = ComputeShown("TopRight", stdSize, vpPos, vpSize, 0f);
Assert(
    WakeContains("TopRight", trShown, stdSize, vpPos, vpSize, 1f, new Vector2(vpRight - 10f, vpPos.Y + 10f)),
    "TopRight corner diagonal point must hit wake zone."
);
Assert(
    !WakeContains("TopRight", trShown, stdSize, vpPos, vpSize, 1f, new Vector2(vpRight - 80f, vpPos.Y + 10f)),
    "Point far from TopRight corner must miss wake zone."
);

// 5. Leave-window grace debounce & blocking reset.
var dock = Activator.CreateInstance(dockType)!;
var outsideMouse = new Vector2(vpPos.X + 100f, vpPos.Y + 100f);
var dockRightPos = new Vector2(vpRight - stdSize.X - 5f, vpPos.Y + 200f);
var docked = dockType
    .GetMethod("DockFromDragRelease")!
    .Invoke(dock, [dockRightPos, stdSize, vpPos, vpSize, 18f, true, true])!
    .ToString();
Assert(docked == "Right", $"Expected Right dock, got {docked}.");
Assert(GetState(dock) == "DockedShown", "Initial dock state must be DockedShown.");

// Less than grace (0.26s) -> still DockedShown
Advance(dock, 0.20f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedShown", "Must not hide before grace period expires.");

// Blocking resets grace timer
_ = Tick(
    dock,
    0.02f,
    stdSize,
    vpPos,
    vpSize,
    1f,
    outsideMouse,
    inWin: false,
    blocked: true,
    camDown: false,
    outClick: false
);
Advance(dock, 0.20f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedShown", "Blocking must reset leave grace timer.");

// After full grace + slide duration -> DockedHidden
Advance(dock, 0.35f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedHidden", $"Expected DockedHidden after grace + slide, got {GetState(dock)}.");

// 6. Camera button guard & hover confirmation wake.
var rightWakePt = new Vector2(vpRight - 4f, dockRightPos.Y + stdSize.Y * 0.5f);
Advance(dock, 0.20f, stdSize, vpPos, vpSize, rightWakePt, camDown: true);
Assert(GetState(dock) == "DockedHidden", "Camera mouse button held must prevent wake.");

Advance(dock, 0.04f, stdSize, vpPos, vpSize, rightWakePt, camDown: false);
Assert(GetState(dock) == "DockedHidden", "Must wait for wake hover confirm delay.");

Advance(dock, 0.35f, stdSize, vpPos, vpSize, rightWakePt, camDown: false);
Assert(GetState(dock) == "DockedShown", "Unpressed hover confirm must wake back to DockedShown.");

// 6b. During Hiding, sweeping across the sliding window with camera button held must NOT cancel hide.
var insideDuringHide = new Vector2(vpRight - 50f, dockRightPos.Y + 50f);
Advance(dock, 0.30f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "Hiding", "Window should be in Hiding state after grace period.");
Advance(dock, 0.35f, stdSize, vpPos, vpSize, insideDuringHide, inWin: true, camDown: true);
Assert(GetState(dock) == "DockedHidden", "Camera mouse button held over sliding window must not cancel Hiding.");

// Unpressed mouse entering during Hiding must reverse to Showing and return to DockedShown.
_ = dockType.GetMethod("TryRevealIfHidden")!.Invoke(dock, null);
Advance(dock, 0.30f, stdSize, vpPos, vpSize, outsideMouse);
_ = Tick(
    dock,
    0.02f,
    stdSize,
    vpPos,
    vpSize,
    1f,
    outsideMouse,
    inWin: false,
    blocked: false,
    camDown: false,
    outClick: true
);
Advance(dock, 0.30f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "Hiding", "Window should enter Hiding again after outside click + grace.");
Advance(dock, 0.04f, stdSize, vpPos, vpSize, insideDuringHide, inWin: true, camDown: false);
Assert(GetState(dock) == "Showing", "Unpressed mouse inside window during Hiding must reverse to Showing.");
Advance(dock, 0.30f, stdSize, vpPos, vpSize, insideDuringHide, inWin: true, camDown: false);
Assert(GetState(dock) == "DockedShown", "Reversed Hiding slide must finish in DockedShown.");

// 7. Explicit reveal arming (disarm via enter+leave or outside click).
Advance(dock, 0.60f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedHidden", "Must hide again before explicit reveal test.");

var revealed = (bool)dockType.GetMethod("TryRevealIfHidden")!.Invoke(dock, null)!;
Assert(revealed && GetAwaitingArm(dock), "TryRevealIfHidden must arm awaitingArm.");
Advance(dock, 0.60f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedShown" && GetAwaitingArm(dock), "Explicit reveal must stay shown while mouse outside.");

// Disarm path A: mouse enters window then leaves
var insidePt = new Vector2(vpRight - 50f, dockRightPos.Y + 50f);
_ = Tick(
    dock,
    0.02f,
    stdSize,
    vpPos,
    vpSize,
    1f,
    insidePt,
    inWin: true,
    blocked: false,
    camDown: false,
    outClick: false
);
Assert(!GetAwaitingArm(dock), "Entering window must disarm awaitingArm.");
Advance(dock, 0.60f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedHidden", "After enter+leave, window must auto-hide.");

// Disarm path B: outside click
_ = dockType.GetMethod("TryRevealIfHidden")!.Invoke(dock, null);
Advance(dock, 0.30f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedShown" && GetAwaitingArm(dock), "Second reveal must stay armed.");
_ = Tick(
    dock,
    0.02f,
    stdSize,
    vpPos,
    vpSize,
    1f,
    outsideMouse,
    inWin: false,
    blocked: false,
    camDown: false,
    outClick: true
);
Assert(!GetAwaitingArm(dock), "Outside click must disarm awaitingArm.");
Advance(dock, 0.60f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedHidden", "After outside click, window must auto-hide.");

// 7b. Manual hide via TryHideIfShown bypasses blocked/inWin during slide and reverses cleanly on re-reveal.
_ = dockType.GetMethod("TryRevealIfHidden")!.Invoke(dock, null);
Advance(dock, 0.30f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedShown" && GetAwaitingArm(dock), "Window must be DockedShown before manual hide test.");

var manualHidden = (bool)dockType.GetMethod("TryHideIfShown")!.Invoke(dock, null)!;
Assert(
    manualHidden && GetState(dock) == "Hiding" && !GetAwaitingArm(dock),
    "TryHideIfShown must enter Hiding and disarm."
);

// Even with blocked=true (e.g. Settings/Static modal open) and mouse inside window, manual hide must complete to DockedHidden.
Advance(dock, 0.40f, stdSize, vpPos, vpSize, insidePt, inWin: true, blocked: true);
Assert(GetState(dock) == "DockedHidden", "Manual hide must complete to DockedHidden despite blocked and inWin.");
Assert(
    !(bool)dockType.GetMethod("TryHideIfShown")!.Invoke(dock, null)!,
    "TryHideIfShown must return false when already DockedHidden."
);

// Reveal mid-slide, then immediately manual-hide mid-Showing.
Assert(
    (bool)dockType.GetMethod("TryRevealIfHidden")!.Invoke(dock, null)!,
    "TryRevealIfHidden must reveal from DockedHidden."
);
Advance(dock, 0.06f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "Showing", "Window should be mid-Showing before mid-slide manual hide.");
Assert(
    (bool)dockType.GetMethod("TryHideIfShown")!.Invoke(dock, null)!,
    "TryHideIfShown must reverse Showing into Hiding."
);
Advance(dock, 0.06f, stdSize, vpPos, vpSize, insidePt, inWin: true, blocked: true);
Assert(GetState(dock) == "Hiding", "Mid-slide manual hide must remain in Hiding despite blocked/inWin.");

// Re-reveal mid-Hiding must reverse back to Showing and finish in DockedShown.
Assert(
    (bool)dockType.GetMethod("TryRevealIfHidden")!.Invoke(dock, null)!,
    "TryRevealIfHidden must reverse manual Hiding into Showing."
);
Advance(dock, 0.40f, stdSize, vpPos, vpSize, outsideMouse, blocked: true);
Assert(GetState(dock) == "DockedShown", "Re-reveal during manual Hiding must finish in DockedShown.");

// Return to DockedHidden before DisableAndReveal test.
Assert((bool)dockType.GetMethod("TryHideIfShown")!.Invoke(dock, null)!, "Manual hide before DisableAndReveal.");
Advance(dock, 0.40f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "DockedHidden", "Window must be DockedHidden before DisableAndReveal test.");

// 8. DisableAndReveal slides back to shownPos and ends in Free.
dockType.GetMethod("DisableAndReveal")!.Invoke(dock, null);
Advance(dock, 0.40f, stdSize, vpPos, vpSize, outsideMouse);
Assert(GetState(dock) == "Free" && GetTarget(dock) == "None", "DisableAndReveal must return to Free/None.");

// 8b. Restoring dock state after plugin reload from an edge-aligned ImGui position.
var reloadedDock = Activator.CreateInstance(dockType)!;
var restoreMethod = dockType.GetMethod("DockFromRestoredBounds")!;
var restoredTarget = restoreMethod
    .Invoke(reloadedDock, [new Vector2(vpRight - stdSize.X, vpPos.Y + 200f), stdSize, vpPos, vpSize, 4f, true])!
    .ToString();
Assert(
    restoredTarget == "Right" && GetState(reloadedDock) == "DockedShown" && GetAwaitingArm(reloadedDock),
    "Edge-aligned restored window must immediately enter DockedShown with AwaitingArm=true."
);
Assert(
    !(bool)dockType.GetProperty("IsSnapActive")!.GetValue(reloadedDock)!,
    "Restored dock must not trigger a drag snap animation."
);

// Must stay visible until mouse enters+leaves or clicks outside, then auto-hide without dragging.
Advance(reloadedDock, 0.50f, stdSize, vpPos, vpSize, outsideMouse);
Assert(
    GetState(reloadedDock) == "DockedShown",
    "Restored dock must remain visible before first interaction disarms AwaitingArm."
);
_ = Tick(
    reloadedDock,
    0.02f,
    stdSize,
    vpPos,
    vpSize,
    1f,
    new Vector2(vpRight - 50f, vpPos.Y + 250f),
    inWin: true,
    blocked: false,
    camDown: false,
    outClick: false
);
Advance(reloadedDock, 0.60f, stdSize, vpPos, vpSize, outsideMouse);
Assert(
    GetState(reloadedDock) == "DockedHidden",
    "Restored dock must auto-hide after mouse enters and leaves without requiring a drag."
);

// Non-edge window or disabled setting must not auto-dock on restore.
var freeReloaded = Activator.CreateInstance(dockType)!;
Assert(
    restoreMethod
        .Invoke(
            freeReloaded,
            [new Vector2(vpRight - stdSize.X - 12f, vpPos.Y + 200f), stdSize, vpPos, vpSize, 4f, true]
        )!
        .ToString() == "None",
    "Window 12px away from edge must stay Free on restore."
);
Assert(
    restoreMethod
        .Invoke(freeReloaded, [new Vector2(vpRight - stdSize.X, vpPos.Y + 200f), stdSize, vpPos, vpSize, 4f, false])!
        .ToString() == "None",
    "Disabled EnableEdgeAutoHide must not restore dock."
);

// 9. Viewport out-of-bounds clamping.
Assert(
    !TryClamp(new Vector2(vpPos.X + 200f, vpPos.Y + 120f), stdSize, vpPos, vpSize, out var unchanged),
    "Visible window must not be clamped."
);
AssertVec(unchanged, new Vector2(vpPos.X + 200f, vpPos.Y + 120f), "Visible window pos");

Assert(
    TryClamp(new Vector2(vpRight + 400f, vpPos.Y - 500f), stdSize, vpPos, vpSize, out var clampedOut),
    "Offscreen window must be clamped."
);
AssertVec(clampedOut, new Vector2(vpRight - stdSize.X, vpPos.Y), "Clamped offscreen pos");

// 10. Configuration.EnableEdgeAutoHide backward compatibility (v2 stays 2, missing -> true, false -> false).
var currentVersion = (int)
    configType.GetField("CurrentVersion", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
Assert(currentVersion == 2, "Configuration.CurrentVersion must stay 2.");
var defaultConfig = Activator.CreateInstance(configType)!;
var edgeHideProp = configType.GetProperty("EnableEdgeAutoHide", BindingFlags.Instance | BindingFlags.Public)!;
Assert((bool)edgeHideProp.GetValue(defaultConfig)!, "EnableEdgeAutoHide must default to true.");

var deserializeMethod = configType.GetMethod("DeserializeCurrent", BindingFlags.Static | BindingFlags.NonPublic)!;
var legacyV2Json = System.Text.Json.Nodes.JsonNode.Parse("""{"Version":2,"Theme":"momoi"}""")!.AsObject();
var legacyConfig = deserializeMethod.Invoke(null, [legacyV2Json])!;
Assert((bool)edgeHideProp.GetValue(legacyConfig)!, "Missing EnableEdgeAutoHide in v2 config must deserialize as true.");

var disabledV2Json = System
    .Text.Json.Nodes.JsonNode.Parse("""{"Version":2,"Theme":"momoi","EnableEdgeAutoHide":false}""")!
    .AsObject();
var disabledConfig = deserializeMethod.Invoke(null, [disabledV2Json])!;
Assert(!(bool)edgeHideProp.GetValue(disabledConfig)!, "Explicit EnableEdgeAutoHide=false must deserialize as false.");

// 11. Configuration.EdgeDockHandleOpacity default, backward compatibility, and clamping (0..100).
var opacityProp = configType.GetProperty("EdgeDockHandleOpacity", BindingFlags.Instance | BindingFlags.Public)!;
Assert((int)opacityProp.GetValue(defaultConfig)! == 100, "EdgeDockHandleOpacity must default to 100.");
Assert(
    (int)opacityProp.GetValue(legacyConfig)! == 100,
    "Missing EdgeDockHandleOpacity in v2 config must deserialize as 100."
);

var zeroOpacityJson = System
    .Text.Json.Nodes.JsonNode.Parse("""{"Version":2,"Theme":"momoi","EdgeDockHandleOpacity":0}""")!
    .AsObject();
Assert(
    (int)opacityProp.GetValue(deserializeMethod.Invoke(null, [zeroOpacityJson])!)! == 0,
    "EdgeDockHandleOpacity=0 must deserialize as 0."
);

var midOpacityJson = System
    .Text.Json.Nodes.JsonNode.Parse("""{"Version":2,"Theme":"momoi","EdgeDockHandleOpacity":45}""")!
    .AsObject();
Assert(
    (int)opacityProp.GetValue(deserializeMethod.Invoke(null, [midOpacityJson])!)! == 45,
    "EdgeDockHandleOpacity=45 must deserialize as 45."
);

var lowOpacityJson = System
    .Text.Json.Nodes.JsonNode.Parse("""{"Version":2,"Theme":"momoi","EdgeDockHandleOpacity":-15}""")!
    .AsObject();
Assert(
    (int)opacityProp.GetValue(deserializeMethod.Invoke(null, [lowOpacityJson])!)! == 0,
    "Negative EdgeDockHandleOpacity must clamp to 0."
);

var highOpacityJson = System
    .Text.Json.Nodes.JsonNode.Parse("""{"Version":2,"Theme":"momoi","EdgeDockHandleOpacity":140}""")!
    .AsObject();
Assert(
    (int)opacityProp.GetValue(deserializeMethod.Invoke(null, [highOpacityJson])!)! == 100,
    "EdgeDockHandleOpacity above 100 must clamp to 100."
);

Console.WriteLine(
    "WindowEdgeDock 16-combo resolution, geometry, state machine, arming, clamping, and config checks passed."
);
