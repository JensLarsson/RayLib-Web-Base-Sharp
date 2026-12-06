namespace RayLibWebBase;

/// <summary>A ball at one moment: how high it is above the floor, and how fast it is going up (falling is negative), per second.</summary>
public readonly record struct BallState(float Height, float Speed);

/// <summary>Moves a ball on by <paramref name="dt"/> seconds: where it is after, from where it was.</summary>
public delegate BallState Motion(BallState ball, float dt);

/// <summary>
/// A kind of ball: what it is called, how big it is, its colour, how fast a throw sends it up, and how it moves. The
/// kinds there are are the values of <see cref="Balls"/>. The numbers are data. How it moves is a function, because
/// kinds don't only differ in numbers: a beach ball moves by different rules from a rubber one, as the air slows it
/// down.
/// </summary>
public sealed record BallKind(string Name, float Radius, Color Color, float ThrowSpeed, Motion Move);

/// <summary>
/// Every kind of ball in the game, in the order the round's ball button goes through them. A new kind is one more
/// value here, and in <see cref="All"/>. Its motion is one of the functions below with its own numbers, or a new one.
/// </summary>
public static class Balls
{
    public static readonly BallKind Rubber = new("Rubber ball", 28, new Color(255, 196, 61, 255), 1400,
        (ball, dt) => Falling(ball, dt, gravity: 2400, keep: 0.6f));

    /// <summary>Small and lively: higher, and it bounces for longer.</summary>
    public static readonly BallKind Tennis = new("Tennis ball", 18, new Color(214, 232, 76, 255), 1500,
        (ball, dt) => Falling(ball, dt, gravity: 2400, keep: 0.72f));

    /// <summary>Big and light: the air slows it, so it drifts down and lands softly.</summary>
    public static readonly BallKind Beach = new("Beach ball", 44, new Color(96, 172, 255, 255), 1700,
        (ball, dt) => Drifting(ball, dt, gravity: 1200, drag: 0.004f, keep: 0.55f));

    public static readonly IReadOnlyList<BallKind> All = [Rubber, Tennis, Beach];

    /// <summary>
    /// The prize for watching an ad, in the phone apps that have them: the liveliest ball of all. Not one of
    /// <see cref="All"/>, so the ball button never brings it; after it comes the first of them.
    /// </summary>
    public static readonly BallKind Golden = new("Golden ball", 30, new Color(255, 215, 0, 255), 1800,
        (ball, dt) => Falling(ball, dt, gravity: 2400, keep: 0.8f));

    /// <summary>The kind after <paramref name="kind"/> in <see cref="All"/>, round to the first after the last.</summary>
    public static BallKind After(BallKind kind)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i] == kind) return All[(i + 1) % All.Count];
        return All[0];
    }

    /// <summary>Off a bounce slower than this, per second, a ball stays down.</summary>
    private const float RestSpeed = 60;

    /// <summary>Falls under <paramref name="gravity"/> alone, and keeps <paramref name="keep"/> of its speed at each bounce.</summary>
    private static BallState Falling(BallState ball, float dt, float gravity, float keep)
    {
        float speed = ball.Speed - gravity * dt;
        return Land(ball.Height + speed * dt, speed, keep);
    }

    /// <summary>
    /// Falls under <paramref name="gravity"/> with the air pushing against it, harder the faster it goes
    /// (<paramref name="drag"/> times its speed squared), so that it soon falls no faster than a drift.
    /// </summary>
    private static BallState Drifting(BallState ball, float dt, float gravity, float drag, float keep)
    {
        float speed = ball.Speed - (gravity + drag * ball.Speed * MathF.Abs(ball.Speed)) * dt;
        return Land(ball.Height + speed * dt, speed, keep);
    }

    /// <summary>A ball at <paramref name="height"/>: above the floor it flies on; at or under it, it bounces back up with <paramref name="keep"/> of its speed, or rests.</summary>
    private static BallState Land(float height, float speed, float keep)
    {
        if (height > 0) return new(height, speed);
        float up = -speed * keep;
        return new(0, up < RestSpeed ? 0 : up);
    }
}
