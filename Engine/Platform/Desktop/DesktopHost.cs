#pragma warning disable RS0030   // the host sizes the window in pixels and reads the display's density

using System.Globalization;

namespace Engine;

/// <summary>
/// Runs a game in a desktop window: <see cref="Open"/> makes the window, <see cref="Run"/> draws frames
/// until it is closed, <see cref="Close"/> closes it. With --size WIDTHxHEIGHT (in dp) the window opens at
/// that size, e.g. a phone's, centred on the monitor. With --density N the game is drawn at N pixels per
/// dp whatever the monitor's scale, to see a high-density screen on an ordinary one. With --insets
/// TOP,RIGHT,BOTTOM,LEFT (in dp) the window's edges are covered as a phone's are, by its bars and notch:
/// <see cref="Screen.Insets"/> says so, and the host darkens them over the game.
/// </summary>
public static class DesktopHost
{
    private static WindowsInk? _ink;   // the window calls into it, so it lives as long as the window
    private static DesktopTextInput? _text;
    private static FrameSynchronizationContext? _async;
    private static float? _fixedDensity;
    private static string? _screenshot;

    /// <summary>
    /// Opens the window and starts reading the pen. Returns the pointer input, storage in a folder named after
    /// the window, under the user's application data, and the keyboard and clipboard for text fields.
    /// </summary>
    public static (DesktopPointer Pointer, IStorage Storage, ITextInput Text) Open(HostOptions options, string[] args)
    {
        SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.VSyncHint);
        InitWindow(options.Width, options.Height, options.Title);
        _fixedDensity = Option(args, "--density") is string s && float.TryParse(s, CultureInfo.InvariantCulture, out float n) && n > 0 ? n : null;
        UpdateDensity();
        float d = Screen.Density;
        SetWindowMinSize((int)(options.MinWidth * d), (int)(options.MinHeight * d));
        if (Option(args, "--insets") is string insets) SetInsets(ParseInsets(insets));
        if (WindowSize(args) is (int dpW, int dpH)) Resize(dpW, dpH);
        else if (d != 1f)
        {
            // The starting size in dp, kept within the monitor.
            int m = GetCurrentMonitor();
            Resize((int)MathF.Min(options.Width, GetMonitorWidth(m) * 0.9f / d), (int)MathF.Min(options.Height, GetMonitorHeight(m) * 0.9f / d));
        }
        SetTargetFPS(options.TargetFps);
        SetExitKey(KeyboardKey.Null);
        if (options.HideCursor) HideCursor();

        var pointer = new DesktopPointer();
        if (OperatingSystem.IsWindows())
        {
            unsafe { _ink = WindowsInk.Install((IntPtr)GetWindowHandle(), pointer); }
        }
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), options.Title);
        _text = new DesktopTextInput();
        _async = FrameSynchronizationContext.Install();
        return (pointer, new FileStorage(folder), _text);
    }

    /// <summary>Draws frames until the window is closed.</summary>
    public static void Run(IGame game)
    {
        while (!WindowShouldClose())
        {
            Frame(game, GetFrameTime());
        }
    }

    /// <summary>One frame of <paramref name="game"/>; <see cref="Run"/> calls it, and so can a test that sets its own pace.</summary>
    public static void Frame(IGame game, float dt)
    {
        UpdateDensity();
        _async?.Run();
        Screen.Frame(game, dt, Overlay);
        _text?.EndFrame();
    }

    /// <summary>
    /// Covers the window's edges by <paramref name="insets"/> (in dp), as a phone's bars and notch cover its screen's,
    /// or uncovers them with <c>default</c>. --insets does it from the command line; a test can do it between frames.
    /// </summary>
    public static void SetInsets(Insets insets) => Screen.Insets = insets;

    /// <summary>Saves the next frame as a PNG at <paramref name="path"/>, as the window shows it: the game, and the darkened insets over it. For tests.</summary>
    public static void Screenshot(string path) => _screenshot = path;

    /// <summary>
    /// Caps the frame rate at <paramref name="fps"/>, or with 0 lets frames come as fast as the machine can make
    /// them. Either way they stop waiting for the display's refresh (vsync), so a cap above it holds. The window
    /// opens in step with the display, capped at <see cref="HostOptions.TargetFps"/>; this is for tests.
    /// </summary>
    public static void SetFrameCap(int fps)
    {
        ClearWindowState(ConfigFlags.VSyncHint);
        SetTargetFPS(fps);
    }

    /// <summary>Sizes the window to <paramref name="width"/> x <paramref name="height"/> dp and centres it on its monitor.</summary>
    public static void Resize(int width, int height)
    {
        float d = Screen.Density;
        int w = (int)MathF.Round(width * d), h = (int)MathF.Round(height * d), m = GetCurrentMonitor();
        SetWindowSize(w, h);
        SetWindowPosition((GetMonitorWidth(m) - w) / 2, (GetMonitorHeight(m) - h) / 2);
    }

    public static void Close()
    {
        CloseWindow();
        _ink = null;
        _text = null;
    }

    /// <summary>The monitor's scale, which changes when the window moves to another monitor, unless --density fixed it.</summary>
    private static void UpdateDensity() => Screen.Density = _fixedDensity ?? GetWindowScaleDPI().X;

    /// <summary>After the game's frame: the insets darkened, as what covers a phone's screen would hide them, and the screenshot asked for.</summary>
    private static void Overlay()
    {
        var i = Screen.Insets;
        if (i != default)
        {
            float w = Screen.Width, h = Screen.Height, middle = h - i.Top - i.Bottom;
            var shade = new Color(0, 0, 0, 140);
            DrawRectangleRec(new Rectangle(0, 0, w, i.Top), shade);
            DrawRectangleRec(new Rectangle(0, h - i.Bottom, w, i.Bottom), shade);
            DrawRectangleRec(new Rectangle(0, i.Top, i.Left, middle), shade);
            DrawRectangleRec(new Rectangle(w - i.Right, i.Top, i.Right, middle), shade);
        }
        if (_screenshot is string path)
        {
            // Draw what is still batched, so the screenshot has all of it. ExportImage takes the path as given.
            Rlgl.DrawRenderBatchActive();
            var image = LoadImageFromScreen();
            ExportImage(image, path);
            UnloadImage(image);
            _screenshot = null;
        }
    }

    /// <summary>--insets TOP,RIGHT,BOTTOM,LEFT in dp, as CSS orders them; one number for all four.</summary>
    private static Insets ParseInsets(string text)
    {
        var n = text.Split(',').Select(s => float.TryParse(s, CultureInfo.InvariantCulture, out float v) ? Math.Max(0, v) : 0).ToArray();
        if (n.Length == 1) return new Insets(n[0], n[0], n[0], n[0]);
        if (n.Length == 4) return new Insets(n[0], n[1], n[2], n[3]);
        Console.WriteLine($"--insets {text}: expected TOP,RIGHT,BOTTOM,LEFT in dp, or one number for all four; going on without.");
        return default;
    }

    /// <summary>The window size asked for with --size WIDTHxHEIGHT (in dp), if any.</summary>
    private static (int W, int H)? WindowSize(string[] args)
    {
        var parts = Option(args, "--size")?.Split('x', 'X');
        return parts is { Length: 2 } && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) && w > 0 && h > 0
            ? (w, h) : null;
    }

    /// <summary>The value after <paramref name="name"/> on the command line, if it is there.</summary>
    private static string? Option(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
