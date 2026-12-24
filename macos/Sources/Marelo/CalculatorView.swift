import SwiftUI

// MARK: - Palette & Key Styling

private enum CalcTheme {
    static let parentBlack = Color.black
    static let cardCharcoal = Color(white: 0.10)
    static let trackCharcoal = Color(white: 0.12)
    static let sciKeyCharcoal = Color(white: 0.13)
    static let numKeyCharcoal = Color(white: 0.19)
    static let opKeyCharcoal = Color(white: 0.24)
    static let accentBlue = Color(red: 0.04, green: 0.52, blue: 1.0)
    static let errorCoral = Color(red: 1.0, green: 0.42, blue: 0.42)
    static let borderSubtle = Color.white.opacity(0.10)
}

private enum KeyVariant {
    case number
    case function
    case `operator`
    case accent
    case destructive

    var fillColor: Color {
        switch self {
        case .number: return CalcTheme.numKeyCharcoal
        case .function: return CalcTheme.sciKeyCharcoal
        case .operator: return CalcTheme.opKeyCharcoal
        case .accent: return CalcTheme.accentBlue
        case .destructive: return CalcTheme.sciKeyCharcoal
        }
    }

    var textColor: Color {
        switch self {
        case .destructive: return CalcTheme.errorCoral
        default: return Color.white
        }
    }
}

private struct CharcoalKeyButtonStyle: ButtonStyle {
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let variant: KeyVariant
    let cornerRadius: CGFloat

    init(variant: KeyVariant, cornerRadius: CGFloat = 7) {
        self.variant = variant
        self.cornerRadius = cornerRadius
    }

    func makeBody(configuration: Configuration) -> some View {
        let shape = RoundedRectangle(cornerRadius: cornerRadius, style: .continuous)
        configuration.label
            .foregroundStyle(variant.textColor)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(
                shape.fill(variant.fillColor)
                    .overlay(
                        shape.fill(Color.white.opacity(configuration.isPressed ? 0.14 : 0.0))
                    )
            )
            .overlay(
                shape.strokeBorder(
                    variant == .accent ? Color.white.opacity(0.16) : CalcTheme.borderSubtle,
                    lineWidth: 0.6
                )
            )
            .scaleEffect(configuration.isPressed && !reduceMotion ? 0.96 : 1.0)
            .animation(reduceMotion ? nil : .easeOut(duration: 0.08), value: configuration.isPressed)
    }
}

// MARK: - Main Calculator View (306 x 372 pt)

@MainActor
struct Calculator: View {
    @ObservedObject private var viewModel: CalculatorViewModel

    init(viewModel: CalculatorViewModel) {
        self.viewModel = viewModel
    }

    var body: some View {
        VStack(spacing: 0) {
            headerBar
                .frame(height: 26)

            Spacer().frame(height: 6)

            expressionCard
                .frame(height: 68)

            Spacer().frame(height: 8)

            Group {
                switch viewModel.mode {
                case .calculator:
                    keypadView
                case .calculus:
                    calculusView
                case .graph:
                    graphView
                }
            }
            .frame(height: 248)
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 8)
        .frame(width: 306, height: 372)
        .background(CalcTheme.parentBlack)
        .foregroundStyle(Color.white)
        .environment(\.colorScheme, .dark)
        .clipped()
    }

    // MARK: - Header Bar (Mode Picker + RAD/DEG)

    private var headerBar: some View {
        HStack(spacing: 8) {
            HStack(spacing: 2) {
                ForEach(CalculatorMode.allCases) { item in
                    let isSelected = viewModel.mode == item
                    Button {
                        viewModel.selectMode(item)
                    } label: {
                        Text(item.title)
                            .font(.system(size: 11, weight: isSelected ? .semibold : .medium, design: .rounded))
                            .foregroundStyle(isSelected ? Color.white : Color.white.opacity(0.68))
                            .frame(maxWidth: .infinity, maxHeight: .infinity)
                            .background(
                                RoundedRectangle(cornerRadius: 5.5, style: .continuous)
                                    .fill(isSelected ? CalcTheme.accentBlue : Color.clear)
                            )
                    }
                    .buttonStyle(.plain)
                    .accessibilityLabel(item.title)
                    .accessibilityAddTraits(isSelected ? .isSelected : [])
                }
            }
            .padding(2)
            .frame(width: 194, height: 26)
            .background(
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                    .fill(CalcTheme.trackCharcoal)
            )
            .overlay(
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                    .strokeBorder(CalcTheme.borderSubtle, lineWidth: 0.6)
            )

            HStack(spacing: 2) {
                ForEach(AngleMode.allCases, id: \.self) { angle in
                    let isSelected = viewModel.angleMode == angle
                    Button {
                        viewModel.selectAngleMode(angle)
                    } label: {
                        Text(angle.shortTitle)
                            .font(.system(size: 10.5, weight: .semibold, design: .rounded))
                            .foregroundStyle(isSelected ? Color.white : Color.white.opacity(0.62))
                            .frame(maxWidth: .infinity, maxHeight: .infinity)
                            .background(
                                RoundedRectangle(cornerRadius: 5.5, style: .continuous)
                                    .fill(isSelected ? CalcTheme.accentBlue : Color.clear)
                            )
                    }
                    .buttonStyle(.plain)
                    .accessibilityLabel(angle == .rad ? Tr("Radyan", "Radians") : Tr("Derece", "Degrees"))
                    .accessibilityAddTraits(isSelected ? .isSelected : [])
                }
            }
            .padding(2)
            .frame(width: 84, height: 26)
            .background(
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                    .fill(CalcTheme.trackCharcoal)
            )
            .overlay(
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                    .strokeBorder(CalcTheme.borderSubtle, lineWidth: 0.6)
            )
        }
    }

    // MARK: - Expression Field & Display Card

    private var expressionCard: some View {
        let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
        return VStack(spacing: 4) {
            HStack(spacing: 6) {
                TextField(
                    "",
                    text: $viewModel.expression,
                    prompt: Text(Tr("Ör. sin(x)+x²", "e.g. sin(x)+x²"))
                        .foregroundColor(Color.white.opacity(0.34))
                )
                .textFieldStyle(.plain)
                .font(.system(size: 13.5, weight: .medium, design: .monospaced))
                .foregroundStyle(Color.white)
                .accessibilityLabel(Tr("Matematik ifadesi", "Math expression"))
                .onSubmit {
                    viewModel.submitCurrentMode()
                }

                Button {
                    viewModel.backspace()
                } label: {
                    Image(systemName: "delete.left")
                        .font(.system(size: 11, weight: .medium))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 5))
                .frame(width: 24, height: 22)
                .help(Tr("Geri sil", "Backspace"))
                .accessibilityLabel(Tr("Geri sil", "Backspace"))

                Button {
                    viewModel.clear()
                } label: {
                    Text("C")
                        .font(.system(size: 11, weight: .semibold, design: .rounded))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .destructive, cornerRadius: 5))
                .frame(width: 22, height: 22)
                .help(Tr("Temizle", "Clear"))
                .accessibilityLabel(Tr("Temizle", "Clear"))
            }
            .frame(height: 26)

            Rectangle()
                .fill(Color.white.opacity(0.08))
                .frame(height: 0.5)

            HStack(alignment: .firstTextBaseline, spacing: 6) {
                Text(
                    viewModel.hasVariableX
                        ? "f(x)"
                        : (viewModel.errorMessage == nil ? Tr("Sonuç", "Result") : Tr("Hata", "Error"))
                )
                .font(.system(size: 10, weight: .semibold, design: .monospaced))
                .foregroundStyle(
                    viewModel.errorMessage != nil
                        ? CalcTheme.errorCoral
                        : (viewModel.hasVariableX ? CalcTheme.accentBlue : Color.white.opacity(0.45))
                )

                Spacer(minLength: 4)

                if let errorText = viewModel.errorMessage {
                    Text(errorText)
                        .font(.system(size: 11.5, weight: .medium, design: .rounded))
                        .foregroundStyle(CalcTheme.errorCoral)
                        .lineLimit(1)
                        .minimumScaleFactor(0.75)
                        .accessibilityLabel(Tr("Hata", "Error"))
                        .accessibilityValue(errorText)
                } else {
                    Text(viewModel.displayResult)
                        .font(.system(size: 18, weight: .semibold, design: .rounded))
                        .monospacedDigit()
                        .foregroundStyle(Color.white)
                        .lineLimit(1)
                        .minimumScaleFactor(0.6)
                        .textSelection(.enabled)
                        .accessibilityLabel(Tr("Sonuç", "Result"))
                        .accessibilityValue(viewModel.displayResult)
                }
            }
            .frame(height: 24)
        }
        .padding(.horizontal, 9)
        .padding(.vertical, 6)
        .background(shape.fill(CalcTheme.cardCharcoal))
        .overlay(shape.strokeBorder(CalcTheme.borderSubtle, lineWidth: 0.8))
    }

    // MARK: - Mode 1: Keypad (5 columns x 7 rows)

    private var keypadView: some View {
        VStack(spacing: 4) {
            HStack(spacing: 4) {
                calcKey("sin", variant: .function, label: Tr("Sinüs", "Sine")) { viewModel.insert("sin(") }
                calcKey("cos", variant: .function, label: Tr("Kosinüs", "Cosine")) { viewModel.insert("cos(") }
                calcKey("tan", variant: .function, label: Tr("Tanjant", "Tangent")) { viewModel.insert("tan(") }
                calcKey("ln", variant: .function, label: Tr("Doğal logaritma", "Natural logarithm")) { viewModel.insert("ln(") }
                calcKey("log", variant: .function, label: Tr("Logaritma", "Logarithm")) { viewModel.insert("log(") }
            }
            HStack(spacing: 4) {
                calcKey("√", variant: .function, label: Tr("Karekök", "Square root")) { viewModel.insert("sqrt(") }
                calcKey("∛", variant: .function, label: Tr("Küpkök", "Cube root")) { viewModel.insert("cbrt(") }
                calcKey("xʸ", variant: .function, label: Tr("Üs", "Power")) { viewModel.insert("^") }
                calcKey("π", variant: .function, label: Tr("Pi", "Pi")) { viewModel.insert("π") }
                calcKey("e", variant: .function, label: Tr("Euler sayısı e", "Euler's number e")) { viewModel.insert("e") }
            }
            HStack(spacing: 4) {
                calcKey("(", variant: .function, label: Tr("Sol parantez", "Left parenthesis")) { viewModel.insert("(") }
                calcKey(")", variant: .function, label: Tr("Sağ parantez", "Right parenthesis")) { viewModel.insert(")") }
                calcKey("x", variant: .operator, label: Tr("Değişken x", "Variable x")) { viewModel.insert("x") }
                calcKey("⌫", variant: .operator, label: Tr("Geri sil", "Backspace")) { viewModel.backspace() }
                calcKey("C", variant: .destructive, label: Tr("Temizle", "Clear")) { viewModel.clear() }
            }
            HStack(spacing: 4) {
                calcKey("7", variant: .number) { viewModel.insert("7") }
                calcKey("8", variant: .number) { viewModel.insert("8") }
                calcKey("9", variant: .number) { viewModel.insert("9") }
                calcKey("÷", variant: .operator, label: Tr("Böl", "Divide")) { viewModel.insert("/") }
                calcKey("x²", variant: .function, label: Tr("Kare", "Square")) { viewModel.insert("^2") }
            }
            HStack(spacing: 4) {
                calcKey("4", variant: .number) { viewModel.insert("4") }
                calcKey("5", variant: .number) { viewModel.insert("5") }
                calcKey("6", variant: .number) { viewModel.insert("6") }
                calcKey("×", variant: .operator, label: Tr("Çarp", "Multiply")) { viewModel.insert("*") }
                calcKey("abs", variant: .function, label: Tr("Mutlak değer", "Absolute value")) { viewModel.insert("abs(") }
            }
            HStack(spacing: 4) {
                calcKey("1", variant: .number) { viewModel.insert("1") }
                calcKey("2", variant: .number) { viewModel.insert("2") }
                calcKey("3", variant: .number) { viewModel.insert("3") }
                calcKey("−", variant: .operator, label: Tr("Eksi", "Minus")) { viewModel.insert("-") }
                calcKey("Ans", variant: .function, label: Tr("Önceki sonuç", "Previous answer")) { viewModel.insertLastAnswer() }
            }
            HStack(spacing: 4) {
                calcKey("0", variant: .number) { viewModel.insert("0") }
                calcKey(".", variant: .number, label: Tr("Ondalık nokta", "Decimal point")) { viewModel.insert(".") }
                calcKey("%", variant: .function, label: Tr("Yüzde", "Percent")) { viewModel.insert("%") }
                calcKey("+", variant: .operator, label: Tr("Artı", "Plus")) { viewModel.insert("+") }
                calcKey("=", variant: .accent, label: Tr("Hesapla", "Equals")) { viewModel.evaluateExpression() }
            }
        }
    }

    private func calcKey(
        _ title: String,
        variant: KeyVariant,
        label: String? = nil,
        action: @escaping () -> Void
    ) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: title.count > 2 ? 11.5 : 13.5, weight: variant == .number || variant == .accent ? .semibold : .medium, design: .rounded))
                .lineLimit(1)
        }
        .buttonStyle(CharcoalKeyButtonStyle(variant: variant, cornerRadius: 7))
        .accessibilityLabel(label ?? title)
    }

    // MARK: - Mode 2: Calculus (Derivative & Definite Integral)

    private var calculusView: some View {
        VStack(spacing: 8) {
            HStack(spacing: 4) {
                quickChip("x", label: Tr("Değişken x", "Variable x")) { viewModel.insert("x") }
                quickChip("^", label: Tr("Üs", "Power")) { viewModel.insert("^") }
                quickChip("√", label: Tr("Karekök", "Square root")) { viewModel.insert("sqrt(") }
                quickChip("sin", label: Tr("Sinüs", "Sine")) { viewModel.insert("sin(") }
                quickChip("cos", label: Tr("Kosinüs", "Cosine")) { viewModel.insert("cos(") }
                quickChip("π", label: Tr("Pi", "Pi")) { viewModel.insert("π") }
                quickChip("(", label: Tr("Sol parantez", "Left parenthesis")) { viewModel.insert("(") }
                quickChip(")", label: Tr("Sağ parantez", "Right parenthesis")) { viewModel.insert(")") }
            }
            .frame(height: 24)

            // Derivative Card
            VStack(alignment: .leading, spacing: 6) {
                HStack {
                    Text(Tr("Sayısal Türev", "Numeric derivative"))
                        .font(.system(size: 11.5, weight: .semibold, design: .rounded))
                    Text("f'(x₀)")
                        .font(.system(size: 11, weight: .medium, design: .monospaced))
                        .foregroundStyle(CalcTheme.accentBlue)
                    Spacer()
                    Button {
                        viewModel.computeDerivative()
                    } label: {
                        Text(Tr("Hesapla", "Compute"))
                            .font(.system(size: 10.5, weight: .semibold, design: .rounded))
                            .padding(.horizontal, 8)
                    }
                    .buttonStyle(CharcoalKeyButtonStyle(variant: .accent, cornerRadius: 6))
                    .frame(width: 64, height: 22)
                    .accessibilityLabel(Tr("Türevi hesapla", "Compute derivative"))
                }

                HStack(spacing: 6) {
                    Text("x₀ =")
                        .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.68))

                    compactInputField(
                        text: $viewModel.derivativePointText,
                        placeholder: "1",
                        label: Tr("Türev noktası x₀", "Derivative point x₀")
                    ) {
                        viewModel.computeDerivative()
                    }
                    .frame(width: 84, height: 24)

                    Spacer(minLength: 4)

                    if let fxText = viewModel.functionAtPointText {
                        Text("f(x₀) = \(fxText)")
                            .font(.system(size: 10.5, weight: .medium, design: .monospaced))
                            .foregroundStyle(Color.white.opacity(0.62))
                            .lineLimit(1)
                            .minimumScaleFactor(0.75)
                    }
                }

                HStack(spacing: 4) {
                    if let err = viewModel.derivativeError {
                        Text(err)
                            .font(.system(size: 11, weight: .medium, design: .rounded))
                            .foregroundStyle(CalcTheme.errorCoral)
                            .lineLimit(1)
                    } else {
                        Text("f'(x₀) =")
                            .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                            .foregroundStyle(Color.white.opacity(0.58))
                        Text(viewModel.derivativeResultText)
                            .font(.system(size: 14, weight: .semibold, design: .rounded))
                            .monospacedDigit()
                            .foregroundStyle(Color.white)
                            .lineLimit(1)
                            .minimumScaleFactor(0.75)
                            .textSelection(.enabled)
                    }
                    Spacer()
                }
            }
            .padding(.horizontal, 10)
            .padding(.vertical, 8)
            .frame(height: 92)
            .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(CalcTheme.cardCharcoal))
            .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).strokeBorder(CalcTheme.borderSubtle, lineWidth: 0.7))

            // Definite Integral Card
            VStack(alignment: .leading, spacing: 6) {
                HStack {
                    Text(Tr("Belirli İntegral", "Definite integral"))
                        .font(.system(size: 11.5, weight: .semibold, design: .rounded))
                    Text("∫ f(x) dx")
                        .font(.system(size: 11, weight: .medium, design: .monospaced))
                        .foregroundStyle(CalcTheme.accentBlue)
                    Spacer()
                    Button {
                        viewModel.computeIntegral()
                    } label: {
                        Text(Tr("Hesapla", "Compute"))
                            .font(.system(size: 10.5, weight: .semibold, design: .rounded))
                            .padding(.horizontal, 8)
                    }
                    .buttonStyle(CharcoalKeyButtonStyle(variant: .accent, cornerRadius: 6))
                    .frame(width: 64, height: 22)
                    .accessibilityLabel(Tr("İntegrali hesapla", "Compute integral"))
                }

                HStack(spacing: 6) {
                    Text("a =")
                        .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.68))

                    compactInputField(
                        text: $viewModel.integralLowerText,
                        placeholder: "0",
                        label: Tr("Alt sınır a", "Lower bound a")
                    ) {
                        viewModel.computeIntegral()
                    }
                    .frame(height: 24)

                    Text("b =")
                        .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.68))

                    compactInputField(
                        text: $viewModel.integralUpperText,
                        placeholder: "1",
                        label: Tr("Üst sınır b", "Upper bound b")
                    ) {
                        viewModel.computeIntegral()
                    }
                    .frame(height: 24)
                }

                Text(Tr("Uyarlamalı integral (pi, -2 vb. desteklenir)", "Adaptive integral (supports pi, -2, etc.)"))
                    .font(.system(size: 9.5, weight: .regular, design: .rounded))
                    .foregroundStyle(Color.white.opacity(0.42))
                    .lineLimit(1)

                HStack(spacing: 4) {
                    if let err = viewModel.integralError {
                        Text(err)
                            .font(.system(size: 11, weight: .medium, design: .rounded))
                            .foregroundStyle(CalcTheme.errorCoral)
                            .lineLimit(1)
                    } else {
                        Text("∫ =")
                            .font(.system(size: 12, weight: .medium, design: .monospaced))
                            .foregroundStyle(Color.white.opacity(0.58))
                        Text(viewModel.integralResultText)
                            .font(.system(size: 14.5, weight: .semibold, design: .rounded))
                            .monospacedDigit()
                            .foregroundStyle(Color.white)
                            .lineLimit(1)
                            .minimumScaleFactor(0.75)
                            .textSelection(.enabled)
                    }
                    Spacer()
                }
            }
            .padding(.horizontal, 10)
            .padding(.vertical, 8)
            .frame(height: 116)
            .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(CalcTheme.cardCharcoal))
            .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).strokeBorder(CalcTheme.borderSubtle, lineWidth: 0.7))
        }
    }

    private func quickChip(_ title: String, label: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: 10.5, weight: .medium, design: .monospaced))
        }
        .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 6))
        .accessibilityLabel(label)
    }

    private func compactInputField(
        text: Binding<String>,
        placeholder: String,
        label: String,
        onSubmit: @escaping () -> Void
    ) -> some View {
        let shape = RoundedRectangle(cornerRadius: 6, style: .continuous)
        return TextField(
            "",
            text: text,
            prompt: Text(placeholder).foregroundColor(Color.white.opacity(0.32))
        )
        .textFieldStyle(.plain)
        .font(.system(size: 11.5, weight: .medium, design: .monospaced))
        .foregroundStyle(Color.white)
        .padding(.horizontal, 6)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(shape.fill(Color(white: 0.16)))
        .overlay(shape.strokeBorder(CalcTheme.borderSubtle, lineWidth: 0.6))
        .accessibilityLabel(label)
        .onSubmit(onSubmit)
    }

    // MARK: - Mode 3: Compact Function Graph (Canvas)

    private var graphView: some View {
        VStack(spacing: 6) {
            HStack(spacing: 4) {
                Text("x:")
                    .font(.system(size: 11, weight: .medium, design: .monospaced))
                    .foregroundStyle(Color.white.opacity(0.65))

                compactInputField(
                    text: $viewModel.graphXMinText,
                    placeholder: "-10",
                    label: Tr("Minimum x sınırı", "Minimum x bound")
                ) {
                    viewModel.refreshGraph()
                }
                .frame(width: 58, height: 24)

                Text("…")
                    .font(.system(size: 11))
                    .foregroundStyle(Color.white.opacity(0.45))

                compactInputField(
                    text: $viewModel.graphXMaxText,
                    placeholder: "10",
                    label: Tr("Maksimum x sınırı", "Maximum x bound")
                ) {
                    viewModel.refreshGraph()
                }
                .frame(width: 58, height: 24)

                Spacer(minLength: 2)

                Button {
                    viewModel.zoomGraph(factor: 1.5)
                } label: {
                    Text("−")
                        .font(.system(size: 13, weight: .semibold))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 6))
                .frame(width: 24, height: 24)
                .help(Tr("Uzaklaştır", "Zoom out"))
                .accessibilityLabel(Tr("Uzaklaştır", "Zoom out"))

                Button {
                    viewModel.zoomGraph(factor: 0.65)
                } label: {
                    Text("+")
                        .font(.system(size: 13, weight: .semibold))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 6))
                .frame(width: 24, height: 24)
                .help(Tr("Yakınlaştır", "Zoom in"))
                .accessibilityLabel(Tr("Yakınlaştır", "Zoom in"))

                Button {
                    viewModel.refreshGraph()
                } label: {
                    Text(Tr("Çiz", "Plot"))
                        .font(.system(size: 11, weight: .semibold, design: .rounded))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .accent, cornerRadius: 6))
                .frame(width: 44, height: 24)
                .accessibilityLabel(Tr("Grafiği çiz", "Plot graph"))
            }
            .frame(height: 28)

            // Canvas Graph Card
            ZStack {
                RoundedRectangle(cornerRadius: 9, style: .continuous)
                    .fill(Color(white: 0.06))

                if let data = viewModel.graphData {
                    FunctionGraphCanvas(data: data)
                        .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                        .padding(1)
                } else {
                    VStack(spacing: 4) {
                        Image(systemName: "chart.xyaxis.line")
                            .font(.system(size: 18, weight: .light))
                            .foregroundStyle(
                                viewModel.graphError != nil
                                    ? CalcTheme.errorCoral
                                    : CalcTheme.accentBlue.opacity(0.75)
                            )
                        Text(viewModel.graphError ?? Tr("Fonksiyon gir ve Çiz'e bas", "Enter a function and click Plot"))
                            .font(.system(size: 11, weight: .medium, design: .rounded))
                            .foregroundStyle(
                                viewModel.graphError != nil
                                    ? CalcTheme.errorCoral
                                    : Color.white.opacity(0.52)
                            )
                            .multilineTextAlignment(.center)
                            .padding(.horizontal, 12)
                    }
                }
            }
            .frame(height: 186)
            .overlay(
                RoundedRectangle(cornerRadius: 9, style: .continuous)
                    .strokeBorder(CalcTheme.borderSubtle, lineWidth: 0.8)
            )

            // Footer Range Info & Presets
            HStack(spacing: 4) {
                if let data = viewModel.graphData {
                    Text("y: [\(CalculatorFormatter.formatAxisTick(data.yMin)), \(CalculatorFormatter.formatAxisTick(data.yMax))]")
                        .font(.system(size: 10, weight: .medium, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.55))
                        .lineLimit(1)
                } else {
                    Text(Tr("Örnek: sin(x), x^2-4", "Example: sin(x), x^2-4"))
                        .font(.system(size: 10, weight: .regular, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.42))
                        .lineLimit(1)
                }

                Spacer()

                Button {
                    viewModel.applyGraphPreset(minText: "-2*pi", maxText: "2*pi")
                } label: {
                    Text("±2π")
                        .font(.system(size: 10, weight: .medium, design: .monospaced))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 5))
                .frame(width: 36, height: 22)
                .accessibilityLabel(Tr("x aralığını -2π ile 2π yap", "Set x range to -2π to 2π"))

                Button {
                    viewModel.applyGraphPreset(minText: "-10", maxText: "10")
                } label: {
                    Text("±10")
                        .font(.system(size: 10, weight: .medium, design: .monospaced))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 5))
                .frame(width: 36, height: 22)
                .accessibilityLabel(Tr("x aralığını -10 ile 10 yap", "Set x range to -10 to 10"))
            }
            .frame(height: 22)
        }
    }
}

// MARK: - Canvas Function Graph Renderer

private struct FunctionGraphCanvas: View {
    let data: GraphData

    private var accessibilityDescription: String {
        let xMinText = CalculatorFormatter.formatAxisTick(data.xMin)
        let xMaxText = CalculatorFormatter.formatAxisTick(data.xMax)
        let yMinText = CalculatorFormatter.formatAxisTick(data.yMin)
        let yMaxText = CalculatorFormatter.formatAxisTick(data.yMax)
        return Tr(
            "Fonksiyon grafiği, x aralığı \(xMinText) ile \(xMaxText), y aralığı \(yMinText) ile \(yMaxText)",
            "Function graph, x from \(xMinText) to \(xMaxText), y from \(yMinText) to \(yMaxText)"
        )
    }

    var body: some View {
        Canvas { context, size in
            guard size.width > 16, size.height > 28 else { return }

            let sideInset: CGFloat = 10
            let topInset: CGFloat = 10
            let bottomInset: CGFloat = 18
            let plotRect = CGRect(
                x: sideInset,
                y: topInset,
                width: size.width - sideInset * 2,
                height: size.height - topInset - bottomInset
            )

            let xSpan = max(data.xMax - data.xMin, 1e-9)
            let ySpan = max(data.yMax - data.yMin, 1e-9)

            func mapX(_ x: Double) -> CGFloat {
                let ratio = (x - data.xMin) / xSpan
                return plotRect.minX + CGFloat(ratio) * plotRect.width
            }

            func mapY(_ y: Double) -> CGFloat {
                let clamped = min(max(y, data.yMin - ySpan * 4.0), data.yMax + ySpan * 4.0)
                let ratio = (clamped - data.yMin) / ySpan
                return plotRect.maxY - CGFloat(ratio) * plotRect.height
            }

            // Subtle background grid (4x4 divisions)
            var gridPath = Path()
            for step in 0...4 {
                let fraction = CGFloat(step) / 4.0
                let gx = plotRect.minX + plotRect.width * fraction
                let gy = plotRect.minY + plotRect.height * fraction
                gridPath.move(to: CGPoint(x: gx, y: plotRect.minY))
                gridPath.addLine(to: CGPoint(x: gx, y: plotRect.maxY))
                gridPath.move(to: CGPoint(x: plotRect.minX, y: gy))
                gridPath.addLine(to: CGPoint(x: plotRect.maxX, y: gy))
            }
            context.stroke(gridPath, with: .color(Color.white.opacity(0.08)), lineWidth: 0.5)

            // Coordinate axes when zero is visible
            var axesPath = Path()
            if data.xMin <= 0 && data.xMax >= 0 {
                let xZero = mapX(0)
                axesPath.move(to: CGPoint(x: xZero, y: plotRect.minY))
                axesPath.addLine(to: CGPoint(x: xZero, y: plotRect.maxY))
            }
            if data.yMin <= 0 && data.yMax >= 0 {
                let yZero = mapY(0)
                axesPath.move(to: CGPoint(x: plotRect.minX, y: yZero))
                axesPath.addLine(to: CGPoint(x: plotRect.maxX, y: yZero))
            }
            context.stroke(axesPath, with: .color(Color.white.opacity(0.32)), lineWidth: 1.0)

            // Curve path with asymptote jump break protection; off-screen segments clip to plotRect
            var curvePath = Path()
            var isDrawingSegment = false
            var lastY: Double? = nil
            let jumpThreshold = ySpan * 1.6

            for sample in data.samples {
                guard let y = sample.y, y.isFinite else {
                    isDrawingSegment = false
                    lastY = nil
                    continue
                }

                let point = CGPoint(x: mapX(sample.x), y: mapY(y))
                if let prevY = lastY {
                    let crossedViewport = (prevY > data.yMax && y < data.yMin)
                        || (prevY < data.yMin && y > data.yMax)
                    if crossedViewport || Swift.abs(y - prevY) > jumpThreshold {
                        isDrawingSegment = false
                    }
                }

                if isDrawingSegment {
                    curvePath.addLine(to: point)
                } else {
                    curvePath.move(to: point)
                    isDrawingSegment = true
                }
                lastY = y
            }

            context.drawLayer { layer in
                layer.clip(to: Path(plotRect))
                layer.stroke(
                    curvePath,
                    with: .color(CalcTheme.accentBlue.opacity(0.26)),
                    style: StrokeStyle(lineWidth: 4.5, lineCap: .round, lineJoin: .round)
                )
                layer.stroke(
                    curvePath,
                    with: .color(CalcTheme.accentBlue),
                    style: StrokeStyle(lineWidth: 1.9, lineCap: .round, lineJoin: .round)
                )
            }

            // Non-overlapping axis labels: y bounds along left edge of plot, x bounds below plot
            let labelFont = Font.system(size: 8.5, weight: .medium, design: .monospaced)
            let labelColor = Color.white.opacity(0.55)

            context.draw(
                Text("y: \(CalculatorFormatter.formatAxisTick(data.yMax))")
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.minX + 3, y: plotRect.minY + 1),
                anchor: .topLeading
            )
            context.draw(
                Text("y: \(CalculatorFormatter.formatAxisTick(data.yMin))")
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.minX + 3, y: plotRect.maxY - 1),
                anchor: .bottomLeading
            )
            context.draw(
                Text("x: \(CalculatorFormatter.formatAxisTick(data.xMin))")
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.minX, y: size.height - 2),
                anchor: .bottomLeading
            )
            context.draw(
                Text("x: \(CalculatorFormatter.formatAxisTick(data.xMax))")
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.maxX, y: size.height - 2),
                anchor: .bottomTrailing
            )
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(accessibilityDescription)
    }
}
