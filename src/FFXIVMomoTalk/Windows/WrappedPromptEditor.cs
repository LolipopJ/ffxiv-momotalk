using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed class WrappedPromptEditor
{
    private const int MaxPromptBytes = 4096;
    private const int UndoLimit = 99;

    private readonly List<EditState> undo = [];
    private readonly List<EditState> redo = [];
    private readonly ImGui.ImGuiInputTextCallbackPtrDelegate editCallback;
    private Layout layout = new(string.Empty, [], [], []);
    private TextPosition position;
    private byte[] inputBuffer = [];
    private string? fieldId;
    private ImFontPtr font;
    private float fontScale;
    private float wrapWidth;
    private bool needsLayout;
    private bool active;
    private bool readOnly;
    private bool undoRequested;
    private bool redoRequested;
    private bool blockEnterNewline;
    private bool atomicNoteEscapes;
    private string? paste;
    private int maxBytes = MaxPromptBytes;

    public WrappedPromptEditor() => editCallback = Edit;

    public bool Draw(string id, ref string text, Vector2 size, bool readOnly) =>
        Draw(id, ref text, size, readOnly, submitOnEnter: false, out _, out _, out _, out _);

    public unsafe bool Draw(
        string id,
        ref string text,
        Vector2 size,
        bool readOnly,
        bool submitOnEnter,
        out bool enterSubmitted,
        out bool escapePressed,
        out bool isActive,
        out bool isDeactivated,
        NoteEdit? note = null
    )
    {
        var wasActive = active && fieldId == id;
        var normalizedInput = NormalizeLineEndings(text);
        if (normalizedInput != text)
            text = normalizedInput;

        var nextFont = ImGui.GetFont();
        var nextScale = ImGui.GetFontSize() / nextFont.FontSize;
        // Reserve space for the vertical scrollbar even before it appears.
        var nextWidth = MathF.Max(1f, MathF.Floor(size.X - ImGui.GetStyle().ScrollbarSize) - 1f);
        needsLayout |= font.Handle != nextFont.Handle || fontScale != nextScale || wrapWidth != nextWidth;
        font = nextFont;
        fontScale = nextScale;
        wrapWidth = nextWidth;
        this.readOnly = readOnly;

        if (fieldId != id || text != layout.Text)
        {
            fieldId = id;
            undo.Clear();
            redo.Clear();
            position = default;
            wasActive = false;
            SetLayout(text);
        }
        else if (needsLayout && (!wasActive || readOnly))
        {
            SetLayout(text);
        }

        var io = ImGui.GetIO();
        var escDown = wasActive && !readOnly && ImGui.IsKeyPressed(ImGuiKey.Escape, repeat: false);
        var anyEnterDown =
            submitOnEnter
            && wasActive
            && !readOnly
            && !escDown
            && (ImGui.IsKeyPressed(ImGuiKey.Enter) || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter));
        var enterFresh =
            submitOnEnter
            && wasActive
            && !readOnly
            && !escDown
            && (
                ImGui.IsKeyPressed(ImGuiKey.Enter, repeat: false)
                || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter, repeat: false)
            );
        var shiftEnter = anyEnterDown && io.KeyShift && !io.KeyCtrl && !io.KeyAlt;
        blockEnterNewline = anyEnterDown && !shiftEnter;
        enterSubmitted = enterFresh && !io.KeyShift && !io.KeyCtrl && !io.KeyAlt;

        var ctrl = wasActive && io.KeyCtrl && !io.KeyAlt;
        undoRequested = !readOnly && ctrl && !io.KeyShift && ImGui.IsKeyPressed(ImGuiKey.Z);
        redoRequested =
            !readOnly && ctrl && (ImGui.IsKeyPressed(ImGuiKey.Y) || (io.KeyShift && ImGui.IsKeyPressed(ImGuiKey.Z)));
        var copy =
            ctrl
            && !io.KeyShift
            && (ImGui.IsKeyPressed(ImGuiKey.C, false) || ImGui.IsKeyPressed(ImGuiKey.Insert, false));
        var cut =
            !readOnly
            && (
                (ctrl && !io.KeyShift && ImGui.IsKeyPressed(ImGuiKey.X, false))
                || (wasActive && io.KeyShift && !io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.Delete, false))
            );
        string? clipboardText = null;
        if ((copy || cut) && position.Start != position.End)
        {
            var copyStart = Math.Min(position.Start, position.End);
            var copyEnd = Math.Max(position.Start, position.End);
            if (note is not null)
                NoteEdit.TryExpandEscapeRange(layout.Original, ref copyStart, ref copyEnd);
            clipboardText = Encoding.UTF8.GetString(layout.Original.AsSpan(copyStart, copyEnd - copyStart));
        }

        var pasteRequested =
            !readOnly
            && wasActive
            && note is not null
            && !io.KeyAlt
            && (
                (ctrl && !io.KeyShift && ImGui.IsKeyPressed(ImGuiKey.V, false))
                || (io.KeyShift && !io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.Insert, false))
            );
        paste = pasteRequested ? note!.EncodeInput(ImGui.GetClipboardText() ?? string.Empty) : null;
        maxBytes = note is null ? MaxPromptBytes : Math.Max(maxBytes, note.InputCapacity);

        if (note is not null && layout.Original.Length + 256 > maxBytes)
            maxBytes = layout.Original.Length + 1024;

        // Each inserted line break consumes at most one byte per original UTF-8 byte.
        var capacity = 2 * Math.Max(maxBytes, layout.Original.Length) + 1;
        if (inputBuffer.Length < capacity)
            inputBuffer = new byte[capacity];
        // ImGui 1.88 allocates TextW on activation and sizes its callback buffer from it.
        // Grow both sides before a paste can exceed the capacity at focus time.
        if (note is not null && wasActive)
        {
            ref var state = ref ImGui.GetCurrentContext().InputTextState;
            if (state.ID == ImGui.GetID(id) && state.TextW.Size < capacity)
                state.TextW.Resize(capacity);
        }
        layout.Display.CopyTo(inputBuffer, 0);
        inputBuffer[layout.Display.Length] = 0;

        // ImGui 1.88 edits visual lines, so undo and clipboard work on the original text here.
        var flags =
            ImGuiInputTextFlags.CallbackEdit
            | ImGuiInputTextFlags.CallbackAlways
            | ImGuiInputTextFlags.NoHorizontalScroll
            | ImGuiInputTextFlags.NoUndoRedo;
        if (submitOnEnter)
            flags |= ImGuiInputTextFlags.CallbackCharFilter;
        if (readOnly)
            flags |= ImGuiInputTextFlags.ReadOnly;
        atomicNoteEscapes = note is not null;
        ImGui.InputTextMultiline(id, inputBuffer.AsSpan(), size, flags, editCallback);
        atomicNoteEscapes = false;
        paste = null;
        blockEnterNewline = false;
        isActive = ImGui.IsItemActive();
        isDeactivated = ImGui.IsItemDeactivated();
        active = isActive;
        escapePressed = !readOnly && (wasActive || isActive) && ImGui.IsKeyPressed(ImGuiKey.Escape, repeat: false);
        if (escapePressed)
            enterSubmitted = false;

        if (clipboardText is not null)
            ImGui.SetClipboardText(note?.DecodeInput(clipboardText) ?? clipboardText);

        if (layout.Text == text)
            return false;

        text = layout.Text;
        return true;
    }

    public static int MeasureVisualLineCount(string text, ImFontPtr font, float fontSize, float editorWidth)
    {
        var fontScale = font.FontSize > 0f ? fontSize / font.FontSize : 1f;
        var wrapWidth = MathF.Max(1f, MathF.Floor(editorWidth - ImGui.GetStyle().ScrollbarSize) - 1f);
        return CountVisualLinesCore(text, wrapWidth, rune =>
            rune.Value == '\t'
                ? font.GetCharAdvance(' ') * fontScale * 4f
                : font.GetCharAdvance(rune.Value <= 0xFFFF ? (ushort)rune.Value : (ushort)0xFFFD) * fontScale
        );
    }

    internal static int CountVisualLinesCore(string text, float wrapWidth, Func<Rune, float> measureRune)
    {
        var normalized = NormalizeLineEndings(text);
        if (normalized.Length == 0)
            return 1;

        var original = Encoding.UTF8.GetBytes(normalized);
        var remaining = original.AsSpan();
        var lineCount = 0;
        while (true)
        {
            var newline = remaining.IndexOf((byte)'\n');
            var line = newline < 0 ? remaining : remaining[..newline];
            if (line.IsEmpty)
            {
                lineCount++;
            }
            else
            {
                while (!line.IsEmpty)
                {
                    var take = Math.Clamp(
                        ChatVisuals.FindUtf8WrapLengthCore(line, wrapWidth, measureRune),
                        1,
                        line.Length
                    );
                    while (take < line.Length && (line[take] & 0xC0) == 0x80)
                        take++;

                    lineCount++;
                    line = line[take..];
                }
            }

            if (newline < 0)
                break;

            remaining = remaining[(newline + 1)..];
        }

        return Math.Max(1, lineCount);
    }

    private static string NormalizeLineEndings(string text) =>
        text.Contains('\r', StringComparison.Ordinal)
            ? text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal)
            : text;

    private int Edit(ImGuiInputTextCallbackDataPtr data)
    {
        if (data.EventFlag == ImGuiInputTextFlags.CallbackCharFilter)
        {
            if (paste is not null || data.EventChar == '\r')
                return 1;
            if (data.EventChar == '\n' && blockEnterNewline)
                return 1;
            return 0;
        }

        var displayPosition = new TextPosition(data.CursorPos, data.SelectionStart, data.SelectionEnd);
        var buffer = data.BufTextSpan;
        var displayChanged = !buffer.SequenceEqual(layout.Display);
        var previous = new EditState(layout.Text, position);
        var textEdited = displayChanged && data.EventFlag == ImGuiInputTextFlags.CallbackEdit;
        var edit =
            textEdited && !readOnly
                ? ReadEdit(buffer, displayPosition)
                : new EditState(layout.Text, displayPosition.ToOriginal(layout));

        var doUndo = undoRequested;
        var doRedo = redoRequested;
        undoRequested = false;
        redoRequested = false;

        if (paste is { Length: > 0 })
        {
            edit = ApplyPasteCore(layout.Original, displayPosition.ToOriginal(layout), paste, atomicNoteEscapes);
            paste = null;
        }

        if (doUndo && undo.Count > 0)
        {
            Remember(redo, previous);
            edit = undo[^1];
            undo.RemoveAt(undo.Count - 1);
        }
        else if (doRedo && redo.Count > 0)
        {
            Remember(undo, previous);
            edit = redo[^1];
            redo.RemoveAt(redo.Count - 1);
        }
        else if (edit.Text != layout.Text)
        {
            if (Encoding.UTF8.GetByteCount(edit.Text) > Math.Max(maxBytes, layout.Original.Length))
            {
                edit = previous;
            }
            else
            {
                Remember(undo, previous);
                redo.Clear();
            }
        }

        position = edit.Position;
        var updateLayout = edit.Text != layout.Text || needsLayout;
        if (updateLayout)
            SetLayout(edit.Text);

        if (!readOnly && (updateLayout || textEdited) && !buffer.SequenceEqual(layout.Display))
        {
            data.DeleteChars(0, data.BufTextLen);
            data.InsertChars(0, layout.Display);
            data.CursorPos = layout.ToDisplay(position.Cursor);
            data.SelectionStart = layout.ToDisplay(position.Start);
            data.SelectionEnd = layout.ToDisplay(position.End);
        }

        return 0;
    }

    internal static (string Text, int Cursor) ApplyPasteCore(
        string text,
        int cursor,
        int selectionStart,
        int selectionEnd,
        string pasted,
        bool atomicNoteEscapes = false
    )
    {
        var state = ApplyPasteCore(
            Encoding.UTF8.GetBytes(NormalizeLineEndings(text)),
            new TextPosition(cursor, selectionStart, selectionEnd),
            pasted,
            atomicNoteEscapes
        );
        return (state.Text, state.Position.Cursor);
    }

    private static EditState ApplyPasteCore(
        ReadOnlySpan<byte> original,
        TextPosition selection,
        string pasted,
        bool atomicNoteEscapes
    )
    {
        var hasSelection = selection.Start != selection.End;
        var start = hasSelection ? Math.Min(selection.Start, selection.End) : selection.Cursor;
        var end = hasSelection ? Math.Max(selection.Start, selection.End) : selection.Cursor;
        if (atomicNoteEscapes)
            NoteEdit.TryExpandEscapeRange(original, ref start, ref end);
        var bytes = Encoding.UTF8.GetBytes(pasted);
        var caret = start + bytes.Length;
        return new EditState(Replace(original, start, end, bytes), new TextPosition(caret, caret, caret));
    }

    internal static (string Text, int Cursor) ApplyEditCore(
        string originalText,
        string editedText,
        int cursor,
        bool atomicNoteEscapes
    )
    {
        var normalized = NormalizeLineEndings(originalText);
        var bytes = Encoding.UTF8.GetBytes(normalized);
        var unwrapped = new Layout(normalized, bytes, bytes, []);
        var edit = ReadEditCore(
            unwrapped,
            Encoding.UTF8.GetBytes(NormalizeLineEndings(editedText)),
            new TextPosition(cursor, cursor, cursor),
            backspacePressed: false,
            deletePressed: false,
            atomicNoteEscapes
        );
        return (edit.Text, edit.Position.Cursor);
    }

    private EditState ReadEdit(ReadOnlySpan<byte> edited, TextPosition displayPosition) =>
        ReadEditCore(
            layout,
            edited,
            displayPosition,
            ImGui.IsKeyPressed(ImGuiKey.Backspace),
            ImGui.IsKeyPressed(ImGuiKey.Delete),
            atomicNoteEscapes
        );

    private static EditState ReadEditCore(
        Layout layout,
        ReadOnlySpan<byte> edited,
        TextPosition displayPosition,
        bool backspacePressed,
        bool deletePressed,
        bool atomicNoteEscapes
    )
    {
        var previous = layout.Display.AsSpan();
        var newEnd = displayPosition.Cursor;
        var oldEnd = previous.Length - (edited.Length - newEnd);

        // A normal input operation leaves the bytes after the cursor intact. This anchors an
        // inserted real newline correctly when it is next to an identical visual newline.
        if (oldEnd < 0 || !previous[oldEnd..].SequenceEqual(edited[newEnd..]))
        {
            var sharedStart = previous.CommonPrefixLength(edited);
            oldEnd = previous.Length;
            newEnd = edited.Length;
            while (oldEnd > sharedStart && newEnd > sharedStart && previous[oldEnd - 1] == edited[newEnd - 1])
            {
                oldEnd--;
                newEnd--;
            }
        }

        var start = previous[..oldEnd].CommonPrefixLength(edited[..newEnd]);
        var originalStart = layout.ToOriginal(start);
        var originalEnd = layout.ToOriginal(oldEnd);
        var inserted = edited[start..newEnd];

        if (inserted.IsEmpty && originalStart == originalEnd)
        {
            // At a visual boundary the native editor removes only the inserted newline.
            var original = layout.Original.AsSpan();
            if (originalStart > 0 && backspacePressed)
            {
                Rune.DecodeLastFromUtf8(original[..originalStart], out _, out var bytes);
                originalStart -= bytes;
            }
            else if (originalEnd < original.Length && deletePressed)
            {
                Rune.DecodeFromUtf8(original[originalEnd..], out _, out var bytes);
                originalEnd += bytes;
            }

            if (atomicNoteEscapes)
                NoteEdit.TryExpandEscapeRange(original, ref originalStart, ref originalEnd);

            var caret = new TextPosition(originalStart, originalStart, originalStart);
            return new EditState(Replace(original, originalStart, originalEnd, inserted), caret);
        }

        if (atomicNoteEscapes && NoteEdit.TryExpandEscapeRange(layout.Original, ref originalStart, ref originalEnd))
        {
            var caret = originalStart + inserted.Length;
            return new EditState(
                Replace(layout.Original, originalStart, originalEnd, inserted),
                new TextPosition(caret, caret, caret)
            );
        }

        var rawDelta = inserted.Length - (originalEnd - originalStart);
        int ToOriginal(int offset) =>
            offset <= start ? layout.ToOriginal(offset)
            : offset <= newEnd ? originalStart + offset - start
            : layout.ToOriginal(offset + oldEnd - newEnd) + rawDelta;
        var selection = new TextPosition(
            ToOriginal(displayPosition.Cursor),
            ToOriginal(displayPosition.Start),
            ToOriginal(displayPosition.End)
        );
        return new EditState(Replace(layout.Original, originalStart, originalEnd, inserted), selection);
    }

    private static string Replace(ReadOnlySpan<byte> original, int start, int end, ReadOnlySpan<byte> inserted)
    {
        var updated = new byte[original.Length - (end - start) + inserted.Length];
        original[..start].CopyTo(updated);
        inserted.CopyTo(updated.AsSpan(start));
        original[end..].CopyTo(updated.AsSpan(start + inserted.Length));
        return NormalizeLineEndings(Encoding.UTF8.GetString(updated));
    }

    private void SetLayout(string text)
    {
        var original = Encoding.UTF8.GetBytes(NormalizeLineEndings(text));
        var display = new byte[2 * original.Length];
        var breaks = new List<int>();
        var remaining = original.AsSpan();
        var written = 0;
        while (!remaining.IsEmpty)
        {
            var newline = remaining.IndexOf((byte)'\n');
            var line = newline < 0 ? remaining : remaining[..newline];
            while (!line.IsEmpty)
            {
                var take = Math.Clamp(ChatVisuals.FindUtf8WrapLength(font, fontScale, line, wrapWidth), 1, line.Length);
                // An over-wide first glyph still belongs to one complete UTF-8 sequence.
                while (take < line.Length && (line[take] & 0xC0) == 0x80)
                    take++;

                line[..take].CopyTo(display.AsSpan(written));
                written += take;
                line = line[take..];
                if (!line.IsEmpty)
                {
                    breaks.Add(written);
                    display[written++] = (byte)'\n';
                }
            }

            if (newline < 0)
                break;

            display[written++] = (byte)'\n';
            remaining = remaining[(newline + 1)..];
        }

        layout = new Layout(text, original, display[..written], [.. breaks]);
        needsLayout = false;
    }

    private static void Remember(List<EditState> history, EditState state)
    {
        if (history.Count == UndoLimit)
            history.RemoveAt(0);
        history.Add(state);
    }

    private sealed record Layout(string Text, byte[] Original, byte[] Display, int[] Breaks)
    {
        public int ToOriginal(int offset)
        {
            offset = Math.Clamp(offset, 0, Display.Length);
            var index = Array.BinarySearch(Breaks, offset);
            return offset - (index >= 0 ? index : ~index);
        }

        public int ToDisplay(int offset)
        {
            foreach (var lineBreak in Breaks)
            {
                if (lineBreak > offset)
                    break;
                offset++;
            }

            return offset;
        }
    }

    private readonly record struct TextPosition(int Cursor, int Start, int End)
    {
        public TextPosition ToOriginal(Layout layout) =>
            new(layout.ToOriginal(Cursor), layout.ToOriginal(Start), layout.ToOriginal(End));
    }

    private readonly record struct EditState(string Text, TextPosition Position);
}
