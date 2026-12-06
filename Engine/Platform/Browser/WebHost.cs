using System.Runtime.InteropServices.JavaScript;

#pragma warning disable RS0030   // the host sizes the canvas in pixels

namespace Engine;

/// <summary>
/// Runs a game in the browser, and in the Android and iOS apps, which show the same page. The page's script
/// (main.js) drives the frames from requestAnimationFrame, because a blocking loop would freeze the page, and
/// forwards the canvas size, the safe area and every pointer event; app.js forwards the apps' back button.
/// The canvas follows the browser window at device resolution.
/// </summary>
public static partial class WebHost
{
    private static IGame? _game;
    private static BrowserPointer? _pointer;
    private static BrowserTextInput? _text;
    private static FrameSynchronizationContext? _async;
    private static string _title = "";

    /// <summary>
    /// Opens the window on the page's canvas and creates the game, given the pointer, the storage and the text
    /// input; call it from Main. The canvas starts at index.html's 960 x 640 and follows the page from the first
    /// frame on.
    /// </summary>
    public static void Start(HostOptions options, Func<IPointerSource, IStorage, ITextInput, IGame> createGame)
    {
        InitWindow(960, 640, options.Title);
        SetExitKey(KeyboardKey.Null);
        if (options.HideCursor) HideCursor();   // raylib sets the canvas's CSS cursor to none
        _title = options.Title;
        _pointer = new BrowserPointer();
        _text = new BrowserTextInput();
        _async = FrameSynchronizationContext.Install();
        _game = createGame(_pointer, new BrowserStorage(), _text);
    }

    [JSExport]
    public static bool UpdateFrame()
    {
        try
        {
            _async?.Run();
            if (_game != null) Screen.Frame(_game, GetFrameTime());
            _text?.EndFrame();
            _pointer?.EndFrame();
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{_title}] frame failed: {ex}");
            return false;
        }
    }

    /// <summary>Window size in device pixels, and the devicePixelRatio: device pixels per dp.</summary>
    [JSExport]
    public static void Resize(int width, int height, float dpr)
    {
        SetWindowSize(Math.Max(1, width), Math.Max(1, height));
        Screen.Density = dpr;
    }

    /// <summary>A pointer event in canvas device pixels. A mouse or a finger has no pressure; pass 0.</summary>
    [JSExport]
    public static void OnPointer(float x, float y, float pressure, float tiltX, float tiltY, bool down, bool isPen, bool isTouch) =>
        _pointer?.Push(x, y, pressure, tiltX, tiltY, down, isPen, isTouch);

    /// <summary>The pointer left the canvas, or the pen its hover range.</summary>
    [JSExport]
    public static void OnPointerLeave() => _pointer?.Leave();

    /// <summary>The page was opened at a link into the game (#something in its address).</summary>
    [JSExport]
    public static void OpenLink(string link) => _game?.OpenLink(link);

    /// <summary>What covers the edges of the screen, in dp (<see cref="Screen.Insets"/>): from the app, or from CSS in a browser.</summary>
    [JSExport]
    public static void SetSafeArea(float top, float right, float bottom, float left) =>
        Screen.Insets = new Insets(top, right, bottom, left);

    /// <summary>The app's back button or gesture (<see cref="IGame.Back"/>): true if the game went back a step.</summary>
    [JSExport]
    public static bool Back()
    {
        try
        {
            return _game?.Back() ?? false;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{_title}] back failed: {ex}");
            return false;
        }
    }
}
