using Engine;

namespace RayLibWebBase.Scenes;

/// <summary>The first screen: a greeting, the throws so far, the player's name to type, and a button to play.</summary>
public sealed class TitleScene : IScene
{
    private readonly Stats _stats;
    private readonly Player _player;
    private readonly ITextInput _keyboard;
    private readonly ISounds _sounds;
    private readonly IAds _ads;
    private readonly Action _onPlay;
    private readonly TextField _name;
    private readonly Button _play = new(Theme.Primary);
    private readonly Button _privacy = new(Theme.Quiet);
    private float _time;
    /// <summary>How far the screen is moved up, out of the way of a phone's keyboard.</summary>
    private float _lift;

    /// <param name="keyboard">The platform's typing, for the name field.</param>
    /// <param name="sounds">For the Play button.</param>
    /// <param name="ads">For the button back to the player's choices about ads, where the law wants one.</param>
    /// <param name="onPlay">Starts a round; the Play button and Enter call it.</param>
    public TitleScene(Stats stats, Player player, ITextInput keyboard, ISounds sounds, IAds ads, Action onPlay)
    {
        _stats = stats;
        _player = player;
        _keyboard = keyboard;
        _sounds = sounds;
        _ads = ads;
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
        var playBounds = new Rectangle(Middle - 90, FieldBounds(_lift).Y + 48 + 24, 180, 52);
        if (_play.Update(playBounds) || (!_keyboard.HasFocus && IsKeyPressed(KeyboardKey.Enter)))
        {
            _sounds.Play(Sfx.Tap);
            _onPlay();
        }

        // At the foot of the safe area, so above the banner too.
        if (_ads.PrivacyChoicesRequired && _privacy.Update(PrivacyBounds()))
        {
            _sounds.Play(Sfx.Tap);
            _ads.ShowPrivacyChoices();
        }
    }

    // For the self-test: where the buttons were placed last.
    internal Rectangle PlayButton => _play.Bounds;
    internal Rectangle PrivacyButton => _privacy.Bounds;

    public void Draw()
    {
        ClearBackground(Theme.Ground);
        float top = Top - _lift;

        // The greeting slides down and fades in, and shrinks to fit a long name.
        float enter = Easing.CubicOut(_time / 0.8f);
        string greeting = _player.Name.Length > 0 ? $"Hello, {_player.Name}" : "Hello, Raylib";
        float size = MathF.Min(40, 40 * (Screen.SafeArea.Width - 48) / Theme.Width(greeting, 40));
        Theme.Text(greeting, size, Middle, top - 24 * (1 - enter), Colors.WithAlpha(Theme.Ink, enter));
        Theme.Text(_stats.Summary, 16, Middle, top + 64, Colors.WithAlpha(Theme.Ink, 0.6f * enter));
        _play.Draw("Play");
        if (_ads.PrivacyChoicesRequired) _privacy.Draw(PrivacyLabel);
        Theme.Draw(_name);   // last: its menu opens over what is around it
    }

    private const string PrivacyLabel = "Privacy choices";

    /// <summary>The middle of the safe area, across.</summary>
    private static float Middle => Screen.SafeArea.X + Screen.SafeArea.Width / 2;

    private static float Top => Screen.SafeArea.Y + Screen.SafeArea.Height * 0.28f;

    private static Rectangle FieldBounds(float lift)
    {
        float width = MathF.Min(320, Screen.SafeArea.Width - 48);
        return new Rectangle(Middle - width / 2, Top + 112 - lift, width, 48);
    }

    private static Rectangle PrivacyBounds()
    {
        var safe = Screen.SafeArea;
        float width = Theme.Width(PrivacyLabel, Theme.Quiet.LabelSize) + 32;
        return new Rectangle(Middle - width / 2, safe.Y + safe.Height - 12 - 44, width, 44);
    }
}
