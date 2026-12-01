namespace Engine;

/// <summary>What a text field holds. Decides the on-screen keyboard's layout, autofill's guess, and whether the text shows.</summary>
public enum TextKind { Text, Email, Password, Number, Phone, Url, Search }

/// <summary>What the on-screen keyboard's Enter key says. It submits either way.</summary>
public enum EnterKey { Done, Next, Go, Send, Search }

/// <summary>Which letters the on-screen keyboard starts in capitals.</summary>
public enum Capitals { None, Sentences, Words, All }

/// <summary>How a text field behaves: what it holds and the rules for its text. Its look is a <see cref="TextFieldLook"/>.</summary>
public sealed record TextFieldOptions
{
    public TextKind Kind { get; init; } = TextKind.Text;

    /// <summary>Shown in the empty field.</summary>
    public string Placeholder { get; init; } = "";

    /// <summary>What the field is for, read out by screen readers; the placeholder if left empty.</summary>
    public string Label { get; init; } = "";

    /// <summary>The most characters it holds, counted as a reader counts them.</summary>
    public int MaxLength { get; init; } = 256;

    /// <summary>
    /// What autofill and password managers should offer, in HTML's autocomplete words: "email", "username",
    /// "current-password", "new-password", "name", "one-time-code". Left null, it follows from <see cref="Kind"/>.
    /// </summary>
    public string? AutoComplete { get; init; }

    public EnterKey Enter { get; init; } = EnterKey.Done;

    /// <summary>Left null: sentences for plain text, none for the other kinds.</summary>
    public Capitals? Capitals { get; init; }

    /// <summary>Lets the on-screen keyboard correct words. Left null: on for plain text only.</summary>
    public bool? Autocorrect { get; init; }

    /// <summary>Can be selected and copied, not changed.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>
    /// Wraps the text over as many lines as the box is tall (<see cref="TextField.HeightFor"/>), scrolling down through
    /// any more, instead of keeping it on one line that scrolls sideways; Up and Down go a line at a time. Enter still
    /// submits: the text never holds a line break. A password's dots stay on one line.
    /// </summary>
    public bool Wrap { get; init; }

    /// <summary>
    /// Applied to whatever goes in, typed, pasted or set by the game, after line breaks are taken out. Left null, a
    /// number field keeps digits and a sign or decimal point, a phone field digits and + ( ) - and spaces, and
    /// others keep everything.
    /// </summary>
    public Func<string, string>? Filter { get; init; }

    /// <summary>The filter that applies: <see cref="Filter"/>, or the one <see cref="Kind"/> brings.</summary>
    internal Func<string, string>? EffectiveFilter => Filter ?? Kind switch
    {
        TextKind.Number => s => Keep(s, c => char.IsAsciiDigit(c) || c is '-' or '.' or ','),
        TextKind.Phone => s => Keep(s, c => char.IsAsciiDigit(c) || c is '+' or '(' or ')' or '-' or ' '),
        _ => null,
    };

    private static string Keep(string s, Func<char, bool> keep) => new(s.Where(keep).ToArray());
}

/// <summary>
/// How a text field's content looks: its font and the colours of its text, caret and selection, and of the
/// menu a long press opens. The box around the field is the game's to draw, before the field draws its content.
/// </summary>
/// <param name="Face">The font. It needs every character people will type: <see cref="Typeface.LatinExtended"/> covers Europe's languages.</param>
/// <param name="Size">The text's size, as CSS font-size.</param>
public sealed record TextFieldLook(Typeface Face, float Size, Color Text, Color Placeholder, Color Caret, Color Selection)
{
    /// <summary>Space between the box's left and right sides and the text.</summary>
    public float Padding { get; init; } = 12;

    /// <summary>How far apart a wrapped field's lines are, as a multiple of the text's size, as CSS line-height.</summary>
    public float LineHeight { get; init; } = 1.3f;

    /// <summary>A disabled field's text.</summary>
    public Color Disabled { get; init; } = Colors.WithAlpha(Text, 0.45f);

    /// <summary>The menu's background, and the text on it.</summary>
    public Color Menu { get; init; } = new(52, 55, 62, 250);
    public Color MenuText { get; init; } = new(240, 241, 244, 255);

    public string CutLabel { get; init; } = "Cut";
    public string CopyLabel { get; init; } = "Copy";
    public string PasteLabel { get; init; } = "Paste";
    public string SelectAllLabel { get; init; } = "Select all";
}
