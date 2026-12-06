using Engine;

namespace RayLibWebBase;

/// <summary>
/// Starts the game in a desktop window or in the browser page, and puts it together: this is the one place that
/// decides which implementation of each service the game gets. Nothing else makes services or picks between them.
/// </summary>
public static class Program
{
    /// <summary>The title also names the folder the desktop build keeps its data in.</summary>
    private static readonly HostOptions Window = new("RayLib Web Base", 1280, 800);

    // On the desktop args come from the command line (--fresh); in the browser the page turns its address's query into
    // the same arguments (?fresh), so switches work alike on both.
    [STAThread]
    public static void Main(string[] args)
    {
        // --fresh: a first run that saves nothing, leaving what is saved alone. --mute: no sound.
        bool fresh = args.Contains("--fresh"), mute = args.Contains("--mute");
#if BROWSER
        // The browser build also runs in the Android and iOS apps (Android/, iOS/): there, haptics and ads are the phone's.
        WebHost.Start(Window, (pointer, storage, keyboard) =>
            Compose(pointer, keyboard, fresh ? new MemoryStorage() : storage, mute ? new NoSounds() : new Sounds(),
                new BrowserHaptics(), new BrowserAds()));
#else
        var (pointer, storage, keyboard) = DesktopHost.Open(Window, args);
        if (args.Contains("--selftest"))
        {
            // The self-test puts its own games together, from stand-ins (SelfTest.cs).
            Environment.ExitCode = new SelfTest(pointer, keyboard).Run(args) ? 0 : 1;
            DesktopHost.Close();
            return;
        }
        ISounds sounds = mute ? new NoSounds() : new Sounds();
        var game = Compose(pointer, keyboard, fresh ? new MemoryStorage() : storage, sounds, new NoHaptics(), new NoAds());
        DesktopHost.Run(game);
        game.Dispose();
        sounds.Dispose();
        DesktopHost.Close();
#endif
    }

    /// <summary>
    /// The game and what it is made of: the platform's input, the sounds, the haptics, the ads, and what is kept
    /// between runs, loaded from <paramref name="storage"/>. A new service is made here and handed in.
    /// </summary>
    internal static Game Compose(IPointerSource pointer, ITextInput keyboard, IStorage storage, ISounds sounds,
        IHaptics haptics, IAds ads) =>
        new(pointer, keyboard, sounds, haptics, ads, Stats.Load(storage), Player.Load(storage));
}
