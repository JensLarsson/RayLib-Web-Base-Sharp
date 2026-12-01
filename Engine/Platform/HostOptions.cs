namespace Engine;

/// <summary>
/// The window a game opens in. The title also names the desktop's data folder. Width and height are the
/// desktop window's starting size in dp (kept within the monitor); in the browser the window follows the page.
/// </summary>
public sealed record HostOptions(string Title, int Width, int Height)
{
    /// <summary>The smallest the desktop window can be resized to, in dp.</summary>
    public int MinWidth { get; init; } = 360;
    public int MinHeight { get; init; } = 640;

    /// <summary>The desktop's frame rate cap; the browser runs at the display's refresh rate.</summary>
    public int TargetFps { get; init; } = 120;

    /// <summary>
    /// Hides the system's cursor over the window, for a game that draws its own at the pointer's
    /// <see cref="IPointerSource.Cursor"/> while <see cref="IPointerSource.HasCursor"/>.
    /// </summary>
    public bool HideCursor { get; init; }
}
