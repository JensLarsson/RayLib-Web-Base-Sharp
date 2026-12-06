using Engine;

namespace RayLibWebBase.Scenes;

/// <summary>
/// A round: the ball drops in and bounces, the Throw button throws it back up, and every throw is counted. The button
/// at the top right swaps the ball for the next kind (<see cref="Balls"/>). In the phone apps built with ads, a button
/// under it offers a golden ball for watching one.
/// </summary>
public sealed class PlayScene : IScene
{
    private readonly Stats _stats;
    private readonly ISounds _sounds;
    private readonly IHaptics _haptics;
    private readonly IAds _ads;
    private readonly Action _onBack;
    private readonly Ball _ball = new(Balls.All[0]);
    private readonly Button _throw = new(Theme.Primary);
    private readonly Button _back = new(Theme.Quiet);
    private readonly Button _next = new(Theme.Quiet);
    private readonly Button _golden = new(Theme.Quiet);
    /// <summary>The rewarded ad showing for a golden ball, until it closes.</summary>
    private Task<bool>? _watching;
    private bool _offered;

    /// <param name="sounds">For the buttons, the throw and the ball landing.</param>
    /// <param name="haptics">For the throw and the ball landing, felt as well as heard.</param>
    /// <param name="ads">For the golden ball: a rewarded ad.</param>
    /// <param name="onBack">Back to the title; the Back button and Escape call it.</param>
    public PlayScene(Stats stats, ISounds sounds, IHaptics haptics, IAds ads, Action onBack)
    {
        _stats = stats;
        _sounds = sounds;
        _haptics = haptics;
        _ads = ads;
        _onBack = onBack;
    }

    // For the self-test: the ball, and where the buttons were placed last.
    internal Ball Ball => _ball;
    internal Rectangle ThrowButton => _throw.Bounds;
    internal Rectangle BackButton => _back.Bounds;
    internal Rectangle NextBallButton => _next.Bounds;
    internal Rectangle GoldenBallButton => _golden.Bounds;
    internal bool GoldenBallOffered => _offered;

    /// <summary>A fresh round: the ball drops in from above.</summary>
    public void Start() => _ball.Drop(_ball.Kind, 300);

    public void Update(in FrameInput input)
    {
        var safe = Screen.SafeArea;
        if (_back.Update(new Rectangle(safe.X + 12, safe.Y + 12, 88, 44)) || IsKeyPressed(KeyboardKey.Escape))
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
        var throwBounds = new Rectangle(Middle - 90, Floor() + 40, 180, 52);
        if (_throw.Update(throwBounds) || IsKeyPressed(KeyboardKey.Space))
        {
            _ball.Throw();
            _stats.AddThrow();
            _sounds.Play(Sfx.Throw);
            _haptics.Play(Haptic.Tap);
        }

        // The golden ball comes once its ad has been watched to the end; closed early, the ad gives nothing. It is
        // offered while an ad is ready to show, and the ball in play isn't golden already. Asked last of the controls,
        // as it comes and goes: the others are told apart by the order they are asked in.
        if (_watching is { IsCompleted: true } watched)
        {
            if (watched.IsCompletedSuccessfully && watched.Result)
            {
                _ball.Drop(Balls.Golden, 300);
                _haptics.Play(Haptic.Success);
            }
            _watching = null;
        }
        _offered = _ads.RewardReady && _watching == null && _ball.Kind != Balls.Golden;
        if (_offered && _golden.Update(GoldenBounds()))
        {
            _sounds.Play(Sfx.Tap);
            _watching = _ads.ShowRewarded();
        }

        // A landing sounds louder the harder it is, and higher the smaller the ball; a firm one is felt too.
        float landed = _ball.Step(input.Dt);
        if (landed > 0)
        {
            float hard = MathF.Min(1, landed / 1400);
            _sounds.Play(Sfx.Bounce, hard, pitch: 28 / _ball.Kind.Radius);
            if (hard > 0.1f) _haptics.Play(Haptic.Impact, hard);
        }
    }

    public void Draw()
    {
        ClearBackground(Theme.Ground);
        var safe = Screen.SafeArea;
        float floor = Floor();
        var kind = _ball.Kind;

        // The floor, the ball's shadow (smaller and fainter the higher the ball is) and the ball.
        DrawLineEx(new Vector2(safe.X + 24, floor), new Vector2(safe.X + safe.Width - 24, floor), 2, Colors.WithAlpha(Theme.Ink, 0.2f));
        float near = 1f - Math.Clamp(_ball.Height / 500f, 0f, 0.8f);
        DrawEllipse((int)Middle, (int)floor, kind.Radius * near, 5 * near, Colors.WithAlpha(Color.Black, 0.45f * near));
        DrawCircleV(new Vector2(Middle, floor - (kind.Radius + _ball.Height)), kind.Radius, kind.Color);

        _throw.Draw("Throw");
        _back.Draw("Back");
        _next.Draw(kind.Name);
        if (_offered) _golden.Draw(GoldenLabel);
        Theme.Text(_stats.Summary, 15, Middle, _throw.Bounds.Y + _throw.Bounds.Height + 16, Colors.WithAlpha(Theme.Ink, 0.6f));
    }

    private const string GoldenLabel = "Watch an ad: golden ball";

    /// <summary>The middle of the safe area, across: where the ball falls.</summary>
    private static float Middle => Screen.SafeArea.X + Screen.SafeArea.Width / 2;

    /// <summary>The ball button, top right, as wide as the ball's name.</summary>
    private Rectangle NextBounds()
    {
        var safe = Screen.SafeArea;
        float width = Theme.Width(_ball.Kind.Name, Theme.Quiet.LabelSize) + 32;
        return new Rectangle(safe.X + safe.Width - 12 - width, safe.Y + 12, width, 44);
    }

    /// <summary>The golden ball's offer, under the top row, in the middle.</summary>
    private static Rectangle GoldenBounds()
    {
        float width = Theme.Width(GoldenLabel, Theme.Quiet.LabelSize) + 32;
        return new Rectangle(Middle - width / 2, Screen.SafeArea.Y + 68, width, 44);
    }

    /// <summary>Where the floor is on screen: near the bottom of the safe area, with room under it for the button.</summary>
    private static float Floor() => Screen.SafeArea.Y + Screen.SafeArea.Height - 170;
}
