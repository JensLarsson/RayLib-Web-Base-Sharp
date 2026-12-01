using System.Runtime.InteropServices;

namespace Engine;

/// <summary>
/// The audio device, and the sounds loaded into it. A <see cref="Clip"/> is made from the bytes of a sound file
/// (WAV, OGG or MP3), decoded once when it is loaded, so playing it later costs nothing but the mixing; a game
/// loads every clip as it starts and plays them with no delay after. A clip with several voices can sound again
/// before its last play has finished. A play can be put off for a moment (<see cref="Later"/>), to make a figure
/// of several clips; a <see cref="Loop"/> is a streamed sound that goes round while something goes on, at a
/// volume set as it goes. Call <see cref="Update"/> once per frame for both. Fails quietly, and stays silent,
/// where there is no audio device.
/// In the browser nothing can be heard before the page's first tap (browsers allow no sound until one), and
/// raylib's audio resumes on it by itself; until then a play is dropped, not queued, so what happened before the
/// tap does not all sound at once on it (<see cref="Unlocked"/>).
/// </summary>
public sealed class Audio : IDisposable
{
    private readonly List<Clip> _clips = new();
    private readonly List<Loop> _loops = new();
    private readonly List<(double At, Clip Clip, float Volume, float Pitch)> _later = new();
    private double _now;
    private bool _unlocked;
    private bool _disposed;

    public Audio()
    {
        try
        {
            InitAudioDevice();
            Ready = IsAudioDeviceReady();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Audio] no audio device: {ex.Message}");
        }
        if (!Ready) Console.WriteLine("[Audio] no audio device: sounds are off");
    }

    /// <summary>The device is open. Without it, every clip is silent.</summary>
    public bool Ready { get; }

    /// <summary>Sounds can be heard now: the device is open and, in the browser, the page has had its first tap.</summary>
    public bool Unlocked => Ready && (_unlocked || (_unlocked = AudioGate.Unlocked()));

    /// <summary>The device's volume, 0 to 1, over every clip.</summary>
    public float Volume
    {
        get => Ready ? GetMasterVolume() : 0f;
        set { if (Ready) SetMasterVolume(Math.Clamp(value, 0f, 1f)); }
    }

    /// <summary>
    /// Decodes a sound file's bytes into a clip. <paramref name="fileType"/> is the file's extension, ".ogg", ".wav"
    /// or ".mp3", which says how to decode it. A clip with more <paramref name="voices"/> than one can sound that
    /// many times over itself; with one, playing it again restarts it. A file that will not decode gives a silent clip.
    /// </summary>
    public Clip Load(string fileType, byte[] data, int voices = 1)
    {
        if (!Decode(fileType, data, out var wave)) return Clip.Silent;
        var clip = Keep(wave, voices);
        UnloadWave(wave);
        return clip;
    }

    /// <summary>
    /// Decodes a file that holds <paramref name="count"/> sounds of equal length, one after another, into that many
    /// clips: a strip, which saves a file and its header for every sound that comes in a set, such as the notes of
    /// a scale. Clips that would not decode are silent.
    /// </summary>
    public Clip[] LoadStrip(string fileType, byte[] data, int count, int voices = 1)
    {
        var clips = new Clip[Math.Max(1, count)];
        Array.Fill(clips, Clip.Silent);
        if (!Decode(fileType, data, out var wave)) return clips;
        int frames = (int)(wave.FrameCount / (uint)clips.Length);
        for (int i = 0; i < clips.Length; i++)
        {
            var part = WaveCopy(wave);
            WaveCrop(ref part, i * frames, (i + 1) * frames);
            clips[i] = Keep(part, voices);
            UnloadWave(part);
        }
        UnloadWave(wave);
        return clips;
    }

    /// <summary>
    /// A sound file's bytes as a loop: streamed, going round and round while it plays, at the volume and pitch set
    /// from frame to frame (<see cref="Loop.Set"/>). The bytes are kept, and pinned, for as long as the loop lives:
    /// the stream reads them as it goes. A file that will not open gives a silent loop.
    /// </summary>
    public unsafe Loop LoadLoop(string fileType, byte[] data)
    {
        if (!Ready) return Loop.Silent;
        var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
        var type = System.Text.Encoding.UTF8.GetBytes(fileType + "\0");
        Music music;
        fixed (byte* t = type) music = LoadMusicStreamFromMemory((sbyte*)t, (byte*)pin.AddrOfPinnedObject(), data.Length);
        if (music.FrameCount == 0)
        {
            pin.Free();
            Console.WriteLine($"[Audio] could not open a {fileType} loop of {data.Length} bytes");
            return Loop.Silent;
        }
        music.Looping = true;
        var loop = new Loop(this, music, pin);
        _loops.Add(loop);
        return loop;
    }

    /// <summary>Plays <paramref name="clip"/> in <paramref name="seconds"/> from now, at the next <see cref="Update"/> after that.</summary>
    public void Later(float seconds, Clip clip, float volume = 1f, float pitch = 1f) => _later.Add((_now + seconds, clip, volume, pitch));

    /// <summary>Once per frame, <paramref name="dt"/> seconds after the last: plays what was put off until now, in order, and feeds the loops.</summary>
    public void Update(float dt)
    {
        _now += dt;
        if (_later.Count > 0)
        {
            var due = _later.Where(l => l.At <= _now).OrderBy(l => l.At).ToList();
            _later.RemoveAll(l => l.At <= _now);
            foreach (var (_, clip, volume, pitch) in due) clip.Play(volume, pitch);
        }
        foreach (var loop in _loops) loop.Update();
    }

    private bool Decode(string fileType, byte[] data, out Wave wave)
    {
        wave = default;
        if (!Ready) return false;
        wave = LoadWaveFromMemory(fileType, data);
        if (wave.FrameCount > 0 && wave.SampleRate > 0) return true;
        Console.WriteLine($"[Audio] could not decode a {fileType} sound of {data.Length} bytes");
        return false;
    }

    /// <summary>A clip of <paramref name="wave"/>, which the caller still owns, with its own copy of the samples.</summary>
    private Clip Keep(Wave wave, int voices)
    {
        var clip = new Clip(this, LoadSoundFromWave(wave), Math.Max(1, voices), wave.FrameCount / (float)wave.SampleRate);
        _clips.Add(clip);
        return clip;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var loop in _loops) loop.Unload();
        _loops.Clear();
        foreach (var clip in _clips) clip.Unload();
        _clips.Clear();
        if (Ready) CloseAudioDevice();
    }
}

/// <summary>One sound, decoded and ready: see <see cref="Audio.Load"/>.</summary>
public sealed class Clip
{
    /// <summary>A clip that plays nothing: what a load gives where there is no device, or the file would not decode.</summary>
    internal static readonly Clip Silent = new(null, default, 0, 0f);

    private readonly Audio? _audio;
    /// <summary>The sound, then its aliases: the same samples, each able to play on its own.</summary>
    private readonly Sound[] _voices;
    private int _next;

    internal Clip(Audio? audio, Sound source, int voices, float seconds)
    {
        _audio = audio;
        Seconds = seconds;
        _voices = new Sound[voices];
        if (voices == 0) return;
        _voices[0] = source;
        for (int i = 1; i < voices; i++) _voices[i] = LoadSoundAlias(source);
    }

    /// <summary>How long the sound is, as made; 0 for a silent clip.</summary>
    public float Seconds { get; }

    /// <summary>
    /// Plays the clip at <paramref name="volume"/> (0 to 1) and <paramref name="pitch"/> times its own pitch (1 as
    /// made; 2 an octave up, and twice as fast), on a voice at rest, or the one that has been playing longest.
    /// </summary>
    public void Play(float volume = 1f, float pitch = 1f)
    {
        if (_audio is not { Unlocked: true } || _voices.Length == 0) return;
        int pick = -1;
        for (int i = 0; i < _voices.Length && pick < 0; i++)
        {
            int k = (_next + i) % _voices.Length;
            if (!IsSoundPlaying(_voices[k])) pick = k;
        }
        if (pick < 0) pick = _next;
        _next = (pick + 1) % _voices.Length;
        var voice = _voices[pick];
        SetSoundVolume(voice, Math.Clamp(volume, 0f, 1f));
        SetSoundPitch(voice, pitch);
        PlaySound(voice);
    }

    internal void Unload()
    {
        for (int i = _voices.Length - 1; i >= 1; i--) UnloadSoundAlias(_voices[i]);
        if (_voices.Length > 0) UnloadSound(_voices[0]);
    }
}

/// <summary>A streamed sound that goes round while something goes on: see <see cref="Audio.LoadLoop"/>.</summary>
public sealed class Loop
{
    /// <summary>A loop that plays nothing: what a load gives where there is no device, or the file would not open.</summary>
    internal static readonly Loop Silent = new(null, default, default);

    private readonly Audio? _audio;
    private Music _music;
    private GCHandle _pin;
    private bool _started, _playing;

    internal Loop(Audio? audio, Music music, GCHandle pin)
    {
        _audio = audio;
        _music = music;
        _pin = pin;
    }

    /// <summary>
    /// Sets the loop's <paramref name="volume"/> (0 to 1) and <paramref name="pitch"/> (1 as made) for the frames to
    /// come. At no volume it rests, costing nothing; it picks up where it was when the volume returns.
    /// </summary>
    public void Set(float volume, float pitch = 1f)
    {
        if (_audio == null) return;
        if (volume <= 0.0005f)
        {
            if (_playing) PauseMusicStream(_music);
            _playing = false;
            return;
        }
        if (!_playing)
        {
            if (!_audio.Unlocked) return;
            if (_started) ResumeMusicStream(_music);
            else PlayMusicStream(_music);
            _started = _playing = true;
        }
        SetMusicVolume(_music, Math.Clamp(volume, 0f, 1f));
        SetMusicPitch(_music, pitch);
    }

    internal void Update()
    {
        if (_playing) UpdateMusicStream(_music);
    }

    internal void Unload()
    {
        if (_audio != null) UnloadMusicStream(_music);
        if (_pin.IsAllocated) _pin.Free();
    }
}
