package engine.app

import android.os.Handler
import android.os.Looper
import android.util.Log
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.FrameLayout
import androidx.core.graphics.Insets
import com.google.android.gms.ads.AdError
import com.google.android.gms.ads.AdListener
import com.google.android.gms.ads.AdRequest
import com.google.android.gms.ads.AdSize
import com.google.android.gms.ads.AdView
import com.google.android.gms.ads.FullScreenContentCallback
import com.google.android.gms.ads.LoadAdError
import com.google.android.gms.ads.MobileAds
import com.google.android.gms.ads.rewarded.RewardedAd
import com.google.android.gms.ads.rewarded.RewardedAdLoadCallback
import com.google.android.ump.ConsentInformation
import com.google.android.ump.ConsentRequestParameters
import com.google.android.ump.UserMessagingPlatform
import org.json.JSONObject

/**
 * Ads from Google AdMob, in the app built with ads=true in game.properties: a banner along the bottom of the screen,
 * and rewarded ads, with the ad units named there. First, Google's consent form (the User Messaging Platform) asks
 * for the player's consent where the law wants it, and no ad loads until it allows them (Engine.IAds.Available).
 *
 * The banner sits above the navigation bar, between the side insets, and its height is added to the bottom of the
 * safe area the page gets, so the game keeps clear of it. While a rewarded ad covers the game, the page is paused.
 */
internal class Ads(
    private val activity: GameActivity,
    private val root: FrameLayout,
    private val bridge: Bridge,
    /** The banner came or went: the insets the page has are out of date. */
    private val changed: () -> Unit,
) {
    private val consent: ConsentInformation = UserMessagingPlatform.getConsentInformation(activity)
    private val bannerUnit = activity.getString(R.string.admob_banner)
    private val rewardedUnit = activity.getString(R.string.admob_rewarded)
    private val later = Handler(Looper.getMainLooper())
    private var started = false
    private var bars = Insets.NONE
    private var banner: AdView? = null
    private var bannerWanted = false
    private var bannerLoaded = false
    private var rewarded: RewardedAd? = null
    private var loading = false
    private var showing = false

    /** The banner's height, in pixels, while one shows; else 0. */
    val bannerHeight: Int
        get() {
            val view = banner ?: return 0
            return if (bannerWanted && bannerLoaded) view.adSize?.getHeightInPixels(activity) ?: 0 else 0
        }

    /** Asks for consent where it is needed, then starts the ads, if it allows them. */
    fun start() {
        val parameters = ConsentRequestParameters.Builder().build()
        consent.requestConsentInfoUpdate(activity, parameters, {
            UserMessagingPlatform.loadAndShowConsentFormIfRequired(activity) { error ->
                if (error != null) Log.w(TAG, "Consent form: ${error.message}")
                begin()
            }
        }, { error ->
            Log.w(TAG, "Consent information: ${error.message}")
            begin()
        })
        // Consent from an earlier run lets the ads start now, while the check above goes on.
        begin()
    }

    private fun begin() {
        report()
        if (started || !consent.canRequestAds()) return
        started = true
        // Google asks for the start on a thread of its own: it takes a while.
        Thread {
            MobileAds.initialize(activity) {
                activity.runOnUiThread {
                    loadRewarded()
                    if (bannerWanted) showBanner(true)
                    report()
                }
            }
        }.start()
    }

    fun state(): JSONObject = JSONObject()
        .put("available", started)
        .put("rewardReady", rewarded != null && !showing)
        .put("privacyRequired", consent.privacyOptionsRequirementStatus == ConsentInformation.PrivacyOptionsRequirementStatus.REQUIRED)

    private fun report() = bridge.send("ads", state())

    // ---- the banner -----------------------------------------------------------------------------------

    fun showBanner(show: Boolean) {
        bannerWanted = show
        val view = banner
        if (!show) {
            if (view != null) {
                view.visibility = View.GONE
                view.pause()
                changed()
            }
            return
        }
        if (!started) return   // it shows once the ads start
        if (view == null) {
            loadBanner()
        } else {
            view.visibility = View.VISIBLE
            view.resume()
            changed()
        }
    }

    /** A banner as wide as the space between the side insets, and as tall as Google makes it for that width. */
    private fun loadBanner() {
        val density = activity.resources.displayMetrics.density
        val screen = if (root.width > 0) root.width else activity.resources.displayMetrics.widthPixels
        val width = ((screen - bars.left - bars.right) / density).toInt()
        val view = AdView(activity)
        view.adUnitId = bannerUnit
        view.setAdSize(AdSize.getLargeAnchoredAdaptiveBannerAdSize(activity, width))
        view.adListener = object : AdListener() {
            override fun onAdLoaded() {
                bannerLoaded = true
                changed()
            }

            override fun onAdFailedToLoad(error: LoadAdError) {
                Log.w(TAG, "Banner: ${error.message}")
            }
        }
        val layout = FrameLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT,
            Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL)
        root.addView(view, layout)
        banner = view
        place(bars)
        view.loadAd(AdRequest.Builder().build())
    }

    /** Above the navigation bar, between the side insets. */
    fun place(bars: Insets) {
        this.bars = bars
        val view = banner ?: return
        val layout = view.layoutParams as FrameLayout.LayoutParams
        layout.setMargins(bars.left, 0, bars.right, bars.bottom)
        view.layoutParams = layout
    }

    /** The screen turned: a new banner, for the new width. */
    fun resize() {
        val view = banner ?: return
        root.removeView(view)
        view.destroy()
        banner = null
        bannerLoaded = false
        if (bannerWanted && started) loadBanner()
        changed()
    }

    // ---- rewarded ads ---------------------------------------------------------------------------------

    private fun loadRewarded() {
        if (!started || rewarded != null || loading) return
        loading = true
        RewardedAd.load(activity, rewardedUnit, AdRequest.Builder().build(), object : RewardedAdLoadCallback() {
            override fun onAdLoaded(ad: RewardedAd) {
                loading = false
                rewarded = ad
                report()
            }

            override fun onAdFailedToLoad(error: LoadAdError) {
                loading = false
                Log.w(TAG, "Rewarded ad: ${error.message}")
                later.postDelayed(::loadRewarded, 60_000)   // none to be had now: try again in a minute
            }
        })
    }

    /** Shows the rewarded ad loaded; [done] gets whether the player earned the reward, once it has closed. */
    fun showRewarded(done: (Boolean) -> Unit) {
        val ad = rewarded
        if (ad == null || showing) {
            done(false)
            return
        }
        showing = true
        report()
        var earned = false
        ad.fullScreenContentCallback = object : FullScreenContentCallback() {
            override fun onAdShowedFullScreenContent() = bridge.send("pause", "ad")

            override fun onAdDismissedFullScreenContent() {
                bridge.send("resume", "ad")
                finished()
                done(earned)
            }

            override fun onAdFailedToShowFullScreenContent(error: AdError) {
                Log.w(TAG, "Rewarded ad: ${error.message}")
                finished()
                done(false)
            }
        }
        ad.show(activity) { earned = true }
    }

    /** The ad shown is spent: the next one loads. */
    private fun finished() {
        showing = false
        rewarded = null
        report()
        loadRewarded()
    }

    // ---- consent --------------------------------------------------------------------------------------

    /** Google's form again, for the player to change their choices. */
    fun showPrivacyChoices() {
        UserMessagingPlatform.showPrivacyOptionsForm(activity) { error ->
            if (error != null) Log.w(TAG, "Privacy choices: ${error.message}")
            begin()
        }
    }

    fun pause() {
        banner?.pause()
    }

    fun resume() {
        banner?.resume()
    }

    fun destroy() {
        later.removeCallbacksAndMessages(null)
        banner?.destroy()
        banner = null
    }
}
