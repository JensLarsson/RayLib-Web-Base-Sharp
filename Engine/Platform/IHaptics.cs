namespace Engine;

/// <summary>What a haptic is for. Each platform plays its own feel for it, the one its own apps use.</summary>
public enum Haptic
{
    /// <summary>A light click: a button pressed, something thrown.</summary>
    Tap,

    /// <summary>A finer tick: a value stepping on, as a slider's notches or a wheel's items do.</summary>
    Tick,

    /// <summary>A knock, as hard as the strength says: something landing, a hit.</summary>
    Impact,

    /// <summary>Something went right: a level done, a prize won.</summary>
    Success,

    /// <summary>Something needs care: one try left.</summary>
    Warning,

    /// <summary>Something went wrong: a wrong answer, a life lost.</summary>
    Failure,
}

/// <summary>
/// Haptics: taps and knocks felt in the hand. The Android and iOS apps play them on the phone's haptic engine, which
/// follows the phone's own setting for touch feedback (BrowserHaptics). A browser has nothing better than a buzz of
/// the motor, which ignores that setting and which iPhones don't have, and a desktop has nothing, so both go without
/// (BrowserHaptics outside the apps, and <see cref="NoHaptics"/>). Haptics go with what the player sees and hears,
/// never in place of it.
/// </summary>
public interface IHaptics
{
    /// <summary>Plays <paramref name="haptic"/>. <paramref name="strength"/>, from 0 to 1, is how hard an <see cref="Haptic.Impact"/> is.</summary>
    void Play(Haptic haptic, float strength = 1f);
}

/// <summary>No haptics: the desktop, and runs that should have none, such as tests.</summary>
public sealed class NoHaptics : IHaptics
{
    public void Play(Haptic haptic, float strength = 1f) { }
}
