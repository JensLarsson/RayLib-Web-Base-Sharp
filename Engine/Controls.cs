namespace Engine;

/// <summary>
/// Immediate-mode controls: each control asks <see cref="Tap"/> every frame whether it was pressed. A
/// control fires when the pointer lifts over it, and only if the press began on it, so a press that slides
/// off does nothing. While held, every control is drawn <see cref="Sink"/> lower (<see cref="Sunk(Rectangle, bool)"/>),
/// so a press feels as if it pushes the control down. Call <see cref="BeginFrame"/> once per frame, before any control.
/// </summary>
public static class Controls
{
    /// <summary>How much lower a held control is drawn.</summary>
    public const float Sink = 1;

    /// <summary>Where a control at <paramref name="r"/> is drawn: <see cref="Sink"/> lower while <paramref name="held"/>.</summary>
    public static Rectangle Sunk(Rectangle r, bool held) => held ? new Rectangle(r.X, r.Y + Sink, r.Width, r.Height) : r;

    /// <summary>Where a control placed at <paramref name="p"/> is drawn: <see cref="Sink"/> lower while <paramref name="held"/>.</summary>
    public static Vector2 Sunk(Vector2 p, bool held) => held ? new Vector2(p.X, p.Y + Sink) : p;

    /// <summary>The cursor this frame, as handed to <see cref="BeginFrame"/>.</summary>
    public static Vector2 Pointer { get; private set; }
    public static bool Down { get; private set; }
    /// <summary>The cursor went down this frame.</summary>
    public static bool Pressed { get; private set; }
    /// <summary>The cursor came up this frame: controls fire now.</summary>
    public static bool Released { get; private set; }

    /// <summary>
    /// While true, controls asked neither hover nor fire: something drawn over them later in the frame, such as
    /// an open menu, has the pointer. Back to false at every <see cref="BeginFrame"/>, unless the pointer is on
    /// what was claimed in the frame before (<see cref="Claim"/>).
    /// </summary>
    public static bool Covered { get; set; }

    /// <summary>Where every control asked so far this frame is (<see cref="Tap"/>, <see cref="Drag(Rectangle, out bool)"/>), for <see cref="OverControl"/>.</summary>
    private static readonly List<Rectangle> _controls = new();
    /// <summary>A control of its own shape (<see cref="Drag(bool, out bool)"/>) had the pointer this frame.</summary>
    private static bool _shapedHover;

    /// <summary>
    /// A control asked so far this frame lies under <paramref name="p"/>, or one of its own shape had the pointer: a
    /// press at <paramref name="p"/> is a control's, not the ground's. Whatever draws on the ground beneath the controls
    /// asks this last in the frame, for each press, to start a stroke only where nothing else takes it.
    /// </summary>
    public static bool OverControl(Vector2 p)
    {
        if (_shapedHover) return true;
        foreach (var r in _controls)
            if (CheckCollisionPointRec(p, r)) return true;
        return false;
    }

    private static int _idCounter, _pressedId;
    private static Rectangle? _claim;
    /// <summary>
    /// The pointer is on no control: a finger that has lifted (from the frame after, so the control it lifted from
    /// still fires), or a mouse or pen that has left the window. A finger leaves its place behind as the cursor, and
    /// the control there would otherwise look hovered until the next touch.
    /// </summary>
    private static bool _away;

    /// <summary>
    /// Once per frame, before any control: where the cursor is, whether it is down, and whether there is a cursor
    /// (<see cref="IPointerSource.HasCursor"/>): false for a finger, which is only on the screen while it touches.
    /// </summary>
    public static void BeginFrame(Vector2 cursor, bool down, bool hasCursor = true)
    {
        Pressed = down && !Down;
        Released = !down && Down;
        _away = !hasCursor && !down && !Released;
        Pointer = cursor;
        Down = down;
        Covered = _claim is Rectangle claimed && CheckCollisionPointRec(cursor, claimed);
        _claim = null;
        _controls.Clear();
        _shapedHover = false;
        _idCounter = 0;
        if (!Down && !Released) _pressedId = 0;
    }

    /// <summary>
    /// An invisible control over <paramref name="r"/>; true on the frame it fires. Controls are told apart
    /// by the order they are asked in, so ask them in the same order every frame.
    /// </summary>
    public static bool Tap(Rectangle r, out bool hover, out bool held)
    {
        int id = ++_idCounter;
        _controls.Add(r);
        hover = !Covered && !_away && CheckCollisionPointRec(Pointer, r);
        if (hover && Pressed) _pressedId = id;
        held = Down && _pressedId == id && hover;
        return Released && _pressedId == id && hover;
    }

    /// <summary>
    /// Claims <paramref name="r"/> for the next frame, for something drawn over the other controls but asked in
    /// among them, such as a text field's menu: while the pointer is on it, that frame begins
    /// <see cref="Covered"/>, so the controls beneath stay still, whether asked before it or after. The owner
    /// asks its own controls with Covered lifted, and claims again every frame it is shown.
    /// </summary>
    public static void Claim(Rectangle r) => _claim = r;

    /// <summary>
    /// An invisible control that is dragged, such as a slider, of a shape the caller tests itself: <paramref name="over"/>
    /// says the pointer is on it. True every frame from a press on it until the pointer lifts, wherever the pointer goes
    /// meanwhile. Asked in order with the others, as <see cref="Tap"/> is.
    /// </summary>
    public static bool Drag(bool over, out bool hover)
    {
        int id = ++_idCounter;
        hover = !Covered && !_away && over;
        _shapedHover |= hover;
        if (hover && Pressed) _pressedId = id;
        return Down && _pressedId == id;
    }

    /// <summary>A dragged control over <paramref name="r"/>, as <see cref="Drag(bool, out bool)"/>; where it is counts for <see cref="OverControl"/>.</summary>
    public static bool Drag(Rectangle r, out bool hover)
    {
        _controls.Add(r);
        return Drag(CheckCollisionPointRec(Pointer, r), out hover);
    }
}
