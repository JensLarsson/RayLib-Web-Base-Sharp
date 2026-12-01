namespace Engine;

/// <summary>What happened to a text field in a frame.</summary>
/// <param name="Changed">Its text changed.</param>
/// <param name="Submitted">Enter was pressed in it.</param>
/// <param name="Tab">Tab (1) or Shift+Tab (-1) was pressed in it; 0 otherwise.</param>
public readonly record struct TextFieldEvents(bool Changed, bool Submitted, int Tab, bool GotFocus, bool LostFocus);

/// <summary>
/// A text field of one line, or of a paragraph wrapped over several (<see cref="TextFieldOptions.Wrap"/>), for
/// scenes that update and draw separately. The editing is all here, the same on every platform: the caret and the
/// selection, which follow the pointer (click, drag, double click for a word, triple click for everything,
/// Shift+click to extend, a long press for the Cut, Copy, Paste menu), the text that scrolls to keep the caret in
/// view, password dots, and undo. Typing, input methods, the clipboard and the on-screen keyboard come through the
/// platform's <see cref="ITextInput"/>, given in the constructor.
/// <para>
/// <see cref="Update"/> places the field and reads the pointer and the keyboard; <see cref="Draw"/> then
/// draws its content, the text, selection and caret, inside the box the game has drawn. Ask fields in the same
/// order every frame, as other controls are asked (see <see cref="Controls"/>).
/// </para>
/// </summary>
public sealed class TextField
{
    /// <summary>Seconds within which clicks count as a double or triple click.</summary>
    private const double MultiClick = 0.4;
    /// <summary>How far, in dp, the clicks of a double click may lie apart.</summary>
    private const float ClickSlop = 6;
    /// <summary>Seconds a press has to stay put to open the menu.</summary>
    private const double LongPress = 0.5;
    /// <summary>How far, in dp, a press can move before it is a drag rather than a long press.</summary>
    private const float DragSlop = 8;
    /// <summary>The caret's blink: on, then off, for half of this each.</summary>
    private const double Blink = 1.0;

    private static readonly TextMenuAction[] MenuOrder = { TextMenuAction.Cut, TextMenuAction.Copy, TextMenuAction.Paste, TextMenuAction.SelectAll };

    private readonly ITextInput _input;
    private readonly TextFieldLook _look;
    private readonly List<(TextMenuAction Action, Rectangle Bounds)> _menu = new();

    private static readonly int[] OneLine = { 0 };

    // Where each place the caret can be lies, from the start of the text as if it were all one line, and the places
    // each line starts at, for the text as last laid out.
    private float[] _xs = { 0 };
    private int[] _lineStarts = OneLine;
    private string? _laidOut;
    private bool _laidOutMasked;
    private float _laidOutDensity, _laidOutWidth = -1;
    private float _scroll, _scrollY;
    private float _trailing;

    private string _lastText = "";
    private int _lastRevision = -1;
    private double _caretMoved;
    private bool _wasFocused;

    // The pointer: a press on the field, and the clicks before it.
    private bool _pressing, _pressMoved, _longPressed;
    private Vector2 _pressAt;
    private double _pressTime, _lastClickTime = double.NegativeInfinity;
    private Vector2 _lastClickAt;
    private int _clicks;
    private (int Start, int End)? _wordDrag;
    /// <summary>Where a press inside the selection puts the caret if it lifts without moving or lasting.</summary>
    private int? _collapseTo;
    private bool _menuOpen;
    /// <summary>The menu button being held down this frame, drawn sunk; null for none.</summary>
    private TextMenuAction? _heldAction;

    /// <param name="input">The platform's keyboard and clipboard; the same one for every field.</param>
    /// <param name="look">The font and colours of the content.</param>
    public TextField(ITextInput input, TextFieldLook look, TextFieldOptions? options = null)
    {
        _input = input;
        _look = look;
        Options = options ?? new TextFieldOptions();
        Editor = new TextEditor { MaxLength = Options.MaxLength, Filter = Options.EffectiveFilter };
    }

    public TextFieldOptions Options { get; }

    /// <summary>The text, the selection and every edit on them.</summary>
    public TextEditor Editor { get; }

    /// <summary>The text. Setting it replaces it as the game's, not as typed: the caret goes to the end and undo starts over.</summary>
    public string Text
    {
        get => Editor.Text;
        set
        {
            Editor.SetText(value);
            _lastText = Editor.Text;   // the game's own change is not news to it
        }
    }

    /// <summary>A disabled field is drawn dimmed and can't be focused, typed into or selected.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Shows a password's text instead of dots, for an eye button next to it.</summary>
    public bool Reveal { get; set; }

    /// <summary>Drawn as dots: a password that isn't revealed.</summary>
    public bool Masked => Options.Kind == TextKind.Password && !Reveal;

    public bool Focused => _input.IsFocused(this);

    /// <summary>Where the field was placed this frame: its whole box.</summary>
    public Rectangle Bounds { get; private set; }

    /// <summary>What happened this frame, as <see cref="Update"/> returned it.</summary>
    public TextFieldEvents Events { get; private set; }

    /// <summary>The menu's outline while it is open. Controls under it don't fire through it (see <see cref="Controls.Claim"/>).</summary>
    public Rectangle? MenuBounds { get; private set; }

    /// <summary>Gives the field the keyboard. On a phone the keyboard itself only opens for a tap on the field.</summary>
    public void Focus()
    {
        if (Enabled) _input.Focus(this);
    }

    public void Blur() => _input.Blur(this);

    /// <summary>How tall a box has to be to show <paramref name="lines"/> lines of a field that wraps.</summary>
    public float HeightFor(int lines) => lines * LineStep + 2 * PadY;

    /// <summary>
    /// Up or Down: in a field that wraps, the caret to the line above or below, as near the same place across as
    /// that line allows, or from the first line to the start and from the last to the end; in a field of one line,
    /// to the start or the end. <paramref name="extend"/> (Shift) takes the selection along.
    /// </summary>
    public void MoveLine(int by, bool extend)
    {
        LayOut();
        int k = Place(Editor.Caret), from = LineOf(k), line = from + Math.Sign(by);
        if (!Wraps || line < 0 || line >= _lineStarts.Length)
        {
            Editor.Move(Math.Sign(by), TextUnit.All, extend);
            return;
        }
        int to = Editor.Breaks[Nearest(line, _xs[k] - _xs[_lineStarts[from]])];
        Editor.Select(extend ? Editor.Anchor : to, to);
    }

    /// <summary>
    /// Places the field at <paramref name="bounds"/> for this frame and reads the keyboard and the pointer.
    /// <paramref name="trailing"/> keeps that many dp at the right end of the box for a button of the game's own,
    /// such as one that shows the password or clears the field: the text stays clear of it, and a press on it is
    /// the button's, which neither moves the caret nor takes the keyboard away.
    /// </summary>
    public TextFieldEvents Update(Rectangle bounds, float trailing = 0)
    {
        Bounds = bounds;
        _trailing = Math.Clamp(trailing, 0, bounds.Width);
        if (!Enabled && Focused) _input.Blur(this);
        var commands = _input.Read(this);

        UpdatePointer();
        LayOut();
        UpdateMenu();

        bool focused = Focused;
        if (!focused) _menuOpen = false;
        bool changed = Editor.Text != _lastText;
        if (changed) _menuOpen = false;   // typing closes the menu
        if (Editor.Revision != _lastRevision || (focused && !_wasFocused))
        {
            _caretMoved = GetTime();   // the caret shows at once, and holds still while it is being moved
            _lastRevision = Editor.Revision;
        }
        _lastText = Editor.Text;
        if (focused) KeepCaretInView();
        _input.Show(this, TextArea, _menuOpen ? _menu : Array.Empty<(TextMenuAction, Rectangle)>());

        Events = new TextFieldEvents(
            Changed: changed,
            Submitted: commands.HasFlag(TextCommand.Submit),
            Tab: commands.HasFlag(TextCommand.Next) ? 1 : commands.HasFlag(TextCommand.Previous) ? -1 : 0,
            GotFocus: focused && !_wasFocused,
            LostFocus: !focused && _wasFocused);
        _wasFocused = focused;
        return Events;
    }

    /// <summary>Draws the content inside the box placed at <see cref="Update"/>: text or placeholder, selection, caret, and the menu.</summary>
    public void Draw()
    {
        LayOut();   // the game may have set the text since Update
        var content = Content;
        float lineH = Engine.Text.Height(_look.Size);
        float x0 = content.X - _scroll;
        bool focused = Focused;

        // Clipped to the box, a little wider than the text so a caret at either end still shows.
        Screen.BeginScissorMode(new Rectangle(content.X - 2, Bounds.Y, content.Width + 4, Bounds.Height));
        if (Editor.Text.Length == 0)
        {
            if (Options.Placeholder.Length > 0 && Wraps)
                Engine.Text.Paragraph(_look.Face, _look.Size, Options.Placeholder, content.X, Bounds.Y + PadY, content.Width, _look.Placeholder, lineHeight: _look.LineHeight);
            else if (Options.Placeholder.Length > 0) Engine.Text.Draw(_look.Face, _look.Size, Options.Placeholder, content.X, LineTop(0), _look.Placeholder);
        }
        else
        {
            var color = Enabled ? _look.Text : _look.Disabled;
            // Line by line, each from where it starts; a field of one line is one line, of the whole text.
            for (int line = 0; line < _lineStarts.Length; line++)
            {
                int first = _lineStarts[line], end = LineEnd(line);
                float top = LineTop(line), x = x0 - _xs[first];
                if (focused && Editor.HasSelection && Span(Editor.SelectionStart, Editor.SelectionEnd, first, end) is (float a, float b))
                    DrawRectangleRec(new Rectangle(x + a, top - 2, b - a, lineH + 4), _look.Selection);
                if (Masked) DrawDots(x0, top + lineH / 2, color);
                else Engine.Text.Draw(_look.Face, _look.Size, Editor.Text[Editor.Breaks[first]..Editor.Breaks[end]], x0, top, color);
                if (Editor.Composition is (int cs, int ce) && Span(cs, ce, first, end) is (float u, float v))
                    DrawRectangleRec(new Rectangle(x + u, top + lineH + 1, v - u, 1.5f), color);
            }
        }
        if (focused && !Editor.HasSelection && (GetTime() - _caretMoved) % Blink < Blink / 2)
        {
            float x = MathF.Round((x0 + X(Editor.Caret)) * Screen.Density) / Screen.Density, top = LineTop(LineOf(Place(Editor.Caret)));
            DrawRectangleRec(new Rectangle(x - 0.75f, top - lineH * 0.1f, 1.5f, lineH * 1.2f), _look.Caret);
        }
        EndScissorMode();

        if (_menuOpen) DrawMenu();
    }

    // ---- pointer --------------------------------------------------------------------------

    private void UpdatePointer()
    {
        bool over = CheckCollisionPointRec(Controls.Pointer, TextArea);
        bool held = Enabled ? Controls.Drag(TextArea, out bool hover) : Controls.Drag(false, out hover);
        double now = GetTime();
        var at = Controls.Pointer;

        if (Controls.Pressed && hover)
        {
            bool wasFocused = _wasFocused;
            _input.Focus(this);
            bool again = now - _lastClickTime < MultiClick && Vector2.Distance(at, _lastClickAt) < ClickSlop;
            _clicks = again ? _clicks % 3 + 1 : 1;
            _lastClickTime = now;
            _lastClickAt = at;
            _wordDrag = null;
            _collapseTo = null;
            int i = IndexAt(at);
            switch (_clicks)
            {
                case 1 when wasFocused && _input.ShiftDown: Editor.Select(Editor.Anchor, i); break;
                // Inside the selection, it stays until the press lifts: a long press there opens the menu for it.
                case 1 when wasFocused && i > Editor.SelectionStart && i < Editor.SelectionEnd: _collapseTo = i; break;
                case 1: Editor.Select(i, i); break;
                case 2:
                    Editor.SelectWord(i);
                    _wordDrag = (Editor.SelectionStart, Editor.SelectionEnd);
                    break;
                default: Editor.SelectAll(); break;
            }
            _pressing = true;
            _pressMoved = _longPressed = false;
            _pressAt = at;
            _pressTime = now;
            _menuOpen = false;
        }
        else if (held && _pressing)
        {
            if (Vector2.Distance(at, _pressAt) > DragSlop) _pressMoved = true;
            if (!_pressMoved && !_longPressed && now - _pressTime >= LongPress)
            {
                // A long press: the word under it is selected (unless it is in the selection already), and the menu opens.
                _longPressed = true;
                int i = IndexAt(_pressAt);
                if (_collapseTo == null) Editor.SelectWord(i);
                _collapseTo = null;
                _menuOpen = true;
            }
            if (_pressMoved && _clicks < 3)
            {
                if (_collapseTo is int from) Editor.Select(from, from);   // a drag from inside the selection starts a new one
                _collapseTo = null;
                int i = IndexAt(at);
                if (_wordDrag is (int ws, int we))
                {
                    // A double click and drag selects whole words.
                    var (s, e) = Editor.WordAt(i);
                    if (s < ws) Editor.Select(we, s);
                    else Editor.Select(ws, Math.Max(e, we));
                }
                else Editor.Select(Editor.Anchor, i);
            }
        }
        if (!Controls.Down)
        {
            if (_pressing && _collapseTo is int c) Editor.Select(c, c);
            _collapseTo = null;
            _pressing = false;
        }

        // A press anywhere else takes the keyboard away, except on the menu or the game's button in the box: on
        // another control, on the page around the field, or on something drawn over it.
        bool kept = (MenuBounds is Rectangle m && CheckCollisionPointRec(at, m)) || (!over && CheckCollisionPointRec(at, Bounds));
        if (Controls.Pressed && !hover && Focused && !kept) _input.Blur(this);
    }

    /// <summary>The place for the caret nearest <paramref name="at"/>: on the line it is level with, the nearest across.</summary>
    private int IndexAt(Vector2 at)
    {
        LayOut();
        float lineH = Engine.Text.Height(_look.Size);
        int line = Wraps ? Math.Clamp((int)MathF.Floor((at.Y - LineTop(0) + (LineStep - lineH) / 2) / LineStep), 0, _lineStarts.Length - 1) : 0;
        return Editor.Breaks[Nearest(line, at.X - Content.X + _scroll)];
    }

    /// <summary>
    /// The place on <paramref name="line"/> nearest <paramref name="x"/> across it. A line that wraps ends before the
    /// space it wraps at, as the place after it is the next line's start.
    /// </summary>
    private int Nearest(int line, float x)
    {
        int first = _lineStarts[line], last = line + 1 < _lineStarts.Length ? LineEnd(line) - 1 : LineEnd(line);
        float rel = x + _xs[first];
        int k = first;
        while (k < last && rel > (_xs[k] + _xs[k + 1]) / 2) k++;
        return k;
    }

    // ---- menu -----------------------------------------------------------------------------

    /// <summary>Lays out the menu's buttons over the selection, and fires the one tapped.</summary>
    private void UpdateMenu()
    {
        var shown = MenuBounds;   // as last frame drew it, and claimed it for this one
        _menu.Clear();
        MenuBounds = null;
        bool open = _menuOpen && Focused;
        if (open)
        {
            bool canCopy = Editor.HasSelection && !Masked;
            bool editable = !Options.ReadOnly;
            foreach (var action in MenuOrder)
            {
                bool offered = action switch
                {
                    TextMenuAction.Cut => canCopy && editable,
                    TextMenuAction.Copy => canCopy,
                    TextMenuAction.Paste => editable,
                    _ => Editor.Text.Length > 0 && (Editor.SelectionStart > 0 || Editor.SelectionEnd < Editor.Text.Length),
                };
                if (offered) _menu.Add((action, default));
            }
            if (_menu.Count == 0) open = _menuOpen = false;
        }
        if (open) PlaceMenu();

        // Every button is asked every frame, open or not, so the controls after the field keep their order. They
        // are asked uncovered when the cover is the menu's own claim, which is for the controls beneath it.
        _heldAction = null;
        bool covered = Controls.Covered;
        if (shown is Rectangle s && CheckCollisionPointRec(Controls.Pointer, s)) Controls.Covered = false;
        foreach (var action in MenuOrder)
        {
            int i = _menu.FindIndex(b => b.Action == action);
            var r = i >= 0 ? _menu[i].Bounds : default;
            bool tapped = Controls.Tap(r, out _, out bool held);
            if (held && i >= 0) _heldAction = action;
            if (!tapped || i < 0) continue;
            if (action == TextMenuAction.SelectAll) Editor.SelectAll();
            else
            {
                _input.Clipboard(this, action);
                _menuOpen = false;
                MenuBounds = null;
            }
        }

        Controls.Covered = covered;

        // The controls under the menu neither light up nor fire through it: those asked after the field from now
        // on, and through the claim, all of them next frame, such as the field above, which is asked first.
        if (MenuBounds is Rectangle m)
        {
            if (CheckCollisionPointRec(Controls.Pointer, m)) Controls.Covered = true;
            Controls.Claim(m);
        }
    }

    private const float MenuHeight = 38, MenuSize = 14, MenuGap = 8;

    /// <summary>Puts the buttons side by side, centred over the selection, above the field, or below it if there is no room above.</summary>
    private void PlaceMenu()
    {
        float w = 0;
        foreach (var (action, _) in _menu) w += ButtonWidth(action);
        float mid = Content.X - _scroll + (X(Editor.SelectionStart) + X(Editor.SelectionEnd)) / 2;
        float x = Math.Clamp(mid - w / 2, 8, MathF.Max(8, Screen.Width - 8 - w));
        float y = Bounds.Y - MenuGap - MenuHeight;
        if (y < 8) y = Bounds.Y + Bounds.Height + MenuGap;
        MenuBounds = new Rectangle(x, y, w, MenuHeight);
        for (int i = 0; i < _menu.Count; i++)
        {
            float bw = ButtonWidth(_menu[i].Action);
            _menu[i] = (_menu[i].Action, new Rectangle(x, y, bw, MenuHeight));
            x += bw;
        }
    }

    private float ButtonWidth(TextMenuAction action) => Engine.Text.Width(_look.Face, MenuSize, Label(action)) + 28;

    private string Label(TextMenuAction action) => action switch
    {
        TextMenuAction.Cut => _look.CutLabel,
        TextMenuAction.Copy => _look.CopyLabel,
        TextMenuAction.Paste => _look.PasteLabel,
        _ => _look.SelectAllLabel,
    };

    private void DrawMenu()
    {
        if (MenuBounds is not Rectangle m) return;
        Shapes.Shadow(m, 10, 3, 8, 0.3f);
        Shapes.RoundRect(m, 10, _look.Menu);
        for (int i = 0; i < _menu.Count; i++)
        {
            var (action, r) = _menu[i];
            if (i > 0) DrawRectangleRec(new Rectangle(r.X, r.Y + 9, 1, r.Height - 18), Colors.WithAlpha(_look.MenuText, 0.2f));
            r = Controls.Sunk(r, action == _heldAction);
            string label = Label(action);
            float lw = Engine.Text.Width(_look.Face, MenuSize, label);
            Engine.Text.Draw(_look.Face, MenuSize, label, r.X + (r.Width - lw) / 2, r.Y + (r.Height - Engine.Text.Height(MenuSize)) / 2, _look.MenuText);
        }
    }

    // ---- layout ---------------------------------------------------------------------------

    /// <summary>The box but for the strip kept for the game's button: where a press is the field's.</summary>
    private Rectangle TextArea => Bounds with { Width = Bounds.Width - _trailing };

    private Rectangle Content => new(Bounds.X + _look.Padding, Bounds.Y, MathF.Max(0, TextArea.Width - 2 * _look.Padding), Bounds.Height);

    /// <summary>A password dot's width, and its radius.</summary>
    private float DotAdvance => _look.Size * 0.62f;
    private float DotRadius => _look.Size * 0.17f;

    /// <summary>Wraps its text: asked to, and not a password's dots.</summary>
    private bool Wraps => Options.Wrap && !Masked;

    /// <summary>How far apart a wrapped field's lines are.</summary>
    private float LineStep => Engine.Text.Height(_look.Size) * _look.LineHeight;

    /// <summary>The space over a wrapped field's first line and under its last.</summary>
    private float PadY => _look.Padding * 0.75f;

    /// <summary>Where the top of <paramref name="line"/>'s text is drawn: in the middle of a one-line field's box, under the one before in a wrapped one.</summary>
    private float LineTop(int line)
    {
        float lineH = Engine.Text.Height(_look.Size);
        return Wraps ? Bounds.Y + PadY + line * LineStep + (LineStep - lineH) / 2 - _scrollY : Bounds.Y + (Bounds.Height - lineH) / 2;
    }

    /// <summary>Where <paramref name="line"/> ends: where the next one starts, or the end of the text.</summary>
    private int LineEnd(int line) => line + 1 < _lineStarts.Length ? _lineStarts[line + 1] : _xs.Length - 1;

    /// <summary>The line the place <paramref name="k"/> is on: at the place a line wraps, the line it starts.</summary>
    private int LineOf(int k)
    {
        int line = Array.BinarySearch(_lineStarts, k);
        return line >= 0 ? line : ~line - 1;
    }

    /// <summary>
    /// Where the stretch of text from <paramref name="start"/> to <paramref name="end"/> (indexes into it) crosses the
    /// line from the place <paramref name="first"/> to <paramref name="last"/>: its two ends, from the start of the
    /// text; null if it doesn't.
    /// </summary>
    private (float A, float B)? Span(int start, int end, int first, int last)
    {
        int a = Math.Max(Place(start), first), b = Math.Min(Place(end), last);
        return b > a ? (_xs[a], _xs[b]) : null;
    }

    /// <summary>
    /// Where each place the caret can be lies, and where each line starts; worked out again only when the text, the
    /// masking, the density or the box's width change.
    /// </summary>
    private void LayOut()
    {
        bool masked = Masked;
        float density = Screen.Density, width = Content.Width;
        if (ReferenceEquals(_laidOut, Editor.Text) && masked == _laidOutMasked && density == _laidOutDensity && width == _laidOutWidth) return;
        var breaks = Editor.Breaks;
        _xs = new float[breaks.Count];
        float x = 0;
        for (int i = 1; i < breaks.Count; i++)
        {
            x += masked ? DotAdvance : Engine.Text.Width(_look.Face, _look.Size, Editor.Text[breaks[i - 1]..breaks[i]]);
            _xs[i] = x;
        }
        _lineStarts = Wraps ? WrapLines(width) : OneLine;
        _scrollY = Math.Clamp(_scrollY, 0, MaxScrollY);
        _laidOut = Editor.Text;
        _laidOutMasked = masked;
        _laidOutDensity = density;
        _laidOutWidth = width;
    }

    /// <summary>
    /// Where each line of a wrapped field starts, as the paragraphs of <see cref="Engine.Text.Wrap"/> wrap: a word
    /// that would run past <paramref name="width"/> starts the next line, the spaces before it left hanging at the end
    /// of this one, and a word too long for a line of its own is broken where it reaches the edge.
    /// </summary>
    private int[] WrapLines(float width)
    {
        var starts = new List<int> { 0 };
        string text = Editor.Text;
        var breaks = Editor.Breaks;
        int start = 0, word = -1;
        for (int k = 0; k + 1 < breaks.Count; k++)
        {
            if (char.IsWhiteSpace(text[breaks[k]]))
            {
                word = k + 1;
                continue;
            }
            while (k > start && _xs[k + 1] - _xs[start] > width)
            {
                start = word > start ? word : k;
                starts.Add(start);
                word = -1;
            }
        }
        return starts.ToArray();
    }

    /// <summary>How far a wrapped field's lines can scroll up: as far as the lines the box can't show.</summary>
    private float MaxScrollY => Wraps ? MathF.Max(0, _lineStarts.Length * LineStep - (Bounds.Height - 2 * PadY)) : 0;

    /// <summary>The place the caret can be at <paramref name="index"/> into the text, as the text was last laid out.</summary>
    private int Place(int index) => Math.Clamp(Editor.CharacterIndex(index), 0, _xs.Length - 1);

    /// <summary>How far across its line the place at <paramref name="index"/> lies.</summary>
    private float X(int index)
    {
        int k = Place(index);
        return _xs[k] - _xs[_lineStarts[LineOf(k)]];
    }

    /// <summary>
    /// Scrolls the text just enough to keep the caret in the box, and no further than the text goes: sideways in a
    /// field of one line, down through the lines of one that wraps.
    /// </summary>
    private void KeepCaretInView()
    {
        if (Wraps)
        {
            float top = LineOf(Place(Editor.Caret)) * LineStep, view = Bounds.Height - 2 * PadY;
            if (top - _scrollY < 0) _scrollY = top;
            if (top + LineStep - _scrollY > view) _scrollY = top + LineStep - view;
            _scrollY = Math.Clamp(_scrollY, 0, MaxScrollY);
            _scroll = 0;
            return;
        }
        float width = Content.Width, caret = X(Editor.Caret), end = _xs[^1];
        if (caret - _scroll > width - 2) _scroll = caret - width + 2;
        if (caret - _scroll < 0) _scroll = caret;
        _scroll = Math.Clamp(_scroll, 0, MathF.Max(0, end - width + 2));
    }

    private void DrawDots(float x0, float middle, Color color)
    {
        for (int k = 0; k + 1 < _xs.Length; k++)
            Shapes.Circle(new Vector2(x0 + (_xs[k] + _xs[k + 1]) / 2, middle), DotRadius, color);
    }
}
