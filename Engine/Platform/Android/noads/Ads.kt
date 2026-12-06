package engine.app

import android.widget.FrameLayout
import androidx.core.graphics.Insets
import org.json.JSONObject

/**
 * No ads: the app built with ads=false in game.properties, which has no ad code in it at all. The game sees
 * Engine.IAds.Available false. The ads=true build has Google's instead (../ads/Ads.kt), behind the same calls.
 */
@Suppress("UNUSED_PARAMETER")
internal class Ads(activity: GameActivity, root: FrameLayout, bridge: Bridge, changed: () -> Unit) {
    /** The banner's height, in pixels, while one shows: never. */
    val bannerHeight get() = 0

    fun start() {}

    fun state(): JSONObject = JSONObject()
        .put("available", false)
        .put("rewardReady", false)
        .put("privacyRequired", false)

    fun showBanner(show: Boolean) {}

    fun showRewarded(done: (Boolean) -> Unit) = done(false)

    fun showPrivacyChoices() {}

    fun place(bars: Insets) {}

    fun resize() {}

    fun pause() {}

    fun resume() {}

    fun destroy() {}
}
