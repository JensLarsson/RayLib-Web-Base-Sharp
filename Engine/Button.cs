namespace Engine;

/// <summary>
/// A push button, for a game that updates and draws separately. <see cref="Update"/> places it and reads the pointer:
/// it fires when a press that began on it is released over it (<see cref="Controls.Tap"/>). <see cref="Draw"/> then
/// shows it as it was: idle, under the pointer, or held down.
/// </summary>
/// <param name="look">How it looks.</param>
public sealed class Button(ButtonLook look)
{
    private bool _hover, _held;

    /// <summary>Where the button was placed last.</summary>
    public Rectangle Bounds { get; private set; }

    /// <summary>
    /// Places the button at <paramref name="bounds"/> for this frame; true on the frame it fires. Buttons are told
    /// apart by the order they are asked in, as every control is, so ask them in the same order every frame.
    /// </summary>
    public bool Update(Rectangle bounds)
    {
        Bounds = bounds;
        return Controls.Tap(bounds, out _hover, out _held);
    }

    /// <summary>Draws the button where <see cref="Update"/> placed it, with <paramref name="label"/> on it.</summary>
    public void Draw(string label)
    {
        var body = Controls.Sunk(Bounds, _held);   // a held button sinks a little, as every control does
        if (look.Shadow) Shapes.Shadow(body, look.Radius, 4, 10, 0.35f);
        var face = _held ? look.Held : _hover ? look.Hover : look.Face;
        if (face.A > 0) Shapes.RoundRect(body, look.Radius, face);
        Text.DrawCentred(look.Font, look.Size, label, body.X + body.Width / 2, body.Y + (body.Height - look.Size) / 2, look.Label);
    }
}

/// <summary>
/// How a <see cref="Button"/> looks: its label's font, size and colour, and its face. A clear face
/// (<c>Color.Blank</c>) shows only the label until the pointer is on it. Under the pointer the face lightens, and
/// held it darkens, unless <see cref="Hover"/> and <see cref="Held"/> say otherwise.
/// </summary>
public sealed record ButtonLook(Typeface Font, float Size, Color Label, Color Face)
{
    /// <summary>The face under the pointer.</summary>
    public Color Hover { get; init; } = Face.A == 0 ? Colors.WithAlpha(Label, 0.06f) : Colors.Lighten(Face, 0.2f);

    /// <summary>The face while held down.</summary>
    public Color Held { get; init; } = Face.A == 0 ? Colors.WithAlpha(Label, 0.12f) : Colors.Darken(Face, 0.15f);

    /// <summary>How round its corners are.</summary>
    public float Radius { get; init; } = 12;

    /// <summary>It stands on a soft shadow, as a screen's main action may.</summary>
    public bool Shadow { get; init; }
}
