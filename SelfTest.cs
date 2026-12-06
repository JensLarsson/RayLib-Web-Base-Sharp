#if !BROWSER
using Engine;

namespace RayLibWebBase;

/// <summary>
/// The self-test: plays the game through with a stand-in pointer, checks it does what it should, and saves a
/// screenshot of each screen. It puts the game together with <see cref="Program.Compose"/>, as a normal run does, but
/// from stand-ins: silence for the sounds, a blank storage it can look into, so it leaves the saved record alone, and
/// at phone size, haptics it can look into and ads that need no network. Every frame moves on a fixed 1/60 s, however
/// long it took, so two runs of the same code give the same screenshots.
/// Run with: dotnet run -- --selftest [--out DIR] (default: shots). The exit code is 1 if a check failed.
/// </summary>
internal sealed class SelfTest(DesktopPointer pointer, ITextInput keyboard) : IGame
{
    private const float Dt = 1f / 60f;

    /// <summary>Where the stand-in cursor waits between taps: off every control, so the screenshots show none under it.</summary>
    private static readonly Vector2 Aside = new(-100, -100);

    /// <summary>A phone's insets, an iPhone's: the status bar round the camera at the top, the home indicator at the bottom.</summary>
    private static readonly Insets Phone = new(59, 0, 34, 0);

    private readonly List<string> _failed = new();
    private IGame? _game;
    private string _out = "shots";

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
        ControlChecks();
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
        foreach (var kind in Balls.All.Append(Balls.Golden))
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

    /// <summary>
    /// The controls on their own: a finger's tap fires the control it lifts from and leaves it looking as it did, not
    /// hovered, though the finger's place stays the cursor; a mouse that stays over it after a click hovers it.
    /// </summary>
    private void ControlChecks()
    {
        var button = new Rectangle(0, 0, 100, 50);
        bool Ask(bool down, bool hasCursor, out bool hover)
        {
            Controls.BeginFrame(new Vector2(50, 25), down, hasCursor);
            return Controls.Tap(button, out hover, out _);
        }

        Ask(true, false, out _);
        bool fired = Ask(false, false, out _);
        Ask(false, false, out bool hover);
        Check("a finger's tap fires the control it lifts from, and leaves it unhovered", fired && !hover);

        Ask(true, true, out _);
        fired = Ask(false, true, out _);
        Ask(false, true, out hover);
        Check("a mouse's click fires it too, and the mouse, still over it, hovers it", fired && hover);
        Controls.BeginFrame(Aside, false);
    }

    /// <summary>
    /// A first run at phone size, as in the phone apps built with ads: the title, a round, three throws, the next
    /// ball, a golden ball for an ad, and back to the title, by its button and by the phone's.
    /// </summary>
    private void FirstRun(IStorage storage)
    {
        var ads = new StandInAds(Phone);
        var haptics = new StandInHaptics();
        DesktopHost.SetInsets(Phone);
        var game = Open(390, 844, storage, ads, haptics);
        Frames(60);
        Shot("01_title.png");
        Check("the game opens on the title", game.Scene == game.TitleScene);
        Check("the title shows a banner, and its room comes off the safe area", ads.Banner && Screen.Insets.Bottom > Phone.Bottom);
        Check("the title's buttons are inside the safe area, so above the banner",
            Inside(game.TitleScene.PlayButton) && Inside(game.TitleScene.PrivacyButton));
        Tap(game.TitleScene.PrivacyButton);
        Check("where the law wants it, the title has a way back to the choices about ads", ads.PrivacyShown);

        Tap(game.TitleScene.PlayButton);
        Check("Play opens a round", game.Scene == game.PlayScene);
        var round = game.PlayScene;
        Frames(4 * 60);
        Check("a round has no banner", !ads.Banner && Screen.Insets == Phone);
        Check("the ball drops in and comes to rest", round.Ball.Resting);
        Check("the round's buttons are inside the safe area",
            Inside(round.BackButton) && Inside(round.NextBallButton) && Inside(round.GoldenBallButton) && Inside(round.ThrowButton));
        Shot("02_round.png");

        // Each throw from the floor: one in the air sends the ball higher still, soon off the top of the screen.
        for (int k = 0; k < 3; k++)
        {
            WaitFor(() => round.Ball.Resting);
            Tap(round.ThrowButton);
        }
        Check("three throws are counted and saved", storage.Read("throws") == "3");
        Check("a throw is felt", haptics.Played.Contains(Haptic.Tap));
        Frames(15);
        Shot("03_thrown.png");
        WaitFor(() => round.Ball.Resting);
        Check("so is a landing", haptics.Played.Contains(Haptic.Impact));

        Tap(round.NextBallButton);
        Check("the ball button brings the next kind of ball", round.Ball.Kind == Balls.After(Balls.All[0]));
        Frames(30);
        Shot("04_next_ball.png");

        Check("a golden ball is offered while an ad is ready", round.GoldenBallOffered);
        Tap(round.GoldenBallButton);
        Frames(2);
        Check("an ad watched to the end brings the golden ball", round.Ball.Kind == Balls.Golden && haptics.Played.Contains(Haptic.Success));
        Check("and the offer goes while it is in play", !round.GoldenBallOffered);
        Frames(60);
        Shot("05_golden_ball.png");

        Tap(round.BackButton);
        Check("Back goes to the title", game.Scene == game.TitleScene);
        Frames(60);
        Shot("06_title_after_round.png");

        Tap(game.TitleScene.PlayButton);
        Check("the phone's back goes from a round to the title", game.Back() && game.Scene == game.TitleScene);
        Check("and at the title it is left to the phone, which puts the app away", !game.Back());
        game.Dispose();
        DesktopHost.SetInsets(default);
    }

    /// <summary>
    /// The next run, on the first run's storage, at desktop size, without ads or haptics: what was saved is there, the
    /// #play link opens a round, and no golden ball is offered.
    /// </summary>
    private void NextRun(IStorage storage)
    {
        // A name, as if typed on the title: the test doesn't type, as typing on the desktop comes from the real keyboard.
        Player.Load(storage).Rename("  Ada ");
        Check("the throws are kept for the next run", Stats.Load(storage).Throws == 3);
        Check("so is the name, without the spaces round it", Player.Load(storage).Name == "Ada");

        var game = Open(1280, 800, storage, new NoAds(), new NoHaptics());
        Frames(60);
        Shot("07_desktop_title.png");
        game.OpenLink("play");
        Check("the #play link opens a round", game.Scene == game.PlayScene);
        Frames(60);
        Check("without ads, no golden ball is offered", !game.PlayScene.GoldenBallOffered);
        Shot("08_desktop_round.png");
        game.Dispose();
    }

    // ---- running the game -------------------------------------------------------------------

    /// <summary>
    /// A window <paramref name="width"/> by <paramref name="height"/>, and a game in it put together from stand-ins, over
    /// <paramref name="storage"/>, with <paramref name="ads"/> and <paramref name="haptics"/>.
    /// </summary>
    private Game Open(int width, int height, IStorage storage, IAds ads, IHaptics haptics)
    {
        DesktopHost.Resize(width, height);
        var game = Program.Compose(pointer, keyboard, storage, new NoSounds(), haptics, ads);
        _game = game;
        Frames(3);
        return game;
    }

    public void Frame(float dt) => _game?.Frame(dt);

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

    /// <summary>A screenshot of the next frame, as the window shows it: the phone's insets darkened, if any.</summary>
    private void Shot(string name)
    {
        DesktopHost.Screenshot(Path.Combine(_out, name));
        Frames(1);
    }

    /// <summary>The control placed at <paramref name="bounds"/> is wholly inside the safe area.</summary>
    private static bool Inside(Rectangle bounds)
    {
        var safe = Screen.SafeArea;
        return bounds.Width > 0 && bounds.X >= safe.X && bounds.Y >= safe.Y
            && bounds.X + bounds.Width <= safe.X + safe.Width && bounds.Y + bounds.Height <= safe.Y + safe.Height;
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

    // ---- stand-ins --------------------------------------------------------------------------

    /// <summary>
    /// Ads as the phone apps have them, but with no network: a banner 50 tall whose room comes off the bottom of the
    /// safe area while it shows, as the apps' does, a rewarded ad always ready and always watched to the end, and the
    /// law asking for the privacy choices.
    /// </summary>
    private sealed class StandInAds(Insets phone) : IAds
    {
        public bool Banner { get; private set; }
        public bool PrivacyShown { get; private set; }

        public bool Available => true;

        public void ShowBanner()
        {
            Banner = true;
            DesktopHost.SetInsets(phone with { Bottom = phone.Bottom + 50 });
        }

        public void HideBanner()
        {
            Banner = false;
            DesktopHost.SetInsets(phone);
        }

        public bool RewardReady => true;
        public Task<bool> ShowRewarded() => Task.FromResult(true);
        public bool PrivacyChoicesRequired => true;
        public void ShowPrivacyChoices() => PrivacyShown = true;
    }

    /// <summary>Haptics that keep what was played, for the checks.</summary>
    private sealed class StandInHaptics : IHaptics
    {
        public List<Haptic> Played { get; } = new();
        public void Play(Haptic haptic, float strength = 1f) => Played.Add(haptic);
    }
}
#endif
