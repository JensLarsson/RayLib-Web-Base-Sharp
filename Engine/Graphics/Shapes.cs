namespace Engine;

/// <summary>
/// Shapes raylib draws awkwardly: rounded rectangles with a corner radius, soft drop shadows,
/// rotated rounded rectangles, triangles whatever their winding, and circles and arcs with a smooth edge.
/// </summary>
public static class Shapes
{
    private const int RlTriangles = 0x0004;

    /// <summary>
    /// A filled circle whose edge fades out across <paramref name="feather"/>, centred on <paramref name="radius"/>.
    /// Left at 0, that is one pixel of the screen, which smooths the edge raylib's circles leave stepped; wider,
    /// the circle is a soft shadow or glow, without the bands that stacked layers leave on a light ground.
    /// </summary>
    public static void Circle(Vector2 c, float radius, Color color, float feather = 0)
    {
        if (feather <= 0) feather = 1f / Screen.Density;
        float inner = MathF.Max(0, radius - feather / 2), outer = radius + feather / 2;
        int sides = Sides(outer);
        var clear = new Color(color.R, color.G, color.B, (byte)0);
        Rlgl.CheckRenderBatchLimit(9 * sides);
        Rlgl.Begin(RlTriangles);
        var prev = new Vector2(1, 0);
        for (int i = 1; i <= sides; i++)
        {
            float a = i * MathF.Tau / sides;
            var next = new Vector2(MathF.Cos(a), MathF.Sin(a));
            // In raylib's winding, as its own circles go: the centre, the later angle, the earlier one.
            Vertex(c, color); Vertex(c + next * inner, color); Vertex(c + prev * inner, color);
            // The edge, from the colour at the inner radius to nothing at the outer one.
            Vertex(c + prev * inner, color); Vertex(c + next * inner, color); Vertex(c + next * outer, clear);
            Vertex(c + prev * inner, color); Vertex(c + next * outer, clear); Vertex(c + prev * outer, clear);
            prev = next;
        }
        Rlgl.End();
    }

    /// <summary>
    /// A band <paramref name="width"/> wide along the circle of <paramref name="radius"/> about <paramref name="c"/>, from
    /// <paramref name="fromDeg"/> to <paramref name="toDeg"/> degrees (clockwise from the right, as raylib's rings go),
    /// its colour running from <paramref name="from"/> to <paramref name="to"/>. Its long edges fade over one pixel of
    /// the screen; its ends are square, for <see cref="Circle"/> to round off.
    /// </summary>
    public static void Arc(Vector2 c, float radius, float width, float fromDeg, float toDeg, Color from, Color to)
    {
        float px = 1f / Screen.Density;
        float r0 = radius - width / 2, r1 = radius + width / 2;
        // Across the band: the inner edge fading in, the band, the outer edge fading out.
        Span<float> rings = stackalloc float[] { r0 - px / 2, r0 + px / 2, r1 - px / 2, r1 + px / 2 };
        int sides = Math.Max(2, (int)MathF.Ceiling(Sides(rings[3]) * MathF.Abs(toDeg - fromDeg) / 360));
        Rlgl.CheckRenderBatchLimit(18 * sides);
        Rlgl.Begin(RlTriangles);
        for (int i = 0; i < sides; i++)
        {
            float t0 = i / (float)sides, t1 = (i + 1) / (float)sides;
            Vector2 d0 = Direction(fromDeg + (toDeg - fromDeg) * t0), d1 = Direction(fromDeg + (toDeg - fromDeg) * t1);
            Color c0 = ColorLerp(from, to, t0), c1 = ColorLerp(from, to, t1);
            for (int k = 0; k < 3; k++)
            {
                // The colour, or nothing on the outside of a fading edge.
                Color In(Color col) => k == 0 ? new Color(col.R, col.G, col.B, (byte)0) : col;
                Color Out(Color col) => k == 2 ? new Color(col.R, col.G, col.B, (byte)0) : col;
                Vector2 a = c + d0 * rings[k], b = c + d1 * rings[k], e = c + d1 * rings[k + 1], f = c + d0 * rings[k + 1];
                Triangle(a, In(c0), b, In(c1), e, Out(c1));
                Triangle(a, In(c0), e, Out(c1), f, Out(c0));
            }
        }
        Rlgl.End();
    }

    /// <summary>Enough sides for a circle of <paramref name="radius"/> that its outline strays less than a tenth of a pixel from a true one.</summary>
    private static int Sides(float radius) => Math.Clamp((int)MathF.Ceiling(MathF.PI * MathF.Sqrt(5 * radius * Screen.Density)), 16, 512);

    private static Vector2 Direction(float deg) => new(MathF.Cos(deg * MathF.PI / 180f), MathF.Sin(deg * MathF.PI / 180f));

    /// <summary>One triangle of a <see cref="Rlgl.Begin"/> batch with a colour at each corner, turned to raylib's winding.</summary>
    private static void Triangle(Vector2 a, Color ca, Vector2 b, Color cb, Vector2 e, Color ce)
    {
        if ((b.X - a.X) * (e.Y - a.Y) - (b.Y - a.Y) * (e.X - a.X) > 0) (b, cb, e, ce) = (e, ce, b, cb);
        Vertex(a, ca);
        Vertex(b, cb);
        Vertex(e, ce);
    }

    private static void Vertex(Vector2 p, Color c)
    {
        Rlgl.Color4ub(c.R, c.G, c.B, c.A);
        Rlgl.Vertex2f(p.X, p.Y);
    }

    /// <summary>raylib's roundness (0 to 1) for a corner radius of <paramref name="radius"/> on <paramref name="r"/>.</summary>
    public static float Roundness(Rectangle r, float radius) =>
        Math.Clamp(radius / (MathF.Max(1f, MathF.Min(r.Width, r.Height)) * 0.5f), 0f, 1f);

    public static void RoundRect(Rectangle r, float radius, Color fill) => DrawRectangleRounded(r, Roundness(r, radius), 12, fill);

    public static void RoundRectLines(Rectangle r, float radius, float thickness, Color c) =>
        DrawRectangleRoundedLinesEx(r, Roundness(r, radius), 12, thickness, c);

    /// <summary>
    /// A soft drop shadow faked with translucent offsets (the renderer has no blur). A few layers do on dark
    /// grounds; on light ones the steps show, so pass more <paramref name="layers"/> there.
    /// </summary>
    public static void Shadow(Rectangle r, float radius, float offsetY, float spread, float alpha, int layers = 3)
    {
        for (int i = layers; i >= 1; i--)
        {
            float g = spread * i / layers;
            var s = new Rectangle(r.X - g, r.Y + offsetY - g * 0.5f, r.Width + 2 * g, r.Height + 2 * g);
            RoundRect(s, radius + spread * i / layers, Colors.WithAlpha(Color.Black, alpha / layers));
        }
    }

    /// <summary>A triangle in raylib's winding, whatever order the corners come in.</summary>
    public static void Triangle(Vector2 a, Vector2 b, Vector2 c, Color col)
    {
        float cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (cross > 0) (b, c) = (c, b);
        DrawTriangle(a, b, c, col);
    }

    /// <summary>
    /// Filled rounded rectangle centred at <paramref name="c"/>, <paramref name="w"/> by <paramref name="h"/>
    /// with corner radius <paramref name="r"/>, rotated by <paramref name="deg"/> degrees.
    /// </summary>
    public static void RotatedRoundRect(Vector2 c, float w, float h, float r, float deg, Color col)
    {
        var pts = RoundedOutline(w, h, r, deg);
        for (int i = 0; i < pts.Count; i++) Triangle(c, c + pts[i], c + pts[(i + 1) % pts.Count], col);
    }

    private static List<Vector2> RoundedOutline(float w, float h, float r, float deg)
    {
        r = MathF.Min(r, MathF.Min(w, h) / 2);
        float a = deg * MathF.PI / 180f, cs = MathF.Cos(a), sn = MathF.Sin(a);
        var pts = new List<Vector2>(52);
        (float x, float y, float start)[] corners =
        {
            (w / 2 - r, h / 2 - r, 0f), (-w / 2 + r, h / 2 - r, 90f), (-w / 2 + r, -h / 2 + r, 180f), (w / 2 - r, -h / 2 + r, 270f),
        };
        foreach (var (x, y, start) in corners)
        {
            for (int k = 0; k <= 12; k++)
            {
                float t = (start + k * 90f / 12f) * MathF.PI / 180f;
                float px = x + r * MathF.Cos(t), py = y + r * MathF.Sin(t);
                pts.Add(new Vector2(px * cs - py * sn, px * sn + py * cs));
            }
        }
        return pts;
    }
}
