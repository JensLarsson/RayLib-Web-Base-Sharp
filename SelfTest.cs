#if !BROWSER
using Engine;

namespace RayLibWebBase;

/// <summary>
/// The self-test: plays the game through with a stand-in pointer, checks it does what it should, and saves a
/// screenshot of each screen. It puts the game together with <see cref="Program.Compose"/>, as a normal run does, but
/// from stand-ins: silence for the sounds, and a blank storage it can look into, so it leaves the saved record alone.
/// Every frame moves on a fixed 1/60 s, however long it took, so two runs of the same code give the same screenshots.
/// Run with: dotnet run -- --selftest [--out DIR] (default: shots). The exit code is 1 if a check failed.
/// </summary>
internal sealed class SelfTest(DesktopPointer pointer, ITextInput keyboard) : IGame
{
    private const float Dt = 1f / 60f;

    /// <summary>Where the stand-in cursor waits between taps: off every control, so the screenshots show none under it.</summary>
    private static readonly Vector2 Aside = new(-100, -100);

    private readonly List<string> _failed = new();
    private IGame? _game;
    private string _out = "shots";
    private string? _shot;

    /// <returns>True if every check passed.</returns>
    public bool Run(string[] args)
    {
        int at = Array.IndexOf(args, "--out");
        if (at >= 0 && at + 1 < args.Length) _out = args[at + 1];
        Directory.CreateDirectory(_out);
        // As fast as the machine goes: each frame is Dt in the game whatever it takes on the clock.
        DesktopHost.SetFrameCap(0);
        pointer.TestCursor = (Aside, false);

        BallChecks();
        var storage = new MemoryStorage();
        FirstRun(storage);
        NextRun(storage);

        pointer.TestCursor = null;
        Console.WriteLine(_failed.Count == 0
            ? $"[selftest] every check passed; screenshots in {Path.GetFullPath(_out)}"
            : $"[selftest] {_failed.Count} failed:\n  " + string.Join("\n  ", _failed));
        return _failed.Count == 0;
    }

    // ---- the checks -------------------------------------------------------------------------

    /// <summary>The balls on their own, no screen needed: every kind comes to rest, and a throw lifts it.</summary>
    private void BallChecks()
    {
        foreach (var kind in Balls.All)
        {
            var ball = new Ball(kind);
            ball.Drop(kind, 300);
            for (int k = 0; k < 10 * 60 && !ball.Resting; k++) ball.Step(Dt);
            Check($"a dropped {kind.Name} comes to rest within ten seconds", ball.Resting);
            ball.Throw();
            for (int k = 0; k < 12; k++) ball.Step(Dt);
            Check($"a thrown {kind.Name} is in the air a fifth of a second later", ball.Height > kind.Radius);
        }
    }

    /// <summary>A first run at phone size: the title, a round, three throws, the next ball, and back to the title.</summary>
    private void FirstRun(IStorage storage)
    {
        var game = Open(390, 844, storage);
        Frames(60);
        Shot("01_title.png");
        Check("the game opens on the title", game.Scene == game.TitleScene);

        Tap(game.TitleScene.PlayButton);
        Check("Play opens a round", game.Scene == game.PlayScene);
        var round = game.PlayScene;
        Frames(4 * 60);
        Check("the ball drops in and comes to rest", round.Ball.Resting);
        Shot("02_round.png");

        // Each throw from the floor: one in the air sends the ball higher still, soon off the top of the screen.
        for (int k = 0; k < 3; k++)
        {
            WaitFor(() => round.Ball.Resting);
            Tap(round.ThrowButton);
        }
        Check("three throws are counted and saved", storage.Read("throws") == "3");
        Frames(15);
        Shot("03_thrown.png");

        Tap(round.NextBallButton);
        Check("the ball button brings the next kind of ball", round.Ball.Kind == Balls.After(Balls.All[0]));
        Frames(30);
        Shot("04_next_ball.png");

        Tap(round.BackButton);
        Check("Back goes to the title", game.Scene == game.TitleScene);
        Frames(60);
        Shot("05_title_after_round.png");
        game.Dispose();
    }

    /// <summary>The next run, on the first run's storage, at desktop size: what was saved is there, and the #play link opens a round.</summary>
    private void NextRun(IStorage storage)
    {
        // A name, as if typed on the title: the test doesn't type, as typing on the desktop comes from the real keyboard.
        Player.Load(storage).Rename("  Ada ");
        Check("the throws are kept for the next run", Stats.Load(storage).Throws == 3);
        Check("so is the name, without the spaces round it", Player.Load(storage).Name == "Ada");

        var game = Open(1280, 800, storage);
        Frames(60);
        Shot("06_desktop_title.png");
        game.OpenLink("play");
        Check("the #play link opens a round", game.Scene == game.PlayScene);
        Frames(60);
        Shot("07_desktop_round.png");
        game.Dispose();
    }

    // ---- running the game -------------------------------------------------------------------

    /// <summary>A window <paramref name="width"/> by <paramref name="height"/>, and a game in it put together from stand-ins, over <paramref name="storage"/>.</summary>
    private Game Open(int width, int height, IStorage storage)
    {
        DesktopHost.Resize(width, height);
        var game = Program.Compose(pointer, keyboard, storage, new NoSounds());
        _game = game;
        Frames(3);
        return game;
    }

    /// <summary>The game's frame, then the screenshot asked for, if any: taken before the frame ends, while it is still on screen.</summary>
    public void Frame(float dt)
    {
        _game?.Frame(dt);
        if (_shot == null) return;
        // Draw what is still batched, so the screenshot has all of it. ExportImage takes the path as given.
        Rlgl.DrawRenderBatchActive();
        var image = LoadImageFromScreen();
        ExportImage(image, _shot);
        UnloadImage(image);
        _shot = null;
    }

    public void OpenLink(string link) => _game?.OpenLink(link);

    public void Dispose()
    {
    }

    private void Frames(int count)
    {
        for (int k = 0; k < count; k++) DesktopHost.Frame(this, Dt);
    }

    /// <summary>Runs frames until <paramref name="done"/>, or for ten seconds at most.</summary>
    private void WaitFor(Func<bool> done)
    {
        for (int k = 0; k < 10 * 60 && !done(); k++) Frames(1);
    }

    private void Shot(string name)
    {
        _shot = Path.Combine(_out, name);
        Frames(1);
    }

    /// <summary>A tap on the control in <paramref name="bounds"/>: the cursor moved to its middle, pressed for two frames and let go.</summary>
    private void Tap(Rectangle bounds)
    {
        var at = new Vector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        pointer.TestCursor = (at, false);
        Frames(1);
        pointer.TestCursor = (at, true);
        Frames(2);
        pointer.TestCursor = (at, false);
        Frames(1);
        pointer.TestCursor = (Aside, false);
    }

    private void Check(string what, bool passed)
    {
        Console.WriteLine($"  {(passed ? "ok  " : "FAIL")}  {what}");
        if (!passed) _failed.Add(what);
    }
}
#endif
