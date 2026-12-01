using System.Reflection;
using Engine;

namespace RayLibWebBase;

/// <summary>Every sound the game makes.</summary>
public enum Sfx { Tap, Throw, Bounce }

/// <summary>
/// What the game hears. Scenes are given one and call <see cref="Play"/>; which one they get is decided once, in
/// <see cref="Program"/>: <see cref="Sounds"/> for a normal run, <see cref="NoSounds"/> for the self-test and --mute.
/// </summary>
public interface ISounds : IDisposable
{
    /// <summary>Plays <paramref name="sfx"/> at <paramref name="volume"/> (0 to 1) and <paramref name="pitch"/> times its own pitch.</summary>
    void Play(Sfx sfx, float volume = 1f, float pitch = 1f);

    /// <summary>Once per frame, <paramref name="dt"/> seconds after the last.</summary>
    void Update(float dt);
}

/// <summary>No sound at all: the self-test runs silent, and --mute (?mute in the browser) too.</summary>
public sealed class NoSounds : ISounds
{
    public void Play(Sfx sfx, float volume = 1f, float pitch = 1f) { }
    public void Update(float dt) { }
    public void Dispose() { }
}

/// <summary>
/// The sounds themselves: the files in Assets/Sounds (make.py there makes them), embedded in the game and all decoded
/// as it starts, so none is decoded when first wanted. Opens the audio device; where there is none it stays silent.
/// In the browser nothing sounds until the page has been tapped once: the engine sees to that.
/// </summary>
public sealed class Sounds : ISounds
{
    /// <summary>
    /// How a sound is played: its file in Assets/Sounds, how loud it is in the mix, and how many voices it has: how many
    /// times it can sound over itself before the oldest is cut off.
    /// </summary>
    private readonly record struct Spec(string File, float Volume, int Voices);

    private static Spec Of(Sfx sfx) => sfx switch
    {
        Sfx.Tap => new("tap.wav", 0.5f, 2),
        Sfx.Throw => new("throw.wav", 0.6f, 2),
        Sfx.Bounce => new("bounce.wav", 0.9f, 3),
        _ => throw new ArgumentOutOfRangeException(nameof(sfx)),
    };

    private readonly Audio _audio = new();
    private readonly Dictionary<Sfx, Clip> _clips = new();

    public Sounds()
    {
        foreach (var sfx in Enum.GetValues<Sfx>())
        {
            var spec = Of(sfx);
            _clips[sfx] = _audio.Load(Path.GetExtension(spec.File), Read(spec.File), spec.Voices);
        }
    }

    public void Play(Sfx sfx, float volume = 1f, float pitch = 1f) => _clips[sfx].Play(volume * Of(sfx).Volume, pitch);

    public void Update(float dt) => _audio.Update(dt);

    public void Dispose() => _audio.Dispose();

    /// <summary>The bytes of <paramref name="file"/>, embedded under sounds/ (see the .csproj).</summary>
    private static byte[] Read(string file)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("sounds/" + file)
            ?? throw new FileNotFoundException($"The sound {file} is not embedded in the game: see Assets/Sounds and the .csproj.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
