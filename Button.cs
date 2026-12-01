using Engine;

namespace RayLibWebBase;

/// <summary>
/// A push button for scenes that update and draw separately. <see cref="Update"/> places it and reads the
/// pointer: it fires when a press that began on it is released over it. <see cref="Draw"/> then shows it
/// as it was: idle, under the pointer, or held down.
/// </summary>
/// <param name="look">How it looks; <see cref="Theme"/> has the game's buttons.</param>
public sealed class Button(ButtonLook look)
{
    private bool _hover, _held;

    public Rectangle Bounds { get; private set; }

    /// <summary>Places the button at <paramref name="bounds"/> for this frame; true on the frame it fires.</summary>
    public bool Update(Rectangle bounds)
    {
        Bounds = bounds;
        return Controls.Tap(bounds, out _hover, out _held);
    }

    /// <param name="label">The text on the button.</param>
    public void Draw(string label)
    {
        var body = Controls.Sunk(Bounds, _held);   // a held button sinks a little, as every control does
        if (look.Shadow) Shapes.Shadow(body, look.Radius, 4, 10, 0.35f);
        var face = _held ? look.Held : _hover ? look.Hover : look.Face;
        if (face.A > 0) Shapes.RoundRect(body, look.Radius, face);
        Theme.Text(label, look.LabelSize, body, look.Label);
    }
}

/// <summary>
/// How a <see cref="Button"/> looks: its face idle, under the pointer and held (a clear face is not drawn), its
/// label's colour and size, its corners, and whether it stands on a shadow.
/// </summary>
public sealed record ButtonLook(Color Face, Color Hover, Color Held, Color Label, float LabelSize, float Radius, bool Shadow);
