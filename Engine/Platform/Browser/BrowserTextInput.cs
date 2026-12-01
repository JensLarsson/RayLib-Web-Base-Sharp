using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Text;

namespace Engine;

/// <summary>
/// Text fields in the browser. The editing is the game's, as on the desktop, but the typing comes through a real
/// input element on the page for each field shown, invisible and laid over the field (textinput.js), because
/// only a focused input element opens a phone's keyboard, and only one gets input methods (accents, Japanese,
/// the phone's autocorrect and suggestions), autofill and password managers, and the browser's own clipboard
/// keys. What changes in the element comes back here and goes into the field's editor; what the game changes
/// (a click that moves the caret, undo) goes out to the element. The page also stops raylib's keyboard from
/// seeing keys meant for a field, and carries out the menu's Cut, Copy and Paste while the tap on them is still
/// going on, as browsers require.
/// </summary>
public sealed partial class BrowserTextInput : ITextInput
{
    // What the page reports besides typing: the field-wide commands, plus undo and redo, which the game does.
    private const int Undo = 16, Redo = 32;

    private static BrowserTextInput? _current;

    private readonly Dictionary<TextField, Proxy> _proxies = new();
    private readonly Dictionary<int, Proxy> _byId = new();
    private int _nextId = 1;
    private TextField? _focused;
    /// <summary>The element the page has focused, as far as it has said or been told; 0 for none.</summary>
    private int _pageFocus;
    private bool _fresh, _heldAtStart, _shift;
    private float _inset;

    internal BrowserTextInput()
    {
        _current = this;
    }

    public bool HasFocus => _focused != null || _heldAtStart;

    public float KeyboardInset => _inset;

    public bool ShiftDown => _shift;

    public bool IsFocused(TextField field) => _focused == field;

    public void Focus(TextField field)
    {
        if (_focused == field) return;
        _focused = field;
        _fresh = true;
    }

    public void Blur(TextField field)
    {
        if (_focused == field) _focused = null;
    }

    public TextCommand Read(TextField field)
    {
        if (!_proxies.TryGetValue(field, out var p) || p.Events.Count == 0) return TextCommand.None;
        var editor = field.Editor;
        var commands = TextCommand.None;
        foreach (var e in p.Events)
        {
            if (e.Value is string value)
            {
                // Whatever the field turned away (past its length, filtered out) has to be taken out of the element too.
                if (editor.Adopt(value, e.Start, e.End, e.Backward, e.Composition)) p.Synced = editor.Revision;
            }
            else if (e.Command == Undo) { if (!field.Options.ReadOnly) editor.Undo(); }
            else if (e.Command == Redo) { if (!field.Options.ReadOnly) editor.Redo(); }
            else commands |= (TextCommand)e.Command;
        }
        p.Events.Clear();
        return commands;
    }

    public void Show(TextField field, Rectangle bounds, IReadOnlyList<(TextMenuAction Action, Rectangle Bounds)> menu)
    {
        if (!_proxies.TryGetValue(field, out var p))
        {
            p = new Proxy(_nextId++, field);
            _proxies[field] = p;
            _byId[p.Id] = p;
            Add(p.Id);
        }
        p.Shown = true;

        var look = (field.Masked, field.Enabled);
        if (p.Look != look)
        {
            Configure(p.Id, Attributes(field));
            p.Look = look;
        }
        if (p.Bounds is not Rectangle b || b.X != bounds.X || b.Y != bounds.Y || b.Width != bounds.Width || b.Height != bounds.Height)
        {
            Place(p.Id, bounds.X, bounds.Y, bounds.Width, bounds.Height);
            p.Bounds = bounds;
        }
        var editor = field.Editor;
        if (editor.Revision != p.Synced)
        {
            SetState(p.Id, editor.Text, editor.SelectionStart, editor.SelectionEnd, editor.Caret < editor.Anchor);
            p.Synced = editor.Revision;
        }
        string actions = Actions(menu);
        if (actions != p.Actions)
        {
            SetActions(p.Id, actions);
            p.Actions = actions;
        }
    }

    /// <summary>Nothing to do: the page has done it already, during the tap on the button.</summary>
    public void Clipboard(TextField field, TextMenuAction action) { }

    /// <summary>
    /// After every frame: takes the elements of fields that were not shown off the page, and gives the page's
    /// focus to the field that has the keyboard, or takes it away.
    /// </summary>
    internal void EndFrame()
    {
        List<Proxy>? gone = null;
        foreach (var p in _proxies.Values)
        {
            if (!p.Shown) (gone ??= new()).Add(p);
            p.Shown = false;
        }
        if (gone != null)
        {
            foreach (var p in gone)
            {
                Remove(p.Id);
                _proxies.Remove(p.Field);
                _byId.Remove(p.Id);
                if (_pageFocus == p.Id) _pageFocus = 0;
                if (_focused == p.Field && !_fresh) _focused = null;
            }
        }

        int want = _focused != null && _proxies.TryGetValue(_focused, out var focused) ? focused.Id : 0;
        if (want != _pageFocus)
        {
            if (want != 0) FocusElement(want);
            else BlurElement(_pageFocus);
            _pageFocus = want;
        }
        _fresh = false;
        _heldAtStart = _focused != null;
    }

    /// <summary>The element's attributes, which tell the phone's keyboard, autofill and screen readers what the field is for.</summary>
    private static string Attributes(TextField field)
    {
        var o = field.Options;
        string autocomplete = o.AutoComplete ?? o.Kind switch
        {
            TextKind.Email => "email",
            TextKind.Password => "current-password",
            TextKind.Phone => "tel",
            TextKind.Url => "url",
            _ => "off",
        };
        bool correct = o.Autocorrect ?? o.Kind == TextKind.Text;
        // Written by hand (JsonText), as .NET's JSON writer would bring its library into the download for this alone.
        return JsonText.Object(
            // Kept a text element for email, numbers and the rest: only text and password elements let a script set the selection.
            ("type", JsonText.Quote(field.Masked ? "password" : "text")),
            ("inputMode", JsonText.Quote(o.Kind switch
            {
                TextKind.Email => "email",
                TextKind.Number => "decimal",
                TextKind.Phone => "tel",
                TextKind.Url => "url",
                TextKind.Search => "search",
                _ => "text",
            })),
            ("autocomplete", JsonText.Quote(autocomplete)),
            ("name", JsonText.Quote(autocomplete != "off" ? autocomplete : o.Kind.ToString().ToLowerInvariant())),
            ("enterKeyHint", JsonText.Quote(o.Enter.ToString().ToLowerInvariant())),
            ("autocapitalize", JsonText.Quote((o.Capitals ?? (o.Kind == TextKind.Text ? Capitals.Sentences : Capitals.None)) switch
            {
                Capitals.Sentences => "sentences",
                Capitals.Words => "words",
                Capitals.All => "characters",
                _ => "none",
            })),
            ("autocorrect", JsonText.Quote(correct ? "on" : "off")),
            ("spellcheck", JsonText.Bool(correct)),
            ("label", JsonText.Quote(o.Label.Length > 0 ? o.Label : o.Placeholder)),
            ("readOnly", JsonText.Bool(o.ReadOnly)),
            ("disabled", JsonText.Bool(!field.Enabled)));
    }

    /// <summary>The menu's buttons, as the page reads them: "Copy x y width height", joined by |; empty when it is closed.</summary>
    private static string Actions(IReadOnlyList<(TextMenuAction Action, Rectangle Bounds)> menu)
    {
        if (menu.Count == 0) return "";
        var s = new StringBuilder();
        foreach (var (action, r) in menu)
        {
            if (s.Length > 0) s.Append('|');
            s.Append(CultureInfo.InvariantCulture, $"{action} {r.X} {r.Y} {r.Width} {r.Height}");
        }
        return s.ToString();
    }

    // ---- the page: textinput.js ----------------------------------------------------------------

    [JSImport("add", "textinput")]
    private static partial void Add(int id);

    [JSImport("configure", "textinput")]
    private static partial void Configure(int id, string attributes);

    [JSImport("remove", "textinput")]
    private static partial void Remove(int id);

    /// <summary>The field's box, in dp from the canvas's top left: CSS pixels.</summary>
    [JSImport("place", "textinput")]
    private static partial void Place(int id, double x, double y, double width, double height);

    [JSImport("setState", "textinput")]
    private static partial void SetState(int id, string value, int start, int end, bool backward);

    [JSImport("focus", "textinput")]
    private static partial void FocusElement(int id);

    [JSImport("blur", "textinput")]
    private static partial void BlurElement(int id);

    [JSImport("setActions", "textinput")]
    private static partial void SetActions(int id, string actions);

    /// <summary>The element's text and selection changed: typed, deleted, pasted, autofilled, or being composed.</summary>
    /// <param name="compositionStart">Where the text an input method is still composing starts; -1 when there is none.</param>
    [JSExport]
    internal static void OnState(int id, string value, int start, int end, bool backward, int compositionStart, int compositionEnd)
    {
        var composition = compositionStart >= 0 ? (compositionStart, Math.Max(compositionStart, compositionEnd)) : ((int, int)?)null;
        if (_current?._byId.TryGetValue(id, out var p) == true) p.Events.Add(new PageEvent(0, value, start, end, backward, composition));
    }

    /// <summary>A key that acts on the field as a whole (<see cref="TextCommand"/>), or undo (16) or redo (32).</summary>
    [JSExport]
    internal static void OnCommand(int id, int command)
    {
        if (_current?._byId.TryGetValue(id, out var p) == true) p.Events.Add(new PageEvent(command, null, 0, 0, false, null));
    }

    /// <summary>The page focused an element itself: a press on its field, or the window came back to the front.</summary>
    [JSExport]
    internal static void OnFocus(int id)
    {
        if (_current is not { } input || !input._byId.TryGetValue(id, out var p)) return;
        input._focused = p.Field;
        input._pageFocus = id;
    }

    /// <summary>The page took the focus from an element: Escape, or the phone's keyboard closed.</summary>
    [JSExport]
    internal static void OnBlur(int id)
    {
        if (_current is not { } input || !input._byId.TryGetValue(id, out var p)) return;
        if (input._pageFocus == id) input._pageFocus = 0;
        if (input._focused == p.Field) input._focused = null;
    }

    /// <summary>Whether Shift was held at the latest press, for Shift+click: raylib doesn't see keys while a field has them.</summary>
    [JSExport]
    internal static void OnShift(bool down)
    {
        if (_current != null) _current._shift = down;
    }

    /// <summary>How much of the window the on-screen keyboard covers, in CSS pixels.</summary>
    [JSExport]
    internal static void OnKeyboard(double inset)
    {
        if (_current != null) _current._inset = (float)inset;
    }

    /// <param name="Command">0 for a change of text or selection, else what <see cref="OnCommand"/> reported.</param>
    private readonly record struct PageEvent(int Command, string? Value, int Start, int End, bool Backward, (int Start, int End)? Composition);

    /// <summary>A field's element on the page, and what this side last sent it.</summary>
    private sealed class Proxy(int id, TextField field)
    {
        public int Id { get; } = id;
        public TextField Field { get; } = field;
        public List<PageEvent> Events { get; } = new();
        public bool Shown;
        public (bool Masked, bool Enabled)? Look;
        public Rectangle? Bounds;
        /// <summary>The editor's revision the element shows; -1 until it has been sent.</summary>
        public int Synced = -1;
        public string Actions = "";
    }
}
