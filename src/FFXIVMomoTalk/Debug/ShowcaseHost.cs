#if DEBUG
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Integrations;
using FFXIVMomoTalk.Windows;

namespace FFXIVMomoTalk.Debug;

internal sealed class ShowcaseHost : IAsyncDisposable
{
    public static string DefaultSandboxBaseDirectory => Path.Combine(Path.GetTempPath(), "FFXIVMomoTalk-Showcase");

    private ShowcaseHost(
        string language,
        string sandboxRoot,
        MessageStore messages,
        NotesStore notes,
        StaticStore statics,
        CacheStore cache,
        FriendProfileStore friendProfiles,
        GroupProfileStore groupProfiles,
        ShowcaseSocialDirectory directory,
        ShowcaseChatSender sender,
        ShowcaseAiReplyService aiReply,
        IAvatarProvider avatars
    )
    {
        Language = language;
        SandboxRoot = sandboxRoot;
        Messages = messages;
        Notes = notes;
        Statics = statics;
        Cache = cache;
        FriendProfiles = friendProfiles;
        GroupProfiles = groupProfiles;
        Directory = directory;
        Sender = sender;
        AiReply = aiReply;
        Avatars = avatars;
    }

    public string Language { get; }

    public string SandboxRoot { get; }

    public MomoTalkWindow? Window { get; private set; }

    public MessageStore Messages { get; }

    public NotesStore Notes { get; }

    public StaticStore Statics { get; }

    public CacheStore Cache { get; }

    public FriendProfileStore FriendProfiles { get; }

    public GroupProfileStore GroupProfiles { get; }

    public ShowcaseSocialDirectory Directory { get; }

    public ShowcaseChatSender Sender { get; }

    public ShowcaseAiReplyService AiReply { get; }

    public IAvatarProvider Avatars { get; }

    public IChatWriteStatus WriteStatus { get; } = new ShowcaseWriteStatus();

    private int disposed;

    public static async Task<ShowcaseHost> CreateAndSeedAsync(
        string? languageCode,
        IAvatarProvider avatars,
        string? sandboxBaseDirectory = null
    )
    {
        var normalizedLanguage = ShowcaseDataset.NormalizeLanguage(languageCode);
        var baseDir = sandboxBaseDirectory ?? DefaultSandboxBaseDirectory;
        var sandboxRoot = Path.Combine(baseDir, Guid.NewGuid().ToString("N"));
        var charactersRoot = Path.Combine(sandboxRoot, "characters");
        System.IO.Directory.CreateDirectory(charactersRoot);

        var messages = new MessageStore(charactersRoot);
        var notes = new NotesStore(charactersRoot);
        var statics = new StaticStore(charactersRoot);
        var cache = new CacheStore(charactersRoot);
        var friendProfiles = new FriendProfileStore(charactersRoot);
        var groupProfiles = new GroupProfileStore(charactersRoot);

        try
        {
            var data = ShowcaseDataset.Build(normalizedLanguage, DateTime.Now);
            var owner = data.Session.ContentId;

            await cache.SyncFriendsAsync(owner, data.CachedFriends).ConfigureAwait(false);
            await cache
                .SyncCachedChannelsAsync(owner, ConversationKind.FreeCompany, [data.FreeCompany])
                .ConfigureAwait(false);
            await cache
                .SyncCachedChannelsAsync(owner, ConversationKind.Linkshell, data.Linkshells)
                .ConfigureAwait(false);
            await cache
                .SyncCachedChannelsAsync(owner, ConversationKind.CrossWorldLinkshell, data.CrossWorldLinkshells)
                .ConfigureAwait(false);

            foreach (var pin in data.Pinned)
                await cache.PinItemAsync(owner, pin).ConfigureAwait(false);

            foreach (var hiddenKey in data.Hidden)
                await cache.HideConversationAsync(owner, hiddenKey).ConfigureAwait(false);

            foreach (var staticGroup in data.Statics)
                await statics.CreateStaticAsync(owner, staticGroup).ConfigureAwait(false);

            foreach (var (key, note) in data.Notes)
                await notes.SaveNoteAsync(owner, key, note).ConfigureAwait(false);

            foreach (var (friendId, tags) in data.FriendTags)
            {
                foreach (var tag in tags)
                    await friendProfiles.AddTagAsync(owner, friendId, tag).ConfigureAwait(false);
            }

            foreach (var (friendId, rgb) in data.FriendColors)
                await friendProfiles.SaveColorAsync(owner, friendId, rgb).ConfigureAwait(false);

            foreach (var (groupKey, style) in data.GroupStyles)
            {
                if (style.NameColorRgb is { } nameRgb)
                    await groupProfiles.SaveNameColorAsync(owner, groupKey, nameRgb).ConfigureAwait(false);
                if (style.AvatarColorRgb is { } avatarRgb)
                    await groupProfiles.SaveAvatarColorAsync(owner, groupKey, avatarRgb).ConfigureAwait(false);
                if (style.AvatarIcon is { } icon)
                    await groupProfiles.SaveAvatarIconAsync(owner, groupKey, icon).ConfigureAwait(false);
                if (style.AvatarIconColorRgb is { } iconRgb)
                    await groupProfiles.SaveAvatarIconColorAsync(owner, groupKey, iconRgb).ConfigureAwait(false);
            }

            foreach (var seed in data.Messages)
                await messages.RecordAsync(seed.Captured, updateDisplayName: true).ConfigureAwait(false);

            var directory = new ShowcaseSocialDirectory(data.Snapshot, statics, messages);
            var sender = new ShowcaseChatSender(directory, messages, cache);
            var aiReply = new ShowcaseAiReplyService(data);

            return new ShowcaseHost(
                normalizedLanguage,
                sandboxRoot,
                messages,
                notes,
                statics,
                cache,
                friendProfiles,
                groupProfiles,
                directory,
                sender,
                aiReply,
                avatars
            );
        }
        catch
        {
            await DisposeStoresAsync(messages, notes, statics, cache, friendProfiles, groupProfiles)
                .ConfigureAwait(false);
            TryDeleteDirectory(sandboxRoot);
            throw;
        }
    }

    public MomoTalkWindow CreateWindow(
        Configuration config,
        Action saveConfig,
        Action onUiLanguageChanged,
        ITextureProvider textures,
        IPluginLog log,
        DebugPromoController controller
    )
    {
        AiReply.HasDeepLApiKey = () => config.HasDeepLApiKey;
        var configActions = new ConfigHostActions(
            SaveImmediate: saveConfig,
            SaveDebounced: saveConfig,
            FlushPending: static () => { },
            OnUiLanguageChanged: onUiLanguageChanged
        );
        Window = new MomoTalkWindow(
            Directory,
            Messages,
            Notes,
            Statics,
            Cache,
            FriendProfiles,
            GroupProfiles,
            WriteStatus,
            Sender,
            Avatars,
            AiReply,
            AiReply,
            new NullPluginIntegrationService(config),
            config,
            configActions,
            textures,
            log,
            discordSyncStore: null,
            discordSync: NullDiscordSyncService.Instance
        );
        Window.AttachDebugPromoController(controller);
        Window.PreloadAssets();
        return Window;
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        AiReply.Dispose();
        await DisposeStoresAsync(Messages, Notes, Statics, Cache, FriendProfiles, GroupProfiles).ConfigureAwait(false);
        await DeleteDirectoryWithRetryAsync(SandboxRoot).ConfigureAwait(false);
    }

    private static Task DisposeStoresAsync(
        MessageStore messages,
        NotesStore notes,
        StaticStore statics,
        CacheStore cache,
        FriendProfileStore friendProfiles,
        GroupProfileStore groupProfiles
    ) =>
        Task.WhenAll(
            messages.DisposeAsync().AsTask(),
            notes.DisposeAsync().AsTask(),
            statics.DisposeAsync().AsTask(),
            cache.DisposeAsync().AsTask(),
            friendProfiles.DisposeAsync().AsTask(),
            groupProfiles.DisposeAsync().AsTask()
        );

    private static async Task DeleteDirectoryWithRetryAsync(string path)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (TryDeleteDirectory(path))
                return;

            await Task.Delay(40).ConfigureAwait(false);
        }
    }

    internal static bool TryDeleteDirectory(string path)
    {
        try
        {
            if (!System.IO.Directory.Exists(path))
                return true;

            System.IO.Directory.Delete(path, recursive: true);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed class ShowcaseWriteStatus : IChatWriteStatus
    {
        public ulong FailedWriteOwner => 0;

        public void ClearFailedWrite(ulong contentId) => _ = contentId;
    }
}
#endif
