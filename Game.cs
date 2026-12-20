using Engine;

namespace RayLibWebBase;

/// <summary>
/// The game: what every scene can use (storage, the keyboard, haptics, the font, the sounds), and the scene showing,
/// which it updates and draws once per frame. A scene is given the game, and moves on to another with
/// <see cref="Show"/>.
/// </summary>
public sealed class Game : IGame
{
    private readonly IPointerSource _pointer;
    private readonly List<PointerSample> _samples = new();
    private readonly Audio _audio = new();
    private readonly Dictionary<string, Clip> _sounds = new();
    private IScene _scene;

    public Game(IPointerSource pointer, ITextInput keyboard, IStorage storage, IHaptics haptics, bool mute)
    {
        _pointer = pointer;
        Keyboard = keyboard;
        Storage = storage;
        Haptics = haptics;
        if (mute) _audio.Volume = 0;
        LoadSounds();

        // The scene the game starts on.
        _scene = new TitleScene(this);
    }

    /// <summary>
    /// What is kept between runs: short text values by key. A file per key on the desktop, localStorage in the
    /// browser, and the app's own storage in the phone apps.
    /// </summary>
    public IStorage Storage { get; }

    /// <summary>The platform's typing, for text fields (Engine/TextFields).</summary>
    public ITextInput Keyboard { get; }

    /// <summary>What is felt, in the phone apps. Elsewhere it does nothing.</summary>
    public IHaptics Haptics { get; }

    /// <summary>The font in Assets/Fonts, with the accented letters too, for the names people type.</summary>
    public Typeface Font { get; } = Typeface.Embedded(typeof(Game).Assembly, "BricolageGrotesque-Regular.ttf", Typeface.LatinExtended);

    /// <summary>
    /// Every pen, mouse and touch sample since the last frame, oldest first, for scenes that draw or drag. Buttons
    /// don't need them: they read the cursor themselves.
    /// </summary>
    public IReadOnlyList<PointerSample> PointerSamples => _samples;

    /// <summary>
    /// Plays the sound in Assets/Sounds called <paramref name="file"/>, at <paramref name="volume"/> (0 to 1) and
    /// <paramref name="pitch"/> times its own pitch. In the browser nothing sounds until the page's first tap.
    /// </summary>
    public void PlaySound(string file, float volume = 1f, float pitch = 1f)
    {
        if (!_sounds.TryGetValue(file, out var clip))
            throw new ArgumentException($"There is no sound {file} in Assets/Sounds.", nameof(file));
        clip.Play(volume, pitch);
    }

    /// <summary>Shows <paramref name="scene"/> from the next frame on.</summary>
    public void Show(IScene scene) => _scene = scene;

    public void Frame(float dt)
    {
        // This frame's input: the cursor, which buttons read, and every pen, mouse and touch sample since the last
        // frame, for scenes that draw or drag. Drained every frame, so nothing old piles up.
        var (cursor, down) = _pointer.Cursor;
        Controls.BeginFrame(cursor, down, _pointer.HasCursor);
        _pointer.Collect(_samples);

        // dt is capped so that after a stall (a hidden tab, a dragged window) the game carries on, not jumps.
        dt = MathF.Min(dt, 0.1f);

        // A frame updates and draws the same scene; one shown meanwhile takes over from the next frame.
        var scene = _scene;
        scene.Update(dt);
        scene.Draw();
        _audio.Update(dt);
    }

    /// <summary>Android's back button or gesture: the scene showing decides (<see cref="IScene.Back"/>).</summary>
    public bool Back() => _scene.Back();

    /// <summary>The page was opened at a link into the game: <paramref name="link"/> is what came after the # in its address.</summary>
    public void OpenLink(string link)
    {
    }

    public void Dispose() => _audio.Dispose();

    /// <summary>
    /// Decodes every sound in Assets/Sounds as the game starts, so none is decoded when first played. The .csproj
    /// embeds them as sounds/&lt;file&gt;. Each can sound four times over itself.
    /// </summary>
    private void LoadSounds()
    {
        const string folder = "sounds/";
        var assembly = typeof(Game).Assembly;
        foreach (string name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(folder, StringComparison.Ordinal)) continue;
            using var stream = assembly.GetManifestResourceStream(name)!;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            string file = name[folder.Length..];
            _sounds[file] = _audio.Load(Path.GetExtension(file), bytes, voices: 4);
        }
    }
}
