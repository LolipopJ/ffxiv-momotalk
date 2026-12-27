using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal enum CompletionPopupMode
{
    Categories,
    CategoryItems,
    Matches,
    Unavailable,
}

internal sealed class ChatCompletionPopupState
{
    public const int PageSize = 9;

    public bool IsOpen;
    public CompletionPopupMode Mode;
    public ConversationKey Conversation;
    public CompletionTokenSpan Token;
    public int ActiveCategoryIndex;
    public int SelectedIndex;
    public int Page;
    public IReadOnlyList<CompletionEntry> Matches = [];

    public ConversationKey? ActiveInputConversation;
    public ConversationKey? PendingEditConversation;
    public int LastCursorBytePos;
    public int PreviousCursorBytePos;
    public int LockedCursorBytePos;
    public bool TabPressed;
    public bool ShiftTabPressed;
    public int MoveDelta;
    public int PickedSlot = -1;
    public string? PendingTextReplacement;
    public int PendingCursorBytePos;
    public int? PendingCursorOnlyBytePos;
    public bool SkipLiveRefreshThisFrame;
    public bool RefocusInputNextFrame;
    public int FocusGraceFrames;

    public void Close()
    {
        IsOpen = false;
        Mode = CompletionPopupMode.Categories;
        Token = default;
        ActiveCategoryIndex = 0;
        SelectedIndex = 0;
        Page = 0;
        Matches = [];
        TabPressed = false;
        ShiftTabPressed = false;
        MoveDelta = 0;
        PickedSlot = -1;
        FocusGraceFrames = 0;
    }

    public void ClearPendingEdits()
    {
        PendingEditConversation = null;
        PendingTextReplacement = null;
        PendingCursorBytePos = 0;
        PendingCursorOnlyBytePos = null;
        SkipLiveRefreshThisFrame = false;
    }

    public void ResetAll()
    {
        Close();
        ClearPendingEdits();
        ActiveInputConversation = null;
        RefocusInputNextFrame = false;
        LastCursorBytePos = 0;
        PreviousCursorBytePos = 0;
        LockedCursorBytePos = 0;
    }
}

internal sealed partial class MomoTalkWindow
{
    private static readonly string AutoTranslateOpenGlyph = ((char)SeIconChar.AutoTranslateOpen).ToString();
    private static readonly string AutoTranslateCloseGlyph = ((char)SeIconChar.AutoTranslateClose).ToString();

    private readonly ChatCompletionPopupState completionPopup = new();

    public IChatCompletionService? Completion { get; set; }

    private enum CompletionHeaderAction
    {
        None,
        PrevPage,
        NextPage,
        BackToCategories,
    }

    private void ResetCompletionState() => completionPopup.ResetAll();

    private void PrepareCompletionForInput(ConversationKey conversationKey, Draft draft)
    {
        if (completionPopup.ActiveInputConversation != conversationKey)
        {
            completionPopup.ActiveInputConversation = conversationKey;
            completionPopup.LastCursorBytePos = ChatCompletionService.CharIndexToUtf8ByteOffset(
                draft.Text,
                draft.Text.Length
            );
            completionPopup.PreviousCursorBytePos = completionPopup.LastCursorBytePos;
        }

        if (
            completionPopup.PendingEditConversation is { } pendingConversation
            && pendingConversation != conversationKey
        )
        {
            completionPopup.ClearPendingEdits();
        }

        if (completionPopup.IsOpen && completionPopup.Conversation != conversationKey)
            completionPopup.Close();
    }

    private int ChatInputCallback(ref ImGuiInputTextCallbackData data)
    {
        completionPopup.LastCursorBytePos = data.CursorPos;

        if (data.EventFlag == ImGuiInputTextFlags.CallbackAlways)
        {
            var pendingMatchesActive =
                completionPopup.PendingEditConversation is { } pendingConversation
                && completionPopup.ActiveInputConversation == pendingConversation;

            if (completionPopup.PendingTextReplacement is { } replacement)
            {
                if (pendingMatchesActive)
                {
                    data.DeleteChars(0, data.BufTextLen);
                    data.InsertChars(0, replacement);
                    data.CursorPos = Math.Clamp(completionPopup.PendingCursorBytePos, 0, data.BufTextLen);
                    data.ClearSelection();
                    completionPopup.LastCursorBytePos = data.CursorPos;
                    completionPopup.PreviousCursorBytePos = data.CursorPos;
                    completionPopup.ClearPendingEdits();
                    completionPopup.SkipLiveRefreshThisFrame = true;
                }
                else
                {
                    completionPopup.ClearPendingEdits();
                }
            }
            else if (completionPopup.PendingCursorOnlyBytePos is { } cursorOnly)
            {
                if (pendingMatchesActive)
                {
                    data.CursorPos = Math.Clamp(cursorOnly, 0, data.BufTextLen);
                    data.ClearSelection();
                    completionPopup.LastCursorBytePos = data.CursorPos;
                    completionPopup.PreviousCursorBytePos = data.CursorPos;
                }

                completionPopup.PendingCursorOnlyBytePos = null;
                completionPopup.PendingEditConversation = null;
            }
        }
        else if (data.EventFlag == ImGuiInputTextFlags.CallbackCompletion)
        {
            completionPopup.TabPressed = true;
            completionPopup.ShiftTabPressed = ImGui.GetIO().KeyShift;
        }
        else if (data.EventFlag == ImGuiInputTextFlags.CallbackHistory)
        {
            if (completionPopup.IsOpen)
            {
                if (data.EventKey == ImGuiKey.UpArrow)
                    completionPopup.MoveDelta--;
                else if (data.EventKey == ImGuiKey.DownArrow)
                    completionPopup.MoveDelta++;
            }
        }
        else if (data.EventFlag == ImGuiInputTextFlags.CallbackCharFilter)
        {
            if (completionPopup.IsOpen && data.EventChar is >= '1' and <= '9')
            {
                var slot = data.EventChar - '1';
                if (slot < GetCurrentCompletionPageItemCount())
                {
                    completionPopup.PickedSlot = slot;
                    return 1;
                }
            }
        }

        return 0;
    }

    private void HandleCompletionAfterInput(
        ConversationKey conversationKey,
        Draft draft,
        string previousText,
        bool inputActive,
        ref bool enter
    )
    {
        if (completionPopup.FocusGraceFrames > 0)
            completionPopup.FocusGraceFrames--;
        var skipLiveRefresh = completionPopup.SkipLiveRefreshThisFrame;
        completionPopup.SkipLiveRefreshThisFrame = false;

        if (completionPopup.IsOpen && completionPopup.Conversation != conversationKey)
            completionPopup.Close();

        if (completionPopup.IsOpen && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            var preservedCursor = completionPopup.LockedCursorBytePos;
            if (draft.Text != previousText)
            {
                draft.Text = previousText;
                completionPopup.PendingEditConversation = conversationKey;
                completionPopup.PendingTextReplacement = previousText;
                completionPopup.PendingCursorBytePos = preservedCursor;
            }

            completionPopup.Close();
            completionPopup.PendingEditConversation = conversationKey;
            completionPopup.PendingCursorOnlyBytePos = preservedCursor;
            ImGui.SetKeyboardFocusHere(-1);
            completionPopup.RefocusInputNextFrame = true;
            completionPopup.PreviousCursorBytePos = completionPopup.LastCursorBytePos;
            return;
        }

        if (
            completionPopup.IsOpen
            && inputActive
            && completionPopup.Mode == CompletionPopupMode.CategoryItems
            && string.IsNullOrEmpty(completionPopup.Token.Query)
            && ImGui.IsKeyPressed(ImGuiKey.Backspace)
        )
        {
            var preservedCursor = completionPopup.LockedCursorBytePos;
            if (draft.Text != previousText)
            {
                draft.Text = previousText;
                completionPopup.PendingEditConversation = conversationKey;
                completionPopup.PendingTextReplacement = previousText;
                completionPopup.PendingCursorBytePos = preservedCursor;
                completionPopup.PendingCursorOnlyBytePos = preservedCursor;
                completionPopup.LastCursorBytePos = preservedCursor;
            }

            ReturnToCompletionCategories();
            completionPopup.PreviousCursorBytePos = completionPopup.LastCursorBytePos;
            return;
        }

        if (!skipLiveRefresh && draft.Text != previousText)
        {
            var currentCursorChar = ChatCompletionService.Utf8ByteOffsetToCharIndex(
                draft.Text,
                completionPopup.LastCursorBytePos
            );
            var reconciled = ChatCompletionService.ReconcileDraftEdit(
                previousText,
                draft.AutoTranslateTokens,
                draft.Text,
                currentCursorChar,
                out var reconciledText,
                out var reconciledCursorChar,
                out var reconciledTokens
            );
            draft.AutoTranslateTokens.Clear();
            draft.AutoTranslateTokens.AddRange(reconciledTokens);

            if (reconciled)
            {
                var reconciledCursorByte = ChatCompletionService.CharIndexToUtf8ByteOffset(
                    reconciledText,
                    reconciledCursorChar
                );
                draft.Text = reconciledText;
                draft.Revision++;
                completionPopup.PendingEditConversation = conversationKey;
                completionPopup.PendingTextReplacement = reconciledText;
                completionPopup.PendingCursorBytePos = reconciledCursorByte;
                completionPopup.PendingCursorOnlyBytePos = reconciledCursorByte;
                completionPopup.LastCursorBytePos = reconciledCursorByte;
                completionPopup.PreviousCursorBytePos = reconciledCursorByte;
                if (completionPopup.IsOpen)
                    completionPopup.Close();
                skipLiveRefresh = true;
            }
        }
        else if (
            !skipLiveRefresh
            && inputActive
            && !completionPopup.IsOpen
            && (draft.AutoTranslateTokens.Count > 0 || draft.Text.Contains((char)SeIconChar.AutoTranslateOpen))
            && completionPopup.LastCursorBytePos != completionPopup.PreviousCursorBytePos
        )
        {
            var curChar = ChatCompletionService.Utf8ByteOffsetToCharIndex(
                draft.Text,
                completionPopup.LastCursorBytePos
            );
            var prevChar = ChatCompletionService.Utf8ByteOffsetToCharIndex(
                draft.Text,
                completionPopup.PreviousCursorBytePos
            );
            var effectiveTokens = ChatCompletionService.GetEffectiveTokenSpans(draft.Text, draft.AutoTranslateTokens);
            if (
                ChatCompletionService.TrySnapCursorOutsideTokens(
                    effectiveTokens,
                    curChar,
                    prevChar,
                    out var snappedChar
                )
            )
            {
                var snappedByte = ChatCompletionService.CharIndexToUtf8ByteOffset(draft.Text, snappedChar);
                completionPopup.PendingEditConversation = conversationKey;
                completionPopup.PendingCursorOnlyBytePos = snappedByte;
                completionPopup.LastCursorBytePos = snappedByte;
            }
        }

        if (completionPopup.IsOpen && completionPopup.Conversation != conversationKey)
            completionPopup.Close();

        if (completionPopup.TabPressed)
        {
            var shift = completionPopup.ShiftTabPressed;
            completionPopup.TabPressed = false;
            completionPopup.ShiftTabPressed = false;
            HandleCompletionTab(conversationKey, draft, shift);
        }

        if (completionPopup.MoveDelta != 0)
        {
            var delta = completionPopup.MoveDelta;
            completionPopup.MoveDelta = 0;
            MoveCompletionSelection(delta);
        }

        if (completionPopup.PickedSlot >= 0)
        {
            var slot = completionPopup.PickedSlot;
            completionPopup.PickedSlot = -1;
            ConfirmCompletionAtIndex(
                conversationKey,
                draft,
                completionPopup.Page * ChatCompletionPopupState.PageSize + slot
            );
        }

        if (completionPopup.IsOpen && inputActive)
        {
            if (ImGui.IsKeyPressed(ImGuiKey.PageUp) || ImGui.IsKeyPressed(ImGuiKey.LeftArrow))
            {
                StepCompletionPage(-1);
                completionPopup.PendingEditConversation = conversationKey;
                completionPopup.PendingCursorOnlyBytePos = completionPopup.LockedCursorBytePos;
            }
            else if (ImGui.IsKeyPressed(ImGuiKey.PageDown) || ImGui.IsKeyPressed(ImGuiKey.RightArrow))
            {
                StepCompletionPage(1);
                completionPopup.PendingEditConversation = conversationKey;
                completionPopup.PendingCursorOnlyBytePos = completionPopup.LockedCursorBytePos;
            }
        }

        if (enter && completionPopup.IsOpen)
        {
            enter = false;
            if (GetCompletionTotalCount() > 0)
                ConfirmCompletionAtIndex(conversationKey, draft, completionPopup.SelectedIndex);
            else
                completionPopup.Close();

            ImGui.SetKeyboardFocusHere(-1);
            completionPopup.RefocusInputNextFrame = true;
            completionPopup.FocusGraceFrames = 2;
        }

        if (completionPopup.IsOpen && !skipLiveRefresh && draft.Text != previousText)
            RefreshCompletionForEditedDraft(draft);

        completionPopup.PreviousCursorBytePos = completionPopup.LastCursorBytePos;
    }

    private void HandleCompletionTab(ConversationKey conversationKey, Draft draft, bool shift)
    {
        var service = Completion;
        if (service is null || !service.IsReady)
        {
            completionPopup.IsOpen = true;
            completionPopup.Mode = CompletionPopupMode.Unavailable;
            completionPopup.Conversation = conversationKey;
            completionPopup.SelectedIndex = 0;
            completionPopup.Page = 0;
            completionPopup.FocusGraceFrames = 2;
            return;
        }

        if (!completionPopup.IsOpen)
        {
            var cursorChar = ChatCompletionService.Utf8ByteOffsetToCharIndex(
                draft.Text,
                completionPopup.LastCursorBytePos
            );
            var search = service.SearchAtCursor(draft.Text, cursorChar);
            if (string.IsNullOrEmpty(search.Token.Query))
            {
                OpenCompletionCategories(conversationKey, search.Token);
            }
            else if (search.Matches.Count == 1)
            {
                CommitCompletionEntry(conversationKey, draft, search.Token, search.Matches[0], refocus: false);
            }
            else
            {
                completionPopup.IsOpen = true;
                completionPopup.Mode = CompletionPopupMode.Matches;
                completionPopup.Conversation = conversationKey;
                completionPopup.Token = search.Token;
                completionPopup.Matches = search.Matches;
                completionPopup.SelectedIndex = 0;
                completionPopup.Page = 0;
                completionPopup.LockedCursorBytePos = completionPopup.LastCursorBytePos;
                completionPopup.FocusGraceFrames = 2;
            }

            return;
        }

        if (completionPopup.Mode == CompletionPopupMode.Matches && completionPopup.Matches.Count == 0)
        {
            var cursorChar = ChatCompletionService.Utf8ByteOffsetToCharIndex(
                draft.Text,
                completionPopup.LastCursorBytePos
            );
            OpenCompletionCategories(conversationKey, new CompletionTokenSpan(cursorChar, 0, string.Empty));
            return;
        }

        MoveCompletionSelection(shift ? -1 : 1);
    }

    private void OpenCompletionCategories(ConversationKey conversationKey, CompletionTokenSpan token)
    {
        completionPopup.IsOpen = true;
        completionPopup.Mode = CompletionPopupMode.Categories;
        completionPopup.Conversation = conversationKey;
        completionPopup.Token = token;
        completionPopup.Matches = [];
        completionPopup.SelectedIndex = 0;
        completionPopup.Page = 0;
        completionPopup.LockedCursorBytePos = completionPopup.LastCursorBytePos;
        completionPopup.FocusGraceFrames = 2;
    }

    private void ReturnToCompletionCategories()
    {
        var previousCategory = completionPopup.ActiveCategoryIndex;
        completionPopup.Mode = CompletionPopupMode.Categories;
        completionPopup.SelectedIndex = Math.Clamp(previousCategory, 0, Math.Max(0, GetCompletionTotalCount() - 1));
        completionPopup.Page = completionPopup.SelectedIndex / ChatCompletionPopupState.PageSize;
    }

    private void RefreshCompletionForEditedDraft(Draft draft)
    {
        var service = Completion;
        if (service is null || !service.IsReady)
        {
            completionPopup.Close();
            return;
        }

        var cursorChar = ChatCompletionService.Utf8ByteOffsetToCharIndex(draft.Text, completionPopup.LastCursorBytePos);
        var search = service.SearchAtCursor(draft.Text, cursorChar);
        if (string.IsNullOrEmpty(search.Token.Query))
        {
            completionPopup.Close();
            return;
        }

        completionPopup.Mode = CompletionPopupMode.Matches;
        completionPopup.Token = search.Token;
        completionPopup.Matches = search.Matches;
        completionPopup.SelectedIndex = 0;
        completionPopup.Page = 0;
        completionPopup.LockedCursorBytePos = completionPopup.LastCursorBytePos;
    }

    private void MoveCompletionSelection(int delta)
    {
        var total = GetCompletionTotalCount();
        if (total <= 0)
            return;

        var next = (completionPopup.SelectedIndex + delta) % total;
        if (next < 0)
            next += total;

        completionPopup.SelectedIndex = next;
        completionPopup.Page = next / ChatCompletionPopupState.PageSize;
    }

    private void StepCompletionPage(int deltaPages)
    {
        var total = GetCompletionTotalCount();
        if (total <= ChatCompletionPopupState.PageSize)
            return;

        var totalPages = (total + ChatCompletionPopupState.PageSize - 1) / ChatCompletionPopupState.PageSize;
        var nextPage = (completionPopup.Page + deltaPages) % totalPages;
        if (nextPage < 0)
            nextPage += totalPages;

        completionPopup.Page = nextPage;
        completionPopup.SelectedIndex = nextPage * ChatCompletionPopupState.PageSize;
    }

    private int GetCompletionTotalCount()
    {
        var service = Completion;
        if (service is null || !service.IsReady)
            return 0;

        return completionPopup.Mode switch
        {
            CompletionPopupMode.Categories => service.Categories.Count,
            CompletionPopupMode.CategoryItems => completionPopup.ActiveCategoryIndex >= 0
            && completionPopup.ActiveCategoryIndex < service.Categories.Count
                ? service.Categories[completionPopup.ActiveCategoryIndex].Entries.Count
                : 0,
            CompletionPopupMode.Matches => completionPopup.Matches.Count,
            _ => 0,
        };
    }

    private int GetCurrentCompletionPageItemCount()
    {
        var total = GetCompletionTotalCount();
        var start = completionPopup.Page * ChatCompletionPopupState.PageSize;
        if (start >= total)
            return 0;

        return Math.Min(ChatCompletionPopupState.PageSize, total - start);
    }

    private void ConfirmCompletionAtIndex(ConversationKey conversationKey, Draft draft, int index)
    {
        var service = Completion;
        if (service is null || !service.IsReady)
        {
            completionPopup.Close();
            return;
        }

        if (completionPopup.Mode == CompletionPopupMode.Categories)
        {
            if (index >= 0 && index < service.Categories.Count)
            {
                completionPopup.ActiveCategoryIndex = index;
                completionPopup.Mode = CompletionPopupMode.CategoryItems;
                completionPopup.SelectedIndex = 0;
                completionPopup.Page = 0;
                completionPopup.RefocusInputNextFrame = true;
                completionPopup.FocusGraceFrames = 2;
            }

            return;
        }

        CompletionEntry? entry = null;
        if (
            completionPopup.Mode == CompletionPopupMode.CategoryItems
            && completionPopup.ActiveCategoryIndex >= 0
            && completionPopup.ActiveCategoryIndex < service.Categories.Count
        )
        {
            var items = service.Categories[completionPopup.ActiveCategoryIndex].Entries;
            if (index >= 0 && index < items.Count)
                entry = items[index];
        }
        else if (
            completionPopup.Mode == CompletionPopupMode.Matches
            && index >= 0
            && index < completionPopup.Matches.Count
        )
        {
            entry = completionPopup.Matches[index];
        }

        if (entry is not null)
            CommitCompletionEntry(conversationKey, draft, completionPopup.Token, entry, refocus: true);
    }

    private void CommitCompletionEntry(
        ConversationKey conversationKey,
        Draft draft,
        CompletionTokenSpan token,
        CompletionEntry entry,
        bool refocus
    )
    {
        var updated = ChatCompletionService.ApplyReplacement(
            draft.Text,
            draft.AutoTranslateTokens,
            token,
            entry,
            out var newCursorChar,
            out var updatedTokens
        );
        var newCursorByte = ChatCompletionService.CharIndexToUtf8ByteOffset(updated, newCursorChar);
        draft.Text = updated;
        draft.AutoTranslateTokens.Clear();
        draft.AutoTranslateTokens.AddRange(updatedTokens);
        draft.Revision++;
        completionPopup.Close();
        completionPopup.PendingEditConversation = conversationKey;
        completionPopup.PendingTextReplacement = updated;
        completionPopup.PendingCursorBytePos = newCursorByte;
        completionPopup.PendingCursorOnlyBytePos = newCursorByte;
        completionPopup.LastCursorBytePos = newCursorByte;
        completionPopup.PreviousCursorBytePos = newCursorByte;
        if (refocus)
            completionPopup.RefocusInputNextFrame = true;
    }

    private void DrawCompletionPopup(Draft draft, Vector2 pillPos, float pillWidth, bool inputActive, float scale)
    {
        if (!completionPopup.IsOpen)
            return;

        var total = GetCompletionTotalCount();
        var totalPages =
            total > 0 ? (total + ChatCompletionPopupState.PageSize - 1) / ChatCompletionPopupState.PageSize : 1;
        if (completionPopup.Page >= totalPages)
            completionPopup.Page = Math.Max(0, totalPages - 1);

        var visibleRows =
            completionPopup.Mode == CompletionPopupMode.Unavailable || total <= 0
                ? 0
                : Math.Min(
                    ChatCompletionPopupState.PageSize,
                    total - completionPopup.Page * ChatCompletionPopupState.PageSize
                );
        var padY = 7f * scale;
        var itemSpacingY = 2f * scale;
        var headerBlockH = 22f * scale + 4f * scale + itemSpacingY;
        var bodyBlockH = visibleRows > 0 ? visibleRows * (24f * scale + itemSpacingY) : 26f * scale + itemSpacingY;
        var hintLineH = ChatVisuals.CalcTextSize(Loc.Text("AutoTranslateHint"), ImGui.GetFontSize() * 0.78f).Y;
        var footerBlockH = hintLineH + 6f * scale;
        var popupHeight = MathF.Ceiling(padY * 2f + headerBlockH + bodyBlockH + footerBlockH + 2f * scale);

        var popupWidth = Math.Clamp(pillWidth, 260f * scale, 430f * scale);
        var viewport = ImGui.GetMainViewport();
        var popupX = Math.Clamp(
            pillPos.X,
            viewport.WorkPos.X + 8f * scale,
            MathF.Max(
                viewport.WorkPos.X + 8f * scale,
                viewport.WorkPos.X + viewport.WorkSize.X - popupWidth - 8f * scale
            )
        );
        var popupY = MathF.Max(viewport.WorkPos.Y + 8f * scale, pillPos.Y - popupHeight - 6f * scale);

        ImGui.SetNextWindowPos(new Vector2(popupX, popupY), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(popupWidth, popupHeight), ImGuiCond.Always);

        const ImGuiWindowFlags flags =
            ImGuiWindowFlags.NoTitleBar
            | ImGuiWindowFlags.NoResize
            | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse
            | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoFocusOnAppearing
            | ImGuiWindowFlags.NoNav
            | ImGuiWindowFlags.NoDocking
            | ImGuiWindowFlags.Tooltip;

        using var colors = ImRaii
            .PushColor(ImGuiCol.WindowBg, ChatVisuals.White)
            .Push(ImGuiCol.Border, ChatVisuals.InputBorder);
        using var style = ImRaii
            .PushStyle(ImGuiStyleVar.WindowRounding, 10f * scale)
            .Push(ImGuiStyleVar.WindowBorderSize, MathF.Max(1f, scale))
            .Push(ImGuiStyleVar.WindowPadding, new Vector2(8f * scale, 7f * scale))
            .Push(ImGuiStyleVar.ItemSpacing, new Vector2(4f * scale, 2f * scale));

        var popupHovered = false;
        var popupFocused = false;
        var interacted = false;

        if (ImGui.Begin("##momotalk-completion-popup", flags))
        {
            ImGuiP.BringWindowToDisplayFront(ImGuiP.GetCurrentWindow());
            popupHovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
            if (popupHovered)
                ChatVisuals.NoteClickEffectSurfaceHovered();
            popupFocused = ImGui.IsWindowFocused();

            var draw = ImGui.GetWindowDrawList();

            var pendingHeaderAction = CompletionHeaderAction.None;
            if (popupHovered && totalPages > 1)
            {
                var wheel = ImGui.GetIO().MouseWheel;
                if (wheel > 0f)
                    pendingHeaderAction = CompletionHeaderAction.PrevPage;
                else if (wheel < 0f)
                    pendingHeaderAction = CompletionHeaderAction.NextPage;
            }

            DrawCompletionHeader(draw, total, totalPages, scale, ref interacted, ref pendingHeaderAction);
            DrawCompletionBody(draw, draft, total, scale, ref interacted);
            DrawCompletionFooter(draw, scale);

            switch (pendingHeaderAction)
            {
                case CompletionHeaderAction.PrevPage:
                    StepCompletionPage(-1);
                    break;
                case CompletionHeaderAction.NextPage:
                    StepCompletionPage(1);
                    break;
                case CompletionHeaderAction.BackToCategories:
                    ReturnToCompletionCategories();
                    break;
            }
        }

        ImGui.End();

        if (
            completionPopup.IsOpen
            && !interacted
            && !inputActive
            && !popupHovered
            && !popupFocused
            && !completionPopup.RefocusInputNextFrame
            && completionPopup.FocusGraceFrames <= 0
        )
        {
            completionPopup.Close();
        }
    }

    private void DrawCompletionHeader(
        ImDrawListPtr draw,
        int total,
        int totalPages,
        float scale,
        ref bool interacted,
        ref CompletionHeaderAction pendingHeaderAction
    )
    {
        var origin = ImGui.GetCursorScreenPos();
        var innerW = MathF.Max(100f * scale, ImGui.GetContentRegionAvail().X);
        var headerH = 22f * scale;
        var titleFont = ImGui.GetFontSize() * 0.88f;
        var leftX = origin.X;
        var rightLimit = origin.X + innerW;

        if (totalPages > 1)
        {
            var navBtnW = 20f * scale;
            var pageLabel = $"{completionPopup.Page + 1}/{totalPages}";
            var pageSize = ChatVisuals.CalcTextSize(pageLabel, titleFont);
            var nextPos = new Vector2(rightLimit - navBtnW, origin.Y);
            var labelPos = new Vector2(nextPos.X - pageSize.X - 6f * scale, origin.Y + (headerH - pageSize.Y) * 0.5f);
            var prevPos = new Vector2(labelPos.X - navBtnW - 6f * scale, origin.Y);

            if (DrawCompletionPageButton(draw, "##comp-prev", "<", prevPos, new Vector2(navBtnW, headerH), scale))
            {
                pendingHeaderAction = CompletionHeaderAction.PrevPage;
                completionPopup.RefocusInputNextFrame = true;
                completionPopup.FocusGraceFrames = 2;
                interacted = true;
            }

            ChatVisuals.AddText(draw, labelPos, titleFont, ChatVisuals.Color(ChatVisuals.Muted), pageLabel);

            if (DrawCompletionPageButton(draw, "##comp-next", ">", nextPos, new Vector2(navBtnW, headerH), scale))
            {
                pendingHeaderAction = CompletionHeaderAction.NextPage;
                completionPopup.RefocusInputNextFrame = true;
                completionPopup.FocusGraceFrames = 2;
                interacted = true;
            }

            rightLimit = prevPos.X - 6f * scale;
        }

        if (completionPopup.Mode == CompletionPopupMode.CategoryItems)
        {
            var backW = 20f * scale;
            if (
                DrawCompletionPageButton(
                    draw,
                    "##comp-back",
                    "<",
                    new Vector2(leftX, origin.Y),
                    new Vector2(backW, headerH),
                    scale
                )
            )
            {
                pendingHeaderAction = CompletionHeaderAction.BackToCategories;
                completionPopup.RefocusInputNextFrame = true;
                completionPopup.FocusGraceFrames = 2;
                interacted = true;
            }

            leftX += backW + 4f * scale;
        }

        var title = completionPopup.Mode switch
        {
            CompletionPopupMode.CategoryItems
                when Completion is { } svc
                    && completionPopup.ActiveCategoryIndex >= 0
                    && completionPopup.ActiveCategoryIndex < svc.Categories.Count => svc.Categories[
                completionPopup.ActiveCategoryIndex
            ].Name,
            CompletionPopupMode.Matches when !string.IsNullOrEmpty(completionPopup.Token.Query) =>
                $"{Loc.Text("AutoTranslateTitle")} · {completionPopup.Token.Query} ({total})",
            _ => Loc.Text("AutoTranslateTitle"),
        };

        var clippedTitle = ChatVisuals.TruncateSingleLine(title, titleFont, MathF.Max(24f * scale, rightLimit - leftX));
        var titleSize = ChatVisuals.CalcTextSize(clippedTitle, titleFont);
        ChatVisuals.AddBoldText(
            draw,
            new Vector2(leftX, origin.Y + (headerH - titleSize.Y) * 0.5f),
            titleFont,
            ChatVisuals.Color(ChatVisuals.Ink),
            clippedTitle,
            scale
        );

        ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + headerH));
        var sepY = origin.Y + headerH + 2f * scale;
        draw.AddLine(
            new Vector2(origin.X, sepY),
            new Vector2(origin.X + innerW, sepY),
            ChatVisuals.Color(ChatVisuals.Divider),
            1f
        );
        ImGui.Dummy(new Vector2(innerW, 4f * scale));
    }

    private void DrawCompletionBody(ImDrawListPtr draw, Draft draft, int total, float scale, ref bool interacted)
    {
        var innerW = MathF.Max(100f * scale, ImGui.GetContentRegionAvail().X);
        var rowFont = ImGui.GetFontSize() * 0.94f;

        if (completionPopup.Mode == CompletionPopupMode.Unavailable)
        {
            DrawCompletionEmptyRow(draw, Loc.Text("AutoTranslateUnavailable"), innerW, rowFont, scale);
            return;
        }

        if (total <= 0)
        {
            DrawCompletionEmptyRow(draw, Loc.Text("AutoTranslateNoMatches"), innerW, rowFont, scale);
            return;
        }

        var service = Completion!;
        var pageStart = completionPopup.Page * ChatCompletionPopupState.PageSize;
        var count = Math.Min(ChatCompletionPopupState.PageSize, total - pageStart);
        var rowH = 24f * scale;
        var badgeW = 18f * scale;
        var subFont = ImGui.GetFontSize() * 0.80f;
        int? clickedIndex = null;

        for (var slot = 0; slot < count; slot++)
        {
            var absIndex = pageStart + slot;
            var rowPos = ImGui.GetCursorScreenPos();
            var selected = absIndex == completionPopup.SelectedIndex;

            if (ImGui.InvisibleButton($"##comp-row-{slot}", new Vector2(innerW, rowH)))
            {
                clickedIndex = absIndex;
                interacted = true;
            }

            var hovered = ImGui.IsItemHovered();
            if (hovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (ImGui.GetIO().MouseDelta != Vector2.Zero)
                    completionPopup.SelectedIndex = absIndex;
            }

            if (selected)
            {
                draw.AddRectFilled(
                    rowPos,
                    rowPos + new Vector2(innerW, rowH),
                    ChatVisuals.Color(ChatVisuals.ThemeSelectedRowBg()),
                    6f * scale
                );
                var barW = MathF.Max(2f, 2.5f * scale);
                var barInsetY = 4f * scale;
                draw.AddRectFilled(
                    new Vector2(rowPos.X + 1.5f * scale, rowPos.Y + barInsetY),
                    new Vector2(rowPos.X + 1.5f * scale + barW, rowPos.Y + rowH - barInsetY),
                    ChatVisuals.Color(ChatVisuals.ThemeAccentOnLight()),
                    barW * 0.5f
                );
            }
            else if (hovered)
            {
                draw.AddRectFilled(
                    rowPos,
                    rowPos + new Vector2(innerW, rowH),
                    ChatVisuals.Color(ChatVisuals.MenuHoverBg),
                    6f * scale
                );
            }

            var numText = (slot + 1).ToString(CultureInfo.InvariantCulture);
            var numSize = ChatVisuals.CalcTextSize(numText, subFont);
            ChatVisuals.AddText(
                draw,
                new Vector2(rowPos.X + (badgeW - numSize.X) * 0.5f, rowPos.Y + (rowH - numSize.Y) * 0.5f),
                subFont,
                ChatVisuals.Color(selected ? ChatVisuals.OutgoingBubble : ChatVisuals.Muted),
                numText
            );

            var textX = rowPos.X + badgeW + 4f * scale;
            var textRight = rowPos.X + innerW - 6f * scale;

            if (completionPopup.Mode == CompletionPopupMode.Categories)
            {
                var category = service.Categories[absIndex];
                var countText = category.Entries.Count.ToString(CultureInfo.InvariantCulture);
                var countSize = ChatVisuals.CalcTextSize(countText, subFont);
                ChatVisuals.AddText(
                    draw,
                    new Vector2(textRight - countSize.X, rowPos.Y + (rowH - countSize.Y) * 0.5f),
                    subFont,
                    ChatVisuals.Color(ChatVisuals.Muted),
                    countText
                );
                var nameAvail = MathF.Max(20f * scale, textRight - countSize.X - 8f * scale - textX);
                var clipped = ChatVisuals.TruncateSingleLine(category.Name, rowFont, nameAvail);
                var textSize = ChatVisuals.CalcTextSize(clipped, rowFont);
                ChatVisuals.AddText(
                    draw,
                    new Vector2(textX, rowPos.Y + (rowH - textSize.Y) * 0.5f),
                    rowFont,
                    ChatVisuals.Color(ChatVisuals.Ink),
                    clipped
                );
            }
            else
            {
                var entry =
                    completionPopup.Mode == CompletionPopupMode.CategoryItems
                        ? service.Categories[completionPopup.ActiveCategoryIndex].Entries[absIndex]
                        : completionPopup.Matches[absIndex];

                if (completionPopup.Mode == CompletionPopupMode.Matches)
                {
                    var catMaxW = MathF.Min(96f * scale, innerW * 0.30f);
                    var clippedCat = ChatVisuals.TruncateSingleLine(entry.CategoryName, subFont, catMaxW);
                    var catSize = ChatVisuals.CalcTextSize(clippedCat, subFont);
                    ChatVisuals.AddText(
                        draw,
                        new Vector2(textRight - catSize.X, rowPos.Y + (rowH - catSize.Y) * 0.5f),
                        subFont,
                        ChatVisuals.Color(ChatVisuals.Muted),
                        clippedCat
                    );
                    textRight -= catSize.X + 8f * scale;
                }

                DrawCompletionPhraseText(
                    draw,
                    entry,
                    textX,
                    rowPos.Y,
                    rowH,
                    MathF.Max(20f * scale, textRight - textX),
                    rowFont
                );
            }
        }

        if (clickedIndex is { } confirmedIndex)
            ConfirmCompletionAtIndex(completionPopup.Conversation, draft, confirmedIndex);
    }

    private static void DrawCompletionPhraseText(
        ImDrawListPtr draw,
        CompletionEntry entry,
        float x,
        float rowY,
        float rowH,
        float maxWidth,
        float fontSize
    )
    {
        if (!entry.Key.IsAutoTranslate)
        {
            var plain = ChatVisuals.TruncateSingleLine(entry.Text, fontSize, maxWidth);
            var plainSize = ChatVisuals.CalcTextSize(plain, fontSize);
            ChatVisuals.AddText(
                draw,
                new Vector2(x, rowY + (rowH - plainSize.Y) * 0.5f),
                fontSize,
                ChatVisuals.Color(ChatVisuals.Ink),
                plain
            );
            return;
        }

        var openSize = ChatVisuals.CalcTextSize(AutoTranslateOpenGlyph, fontSize);
        var closeSize = ChatVisuals.CalcTextSize(AutoTranslateCloseGlyph, fontSize);
        var innerMaxW = MathF.Max(12f, maxWidth - openSize.X - closeSize.X);
        var inner = ChatVisuals.TruncateSingleLine(entry.Text, fontSize, innerMaxW);
        var innerSize = ChatVisuals.CalcTextSize(inner, fontSize);
        var textY = rowY + (rowH - innerSize.Y) * 0.5f;

        ChatVisuals.AddText(
            draw,
            new Vector2(x, textY),
            fontSize,
            ChatVisuals.Color(ChatVisuals.AutoTranslateOpenLightBgColor),
            AutoTranslateOpenGlyph
        );
        ChatVisuals.AddText(
            draw,
            new Vector2(x + openSize.X, textY),
            fontSize,
            ChatVisuals.Color(ChatVisuals.Ink),
            inner
        );
        ChatVisuals.AddText(
            draw,
            new Vector2(x + openSize.X + innerSize.X, textY),
            fontSize,
            ChatVisuals.Color(ChatVisuals.AutoTranslateCloseLightBgColor),
            AutoTranslateCloseGlyph
        );
    }

    private static void DrawCompletionEmptyRow(
        ImDrawListPtr draw,
        string message,
        float innerW,
        float fontSize,
        float scale
    )
    {
        var rowH = 26f * scale;
        var pos = ImGui.GetCursorScreenPos();
        var clipped = ChatVisuals.TruncateSingleLine(message, fontSize, MathF.Max(20f * scale, innerW - 8f * scale));
        var textSize = ChatVisuals.CalcTextSize(clipped, fontSize);
        ChatVisuals.AddText(
            draw,
            new Vector2(pos.X + 4f * scale, pos.Y + (rowH - textSize.Y) * 0.5f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.Muted),
            clipped
        );
        ImGui.Dummy(new Vector2(innerW, rowH));
    }

    private static void DrawCompletionFooter(ImDrawListPtr draw, float scale)
    {
        var innerW = MathF.Max(100f * scale, ImGui.GetContentRegionAvail().X);
        var sepPos = ImGui.GetCursorScreenPos();
        draw.AddLine(
            new Vector2(sepPos.X, sepPos.Y + 2f * scale),
            new Vector2(sepPos.X + innerW, sepPos.Y + 2f * scale),
            ChatVisuals.Color(ChatVisuals.Divider),
            1f
        );
        var hintFont = ImGui.GetFontSize() * 0.78f;
        var hint = ChatVisuals.TruncateSingleLine(Loc.Text("AutoTranslateHint"), hintFont, innerW);
        var hintSize = ChatVisuals.CalcTextSize(hint, hintFont);
        ChatVisuals.AddText(
            draw,
            new Vector2(sepPos.X + 2f * scale, sepPos.Y + 5f * scale),
            hintFont,
            ChatVisuals.Color(ChatVisuals.Muted),
            hint
        );
        ImGui.Dummy(new Vector2(innerW, hintSize.Y + 6f * scale));
    }

    private static bool DrawCompletionPageButton(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 pos,
        Vector2 size,
        float scale
    )
    {
        ImGui.SetCursorScreenPos(pos);
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var vtxStart = draw.VtxBuffer.Size;
        if (hovered || active)
            draw.AddRectFilled(
                pos,
                pos + size,
                ChatVisuals.Color(active ? ChatVisuals.ModalButtonActive : ChatVisuals.MenuHoverBg),
                5f * scale
            );

        var fontSize = ImGui.GetFontSize() * 0.86f;
        var textSize = ChatVisuals.CalcTextSize(label, fontSize);
        ChatVisuals.AddText(
            draw,
            pos + (size - textSize) * 0.5f,
            fontSize,
            ChatVisuals.Color(hovered ? ChatVisuals.Ink : ChatVisuals.Muted),
            label
        );
        ChatVisuals.ApplyPressScale(
            draw,
            vtxStart,
            pos + size * 0.5f,
            ChatVisuals.UpdatePressScale(id, enabled: true, active)
        );
        return clicked;
    }
}
