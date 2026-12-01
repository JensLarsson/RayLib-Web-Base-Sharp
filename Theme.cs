using Engine;

namespace RayLibWebBase;

/// <summary>The game's look: its colours, its font, text, buttons and text fields.</summary>
public static class Theme
{
    /// <summary>The background. Web/index.html uses the same colour, so nothing flashes while the page loads.</summary>
    public static readonly Color Ground = new(29, 32, 38, 255);      // #1D2026
    public static readonly Color Ink = new(236, 238, 242, 255);
    public static readonly Color Accent = new(255, 196, 61, 255);

    /// <summary>A filled button on a shadow: the main action on a screen.</summary>
    public static readonly ButtonLook Primary = new(Accent, Colors.Lighten(Accent, 0.2f), Colors.Darken(Accent, 0.15f), Ground, 18, 14, Shadow: true);
    /// <summary>A quiet button that shows only its label until pointed at.</summary>
    public static readonly ButtonLook Quiet = new(Color.Blank, Colors.WithAlpha(Ink, 0.06f), Colors.WithAlpha(Ink, 0.12f), Ink, 16, 12, Shadow: false);

    // With the accented letters too, for the names people type.
    private static readonly Typeface Font = Typeface.Embedded(typeof(Theme).Assembly, "BricolageGrotesque-Regular.ttf", Typeface.LatinExtended);

    /// <summary>How a text field's content looks: its text, the hint in an empty one, the caret, the selection, and the menu.</summary>
    public static readonly TextFieldLook Field = new(Font, 18, Ink, Colors.WithAlpha(Ink, 0.4f), Accent, Colors.WithAlpha(Accent, 0.35f))
    {
        Menu = Ink,
        MenuText = Ground,
    };

    /// <summary>Text <paramref name="size"/> high, centred on <paramref name="cx"/>, the top of its line at <paramref name="y"/>.</summary>
    public static void Text(string text, float size, float cx, float y, Color color) =>
        Engine.Text.Draw(Font, size, text, cx - Engine.Text.Width(Font, size, text) / 2, y, color);

    public static float Width(string text, float size) => Engine.Text.Width(Font, size, text);

    /// <summary>Text <paramref name="size"/> high, centred in <paramref name="r"/>.</summary>
    public static void Text(string text, float size, Rectangle r, Color color) =>
        Text(text, size, r.X + r.Width / 2, r.Y + (r.Height - size) / 2, color);

    /// <summary>A text field: its box, outlined in the accent while it has the keyboard, and what is in it.</summary>
    public static void Draw(TextField field)
    {
        var r = field.Bounds;
        bool focused = field.Focused;
        Shapes.RoundRect(r, 12, Colors.WithAlpha(Ink, focused ? 0.1f : 0.06f));
        Shapes.RoundRectLines(r, 12, focused ? 2 : 1, focused ? Accent : Colors.WithAlpha(Ink, 0.2f));
        field.Draw();
    }
}
