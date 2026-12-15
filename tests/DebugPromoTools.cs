#!/usr/bin/env dotnet
// dotnet run --file tests/DebugPromoTools.cs after building the plugin in Debug.
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3

using System.Buffers.Binary;
using System.Collections;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;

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

var assembly = Assembly.LoadFrom(pluginPath);

VerifyPngEncoder(assembly);
VerifyTextWrapping(assembly);
VerifyScreenshotHotkeyEvaluation(assembly);
VerifyShowcaseDatasetAndGlyphs(assembly);
VerifyShowcaseAvatarResolution(assembly);
await VerifyShowcaseHostAndServicesAsync(assembly).ConfigureAwait(false);

Console.WriteLine(
    "PngEncoder, CJK/mixed-script wrapping, expanded ShowcaseDataset (32 friends, 8 groups, 20 conversations x 10-40 msgs), avatar resolution, 6-store sandbox seeding, 2s AI loading delay, and cleanup passed."
);

static void VerifyPngEncoder(Assembly assembly)
{
    var encoder = assembly.GetType("FFXIVMomoTalk.Debug.PngEncoder", throwOnError: true)!;
    var applyRounded = encoder.GetMethod("ApplyRoundedCornersAlpha", BindingFlags.Static | BindingFlags.Public)!;
    var encodeRgba = encoder.GetMethod("EncodeRgba", BindingFlags.Static | BindingFlags.Public)!;

    const int width = 64;
    const int height = 48;
    const float radius = 10f;
    var pixels = new byte[width * height * 4];
    for (var i = 0; i < pixels.Length; i += 4)
    {
        pixels[i] = 250;
        pixels[i + 1] = 120;
        pixels[i + 2] = 160;
        pixels[i + 3] = 255;
    }

    applyRounded.Invoke(null, [pixels, width, height, radius]);

    // Four outer corners must be fully transparent with RGB cleared to zero.
    foreach (var (x, y) in new[] { (0, 0), (width - 1, 0), (0, height - 1), (width - 1, height - 1) })
    {
        var idx = (y * width + x) * 4;
        if (pixels[idx] != 0 || pixels[idx + 1] != 0 || pixels[idx + 2] != 0 || pixels[idx + 3] != 0)
            throw new InvalidOperationException($"Corner ({x},{y}) was not cleared to transparent zero.");
    }

    // Center pixel must remain opaque with original RGB.
    var centerIdx = ((height / 2) * width + (width / 2)) * 4;
    if (
        pixels[centerIdx] != 250
        || pixels[centerIdx + 1] != 120
        || pixels[centerIdx + 2] != 160
        || pixels[centerIdx + 3] != 255
    )
    {
        throw new InvalidOperationException("Center pixel was modified by rounded corner cropping.");
    }

    // Verify anti-aliased edge pixels exist along the rounded arc.
    var hasAntiAliasedAlpha = false;
    for (var y = 0; y < 12; y++)
    {
        for (var x = 0; x < 12; x++)
        {
            var a = pixels[(y * width + x) * 4 + 3];
            if (a is > 0 and < 255)
                hasAntiAliasedAlpha = true;
        }
    }

    if (!hasAntiAliasedAlpha)
        throw new InvalidOperationException("Expected anti-aliased intermediate alpha values along rounded arc.");

    var encode = encodeRgba.CreateDelegate<EncodeRgbaFn>();
    var png = encode(pixels, width, height);

    ReadOnlySpan<byte> expectedSig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    if (png.Length < 8 || !png.AsSpan(0, 8).SequenceEqual(expectedSig))
        throw new InvalidOperationException("Encoded PNG signature mismatch.");

    var offset = 8;
    var ihdrSeen = false;
    var iendSeen = false;
    using var idatStream = new MemoryStream();
    while (offset < png.Length)
    {
        var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
        var typeSpan = png.AsSpan(offset + 4, 4);
        var dataSpan = png.AsSpan(offset + 8, length);
        var actualCrc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length, 4));
        var computedCrc = ComputePngCrc(typeSpan, dataSpan);
        if (actualCrc != computedCrc)
            throw new InvalidOperationException("PNG chunk CRC32 mismatch.");

        if (typeSpan.SequenceEqual("IHDR"u8))
        {
            ihdrSeen = true;
            var w = BinaryPrimitives.ReadInt32BigEndian(dataSpan[..4]);
            var h = BinaryPrimitives.ReadInt32BigEndian(dataSpan.Slice(4, 4));
            if (w != width || h != height || dataSpan[8] != 8 || dataSpan[9] != 6)
                throw new InvalidOperationException("PNG IHDR dimensions or color format mismatch.");
        }
        else if (typeSpan.SequenceEqual("IDAT"u8))
        {
            idatStream.Write(dataSpan);
        }
        else if (typeSpan.SequenceEqual("IEND"u8))
        {
            iendSeen = true;
        }

        offset += 12 + length;
    }

    if (!ihdrSeen || !iendSeen || offset != png.Length)
        throw new InvalidOperationException("PNG chunk structure incomplete.");

    idatStream.Position = 0;
    using var zlib = new ZLibStream(idatStream, CompressionMode.Decompress);
    using var raw = new MemoryStream();
    zlib.CopyTo(raw);
    var scanlines = raw.ToArray();
    var expectedScanlineBytes = height * (1 + width * 4);
    if (scanlines.Length != expectedScanlineBytes)
        throw new InvalidOperationException(
            $"Decompressed PNG scanlines length {scanlines.Length} != expected {expectedScanlineBytes}."
        );

    for (var y = 0; y < height; y++)
    {
        var rowStart = y * (1 + width * 4);
        if (scanlines[rowStart] != 0)
            throw new InvalidOperationException("Expected filter type 0.");

        if (!scanlines.AsSpan(rowStart + 1, width * 4).SequenceEqual(pixels.AsSpan(y * width * 4, width * 4)))
            throw new InvalidOperationException("Decompressed PNG pixels do not match source RGBA buffer.");
    }
}

static uint ComputePngCrc(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
{
    var crc = 0xFFFFFFFFu;
    foreach (var b in type)
        crc = UpdateByte(crc, b);
    foreach (var b in data)
        crc = UpdateByte(crc, b);
    return crc ^ 0xFFFFFFFFu;

    static uint UpdateByte(uint c, byte b)
    {
        c ^= b;
        for (var i = 0; i < 8; i++)
            c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        return c;
    }
}

static void VerifyTextWrapping(Assembly assembly)
{
    var visualsType = assembly.GetType("FFXIVMomoTalk.Windows.ChatVisuals", throwOnError: true)!;
    var wrapCore = visualsType.GetMethod("WrapTextCore", BindingFlags.Static | BindingFlags.NonPublic)!;
    var findUtf8Core = visualsType.GetMethod("FindUtf8WrapLengthCore", BindingFlags.Static | BindingFlags.NonPublic)!;

    Func<Rune, float> measureRune = rune => rune.Value >= 0x2E80 ? 16f : 8f;

    // Reproduction of the reported note screenshot: must not break prematurely right after "9 ".
    const string noteSample = "主力学者/占星搭档，习惯晚上 9 点（JST）开打前集合，经常帮忙带满高难爆发药和料理。";
    var wrappedNote = (string)wrapCore.Invoke(null, [noteSample, 220f, measureRune])!;
    var lines = wrappedNote.Split('\n');
    if (lines.Length < 2)
        throw new InvalidOperationException("Expected sample note to wrap into multiple lines.");
    if (lines[0].TrimEnd().EndsWith('9'))
        throw new InvalidOperationException($"Note wrapped prematurely right after '9': {wrappedNote}");
    if (lines[0].EndsWith('（'))
        throw new InvalidOperationException($"Opening bracket '（' must not be stranded at end of line: {wrappedNote}");
    foreach (var line in lines)
    {
        if (line.Length > 0 && line[0] is '，' or '。' or '）')
            throw new InvalidOperationException(
                $"Closing punctuation '{line[0]}' must not start a line: {wrappedNote}"
            );
    }

    // Whole English words & hyphen/slash breaks.
    var wrappedEn = (string)wrapCore.Invoke(null, ["Wednesday night raid/prog schedule", 150f, measureRune])!;
    if (
        wrappedEn.Contains("Wedne\n", StringComparison.Ordinal)
        || wrappedEn.Contains("sched\n", StringComparison.Ordinal)
    )
        throw new InvalidOperationException($"English words must not break mid-word: {wrappedEn}");

    // Oversized token with no spaces must still wrap rune-by-rune within maxWidth.
    var wrappedLong = (string)wrapCore.Invoke(null, ["Supercalifragilisticexpialidocious", 96f, measureRune])!;
    foreach (var seg in wrappedLong.Split('\n'))
    {
        if (seg.Length * 8f > 96.5f)
            throw new InvalidOperationException($"Oversized token exceeded wrapWidth: '{seg}'");
    }

    // UTF-8 editor wrap helper must keep valid UTF-8 boundary and not break right after "9 ".
    var utf8Bytes = Encoding.UTF8.GetBytes("主力学者 9 点集合");
    var fitLen = (int)findUtf8Core.CreateDelegate<FindUtf8WrapLengthCoreFn>()(utf8Bytes, 200f, measureRune);
    if (fitLen != utf8Bytes.Length)
        throw new InvalidOperationException($"Expected full UTF-8 line to fit 200px, got {fitLen}/{utf8Bytes.Length}.");

    var partialLen = (int)findUtf8Core.CreateDelegate<FindUtf8WrapLengthCoreFn>()(utf8Bytes, 110f, measureRune);
    var partialStr = Encoding.UTF8.GetString(utf8Bytes.AsSpan(0, partialLen));
    if (partialLen <= 0 || partialLen >= utf8Bytes.Length || partialStr.EndsWith('\uFFFD'))
        throw new InvalidOperationException($"Expected clean partial UTF-8 wrap boundary, got '{partialStr}'.");
}

static void VerifyScreenshotHotkeyEvaluation(Assembly assembly)
{
    var controllerType = assembly.GetType("FFXIVMomoTalk.Debug.DebugPromoController", throwOnError: true)!;
    var evaluate = controllerType
        .GetMethod("EvaluateScreenshotHotkey", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<EvaluateScreenshotHotkeyFn>();

    var wasDown = false;

    // 1. Triggers on Ctrl+Shift+F12 even when ImGui reports false (WantTextInput == false in Dalamud 15).
    if (!evaluate(true, true, true, false, true, false, ref wasDown) || !wasDown)
        throw new InvalidOperationException("Expected Ctrl+Shift+F12 to trigger when ImGui reported false.");

    // 2. Does not re-trigger while F12 remains held, then re-arms after F12 release.
    if (evaluate(true, true, true, false, true, false, ref wasDown) || !wasDown)
        throw new InvalidOperationException("Expected held Ctrl+Shift+F12 not to repeat.");
    if (evaluate(true, true, false, false, true, false, ref wasDown) || wasDown)
        throw new InvalidOperationException("Expected F12 release to disarm held state.");

    // 3. Ignored when game window is not in foreground.
    wasDown = true;
    if (evaluate(false, true, true, true, true, true, ref wasDown) || wasDown)
        throw new InvalidOperationException("Expected background focus not to trigger and to clear held state.");

    // 4. Stale low-order bit is ignored when allowSinceLastPoll == false, honored when allowSinceLastPoll == true.
    if (evaluate(true, true, false, true, false, false, ref wasDown))
        throw new InvalidOperationException("Expected stale f12PressedSinceLastPoll to be ignored on cold poll.");
    if (!evaluate(true, true, false, true, true, false, ref wasDown) || wasDown)
        throw new InvalidOperationException("Expected sub-frame tap to trigger when allowSinceLastPoll is true.");
}

static void VerifyShowcaseDatasetAndGlyphs(Assembly assembly)
{
    var datasetType = assembly.GetType("FFXIVMomoTalk.Debug.ShowcaseDataset", throwOnError: true)!;
    var normalize = datasetType.GetMethod("NormalizeLanguage", BindingFlags.Static | BindingFlags.Public)!;
    if (
        (string)normalize.Invoke(null, ["zh-Hans"])! != "zh-Hans"
        || (string)normalize.Invoke(null, ["zh-Hant"])! != "zh-Hant"
        || (string)normalize.Invoke(null, ["en"])! != "en"
        || (string)normalize.Invoke(null, ["ja"])! != "en"
        || (string)normalize.Invoke(null, ["de"])! != "en"
        || (string)normalize.Invoke(null, [null])! != "en"
    )
    {
        throw new InvalidOperationException("ShowcaseDataset.NormalizeLanguage did not apply trilingual fallback.");
    }

    var build = datasetType.GetMethod("Build", BindingFlags.Static | BindingFlags.Public)!;
    var friendDatesType = assembly.GetType("FFXIVMomoTalk.Chat.FriendDates", throwOnError: true)!;
    var toLocalDate = friendDatesType.GetMethod("ToLocalDate", BindingFlags.Static | BindingFlags.Public)!;
    var tryGetUpcoming = friendDatesType.GetMethod(
        "TryGetUpcomingAnniversary",
        BindingFlags.Static | BindingFlags.Public
    )!;

    var enData = build.Invoke(null, ["en", new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Local)])!;
    var hansData = build.Invoke(null, ["zh-Hans", new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Local)])!;
    var hantData = build.Invoke(null, ["zh-Hant", new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Local)])!;

    var snapshotProp = enData.GetType().GetProperty("Snapshot")!;
    var enSnapshot = snapshotProp.GetValue(enData)!;
    var hansSnapshot = snapshotProp.GetValue(hansData)!;
    var hantSnapshot = snapshotProp.GetValue(hantData)!;

    var friendsProp = enSnapshot.GetType().GetProperty("Friends")!;
    var enFriends = (IDictionary)friendsProp.GetValue(enSnapshot)!;
    if (enFriends.Count != 32)
        throw new InvalidOperationException($"Expected 32 showcase friends, got {enFriends.Count}.");

    var fcProp = enSnapshot.GetType().GetProperty("FreeCompany")!;
    var lsProp = enSnapshot.GetType().GetProperty("Linkshells")!;
    var cwlsProp = enSnapshot.GetType().GetProperty("CrossWorldLinkshells")!;
    var staticsProp = enSnapshot.GetType().GetProperty("Statics")!;
    var partyProp = enSnapshot.GetType().GetProperty("Party")!;

    var lsDict = (IDictionary)lsProp.GetValue(enSnapshot)!;
    var cwlsDict = (IDictionary)cwlsProp.GetValue(enSnapshot)!;
    var staticsDict = (IDictionary)staticsProp.GetValue(enSnapshot)!;
    if (
        fcProp.GetValue(enSnapshot) is null
        || lsDict.Count != 2
        || cwlsDict.Count != 4
        || staticsDict.Count != 1
        || partyProp.GetValue(enSnapshot) is null
    )
    {
        throw new InvalidOperationException(
            $"Showcase snapshot group counts mismatch: LS={lsDict.Count}, CWLS={cwlsDict.Count}, Static={staticsDict.Count}."
        );
    }

    // Verify FFXIV role nameplate colors for the 7 static friend members + 1 violet friend (8 total).
    var friendColors = (IDictionary)enData.GetType().GetProperty("FriendColors")!.GetValue(enData)!;
    if (friendColors.Count != 8)
        throw new InvalidOperationException($"Expected 8 custom friend name colors, got {friendColors.Count}.");

    var firstStatic = staticsDict.Values.Cast<object>().First();
    var staticMembers = (IEnumerable)firstStatic.GetType().GetProperty("Members")!.GetValue(firstStatic)!;
    var selfId = (ulong)
        datasetType.GetField("SelfContentId", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
    var tankCount = 0;
    var healerCount = 0;
    var dpsCount = 0;
    foreach (var member in staticMembers)
    {
        var cid = (ulong)member.GetType().GetProperty("ContentId")!.GetValue(member)!;
        if (cid == selfId)
            continue;
        if (!friendColors.Contains(cid))
            throw new InvalidOperationException($"Static member 0x{cid:X16} is missing a role nameplate color.");
        var rgb = (uint)friendColors[cid]!;
        switch (rgb)
        {
            case 0x2E7AC5u:
                tankCount++;
                break;
            case 0x1F8A5Bu:
                healerCount++;
                break;
            case 0xC0392Bu:
                dpsCount++;
                break;
            default:
                throw new InvalidOperationException($"Unexpected static role color 0x{rgb:X6} for 0x{cid:X16}.");
        }
    }
    if (tankCount != 2 || healerCount != 1 || dpsCount != 4)
        throw new InvalidOperationException(
            $"Expected 2 Tank / 1 Healer / 4 DPS friend role colors in static, got T={tankCount}, H={healerCount}, D={dpsCount}."
        );

    var convKeyType = assembly.GetType("FFXIVMomoTalk.Chat.ConversationKey", throwOnError: true)!;
    var tellFactory = convKeyType.GetMethod("Tell", BindingFlags.Static | BindingFlags.Public)!;
    var enNotes = (IDictionary)enData.GetType().GetProperty("Notes")!.GetValue(enData)!;
    var hansNotes = (IDictionary)hansData.GetType().GetProperty("Notes")!.GetValue(hansData)!;
    var hantNotes = (IDictionary)hantData.GetType().GetProperty("Notes")!.GetValue(hantData)!;
    if (enNotes.Count != 32)
        throw new InvalidOperationException($"Expected 32 notes (24 friends + 8 groups), got {enNotes.Count}.");

    var notelessFriends = 0;
    foreach (ulong cid in enFriends.Keys)
    {
        var tellKey = tellFactory.Invoke(null, [cid])!;
        if (enNotes.Contains(tellKey))
            continue;

        notelessFriends++;
        if (friendColors.Contains(cid))
            throw new InvalidOperationException(
                $"Noteless showcase friend 0x{cid:X16} must not have a custom nameplate color."
            );
    }
    if (notelessFriends != 8)
        throw new InvalidOperationException($"Expected 8 uncolored friends without notes, got {notelessFriends}.");

    var groupStyles = (IDictionary)enData.GetType().GetProperty("GroupStyles")!.GetValue(enData)!;
    if (groupStyles.Count != 8)
        throw new InvalidOperationException($"Expected 8 group style seeds, got {groupStyles.Count}.");
    var coloredGroupCount = groupStyles
        .Values.Cast<object>()
        .Count(s => s.GetType().GetProperty("NameColorRgb")!.GetValue(s) is not null);
    if (coloredGroupCount != 4)
        throw new InvalidOperationException(
            $"Expected 4 custom group name colors (original 4 groups), got {coloredGroupCount}."
        );

    // Verify nationality tags on foreign players and untagged default China players.
    var friendTags = (IDictionary)enData.GetType().GetProperty("FriendTags")!.GetValue(enData)!;
    if (friendTags.Count != 32)
        throw new InvalidOperationException($"Expected tags for all 32 friends, got {friendTags.Count}.");
    var allTags = friendTags.Values.Cast<IReadOnlyList<string>>().SelectMany(t => t).ToHashSet();
    foreach (
        var expectedNat in new[] { "Japan", "Vietnam", "USA", "UK", "Australia", "Singapore", "France", "Germany" }
    )
    {
        if (!allTags.Contains(expectedNat))
            throw new InvalidOperationException($"Missing nationality tag '{expectedNat}' in ShowcaseDataset.");
    }
    if (allTags.Contains("China"))
        throw new InvalidOperationException("Chinese players should remain untagged by default.");

    // Verify 20 conversations each have 10-40 messages.
    var seededMessages = (IEnumerable)enData.GetType().GetProperty("Messages")!.GetValue(enData)!;
    var countsByConv = new Dictionary<object, int>();
    foreach (var seedMsg in seededMessages)
    {
        var captured = seedMsg.GetType().GetProperty("Captured")!.GetValue(seedMsg)!;
        var descriptor = captured.GetType().GetProperty("Conversation")!.GetValue(captured)!;
        var convKey = descriptor.GetType().GetProperty("Key")!.GetValue(descriptor)!;
        countsByConv[convKey] = countsByConv.GetValueOrDefault(convKey) + 1;
    }
    if (countsByConv.Count != 20)
        throw new InvalidOperationException($"Expected 20 showcase conversations, got {countsByConv.Count}.");
    foreach (var (convKey, count) in countsByConv)
    {
        if (count is < 10 or > 40)
            throw new InvalidOperationException(
                $"Showcase conversation {convKey} has {count} messages (expected 10-40)."
            );
    }

    // Static group must match active party 100%.
    var staticKey = (string)firstStatic.GetType().GetProperty("StableKey")!.GetValue(firstStatic)!;
    var isStaticMatched = (bool)enSnapshot.GetType().GetMethod("IsStaticMatched")!.Invoke(enSnapshot, [staticKey])!;
    if (!isStaticMatched)
        throw new InvalidOperationException("Showcase static group must be a full match with ActiveParty.");

    // Showcase mode keeps only chat-list pins and no friend/group list pins.
    var enPinnedList = (IEnumerable)enData.GetType().GetProperty("Pinned")!.GetValue(enData)!;
    var friendPinsCount = 0;
    var groupPinsCount = 0;
    var chatPinsCount = 0;
    foreach (var pin in enPinnedList)
    {
        switch (pin.GetType().GetProperty("Scope")!.GetValue(pin)!.ToString())
        {
            case "Friend":
                friendPinsCount++;
                break;
            case "Group":
                groupPinsCount++;
                break;
            case "Chat":
                chatPinsCount++;
                break;
        }
    }
    if (friendPinsCount != 0 || groupPinsCount != 0 || chatPinsCount != 2)
        throw new InvalidOperationException(
            $"Expected 0 Friend, 0 Group, and 2 Chat pins in Showcase mode, got F={friendPinsCount}, G={groupPinsCount}, C={chatPinsCount}."
        );

    // Verify all 8 group names follow global server ASCII English naming (<= 20 chars) and stay uniform across locales.
    static string[] ExtractGroupNames(object snap)
    {
        var names = new List<string>(8);
        var fc = snap.GetType().GetProperty("FreeCompany")!.GetValue(snap)!;
        names.Add((string)fc.GetType().GetProperty("Name")!.GetValue(fc)!);
        foreach (DictionaryEntry e in (IDictionary)snap.GetType().GetProperty("CrossWorldLinkshells")!.GetValue(snap)!)
            names.Add((string)e.Value!.GetType().GetProperty("Name")!.GetValue(e.Value)!);
        foreach (DictionaryEntry e in (IDictionary)snap.GetType().GetProperty("Linkshells")!.GetValue(snap)!)
            names.Add((string)e.Value!.GetType().GetProperty("Name")!.GetValue(e.Value)!);
        foreach (DictionaryEntry e in (IDictionary)snap.GetType().GetProperty("Statics")!.GetValue(snap)!)
            names.Add((string)e.Value!.GetType().GetProperty("Name")!.GetValue(e.Value)!);
        return [.. names];
    }

    var enGroupNames = ExtractGroupNames(enSnapshot);
    var hansGroupNames = ExtractGroupNames(hansSnapshot);
    var hantGroupNames = ExtractGroupNames(hantSnapshot);
    if (!enGroupNames.SequenceEqual(hansGroupNames) || !enGroupNames.SequenceEqual(hantGroupNames))
        throw new InvalidOperationException("All showcase group names must remain English across UI locales.");
    foreach (var gName in enGroupNames)
    {
        if (
            string.IsNullOrWhiteSpace(gName)
            || gName.Length > 20
            || gName.Any(c => !char.IsAsciiLetterOrDigit(c) && c != ' ' && c != '-' && c != '\'')
        )
            throw new InvalidOperationException($"Invalid FFXIV global group name '{gName}'.");
    }

    // Trilingual copy must still differ across en, zh-Hans, and zh-Hant via notes.
    var staticConvKey = firstStatic.GetType().GetProperty("Key")!.GetValue(firstStatic)!;
    var enStaticNote = (string)enNotes[staticConvKey]!;
    var hansStaticNote = (string)hansNotes[staticConvKey]!;
    var hantStaticNote = (string)hantNotes[staticConvKey]!;
    if (enStaticNote == hansStaticNote || hansStaticNote == hantStaticNote)
        throw new InvalidOperationException("Showcase static group note must differ across en/zh-Hans/zh-Hant.");

    // Verify dynamic anniversaries across normal, year-end, and leap-day dates:
    // 3 upcoming non-pinned anniversaries (1 with nameplate color, 2 without).
    foreach (
        var probe in new[]
        {
            new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Local),
            new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Local),
            new DateTime(2028, 2, 29, 10, 0, 0, DateTimeKind.Local),
        }
    )
    {
        var probed = build.Invoke(null, ["en", probe])!;
        var snap = snapshotProp.GetValue(probed)!;
        var addedAtMap = (IDictionary)snap.GetType().GetProperty("FriendAddedAt")!.GetValue(snap)!;
        var colorsMap = (IDictionary)probed.GetType().GetProperty("FriendColors")!.GetValue(probed)!;
        var pinnedList = (IEnumerable)probed.GetType().GetProperty("Pinned")!.GetValue(probed)!;
        var pinnedKeys = new HashSet<object>();
        foreach (var pin in pinnedList)
        {
            var pinScope = pin.GetType().GetProperty("Scope")!.GetValue(pin)!.ToString();
            if (pinScope == "Friend")
                pinnedKeys.Add(pin.GetType().GetProperty("Conversation")!.GetValue(pin)!);
        }

        var today = DateOnly.FromDateTime(probe);
        var todayCount = 0;
        var twoDayCount = 0;
        var fiveDayCount = 0;
        var coloredCount = 0;
        var uncoloredCount = 0;

        foreach (DictionaryEntry entry in addedAtMap)
        {
            var addedDate = toLocalDate.Invoke(null, [(long)entry.Value!])!;
            var upcoming = tryGetUpcoming.Invoke(null, [addedDate, today, 7]);
            if (upcoming is null)
                continue;

            var cid = (ulong)entry.Key;
            var friendTellKey = tellFactory.Invoke(null, [cid])!;
            if (pinnedKeys.Contains(friendTellKey))
                throw new InvalidOperationException($"Anniversary friend 0x{cid:X16} must not be pinned.");

            if (colorsMap.Contains(cid))
                coloredCount++;
            else
                uncoloredCount++;

            var daysRemaining = (int)upcoming.GetType().GetProperty("DaysRemaining")!.GetValue(upcoming)!;
            if (daysRemaining == 0)
                todayCount++;
            else if (daysRemaining == 2)
                twoDayCount++;
            else if (daysRemaining == 5)
                fiveDayCount++;
        }

        if (todayCount != 1 || twoDayCount != 1 || fiveDayCount != 1 || coloredCount != 1 || uncoloredCount != 2)
            throw new InvalidOperationException(
                $"Anniversary check failed for {probe:yyyy-MM-dd}: today={todayCount}, 2d={twoDayCount}, 5d={fiveDayCount}, colored={coloredCount}, uncolored={uncoloredCount}."
            );
    }

    // Verify Loc.ChineseGlyphs covers all >= U+3000 characters in ShowcaseDataset.
    var locType = assembly.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;
    var chineseGlyphs = (
        (string)locType.GetMethod("ChineseGlyphs", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, null)!
    ).ToHashSet();
    var enumSources = datasetType.GetMethod("EnumerateChineseGlyphSources", BindingFlags.Static | BindingFlags.Public)!;
    foreach (string src in (IEnumerable)enumSources.Invoke(null, null)!)
    {
        foreach (var ch in src)
        {
            if (ch >= '\u3000' && !chineseGlyphs.Contains(ch))
                throw new InvalidOperationException(
                    $"Showcase glyph '{ch}' (U+{(int)ch:X4}) missing from Loc.ChineseGlyphs()."
                );
        }
    }
}

static void VerifyShowcaseAvatarResolution(Assembly assembly)
{
    var providerType = assembly.GetType("FFXIVMomoTalk.Debug.ShowcaseAvatarProvider", throwOnError: true)!;
    var resolve = providerType.GetMethod("ResolveAvatarFilePath", BindingFlags.Static | BindingFlags.Public)!;
    var ensureReadme = providerType.GetMethod("EnsureDirectoryAndReadme", BindingFlags.Instance | BindingFlags.Public)!;

    var tempDir = Directory.CreateTempSubdirectory("momotalk-showcase-avatar-test-");
    try
    {
        if (resolve.Invoke(null, [tempDir.FullName, "self"]) is not null)
            throw new InvalidOperationException("Missing avatar slot must return null.");

        var webpPath = Path.Combine(tempDir.FullName, "friend-1.webp");
        var jpgPath = Path.Combine(tempDir.FullName, "friend-1.jpg");
        var pngPath = Path.Combine(tempDir.FullName, "friend-1.png");
        File.WriteAllBytes(webpPath, [1, 2, 3]);
        if ((string?)resolve.Invoke(null, [tempDir.FullName, "friend-1"]) != webpPath)
            throw new InvalidOperationException("Expected .webp match when only .webp exists.");

        File.WriteAllBytes(jpgPath, [1, 2, 3]);
        if ((string?)resolve.Invoke(null, [tempDir.FullName, "friend-1"]) != jpgPath)
            throw new InvalidOperationException("Expected .jpg to take priority over .webp.");

        File.WriteAllBytes(pngPath, [1, 2, 3]);
        if ((string?)resolve.Invoke(null, [tempDir.FullName, "friend-1"]) != pngPath)
            throw new InvalidOperationException("Expected .png to take highest priority.");

        var avatarDir = Path.Combine(tempDir.FullName, "avatars-sub");
        var instance = Activator.CreateInstance(providerType, [avatarDir, null!, null!])!;
        ensureReadme.Invoke(instance, null);
        var readmePath = Path.Combine(avatarDir, "README.txt");
        if (!File.Exists(readmePath))
            throw new InvalidOperationException("EnsureDirectoryAndReadme did not create README.txt.");

        var readmeText = File.ReadAllText(readmePath);
        if (
            !readmeText.Contains("self", StringComparison.Ordinal)
            || !readmeText.Contains("friend-32", StringComparison.Ordinal)
        )
            throw new InvalidOperationException("README.txt must document self and friend-1..friend-32.");

        // Existing README.txt must not be overwritten.
        File.WriteAllText(readmePath, "custom-readme");
        ensureReadme.Invoke(instance, null);
        if (File.ReadAllText(readmePath) != "custom-readme")
            throw new InvalidOperationException("EnsureDirectoryAndReadme must preserve existing README.txt.");
    }
    finally
    {
        tempDir.Delete(recursive: true);
    }
}

static async Task VerifyShowcaseHostAndServicesAsync(Assembly assembly)
{
    var hostType = assembly.GetType("FFXIVMomoTalk.Debug.ShowcaseHost", throwOnError: true)!;
    var avatarProviderType = assembly.GetType("FFXIVMomoTalk.Debug.ShowcaseAvatarProvider", throwOnError: true)!;
    var locType = assembly.GetType("FFXIVMomoTalk.Loc", throwOnError: true)!;
    var setLang = locType.GetMethod("SetLanguage", BindingFlags.Static | BindingFlags.Public)!;
    var createAndSeed = hostType.GetMethod("CreateAndSeedAsync", BindingFlags.Static | BindingFlags.Public)!;

    var tempBase = Directory.CreateTempSubdirectory("momotalk-showcase-host-test-");
    object? zhHost = null;
    object? enHost = null;
    try
    {
        var avatarProvider = Activator.CreateInstance(
            avatarProviderType,
            [Path.Combine(tempBase.FullName, "avatars"), null!, null!]
        )!;

        setLang.Invoke(null, ["en", "zh-Hans"]);
        zhHost = await ((Task)createAndSeed.Invoke(null, ["zh-Hans", avatarProvider, tempBase.FullName])!)
            .ContinueWith(t =>
            {
                t.GetAwaiter().GetResult();
                return t.GetType().GetProperty("Result")!.GetValue(t)!;
            })
            .ConfigureAwait(false);

        var sandboxRoot = (string)hostType.GetProperty("SandboxRoot")!.GetValue(zhHost)!;
        var charDir = Path.Combine(sandboxRoot, "characters", "5C00000000000001");
        foreach (
            var dbFile in new[]
            {
                "messages.sqlite3",
                "notes.sqlite3",
                "statics.sqlite3",
                "cache.sqlite3",
                "friend_profiles.sqlite3",
                "group_profiles.sqlite3",
            }
        )
        {
            var fullDb = Path.Combine(charDir, dbFile);
            if (!File.Exists(fullDb) || new FileInfo(fullDb).Length == 0)
                throw new InvalidOperationException($"Missing or empty seeded SQLite store: {dbFile}");
        }

        var directory = hostType.GetProperty("Directory")!.GetValue(zhHost)!;
        var snapshot = directory.GetType().GetProperty("Current")!.GetValue(directory)!;
        var session = snapshot.GetType().GetProperty("Session")!.GetValue(snapshot)!;
        var messages = hostType.GetProperty("Messages")!.GetValue(zhHost)!;
        var cache = hostType.GetProperty("Cache")!.GetValue(zhHost)!;
        var notes = hostType.GetProperty("Notes")!.GetValue(zhHost)!;
        var friendProfiles = hostType.GetProperty("FriendProfiles")!.GetValue(zhHost)!;
        var groupProfiles = hostType.GetProperty("GroupProfiles")!.GetValue(zhHost)!;
        var sender = hostType.GetProperty("Sender")!.GetValue(zhHost)!;
        var aiReply = hostType.GetProperty("AiReply")!.GetValue(zhHost)!;

        var readConvsTask = (Task)
            messages.GetType().GetMethod("ReadConversationsAsync")!.Invoke(messages, [0x5C00_0000_0000_0001UL])!;
        await readConvsTask.ConfigureAwait(false);
        var convs = (ICollection)readConvsTask.GetType().GetProperty("Result")!.GetValue(readConvsTask)!;
        if (convs.Count != 20)
            throw new InvalidOperationException($"Expected 20 seeded conversations, got {convs.Count}.");

        var readMsgsMethod = messages.GetType().GetMethod("ReadAiContextAsync")!;
        foreach (var conv in convs)
        {
            var convDescObj = conv.GetType().GetProperty("Conversation")!.GetValue(conv)!;
            var convKey = convDescObj.GetType().GetProperty("Key")!.GetValue(convDescObj)!;
            var readMsgsTask = (Task)readMsgsMethod.Invoke(messages, [0x5C00_0000_0000_0001UL, convKey, 50])!;
            await readMsgsTask.ConfigureAwait(false);
            var convMsgs = (ICollection)readMsgsTask.GetType().GetProperty("Result")!.GetValue(readMsgsTask)!;
            if (convMsgs.Count is < 10 or > 40)
                throw new InvalidOperationException(
                    $"SQLite conversation {convKey} has {convMsgs.Count} messages (expected 10-40)."
                );
        }

        var readHiddenTask = (Task)
            cache.GetType().GetMethod("ReadHiddenConversationsAsync")!.Invoke(cache, [0x5C00_0000_0000_0001UL])!;
        await readHiddenTask.ConfigureAwait(false);
        var hidden = ((IEnumerable)readHiddenTask.GetType().GetProperty("Result")!.GetValue(readHiddenTask)!)
            .Cast<object>()
            .Count();
        if (hidden != 1)
            throw new InvalidOperationException($"Expected 1 seeded hidden conversation, got {hidden}.");

        var readNotesTask = (Task)
            notes.GetType().GetMethod("ReadNotesAsync")!.Invoke(notes, [0x5C00_0000_0000_0001UL])!;
        await readNotesTask.ConfigureAwait(false);
        var notesMap = (IDictionary)readNotesTask.GetType().GetProperty("Result")!.GetValue(readNotesTask)!;
        if (notesMap.Count != 32)
            throw new InvalidOperationException($"Expected 32 notes (24 friends + 8 groups), got {notesMap.Count}.");

        var readFriendProfTask = (Task)
            friendProfiles.GetType().GetMethod("ReadAllAsync")!.Invoke(friendProfiles, [0x5C00_0000_0000_0001UL])!;
        await readFriendProfTask.ConfigureAwait(false);
        var fp = readFriendProfTask.GetType().GetProperty("Result")!.GetValue(readFriendProfTask)!;
        if (((IDictionary)fp.GetType().GetProperty("Tags")!.GetValue(fp)!).Count != 32)
            throw new InvalidOperationException("Expected tags for all 32 showcase friends.");
        if (((IDictionary)fp.GetType().GetProperty("NameColors")!.GetValue(fp)!).Count != 8)
            throw new InvalidOperationException(
                "Expected custom name colors for 8 showcase friends (7 static role colors + 1 violet)."
            );

        var readGroupProfTask = (Task)
            groupProfiles.GetType().GetMethod("ReadAllAsync")!.Invoke(groupProfiles, [0x5C00_0000_0000_0001UL])!;
        await readGroupProfTask.ConfigureAwait(false);
        var gp = readGroupProfTask.GetType().GetProperty("Result")!.GetValue(readGroupProfTask)!;
        if (((IDictionary)gp.GetType().GetProperty("AvatarIcons")!.GetValue(gp)!).Count != 8)
            throw new InvalidOperationException("Expected custom avatar icons for all 8 showcase groups.");
        if (((IDictionary)gp.GetType().GetProperty("NameColors")!.GetValue(gp)!).Count != 4)
            throw new InvalidOperationException("Expected custom group name colors for only the original 4 groups.");

        // Verify ShowcaseAiReplyService.IsConfigured, TryGenerate (with cross-language translation), and TryTestConnection.
        if (!(bool)aiReply.GetType().GetProperty("IsConfigured")!.GetValue(aiReply)!)
            throw new InvalidOperationException("ShowcaseAiReplyService.IsConfigured must be true.");

        var convKeyType = assembly.GetType("FFXIVMomoTalk.Chat.ConversationKey", throwOnError: true)!;
        var tellKey = convKeyType
            .GetMethod("Tell", BindingFlags.Static | BindingFlags.Public)!
            .Invoke(null, [0x5C00_0000_0000_0101UL])!;
        object?[] findArgs = [tellKey, null];
        var target = snapshot.GetType().GetMethod("FindSendTarget")!.Invoke(snapshot, findArgs)!;
        var convDescType = assembly.GetType("FFXIVMomoTalk.Chat.ConversationDescriptor", throwOnError: true)!;
        var friendsDict = (IDictionary)snapshot.GetType().GetProperty("Friends")!.GetValue(snapshot)!;
        var friend0 = friendsDict[0x5C00_0000_0000_0101UL]!;
        var convDesc = convDescType.GetMethod("FromFriend")!.Invoke(null, [friend0])!;

        var emptyMsgs = Array.CreateInstance(
            assembly.GetType("FFXIVMomoTalk.Chat.ChatMessage", throwOnError: true)!,
            0
        );
        var tryGenerate = aiReply.GetType().GetMethod("TryGenerate")!;
        var getState = aiReply.GetType().GetMethod("GetState")!;
        var clearReply = aiReply.GetType().GetMethod("Clear")!;

        // Host ShowcaseAiReplyService defaults to 2s loading delay: immediate state must be Loading, and duplicate calls rejected.
        if (!(bool)tryGenerate.Invoke(aiReply, [session, convDesc, target, "Bahamut", emptyMsgs, null, "en"])!)
            throw new InvalidOperationException("ShowcaseAiReplyService.TryGenerate failed.");
        var immediateState = getState.Invoke(aiReply, [tellKey])!;
        if (immediateState.GetType().GetProperty("Status")!.GetValue(immediateState)!.ToString() != "Loading")
            throw new InvalidOperationException("Expected immediate AiReplyStatus.Loading after TryGenerate.");
        if ((bool)tryGenerate.Invoke(aiReply, [session, convDesc, target, "Bahamut", emptyMsgs, null, "en"])!)
            throw new InvalidOperationException("Expected duplicate TryGenerate while Loading to return false.");
        clearReply.Invoke(aiReply, [tellKey]);

        // Verify simulated Loading -> Ready transition with shortened delay + Clear cancellation on isolated service.
        var datasetBuild = assembly
            .GetType("FFXIVMomoTalk.Debug.ShowcaseDataset", throwOnError: true)!
            .GetMethod("Build", BindingFlags.Static | BindingFlags.Public)!;
        var isolatedData = datasetBuild.Invoke(
            null,
            ["zh-Hans", new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Local)]
        )!;
        var showcaseAiType = assembly.GetType("FFXIVMomoTalk.Debug.ShowcaseAiReplyService", throwOnError: true)!;
        using var timedAi = (IDisposable)
            Activator.CreateInstance(showcaseAiType, [isolatedData, TimeSpan.FromMilliseconds(120)])!;
        if (!(bool)tryGenerate.Invoke(timedAi, [session, convDesc, target, "Bahamut", emptyMsgs, null, "en"])!)
            throw new InvalidOperationException("Timed ShowcaseAiReplyService.TryGenerate failed.");
        if (
            getState
                .Invoke(timedAi, [tellKey])!
                .GetType()
                .GetProperty("Status")!
                .GetValue(getState.Invoke(timedAi, [tellKey]))!
                .ToString() != "Loading"
        )
            throw new InvalidOperationException("Timed ShowcaseAiReplyService must start in Loading.");

        object? readyState = null;
        for (var i = 0; i < 40; i++)
        {
            await Task.Delay(25).ConfigureAwait(false);
            readyState = getState.Invoke(timedAi, [tellKey])!;
            if (readyState.GetType().GetProperty("Status")!.GetValue(readyState)!.ToString() == "Ready")
                break;
        }
        if (readyState?.GetType().GetProperty("Status")!.GetValue(readyState)!.ToString() != "Ready")
            throw new InvalidOperationException(
                "Timed ShowcaseAiReplyService did not transition from Loading to Ready."
            );

        var options = (IList)readyState.GetType().GetProperty("Options")!.GetValue(readyState)!;
        if (options.Count != 3)
            throw new InvalidOperationException($"Expected 3 AI reply options, got {options.Count}.");
        var firstTranslation = (string?)options[0]!.GetType().GetProperty("Translation")!.GetValue(options[0]);
        if (string.IsNullOrWhiteSpace(firstTranslation))
            throw new InvalidOperationException(
                "Expected cross-language Translation when forcedLanguageCode != UI language."
            );

        // Verify Clear cancels pending delay.
        if (!(bool)tryGenerate.Invoke(timedAi, [session, convDesc, target, "Bahamut", emptyMsgs, null, "en"])!)
            throw new InvalidOperationException("Second TryGenerate failed.");
        clearReply.Invoke(timedAi, [tellKey]);
        await Task.Delay(180).ConfigureAwait(false);
        var afterCancel = getState.Invoke(timedAi, [tellKey])!;
        if (afterCancel.GetType().GetProperty("Status")!.GetValue(afterCancel)!.ToString() != "Idle")
            throw new InvalidOperationException("Expected Clear to cancel pending Loading reply and remain Idle.");

        if (!(bool)aiReply.GetType().GetMethod("TryTestConnection")!.Invoke(aiReply, null)!)
            throw new InvalidOperationException("ShowcaseAiReplyService.TryTestConnection must succeed.");

        // Verify ShowcaseChatSender writes directly to sandbox MessageStore.
        var trySubmit = sender.GetType().GetMethod("TrySubmit")!;
        object?[] submitArgs = [session, target, "Hello from Showcase test", null, null];
        if (!(bool)trySubmit.Invoke(sender, submitArgs)!)
            throw new InvalidOperationException("ShowcaseChatSender.TrySubmit failed.");
        var submitTask = (Task<bool>)submitArgs[3]!;
        if (!await submitTask.ConfigureAwait(false))
            throw new InvalidOperationException("ShowcaseChatSender submission task returned false.");

        // Verify language rebuild and full sandbox directory cleanup.
        setLang.Invoke(null, ["en", "en"]);
        enHost = await ((Task)createAndSeed.Invoke(null, ["en", avatarProvider, tempBase.FullName])!)
            .ContinueWith(t =>
            {
                t.GetAwaiter().GetResult();
                return t.GetType().GetProperty("Result")!.GetValue(t)!;
            })
            .ConfigureAwait(false);
        var enRoot = (string)hostType.GetProperty("SandboxRoot")!.GetValue(enHost)!;
        if (enRoot == sandboxRoot || (string)hostType.GetProperty("Language")!.GetValue(enHost)! != "en")
            throw new InvalidOperationException("Language rebuild did not produce an isolated 'en' sandbox.");

        await ((ValueTask)hostType.GetMethod("DisposeAsync")!.Invoke(zhHost, null)!).ConfigureAwait(false);
        zhHost = null;
        await ((ValueTask)hostType.GetMethod("DisposeAsync")!.Invoke(enHost, null)!).ConfigureAwait(false);
        enHost = null;
        if (Directory.Exists(sandboxRoot) || Directory.Exists(enRoot))
            throw new InvalidOperationException("ShowcaseHost.DisposeAsync did not delete sandbox directories.");
    }
    finally
    {
        if (zhHost is not null)
            await ((ValueTask)hostType.GetMethod("DisposeAsync")!.Invoke(zhHost, null)!).ConfigureAwait(false);
        if (enHost is not null)
            await ((ValueTask)hostType.GetMethod("DisposeAsync")!.Invoke(enHost, null)!).ConfigureAwait(false);
        if (Directory.Exists(tempBase.FullName))
            tempBase.Delete(recursive: true);
    }
}

internal delegate byte[] EncodeRgbaFn(ReadOnlySpan<byte> rgba, int width, int height);

internal delegate int FindUtf8WrapLengthCoreFn(ReadOnlySpan<byte> line, float wrapWidth, Func<Rune, float> measureRune);

internal delegate bool EvaluateScreenshotHotkeyFn(
    bool isForeground,
    bool modsMatch,
    bool f12Down,
    bool f12PressedSinceLastPoll,
    bool allowSinceLastPoll,
    bool imguiTriggered,
    ref bool wasComboDown
);
