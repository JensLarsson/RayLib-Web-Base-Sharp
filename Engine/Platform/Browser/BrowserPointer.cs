namespace Engine;

/// <summary>
/// Browser pointer input: every pen, mouse and touch event comes from the page as a Pointer Event (see
/// main.js), so the cursor and the drawing samples follow the same pointer.
/// </summary>
public sealed class BrowserPointer : IPointerSource
{
    private readonly List<PointerSample> _pending = new();
    private Vector2 _pos;
    private bool _down;
    private bool _hasCursor;
    /// <summary>A press has come that no frame has seen yet.</summary>
    private bool _pressUnseen;
    /// <summary>It was let go already: the cursor goes up after the frame that sees the press.</summary>
    private bool _releaseLater;

    /// <summary>Stand-in pressure for a mouse or a finger, which report none.</summary>
    public float MousePressure { get; set; } = 0.6f;

    public (Vector2 Position, bool Down) Cursor => (_pos, _down);

    public bool HasCursor => _hasCursor;

    /// <summary>A pointer event, in canvas device pixels.</summary>
    public void Push(float x, float y, float pressure, float tiltX, float tiltY, bool down, bool isPen, bool isTouch)
    {
        _pos = new Vector2(x, y) / Screen.Density;   // the page sends device pixels
        // A tap shorter than a frame, quick or on a slow phone, would come and go between two frames, and the
        // controls, which look at the cursor once a frame, would never see it. It stays down for one frame.
        if (down && !_down) _pressUnseen = true;
        if (!down && _pressUnseen) _releaseLater = true;
        else _down = down;
        if (down) _releaseLater = false;
        _hasCursor = !isTouch;
        _pending.Add(new PointerSample
        {
            Pos = _pos,
            Pressure = isPen ? pressure : down ? MousePressure : 0f,
            TiltX = tiltX,
            TiltY = tiltY,
            Time = GetTime(),
            Down = down,
            IsPen = isPen,
        });
    }

    /// <summary>The pointer left the canvas, or the pen its hover range.</summary>
    public void Leave() => _hasCursor = false;

    /// <summary>After every frame (WebHost): the press it saw is seen, and a release that waited for it comes now.</summary>
    internal void EndFrame()
    {
        _pressUnseen = false;
        if (!_releaseLater) return;
        _releaseLater = false;
        _down = false;
    }

    public void Collect(List<PointerSample> dst)
    {
        dst.Clear();
        dst.AddRange(_pending);
        _pending.Clear();
    }
}
