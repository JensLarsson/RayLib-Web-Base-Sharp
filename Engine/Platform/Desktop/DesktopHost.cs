#pragma warning disable RS0030   // the host sizes the window in pixels and reads the display's density

using System.Globalization;

namespace Engine;

/// <summary>
/// Runs a game in a desktop window: <see cref="Open"/> makes the window, <see cref="Run"/> draws frames
/// until it is closed, <see cref="Close"/> closes it. With --size WIDTHxHEIGHT (in dp) the window opens at
/// that size, e.g. a phone's, centred on the monitor. With --density N the game is drawn at N pixels per
/// dp whatever the monitor's scale, to see a high-density screen on an ordinary one.
/// </summary>
public static class DesktopHost
{
    private static WindowsInk? _ink;   // the window calls into it, so it lives as long as the window
    private static DesktopTextInput? _text;
    private static FrameSynchronizationContext? _async;
    private static float? _fixedDensity;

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
        Screen.Frame(game, dt);
        _text?.EndFrame();
    }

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
