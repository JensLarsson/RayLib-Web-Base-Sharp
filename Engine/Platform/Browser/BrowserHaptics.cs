using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// Haptics in the Android and iOS apps, which play them on the phone's haptic engine (see <see cref="IHaptics"/>).
/// In a browser, none.
/// </summary>
public sealed partial class BrowserHaptics : IHaptics
{
    public void Play(Haptic haptic, float strength = 1f) => Feel(haptic switch
    {
        Haptic.Tap => "tap",
        Haptic.Tick => "tick",
        Haptic.Impact => "impact",
        Haptic.Success => "success",
        Haptic.Warning => "warning",
        Haptic.Failure => "failure",
        _ => throw new ArgumentOutOfRangeException(nameof(haptic)),
    }, Math.Clamp(strength, 0f, 1f));

    [JSImport("haptic", "app")]
    private static partial void Feel(string kind, float strength);
}
