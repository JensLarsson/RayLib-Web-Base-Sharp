namespace Engine;

/// <summary>
/// A game the platform runs: on the desktop in a loop until the window closes, in the browser once per
/// animation frame of the page. The window is open before the game is created, so a game can load its
/// textures, fonts and shaders in its constructor. Everything the game sees is in dp (see <see cref="Screen"/>).
/// </summary>
public interface IGame : IDisposable
{
    /// <summary>
    /// Updates and draws one frame, <paramref name="dt"/> seconds after the previous one. Drawing has
    /// already begun, in dp, and the engine ends it when this returns.
    /// </summary>
    void Frame(float dt);

    /// <summary>The page was opened at a link into the game: the part of its address after the #.</summary>
    void OpenLink(string link);

    /// <summary>
    /// The phone's back button or gesture, in the Android app, between frames: go back a step, closing what is open or
    /// leaving the screen for the one before. True if the game went back. False where there is nothing to go back to,
    /// as on its first screen, and the app goes to the background, as Android's apps do. The desktop and the browser
    /// have no back of their own; Escape does there what the game makes it do.
    /// </summary>
    bool Back() => false;
}
