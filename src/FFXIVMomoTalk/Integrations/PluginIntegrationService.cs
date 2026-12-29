using System.Diagnostics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc.Exceptions;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Integrations;

internal enum WorldTravelKind
{
    None,
    SameDataCenter,
    CrossDataCenter,
}

internal enum WorldTravelResult
{
    Unavailable,
    ConfirmationRequired,
    Requested,
}

internal enum FriendHousingTarget
{
    PrivateHouse,
    Apartment,
    FreeCompanyHouse,
}

internal readonly record struct NameWorldHistoryEntry(string Name, uint WorldId, string WorldName)
{
    public string DisplayText => string.IsNullOrEmpty(WorldName) ? Name : $"{Name} @ {WorldName}";
}

internal interface IPluginIntegrationService
{
    bool IsFFLogsViewerLoaded { get; }
    bool IsLifestreamLoaded { get; }
    bool IsPlayerTrackLoaded { get; }

    void RefreshPluginAvailability(bool force = false);
    void SyncSession(PlayerSession? session);
    void ClearPlayerTrackCache();
    void ClearPlayerTrackNotes();
    void ClearPlayerTrackNameHistory();
    void ReloadPlayerTrackNotesCache();
    void UpdatePlayerTrackNotes(SocialSnapshot snapshot);
    void RequestPlayerTrackNoteRefresh(PlayerIdentity friend);

    bool TryResolvePublicWorld(PlayerIdentity player, out uint worldId, out string worldName);

    bool CanFetchFFLogsCharacter(PlayerIdentity player);
    bool TryFetchFFLogsCharacter(PlayerIdentity player);
    bool TryOpenFFLogsParty(ConversationDescriptor conversation, string rosterKey);

    string? BuildTomestoneUrl(PlayerIdentity player);
    bool TryOpenTomestone(PlayerIdentity player);

    bool IsLifestreamBusy();
    WorldTravelKind GetWorldTravelKind(PlayerIdentity target);
    WorldTravelResult RequestWorldTravel(PlayerIdentity target, bool crossDcConfirmed);
    bool IsSameHomeWorldFriend(PlayerSession? session, PlayerIdentity target, bool isFriend);
    bool TryTravelToFriendHouse(PlayerIdentity target, FriendHousingTarget housingTarget);
    bool HasFreeCompanyHouse();
    bool TryTeleportToFreeCompanyHouse();

    string? GetCachedPlayerTrackNote(ulong contentId);
    long PlayerTrackNotesRevision { get; }
    IReadOnlyList<NameWorldHistoryEntry> GetPlayerTrackNameHistory(PlayerIdentity friend);
}

internal sealed class NullPluginIntegrationService(Configuration config) : IPluginIntegrationService
{
    public bool IsFFLogsViewerLoaded => false;
    public bool IsLifestreamLoaded => false;
    public bool IsPlayerTrackLoaded => false;

    public void RefreshPluginAvailability(bool force = false) => _ = force;

    public void SyncSession(PlayerSession? session) => _ = session;

    public void ClearPlayerTrackCache() { }

    public void ClearPlayerTrackNotes() { }

    public void ClearPlayerTrackNameHistory() { }

    public void ReloadPlayerTrackNotesCache() { }

    public void UpdatePlayerTrackNotes(SocialSnapshot snapshot) => _ = snapshot;

    public void RequestPlayerTrackNoteRefresh(PlayerIdentity friend) => _ = friend;

    public bool TryResolvePublicWorld(PlayerIdentity player, out uint worldId, out string worldName)
    {
        worldId = player.WorldId;
        worldName = player.World?.Trim() ?? string.Empty;
        return worldId != 0 || worldName.Length > 0;
    }

    public bool CanFetchFFLogsCharacter(PlayerIdentity player) => false;

    public bool TryFetchFFLogsCharacter(PlayerIdentity player) => false;

    public bool TryOpenFFLogsParty(ConversationDescriptor conversation, string rosterKey) => false;

    public string? BuildTomestoneUrl(PlayerIdentity player) =>
        PluginIntegrationService.BuildTomestoneUrl(player.Name, player.World);

    public bool TryOpenTomestone(PlayerIdentity player)
    {
        if (!config.Integrations.UseTomestone)
            return false;

        if (BuildTomestoneUrl(player) is not { } url)
            return false;

        try
        {
            Util.OpenLink(url);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool IsLifestreamBusy() => false;

    public WorldTravelKind GetWorldTravelKind(PlayerIdentity target) => WorldTravelKind.None;

    public WorldTravelResult RequestWorldTravel(PlayerIdentity target, bool crossDcConfirmed) =>
        WorldTravelResult.Unavailable;

    public bool IsSameHomeWorldFriend(PlayerSession? session, PlayerIdentity target, bool isFriend) => false;

    public bool TryTravelToFriendHouse(PlayerIdentity target, FriendHousingTarget housingTarget) => false;

    public bool HasFreeCompanyHouse() => false;

    public bool TryTeleportToFreeCompanyHouse() => false;

    public string? GetCachedPlayerTrackNote(ulong contentId) => null;

    public long PlayerTrackNotesRevision => 0;

    public IReadOnlyList<NameWorldHistoryEntry> GetPlayerTrackNameHistory(PlayerIdentity friend) => [];
}

internal sealed class PluginIntegrationService : IPluginIntegrationService
{
    private const string FFLogsInternalName = "FFLogsViewer";
    private const string LifestreamInternalName = "Lifestream";
    private const string PlayerTrackInternalName = "PlayerTrack";

    private static readonly TimeSpan AvailabilityRefreshInterval = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan NameHistoryRefreshInterval = TimeSpan.FromSeconds(60);

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly IPlayerState playerState;
    private readonly SocialDirectory directory;
    private readonly Configuration config;
    private readonly IPluginLog log;
    private readonly PlayerTrackNoteSync noteSync;
    private static readonly TimeSpan NameHistoryErrorBackoff = TimeSpan.FromSeconds(5);
    private Dictionary<(string Name, uint WorldId), IReadOnlyList<NameWorldHistoryEntry>>? nameHistoryIndex;
    private long nameHistoryLoadedAt;
    private long nameHistoryRetryAfter;
    private ulong activeSessionContentId;

    private long lastAvailabilityCheck;
    private bool ffLogsLoaded;
    private bool lifestreamLoaded;
    private bool playerTrackLoaded;

    public PluginIntegrationService(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IPlayerState playerState,
        SocialDirectory directory,
        CacheStore cache,
        Configuration config,
        IPluginLog log
    )
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.playerState = playerState;
        this.directory = directory;
        this.config = config;
        this.log = log;
        noteSync = new PlayerTrackNoteSync(
            (name, worldId) =>
                pluginInterface
                    .GetIpcSubscriber<string, uint, string>("PlayerTrack.GetPlayerNotes")
                    .InvokeFunc(name, worldId),
            friend => TryResolvePublicWorld(friend, out var worldId, out _) ? worldId : 0,
            cache.ReadPlayerTrackNotesAsync,
            cache.SavePlayerTrackNotesAsync,
            cache.IsIncompatibleFor,
            message => log.Debug("{Message}", message),
            message => log.Warning("{Message}", message),
            (ex, message) => log.Error(ex, "{Message}", message)
        );
    }

    public bool IsFFLogsViewerLoaded => ffLogsLoaded;
    public bool IsLifestreamLoaded => lifestreamLoaded;
    public bool IsPlayerTrackLoaded => playerTrackLoaded;

    public void RefreshPluginAvailability(bool force = false)
    {
        if (
            !force
            && lastAvailabilityCheck != 0
            && Stopwatch.GetElapsedTime(lastAvailabilityCheck) < AvailabilityRefreshInterval
        )
        {
            return;
        }

        var nextFFLogs = false;
        var nextLifestream = false;
        var nextPlayerTrack = false;
        try
        {
            foreach (var plugin in pluginInterface.InstalledPlugins)
            {
                if (!plugin.IsLoaded)
                    continue;

                if (StringComparer.OrdinalIgnoreCase.Equals(plugin.InternalName, FFLogsInternalName))
                    nextFFLogs = true;
                else if (StringComparer.OrdinalIgnoreCase.Equals(plugin.InternalName, LifestreamInternalName))
                    nextLifestream = true;
                else if (StringComparer.OrdinalIgnoreCase.Equals(plugin.InternalName, PlayerTrackInternalName))
                    nextPlayerTrack = true;
            }
        }
        catch (Exception ex)
        {
            log.Debug("Failed to inspect installed plugins ({ErrorType}).", ex.GetType().Name);
            return;
        }

        lastAvailabilityCheck = Stopwatch.GetTimestamp();

        var wasPlayerTrackLoaded = playerTrackLoaded;
        ffLogsLoaded = nextFFLogs;
        lifestreamLoaded = nextLifestream;
        playerTrackLoaded = nextPlayerTrack;

        if ((wasPlayerTrackLoaded && !nextPlayerTrack) || !config.Integrations.EnablePlayerTrack)
        {
            ClearPlayerTrackCache();
        }
        else
        {
            if (!config.Integrations.PlayerTrackFallbackNotes)
                ClearPlayerTrackNotes();
            if (!config.Integrations.PlayerTrackNameHistory)
                ClearPlayerTrackNameHistory();
        }
    }

    public void SyncSession(PlayerSession? session)
    {
        var nextContentId = session?.ContentId ?? 0;
        if (nextContentId == activeSessionContentId)
            return;

        activeSessionContentId = nextContentId;
        ClearPlayerTrackCache();
    }

    public void ClearPlayerTrackCache()
    {
        ClearPlayerTrackNotes();
        ClearPlayerTrackNameHistory();
    }

    public void ClearPlayerTrackNotes() => noteSync.Deactivate();

    public void ClearPlayerTrackNameHistory()
    {
        nameHistoryIndex = null;
        nameHistoryLoadedAt = 0;
        nameHistoryRetryAfter = 0;
    }

    public void ReloadPlayerTrackNotesCache() => noteSync.ReloadCache();

    public void UpdatePlayerTrackNotes(SocialSnapshot snapshot)
    {
        SyncSession(snapshot.Session);
        noteSync.Update(
            snapshot.Session,
            snapshot.Friends,
            config.Integrations.UsePlayerTrackFallbackNotes && playerTrackLoaded
        );
    }

    public void RequestPlayerTrackNoteRefresh(PlayerIdentity friend)
    {
        if (!config.Integrations.UsePlayerTrackFallbackNotes || !playerTrackLoaded)
            return;

        noteSync.RequestRefresh(friend);
    }

    public bool TryResolvePublicWorld(PlayerIdentity player, out uint worldId, out string worldName)
    {
        return directory.TryResolvePublicWorld(player, out worldId, out worldName);
    }

    public bool CanFetchFFLogsCharacter(PlayerIdentity player) =>
        config.Integrations.UseFFLogsViewer
        && ffLogsLoaded
        && !string.IsNullOrWhiteSpace(player.Name)
        && TryResolvePublicWorld(player, out var worldId, out _)
        && worldId is > 0 and <= ushort.MaxValue;

    private bool CheckRequest(string operation, bool accepted)
    {
        if (!accepted)
            log.Warning("{Operation} returned false.", operation);
        return accepted;
    }

    public bool TryFetchFFLogsCharacter(PlayerIdentity player)
    {
        RefreshPluginAvailability(force: true);
        if (!CanFetchFFLogsCharacter(player))
            return false;

        if (!TryResolvePublicWorld(player, out var worldId, out _) || worldId is 0 or > ushort.MaxValue)
            return false;

        try
        {
            return CheckRequest(
                "FFLogsViewer.FetchCharacter",
                pluginInterface
                    .GetIpcSubscriber<string, ushort, bool>("FFLogsViewer.FetchCharacter")
                    .InvokeFunc(player.Name.Trim(), (ushort)worldId)
            );
        }
        catch (IpcNotReadyError)
        {
            log.Debug("FFLogsViewer.FetchCharacter IPC is not ready.");
            return false;
        }
        catch (Exception ex)
        {
            log.Warning("FFLogsViewer.FetchCharacter failed ({ErrorType}).", ex.GetType().Name);
            return false;
        }
    }

    public bool TryOpenFFLogsParty(ConversationDescriptor conversation, string rosterKey)
    {
        RefreshPluginAvailability(force: true);
        var snapshot = directory.Current;
        if (
            !config.Integrations.UseFFLogsViewer
            || !ffLogsLoaded
            || snapshot.Party?.RosterKey != rosterKey
            || !IsActivePartyConversation(snapshot, conversation)
        )
            return false;

        try
        {
            return CheckRequest("/fflogs party", commandManager.ProcessCommand("/fflogs party"));
        }
        catch (Exception ex)
        {
            log.Warning("Failed to invoke /fflogs party ({ErrorType}).", ex.GetType().Name);
            return false;
        }
    }

    internal static bool IsActivePartyConversation(SocialSnapshot snapshot, ConversationDescriptor conversation) =>
        conversation.Key.Kind switch
        {
            ConversationKind.TempParty => snapshot.TempParty is { EndedAt: 0 } party
                && party.Key == conversation.Key
                && conversation.EndedAt == 0
                && snapshot.Party is { HasConfirmedRoster: true }
                && !snapshot.PartyUnresolved
                && snapshot.Statics is not null
                && snapshot.FindMatchedStatic() is null,
            ConversationKind.Static => snapshot.FindMatchedStatic()?.Key == conversation.Key,
            _ => false,
        };

    public string? BuildTomestoneUrl(PlayerIdentity player) =>
        !string.IsNullOrWhiteSpace(player.Name) && TryResolvePublicWorld(player, out _, out var worldName)
            ? BuildTomestoneUrl(player.Name, worldName)
            : null;

    internal static string? BuildTomestoneUrl(string? name, string? world)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        var trimmedWorld = world?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0 || trimmedWorld.Length == 0)
            return null;

        return $"https://tomestone.gg/character-name/{Uri.EscapeDataString(trimmedWorld)}/{Uri.EscapeDataString(trimmedName)}";
    }

    public bool TryOpenTomestone(PlayerIdentity player)
    {
        if (!config.Integrations.UseTomestone)
            return false;

        if (BuildTomestoneUrl(player) is not { } url)
            return false;

        try
        {
            Util.OpenLink(url);
            return true;
        }
        catch (Exception ex)
        {
            log.Warning("Failed to open Tomestone link ({ErrorType}).", ex.GetType().Name);
            return false;
        }
    }

    public bool IsLifestreamBusy()
    {
        if (!config.Integrations.EnableLifestream || !lifestreamLoaded)
            return false;

        try
        {
            return pluginInterface.GetIpcSubscriber<bool>("Lifestream.IsBusy").InvokeFunc();
        }
        catch (IpcNotReadyError)
        {
            log.Debug("Lifestream.IsBusy IPC is not ready.");
            return true;
        }
        catch (Exception ex)
        {
            log.Warning("Lifestream.IsBusy failed ({ErrorType}).", ex.GetType().Name);
            return true;
        }
    }

    public WorldTravelKind GetWorldTravelKind(PlayerIdentity target) => ResolveWorldTravel(target, out _);

    private WorldTravelKind ResolveWorldTravel(PlayerIdentity target, out uint targetWorldId)
    {
        targetWorldId = 0;
        if (!config.Integrations.UseLifestreamWorldTravel || !lifestreamLoaded)
            return WorldTravelKind.None;

        if (!TryResolvePublicWorld(target, out targetWorldId, out var targetWorldName))
            return WorldTravelKind.None;

        if (
            !playerState.IsLoaded
            || playerState.CurrentWorld.RowId == 0
            || playerState.CurrentWorld.RowId == targetWorldId
        )
            return WorldTravelKind.None;

        try
        {
            if (pluginInterface.GetIpcSubscriber<string, bool>("Lifestream.CanVisitSameDC").InvokeFunc(targetWorldName))
                return WorldTravelKind.SameDataCenter;

            if (
                pluginInterface.GetIpcSubscriber<string, bool>("Lifestream.CanVisitCrossDC").InvokeFunc(targetWorldName)
            )
                return WorldTravelKind.CrossDataCenter;
        }
        catch (IpcNotReadyError)
        {
            log.Debug("Lifestream world reachability IPC is not ready.");
        }
        catch (Exception ex)
        {
            log.Warning("Lifestream world reachability check failed ({ErrorType}).", ex.GetType().Name);
        }

        return WorldTravelKind.None;
    }

    public WorldTravelResult RequestWorldTravel(PlayerIdentity target, bool crossDcConfirmed)
    {
        RefreshPluginAvailability(force: true);
        var kind = ResolveWorldTravel(target, out var worldId);
        if (kind == WorldTravelKind.None || IsLifestreamBusy())
            return WorldTravelResult.Unavailable;
        if (kind == WorldTravelKind.CrossDataCenter && !crossDcConfirmed)
            return WorldTravelResult.ConfirmationRequired;

        try
        {
            var accepted = pluginInterface
                .GetIpcSubscriber<uint, bool>("Lifestream.ChangeWorldById")
                .InvokeFunc(worldId);
            return CheckRequest("Lifestream.ChangeWorldById", accepted)
                ? WorldTravelResult.Requested
                : WorldTravelResult.Unavailable;
        }
        catch (IpcNotReadyError)
        {
            log.Debug("Lifestream.ChangeWorldById IPC is not ready.");
        }
        catch (Exception ex)
        {
            log.Warning("Lifestream.ChangeWorldById failed ({ErrorType}).", ex.GetType().Name);
        }
        return WorldTravelResult.Unavailable;
    }

    internal static bool IsSameHomeWorldFriend(
        uint localHomeWorldId,
        ulong localContentId,
        PlayerIdentity target,
        bool isFriend
    ) =>
        isFriend
        && localHomeWorldId != 0
        && target.WorldId != 0
        && target.WorldId == localHomeWorldId
        && target.ContentId != localContentId
        && !string.IsNullOrWhiteSpace(target.Name);

    public bool IsSameHomeWorldFriend(PlayerSession? session, PlayerIdentity target, bool isFriend)
    {
        if (!config.Integrations.UseLifestreamFriendHousing || !lifestreamLoaded || session is null)
            return false;

        var resolvedWorldId = TryResolvePublicWorld(target, out var worldId, out _) ? worldId : target.WorldId;
        var normalizedTarget = resolvedWorldId == target.WorldId ? target : target with { WorldId = resolvedWorldId };
        return IsSameHomeWorldFriend(session.Player.WorldId, session.ContentId, normalizedTarget, isFriend);
    }

    public bool TryTravelToFriendHouse(PlayerIdentity target, FriendHousingTarget housingTarget)
    {
        RefreshPluginAvailability(force: true);
        if (
            !config.Integrations.UseLifestreamFriendHousing
            || !lifestreamLoaded
            || IsLifestreamBusy()
            || string.IsNullOrWhiteSpace(target.Name)
        )
        {
            return false;
        }

        var prefix = housingTarget switch
        {
            FriendHousingTarget.PrivateHouse => "fh",
            FriendHousingTarget.Apartment => "fa",
            FriendHousingTarget.FreeCompanyHouse => "ff",
            _ => throw new ArgumentOutOfRangeException(nameof(housingTarget)),
        };

        try
        {
            pluginInterface
                .GetIpcSubscriber<string, object>("Lifestream.ExecuteCommand")
                .InvokeAction($"{prefix} {target.Name.Trim()}");
            return true;
        }
        catch (IpcNotReadyError)
        {
            log.Debug("Lifestream.ExecuteCommand IPC is not ready.");
            return false;
        }
        catch (Exception ex)
        {
            log.Warning("Lifestream.ExecuteCommand failed ({ErrorType}).", ex.GetType().Name);
            return false;
        }
    }

    public bool HasFreeCompanyHouse()
    {
        if (!config.Integrations.UseLifestreamFcHouse || !lifestreamLoaded)
            return false;

        try
        {
            return pluginInterface.GetIpcSubscriber<bool?>("Lifestream.HasFreeCompanyHouse").InvokeFunc() == true;
        }
        catch (IpcNotReadyError)
        {
            log.Debug("Lifestream.HasFreeCompanyHouse IPC is not ready.");
            return false;
        }
        catch (Exception ex)
        {
            log.Warning("Lifestream.HasFreeCompanyHouse failed ({ErrorType}).", ex.GetType().Name);
            return false;
        }
    }

    public bool TryTeleportToFreeCompanyHouse()
    {
        RefreshPluginAvailability(force: true);
        if (!HasFreeCompanyHouse() || IsLifestreamBusy())
            return false;

        try
        {
            return CheckRequest(
                "Lifestream.TeleportToFC",
                pluginInterface.GetIpcSubscriber<bool>("Lifestream.TeleportToFC").InvokeFunc()
            );
        }
        catch (IpcNotReadyError)
        {
            log.Debug("Lifestream.TeleportToFC IPC is not ready.");
            return false;
        }
        catch (Exception ex)
        {
            log.Warning("Lifestream.TeleportToFC failed ({ErrorType}).", ex.GetType().Name);
            return false;
        }
    }

    public string? GetCachedPlayerTrackNote(ulong contentId)
    {
        if (!config.Integrations.UsePlayerTrackFallbackNotes || !playerTrackLoaded || contentId == 0)
            return null;

        return noteSync.GetCachedNote(contentId);
    }

    public long PlayerTrackNotesRevision => noteSync.NotesRevision;

    public IReadOnlyList<NameWorldHistoryEntry> GetPlayerTrackNameHistory(PlayerIdentity friend)
    {
        if (
            !config.Integrations.UsePlayerTrackNameHistory
            || !playerTrackLoaded
            || string.IsNullOrWhiteSpace(friend.Name)
        )
        {
            return [];
        }

        var worldId = TryResolvePublicWorld(friend, out var resolvedWorldId, out _) ? resolvedWorldId : friend.WorldId;
        if (worldId == 0)
            return [];

        var now = Stopwatch.GetTimestamp();
        if (nameHistoryRetryAfter != 0 && now < nameHistoryRetryAfter)
        {
            return
                nameHistoryIndex is not null
                && nameHistoryIndex.TryGetValue((friend.Name.Trim().ToLowerInvariant(), worldId), out var cachedHistory)
                ? cachedHistory
                : [];
        }

        if (nameHistoryIndex is null || Stopwatch.GetElapsedTime(nameHistoryLoadedAt) >= NameHistoryRefreshInterval)
        {
            try
            {
                var raw = pluginInterface
                    .GetIpcSubscriber<((string, uint), (string, uint)[])[]>(
                        "PlayerTrack.GetAllPlayerNameWorldHistories"
                    )
                    .InvokeFunc();
                nameHistoryIndex = BuildNameHistoryIndex(raw, ResolvePublicWorldName);
                nameHistoryLoadedAt = now;
                nameHistoryRetryAfter = 0;
            }
            catch (IpcNotReadyError)
            {
                log.Debug("PlayerTrack.GetAllPlayerNameWorldHistories IPC is not ready.");
                nameHistoryRetryAfter = now + (long)(NameHistoryErrorBackoff.TotalSeconds * Stopwatch.Frequency);
            }
            catch (Exception ex)
            {
                log.Warning("PlayerTrack.GetAllPlayerNameWorldHistories failed ({ErrorType}).", ex.GetType().Name);
                nameHistoryRetryAfter = now + (long)(NameHistoryErrorBackoff.TotalSeconds * Stopwatch.Frequency);
            }
        }

        return
            nameHistoryIndex is not null
            && nameHistoryIndex.TryGetValue((friend.Name.Trim().ToLowerInvariant(), worldId), out var history)
            ? history
            : [];
    }

    internal static Dictionary<(string Name, uint WorldId), IReadOnlyList<NameWorldHistoryEntry>> BuildNameHistoryIndex(
        ((string Name, uint WorldId) Current, (string Name, uint WorldId)[] History)[]? rawHistories,
        Func<uint, string> resolveWorldName
    )
    {
        var result = new Dictionary<(string Name, uint WorldId), IReadOnlyList<NameWorldHistoryEntry>>();
        if (rawHistories is null or { Length: 0 })
            return result;

        foreach (var (current, history) in rawHistories)
        {
            if (string.IsNullOrWhiteSpace(current.Name) || history is null or { Length: 0 })
                continue;

            var currentName = current.Name.Trim();
            var currentWorldId = current.WorldId;
            var key = (currentName.ToLowerInvariant(), currentWorldId);

            List<NameWorldHistoryEntry>? entries = null;
            HashSet<(string Name, uint WorldId)>? seen = null;
            foreach (var past in history)
            {
                if (string.IsNullOrWhiteSpace(past.Name))
                    continue;

                var pastName = past.Name.Trim();
                var pastWorldId = past.WorldId;
                if (
                    StringComparer.OrdinalIgnoreCase.Equals(pastName, currentName)
                    && (pastWorldId == currentWorldId || pastWorldId == 0)
                )
                {
                    continue;
                }

                seen ??= [];
                if (!seen.Add((pastName.ToLowerInvariant(), pastWorldId)))
                    continue;

                (entries ??= []).Add(
                    new NameWorldHistoryEntry(
                        pastName,
                        pastWorldId,
                        pastWorldId == 0 ? string.Empty : resolveWorldName(pastWorldId)
                    )
                );
            }

            if (entries is { Count: > 0 })
                result[key] = entries;
        }

        return result;
    }

    private string ResolvePublicWorldName(uint worldId) =>
        directory.TryGetPublicWorldName(worldId, out var name) ? name : string.Empty;
}
