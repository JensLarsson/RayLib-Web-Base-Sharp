using System.Diagnostics;

namespace Engine;

/// <summary>Opens a web address in the default browser.</summary>
public sealed class DesktopLinks : ILinks
{
    public void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
}
