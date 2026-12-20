using Engine;

namespace RayLibWebBase;

/// <summary>The sample's first screen: a greeting, and a button to play.</summary>
public sealed class TitleScene(Game game) : IScene
{
    private static readonly Color Background = new(29, 32, 38, 255);   // #1D2026, as Web/index.html has it
    private static readonly Color Ink = new(236, 238, 242, 255);
    private static readonly Color Accent = new(255, 196, 61, 255);

    private readonly Button _play = new(new ButtonLook(game.Font, 18, Background, Accent) { Shadow = true });
    private float _time;

    public void Update(float dt)
    {
        _time += dt;

        if (_play.Update(new Rectangle(Middle - 90, Top + 80, 180, 52)) || IsKeyPressed(KeyboardKey.Enter))
        {
            game.PlaySound("tap.wav", 0.5f);
            game.Show(new PlayScene(game));
        }
    }

    public void Draw()
    {
        ClearBackground(Background);

        // The greeting slides down and fades in.
        float shown = Easing.CubicOut(_time / 0.8f);
        Text.DrawCentred(game.Font, 40, "Hello, Raylib", Middle, Top - 24 * (1 - shown), Colors.WithAlpha(Ink, shown));

        _play.Draw("Play");
    }

    /// <summary>The middle of the safe area, across: the part of the screen a phone's bars and camera don't cover.</summary>
    private static float Middle => Screen.SafeArea.X + Screen.SafeArea.Width / 2;

    private static float Top => Screen.SafeArea.Y + Screen.SafeArea.Height * 0.35f;
}
