namespace RayLibWebBase;

/// <summary>
/// One screen of the game. Each frame the game calls <see cref="Update"/>, which reads input and changes the scene's
/// state, then <see cref="Draw"/>, which shows that state. A scene moves on to another with <see cref="Game.Show"/>.
/// </summary>
public interface IScene
{
    /// <summary>Reads input and moves the scene on by <paramref name="dt"/> seconds.</summary>
    void Update(float dt);

    /// <summary>Draws the scene. The screen is not cleared first: a scene clears it itself.</summary>
    void Draw();

    /// <summary>
    /// Android's back button or gesture: true if the scene went back a step. A scene that leaves this out returns
    /// false, and the app goes to the background, as Android apps do on their first screen.
    /// </summary>
    bool Back() => false;
}
