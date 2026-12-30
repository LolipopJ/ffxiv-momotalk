using System.Diagnostics;
using Dalamud;
using Dalamud.Game.Command;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Integrations;
using FFXIVMomoTalk.Windows;
#if DEBUG
using FFXIVMomoTalk.Debug;
#endif

namespace FFXIVMomoTalk;

public sealed class Plugin : IAsyncDalamudPlugin
{
    private const string CommandName = "/momotalk";
    private const string ShortCommandName = "/momo";

    [PluginService]
    internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService]
    internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService]
    internal static IFramework Framework { get; private set; } = null!;

    [PluginService]
    internal static IClientState ClientState { get; private set; } = null!;

    [PluginService]
    internal static IPlayerState PlayerState { get; private set; } = null!;

    [PluginService]
    internal static ICondition Condition { get; private set; } = null!;

    [PluginService]
    internal static IDataManager Data { get; private set; } = null!;

    [PluginService]
    internal static IGameInteropProvider Interop { get; private set; } = null!;

    [PluginService]
    internal static IChatGui Chat { get; private set; } = null!;

    [PluginService]
    internal static IContextMenu ContextMenu { get; private set; } = null!;

    [PluginService]
    internal static ITextureProvider Textures { get; private set; } = null!;

#if DEBUG
    [PluginService]
    internal static ITextureReadbackProvider TextureReadback { get; private set; } = null!;
#endif

    [PluginService]
    internal static IPluginLog Log { get; private set; } = null!;

    [PluginService]
    internal static ISeStringEvaluator SeStringEvaluator { get; private set; } = null!;

    [PluginService]
    internal static IReliableFileStorage ReliableFileStorage { get; private set; } = null!;

    private readonly WindowSystem windows = new("FFXIVMomoTalk");
    private readonly CommandInfo commandInfo;
    private IFontHandle? uiFont;
    private string clientLanguage = "en";
    private readonly Configuration config;
    private readonly ConfigurationSaveQueue configSaver;
    private readonly ConfigHostActions configActions;
    private readonly MessageStore messages;
    private readonly NotesStore notes;
    private readonly StaticStore statics;
    private readonly CacheStore cache;
    private readonly FriendProfileStore friendProfiles;
    private readonly GroupProfileStore groupProfiles;
    private readonly DiscordSyncStore discordSyncStore;
    private readonly SocialDirectory directory;
    private readonly ChatCapture capture;
    private readonly ChatCompletionService completion;
    private readonly ChatSender sender;
    private readonly AvatarCache avatars;
    private readonly AiReplyService aiReply;
    private readonly ChatTranslationService chatTranslation;
    private readonly DiscordSyncService discordSync;
    private readonly PluginIntegrationService integrations;
    private readonly GameContextMenu gameContextMenu;
    private readonly MomoTalkWindow mainWindow;
    private readonly FloatingEntryWindow entryWindow;
#if DEBUG
    private readonly DebugPromoController debugPromo;
#endif
    private bool attached;
    private int disposed;

    public Plugin()
    {
        var root = PluginInterface.GetPluginConfigDirectory();
        var charactersRoot = Path.Combine(root, "characters");
        config = Configuration.Load(PluginInterface, ReliableFileStorage, Log, out var needsConfigRewrite);
        configSaver = new ConfigurationSaveQueue(config, PluginInterface.ConfigFile.FullName, ReliableFileStorage, Log);
        if (needsConfigRewrite)
            configSaver.SaveImmediate();
        configActions = new ConfigHostActions(
            SaveConfig,
            SaveConfigDebounced,
            FlushConfig,
            ApplyLanguage,
            OpenConfigFolder,
            TryResetProtectedConfig
        );
        ChatVisuals.SetTheme(config.Theme);
        commandInfo = new CommandInfo(OnCommand);
        messages = new MessageStore(charactersRoot, info => Log.Information("{Message}", info));
        notes = new NotesStore(charactersRoot);
        statics = new StaticStore(charactersRoot);
        cache = new CacheStore(charactersRoot, info => Log.Information("{Message}", info));
        friendProfiles = new FriendProfileStore(charactersRoot);
        groupProfiles = new GroupProfileStore(charactersRoot, info => Log.Information("{Message}", info));
        discordSyncStore = new DiscordSyncStore(charactersRoot, info => Log.Information("{Message}", info));
        directory = new SocialDirectory(
            ClientState,
            PlayerState,
            Condition,
            Data,
            Interop,
            cache,
            statics,
            messages,
            Log
        )
        {
            Config = config,
            DiscordSyncStore = discordSyncStore,
            TempSessions = new(
                messages,
                cache,
                notes,
                groupProfiles,
                Loc.TempName,
                ex => Log.Error(ex, "Temporary chat operation failed."),
                discordSyncStore
            ),
        };
        capture = new ChatCapture(Chat, Framework, directory, messages, cache, Log, config, SeStringEvaluator);
        completion = new ChatCompletionService(SeStringEvaluator, Log);
        sender = new ChatSender(Framework, Chat, directory, capture, Log, SeStringEvaluator)
        {
            Completion = completion,
        };
        avatars = new AvatarCache(Path.Combine(root, "avatars"), Textures, Log);
        aiReply = new AiReplyService(config, capture, messages, Log);
        chatTranslation = new ChatTranslationService(config, aiReply, Log);
        discordSync = new DiscordSyncService(config, capture, avatars, discordSyncStore, Log);
        integrations = new PluginIntegrationService(
            PluginInterface,
            CommandManager,
            PlayerState,
            directory,
            cache,
            config,
            Log
        );
        mainWindow = new MomoTalkWindow(
            directory,
            messages,
            notes,
            statics,
            cache,
            friendProfiles,
            groupProfiles,
            capture,
            sender,
            avatars,
            aiReply,
            chatTranslation,
            integrations,
            config,
            configActions,
            Textures,
            Log,
            discordSyncStore,
            discordSync
        )
        {
            Completion = completion,
        };
        gameContextMenu = new GameContextMenu(
            ContextMenu,
            Data,
            directory,
            config,
            mainWindow.OpenFriendConversation,
            mainWindow.OpenCreateStaticModal,
            mainWindow.OpenStaticConversation
        );
        entryWindow = new FloatingEntryWindow(
            directory,
            config,
            SaveConfig,
            Textures,
            () => ActiveMainWindow.GetToggleAction(),
            ToggleMainWindow,
            CloseMainWindow
        );
#if DEBUG
        debugPromo = new DebugPromoController(
            root,
            windows,
            mainWindow,
            config,
            SaveConfig,
            ApplyLanguage,
            Textures,
            Framework,
            TextureReadback,
            Log
        );
        mainWindow.AttachDebugPromoController(debugPromo);
#endif
    }

    public Task LoadAsync(CancellationToken cancellationToken) =>
        Framework.RunOnFrameworkThread(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Volatile.Read(ref disposed) != 0 || attached)
                return;

            try
            {
                clientLanguage = ClientState.ClientLanguage.ToCode();
                ApplyLanguage();
                uiFont = CreateUiFont();
                directory.Attach();
                capture.Attach();
                discordSync.Attach();
                aiReply.Attach();
                sender.Attach();
                gameContextMenu.Attach();
                Framework.Update += Update;

                windows.AddWindow(entryWindow);
                windows.AddWindow(mainWindow);
                mainWindow.PreloadAssets();
                CommandManager.AddHandler(CommandName, commandInfo);
                CommandManager.AddHandler(ShortCommandName, commandInfo);
                PluginInterface.UiBuilder.Draw += Draw;
                PluginInterface.UiBuilder.OpenMainUi += OpenMainUi;
                PluginInterface.UiBuilder.OpenConfigUi += OpenConfigUi;
                attached = true;
            }
            catch
            {
                CleanupAttachedResources();
                throw;
            }
        });

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        try
        {
            if (Framework.IsFrameworkUnloading)
                Detach();
            else
                await Framework.RunOnFrameworkThread(Detach).ConfigureAwait(false);
        }
        finally
        {
            await directory.TempSessions.SuspendAll().ConfigureAwait(false);
            await discordSync.DisposeAsync().ConfigureAwait(false);
            await chatTranslation.DisposeAsync().ConfigureAwait(false);
            await aiReply.DisposeAsync().ConfigureAwait(false);
            await Task.WhenAll(
                    configSaver.DisposeAsync().AsTask(),
                    messages.DisposeAsync().AsTask(),
                    notes.DisposeAsync().AsTask(),
                    statics.DisposeAsync().AsTask(),
                    cache.DisposeAsync().AsTask(),
                    friendProfiles.DisposeAsync().AsTask(),
                    groupProfiles.DisposeAsync().AsTask(),
                    discordSyncStore.DisposeAsync().AsTask(),
                    avatars.DisposeAsync().AsTask()
#if DEBUG
                    ,
                    debugPromo.DisposeAsync().AsTask()
#endif
                )
                .ConfigureAwait(false);
        }
    }

    private void Detach()
    {
        if (!attached)
            return;

        attached = false;
        CleanupAttachedResources();
    }

    private void CleanupAttachedResources()
    {
        PluginInterface.UiBuilder.Draw -= Draw;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfigUi;
        CommandManager.RemoveHandler(ShortCommandName);
        CommandManager.RemoveHandler(CommandName);
        mainWindow.RestorePositionBeforeUnload();
#if DEBUG
        if (debugPromo.ActiveMainWindow != mainWindow)
            debugPromo.ActiveMainWindow.RestorePositionBeforeUnload();
#endif
        windows.RemoveAllWindows();
#if DEBUG
        debugPromo.Detach();
#endif
        configSaver.PrepareDispose();
        uiFont?.Dispose();
        uiFont = null;

        Framework.Update -= Update;
        gameContextMenu.Dispose();
        sender.Dispose();
        aiReply.Detach();
        discordSync.Detach();
        integrations.ClearPlayerTrackCache();
        capture.Dispose();
        directory.Dispose();
    }

    private void Update(IFramework framework)
    {
        configSaver.Tick();
        completion.RefreshFromGame();
        var snapshot = directory.Update();
        discordSync.SyncSession(snapshot.Session);
        aiReply.SyncSession(snapshot.Session);
        chatTranslation.SyncSession(snapshot.Session);
        integrations.SyncSession(snapshot.Session);
        integrations.RefreshPluginAvailability();
        integrations.UpdatePlayerTrackNotes(snapshot);
        sender.Update(snapshot.Session);
        capture.Update(snapshot);
    }

    private void OnCommand(string command, string arguments)
    {
        switch (ParseCommandAction(arguments))
        {
            case CommandAction.ToggleWindow:
                ToggleMainWindow();
                break;
            case CommandAction.OpenSettings:
                OpenConfigUi();
                break;
            case CommandAction.ToggleFloatingEntry:
                ToggleFloatingEntry();
                break;
            case CommandAction.ShowHelp:
                Chat.Print(Loc.Text("CommandHelp"));
                break;
        }
    }

    internal static CommandAction ParseCommandAction(string arguments)
    {
        var token = arguments.Trim();
        var separatorIndex = token.IndexOf(' ');
        if (separatorIndex >= 0)
            token = token[..separatorIndex];

        return token.ToLowerInvariant() switch
        {
            "" => CommandAction.ToggleWindow,
            "settings" or "config" => CommandAction.OpenSettings,
            "entry" or "float" or "floating" or "button" => CommandAction.ToggleFloatingEntry,
            _ => CommandAction.ShowHelp,
        };
    }

    internal enum CommandAction
    {
        ToggleWindow,
        OpenSettings,
        ToggleFloatingEntry,
        ShowHelp,
    }

    private MomoTalkWindow ActiveMainWindow =>
#if DEBUG
        debugPromo.ActiveMainWindow;
#else
        mainWindow;
#endif

    private void ToggleMainWindow()
    {
        var window = ActiveMainWindow;
        switch (window.GetToggleAction())
        {
            case MainWindowToggleAction.Open:
            case MainWindowToggleAction.Close:
                window.Toggle();
                break;
            case MainWindowToggleAction.Expand:
                window.ExpandFromToggle();
                break;
            case MainWindowToggleAction.RevealFromEdge:
                window.RevealIfDockedHidden();
                break;
            case MainWindowToggleAction.HideToEdge:
                window.HideIfDockedShown();
                break;
        }
    }

    private void CloseMainWindow() => ActiveMainWindow.IsOpen = false;

    private void ToggleFloatingEntry()
    {
        config.ShowFloatingEntry = !config.ShowFloatingEntry;
        SaveConfig();
    }

    private void OpenMainUi()
    {
        var window = ActiveMainWindow;
        window.IsOpen = true;
        window.RevealOnExplicitOpen();
        window.BringToFront();
    }

    private void OpenConfigUi() => ActiveMainWindow.OpenSettings();

    private static IFontHandle CreateUiFont()
    {
        var builder = new FluentGlyphRangeBuilder()
            .WithLanguage("zh-Hans")
            .WithLanguage("zh-Hant")
            .With(Loc.ChineseGlyphs());
#if DEBUG
        builder = builder.With(ShowcaseDataset.EnumerateExtraDebugGlyphs());
#endif
        var glyphs = builder.BuildExact();

        var uiBuilder = PluginInterface.UiBuilder;
        return uiBuilder.FontAtlas.NewDelegateFontHandle(toolkit =>
            toolkit.OnPreBuild(preBuild =>
            {
                var fontConfig = new SafeFontConfig
                {
                    MergeFont = preBuild.AddDalamudDefaultFont(-1),
                    SizePx = uiBuilder.DefaultFontSpec.SizePx,
                    FontNo = 2, // Simplified Chinese face of the Noto Sans CJK collection.
                    GlyphRanges = glyphs,
                };
                preBuild.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, fontConfig);
            })
        );
    }

    private void Draw()
    {
        using var font = uiFont?.Push();
        windows.Draw();
    }

    private void ApplyLanguage()
    {
        Loc.SetLanguage(clientLanguage, config.UiLanguage);
        chatTranslation.SyncTranslationLanguage();
        commandInfo.HelpMessage = Loc.Text("CommandHelp");
#if DEBUG
        debugPromo?.OnLanguageChanged(Loc.Culture.Name);
#endif
    }

    private void SaveConfig() => configSaver.SaveImmediate();

    private void SaveConfigDebounced() => configSaver.SaveDebounced();

    private void FlushConfig() => configSaver.FlushPending();

    private void OpenConfigFolder()
    {
        var folder = PluginInterface.ConfigFile.DirectoryName ?? PluginInterface.GetPluginConfigDirectory();
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            Log.Warning(
                "Could not open configuration folder '{Folder}' ({ErrorType}).",
                folder,
                exception.GetType().Name
            );
        }
    }

    private ConfigResetResult TryResetProtectedConfig()
    {
        var result = config.TryBackupAndReset(
            PluginInterface.ConfigFile.FullName,
            ReliableFileStorage,
            Log,
            out var writtenJson
        );
        if (!result.Succeeded)
            return result;

        configSaver.MarkSynced(writtenJson!);
        ApplyLanguage();
        ChatVisuals.SetTheme(config.Theme);
        aiReply.ResetConnectionTest();
        aiReply.ClearAll();
        chatTranslation.CancelProviderTranslations(TranslationProviderKind.Ai);
        discordSync.OnMasterToggleChanged(config.Integrations.EnableDiscordWebhookSync);
        integrations.ClearPlayerTrackCache();
        return result;
    }
}
