namespace Engine;

/// <summary>Colour arithmetic for drawing.</summary>
public static class Colors
{
    /// <summary><paramref name="c"/> with its alpha set to <paramref name="a"/>, 0 to 1.</summary>
    public static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, (int)Math.Clamp(a * 255f, 0f, 255f));

    /// <summary><paramref name="c"/> moved a fraction <paramref name="k"/> of the way to white.</summary>
    public static Color Lighten(Color c, float k) => new(
        (int)(c.R + (255 - c.R) * k), (int)(c.G + (255 - c.G) * k), (int)(c.B + (255 - c.B) * k), c.A);

    /// <summary><paramref name="c"/> moved a fraction <paramref name="k"/> of the way to black.</summary>
    public static Color Darken(Color c, float k) => new((int)(c.R * (1 - k)), (int)(c.G * (1 - k)), (int)(c.B * (1 - k)), c.A);

    /// <summary>
    /// The opaque colour that <paramref name="c"/> at <paramref name="alpha"/> makes over
    /// <paramref name="background"/>. Shapes that overlap themselves (a dash's caps over its body) stay even
    /// in it, where a translucent colour would darken every overlap.
    /// </summary>
    public static Color Over(Color c, float alpha, Color background)
    {
        alpha = Math.Clamp(alpha, 0f, 1f);
        return new Color(
            (int)(background.R + (c.R - background.R) * alpha),
            (int)(background.G + (c.G - background.G) * alpha),
            (int)(background.B + (c.B - background.B) * alpha), 255);
    }
}
