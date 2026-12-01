namespace Engine;

/// <summary>Easing curves for animation: they map progress from 0 to 1 onto eased progress.</summary>
public static class Easing
{
    /// <summary>Slow at both ends (cubic).</summary>
    public static float CubicInOut(float u) => u < 0.5f ? 4f * u * u * u : 1f - MathF.Pow(-2f * u + 2f, 3f) / 2f;

    /// <summary>Fast start, gentle stop (cubic). <paramref name="u"/> is clamped to 0..1.</summary>
    public static float CubicOut(float u) => 1f - MathF.Pow(1f - Math.Clamp(u, 0f, 1f), 3f);

    /// <summary>CSS cubic-bezier(x1, y1, x2, y2) evaluated at <paramref name="x"/> (0..1).</summary>
    public static float CubicBezier(float x1, float y1, float x2, float y2, float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        float t = x;
        for (int i = 0; i < 8; i++)
        {
            float u = 1 - t;
            float bx = 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t - x;
            float dx = 3 * u * u * x1 + 6 * u * t * (x2 - x1) + 3 * t * t * (1 - x2);
            if (MathF.Abs(dx) < 1e-5f) break;
            t = Math.Clamp(t - bx / dx, 0f, 1f);
        }
        float v = 1 - t;
        return 3 * v * v * t * y1 + 3 * v * t * t * y2 + t * t * t;
    }
}
