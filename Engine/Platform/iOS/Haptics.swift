import UIKit

/// The game's haptics (Engine.IHaptics), on the phone's haptic engine: the feels iOS's own apps use, which follow the
/// phone's setting for system haptics. On an iPad, which has no haptic engine, nothing.
@MainActor
enum Haptics {
    private static let light = UIImpactFeedbackGenerator(style: .light)
    private static let medium = UIImpactFeedbackGenerator(style: .medium)
    private static let selection = UISelectionFeedbackGenerator()
    private static let notification = UINotificationFeedbackGenerator()

    static func play(_ kind: String, strength: Double) {
        switch kind {
        case "tap": light.impactOccurred()
        case "tick": selection.selectionChanged()
        case "impact": medium.impactOccurred(intensity: CGFloat(min(1, max(0, strength))))
        case "success": notification.notificationOccurred(.success)
        case "warning": notification.notificationOccurred(.warning)
        case "failure": notification.notificationOccurred(.error)
        default: break
        }
    }
}
