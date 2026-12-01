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
}
