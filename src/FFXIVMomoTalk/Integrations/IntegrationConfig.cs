using System.Text.Json.Serialization;

namespace FFXIVMomoTalk.Integrations;

public sealed class IntegrationConfig
{
    public bool EnableNativeContextMenu { get; set; } = true;

    public bool NativeContextMenuFriendChat { get; set; } = true;

    public bool NativeContextMenuStaticGroup { get; set; } = true;

    public bool EnableLodestone { get; set; } = true;

    public bool EnableFFLogsViewer { get; set; }

    public bool EnableLifestream { get; set; }

    public bool LifestreamWorldTravel { get; set; } = true;

    public bool LifestreamFriendHousing { get; set; } = true;

    public bool LifestreamFcHouse { get; set; } = true;

    public bool EnablePlayerTrack { get; set; }

    public bool PlayerTrackFallbackNotes { get; set; } = true;

    public bool PlayerTrackNameHistory { get; set; } = true;

    public bool EnableTomestone { get; set; }

    public bool EnableDiscordWebhookSync { get; set; }

    [JsonIgnore]
    public bool UseNativeFriendChat => EnableNativeContextMenu && NativeContextMenuFriendChat;

    [JsonIgnore]
    public bool UseNativeStaticGroup => EnableNativeContextMenu && NativeContextMenuStaticGroup;

    [JsonIgnore]
    public bool UseLodestone => EnableLodestone;

    [JsonIgnore]
    public bool UseFFLogsViewer => EnableFFLogsViewer;

    [JsonIgnore]
    public bool UseLifestreamWorldTravel => EnableLifestream && LifestreamWorldTravel;

    [JsonIgnore]
    public bool UseLifestreamFriendHousing => EnableLifestream && LifestreamFriendHousing;

    [JsonIgnore]
    public bool UseLifestreamFcHouse => EnableLifestream && LifestreamFcHouse;

    [JsonIgnore]
    public bool UsePlayerTrackFallbackNotes => EnablePlayerTrack && PlayerTrackFallbackNotes;

    [JsonIgnore]
    public bool UsePlayerTrackNameHistory => EnablePlayerTrack && PlayerTrackNameHistory;

    [JsonIgnore]
    public bool UseTomestone => EnableTomestone;

    [JsonIgnore]
    public bool UseDiscordWebhookSync => EnableDiscordWebhookSync;

    public bool IsAtDefaults() =>
        EnableNativeContextMenu
        && NativeContextMenuFriendChat
        && NativeContextMenuStaticGroup
        && EnableLodestone
        && !EnableFFLogsViewer
        && !EnableLifestream
        && LifestreamWorldTravel
        && LifestreamFriendHousing
        && LifestreamFcHouse
        && !EnablePlayerTrack
        && PlayerTrackFallbackNotes
        && PlayerTrackNameHistory
        && !EnableTomestone
        && !EnableDiscordWebhookSync;

    public void ResetToDefaults()
    {
        EnableNativeContextMenu = true;
        NativeContextMenuFriendChat = true;
        NativeContextMenuStaticGroup = true;
        EnableLodestone = true;
        EnableFFLogsViewer = false;
        EnableLifestream = false;
        LifestreamWorldTravel = true;
        LifestreamFriendHousing = true;
        LifestreamFcHouse = true;
        EnablePlayerTrack = false;
        PlayerTrackFallbackNotes = true;
        PlayerTrackNameHistory = true;
        EnableTomestone = false;
        EnableDiscordWebhookSync = false;
    }
}
