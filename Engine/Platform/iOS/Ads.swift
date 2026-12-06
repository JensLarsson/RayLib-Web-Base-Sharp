import UIKit

#if canImport(GoogleMobileAds) && canImport(UserMessagingPlatform)
import GoogleMobileAds
import UserMessagingPlatform

/// Ads from Google AdMob, in an app with Google's two Swift packages added (README.md, "Ads"): a banner along the
/// bottom of the screen, and rewarded ads, with the ad units in Game.xcconfig. First, Google's consent form (the User
/// Messaging Platform) asks for the player's consent where the law wants it, and no ad loads until it allows them
/// (Engine.IAds.Available). Without the packages, the app has no ad code at all: the other Ads, at the end of this file.
///
/// The banner sits above the home indicator, between the side insets, and its height is added to the bottom of the
/// safe area the page gets, so the game keeps clear of it. While a rewarded ad covers the game, the page is paused.
@MainActor
final class Ads: NSObject, BannerViewDelegate, FullScreenContentDelegate {
    private weak var controller: UIViewController?
    private let bridge: Bridge
    /// The banner came or went: the insets the page has are out of date.
    private let changed: () -> Void
    private let bannerUnit = Bundle.main.object(forInfoDictionaryKey: "GameAdMobBanner") as? String ?? ""
    private let rewardedUnit = Bundle.main.object(forInfoDictionaryKey: "GameAdMobRewarded") as? String ?? ""
    private var started = false
    private var banner: BannerView?
    private var bannerWanted = false
    private var bannerLoaded = false
    private var rewarded: RewardedAd?
    private var loading = false
    private var showing = false
    private var earned = false
    private var done: ((Bool) -> Void)?

    init(controller: UIViewController, bridge: Bridge, changed: @escaping () -> Void) {
        self.controller = controller
        self.bridge = bridge
        self.changed = changed
    }

    /// The banner's height, in points, while one shows; else 0.
    var bannerHeight: CGFloat {
        guard let banner, bannerWanted, bannerLoaded else { return 0 }
        return banner.adSize.size.height
    }

    /// Asks for consent where it is needed, then starts the ads, if it allows them.
    func start() {
        ConsentInformation.shared.requestConsentInfoUpdate(with: RequestParameters()) { [weak self] error in
            guard let self else { return }
            if let error {
                print("Consent information: \(error.localizedDescription)")
                return self.begin()
            }
            guard let controller = self.controller else { return }
            ConsentForm.loadAndPresentIfRequired(from: controller) { [weak self] error in
                if let error { print("Consent form: \(error.localizedDescription)") }
                self?.begin()
            }
        }
        // Consent from an earlier run lets the ads start now, while the check above goes on.
        begin()
    }

    private func begin() {
        report()
        if started || !ConsentInformation.shared.canRequestAds { return }
        started = true
        MobileAds.shared.start { [weak self] _ in
            DispatchQueue.main.async {
                guard let self else { return }
                self.loadRewarded()
                if self.bannerWanted { self.showBanner(true) }
                self.report()
            }
        }
    }

    func state() -> [String: Any] {
        [
            "available": started,
            "rewardReady": rewarded != nil && !showing,
            "privacyRequired": ConsentInformation.shared.privacyOptionsRequirementStatus == .required,
        ]
    }

    private func report() {
        bridge.send("ads", state())
    }

    // ---- the banner -----------------------------------------------------------------------------------

    func showBanner(_ show: Bool) {
        bannerWanted = show
        if !show {
            if let banner {
                banner.isHidden = true   // a banner out of sight is not refreshed
                changed()
            }
            return
        }
        guard started else { return }   // it shows once the ads start
        if let banner {
            banner.isHidden = false
            changed()
        } else {
            loadBanner()
        }
    }

    /// A banner as wide as the space between the side insets, and as tall as Google makes it for that width.
    private func loadBanner() {
        guard let controller, let view = controller.view else { return }
        let width = view.bounds.inset(by: view.safeAreaInsets).width
        let banner = BannerView(adSize: largeAnchoredAdaptiveBanner(width: width))
        banner.adUnitID = bannerUnit
        banner.rootViewController = controller
        banner.delegate = self
        banner.translatesAutoresizingMaskIntoConstraints = false
        view.addSubview(banner)
        // Above the home indicator, in the middle.
        NSLayoutConstraint.activate([
            banner.centerXAnchor.constraint(equalTo: view.safeAreaLayoutGuide.centerXAnchor),
            banner.bottomAnchor.constraint(equalTo: view.safeAreaLayoutGuide.bottomAnchor),
            banner.widthAnchor.constraint(equalToConstant: banner.adSize.size.width),
            banner.heightAnchor.constraint(equalToConstant: banner.adSize.size.height),
        ])
        self.banner = banner
        banner.load(Request())
    }

    func bannerViewDidReceiveAd(_ bannerView: BannerView) {
        bannerLoaded = true
        changed()
    }

    func bannerView(_ bannerView: BannerView, didFailToReceiveAdWithError error: Error) {
        print("Banner: \(error.localizedDescription)")
    }

    /// The screen turned: a new banner, for the new width.
    func resize() {
        guard let banner else { return }
        banner.removeFromSuperview()
        self.banner = nil
        bannerLoaded = false
        if bannerWanted && started { loadBanner() }
        changed()
    }

    // ---- rewarded ads ---------------------------------------------------------------------------------

    private func loadRewarded() {
        guard started, rewarded == nil, !loading else { return }
        loading = true
        RewardedAd.load(with: rewardedUnit, request: Request()) { [weak self] ad, error in
            guard let self else { return }
            self.loading = false
            guard let ad else {
                print("Rewarded ad: \(error?.localizedDescription ?? "none came")")
                // None to be had now: try again in a minute.
                DispatchQueue.main.asyncAfter(deadline: .now() + 60) { [weak self] in self?.loadRewarded() }
                return
            }
            ad.fullScreenContentDelegate = self
            self.rewarded = ad
            self.report()
        }
    }

    /// Shows the rewarded ad loaded; `done` gets whether the player earned the reward, once it has closed.
    func showRewarded(_ done: @escaping (Bool) -> Void) {
        guard let ad = rewarded, !showing, let controller else { return done(false) }
        showing = true
        earned = false
        self.done = done
        report()
        ad.present(from: controller) { [weak self] in self?.earned = true }
    }

    func adWillPresentFullScreenContent(_ ad: FullScreenPresentingAd) {
        bridge.send("pause", "ad")
    }

    func adDidDismissFullScreenContent(_ ad: FullScreenPresentingAd) {
        bridge.send("resume", "ad")
        finished(earned)
    }

    func ad(_ ad: FullScreenPresentingAd, didFailToPresentFullScreenContentWithError error: Error) {
        print("Rewarded ad: \(error.localizedDescription)")
        finished(false)
    }

    /// The ad shown is spent: the game hears how it went, and the next one loads.
    private func finished(_ earned: Bool) {
        showing = false
        rewarded = nil
        let done = self.done
        self.done = nil
        report()
        done?(earned)
        loadRewarded()
    }

    // ---- consent --------------------------------------------------------------------------------------

    /// Google's form again, for the player to change their choices.
    func showPrivacyChoices() {
        guard let controller else { return }
        ConsentForm.presentPrivacyOptionsForm(from: controller) { [weak self] error in
            if let error { print("Privacy choices: \(error.localizedDescription)") }
            self?.begin()
        }
    }
}

#else

/// No ads: an app without Google's packages, which has no ad code in it at all. The game sees Engine.IAds.Available
/// false. With the packages added (README.md, "Ads"), the app has Google's instead, at the start of this file, behind
/// the same calls.
@MainActor
final class Ads {
    init(controller: UIViewController, bridge: Bridge, changed: @escaping () -> Void) {}

    /// The banner's height, in points, while one shows: never.
    var bannerHeight: CGFloat { 0 }

    func start() {}

    func state() -> [String: Any] {
        ["available": false, "rewardReady": false, "privacyRequired": false]
    }

    func showBanner(_ show: Bool) {}

    func showRewarded(_ done: @escaping (Bool) -> Void) {
        done(false)
    }

    func showPrivacyChoices() {}

    func resize() {}
}

#endif
