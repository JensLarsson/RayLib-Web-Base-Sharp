namespace Engine;

/// <summary>One pointer sample. Pen samples arrive at the tablet's report rate; mouse once per frame.</summary>
public struct PointerSample
{
    public Vector2 Pos;
    public float Pressure;   // 0..1
    public float TiltX, TiltY;
    public double Time;      // seconds (raylib GetTime clock)
    public bool Down;
    public bool IsPen;
}

/// <summary>
/// Where pointer input comes from: a mouse, a pen or a finger, depending on the platform. Drawing reads
/// every sample (a pen reports many per frame); controls read the cursor once per frame.
/// </summary>
public interface IPointerSource
{
    /// <summary>The cursor for pressing controls: its position in window pixels and whether it is down.</summary>
    (Vector2 Position, bool Down) Cursor { get; }

    /// <summary>
    /// A pen or a mouse is over the window, touching or hovering, so there is a cursor to draw at
    /// <see cref="Cursor"/>'s position. False once it leaves the window or the pen's hover range, and for
    /// touch: a finger is nowhere between touches.
    /// </summary>
    bool HasCursor { get; }

    /// <summary>Moves the samples that came in since the last call into <paramref name="dst"/>, oldest first.</summary>
    void Collect(List<PointerSample> dst);
}
