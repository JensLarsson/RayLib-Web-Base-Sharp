#pragma warning disable RS0030   // the mouse comes from raylib in pixels; this turns it into dp

namespace Engine;

/// <summary>
/// Desktop pointer input: the mouse through raylib, plus pen samples with pressure and tilt pushed in by
/// <see cref="WindowsInk"/> (or a test). A pen also moves the system mouse, so while a pen is in range, or
/// was just used, the mouse is ignored for drawing: its echoes would double the stroke. The cursor for
/// pressing controls always follows the mouse, which the pen moves too. A pen that leaves its range takes
/// the cursor with it, though the mouse stays where it left it, until the mouse is moved.
/// </summary>
public sealed class DesktopPointer : IPointerSource
{
    /// <summary>How far the mouse has to move, in dp, to count as a mouse again after the pen left it.</summary>
    private const float MouseWakes = 3f;

    private readonly List<PointerSample> _pen = new();
    private bool _penInRange;
    private double _lastPenTime = -10;
    /// <summary>Where the pen left the mouse: no cursor there until the mouse itself moves away.</summary>
    private Vector2? _parked;

    /// <summary>Stand-in pressure for the mouse, which reports none.</summary>
    public float MousePressure { get; set; } = 0.6f;

    /// <summary>Pen samples waiting for <see cref="Collect"/> (tests check that nothing is left behind).</summary>
    public int PendingCount => _pen.Count;

    /// <summary>
    /// A test's cursor, in dp, standing in for the mouse while set: pushed pen samples draw but move no mouse, so a
    /// test presses a control this way. Null gives the cursor back to the mouse.
    /// </summary>
    public (Vector2 Position, bool Down)? TestCursor { get; set; }

    public (Vector2 Position, bool Down) Cursor => TestCursor ?? (Mouse, IsMouseButtonDown(MouseButton.Left));

    public bool HasCursor => TestCursor != null || _penInRange || (_parked == null && IsCursorOnScreen());

    private static Vector2 Mouse => GetMousePosition() / Screen.Density;

    /// <summary>One pen sample, its position in dp; <paramref name="time"/> defaults to now.</summary>
    public void PushPen(float x, float y, float pressure, float tiltX, float tiltY, bool down, double? time = null)
    {
        _penInRange = true;
        _lastPenTime = GetTime();
        _pen.Add(new PointerSample
        {
            Pos = new Vector2(x, y),
            Pressure = pressure,
            TiltX = tiltX,
            TiltY = tiltY,
            Time = time ?? GetTime(),
            Down = down,
            IsPen = true,
        });
    }

    /// <summary>The pen came into hover range above the tablet, or left it.</summary>
    public void SetPenInRange(bool inRange)
    {
        _penInRange = inRange;
        _lastPenTime = GetTime();
    }

    public void Collect(List<PointerSample> dst)
    {
        dst.Clear();
        double now = GetTime();

        // A pen near the surface also produces legacy mouse events; ignore those echoes. Where they leave
        // the mouse is where the pen was last seen, which is no cursor once the pen has gone.
        bool penActive = _penInRange || now - _lastPenTime < 0.5;
        if (penActive) _parked = Mouse;
        else if (_parked is Vector2 p && Vector2.Distance(Mouse, p) > MouseWakes) _parked = null;

        if (_pen.Count > 0)
        {
            dst.AddRange(_pen);
            _pen.Clear();
            return;
        }
        if (penActive) return;

        bool down = IsMouseButtonDown(MouseButton.Left);
        dst.Add(new PointerSample
        {
            Pos = Mouse,
            Pressure = down ? MousePressure : 0,
            Time = now,
            Down = down,
            IsPen = false,
        });
    }
}
