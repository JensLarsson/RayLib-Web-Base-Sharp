namespace Engine;

/// <summary>
/// Dashed lines, arcs, ellipses and curves: rounded capsules, sized in the units being drawn in. The
/// dash/gap pattern is stretched so an open line begins and ends on a full dash and a closed curve joins
/// seamlessly. Draw them in an opaque colour (<see cref="Colors.Over"/> makes one from a translucent
/// colour and the background): a dash's caps overlap its body, and a translucent colour would darken there.
/// </summary>
public static class Dashes
{
    public const float DashLength = 7f;
    public const float GapLength = 5f;
    public const float Thickness = 2f;

    public static void Line(Vector2 a, Vector2 b, Color color, float thickness = Thickness)
    {
        float len = Vector2.Distance(a, b);
        if (len < 1f) return;
        float dash = DashLength, gap = GapLength, t = thickness;
        int n = Math.Max(1, (int)MathF.Round((len + gap) / (dash + gap)));
        float k = (len + gap) / (n * (dash + gap));
        dash *= k;
        gap *= k;
        var d = (b - a) / len;
        var col = color;
        for (int i = 0; i < n; i++)
        {
            float s0 = i * (dash + gap), s1 = MathF.Min(len, s0 + dash);
            Capsule(a + d * s0, a + d * s1, t, col);
        }
    }

    /// <summary>Arc of a circle; angles in radians, raylib convention (y down, clockwise positive).</summary>
    public static void Arc(Vector2 c, float r, float a0, float a1, Color color, float thickness = Thickness)
    {
        int steps = Math.Max(12, (int)(r * MathF.Abs(a1 - a0) / 2.5f));
        var pts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float a = a0 + (a1 - a0) * i / steps;
            pts[i] = c + r * new Vector2(MathF.Cos(a), MathF.Sin(a));
        }
        Polyline(pts, false, color, thickness);
    }

    /// <summary>An ellipse with radii <paramref name="rx"/> and <paramref name="ry"/> about <paramref name="c"/>, turned <paramref name="rotation"/> radians.</summary>
    public static void Ellipse(Vector2 c, float rx, float ry, Color color, float thickness = Thickness, float rotation = 0f)
    {
        float perimeter = MathF.PI * (3f * (rx + ry) - MathF.Sqrt((3f * rx + ry) * (rx + 3f * ry)));
        int steps = Math.Max(24, (int)(perimeter / 2.5f));
        float cs = MathF.Cos(rotation), sn = MathF.Sin(rotation);
        var pts = new Vector2[steps];
        for (int i = 0; i < steps; i++)
        {
            float a = MathF.Tau * i / steps;
            var d = new Vector2(rx * MathF.Cos(a), ry * MathF.Sin(a));
            if (rotation != 0f) d = new Vector2(d.X * cs - d.Y * sn, d.X * sn + d.Y * cs);
            pts[i] = c + d;
        }
        Polyline(pts, true, color, thickness);
    }

    /// <summary>Dashes along a sampled curve, by arc length.</summary>
    public static void Polyline(IReadOnlyList<Vector2> pts, bool closed, Color color, float thickness = Thickness)
    {
        int m = pts.Count;
        if (m < 2) return;
        int segs = closed ? m : m - 1;
        var cum = new float[segs + 1];
        for (int i = 0; i < segs; i++) cum[i + 1] = cum[i] + Vector2.Distance(pts[i], pts[(i + 1) % m]);
        float len = cum[segs];
        if (len < 1f) return;

        float dash = DashLength, gap = GapLength, t = thickness;
        int n;
        float period;
        if (closed)
        {
            n = Math.Max(3, (int)MathF.Round(len / (dash + gap)));
            period = len / n;
            dash = period * dash / (dash + gap);
        }
        else
        {
            n = Math.Max(1, (int)MathF.Round((len + gap) / (dash + gap)));
            float k = (len + gap) / (n * (dash + gap));
            dash *= k;
            period = (dash / k + gap) * k;
        }

        var col = color;
        for (int i = 0; i < n; i++)
        {
            float s0 = i * period, s1 = MathF.Min(len, s0 + dash);
            DrawSub(pts, cum, m, s0, s1, t, col);
        }
    }

    private static Vector2 At(IReadOnlyList<Vector2> pts, float[] cum, int m, float s)
    {
        int segs = cum.Length - 1;
        int i = 0;
        while (i < segs - 1 && cum[i + 1] < s) i++;
        float segLen = cum[i + 1] - cum[i];
        float u = segLen > 1e-5f ? Math.Clamp((s - cum[i]) / segLen, 0f, 1f) : 0f;
        return Vector2.Lerp(pts[i], pts[(i + 1) % m], u);
    }

    private static void DrawSub(IReadOnlyList<Vector2> pts, float[] cum, int m, float s0, float s1, float t, Color col)
    {
        var prev = At(pts, cum, m, s0);
        DrawCircleV(prev, t / 2, col);
        int segs = cum.Length - 1;
        for (int i = 1; i < segs; i++)
        {
            if (cum[i] <= s0) continue;
            if (cum[i] >= s1) break;
            var v = pts[i % m];
            DrawLineEx(prev, v, t, col);
            DrawCircleV(v, t / 2, col);
            prev = v;
        }
        var end = At(pts, cum, m, s1);
        DrawLineEx(prev, end, t, col);
        DrawCircleV(end, t / 2, col);
    }

    private static void Capsule(Vector2 p, Vector2 q, float t, Color col)
    {
        DrawLineEx(p, q, t, col);
        DrawCircleV(p, t / 2, col);
        DrawCircleV(q, t / 2, col);
    }
}
