using Engine;

namespace RayLibWebBase;

/// <summary>
/// The sample's round: a ball drops in and bounces, and Throw (or Space) throws it back up. The throws are counted,
/// and the count is kept between runs.
/// </summary>
public sealed class PlayScene(Game game) : IScene
{
    private static readonly Color Background = new(29, 32, 38, 255);   // #1D2026, as Web/index.html has it
    private static readonly Color Ink = new(236, 238, 242, 255);
    private static readonly Color Accent = new(255, 196, 61, 255);

    private const float BallSize = 28;      // the ball's radius
    private const float Gravity = 2400;     // how much faster the ball falls each second
    private const float Bounce = 0.6f;      // how much of its speed the ball keeps when it bounces
    private const float ThrowSpeed = 1400;  // how fast a throw sends it up

    private readonly Button _throw = new(new ButtonLook(game.Font, 18, Background, Accent) { Shadow = true });
    private readonly Button _back = new(new ButtonLook(game.Font, 16, Ink, Color.Blank));

    private float _height = 300;   // how high the ball is above the floor
    private float _speed;          // how fast it goes up; falling, it is negative
    private int _throws = int.TryParse(game.Storage.Read("throws"), out int saved) ? saved : 0;

    public void Update(float dt)
    {
        var safe = Screen.SafeArea;
        if (_back.Update(new Rectangle(safe.X + 12, safe.Y + 12, 88, 44)) || IsKeyPressed(KeyboardKey.Escape))
        {
            game.PlaySound("tap.wav", 0.5f);
            Back();
            return;
        }

        if (_throw.Update(new Rectangle(Middle - 90, Floor + 40, 180, 52)) || IsKeyPressed(KeyboardKey.Space))
        {
            _speed = ThrowSpeed;
            _throws++;
            game.Storage.Write("throws", _throws.ToString());
            game.PlaySound("throw.wav", 0.6f);
            game.Haptics.Play(Haptic.Tap);
        }

        // The ball falls faster and faster. At the floor it bounces back up with some of the speed it hit it with,
        // until that is too little to bounce, and it rests.
        float falling = -_speed;
        _speed -= Gravity * dt;
        _height += _speed * dt;
        if (_height <= 0)
        {
            _height = 0;
            _speed = falling * Bounce > 60 ? falling * Bounce : 0;
            if (falling > 0)
            {
                // The harder it lands, the louder; a firm landing is felt too.
                float hard = MathF.Min(1, falling / 1400);
                game.PlaySound("bounce.wav", 0.9f * hard);
                if (hard > 0.1f) game.Haptics.Play(Haptic.Impact, hard);
            }
        }
    }

    public void Draw()
    {
        ClearBackground(Background);
        var safe = Screen.SafeArea;

        // The floor, the ball's shadow (smaller and fainter the higher the ball is), and the ball.
        DrawLineEx(new Vector2(safe.X + 24, Floor), new Vector2(safe.X + safe.Width - 24, Floor), 2, Colors.WithAlpha(Ink, 0.2f));
        float near = 1f - Math.Clamp(_height / 500f, 0f, 0.8f);
        DrawEllipse((int)Middle, (int)Floor, BallSize * near, 5 * near, Colors.WithAlpha(Color.Black, 0.45f * near));
        DrawCircleV(new Vector2(Middle, Floor - BallSize - _height), BallSize, Accent);

        _throw.Draw("Throw");
        _back.Draw("Back");
        string count = _throws == 1 ? "Thrown once" : $"Thrown {_throws} times";
        Text.DrawCentred(game.Font, 15, count, Middle, _throw.Bounds.Y + _throw.Bounds.Height + 16, Colors.WithAlpha(Ink, 0.6f));
    }

    /// <summary>Back to the title: the Back button, Escape, and Android's back button.</summary>
    public bool Back()
    {
        game.Show(new TitleScene(game));
        return true;
    }

    /// <summary>The middle of the safe area, across: where the ball falls.</summary>
    private static float Middle => Screen.SafeArea.X + Screen.SafeArea.Width / 2;

    /// <summary>Where the floor is: near the bottom of the safe area, with room under it for the button.</summary>
    private static float Floor => Screen.SafeArea.Y + Screen.SafeArea.Height - 170;
}
