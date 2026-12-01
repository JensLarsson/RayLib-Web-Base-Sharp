namespace Engine;

/// <summary>Short text values kept between runs, by key: a file per key on the desktop, localStorage in the browser.</summary>
public interface IStorage
{
    /// <summary>The value stored under <paramref name="key"/>, or null when there is none.</summary>
    string? Read(string key);

    void Write(string key, string value);
}
