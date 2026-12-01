using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>Browser storage: the page's localStorage.</summary>
public sealed partial class BrowserStorage : IStorage
{
    public string? Read(string key) => GetItem(key);

    public void Write(string key, string value) => SetItem(key, value);

    [JSImport("globalThis.localStorage.getItem")]
    private static partial string? GetItem(string key);

    [JSImport("globalThis.localStorage.setItem")]
    private static partial void SetItem(string key, string value);
}
