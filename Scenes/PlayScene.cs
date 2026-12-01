using Engine;

namespace RayLibWebBase.Scenes;

/// <summary>
/// A round: the ball drops in and bounces, the Throw button throws it back up, and every throw is counted. The button
/// at the top right swaps the ball for the next kind (<see cref="Balls"/>).
/// </summary>
public sealed class PlayScene : IScene
{
    private readonly Stats _stats;
    private readonly ISounds _sounds;
    private readonly Action _onBack;
    private readonly Ball _ball = new(Balls.All[0]);
    private readonly Button _throw = new(Theme.Primary);
    private readonly Button _back = new(Theme.Quiet);
    private readonly Button _next = new(Theme.Quiet);

    /// <param name="sounds">For the buttons, the throw and the ball landing.</param>
    /// <param name="onBack">Back to the title; the Back button and Escape call it.</param>
    public PlayScene(Stats stats, ISounds sounds, Action onBack)
    {
        _stats = stats;
        _sounds = sounds;
        _onBack = onBack;
    }

    // For the self-test: the ball, and where the buttons were placed last.
    internal Ball Ball => _ball;
    internal Rectangle ThrowButton => _throw.Bounds;
    internal Rectangle BackButton => _back.Bounds;
    internal Rectangle NextBallButton => _next.Bounds;

    /// <summary>A fresh round: the ball drops in from above.</summary>
    public void Start() => _ball.Drop(_ball.Kind, 300);

    public void Update(in FrameInput input)
    {
        if (_back.Update(new Rectangle(12, 12, 88, 44)) || IsKeyPressed(KeyboardKey.Escape))
        {
            _sounds.Play(Sfx.Tap);
            _onBack();
            return;
        }
        if (_next.Update(NextBounds()))
        {
            _sounds.Play(Sfx.Tap);
            _ball.Drop(Balls.After(_ball.Kind), 300);
        }
        var throwBounds = new Rectangle(Screen.Width / 2 - 90, Floor() + 40, 180, 52);
        if (_throw.Update(throwBounds) || IsKeyPressed(KeyboardKey.Space))
        {
            _ball.Throw();
            _stats.AddThrow();
            _sounds.Play(Sfx.Throw);
        }

        // A landing sounds louder the harder it is, and higher the smaller the ball.
        float landed = _ball.Step(input.Dt);
        if (landed > 0) _sounds.Play(Sfx.Bounce, MathF.Min(1, landed / 1400), pitch: 28 / _ball.Kind.Radius);
    }

    public void Draw()
    {
        ClearBackground(Theme.Ground);
        float middle = Screen.Width / 2, floor = Floor();
        var kind = _ball.Kind;

        // The floor, the ball's shadow (smaller and fainter the higher the ball is) and the ball.
        DrawLineEx(new Vector2(24, floor), new Vector2(Screen.Width - 24, floor), 2, Colors.WithAlpha(Theme.Ink, 0.2f));
        float near = 1f - Math.Clamp(_ball.Height / 500f, 0f, 0.8f);
        DrawEllipse((int)middle, (int)floor, kind.Radius * near, 5 * near, Colors.WithAlpha(Color.Black, 0.45f * near));
        DrawCircleV(new Vector2(middle, floor - (kind.Radius + _ball.Height)), kind.Radius, kind.Color);

        _throw.Draw("Throw");
        _back.Draw("Back");
        _next.Draw(kind.Name);
        Theme.Text(_stats.Summary, 15, middle, _throw.Bounds.Y + _throw.Bounds.Height + 16, Colors.WithAlpha(Theme.Ink, 0.6f));
    }

    /// <summary>The ball button, top right, as wide as the ball's name.</summary>
    private Rectangle NextBounds()
    {
        float width = Theme.Width(_ball.Kind.Name, Theme.Quiet.LabelSize) + 32;
        return new Rectangle(Screen.Width - 12 - width, 12, width, 44);
    }

    /// <summary>Where the floor is on screen: near the bottom, with room under it for the button.</summary>
    private static float Floor() => Screen.Height - 170;
}
