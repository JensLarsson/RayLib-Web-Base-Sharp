using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// Opens a web address in a new tab. Browsers allow that for a few seconds after a tap or a click, which is when a
/// button asks; should one refuse anyway, the page itself goes to the address instead.
/// </summary>
public sealed partial class BrowserLinks : ILinks
{
    public void Open(string url)
    {
        using var tab = OpenTab(url, "_blank");
        if (tab == null) Go(url);
    }

    [JSImport("globalThis.open")]
    private static partial JSObject? OpenTab(string url, string target);

    [JSImport("globalThis.location.assign")]
    private static partial void Go(string url);
}
