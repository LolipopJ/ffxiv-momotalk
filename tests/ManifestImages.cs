#!/usr/bin/env dotnet
// dotnet run --file tests/ManifestImages.cs
#:property PublishAot=false

using System.Buffers.Binary;
using System.Xml.Linq;

const string rawRepoPrefix = "https://raw.githubusercontent.com/LolipopJ/ffxiv-momotalk/main/";
const string csprojPath = "src/FFXIVMomoTalk/FFXIVMomoTalk.csproj";
ReadOnlySpan<byte> pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

var doc = XDocument.Load(csprojPath);
var iconUrl = doc.Descendants("IconUrl").FirstOrDefault()?.Value.Trim();
Check(!string.IsNullOrEmpty(iconUrl), "IconUrl must be specified in FFXIVMomoTalk.csproj.");

var (iconWidth, iconHeight) = ReadPngDimensions(ResolveLocalPath(iconUrl!), pngSignature);
Check(
    iconWidth is >= 1 and <= 512 && iconHeight is >= 1 and <= 512,
    $"IconUrl image '{iconUrl}' is {iconWidth}x{iconHeight}, expected at most 512x512."
);

var imageUrlsRaw = doc.Descendants("ImageUrls").FirstOrDefault()?.Value ?? string.Empty;
var imageUrls = imageUrlsRaw
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .ToArray();
Check(imageUrls.Length is >= 1 and <= 5, $"ImageUrls must contain 1 to 5 entries, found {imageUrls.Length}.");

foreach (var url in imageUrls)
{
    var (width, height) = ReadPngDimensions(ResolveLocalPath(url), pngSignature);
    Check(
        width is >= 1 and <= 730 && height is >= 1 and <= 380,
        $"Preview image '{url}' is {width}x{height}, exceeding Dalamud's 730x380 limit."
    );
    Console.WriteLine($"OK {url} ({width}x{height})");
}

Console.WriteLine($"OK {iconUrl} ({iconWidth}x{iconHeight})");
Console.WriteLine("Manifest image checks passed.");

static string ResolveLocalPath(string url)
{
    Check(
        url.StartsWith(rawRepoPrefix, StringComparison.Ordinal),
        $"Manifest image URL '{url}' must start with '{rawRepoPrefix}'."
    );
    var relativePath = url[rawRepoPrefix.Length..].Replace('/', Path.DirectorySeparatorChar);
    var fullPath = Path.GetFullPath(relativePath);
    Check(File.Exists(fullPath), $"Manifest image file does not exist: {relativePath}");
    return fullPath;
}

static (uint Width, uint Height) ReadPngDimensions(string path, ReadOnlySpan<byte> signature)
{
    var header = new byte[24];
    using var stream = File.OpenRead(path);
    var bytesRead = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
    Check(bytesRead == header.Length, $"File is too short to be a valid PNG: {path}");
    Check(header.AsSpan(0, 8).SequenceEqual(signature), $"File is not a valid PNG: {path}");
    var ihdrLength = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(8, 4));
    Check(
        ihdrLength == 13 && header.AsSpan(12, 4).SequenceEqual("IHDR"u8),
        $"PNG does not begin with a valid IHDR chunk: {path}"
    );
    var width = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(16, 4));
    var height = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(20, 4));
    return (width, height);
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
