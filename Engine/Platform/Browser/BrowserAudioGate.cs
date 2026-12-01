using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// Whether the page's audio can be heard yet. Browsers allow no sound before the page's first tap; raylib's audio
/// (miniaudio) resumes its AudioContext on that tap, and main.js reports whether it is running.
/// </summary>
internal static partial class AudioGate
{
    [JSImport("unlocked", "audio")]
    internal static partial bool Unlocked();
}
