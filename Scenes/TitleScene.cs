using Engine;

namespace RayLibWebBase.Scenes;

/// <summary>The first screen: a greeting, the throws so far, the player's name to type, and a button to play.</summary>
public sealed class TitleScene : IScene
{
    private readonly Stats _stats;
    private readonly Player _player;
    private readonly ITextInput _keyboard;
    private readonly ISounds _sounds;
    private readonly Action _onPlay;
    private readonly TextField _name;
    private readonly Button _play = new(Theme.Primary);
    private float _time;
    /// <summary>How far the screen is moved up, out of the way of a phone's keyboard.</summary>
    private float _lift;

    /// <param name="keyboard">The platform's typing, for the name field.</param>
    /// <param name="sounds">For the Play button.</param>
    /// <param name="onPlay">Starts a round; the Play button and Enter call it.</param>
    public TitleScene(Stats stats, Player player, ITextInput keyboard, ISounds sounds, Action onPlay)
    {
        _stats = stats;
        _player = player;
        _keyboard = keyboard;
        _sounds = sounds;
        _onPlay = onPlay;
        _name = new TextField(keyboard, Theme.Field, new TextFieldOptions
        {
            Placeholder = "Your name",
            MaxLength = 24,
            AutoComplete = "nickname",
            Capitals = Capitals.Words,
            Autocorrect = false,
        });
        _name.Text = player.Name;
    }

    public void Update(in FrameInput input)
    {
        _time += input.Dt;

        // While the name is typed on a phone, the screen moves up until the field is clear of the keyboard.
        var field = FieldBounds(0);
        float covered = Screen.Height - _keyboard.KeyboardInset;
        float lift = _name.Focused ? MathF.Max(0, field.Y + field.Height + 16 - covered) : 0;
        _lift += (lift - _lift) * MathF.Min(1, input.Dt * 12);

        var events = _name.Update(FieldBounds(_lift));
        if (events.Changed) _player.Rename(_name.Text);
        if (events.Submitted) _name.Blur();

        // Enter plays, unless it is the Enter that finished typing the name.
        var playBounds = new Rectangle(Screen.Width / 2 - 90, FieldBounds(_lift).Y + 48 + 24, 180, 52);
        if (_play.Update(playBounds) || (!_keyboard.HasFocus && IsKeyPressed(KeyboardKey.Enter)))
        {
            _sounds.Play(Sfx.Tap);
            _onPlay();
        }
    }

    /// <summary>Where the Play button was placed last (for the self-test).</summary>
    internal Rectangle PlayButton => _play.Bounds;

    public void Draw()
    {
        ClearBackground(Theme.Ground);
        float middle = Screen.Width / 2, top = Top - _lift;

        // The greeting slides down and fades in, and shrinks to fit a long name.
        float enter = Easing.CubicOut(_time / 0.8f);
        string greeting = _player.Name.Length > 0 ? $"Hello, {_player.Name}" : "Hello, Raylib";
        float size = MathF.Min(40, 40 * (Screen.Width - 48) / Theme.Width(greeting, 40));
        Theme.Text(greeting, size, middle, top - 24 * (1 - enter), Colors.WithAlpha(Theme.Ink, enter));
        Theme.Text(_stats.Summary, 16, middle, top + 64, Colors.WithAlpha(Theme.Ink, 0.6f * enter));
        _play.Draw("Play");
        Theme.Draw(_name);   // last: its menu opens over what is around it
    }

    private static float Top => Screen.Height * 0.28f;

    private static Rectangle FieldBounds(float lift)
    {
        float width = MathF.Min(320, Screen.Width - 48);
        return new Rectangle((Screen.Width - width) / 2, Top + 112 - lift, width, 48);
    }
}
