package engine.app

import android.os.Build
import android.view.HapticFeedbackConstants
import android.view.View

/**
 * The game's haptics (Engine.IHaptics), played as the web view's own haptic feedback: the feels Android's own apps
 * use, which follow the phone's setting for touch feedback, and need no permission.
 */
internal object Haptics {
    fun play(view: View, kind: String, strength: Double) {
        val feedback = when (kind) {
            "tap" -> HapticFeedbackConstants.VIRTUAL_KEY
            "tick" -> HapticFeedbackConstants.CLOCK_TICK
            "impact" -> when {
                strength < 0.34 -> HapticFeedbackConstants.CLOCK_TICK
                strength < 0.67 -> HapticFeedbackConstants.VIRTUAL_KEY
                else -> HapticFeedbackConstants.LONG_PRESS
            }
            "success" -> if (Build.VERSION.SDK_INT >= 30) HapticFeedbackConstants.CONFIRM else HapticFeedbackConstants.VIRTUAL_KEY
            "warning" -> HapticFeedbackConstants.LONG_PRESS
            "failure" -> if (Build.VERSION.SDK_INT >= 30) HapticFeedbackConstants.REJECT else HapticFeedbackConstants.LONG_PRESS
            else -> return
        }
        view.performHapticFeedback(feedback)
    }
}
