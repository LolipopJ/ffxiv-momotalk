using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed class FloatingEntryWindow : Window
{
    private const string EntryResourceName = "FFXIVMomoTalk.Assets.entry.png";
    private const string ContextMenuId = "##momotalk-entry-menu";
    private const float BaseHeight = 64f;
    private const float AspectRatio = 197f / 256f;
    private const float HoverPadding = 6f;

    private readonly SocialDirectory directory;
    private readonly Configuration config;
    private readonly Action saveConfig;
    private readonly ISharedImmediateTexture entryTexture;
    private readonly Func<MainWindowToggleAction> getToggleAction;
    private readonly Action onToggleMain;
    private readonly Action onCloseMain;

    private bool dragging;
    private Vector2 dragWindowOrigin;
    private Vector2 dragMouseOrigin;
    private Vector2 dragCurrentPos;

    public FloatingEntryWindow(
        SocialDirectory directory,
        Configuration config,
        Action saveConfig,
        ITextureProvider textures,
        Func<MainWindowToggleAction> getToggleAction,
        Action onToggleMain,
        Action onCloseMain
    )
        : base("##FFXIVMomoTalkEntry")
    {
        this.directory = directory;
        this.config = config;
        this.saveConfig = saveConfig;
        this.getToggleAction = getToggleAction;
        this.onToggleMain = onToggleMain;
        this.onCloseMain = onCloseMain;
        entryTexture = textures.GetFromManifestResource(typeof(Plugin).Assembly, EntryResourceName);

        IsOpen = true;
        RespectCloseHotkey = false;
        ForceMainWindow = true;
        Flags =
            ImGuiWindowFlags.NoDecoration
            | ImGuiWindowFlags.NoBackground
            | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse
            | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoFocusOnAppearing
            | ImGuiWindowFlags.NoNav
            | ImGuiWindowFlags.NoMove;
    }

    public override bool DrawConditions()
    {
        if (config.ShowFloatingEntry && directory.Current.Session is not null)
            return true;

        dragging = false;
        return false;
    }

    public override void PreDraw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var windowSize = ComputeWindowSize(scale);
        var viewport = ImGui.GetMainViewport();

        Vector2 desiredPos;
        if (dragging)
            desiredPos = ClampToViewport(dragCurrentPos, windowSize, viewport);
        else if (config.EntryPosition is { } saved)
            desiredPos = ClampToViewport(viewport.Pos + saved, windowSize, viewport);
        else
            desiredPos = viewport.Pos + (viewport.Size - windowSize) * 0.5f;

        ImGui.SetNextWindowPos(desiredPos, ImGuiCond.Always);
        ImGui.SetNextWindowSize(windowSize, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(2);
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var pad = HoverPadding * scale;
        var imageSize = ComputeImageSize(scale);
        var windowSize = ComputeWindowSize(scale);
        var winPos = ImGui.GetWindowPos();

        ImGui.SetCursorPos(new Vector2(pad, pad));
        var clicked = ImGui.InvisibleButton("##momotalk-entry-btn", imageSize);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        var menuOpen = ImGui.IsPopupOpen(ContextMenuId);
        if (!dragging && hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            ImGui.OpenPopup(ContextMenuId);
            menuOpen = true;
        }

        if (ImGui.IsItemActivated())
        {
            dragging = false;
            dragWindowOrigin = winPos;
            dragMouseOrigin = ImGui.GetIO().MousePos;
            dragCurrentPos = winPos;
        }

        if (active)
        {
            var delta = ImGui.GetIO().MousePos - dragMouseOrigin;
            var threshold = 4f * scale;
            if (!dragging && delta.LengthSquared() >= threshold * threshold)
                dragging = true;

            if (dragging)
            {
                dragCurrentPos = ClampToViewport(dragWindowOrigin + delta, windowSize, ImGui.GetMainViewport());
                ImGui.SetWindowPos(dragCurrentPos);
                winPos = dragCurrentPos;
            }
        }

        var wasDragging = dragging;
        if (dragging && (ImGui.IsItemDeactivated() || !ImGui.IsMouseDown(ImGuiMouseButton.Left)))
        {
            dragging = false;
            var viewport = ImGui.GetMainViewport();
            config.EntryPosition = dragCurrentPos - viewport.Pos;
            saveConfig();
        }

        if (clicked && !wasDragging)
            onToggleMain();

        var toggleAction = getToggleAction();
        if (hovered && !dragging && !menuOpen)
            ChatVisuals.SetTooltip(GetTooltipText(toggleAction));

        using (var menu = ChatVisuals.BeginContextMenu(ContextMenuId, scale))
        {
            if (menu.IsOpen)
            {
                if (
                    toggleAction != MainWindowToggleAction.Open
                    && ChatVisuals.ContextMenuItem(
                        "##ctx-close-momotalk",
                        Loc.Text("FloatingEntryClose"),
                        140f * scale,
                        scale,
                        icon: ContextMenuIcon.Close
                    )
                )
                {
                    onCloseMain();
                }

                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-hide-floating-entry",
                        Loc.Text("HideFloatingEntry"),
                        140f * scale,
                        scale,
                        icon: ContextMenuIcon.Hide
                    )
                )
                {
                    config.ShowFloatingEntry = false;
                    saveConfig();
                }
            }
        }

        if (entryTexture.GetWrapOrDefault() is not { } wrap)
            return;

        var zoom =
            dragging ? 1.04f
            : active ? 0.96f
            : hovered ? 1.06f
            : 1f;
        var center = winPos + windowSize * 0.5f;
        var half = imageSize * (0.5f * zoom);
        ImGui.GetWindowDrawList().AddImage(wrap.Handle, center - half, center + half);
    }

    private static string GetTooltipText(MainWindowToggleAction action) =>
        action switch
        {
            MainWindowToggleAction.Open => Loc.Text("FloatingEntryOpen"),
            MainWindowToggleAction.Close => Loc.Text("FloatingEntryClose"),
            MainWindowToggleAction.Expand => Loc.Text("FloatingEntryExpand"),
            MainWindowToggleAction.RevealFromEdge => Loc.Text("FloatingEntryReveal"),
            MainWindowToggleAction.HideToEdge => Loc.Text("FloatingEntryHide"),
            _ => Loc.Text("AppName"),
        };

    private static Vector2 ComputeImageSize(float scale)
    {
        var height = BaseHeight * scale;
        return new Vector2(height * AspectRatio, height);
    }

    private static Vector2 ComputeWindowSize(float scale) =>
        ComputeImageSize(scale) + new Vector2(HoverPadding * 2f * scale);

    private static Vector2 ClampToViewport(Vector2 pos, Vector2 size, ImGuiViewportPtr viewport)
    {
        var maxX = MathF.Max(viewport.Pos.X, viewport.Pos.X + viewport.Size.X - size.X);
        var maxY = MathF.Max(viewport.Pos.Y, viewport.Pos.Y + viewport.Size.Y - size.Y);
        return new Vector2(Math.Clamp(pos.X, viewport.Pos.X, maxX), Math.Clamp(pos.Y, viewport.Pos.Y, maxY));
    }
}
