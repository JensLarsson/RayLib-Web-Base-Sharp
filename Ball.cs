namespace RayLibWebBase;

/// <summary>
/// The ball in play, as simulation only: what kind it is and where it is. It knows nothing of the screen; the scene
/// decides where and how to draw it, and what a landing sounds like.
/// </summary>
public sealed class Ball(BallKind kind)
{
    public BallKind Kind { get; private set; } = kind;

    public BallState State { get; private set; }

    /// <summary>The ball's height above the floor.</summary>
    public float Height => State.Height;

    /// <summary>Resting on the floor.</summary>
    public bool Resting => State is { Height: 0, Speed: 0 };

    /// <summary>Holds a ball of <paramref name="kind"/> <paramref name="height"/> up, still, to drop from there.</summary>
    public void Drop(BallKind kind, float height)
    {
        Kind = kind;
        State = new(height, 0);
    }

    public void Throw() => State = State with { Speed = Kind.ThrowSpeed };

    /// <summary>Moves the ball on by <paramref name="dt"/> seconds, as its kind moves; how fast it hit the floor if it landed, else 0.</summary>
    public float Step(float dt)
    {
        var before = State;
        State = Kind.Move(before, dt);
        return before.Speed < 0 && State.Height == 0 ? -before.Speed : 0;
    }
}
