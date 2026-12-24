import Foundation

/// Turkish and English live side by side at the call site, so a string cannot
/// be added in one language only.
enum Localization {
    static let key = "language"
    /// "auto" follows the system, "tr" and "en" override it.
    static var choice: String {
        let saved = UserDefaults.standard.string(forKey: key) ?? "auto"
        return ["tr", "en"].contains(saved) ? saved : "auto"
    }
    static var turkish: Bool {
        choice == "tr" || choice == "auto" && (Locale.preferredLanguages.first ?? "en").hasPrefix("tr")
    }
    static var locale: Locale { Locale(identifier: turkish ? "tr_TR" : "en_US") }
    /// Turkish writes the sign first: %62. English writes it last: 62%.
    static func percent(_ value: Int) -> String { turkish ? "%\(value)" : "\(value)%" }
}

func Tr(_ tr: String, _ en: String) -> String { Localization.turkish ? tr : en }
