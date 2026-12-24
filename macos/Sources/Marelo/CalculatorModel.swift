import Foundation
#if canImport(Combine)
import Combine
#endif

#if !canImport(Combine)
protocol ObservableObject: AnyObject {}

@propertyWrapper
struct Published<Value> {
    var wrappedValue: Value

    init(wrappedValue: Value) {
        self.wrappedValue = wrappedValue
    }
}
#endif

// MARK: - View Model & Modes

enum CalculatorMode: String, CaseIterable, Identifiable {
    case calculator
    case calculus
    case graph

    var id: String { rawValue }

    var title: String {
        switch self {
        case .calculator:
            return Tr("Hesap", "Calc")
        case .calculus:
            return Tr("Analiz", "Calculus")
        case .graph:
            return Tr("Grafik", "Graph")
        }
    }
}

final class CalculatorViewModel: ObservableObject {
    static let angleModeKey = "calculatorAngleMode"

    @Published var mode: CalculatorMode = .calculator
    @Published var angleMode: AngleMode
    @Published var expression: String = ""
    @Published var displayResult: String = "0"
    @Published var errorMessage: String? = nil
    @Published var lastAnswer: Double? = nil

    // Calculus state
    @Published var derivativePointText: String = "1"
    @Published var derivativeResultText: String = "—"
    @Published var functionAtPointText: String? = nil
    @Published var derivativeError: String? = nil

    @Published var integralLowerText: String = "0"
    @Published var integralUpperText: String = "1"
    @Published var integralResultText: String = "—"
    @Published var integralError: String? = nil

    // Graph state
    @Published var graphXMinText: String = "-10"
    @Published var graphXMaxText: String = "10"
    @Published var graphData: GraphData? = nil
    @Published var graphError: String? = nil

    private let engine = CalculatorEngine()

    init() {
        let saved = UserDefaults.standard.string(forKey: Self.angleModeKey) ?? ""
        self.angleMode = AngleMode(rawValue: saved) ?? .rad
    }

    var hasVariableX: Bool {
        (try? engine.compile(expression).containsVariable) ?? false
    }

    func selectMode(_ newMode: CalculatorMode) {
        mode = newMode
        errorMessage = nil
        switch newMode {
        case .calculator:
            break
        case .calculus:
            if !expression.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                computeDerivative(updateAnswer: false)
                computeIntegral(updateAnswer: false)
            }
        case .graph:
            if !expression.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                refreshGraph()
            }
        }
    }

    func selectAngleMode(_ newAngleMode: AngleMode) {
        guard angleMode != newAngleMode else { return }
        angleMode = newAngleMode
        UserDefaults.standard.set(newAngleMode.rawValue, forKey: Self.angleModeKey)
        guard !expression.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
        switch mode {
        case .calculator:
            evaluateExpression()
        case .calculus:
            computeDerivative(updateAnswer: false)
            computeIntegral(updateAnswer: false)
        case .graph:
            refreshGraph()
        }
    }

    func insert(_ text: String) {
        errorMessage = nil
        if expression.count + text.count <= engine.limits.maxInputLength {
            expression.append(text)
        } else {
            errorMessage = MathError.inputTooLong(limit: engine.limits.maxInputLength).localizedDescription
        }
    }

    func backspace() {
        errorMessage = nil
        guard !expression.isEmpty else {
            displayResult = "0"
            return
        }
        expression.removeLast()
        if expression.isEmpty {
            displayResult = "0"
        }
    }

    func clear() {
        expression = ""
        displayResult = "0"
        errorMessage = nil
        derivativeResultText = "—"
        functionAtPointText = nil
        derivativeError = nil
        integralResultText = "—"
        integralError = nil
        graphData = nil
        graphError = nil
    }

    func insertLastAnswer() {
        guard let ans = lastAnswer else { return }
        let literal = String(ans).replacingOccurrences(of: "e", with: "E")
        insert("(\(literal))")
    }

    func submitCurrentMode() {
        switch mode {
        case .calculator:
            evaluateExpression()
        case .calculus:
            computeDerivative(updateAnswer: false)
            computeIntegral(updateAnswer: false)
        case .graph:
            refreshGraph()
        }
    }

    func evaluateExpression() {
        let trimmed = expression.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            displayResult = "0"
            errorMessage = nil
            return
        }
        do {
            let value = try engine.evaluate(trimmed, x: nil, angleMode: angleMode)
            lastAnswer = value
            displayResult = CalculatorFormatter.format(value)
            errorMessage = nil
        } catch let error as MathError {
            errorMessage = error.localizedDescription
        } catch {
            errorMessage = Tr("Hesaplama hatası", "Calculation error")
        }
    }

    func computeDerivative(updateAnswer: Bool = true) {
        let trimmed = expression.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            derivativeError = MathError.emptyExpression.localizedDescription
            derivativeResultText = "—"
            functionAtPointText = nil
            return
        }
        do {
            let x0 = try engine.parseBound(derivativePointText, angleMode: angleMode)
            let compiled = try engine.compile(trimmed)
            let fx = try engine.evaluate(compiled, x: x0, angleMode: angleMode)
            let dfx = try engine.derivative(of: compiled, at: x0, angleMode: angleMode)
            functionAtPointText = CalculatorFormatter.format(fx)
            derivativeResultText = CalculatorFormatter.format(dfx)
            if updateAnswer {
                displayResult = derivativeResultText
                lastAnswer = dfx
            }
            derivativeError = nil
            errorMessage = nil
        } catch let error as MathError {
            derivativeError = error.localizedDescription
            derivativeResultText = "—"
            functionAtPointText = nil
        } catch {
            derivativeError = Tr("Türev hesaplanamadı", "Could not compute derivative")
            derivativeResultText = "—"
            functionAtPointText = nil
        }
    }

    func computeIntegral(updateAnswer: Bool = true) {
        let trimmed = expression.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            integralError = MathError.emptyExpression.localizedDescription
            integralResultText = "—"
            return
        }
        do {
            let a = try engine.parseBound(integralLowerText, angleMode: angleMode)
            let b = try engine.parseBound(integralUpperText, angleMode: angleMode)
            let result = try engine.integral(of: trimmed, from: a, to: b, angleMode: angleMode, intervals: 200)
            integralResultText = CalculatorFormatter.format(result)
            if updateAnswer {
                displayResult = integralResultText
                lastAnswer = result
            }
            integralError = nil
            errorMessage = nil
        } catch let error as MathError {
            integralError = error.localizedDescription
            integralResultText = "—"
        } catch {
            integralError = Tr("İntegral hesaplanamadı", "Could not compute integral")
            integralResultText = "—"
        }
    }

    func refreshGraph() {
        let trimmed = expression.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            graphData = nil
            graphError = Tr("Grafik için ifade gir", "Enter an expression to plot")
            return
        }
        do {
            let xMin = try engine.parseBound(graphXMinText, angleMode: angleMode)
            let xMax = try engine.parseBound(graphXMaxText, angleMode: angleMode)
            let data = try engine.sampleGraph(
                expression: trimmed,
                xMin: xMin,
                xMax: xMax,
                sampleCount: 160,
                angleMode: angleMode
            )
            graphData = data
            graphError = nil
            errorMessage = nil
        } catch let error as MathError {
            graphData = nil
            graphError = error.localizedDescription
        } catch {
            graphData = nil
            graphError = Tr("Grafik çizilemedi", "Could not plot graph")
        }
    }

    func zoomGraph(factor: Double) {
        do {
            let xMin = try engine.parseBound(graphXMinText, angleMode: angleMode)
            let xMax = try engine.parseBound(graphXMaxText, angleMode: angleMode)
            guard xMax > xMin else {
                throw MathError.invalidBounds(Tr("Üst sınır daha büyük olmalı", "Upper bound must be greater"))
            }
            let center = xMin * 0.5 + xMax * 0.5
            let halfSpan = max(1e-4, min(1e5, (xMax - xMin) * 0.5 * factor))
            graphXMinText = CalculatorFormatter.format(center - halfSpan)
            graphXMaxText = CalculatorFormatter.format(center + halfSpan)
            refreshGraph()
        } catch {
            graphError = error.localizedDescription
            graphData = nil
        }
    }

    func applyGraphPreset(minText: String, maxText: String) {
        graphXMinText = minText
        graphXMaxText = maxText
        refreshGraph()
    }
}
