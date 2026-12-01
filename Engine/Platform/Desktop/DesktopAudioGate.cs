namespace Engine;

/// <summary>Whether audio can be heard yet: on the desktop, always, from the moment the device opens.</summary>
internal static class AudioGate
{
    internal static bool Unlocked() => true;
}
