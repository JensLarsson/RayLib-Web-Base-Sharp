using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// Opens a web address in a new tab. Browsers allow that for a few seconds after a tap or a click, which is when a
/// button asks; should one refuse anyway, the page itself goes to the address instead. In the Android and iOS apps the
/// address opens in the phone's browser, and the game stays where it is (app.js).
/// </summary>
public sealed partial class BrowserLinks : ILinks
{
    public void Open(string url) => OpenUrl(url);

    [JSImport("open", "links")]
    private static partial void OpenUrl(string url);
}
