using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// Whether the page's audio can be heard yet. Browsers allow no sound before the page's first tap; raylib's audio
/// (miniaudio) resumes its AudioContext on that tap, and app.js reports whether it is running. It doesn't while the
/// game is paused, either: in a hidden tab, in the background, or under a full-screen ad.
/// </summary>
internal static partial class AudioGate
{
    [JSImport("unlocked", "audio")]
    internal static partial bool Unlocked();
}
