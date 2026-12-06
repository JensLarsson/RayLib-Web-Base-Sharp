using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// Browser storage: the page's localStorage. In the Android and iOS apps, the app's own storage instead, which the
/// phone keeps for as long as the app is installed, where it may clear a web view's to free space. The app hands it
/// all over as the page starts, so reading waits for nothing, and each write goes back to it (app.js).
/// </summary>
public sealed partial class BrowserStorage : IStorage
{
    public string? Read(string key) => ReadValue(key);

    public void Write(string key, string value) => WriteValue(key, value);

    [JSImport("read", "storage")]
    private static partial string? ReadValue(string key);

    [JSImport("write", "storage")]
    private static partial void WriteValue(string key, string value);
}
