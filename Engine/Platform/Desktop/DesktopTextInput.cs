using System.Text;

namespace Engine;

/// <summary>
/// Text fields on the desktop: typing comes from raylib's keyboard, as characters (which the operating system has
/// already put through the keyboard layout, dead keys and AltGr) and as editing keys, and the clipboard is
/// the system's. The keys are the system's too: Ctrl (Cmd on a Mac) with A, C, X, V, Z and Y, the arrows,
/// Ctrl+arrows by word (Option on a Mac), Home and End, Backspace and Delete, and the older Ctrl+Insert,
/// Shift+Insert and Shift+Delete. Over a field the mouse pointer becomes a text cursor, unless the game hides it.
/// </summary>
public sealed class DesktopTextInput : ITextInput
{
    private static readonly bool Mac = OperatingSystem.IsMacOS();

    private readonly Dictionary<TextField, Rectangle> _shown = new();   // where each field shown this frame takes presses
    private TextField? _focused;
    private bool _fresh, _heldAtStart, _ibeam;

    public bool HasFocus => _focused != null || _heldAtStart;

    public float KeyboardInset => 0;

    public bool ShiftDown => IsKeyDown(KeyboardKey.LeftShift) || IsKeyDown(KeyboardKey.RightShift);

    public bool IsFocused(TextField field) => _focused == field;

    public void Focus(TextField field)
    {
        if (_focused == field) return;
        _focused = field;
        _fresh = true;
        while (GetCharPressed() != 0) { }   // what was typed before belongs to no field
    }

    public void Blur(TextField field)
    {
        if (_focused == field) _focused = null;
    }

    public TextCommand Read(TextField field)
    {
        if (field != _focused) return TextCommand.None;
        var editor = field.Editor;
        bool editable = !field.Options.ReadOnly;
        bool shift = ShiftDown;
        bool ctrl = IsKeyDown(KeyboardKey.LeftControl) || IsKeyDown(KeyboardKey.RightControl);
        bool alt = IsKeyDown(KeyboardKey.LeftAlt) || IsKeyDown(KeyboardKey.RightAlt);
        bool super = IsKeyDown(KeyboardKey.LeftSuper) || IsKeyDown(KeyboardKey.RightSuper);
        // The key for shortcuts: Cmd on a Mac, Ctrl elsewhere, but not with Alt: Ctrl+Alt is AltGr on Windows,
        // which types characters such as @ and € on many European keyboards.
        bool command = Mac ? super : ctrl && !alt;
        var unit = Mac && super ? TextUnit.All : (Mac ? alt : command) ? TextUnit.Word : TextUnit.Character;

        for (int c = GetCharPressed(); c != 0; c = GetCharPressed())
        {
            if (editable && !command && Rune.IsValid(c)) editor.Insert(new Rune(c).ToString());
        }

        if (Pressed(KeyboardKey.Left)) editor.Move(-1, unit, shift);
        if (Pressed(KeyboardKey.Right)) editor.Move(1, unit, shift);
        if (Pressed(KeyboardKey.Home)) editor.Move(-1, TextUnit.All, shift);
        if (Pressed(KeyboardKey.End)) editor.Move(1, TextUnit.All, shift);
        // Up and Down go a line at a time in a field that wraps, and to the start or the end in one of a single line.
        if (Pressed(KeyboardKey.Up)) field.MoveLine(-1, shift);
        if (Pressed(KeyboardKey.Down)) field.MoveLine(1, shift);
        if (editable && Pressed(KeyboardKey.Backspace)) editor.DeleteBackward(unit);
        if (shift && !command && editor.HasSelection && IsKeyPressed(KeyboardKey.Delete)) Clipboard(field, TextMenuAction.Cut);
        else if (editable && Pressed(KeyboardKey.Delete)) editor.DeleteForward(unit);

        if (command && IsKeyPressed(KeyboardKey.A)) editor.SelectAll();
        if (command && IsKeyPressed(KeyboardKey.C) || ctrl && IsKeyPressed(KeyboardKey.Insert)) Clipboard(field, TextMenuAction.Copy);
        if (command && IsKeyPressed(KeyboardKey.X)) Clipboard(field, TextMenuAction.Cut);
        if (command && Pressed(KeyboardKey.V) || shift && Pressed(KeyboardKey.Insert)) Clipboard(field, TextMenuAction.Paste);
        if (editable && command && Pressed(KeyboardKey.Z))
        {
            if (shift) editor.Redo();
            else editor.Undo();
        }
        if (editable && command && !Mac && Pressed(KeyboardKey.Y)) editor.Redo();

        var commands = TextCommand.None;
        if (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.KpEnter)) commands |= TextCommand.Submit;
        if (IsKeyPressed(KeyboardKey.Tab)) commands |= shift ? TextCommand.Previous : TextCommand.Next;
        if (IsKeyPressed(KeyboardKey.Escape)) Blur(field);
        return commands;
    }

    public void Show(TextField field, Rectangle bounds, IReadOnlyList<(TextMenuAction Action, Rectangle Bounds)> menu) => _shown[field] = bounds;

    public void Clipboard(TextField field, TextMenuAction action)
    {
        var editor = field.Editor;
        bool editable = !field.Options.ReadOnly;
        // A password is never copied out of its field.
        switch (action)
        {
            case TextMenuAction.Copy when editor.HasSelection && !field.Masked:
                SetClipboardText(editor.SelectedText);
                break;
            case TextMenuAction.Cut when editor.HasSelection && !field.Masked && editable:
                SetClipboardText(editor.Cut());
                break;
            case TextMenuAction.Paste when editable:
                editor.Insert(GetClipboardText_() ?? "");
                break;
        }
    }

    /// <summary>
    /// After every frame: a field that was not shown this frame, and was not just given the keyboard, loses it,
    /// so a field that went away with its scene doesn't keep it. Sets the mouse pointer for the next frame.
    /// </summary>
    internal void EndFrame()
    {
        if (_focused != null && !_fresh && !_shown.ContainsKey(_focused)) _focused = null;
        _fresh = false;
        _heldAtStart = _focused != null;

        bool ibeam = !IsCursorHidden() && _shown.Any(s => s.Key.Enabled && CheckCollisionPointRec(Controls.Pointer, s.Value));
        if (ibeam != _ibeam) SetMouseCursor(ibeam ? MouseCursor.IBeam : MouseCursor.Default);
        _ibeam = ibeam;
        _shown.Clear();
    }

    /// <summary>Pressed this frame, or held long enough to repeat.</summary>
    private static bool Pressed(KeyboardKey key) => IsKeyPressed(key) || IsKeyPressedRepeat(key);
}
