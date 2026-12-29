using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using NetStone;
using NetStone.Search.Character;

namespace FFXIVMomoTalk.Chat;

internal sealed class AvatarCache(string directory, ITextureProvider textures, IPluginLog log)
    : IAvatarProvider,
        IAsyncDisposable
{
    private static readonly TimeSpan CacheAge = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);
    private readonly Lock gate = new();
    private readonly Dictionary<AvatarKey, Lookup> lookups = new(AvatarKeyComparer.Instance);
    private readonly SemaphoreSlim requests = new(1);
    private readonly CancellationTokenSource shutdown = new();
    private readonly HttpClient images = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(12),
        MaxResponseContentBufferSize = 1024 * 1024,
    };

    private Task<LodestoneClient>? client;
    private bool disposed;

    public IDalamudTextureWrap? GetTexture(PlayerIdentity player)
    {
        if (
            player.ContentId == 0
            && (string.IsNullOrWhiteSpace(player.Name) || string.IsNullOrWhiteSpace(player.World))
        )
            return null;

        var key = AvatarKey.FromPlayer(player);
        Lookup lookup;
        AggregateException? faulted;
        lock (gate)
        {
            if (disposed)
                return null;

            if (!lookups.TryGetValue(key, out lookup!))
            {
                lookup = new Lookup();
                lookups.Add(key, lookup);
            }

            faulted = CompleteWorkLocked(lookup);

            if (lookup.Work is null && DateTimeOffset.UtcNow >= lookup.RefreshAfter)
                lookup.Work = Task.Run(() => LoadAsync(key, player, lookup, shutdown.Token));
        }

        if (faulted is not null)
        {
            log.Debug(
                "Lodestone avatar lookup faulted ({FailureType}).",
                faulted.InnerException?.GetType().Name ?? faulted.GetType().Name
            );
        }

        return lookup.GetTextureWrap(textures);
    }

    public string? TryGetCachedAvatarUrl(PlayerIdentity player, bool triggerWarmup)
    {
        if (
            player.ContentId == 0
            && (string.IsNullOrWhiteSpace(player.Name) || string.IsNullOrWhiteSpace(player.World))
        )
            return null;

        var key = AvatarKey.FromPlayer(player);
        Lookup lookup;
        AggregateException? faulted;
        var shouldReadDisk = false;
        lock (gate)
        {
            if (disposed)
                return null;

            if (!lookups.TryGetValue(key, out lookup!))
            {
                lookup = new Lookup();
                lookups.Add(key, lookup);
            }

            faulted = CompleteWorkLocked(lookup);

            if (lookup.AvatarUrl is null && !lookup.DiskMetadataChecked)
            {
                lookup.DiskMetadataChecked = true;
                shouldReadDisk = true;
            }
        }

        if (faulted is not null)
        {
            log.Debug(
                "Lodestone avatar lookup faulted ({FailureType}).",
                faulted.InnerException?.GetType().Name ?? faulted.GetType().Name
            );
        }

        if (lookup.AvatarUrl is { } cachedUrl)
            return cachedUrl;

        if (shouldReadDisk)
        {
            var entry = TryReadCacheSync(key);
            if (entry is not null)
            {
                var imagePath = Path.Combine(directory, entry.Image);
                lookup.Publish(File.Exists(imagePath) ? imagePath : null, entry.LodestoneId, url: entry.AvatarUrl);
            }
        }

        var url = lookup.AvatarUrl;
        if (
            triggerWarmup
            && url is null
            && (
                (!string.IsNullOrWhiteSpace(player.Name) && !string.IsNullOrWhiteSpace(player.World))
                || !string.IsNullOrEmpty(lookup.LodestoneId)
            )
        )
        {
            lock (gate)
            {
                if (!disposed && lookup.Work is null && DateTimeOffset.UtcNow >= lookup.RefreshAfter)
                    lookup.Work = Task.Run(() => LoadAsync(key, player, lookup, shutdown.Token));
            }
        }

        return url;
    }

    private static AggregateException? CompleteWorkLocked(Lookup lookup)
    {
        if (lookup.Work is not { IsCompleted: true } finished)
            return null;

        lookup.Work = null;
        if (finished.IsCompletedSuccessfully)
        {
            var result = finished.Result;
            lookup.Publish(result.Path, result.LodestoneId, url: result.AvatarUrl);
            lookup.RefreshAfter = result.RefreshAfter;
            return null;
        }

        lookup.RefreshAfter = DateTimeOffset.UtcNow + RetryDelay;
        return finished.Exception;
    }

    public string GetLodestoneUrl(PlayerIdentity player)
    {
        var key = AvatarKey.FromPlayer(player);
        string? lodestoneId;
        lock (gate)
            lodestoneId = lookups.TryGetValue(key, out var lookup) ? lookup.LodestoneId : null;

        if (lodestoneId is { Length: > 0 } id)
            return $"https://na.finalfantasyxiv.com/lodestone/character/{id}/";

        return $"https://na.finalfantasyxiv.com/lodestone/character/?q={Uri.EscapeDataString(player.Name)}&worldname={Uri.EscapeDataString(player.World)}";
    }

    public async ValueTask DisposeAsync()
    {
        Task<CacheResult>[] pendingWork;
        Lookup[] allLookups;
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            allLookups = lookups.Values.ToArray();
            pendingWork = allLookups.Select(lookup => lookup.Work).OfType<Task<CacheResult>>().ToArray();
        }

        await shutdown.CancelAsync().ConfigureAwait(false);
        try
        {
            if (pendingWork.Length > 0)
                await Task.WhenAll(pendingWork).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Lookup faults/cancellations must not skip disposing HTTP and synchronization resources.
        }
        finally
        {
            foreach (var lookup in allLookups)
                lookup.FlushRetiredFile();

            images.Dispose();
            requests.Dispose();
            shutdown.Dispose();

            if (client is not null)
                await DisposeClientAsync(client).ConfigureAwait(false);
        }
    }

    internal static bool Matches(PlayerIdentity player, string name, string server)
    {
        var dataCenter = server.IndexOf('[');
        var homeWorld = dataCenter < 0 ? server : server[..dataCenter];
        return StringComparer.OrdinalIgnoreCase.Equals(name.Trim(), player.Name.Trim())
            && StringComparer.OrdinalIgnoreCase.Equals(homeWorld.Trim(), player.World.Trim());
    }

    private async Task<CacheResult> LoadAsync(
        AvatarKey key,
        PlayerIdentity player,
        Lookup lookup,
        CancellationToken stopping
    )
    {
        var prefix = key.ToFilePrefix();
        var metadataPath = Path.Combine(directory, $"{prefix}.json");
        var current = await ReadCacheAsync(metadataPath, stopping).ConfigureAwait(false);
        var currentImagePath = current is not null ? Path.Combine(directory, current.Image) : null;

        if (current is not null && currentImagePath is not null)
        {
            lookup.Publish(currentImagePath, current.LodestoneId, url: current.AvatarUrl);
            if (DateTimeOffset.UtcNow < current.FetchedAt + CacheAge)
                return new CacheResult(
                    currentImagePath,
                    current.LodestoneId,
                    ValidateAvatarUrlString(current.AvatarUrl),
                    current.FetchedAt + CacheAge
                );
        }

        try
        {
            await requests.WaitAsync(stopping).ConfigureAwait(false);
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stopping);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                if (client is null || client.IsFaulted || client.IsCanceled)
                    client = LodestoneClient.GetClientAsync();

                var api = await client.WaitAsync(timeout.Token).ConfigureAwait(false);
                var avatar = await ResolveAvatarAsync(api, player, current?.LodestoneId, timeout.Token)
                    .ConfigureAwait(false);
                if (avatar is not null)
                    return await FetchAndStoreAsync(
                            prefix,
                            metadataPath,
                            current,
                            currentImagePath,
                            avatar,
                            lookup,
                            timeout.Token
                        )
                        .ConfigureAwait(false);
            }
            finally
            {
                requests.Release();
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
        catch (Exception exception)
        {
            log.Debug("Lodestone avatar lookup failed ({FailureType}).", exception.GetType().Name);
        }

        return new CacheResult(
            currentImagePath,
            current?.LodestoneId,
            ValidateAvatarUrlString(current?.AvatarUrl),
            DateTimeOffset.UtcNow + RetryDelay
        );
    }

    private async Task<CacheResult> FetchAndStoreAsync(
        string prefix,
        string metadataPath,
        CacheEntry? current,
        string? currentImagePath,
        AvatarMatch avatar,
        Lookup lookup,
        CancellationToken token
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, avatar.Url);
        var sameUrl = current is not null && StringComparer.Ordinal.Equals(current.AvatarUrl, avatar.Url.AbsoluteUri);
        if (sameUrl && current is not null)
        {
            if (!string.IsNullOrEmpty(current.ETag) && EntityTagHeaderValue.TryParse(current.ETag, out var etag))
                request.Headers.IfNoneMatch.Add(etag);

            if (current.LastModified is { } lastModified)
                request.Headers.IfModifiedSince = lastModified;
        }

        using var response = await images
            .SendAsync(request, HttpCompletionOption.ResponseContentRead, token)
            .ConfigureAwait(false);

        var fetchedAt = DateTimeOffset.UtcNow;
        var nextETag = response.Headers.ETag?.ToString() ?? (sameUrl ? current?.ETag : null);
        var nextLastModified = response.Content.Headers.LastModified ?? (sameUrl ? current?.LastModified : null);

        if (response.StatusCode == HttpStatusCode.NotModified && current is not null && currentImagePath is not null)
        {
            var renewed = current with
            {
                LodestoneId = avatar.Id,
                FetchedAt = fetchedAt,
                AvatarUrl = avatar.Url.AbsoluteUri,
                ETag = nextETag,
                LastModified = nextLastModified,
            };
            await WriteMetadataAsync(metadataPath, renewed, token).ConfigureAwait(false);
            return new CacheResult(currentImagePath, avatar.Id, avatar.Url.AbsoluteUri, fetchedAt + CacheAge);
        }

        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        var hash8 = Convert.ToHexString(SHA256.HashData(bytes))[..8];
        var nextFileName = $"{prefix}-{hash8}.jpg";
        var nextImagePath = Path.Combine(directory, nextFileName);

        Directory.CreateDirectory(directory);
        if (!File.Exists(nextImagePath))
        {
            var tempPath = nextImagePath + ".tmp";
            await File.WriteAllBytesAsync(tempPath, bytes, token).ConfigureAwait(false);
            File.Move(tempPath, nextImagePath, overwrite: true);
        }

        var metadata = new CacheEntry(
            avatar.Id,
            fetchedAt,
            nextFileName,
            avatar.Url.AbsoluteUri,
            nextETag,
            nextLastModified
        );
        await WriteMetadataAsync(metadataPath, metadata, token).ConfigureAwait(false);

        var retired =
            currentImagePath is not null && !StringComparer.OrdinalIgnoreCase.Equals(currentImagePath, nextImagePath)
                ? currentImagePath
                : null;
        lookup.Publish(nextImagePath, avatar.Id, retired, avatar.Url.AbsoluteUri);

        return new CacheResult(nextImagePath, avatar.Id, avatar.Url.AbsoluteUri, fetchedAt + CacheAge);
    }

    private async Task WriteMetadataAsync(string metadataPath, CacheEntry entry, CancellationToken token)
    {
        Directory.CreateDirectory(directory);
        var tempPath = metadataPath + ".tmp";
        await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(entry), token).ConfigureAwait(false);
        File.Move(tempPath, metadataPath, overwrite: true);
    }

    private async Task<CacheEntry?> ReadCacheAsync(string metadataPath, CancellationToken stopping)
    {
        try
        {
            if (!File.Exists(metadataPath))
                return null;

            var json = await File.ReadAllTextAsync(metadataPath, stopping).ConfigureAwait(false);
            var entry = JsonSerializer.Deserialize<CacheEntry>(json);
            if (entry is not { LodestoneId.Length: > 0, Image.Length: > 0 })
                return null;

            if (!StringComparer.Ordinal.Equals(Path.GetFileName(entry.Image), entry.Image))
                return null;

            return File.Exists(Path.Combine(directory, entry.Image)) ? entry : null;
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            log.Debug("Lodestone avatar cache could not be read ({FailureType}).", exception.GetType().Name);
            return null;
        }
    }

    private static async Task<AvatarMatch?> ResolveAvatarAsync(
        LodestoneClient api,
        PlayerIdentity player,
        string? cachedLodestoneId,
        CancellationToken token
    )
    {
        if (!string.IsNullOrEmpty(cachedLodestoneId))
        {
            var profile = await api.GetCharacter(cachedLodestoneId).WaitAsync(token).ConfigureAwait(false);
            if (profile is not null && ValidateAvatarUrl(profile.Avatar ?? profile.Portrait) is { } directUrl)
                return new AvatarMatch(cachedLodestoneId, directUrl);
        }

        return await FindAvatarAsync(api, player, token).ConfigureAwait(false);
    }

    private static async Task<AvatarMatch?> FindAvatarAsync(
        LodestoneClient api,
        PlayerIdentity player,
        CancellationToken token
    )
    {
        var trimmedName = player.Name.Trim();
        var trimmedWorld = player.World.Trim();
        if (trimmedName.Length == 0 || trimmedWorld.Length == 0)
            return null;

        var query = new CharacterSearchQuery { CharacterName = trimmedName, World = trimmedWorld };
        var page = await api.SearchCharacter(query).WaitAsync(token).ConfigureAwait(false);
        string? matchedId = null;
        Uri? matchedAvatar = null;
        var checkedIds = new HashSet<string>(StringComparer.Ordinal);

        while (page is not null)
        {
            foreach (var entry in page.Results)
            {
                if (
                    !StringComparer.OrdinalIgnoreCase.Equals(trimmedName, entry.Name.Trim())
                    || entry.Id is not { } id
                    || !checkedIds.Add(id)
                )
                    continue;

                var profile = await api.GetCharacter(id).WaitAsync(token).ConfigureAwait(false);
                if (profile is null || !Matches(player, profile.Name, profile.Server))
                    continue;

                if (matchedId is not null)
                    return null;

                matchedId = id;
                matchedAvatar = ValidateAvatarUrl(profile.Avatar ?? profile.Portrait);
            }

            if (page.CurrentPage >= page.NumPages)
                return matchedId is not null && matchedAvatar is not null
                    ? new AvatarMatch(matchedId, matchedAvatar)
                    : null;

            page = await page.GetNextPage().WaitAsync(token).ConfigureAwait(false);
        }

        return null;
    }

    private static Uri? ValidateAvatarUrl(Uri? candidate) =>
        candidate is { IsAbsoluteUri: true, Scheme: "https" } url
        && url.Host.EndsWith(".finalfantasyxiv.com", StringComparison.OrdinalIgnoreCase)
            ? url
            : null;

    private static string? ValidateAvatarUrlString(string? candidate) =>
        !string.IsNullOrWhiteSpace(candidate)
        && Uri.TryCreate(candidate.Trim(), UriKind.Absolute, out var uri)
        && ValidateAvatarUrl(uri) is { } valid
            ? valid.AbsoluteUri
            : null;

    private CacheEntry? TryReadCacheSync(AvatarKey key)
    {
        try
        {
            var metadataPath = Path.Combine(directory, $"{key.ToFilePrefix()}.json");
            if (!File.Exists(metadataPath))
                return null;

            var json = File.ReadAllText(metadataPath);
            var entry = JsonSerializer.Deserialize<CacheEntry>(json);
            if (entry is not { LodestoneId.Length: > 0, Image.Length: > 0 })
                return null;

            return StringComparer.Ordinal.Equals(Path.GetFileName(entry.Image), entry.Image) ? entry : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static void TryDeleteOldImage(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static async Task DisposeClientAsync(Task<LodestoneClient> initialization)
    {
        try
        {
            (await initialization.ConfigureAwait(false)).Dispose();
        }
        catch (Exception)
        {
            // Failed initialization never produced a client to dispose.
        }
    }

    private readonly record struct AvatarKey(ulong ContentId, uint WorldId, string World, string Name)
    {
        public static AvatarKey FromPlayer(PlayerIdentity player) =>
            player.ContentId != 0
                ? new AvatarKey(player.ContentId, 0, string.Empty, string.Empty)
                : new AvatarKey(0, player.WorldId, player.WorldId == 0 ? player.World : string.Empty, player.Name);

        public string ToFilePrefix()
        {
            if (ContentId != 0)
                return $"{ContentId:X16}";

            var normalizedName = Name.Trim().ToLowerInvariant();
            var normalizedWorld = WorldId == 0 ? World.Trim().ToLowerInvariant() : string.Empty;
            var keyMaterial =
                WorldId == 0 && normalizedWorld.Length > 0 ? $"{normalizedWorld}\0{normalizedName}" : normalizedName;
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial)))[..16];
            return $"w{WorldId}-{hash}";
        }
    }

    private sealed class AvatarKeyComparer : IEqualityComparer<AvatarKey>
    {
        public static readonly AvatarKeyComparer Instance = new();

        public bool Equals(AvatarKey x, AvatarKey y)
        {
            if (x.ContentId != y.ContentId)
                return false;
            if (x.ContentId != 0)
                return true;

            return x.WorldId == y.WorldId
                && x.World.AsSpan().Trim().Equals(y.World.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase)
                && x.Name.AsSpan().Trim().Equals(y.Name.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode(AvatarKey obj)
        {
            if (obj.ContentId != 0)
                return obj.ContentId.GetHashCode();

            return HashCode.Combine(
                0UL,
                obj.WorldId,
                string.GetHashCode(obj.World.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase),
                string.GetHashCode(obj.Name.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase)
            );
        }
    }

    private sealed record CacheEntry(
        string LodestoneId,
        DateTimeOffset FetchedAt,
        string Image,
        string? AvatarUrl,
        string? ETag,
        DateTimeOffset? LastModified
    );

    private sealed record AvatarMatch(string Id, Uri Url);

    private readonly record struct CacheResult(
        string? Path,
        string? LodestoneId,
        string? AvatarUrl,
        DateTimeOffset RefreshAfter
    );

    private sealed class Lookup
    {
        private volatile string? path;
        private volatile string? lodestoneId;
        private volatile string? avatarUrl;
        private string? retiredPath;
        private string? texturePath;
        private ISharedImmediateTexture? texture;

        public Task<CacheResult>? Work { get; set; }

        public string? LodestoneId => lodestoneId;

        public string? AvatarUrl => avatarUrl;

        public bool DiskMetadataChecked { get; set; }

        public DateTimeOffset RefreshAfter { get; set; }

        public IDalamudTextureWrap? GetTextureWrap(ITextureProvider textures)
        {
            var currentPath = path;
            if (currentPath is null)
            {
                texturePath = null;
                texture = null;
                FlushRetiredFile();
                return null;
            }

            if (!ReferenceEquals(currentPath, texturePath) && !StringComparer.Ordinal.Equals(currentPath, texturePath))
            {
                texture = textures.GetFromFileAbsolute(currentPath);
                texturePath = currentPath;
                FlushRetiredFile();
            }

            return texture?.GetWrapOrDefault();
        }

        public void Publish(string? imagePath, string? id, string? retired = null, string? url = null)
        {
            if (!string.IsNullOrEmpty(imagePath))
                path = imagePath;
            if (!string.IsNullOrEmpty(id))
                lodestoneId = id;
            if (ValidateAvatarUrlString(url) is { } validUrl)
                avatarUrl = validUrl;
            if (!string.IsNullOrEmpty(retired))
            {
                var previous = Interlocked.Exchange(ref retiredPath, retired);
                if (previous is not null && !StringComparer.OrdinalIgnoreCase.Equals(previous, retired))
                    TryDeleteOldImage(previous);
            }
        }

        public void FlushRetiredFile()
        {
            if (Interlocked.Exchange(ref retiredPath, null) is { } old)
                TryDeleteOldImage(old);
        }
    }
}
