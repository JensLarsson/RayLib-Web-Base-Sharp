namespace Engine;

/// <summary>
/// Ads, where there are any: in the Android and iOS apps built with ads (Google's AdMob, which first asks for the
/// player's consent where the law wants it), through BrowserAds; nowhere else (<see cref="NoAds"/>).
/// <para>
/// A banner sits along the bottom of the screen, outside <see cref="Screen.SafeArea"/>: while one shows, the safe area
/// ends above it, so a game that keeps its controls in the safe area leaves it room by itself. Keep buttons a little
/// way off it all the same: the ad networks' rules don't want taps on an ad that were meant for the game.
/// </para>
/// <para>
/// A rewarded ad is a video the player chooses to watch, for something in the game: more energy, another try. Keep it
/// a choice. The stores' rules don't allow a game that can only be played on by watching one.
/// </para>
/// </summary>
public interface IAds
{
    /// <summary>This run can show ads: an app built with them, once the consent the law asks for has been asked.</summary>
    bool Available { get; }

    /// <summary>Shows the banner from now until <see cref="HideBanner"/>, as soon as one has loaded. Calling it again changes nothing.</summary>
    void ShowBanner();

    void HideBanner();

    /// <summary>A rewarded ad has loaded, and <see cref="ShowRewarded"/> would show it now.</summary>
    bool RewardReady { get; }

    /// <summary>
    /// Shows a rewarded ad over the game. The task ends when it closes: true if the player watched long enough to earn
    /// the reward, false if they closed it early or none could be shown.
    /// </summary>
    Task<bool> ShowRewarded();

    /// <summary>
    /// Where the player is, the law wants a way back to the consent choices they made (in the EU and the UK, for one):
    /// a button that calls <see cref="ShowPrivacyChoices"/>, somewhere quiet such as a settings screen.
    /// </summary>
    bool PrivacyChoicesRequired { get; }

    /// <summary>Opens the consent choices again, for the player to change.</summary>
    void ShowPrivacyChoices();
}

/// <summary>No ads: the desktop, and runs that should have none, such as tests. (In a browser BrowserAds has none either.)</summary>
public sealed class NoAds : IAds
{
    public bool Available => false;
    public void ShowBanner() { }
    public void HideBanner() { }
    public bool RewardReady => false;
    public Task<bool> ShowRewarded() => Task.FromResult(false);
    public bool PrivacyChoicesRequired => false;
    public void ShowPrivacyChoices() { }
}
