namespace Engine;

/// <summary>Opens a web address outside the game: a new tab in the browser, the default browser on the desktop.</summary>
public interface ILinks
{
    void Open(string url);
}
