namespace Engine;

/// <summary>Points and lines in the plane: what System.Numerics leaves out.</summary>
public static class Geometry
{
    /// <summary>Where <paramref name="p"/> falls along the line through a and b: 0 at a, 1 at b.</summary>
    public static float ProjectT(Vector2 p, Vector2 a, Vector2 b)
    {
        float d2 = Vector2.DistanceSquared(a, b);
        return d2 < 1e-6f ? 0 : Vector2.Dot(p - a, b - a) / d2;
    }

    /// <summary>The distance from <paramref name="p"/> to the segment from a to b.</summary>
    public static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Math.Clamp(ProjectT(p, a, b), 0f, 1f);
        return Vector2.Distance(p, a + (b - a) * t);
    }

    /// <summary>Where the line through a and b crosses the line through c and d; null when they are parallel.</summary>
    public static Vector2? Intersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        // In doubles: nearly parallel lines meet very far away, and the point is still needed as a direction.
        double rx = b.X - a.X, ry = b.Y - a.Y, sx = d.X - c.X, sy = d.Y - c.Y;
        double cross = rx * sy - ry * sx;
        if (Math.Abs(cross) < 1e-9 * Math.Sqrt((rx * rx + ry * ry) * (sx * sx + sy * sy))) return null;
        double t = ((c.X - a.X) * sy - (c.Y - a.Y) * sx) / cross;
        return new Vector2((float)(a.X + t * rx), (float)(a.Y + t * ry));
    }
}
