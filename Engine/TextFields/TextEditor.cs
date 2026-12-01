using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Engine;

/// <summary>How far a caret move or a delete reaches.</summary>
public enum TextUnit
{
    /// <summary>One character as a reader sees it, however many code points it is made of.</summary>
    Character,
    /// <summary>To the start of the word before, or the start of the next word.</summary>
    Word,
    /// <summary>All the way to the start or the end.</summary>
    All,
}

/// <summary>
/// The text and selection of one text field, and every edit on them: typing over the selection, deleting a
/// letter or a word, moving and selecting by letter, word or all the way, select all, cut, undo and redo.
/// Positions are indexes into <see cref="Text"/>, counted in UTF-16 code units as .NET and JavaScript both
/// count, and they always fall between whole characters as a reader sees them: the caret never splits an
/// "é" typed as e plus an accent, or an emoji with a skin tone. It knows nothing of how the field looks or
/// where keys come from; <see cref="TextField"/> and the platform's <see cref="ITextInput"/> drive it.
/// </summary>
public sealed class TextEditor
{
    /// <summary>How many steps undo keeps.</summary>
    private const int UndoLimit = 100;

    /// <summary>Typing within this many seconds of the last letter is undone together with it.</summary>
    private const double TypingPause = 1.0;

    private readonly Func<double> _clock;
    private readonly List<State> _undo = new(), _redo = new();

    // Where each character starts, plus the end of the text, and each character's kind (for word moves).
    private int[] _breaks = { 0 };
    private CharKind[] _kinds = Array.Empty<CharKind>();

    // The last edit, to join typing into one undo step.
    private EditKind _lastKind;
    private double _lastTime = double.NegativeInfinity;
    private int _lastCaret = -1;
    private bool _lastTypedSpace;

    /// <param name="clock">
    /// Seconds, used to join typing into one undo step. The system's clock unless given, so tests can set the pace.
    /// </param>
    public TextEditor(Func<double>? clock = null)
    {
        _clock = clock ?? (() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
    }

    public string Text { get; private set; } = "";

    /// <summary>Where the selection began: the end that stays put while it is extended.</summary>
    public int Anchor { get; private set; }

    /// <summary>The caret: the end of the selection that moves.</summary>
    public int Caret { get; private set; }

    public int SelectionStart => Math.Min(Anchor, Caret);
    public int SelectionEnd => Math.Max(Anchor, Caret);
    public bool HasSelection => Anchor != Caret;
    public string SelectedText => Text[SelectionStart..SelectionEnd];

    /// <summary>
    /// The part an input method is still composing, such as Japanese before it is converted or an accent waiting
    /// for its letter: shown underlined, and not final until the input method lets go of it.
    /// </summary>
    public (int Start, int End)? Composition { get; private set; }

    /// <summary>Goes up with every change of text, selection or composition, so a platform can tell whether it has the latest.</summary>
    public int Revision { get; private set; }

    /// <summary>The most characters the text may hold, counted as a reader counts them.</summary>
    public int MaxLength { get; set; } = int.MaxValue;

    /// <summary>
    /// Applied to text before it goes in, after line breaks and control characters are taken out: for
    /// instance one that keeps only digits. Text set by the game goes through it too.
    /// </summary>
    public Func<string, string>? Filter { get; set; }

    /// <summary>How many characters the text holds, counted as a reader counts them.</summary>
    public int Length => _kinds.Length;

    /// <summary>Where each character starts, followed by the end of the text: the places the caret can be.</summary>
    public IReadOnlyList<int> Breaks => _breaks;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Replaces the whole text, as the game sets it rather than as typed: the caret goes to the end and undo starts over.</summary>
    public void SetText(string text)
    {
        string fitted = TakeCharacters(Prepare(text), MaxLength);
        _undo.Clear();
        _redo.Clear();
        _lastKind = EditKind.None;
        if (fitted == Text && Composition == null) return;
        Set(fitted, fitted.Length, fitted.Length, null);
    }

    /// <summary>Typed or pasted text: replaces the selection, and the caret ends up after it.</summary>
    public void Insert(string typed)
    {
        string s = Prepare(typed);
        int room = MaxLength - (Length - CountCharacters(SelectedText));
        s = TakeCharacters(s, Math.Max(0, room));
        if (s.Length == 0 && !HasSelection) return;

        bool space = s.Length > 0 && s.All(char.IsWhiteSpace);
        bool typing = !HasSelection && CountCharacters(s) == 1;
        // A word and the space after it go together; the next word is a step of its own.
        if (typing && !space && _lastTypedSpace) _lastKind = EditKind.None;
        BeginEdit(typing ? EditKind.Typing : EditKind.Other);
        _lastTypedSpace = typing && space;
        Replace(SelectionStart, SelectionEnd, s);
    }

    /// <summary>Backspace: deletes the selection, or else the character (or word) before the caret.</summary>
    public void DeleteBackward(TextUnit unit = TextUnit.Character)
    {
        if (HasSelection)
        {
            BeginEdit(EditKind.Other);
            Replace(SelectionStart, SelectionEnd, "");
            return;
        }
        if (Caret == 0) return;
        int from = Reach(Caret, -1, unit);
        BeginEdit(unit == TextUnit.Character ? EditKind.Deleting : EditKind.Other);
        Replace(from, Caret, "");
    }

    /// <summary>Delete: deletes the selection, or else the character (or word) after the caret.</summary>
    public void DeleteForward(TextUnit unit = TextUnit.Character)
    {
        if (HasSelection)
        {
            BeginEdit(EditKind.Other);
            Replace(SelectionStart, SelectionEnd, "");
            return;
        }
        if (Caret == Text.Length) return;
        int to = Reach(Caret, +1, unit);
        BeginEdit(unit == TextUnit.Character ? EditKind.DeletingForward : EditKind.Other);
        Replace(Caret, to, "");
    }

    /// <summary>
    /// Moves the caret back (<paramref name="direction"/> below 0) or on by <paramref name="unit"/>. With
    /// <paramref name="extend"/> (Shift) the selection grows or shrinks from the anchor; without it, a selection
    /// collapses: moving a character left or right goes to that end of the selection.
    /// </summary>
    public void Move(int direction, TextUnit unit, bool extend)
    {
        int target = !extend && HasSelection && unit == TextUnit.Character
            ? (direction < 0 ? SelectionStart : SelectionEnd)
            : Reach(Caret, direction, unit);
        Select(extend ? Anchor : target, target);
    }

    /// <summary>Selects from <paramref name="anchor"/> to <paramref name="caret"/>, both moved to the nearest place the caret can be.</summary>
    public void Select(int anchor, int caret)
    {
        int a = Snap(anchor), c = Snap(caret);
        if (a == Anchor && c == Caret) return;
        Anchor = a;
        Caret = c;
        _lastKind = EditKind.None;   // a caret that moved starts a new undo step
        Revision++;
    }

    public void SelectAll() => Select(0, Text.Length);

    /// <summary>Selects the word at <paramref name="index"/>, or the run of spaces or punctuation there.</summary>
    public void SelectWord(int index)
    {
        var (start, end) = WordAt(index);
        Select(start, end);
    }

    /// <summary>The word around <paramref name="index"/>, or the run of spaces or punctuation there.</summary>
    public (int Start, int End) WordAt(int index)
    {
        int n = Length;
        if (n == 0) return (0, 0);
        int k = CharacterIndex(index);
        if (k == n) k--;
        var kind = _kinds[k];
        int s = k, e = k + 1;
        while (s > 0 && _kinds[s - 1] == kind) s--;
        while (e < n && _kinds[e] == kind) e++;
        return (_breaks[s], _breaks[e]);
    }

    /// <summary>Deletes the selection and returns it, for the clipboard; empty when nothing is selected.</summary>
    public string Cut()
    {
        if (!HasSelection) return "";
        string s = SelectedText;
        BeginEdit(EditKind.Other);
        Replace(SelectionStart, SelectionEnd, "");
        return s;
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        _redo.Add(Current);
        Restore(_undo[^1]);
        _undo.RemoveAt(_undo.Count - 1);
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        _undo.Add(Current);
        Restore(_redo[^1]);
        _redo.RemoveAt(_redo.Count - 1);
        return true;
    }

    /// <summary>
    /// Takes the text and selection an input method left behind, such as the browser's own input element after
    /// typing, an accent, autocorrect, autofill or a paste. The edit is worked out by comparing the old text with
    /// the new, so undo still sees one step. Text that breaks the rules (line breaks, the filter, the length limit)
    /// is left out, except while the input method is still composing. Returns false when what came in had to be
    /// changed: the platform should then take this editor's text and selection back.
    /// </summary>
    /// <param name="backward">The selection was made right to left: the caret is at its start.</param>
    public bool Adopt(string text, int start, int end, bool backward, (int Start, int End)? composition)
    {
        start = Math.Clamp(start, 0, text.Length);
        end = Math.Clamp(end, start, text.Length);
        if (text == Text)
        {
            if (composition != Composition)
            {
                Composition = composition;
                Revision++;
                if (composition == null) _lastKind = EditKind.None;
            }
            Select(backward ? end : start, backward ? start : end);
            return true;
        }

        // What stayed the same at both ends; what lies between was replaced.
        int prefix = 0, max = Math.Min(text.Length, Text.Length);
        while (prefix < max && text[prefix] == Text[prefix]) prefix++;
        int suffix = 0;
        while (suffix < max - prefix && text[^(suffix + 1)] == Text[^(suffix + 1)]) suffix++;
        // Keep surrogate pairs whole: neither end of the change may fall between the two halves of one.
        if (prefix > 0 && (SplitsPair(text, prefix) || SplitsPair(Text, prefix))) prefix--;
        if (suffix > 0 && (SplitsPair(text, text.Length - suffix) || SplitsPair(Text, Text.Length - suffix))) suffix--;
        string removed = Text[prefix..(Text.Length - suffix)];
        string inserted = text[prefix..(text.Length - suffix)];

        bool exact = true;
        if (composition == null)
        {
            string allowed = Prepare(inserted);
            int room = MaxLength - (Length - CountCharacters(removed));
            allowed = TakeCharacters(allowed, Math.Max(0, room));
            if (allowed != inserted)
            {
                exact = false;
                text = Text[..prefix] + allowed + Text[(Text.Length - suffix)..];
                start = end = prefix + allowed.Length;
                backward = false;
                inserted = allowed;
            }
        }

        // Everything an input method composes, up to and including what it finally commits, is one step.
        var kind = composition != null || _lastKind == EditKind.Composing ? EditKind.Composing
            : removed.Length == 0 && CountCharacters(inserted) == 1 && prefix == Caret ? EditKind.Typing
            : inserted.Length == 0 && CountCharacters(removed) == 1 ? EditKind.Deleting
            : EditKind.Other;
        if (kind == EditKind.Typing)
        {
            bool space = inserted.All(char.IsWhiteSpace);
            if (!space && _lastTypedSpace) _lastKind = EditKind.None;
            _lastTypedSpace = space;
        }
        if (text == Text && composition == Composition)
        {
            Select(backward ? end : start, backward ? start : end);
            return exact;
        }
        BeginEdit(kind);
        Set(text, backward ? end : start, backward ? start : end, composition);
        if (composition == null && kind == EditKind.Composing) _lastKind = EditKind.None;   // committed: the next edit is a step of its own
        return exact;
    }

    // ---- positions ----------------------------------------------------------------------------

    /// <summary>The nearest place at or before <paramref name="index"/> where a character starts (or the end).</summary>
    public int Snap(int index)
    {
        index = Math.Clamp(index, 0, Text.Length);
        int i = Array.BinarySearch(_breaks, index);
        return i >= 0 ? index : _breaks[~i - 1];
    }

    /// <summary>How many characters come before <paramref name="index"/>: its place in <see cref="Breaks"/>.</summary>
    public int CharacterIndex(int index) => Array.BinarySearch(_breaks, Snap(index));

    /// <summary>Where a move from <paramref name="from"/> by <paramref name="unit"/> lands.</summary>
    private int Reach(int from, int direction, TextUnit unit)
    {
        int k = CharacterIndex(from), n = Length;
        if (unit == TextUnit.All) return direction < 0 ? 0 : Text.Length;
        if (unit == TextUnit.Character) return _breaks[Math.Clamp(k + Math.Sign(direction), 0, n)];

        if (direction < 0)
        {
            // Back over spaces, then over the word (or the run of punctuation) before them.
            while (k > 0 && _kinds[k - 1] == CharKind.Space) k--;
            if (k > 0)
            {
                var kind = _kinds[k - 1];
                while (k > 0 && _kinds[k - 1] == kind) k--;
            }
        }
        else
        {
            // On over the rest of this word (or punctuation, or spaces), then the spaces after it: the next word's start.
            if (k < n)
            {
                var kind = _kinds[k];
                while (k < n && _kinds[k] == kind) k++;
            }
            while (k < n && _kinds[k] == CharKind.Space) k++;
        }
        return _breaks[k];
    }

    // ---- editing ------------------------------------------------------------------------------

    /// <summary>Puts <paramref name="s"/> in place of the text between <paramref name="from"/> and <paramref name="to"/>, the caret after it.</summary>
    private void Replace(int from, int to, string s)
    {
        string text = Text[..from] + s + Text[to..];
        int caret = from + s.Length;
        Set(text, caret, caret, null);
        _lastCaret = Caret;
    }

    private void Set(string text, int anchor, int caret, (int Start, int End)? composition)
    {
        if (!ReferenceEquals(text, Text))
        {
            Text = text;
            Measure();
        }
        Anchor = Snap(anchor);
        Caret = Snap(caret);
        Composition = composition;
        _lastCaret = Caret;
        Revision++;
    }

    /// <summary>
    /// Starts an undo step for an edit of <paramref name="kind"/>, unless it carries on the one before: letters
    /// typed in a row without a pause, Backspaces in a row, and everything an input method composes.
    /// </summary>
    private void BeginEdit(EditKind kind)
    {
        double now = _clock();
        bool join = kind == _lastKind && kind switch
        {
            EditKind.Composing => true,
            EditKind.Typing or EditKind.Deleting or EditKind.DeletingForward => Caret == _lastCaret && now - _lastTime < TypingPause,
            _ => false,
        };
        if (!join)
        {
            _undo.Add(Current);
            if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
        }
        _redo.Clear();
        _lastKind = kind;
        _lastTime = now;
        if (kind != EditKind.Typing) _lastTypedSpace = false;
    }

    private State Current => new(Text, Anchor, Caret);

    private void Restore(State s)
    {
        Set(s.Text, s.Anchor, s.Caret, null);
        _lastKind = EditKind.None;
        _lastTypedSpace = false;
    }

    /// <summary>One line, no control characters, then the game's filter.</summary>
    private string Prepare(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == '\t') sb.Append(' ');
            else if (!char.IsControl(c)) sb.Append(c);
        }
        string line = sb.ToString();
        return Filter != null ? Filter(line) : line;
    }

    /// <summary>Finds where each character starts and what kind it is.</summary>
    private void Measure()
    {
        int[] starts = StringInfo.ParseCombiningCharacters(Text);
        _breaks = new int[starts.Length + 1];
        Array.Copy(starts, _breaks, starts.Length);
        _breaks[^1] = Text.Length;
        _kinds = new CharKind[starts.Length];
        for (int i = 0; i < starts.Length; i++) _kinds[i] = KindOf(Text, starts[i]);
    }

    private static CharKind KindOf(string text, int at)
    {
        if (Rune.DecodeFromUtf16(text.AsSpan(at), out Rune r, out _) != OperationStatus.Done) return CharKind.Other;
        if (Rune.IsWhiteSpace(r)) return CharKind.Space;
        return Rune.IsLetterOrDigit(r) || r.Value == '_' ? CharKind.Word : CharKind.Other;
    }

    /// <summary>Whether <paramref name="at"/> falls between the two halves of a surrogate pair.</summary>
    private static bool SplitsPair(string s, int at) =>
        at > 0 && at < s.Length && char.IsHighSurrogate(s[at - 1]) && char.IsLowSurrogate(s[at]);

    private static int CountCharacters(string s) => s.Length == 0 ? 0 : new StringInfo(s).LengthInTextElements;

    /// <summary>The first <paramref name="count"/> characters of <paramref name="s"/>, as a reader counts them.</summary>
    private static string TakeCharacters(string s, int count)
    {
        if (count <= 0) return "";
        int at = 0;
        for (int i = 0; i < count && at < s.Length; i++) at += StringInfo.GetNextTextElementLength(s, at);
        return at >= s.Length ? s : s[..at];
    }

    private readonly record struct State(string Text, int Anchor, int Caret);

    private enum EditKind { None, Typing, Deleting, DeletingForward, Composing, Other }

    private enum CharKind { Word, Space, Other }
}
