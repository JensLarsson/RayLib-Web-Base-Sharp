using Engine;
using RayLibWebBase.Scenes;

namespace RayLibWebBase;

/// <summary>
/// The game: holds what lasts the whole run (the services it was given, the scenes) and runs the current scene once
/// per frame, Update first, then Draw. Scenes ask to switch through the callbacks they are given, so none of them needs
/// to know the others, or this class. It holds no game rules, and makes no services: <see cref="Program"/> hands them in.
/// </summary>
public sealed class Game : IGame
{
    private readonly IPointerSource _pointer;
    private readonly ISounds _sounds;
    private readonly IAds _ads;
    private readonly List<PointerSample> _samples = new();
    private readonly TitleScene _title;
    private readonly PlayScene _play;
    private IScene _scene;

    /// <param name="pointer">Pen, mouse and touch, for the controls and for anything drawn or dragged.</param>
    /// <param name="keyboard">The platform's typing, for text fields.</param>
    /// <param name="sounds">What is heard.</param>
    /// <param name="haptics">What is felt, in the phone apps.</param>
    /// <param name="ads">The banner on the title, and the rewarded ad for a golden ball, in the phone apps built with ads.</param>
    /// <param name="stats">The throws so far, and where new ones are saved.</param>
    /// <param name="player">The player's name, and where a new one is saved.</param>
    public Game(IPointerSource pointer, ITextInput keyboard, ISounds sounds, IHaptics haptics, IAds ads, Stats stats, Player player)
    {
        _pointer = pointer;
        _sounds = sounds;
        _ads = ads;
        _title = new TitleScene(stats, player, keyboard, sounds, ads, onPlay: Play);
        _play = new PlayScene(stats, sounds, haptics, ads, onBack: ShowTitle);
        _scene = _title;
    }

    // For the self-test: the scene showing, and the scenes themselves.
    internal IScene Scene => _scene;
    internal TitleScene TitleScene => _title;
    internal PlayScene PlayScene => _play;

    /// <summary>A link into the game: /#play opens a round straight away.</summary>
    public void OpenLink(string link)
    {
        if (link == "play") Play();
    }

    /// <summary>Android's back: from a round back to the title. At the title there is nothing to go back to.</summary>
    public bool Back()
    {
        if (_scene != _play) return false;
        ShowTitle();
        return true;
    }

    public void Frame(float dt)
    {
        // This frame's input: the cursor, which controls read, and every pen, mouse and touch sample since the
        // last frame, for scenes that draw or drag. Drained every frame, so nothing old piles up.
        var (cursor, down) = _pointer.Cursor;
        Controls.BeginFrame(cursor, down, _pointer.HasCursor);
        _pointer.Collect(_samples);

        // dt is capped so that after a stall (a hidden tab, a dragged window) the game carries on, not jumps.
        dt = MathF.Min(dt, 0.1f);

        // The title has a banner along its bottom, where the apps have ads; a round has the whole screen. The ads take
        // the same call again as no change, and the banner's room comes off the safe area (Screen.SafeArea).
        if (_scene == _title) _ads.ShowBanner();
        else _ads.HideBanner();

        // A frame updates and draws the same scene; one that asks to switch is replaced from the next frame.
        var scene = _scene;
        scene.Update(new FrameInput(dt, _samples));
        scene.Draw();
        _sounds.Update(dt);
    }

    private void ShowTitle() => _scene = _title;

    private void Play()
    {
        _play.Start();
        _scene = _play;
    }

    /// <summary>Nothing to let go of: the services were made by <see cref="Program"/>, which disposes them.</summary>
    public void Dispose()
    {
    }
}
