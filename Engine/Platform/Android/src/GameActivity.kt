package engine.app

import android.content.ActivityNotFoundException
import android.content.Intent
import android.content.pm.ApplicationInfo
import android.content.res.Configuration
import android.graphics.Color
import android.media.AudioManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.util.Log
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.view.WindowManager
import android.webkit.ConsoleMessage
import android.webkit.RenderProcessGoneDetail
import android.webkit.WebChromeClient
import android.webkit.WebResourceRequest
import android.webkit.WebResourceResponse
import android.webkit.WebView
import android.webkit.WebViewClient
import android.widget.FrameLayout
import android.widget.TextView
import androidx.activity.ComponentActivity
import androidx.activity.OnBackPressedCallback
import androidx.activity.SystemBarStyle
import androidx.activity.enableEdgeToEdge
import androidx.core.graphics.Insets
import androidx.core.view.ViewCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.webkit.WebSettingsCompat
import androidx.webkit.WebViewAssetLoader
import androidx.webkit.WebViewCompat
import androidx.webkit.WebViewFeature
import org.json.JSONObject

internal const val TAG = "Game"

/**
 * The game's Android app: one screen, filled by a web view that shows the game's web build. Gradle packs the build
 * into the app (Android/build.gradle.kts), and the web view loads it from there as https://appassets.androidplatform.net,
 * an address the web view keeps for an app's own files, so the page runs as it does online and needs no network.
 *
 * Around the page, the app does what a page can't, through the [Bridge] (app.js on the page's side): it keeps the
 * game's storage, opens links in the phone's browser, reports the safe area and the keyboard, passes on the back
 * button, pauses the game in the background, and plays haptics and ads. The web view is as big as the screen, under
 * the system's bars and the camera's cut-out, and stays that size when the keyboard opens: the game keeps its
 * controls in the safe area and moves its fields out of the keyboard's way itself.
 *
 * A game adds a native feature of its own by subclassing this, handling its message kind in onCreate with
 * `bridge.handle("kind") { data, answer -> ... }`, and naming the subclass in Android/src/main/AndroidManifest.xml.
 */
open class GameActivity : ComponentActivity() {
    /** The channel to the page, for a subclass's own message kinds. */
    protected lateinit var bridge: Bridge
        private set

    private lateinit var root: FrameLayout
    private lateinit var web: WebView
    private lateinit var ads: Ads
    private var webGone = false
    /** What covers the screen's edges, in pixels: the system's bars and the camera's cut-out. */
    private var bars = Insets.NONE
    /** How much of the screen the keyboard covers, in pixels. */
    private var keyboard = 0

    override fun onCreate(savedInstanceState: Bundle?) {
        // Light icons on the system's bars over a dark game, dark ones over a light game (game.properties: barIcons).
        val lightIcons = resources.getBoolean(R.bool.game_light_bar_icons)
        val style = if (lightIcons) SystemBarStyle.dark(Color.TRANSPARENT) else SystemBarStyle.light(Color.TRANSPARENT, Color.TRANSPARENT)
        enableEdgeToEdge(style, style)
        super.onCreate(savedInstanceState)
        if (Build.VERSION.SDK_INT >= 29) window.isNavigationBarContrastEnforced = false
        window.attributes = window.attributes.also {
            if (Build.VERSION.SDK_INT >= 30) it.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS
            else if (Build.VERSION.SDK_INT >= 28) it.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
        }
        // The volume keys set the game's volume, even between its sounds.
        volumeControlStream = AudioManager.STREAM_MUSIC

        web = try {
            WebView(this)
        } catch (e: RuntimeException) {
            // No web view on the phone, or it is turned off in the phone's settings.
            Log.e(TAG, "No web view", e)
            fail("This app needs Android System WebView. Turn it on in Settings, or update it from Google Play.")
            return
        }
        if (!WebViewFeature.isFeatureSupported(WebViewFeature.WEB_MESSAGE_LISTENER)) {
            fail("This phone's Android System WebView is too old for this app. Update it from Google Play.")
            return
        }
        root = FrameLayout(this)
        root.setBackgroundColor(getColor(R.color.game_background))
        root.addView(web, FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
        setContentView(root)

        bridge = Bridge()
        ads = Ads(this, root, bridge) { sendInsets() }
        handleMessages()
        setUpWebView()

        // The insets go to the page, not to the views: no padding, and the web view keeps its size for the keyboard.
        ViewCompat.setOnApplyWindowInsetsListener(root) { _, insets ->
            bars = insets.getInsets(WindowInsetsCompat.Type.systemBars() or WindowInsetsCompat.Type.displayCutout())
            keyboard = insets.getInsets(WindowInsetsCompat.Type.ime()).bottom
            ads.place(bars)
            sendInsets()
            WindowInsetsCompat.CONSUMED
        }

        // Back: the game goes back a step if it can (IGame.Back); if not, the app goes to the background.
        onBackPressedDispatcher.addCallback(this, object : OnBackPressedCallback(true) {
            override fun handleOnBackPressed() {
                if (!bridge.connected) moveTaskToBack(true)
                else bridge.request("back") { wentBack -> if (wentBack != true) moveTaskToBack(true) }
            }
        })

        ads.start()
        web.loadUrl("https://$HOST/index.html")
    }

    private fun setUpWebView() {
        if (applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE != 0) {
            // A debug build's page can be inspected from a computer's Chrome, at chrome://inspect.
            WebView.setWebContentsDebuggingEnabled(true)
        }
        web.setBackgroundColor(getColor(R.color.game_background))
        web.overScrollMode = View.OVER_SCROLL_NEVER
        web.isVerticalScrollBarEnabled = false
        web.isHorizontalScrollBarEnabled = false
        web.settings.apply {
            javaScriptEnabled = true
            domStorageEnabled = true
            // Sound from the start, without waiting for a first tap as a browser does.
            mediaPlaybackRequiresUserGesture = false
            allowFileAccess = false
            allowContentAccess = false
            setSupportZoom(false)
            // The phone's font size would change the page's text fields, not the game's text: the game sizes its own.
            textZoom = 100
        }
        if (WebViewFeature.isFeatureSupported(WebViewFeature.ALGORITHMIC_DARKENING)) {
            WebSettingsCompat.setAlgorithmicDarkeningAllowed(web.settings, false)
        }

        val files = WebViewAssetLoader.Builder()
            .setDomain(HOST)
            .addPathHandler("/", WebFiles(assets))
            .build()
        web.webViewClient = object : WebViewClient() {
            override fun shouldInterceptRequest(view: WebView, request: WebResourceRequest): WebResourceResponse? =
                files.shouldInterceptRequest(request.url)

            // The game's own pages stay in the app; the page going anywhere else opens the phone's browser instead.
            // A frame inside the page goes where it likes.
            override fun shouldOverrideUrlLoading(view: WebView, request: WebResourceRequest): Boolean {
                if (request.url.host == HOST || !request.isForMainFrame) return false
                openOutside(request.url)
                return true
            }

            // The page's renderer crashed, or the system took its memory back: start afresh rather than close the app.
            override fun onRenderProcessGone(view: WebView, detail: RenderProcessGoneDetail): Boolean {
                Log.w(TAG, "The web view's renderer is gone (crashed: ${detail.didCrash()}); starting again")
                webGone = true
                bridge.disconnect()
                root.removeView(web)
                web.destroy()
                recreate()
                return true
            }
        }
        // What the page writes to its console (and so .NET's Console.WriteLine) goes to the log: adb logcat -s Game.
        web.webChromeClient = object : WebChromeClient() {
            override fun onConsoleMessage(message: ConsoleMessage): Boolean {
                val line = "${message.message()} (${message.sourceId()}:${message.lineNumber()})"
                when (message.messageLevel()) {
                    ConsoleMessage.MessageLevel.ERROR -> Log.e(TAG, line)
                    ConsoleMessage.MessageLevel.WARNING -> Log.w(TAG, line)
                    else -> Log.i(TAG, line)
                }
                return true
            }
        }
        WebViewCompat.addWebMessageListener(web, "engineApp", setOf("https://$HOST"), bridge)
    }

    /** The engine's message kinds (see app.js). */
    private fun handleMessages() {
        val storage = getSharedPreferences("game", MODE_PRIVATE)
        bridge.handle("hello") { _, answer ->
            val kept = JSONObject()
            for ((key, value) in storage.all) if (value is String) kept.put(key, value)
            answer.send(JSONObject()
                .put("platform", "android")
                .put("storage", kept)
                .put("insets", insets())
                .put("ads", ads.state()))
        }
        bridge.handle("store") { data, _ ->
            val d = data as? JSONObject ?: return@handle
            storage.edit().putString(d.getString("key"), d.getString("value")).apply()
        }
        bridge.handle("open") { data, _ -> (data as? String)?.let { openOutside(Uri.parse(it)) } }
        bridge.handle("haptic") { data, _ ->
            val d = data as? JSONObject ?: return@handle
            Haptics.play(web, d.optString("kind"), d.optDouble("strength", 1.0))
        }
        bridge.handle("bars") { data, _ ->
            // "light" icons for a dark screen, "dark" ones for a light screen.
            val controller = WindowCompat.getInsetsController(window, window.decorView)
            controller.isAppearanceLightStatusBars = data == "dark"
            controller.isAppearanceLightNavigationBars = data == "dark"
        }
        bridge.handle("banner") { data, _ -> ads.showBanner(data == true) }
        bridge.handle("rewarded") { _, answer -> ads.showRewarded { earned -> answer.send(earned) } }
        bridge.handle("privacy") { _, _ -> ads.showPrivacyChoices() }
    }

    /** What covers the screen's edges, and the keyboard, in dp, as the page takes them: the bottom has the banner too. */
    private fun insets(): JSONObject {
        val density = resources.displayMetrics.density.toDouble()
        return JSONObject()
            .put("top", bars.top / density)
            .put("right", bars.right / density)
            .put("bottom", (bars.bottom + ads.bannerHeight) / density)
            .put("left", bars.left / density)
            .put("keyboard", keyboard / density)
    }

    private fun sendInsets() = bridge.send("insets", insets())

    /** Opens a web address (or an email's) in the app the phone has for it, its browser most likely. */
    private fun openOutside(uri: Uri) {
        if (uri.scheme !in setOf("https", "http", "mailto")) {
            Log.w(TAG, "Not opening $uri: only web and email addresses open outside the game")
            return
        }
        try {
            startActivity(Intent(Intent.ACTION_VIEW, uri).addCategory(Intent.CATEGORY_BROWSABLE))
        } catch (e: ActivityNotFoundException) {
            Log.w(TAG, "Nothing on this phone opens $uri")
        }
    }

    /** The app can't run the game: says why, in place of it. */
    private fun fail(message: String) {
        setContentView(TextView(this).apply {
            text = message
            textSize = 18f
            gravity = Gravity.CENTER
            setPadding(48, 48, 48, 48)
            setTextColor(if (resources.getBoolean(R.bool.game_light_bar_icons)) Color.WHITE else Color.BLACK)
            setBackgroundColor(getColor(R.color.game_background))
        })
    }

    // The game is silent and still in the background, and under a full-screen ad, which pauses this too.
    override fun onPause() {
        super.onPause()
        if (!::web.isInitialized || webGone) return
        bridge.send("pause", "background")
        ads.pause()
        web.onPause()
    }

    override fun onResume() {
        super.onResume()
        if (!::web.isInitialized || webGone) return
        web.onResume()
        ads.resume()
        bridge.send("resume", "background")
    }

    // The manifest keeps the app running through a turn of the screen (configChanges), so the page carries on;
    // only the banner is made again, at the new width.
    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        if (::ads.isInitialized) ads.resize()
    }

    override fun onDestroy() {
        if (::ads.isInitialized) ads.destroy()
        if (::web.isInitialized && !webGone) web.destroy()
        super.onDestroy()
    }

    private companion object {
        /** The address the web view keeps for an app's own files: never a real site's. */
        const val HOST = "appassets.androidplatform.net"
    }
}
