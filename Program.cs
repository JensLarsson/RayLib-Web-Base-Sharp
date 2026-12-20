using Engine;

namespace RayLibWebBase;

/// <summary>Opens the window, in a desktop window or in the browser page, and starts the game in it.</summary>
public static class Program
{
    /// <summary>The title also names the folder the desktop build keeps its data in.</summary>
    private static readonly HostOptions Window = new("RayLib Web Base", 1280, 800);

    // On the desktop args come from the command line (--fresh); in the browser the page turns its address's query into
    // the same arguments (?fresh), so switches work alike on both.
    [STAThread]
    public static void Main(string[] args)
    {
        // --fresh: a run that saves nothing, leaving what is saved alone. --mute: no sound.
        bool fresh = args.Contains("--fresh"), mute = args.Contains("--mute");
#if BROWSER
        // The browser build also runs in the Android and iOS apps (Android/, iOS/): there, haptics are the phone's.
        WebHost.Start(Window, (pointer, storage, keyboard) =>
            new Game(pointer, keyboard, fresh ? new MemoryStorage() : storage, new BrowserHaptics(), mute));
#else
        var (pointer, storage, keyboard) = DesktopHost.Open(Window, args);
        var game = new Game(pointer, keyboard, fresh ? new MemoryStorage() : storage, new NoHaptics(), mute);
        DesktopHost.Run(game);
        game.Dispose();
        DesktopHost.Close();
#endif
    }
}
