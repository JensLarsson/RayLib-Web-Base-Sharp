namespace Engine;

/// <summary>What a key press asks of a text field as a whole, rather than of its text.</summary>
[Flags]
public enum TextCommand
{
    None = 0,
    /// <summary>Enter, or the on-screen keyboard's Done, Go, Send or Search key.</summary>
    Submit = 1,
    /// <summary>Tab: on to the next field.</summary>
    Next = 2,
    /// <summary>Shift+Tab: back to the field before.</summary>
    Previous = 4,
}

/// <summary>A button of a text field's menu, the bubble a long press opens.</summary>
public enum TextMenuAction { Cut, Copy, Paste, SelectAll }

/// <summary>
/// The platform's side of text fields: where typed text comes from (the keyboard, input methods for accents and
/// Japanese, autocorrect, autofill), the clipboard, and on phones the on-screen keyboard. Every
/// <see cref="TextField"/> is given the same one in its constructor, and it knows which field has the keyboard:
/// at most one at a time. The desktop reads raylib's keyboard and clipboard (DesktopTextInput). The browser puts
/// a real but invisible input element on the page for each field (BrowserTextInput), because a phone opens its
/// keyboard only for a focused input element, and input methods, autofill and the clipboard only work in one.
/// </summary>
public interface ITextInput
{
    /// <summary>
    /// A field has the keyboard, or had it when this frame began. Games leave their own key shortcuts alone
    /// meanwhile, so that neither typing nor the Enter or Escape that ends it sets one off.
    /// </summary>
    bool HasFocus { get; }

    /// <summary>
    /// How much of the bottom of the screen the on-screen keyboard covers, in dp; 0 without one. Move the field
    /// being typed into above it.
    /// </summary>
    float KeyboardInset { get; }

    /// <summary>Shift is held: a click extends the selection instead of moving the caret.</summary>
    bool ShiftDown { get; }

    bool IsFocused(TextField field);

    /// <summary>Gives <paramref name="field"/> the keyboard, taking it from the field that had it.</summary>
    void Focus(TextField field);

    /// <summary>Takes the keyboard from <paramref name="field"/>, if it has it.</summary>
    void Blur(TextField field);

    /// <summary>
    /// Once per frame for every field, first: brings what was typed into it since the last frame into its editor,
    /// and returns the keys that act on the field as a whole. Only the focused field gets typing; autofill may
    /// fill any field.
    /// </summary>
    TextCommand Read(TextField field);

    /// <summary>
    /// Once per frame for every field, last: where it is (the part of its box a press goes to), its text and
    /// selection as they stand, and the buttons of its menu while that is open. The page needs these ready for
    /// the next tap: a tap on a field has to open the phone's keyboard, and a tap on Paste has to reach the
    /// clipboard, while the tap is still going on.
    /// </summary>
    void Show(TextField field, Rectangle bounds, IReadOnlyList<(TextMenuAction Action, Rectangle Bounds)> menu);

    /// <summary>Carries out a menu button that uses the clipboard: Cut, Copy or Paste.</summary>
    void Clipboard(TextField field, TextMenuAction action);
}
