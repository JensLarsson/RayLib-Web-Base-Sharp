import UIKit
import WebKit

/// The game's iOS app: one screen, filled by a web view that shows the game's web build. Xcode's "Web build" phase puts
/// the build into the app (iOS/web.sh), and the web view loads it from there as app://game/, so the page runs as it
/// does online and needs no network.
///
/// Around the page, the app does what a page can't, through the `Bridge` (app.js on the page's side): it keeps the
/// game's storage, opens links in Safari, reports the safe area and the keyboard, pauses the game in the background,
/// and plays haptics and ads. The web view is as big as the screen, under the status bar, the camera and the home
/// indicator, and stays that size when the keyboard opens: the game keeps its controls in the safe area and moves its
/// fields out of the keyboard's way itself.
///
/// A game adds a native feature of its own by subclassing this, handling its message kind in viewDidLoad with
/// `bridge.handle("kind") { data, answer in ... }`, and making its subclass in iOS/Game/App.swift.
class GameViewController: UIViewController, WKNavigationDelegate, WKUIDelegate, UIScrollViewDelegate {
    /// The channel to the page, for a subclass's own message kinds.
    let bridge = Bridge()

    private var web: WKWebView!
    private var ads: Ads!
    private var appeared = false
    /// How much of the screen the keyboard covers, in points: the page's dp.
    private var keyboard: CGFloat = 0
    /// Light status bar text over a dark game (Game.xcconfig: GAME_STATUS_BAR); the game can change it as it goes.
    private var lightStatusBar = (Bundle.main.object(forInfoDictionaryKey: "GameStatusBar") as? String) != "dark"

    override func loadView() {
        let configuration = WKWebViewConfiguration()
        configuration.setURLSchemeHandler(WebFiles(), forURLScheme: Self.scheme)
        // Sound from the start, without waiting for a first tap as a browser does.
        configuration.mediaTypesRequiringUserActionForPlayback = []
        configuration.allowsInlineMediaPlayback = true
        // The channel: window.engineApp, made in the page before its own scripts run, as Android's web view makes it.
        configuration.userContentController.add(bridge, name: "engineApp")
        configuration.userContentController.addUserScript(
            WKUserScript(source: Self.channel, injectionTime: .atDocumentStart, forMainFrameOnly: true))

        web = WKWebView(frame: .zero, configuration: configuration)
        web.isOpaque = false
        web.backgroundColor = Self.background
        web.scrollView.backgroundColor = Self.background
        // The page is the screen: it neither scrolls, nor zooms, nor moves out of the way of the bars or the keyboard.
        web.scrollView.isScrollEnabled = false
        web.scrollView.bounces = false
        web.scrollView.contentInsetAdjustmentBehavior = .never
        web.scrollView.delegate = self
        web.navigationDelegate = self
        web.uiDelegate = self
        web.allowsLinkPreview = false
        web.allowsBackForwardNavigationGestures = false
        #if DEBUG
        // A debug build's page can be inspected from Safari on a Mac: Develop > the phone > the page.
        web.isInspectable = true
        #endif
        bridge.webView = web

        let root = UIView()
        root.backgroundColor = Self.background
        web.frame = root.bounds
        web.autoresizingMask = [.flexibleWidth, .flexibleHeight]
        root.addSubview(web)
        view = root
    }

    override func viewDidLoad() {
        super.viewDidLoad()
        ads = Ads(controller: self, bridge: bridge) { [weak self] in self?.sendInsets() }
        handleMessages()
        let center = NotificationCenter.default
        center.addObserver(self, selector: #selector(keyboardChanged(_:)), name: UIResponder.keyboardWillChangeFrameNotification, object: nil)
        center.addObserver(self, selector: #selector(keyboardChanged(_:)), name: UIResponder.keyboardWillHideNotification, object: nil)
        center.addObserver(self, selector: #selector(enteredBackground), name: UIApplication.didEnterBackgroundNotification, object: nil)
        center.addObserver(self, selector: #selector(enteringForeground), name: UIApplication.willEnterForegroundNotification, object: nil)
        web.load(URLRequest(url: Self.start))
    }

    override func viewDidAppear(_ animated: Bool) {
        super.viewDidAppear(animated)
        if appeared { return }
        appeared = true
        // The consent form for ads, if one is needed, shows over the game: it needs the screen up first.
        ads.start()
    }

    /// The engine's message kinds (see app.js).
    private func handleMessages() {
        bridge.handle("hello") { [unowned self] _, answer in
            answer(["platform": "ios", "storage": self.kept(), "insets": self.insets(), "ads": self.ads.state()])
        }
        bridge.handle("store") { [unowned self] data, _ in
            guard let d = data as? [String: Any], let key = d["key"] as? String, let value = d["value"] as? String else { return }
            var kept = self.kept()
            kept[key] = value
            UserDefaults.standard.set(kept, forKey: Self.storageKey)
        }
        bridge.handle("open") { [unowned self] data, _ in
            if let text = data as? String, let url = URL(string: text) { self.openOutside(url) }
        }
        bridge.handle("haptic") { data, _ in
            guard let d = data as? [String: Any] else { return }
            Haptics.play(d["kind"] as? String ?? "", strength: d["strength"] as? Double ?? 1)
        }
        bridge.handle("bars") { [unowned self] data, _ in
            // "light" text for a dark screen, "dark" text for a light screen.
            self.lightStatusBar = (data as? String) != "dark"
            self.setNeedsStatusBarAppearanceUpdate()
        }
        bridge.handle("banner") { [unowned self] data, _ in self.ads.showBanner(data as? Bool ?? false) }
        bridge.handle("rewarded") { [unowned self] _, answer in self.ads.showRewarded { earned in answer(earned) } }
        bridge.handle("privacy") { [unowned self] _, _ in self.ads.showPrivacyChoices() }
    }

    /// What the app keeps for the game: short text values by key, for as long as the app is installed.
    private func kept() -> [String: String] {
        UserDefaults.standard.dictionary(forKey: Self.storageKey) as? [String: String] ?? [:]
    }

    // ---- the safe area and the keyboard ---------------------------------------------------------------

    /// What covers the screen's edges, and the keyboard, in points, which are the page's dp: the bottom has the banner too.
    private func insets() -> [String: Any] {
        let i = view.safeAreaInsets
        return [
            "top": Double(i.top),
            "right": Double(i.right),
            "bottom": Double(i.bottom + ads.bannerHeight),
            "left": Double(i.left),
            "keyboard": Double(keyboard),
        ]
    }

    private func sendInsets() {
        bridge.send("insets", insets())
    }

    override func viewSafeAreaInsetsDidChange() {
        super.viewSafeAreaInsetsDidChange()
        sendInsets()
    }

    @objc private func keyboardChanged(_ note: Notification) {
        var covered: CGFloat = 0
        if note.name != UIResponder.keyboardWillHideNotification,
           let frame = note.userInfo?[UIResponder.keyboardFrameEndUserInfoKey] as? CGRect,
           let screen = view.window?.screen {
            let local = view.convert(frame, from: screen.coordinateSpace)
            covered = max(0, view.bounds.maxY - local.minY)
        }
        keyboard = covered
        sendInsets()
    }

    override func viewWillTransition(to size: CGSize, with coordinator: UIViewControllerTransitionCoordinator) {
        super.viewWillTransition(to: size, with: coordinator)
        // A new banner for the new width, once the screen has turned.
        coordinator.animate(alongsideTransition: nil) { [weak self] _ in self?.ads.resize() }
    }

    override var preferredStatusBarStyle: UIStatusBarStyle {
        lightStatusBar ? .lightContent : .darkContent
    }

    // ---- the background -------------------------------------------------------------------------------

    // The game is silent in the background; a full-screen ad pauses it too (Ads).
    @objc private func enteredBackground() {
        bridge.send("pause", "background")
    }

    @objc private func enteringForeground() {
        bridge.send("resume", "background")
    }

    // ---- navigation -----------------------------------------------------------------------------------

    /// The game's own pages stay in the app; the page going anywhere else opens Safari instead. A frame inside the
    /// page goes where it likes.
    func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
                 decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        guard let url = action.request.url else { return decisionHandler(.cancel) }
        if url.scheme == Self.scheme || url.scheme == "about" || action.targetFrame?.isMainFrame == false {
            return decisionHandler(.allow)
        }
        decisionHandler(.cancel)
        openOutside(url)
    }

    /// window.open: Safari, rather than a second web view.
    func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration,
                 for action: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        if let url = action.request.url { openOutside(url) }
        return nil
    }

    /// The page's process stopped (it crashed, or the system took its memory back): the game starts afresh.
    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        bridge.disconnect()
        webView.load(URLRequest(url: Self.start))
    }

    /// Opens a web address (or an email's) in the app the phone has for it: Safari, most likely.
    private func openOutside(_ url: URL) {
        guard ["https", "http", "mailto"].contains(url.scheme?.lowercased() ?? "") else {
            print("Not opening \(url): only web and email addresses open outside the game")
            return
        }
        UIApplication.shared.open(url)
    }

    // The page never scrolls or zooms, whatever the web view tries when the keyboard opens.
    func scrollViewDidScroll(_ scrollView: UIScrollView) {
        if scrollView.contentOffset != .zero { scrollView.contentOffset = .zero }
    }

    func viewForZooming(in scrollView: UIScrollView) -> UIView? {
        nil
    }

    private static let scheme = "app"
    private static let start = URL(string: "app://game/index.html")!
    private static let storageKey = "GameStorage"
    /// The game's background, Background in Assets.xcassets, as Theme.Ground and Web/index.html have it.
    private static let background = UIColor(named: "Background") ?? .black

    /// window.engineApp, as app.js takes it: postMessage to the app, and onmessage for what comes back.
    private static let channel = """
        (() => {
            const handler = window.webkit.messageHandlers.engineApp;
            const app = {
                onmessage: null,
                postMessage: message => handler.postMessage(message),
                receive: text => { if (app.onmessage) app.onmessage({ data: text }); },
            };
            window.engineApp = app;
        })();
        """
}
