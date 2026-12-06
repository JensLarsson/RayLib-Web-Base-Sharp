using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// Ads in the Android and iOS apps built with them (see <see cref="IAds"/>). The app loads them, asks for consent, and
/// reports what it has; app.js keeps that for the game to read. In a browser, and in the apps built without ads, none.
/// </summary>
public sealed partial class BrowserAds : IAds
{
    // What app.js reports, as flags.
    private const int AvailableFlag = 1, RewardFlag = 2, PrivacyFlag = 4;

    private bool _banner;
    private Task<bool>? _rewarded;

    public bool Available => (State() & AvailableFlag) != 0;

    public bool RewardReady => (State() & RewardFlag) != 0 && _rewarded is not { IsCompleted: false };

    public bool PrivacyChoicesRequired => (State() & PrivacyFlag) != 0;

    /// <summary>Tells the app only when it changes, so a game may call it every frame.</summary>
    public void ShowBanner()
    {
        if (_banner) return;
        _banner = true;
        Banner(true);
    }

    public void HideBanner()
    {
        if (!_banner) return;
        _banner = false;
        Banner(false);
    }

    /// <summary>One at a time: while one shows, another call gets false at once.</summary>
    public Task<bool> ShowRewarded()
    {
        if (_rewarded is { IsCompleted: false }) return Task.FromResult(false);
        return _rewarded = Rewarded();
    }

    public void ShowPrivacyChoices() => Privacy();

    [JSImport("ads", "app")]
    private static partial int State();

    [JSImport("banner", "app")]
    private static partial void Banner(bool show);

    [JSImport("rewarded", "app")]
    [return: JSMarshalAs<JSType.Promise<JSType.Boolean>>]
    private static partial Task<bool> Rewarded();

    [JSImport("privacy", "app")]
    private static partial void Privacy();
}
