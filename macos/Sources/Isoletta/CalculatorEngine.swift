import Foundation

// MARK: - Angle Mode & Engine Configuration

enum AngleMode: String, CaseIterable, Equatable, Sendable {
    case rad
    case deg

    var shortTitle: String {
        switch self {
        case .rad: return "RAD"
        case .deg: return "DEG"
        }
    }
}

struct CalculatorLimits: Equatable, Sendable {
    let maxInputLength: Int
    let maxTokens: Int
    let maxDepth: Int
    let maxASTNodes: Int
    let maxEvaluationSteps: Int
    let maxIntegralIntervals: Int
    let maxGraphSamples: Int

    init(
        maxInputLength: Int = 256,
        maxTokens: Int = 128,
        maxDepth: Int = 24,
        maxASTNodes: Int = 128,
        maxEvaluationSteps: Int = 256,
        maxIntegralIntervals: Int = 1000,
        maxGraphSamples: Int = 240
    ) {
        self.maxInputLength = maxInputLength
        self.maxTokens = maxTokens
        self.maxDepth = maxDepth
        self.maxASTNodes = maxASTNodes
        self.maxEvaluationSteps = maxEvaluationSteps
        self.maxIntegralIntervals = maxIntegralIntervals
        self.maxGraphSamples = maxGraphSamples
    }

    static let `default` = CalculatorLimits()
}

// MARK: - Math Errors

enum MathError: Error, Equatable, LocalizedError, Sendable {
    case emptyExpression
    case inputTooLong(limit: Int)
    case invalidCharacter(String)
    case invalidNumber(String)
    case unexpectedToken(String)
    case mismatchedParentheses
    case unknownIdentifier(String)
    case invalidArgumentCount(function: String, expected: String, got: Int)
    case maxDepthExceeded(limit: Int)
    case expressionTooComplex(limit: Int)
    case evaluationCostExceeded(limit: Int)
    case missingVariableValue
    case divisionByZero
    case mathDomainError(String)
    case overflow
    case invalidBounds(String)
    case nonFiniteResult

    var errorDescription: String? {
        switch self {
        case .emptyExpression:
            return Tr("İfade boş", "Expression is empty")
        case .inputTooLong(let limit):
            return Tr("İfade çok uzun (maks. \(limit))", "Expression is too long (max \(limit))")
        case .invalidCharacter(let ch):
            return Tr("Geçersiz karakter: \(ch)", "Invalid character: \(ch)")
        case .invalidNumber(let text):
            return Tr("Geçersiz sayı: \(text)", "Invalid number: \(text)")
        case .unexpectedToken(let token):
            return Tr("Beklenmeyen ifade: \(token)", "Unexpected token: \(token)")
        case .mismatchedParentheses:
            return Tr("Parantezler eşleşmiyor", "Mismatched parentheses")
        case .unknownIdentifier(let name):
            return Tr("Bilinmeyen sembol: \(name)", "Unknown symbol: \(name)")
        case .invalidArgumentCount(let fn, let expected, let got):
            return Tr(
                "\(fn) için \(expected) argüman gerekir (\(got))",
                "\(fn) requires \(expected) argument(s) (\(got))"
            )
        case .maxDepthExceeded(let limit):
            return Tr("Derinlik sınırı aşıldı (maks. \(limit))", "Depth limit exceeded (max \(limit))")
        case .expressionTooComplex(let limit):
            return Tr("İfade çok karmaşık (maks. \(limit))", "Expression is too complex (max \(limit))")
        case .evaluationCostExceeded(let limit):
            return Tr("Hesaplama sınırı aşıldı (maks. \(limit))", "Evaluation limit exceeded (max \(limit))")
        case .missingVariableValue:
            return Tr("'x' değeri gerekli", "Value for 'x' is required")
        case .divisionByZero:
            return Tr("Sıfıra bölme hatası", "Division by zero")
        case .mathDomainError(let detail):
            return detail.isEmpty ? Tr("Tanım kümesi hatası", "Domain error") : detail
        case .overflow:
            return Tr("Sayısal taşma", "Numeric overflow")
        case .invalidBounds(let detail):
            return detail.isEmpty ? Tr("Geçersiz sınır", "Invalid bounds") : detail
        case .nonFiniteResult:
            return Tr("Sonuç tanımsız", "Result is undefined")
        }
    }
}

// MARK: - Graph Data

struct GraphSample: Equatable, Sendable {
    let x: Double
    let y: Double?

    init(x: Double, y: Double?) {
        self.x = x
        self.y = y
    }
}

struct GraphData: Equatable, Sendable {
    let samples: [GraphSample]
    let xMin: Double
    let xMax: Double
    let yMin: Double
    let yMax: Double

    init(samples: [GraphSample], xMin: Double, xMax: Double, yMin: Double, yMax: Double) {
        self.samples = samples
        self.xMin = xMin
        self.xMax = xMax
        self.yMin = yMin
        self.yMax = yMax
    }
}

// MARK: - Tokenizer

enum MathToken: Equatable, Sendable {
    case number(Double)
    case variable
    case constant(MathConstant)
    case function(MathFunction)
    case plus
    case minus
    case multiply
    case divide
    case power
    case percent
    case sqrtPrefix
    case cbrtPrefix
    case leftParen
    case rightParen
    case comma

    var displayLabel: String {
        switch self {
        case .number(let v): return CalculatorFormatter.format(v)
        case .variable: return "x"
        case .constant(let c): return c.rawValue
        case .function(let f): return f.rawValue
        case .plus: return "+"
        case .minus: return "-"
        case .multiply: return "*"
        case .divide: return "/"
        case .power: return "^"
        case .percent: return "%"
        case .sqrtPrefix: return "√"
        case .cbrtPrefix: return "∛"
        case .leftParen: return "("
        case .rightParen: return ")"
        case .comma: return ","
        }
    }

    var canEndImplicitMultiplication: Bool {
        switch self {
        case .number, .variable, .constant, .rightParen, .percent:
            return true
        default:
            return false
        }
    }

    static func needsImplicitMultiplication(between prev: MathToken, and next: MathToken) -> Bool {
        switch next {
        case .variable, .constant, .function, .leftParen, .sqrtPrefix, .cbrtPrefix:
            return prev.canEndImplicitMultiplication
        case .number:
            switch prev {
            case .rightParen, .variable, .constant, .percent:
                return true
            default:
                return false
            }
        default:
            return false
        }
    }
}

enum MathConstant: String, Equatable, Sendable {
    case pi
    case e

    var value: Double {
        switch self {
        case .pi: return Double.pi
        case .e: return 2.71828182845904523536
        }
    }
}

enum MathFunction: String, Equatable, Sendable {
    case sin
    case cos
    case tan
    case asin
    case acos
    case atan
    case sqrt
    case cbrt
    case root
    case ln
    case log
    case exp
    case abs
    case pow
}

// MARK: - AST

indirect enum MathNode: Equatable, Sendable {
    case number(Double)
    case variable
    case unaryPlus(MathNode)
    case unaryMinus(MathNode)
    case percent(MathNode)
    case binary(BinaryOp, MathNode, MathNode)
    case function(MathFunction, [MathNode])

    var containsVariable: Bool {
        switch self {
        case .number:
            return false
        case .variable:
            return true
        case .unaryPlus(let child), .unaryMinus(let child), .percent(let child):
            return child.containsVariable
        case .binary(_, let lhs, let rhs):
            return lhs.containsVariable || rhs.containsVariable
        case .function(_, let args):
            return args.contains(where: \.containsVariable)
        }
    }
}

enum BinaryOp: Equatable, Sendable {
    case add
    case subtract
    case multiply
    case divide
    case power
}

// MARK: - Math Tokenizer Implementation

private struct MathTokenizer {
    let limits: CalculatorLimits

    private enum ParenKind {
        case group
        case function(requiresCommaAsSeparator: Bool)
    }

    private static let functionNamesByLength: [(String, MathFunction)] = [
        ("sqrt", .sqrt),
        ("cbrt", .cbrt),
        ("root", .root),
        ("asin", .asin),
        ("acos", .acos),
        ("atan", .atan),
        ("sin", .sin),
        ("cos", .cos),
        ("tan", .tan),
        ("log", .log),
        ("exp", .exp),
        ("abs", .abs),
        ("pow", .pow),
        ("ln", .ln),
    ]

    func tokenize(_ input: String) throws -> [MathToken] {
        if input.count > limits.maxInputLength {
            throw MathError.inputTooLong(limit: limits.maxInputLength)
        }

        let chars = Array(input)
        var rawTokens: [MathToken] = []
        var parenStack: [ParenKind] = []
        var index = 0

        func allowDecimalComma() -> Bool {
            if case .function(let requiresCommaAsSeparator) = parenStack.last, requiresCommaAsSeparator {
                return false
            }
            return true
        }

        while index < chars.count {
            let ch = chars[index]

            if ch.isWhitespace {
                index += 1
                continue
            }

            if rawTokens.count >= limits.maxTokens {
                throw MathError.expressionTooComplex(limit: limits.maxTokens)
            }

            if ch == "π" {
                rawTokens.append(.constant(.pi))
                index += 1
                continue
            }

            if ch == "²" || ch == "³" {
                let exponent = ch == "²" ? 2.0 : 3.0
                if rawTokens.count + 2 > limits.maxTokens {
                    throw MathError.expressionTooComplex(limit: limits.maxTokens)
                }
                rawTokens.append(.power)
                rawTokens.append(.number(exponent))
                index += 1
                continue
            }

            let isLeadingDecimalComma = ch == ","
                && allowDecimalComma()
                && index + 1 < chars.count
                && chars[index + 1].isASCII
                && chars[index + 1].isNumber

            if (ch.isASCII && ch.isNumber) || ch == "." || isLeadingDecimalComma {
                let (value, nextIndex) = try scanNumber(
                    chars: chars,
                    start: index,
                    allowDecimalComma: allowDecimalComma()
                )
                rawTokens.append(.number(value))
                index = nextIndex
                continue
            }

            if ch.isLetter {
                let (tokens, nextIndex) = try scanIdentifier(chars: chars, start: index)
                if rawTokens.count + tokens.count > limits.maxTokens {
                    throw MathError.expressionTooComplex(limit: limits.maxTokens)
                }
                rawTokens.append(contentsOf: tokens)
                index = nextIndex
                continue
            }

            switch ch {
            case "+":
                rawTokens.append(.plus)
            case "-", "−":
                rawTokens.append(.minus)
            case "*", "×", "·":
                rawTokens.append(.multiply)
            case "/", "÷":
                rawTokens.append(.divide)
            case "^":
                rawTokens.append(.power)
            case "%":
                rawTokens.append(.percent)
            case "(":
                if case .function(let fn) = rawTokens.last {
                    let isTwoArgOnly = fn == .pow || fn == .root
                    let hasSemicolon = isTwoArgOnly && callContainsTopLevelSemicolon(chars: chars, openParenIndex: index)
                    parenStack.append(.function(requiresCommaAsSeparator: isTwoArgOnly && !hasSemicolon))
                } else {
                    parenStack.append(.group)
                }
                rawTokens.append(.leftParen)
            case ")":
                if !parenStack.isEmpty {
                    parenStack.removeLast()
                }
                rawTokens.append(.rightParen)
            case ",", ";":
                rawTokens.append(.comma)
            case "√":
                rawTokens.append(.sqrtPrefix)
            case "∛":
                rawTokens.append(.cbrtPrefix)
            default:
                throw MathError.invalidCharacter(String(ch))
            }
            index += 1
        }

        if rawTokens.isEmpty {
            throw MathError.emptyExpression
        }

        var expanded: [MathToken] = []
        expanded.reserveCapacity(rawTokens.count)

        for token in rawTokens {
            if let prev = expanded.last,
               MathToken.needsImplicitMultiplication(between: prev, and: token) {
                expanded.append(.multiply)
                if expanded.count > limits.maxTokens {
                    throw MathError.expressionTooComplex(limit: limits.maxTokens)
                }
            }
            expanded.append(token)
            if expanded.count > limits.maxTokens {
                throw MathError.expressionTooComplex(limit: limits.maxTokens)
            }
        }

        return expanded
    }

    private func callContainsTopLevelSemicolon(chars: [Character], openParenIndex: Int) -> Bool {
        var depth = 0
        var i = openParenIndex + 1
        while i < chars.count {
            let ch = chars[i]
            if ch == "(" {
                depth += 1
            } else if ch == ")" {
                if depth == 0 { return false }
                depth -= 1
            } else if ch == ";" && depth == 0 {
                return true
            }
            i += 1
        }
        return false
    }

    private func scanNumber(
        chars: [Character],
        start: Int,
        allowDecimalComma: Bool
    ) throws -> (Double, Int) {
        var i = start
        var hasDigits = false
        var hasDot = false
        var normalized = ""

        while i < chars.count {
            let ch = chars[i]
            if ch.isASCII && ch.isNumber {
                hasDigits = true
                normalized.append(ch)
                i += 1
            } else if ch == "." {
                if hasDot {
                    throw MathError.invalidNumber(String(chars[start...i]))
                }
                hasDot = true
                normalized.append(".")
                i += 1
            } else if ch == "," && allowDecimalComma
                && i + 1 < chars.count
                && chars[i + 1].isASCII
                && chars[i + 1].isNumber {
                if hasDot {
                    throw MathError.invalidNumber(String(chars[start...i]))
                }
                hasDot = true
                normalized.append(".")
                i += 1
            } else {
                break
            }
        }

        if !hasDigits {
            throw MathError.invalidNumber(String(chars[start..<i]))
        }

        // Lowercase 'e' directly followed by sign and digits is scientific notation only when
        // the mantissa contains a decimal point; otherwise it is Euler's number.
        if i < chars.count && (chars[i] == "e" || chars[i] == "E") {
            let isLowerE = chars[i] == "e"
            let expStart = i
            var j = i + 1
            let hasSign = j < chars.count && (chars[j] == "+" || chars[j] == "-")
            if hasSign {
                j += 1
            }
            var expDigits = 0
            while j < chars.count && chars[j].isASCII && chars[j].isNumber {
                expDigits += 1
                j += 1
            }
            let allowScientific = !isLowerE || !hasSign || hasDot
            if expDigits > 0 && allowScientific {
                normalized.append(contentsOf: chars[expStart..<j])
                i = j
            } else {
                i = expStart
            }
        }

        guard let value = Double(normalized) else {
            throw MathError.invalidNumber(String(chars[start..<i]))
        }
        guard value.isFinite else {
            throw MathError.overflow
        }
        return (value, i)
    }

    private func scanIdentifier(chars: [Character], start: Int) throws -> ([MathToken], Int) {
        var i = start
        while i < chars.count && chars[i].isLetter {
            i += 1
        }
        let raw = String(chars[start..<i])
        let lower = raw.lowercased()

        if let single = singleIdentifierToken(lower) {
            return ([single], i)
        }

        let followedByOpenParen = nextNonWhitespaceChar(chars: chars, from: i) == "("
        if let split = splitImplicitIdentifiers(lower, allowTrailingFunction: followedByOpenParen) {
            return (split, i)
        }

        throw MathError.unknownIdentifier(raw)
    }

    private func singleIdentifierToken(_ lower: String) -> MathToken? {
        if lower == "x" { return .variable }
        if lower == "pi" { return .constant(.pi) }
        if lower == "e" { return .constant(.e) }
        if let fn = MathFunction(rawValue: lower) { return .function(fn) }
        return nil
    }

    private func nextNonWhitespaceChar(chars: [Character], from index: Int) -> Character? {
        var j = index
        while j < chars.count && chars[j].isWhitespace {
            j += 1
        }
        return j < chars.count ? chars[j] : nil
    }

    private func splitImplicitIdentifiers(
        _ lower: String,
        allowTrailingFunction: Bool
    ) -> [MathToken]? {
        var remaining = Substring(lower)
        var trailingFunction: MathFunction? = nil

        if allowTrailingFunction {
            for (name, fn) in Self.functionNamesByLength {
                if remaining.hasSuffix(name) && remaining.count > name.count {
                    trailingFunction = fn
                    remaining = remaining.dropLast(name.count)
                    break
                }
            }
        }

        var tokens: [MathToken] = []
        while !remaining.isEmpty {
            if remaining.hasPrefix("pi") {
                tokens.append(.constant(.pi))
                remaining = remaining.dropFirst(2)
            } else if remaining.hasPrefix("x") {
                tokens.append(.variable)
                remaining = remaining.dropFirst(1)
            } else if remaining.hasPrefix("e") {
                tokens.append(.constant(.e))
                remaining = remaining.dropFirst(1)
            } else {
                return nil
            }
        }

        if let fn = trailingFunction {
            tokens.append(.function(fn))
        }

        return tokens.isEmpty ? nil : tokens
    }
}

// MARK: - Recursive Descent Parser

private final class MathParser {
    private let tokens: [MathToken]
    private let limits: CalculatorLimits
    private var position: Int = 0
    private var nodeCount: Int = 0

    init(tokens: [MathToken], limits: CalculatorLimits) {
        self.tokens = tokens
        self.limits = limits
    }

    func parse() throws -> MathNode {
        let root = try parseAdditive(depth: 0)
        if let extra = currentToken {
            if extra == .rightParen {
                throw MathError.mismatchedParentheses
            }
            throw MathError.unexpectedToken(extra.displayLabel)
        }
        return root
    }

    private var currentToken: MathToken? {
        position < tokens.count ? tokens[position] : nil
    }

    private func advance() {
        position += 1
    }

    private func registerNode() throws {
        nodeCount += 1
        if nodeCount > limits.maxASTNodes {
            throw MathError.expressionTooComplex(limit: limits.maxASTNodes)
        }
    }

    private func checkDepth(_ depth: Int) throws {
        if depth > limits.maxDepth {
            throw MathError.maxDepthExceeded(limit: limits.maxDepth)
        }
    }

    private func parseAdditive(depth: Int) throws -> MathNode {
        var lhs = try parseMultiplicative(depth: depth)
        while let token = currentToken {
            switch token {
            case .plus:
                advance()
                let rhs = try parseMultiplicative(depth: depth)
                try registerNode()
                lhs = .binary(.add, lhs, rhs)
            case .minus:
                advance()
                let rhs = try parseMultiplicative(depth: depth)
                try registerNode()
                lhs = .binary(.subtract, lhs, rhs)
            default:
                return lhs
            }
        }
        return lhs
    }

    private func parseMultiplicative(depth: Int) throws -> MathNode {
        var lhs = try parseUnary(depth: depth)
        while let token = currentToken {
            switch token {
            case .multiply:
                advance()
                let rhs = try parseUnary(depth: depth)
                try registerNode()
                lhs = .binary(.multiply, lhs, rhs)
            case .divide:
                advance()
                let rhs = try parseUnary(depth: depth)
                try registerNode()
                lhs = .binary(.divide, lhs, rhs)
            default:
                return lhs
            }
        }
        return lhs
    }

    private func parseUnary(depth: Int) throws -> MathNode {
        try checkDepth(depth)
        guard let token = currentToken else {
            throw MathError.unexpectedToken(Tr("son", "end"))
        }

        switch token {
        case .plus:
            advance()
            let operand = try parseUnary(depth: depth + 1)
            try registerNode()
            return .unaryPlus(operand)
        case .minus:
            advance()
            let operand = try parseUnary(depth: depth + 1)
            try registerNode()
            return .unaryMinus(operand)
        case .sqrtPrefix:
            advance()
            let operand = try parseUnary(depth: depth + 1)
            try registerNode()
            return .function(.sqrt, [operand])
        case .cbrtPrefix:
            advance()
            let operand = try parseUnary(depth: depth + 1)
            try registerNode()
            return .function(.cbrt, [operand])
        default:
            return try parsePower(depth: depth)
        }
    }

    private func parsePower(depth: Int) throws -> MathNode {
        let base = try parsePostfix(depth: depth)
        if currentToken == .power {
            advance()
            try checkDepth(depth + 1)
            let exponent = try parseUnary(depth: depth + 1)
            try registerNode()
            return .binary(.power, base, exponent)
        }
        return base
    }

    private func parsePostfix(depth: Int) throws -> MathNode {
        var node = try parsePrimary(depth: depth)
        while currentToken == .percent {
            advance()
            try registerNode()
            node = .percent(node)
        }
        return node
    }

    private func parsePrimary(depth: Int) throws -> MathNode {
        try checkDepth(depth)
        guard let token = currentToken else {
            throw MathError.unexpectedToken(Tr("son", "end"))
        }

        switch token {
        case .number(let value):
            advance()
            try registerNode()
            return .number(value)

        case .variable:
            advance()
            try registerNode()
            return .variable

        case .constant(let constant):
            advance()
            try registerNode()
            return .number(constant.value)

        case .leftParen:
            advance()
            let innerDepth = depth + 1
            try checkDepth(innerDepth)
            if currentToken == .rightParen {
                throw MathError.unexpectedToken("()")
            }
            let expr = try parseAdditive(depth: innerDepth)
            guard currentToken == .rightParen else {
                throw MathError.mismatchedParentheses
            }
            advance()
            return expr

        case .function(let fn):
            advance()
            guard currentToken == .leftParen else {
                throw MathError.unexpectedToken(currentToken?.displayLabel ?? Tr("son", "end"))
            }
            advance()
            let innerDepth = depth + 1
            try checkDepth(innerDepth)

            var args: [MathNode] = []
            if currentToken != .rightParen {
                while true {
                    let arg = try parseAdditive(depth: innerDepth)
                    args.append(arg)
                    if currentToken == .comma {
                        advance()
                        continue
                    }
                    break
                }
            }

            guard currentToken == .rightParen else {
                throw MathError.mismatchedParentheses
            }
            advance()

            try validateArgumentCount(function: fn, count: args.count)
            try registerNode()
            return .function(fn, args)

        case .rightParen:
            throw MathError.mismatchedParentheses

        default:
            throw MathError.unexpectedToken(token.displayLabel)
        }
    }

    private func validateArgumentCount(function: MathFunction, count: Int) throws {
        switch function {
        case .root, .pow:
            guard count == 2 else {
                throw MathError.invalidArgumentCount(function: function.rawValue, expected: "2", got: count)
            }
        case .log:
            guard count == 1 || count == 2 else {
                throw MathError.invalidArgumentCount(
                    function: function.rawValue,
                    expected: Tr("1 veya 2", "1 or 2"),
                    got: count
                )
            }
        default:
            guard count == 1 else {
                throw MathError.invalidArgumentCount(function: function.rawValue, expected: "1", got: count)
            }
        }
    }
}

// MARK: - Compiled Expression & Safe Calculator Engine

struct CompiledExpression: Equatable, Sendable {
    let root: MathNode

    var containsVariable: Bool {
        root.containsVariable
    }
}

struct CalculatorEngine: Sendable {
    let limits: CalculatorLimits

    // 7-point Gauss / 15-point Kronrod abscissae and weights on [-1, 1] (non-negative half).
    private static let gkAbscissae: [Double] = [
        0.991455371120812639206854697526329,
        0.949107912342758524526189684047851,
        0.864864423359769072789712788640926,
        0.741531185599394439863864773280788,
        0.586087235467691130294144838258730,
        0.405845151377397166906606412076961,
        0.207784955007898467600689403773245,
        0.0
    ]

    private static let gaussWeights: [Double] = [
        0.129484966168869693270611432679082,
        0.279705391489276667901467771423780,
        0.381830050505118944950369775488975,
        0.417959183673469387755102040816327
    ]

    private static let kronrodWeights: [Double] = [
        0.022935322010529224963732008058970,
        0.063092092629978553290700663189204,
        0.104790010322250183839876322541518,
        0.140653259715525918745189590510238,
        0.169004726639267902826583426598550,
        0.190350578064785409913256402421014,
        0.204432940075298892414161999234649,
        0.209482141084727828012999174891714
    ]

    init(limits: CalculatorLimits = .default) {
        self.limits = limits
    }

    func compile(_ expression: String) throws -> CompiledExpression {
        let tokenizer = MathTokenizer(limits: limits)
        let tokens = try tokenizer.tokenize(expression)
        let parser = MathParser(tokens: tokens, limits: limits)
        let ast = try parser.parse()
        return CompiledExpression(root: ast)
    }

    func evaluate(
        _ expression: String,
        x: Double? = nil,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        let compiled = try compile(expression)
        return try evaluate(compiled, x: x, angleMode: angleMode)
    }

    func evaluate(
        _ compiled: CompiledExpression,
        x: Double? = nil,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        if let xValue = x, !xValue.isFinite {
            throw MathError.invalidBounds(Tr("x sonlu olmalı", "x must be finite"))
        }
        var steps = 0
        let value = try evalNode(compiled.root, x: x, angleMode: angleMode, steps: &steps)
        guard value.isFinite else {
            throw MathError.nonFiniteResult
        }
        return value == 0 ? 0 : value
    }

    func parseBound(_ text: String, angleMode: AngleMode = .rad) throws -> Double {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            throw MathError.invalidBounds(Tr("Sınır boş", "Bound is empty"))
        }
        let compiled = try compile(trimmed)
        guard !compiled.containsVariable else {
            throw MathError.invalidBounds(Tr("Sınır 'x' içeremez", "Bound cannot contain 'x'"))
        }
        let value = try evaluate(compiled, x: nil, angleMode: angleMode)
        guard value.isFinite else {
            throw MathError.invalidBounds(Tr("Sınır sonlu olmalı", "Bound must be finite"))
        }
        return value
    }

    func derivative(
        of expression: String,
        at x0: Double,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        guard x0.isFinite else {
            throw MathError.invalidBounds(Tr("x₀ sonlu olmalı", "x₀ must be finite"))
        }
        let compiled = try compile(expression)
        return try derivative(of: compiled, at: x0, angleMode: angleMode)
    }

    private struct DerivativeStencil {
        let left: Double
        let right: Double
        let central2: Double
        let central4: Double
        let fScale: Double
    }

    func derivative(
        of compiled: CompiledExpression,
        at x0: Double,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        guard x0.isFinite else {
            throw MathError.invalidBounds(Tr("x₀ sonlu olmalı", "x₀ must be finite"))
        }
        let center = try evaluate(compiled, x: x0, angleMode: angleMode)
        let hMin = max(1e-11, Double.ulpOfOne * max(1.0, Swift.abs(x0)) * 64.0)

        func stencil(at h: Double) -> DerivativeStencil? {
            let xm2 = x0 - 2.0 * h
            let xm1 = x0 - h
            let xp1 = x0 + h
            let xp2 = x0 + 2.0 * h
            guard xm1 != x0 && xp1 != x0 && xm2 != xm1 && xp2 != xp1 else { return nil }
            guard let a = try? evaluate(compiled, x: xm2, angleMode: angleMode),
                  let b = try? evaluate(compiled, x: xm1, angleMode: angleMode),
                  let c = try? evaluate(compiled, x: xp1, angleMode: angleMode),
                  let d = try? evaluate(compiled, x: xp2, angleMode: angleMode) else {
                return nil
            }
            let left = (3.0 * center - 4.0 * b + a) / (2.0 * h)
            let right = (4.0 * c - d - 3.0 * center) / (2.0 * h)
            let central2 = (c - b) / (2.0 * h)
            let central4 = ((a - d) + 8.0 * (c - b)) / (12.0 * h)
            guard left.isFinite && right.isFinite && central2.isFinite && central4.isFinite else {
                return nil
            }
            let fScale = max(
                Swift.abs(center),
                Swift.abs(a),
                Swift.abs(b),
                Swift.abs(c),
                Swift.abs(d)
            )
            return DerivativeStencil(
                left: left,
                right: right,
                central2: central2,
                central4: central4,
                fScale: fScale
            )
        }

        func evaluatePair(h: Double) -> (value: Double, score: Double, tight: Bool)? {
            let h2 = h * 0.5
            guard h2 >= hMin else { return nil }
            guard let s1 = stencil(at: h), let s2 = stencil(at: h2) else { return nil }

            let stepDiff = Swift.abs(s2.central4 - s1.central4)
            let orderDiff = Swift.abs(s2.central4 - s2.central2)
            let lrDiff1 = Swift.abs(s1.left - s1.right)
            let lrDiff2 = Swift.abs(s2.left - s2.right)
            let roundErr = 8.0 * Double.ulpOfOne * max(s1.fScale, s2.fScale) / h2

            let scale = max(
                Swift.abs(s2.central4),
                Swift.abs(s1.central4),
                Swift.abs(s2.left),
                Swift.abs(s2.right)
            )

            if scale == 0 {
                return (0.0, roundErr, roundErr < 1e-11)
            }

            if roundErr <= 1e-4 * scale
                && stepDiff <= 1e-4 * scale
                && orderDiff <= 1e-3 * scale
                && lrDiff2 <= 1e-3 * scale {
                let relErr = max(stepDiff, orderDiff * 0.1, lrDiff2 * 0.1, roundErr) / scale
                return (s2.central4, relErr, relErr < 1e-8)
            }

            // Smooth stationary points (f'(x0) == 0) can have opposite-sign truncation error on left/right,
            // which shrinks rapidly with h, unlike a cusp whose left-right jump stays constant.
            if roundErr <= 1e-7
                && Swift.abs(s2.central4) <= 1e-8
                && Swift.abs(s1.central4) <= 1e-7
                && Swift.abs(s2.central2) <= 1e-7
                && lrDiff2 <= 1e-8
                && (lrDiff2 == 0 || lrDiff2 <= 0.35 * lrDiff1) {
                let score = max(Swift.abs(s2.central4), lrDiff2, roundErr)
                return (s2.central4, score, score < 1e-11)
            }

            return nil
        }

        var bestValue: Double? = nil
        var bestScore = Double.infinity

        func consider(_ h: Double) -> Double? {
            guard let candidate = evaluatePair(h: h) else { return nil }
            if candidate.score < bestScore {
                bestScore = candidate.score
                bestValue = candidate.value
            }
            return candidate.tight ? candidate.value : nil
        }

        var h = max(1e-3, hMin * 4.0)
        for _ in 0..<16 {
            if let exact = consider(h) {
                return exact == 0 ? 0 : exact
            }
            h *= 0.25
            if h < hMin * 2.0 { break }
        }

        var hUp = max(4e-3, hMin * 16.0)
        for _ in 0..<12 {
            if let exact = consider(hUp) {
                return exact == 0 ? 0 : exact
            }
            hUp *= 4.0
        }

        if let value = bestValue {
            return value == 0 ? 0 : value
        }

        throw MathError.mathDomainError(Tr("Türev bu noktada tanımsız", "Derivative is undefined at this point"))
    }

    func integral(
        of expression: String,
        from a: Double,
        to b: Double,
        angleMode: AngleMode = .rad,
        intervals: Int = 200
    ) throws -> Double {
        let compiled = try compile(expression)
        return try integral(of: compiled, from: a, to: b, angleMode: angleMode, intervals: intervals)
    }

    private struct IntegralPanel {
        let left: Double
        let right: Double
        let value: Double
        let error: Double
        let absValue: Double
        let depth: Int
    }

    func integral(
        of compiled: CompiledExpression,
        from a: Double,
        to b: Double,
        angleMode: AngleMode = .rad,
        intervals: Int = 200
    ) throws -> Double {
        guard a.isFinite && b.isFinite else {
            throw MathError.invalidBounds(Tr("Sınırlar sonlu olmalı", "Bounds must be finite"))
        }
        guard intervals >= 2 else {
            throw MathError.invalidBounds(Tr("Aralık sayısı en az 2 olmalı", "Interval count must be at least 2"))
        }
        if intervals > limits.maxIntegralIntervals {
            throw MathError.evaluationCostExceeded(limit: limits.maxIntegralIntervals)
        }

        if a == b {
            _ = try evaluate(compiled, x: a, angleMode: angleMode)
            return 0.0
        }

        let sign: Double = a < b ? 1.0 : -1.0
        let low = min(a, b)
        let high = max(a, b)
        let span = high - low
        guard span.isFinite else {
            throw MathError.overflow
        }

        let maxDepth = 16
        let maxEvaluations = max(intervals * 80, 16_000)
        let relTol = 1e-8
        let absTol = 1e-11
        var evaluations = 0

        func evalPanel(left: Double, right: Double, depth: Int) throws -> IntegralPanel {
            let center = 0.5 * (left + right)
            let half = 0.5 * (right - left)

            let fCenter = try evaluate(compiled, x: center, angleMode: angleMode)
            evaluations += 1

            var gaussSum = Self.gaussWeights[3] * fCenter
            var kronrodSum = Self.kronrodWeights[7] * fCenter
            var absSum = Self.kronrodWeights[7] * Swift.abs(fCenter)

            for idx in 0..<7 {
                let offset = half * Self.gkAbscissae[idx]
                let fLeft = try evaluate(compiled, x: center - offset, angleMode: angleMode)
                let fRight = try evaluate(compiled, x: center + offset, angleMode: angleMode)
                evaluations += 2

                let pairSum = fLeft + fRight
                kronrodSum += Self.kronrodWeights[idx] * pairSum
                absSum += Self.kronrodWeights[idx] * (Swift.abs(fLeft) + Swift.abs(fRight))
                if idx % 2 == 1 {
                    gaussSum += Self.gaussWeights[idx / 2] * pairSum
                }
            }

            let k15 = kronrodSum * half
            let g7 = gaussSum * half
            let absInt = absSum * half
            let err = Swift.abs(k15 - g7)
            guard k15.isFinite && g7.isFinite && err.isFinite && absInt.isFinite else {
                throw MathError.mathDomainError(
                    Tr("İntegral yakınsamıyor veya tekillik içeriyor", "Integral does not converge or has a singularity")
                )
            }
            return IntegralPanel(
                left: left,
                right: right,
                value: k15,
                error: err,
                absValue: absInt,
                depth: depth
            )
        }

        // Start with an odd prime count of panels so the exact midpoint is sampled on symmetric
        // domains while avoiding aliasing on periodic integrands and catching narrow peaks.
        let initialPanels = 17
        var panels: [IntegralPanel] = []
        panels.reserveCapacity(64)

        var totalValue = 0.0
        var totalError = 0.0
        var totalAbs = 0.0

        for i in 0..<initialPanels {
            let pLeft = low + span * (Double(i) / Double(initialPanels))
            let pRight = i == initialPanels - 1 ? high : low + span * (Double(i + 1) / Double(initialPanels))
            let panel = try evalPanel(left: pLeft, right: pRight, depth: 0)
            panels.append(panel)
            totalValue += panel.value
            totalError += panel.error
            totalAbs += panel.absValue
        }

        while true {
            let target = max(absTol, relTol * max(Swift.abs(totalValue), totalAbs))
            if totalError <= target {
                let result = sign * totalValue
                guard result.isFinite else {
                    throw MathError.overflow
                }
                return result == 0 ? 0 : result
            }

            var worstIndex: Int? = nil
            var worstError = -1.0
            for idx in panels.indices {
                let p = panels[idx]
                if p.depth < maxDepth && p.error > worstError {
                    let mid = 0.5 * (p.left + p.right)
                    if mid > p.left && mid < p.right {
                        worstError = p.error
                        worstIndex = idx
                    }
                }
            }

            guard let splitIndex = worstIndex, evaluations + 30 <= maxEvaluations else {
                throw MathError.mathDomainError(
                    Tr("İntegral yakınsamıyor veya tekillik içeriyor", "Integral does not converge or has a singularity")
                )
            }

            let parent = panels[splitIndex]
            let mid = 0.5 * (parent.left + parent.right)
            let leftChild = try evalPanel(left: parent.left, right: mid, depth: parent.depth + 1)
            let rightChild = try evalPanel(left: mid, right: parent.right, depth: parent.depth + 1)

            totalValue += (leftChild.value + rightChild.value) - parent.value
            totalError += (leftChild.error + rightChild.error) - parent.error
            totalAbs += (leftChild.absValue + rightChild.absValue) - parent.absValue

            panels[splitIndex] = leftChild
            panels.append(rightChild)
        }
    }

    func sampleGraph(
        expression: String,
        xMin: Double,
        xMax: Double,
        sampleCount: Int = 160,
        angleMode: AngleMode = .rad
    ) throws -> GraphData {
        guard xMin.isFinite && xMax.isFinite && xMin < xMax else {
            throw MathError.invalidBounds(Tr("x min < x maks olmalı", "x min must be less than x max"))
        }
        guard (xMax - xMin).isFinite else {
            throw MathError.invalidBounds(Tr("x aralığı çok büyük", "x range is too large"))
        }
        guard sampleCount >= 2 else {
            throw MathError.invalidBounds(Tr("Örnek sayısı en az 2 olmalı", "Sample count must be at least 2"))
        }
        if sampleCount > limits.maxGraphSamples {
            throw MathError.evaluationCostExceeded(limit: limits.maxGraphSamples)
        }

        let compiled = try compile(expression)
        let step = (xMax - xMin) / Double(sampleCount - 1)
        var samples: [GraphSample] = []
        samples.reserveCapacity(sampleCount)

        var finiteYs: [Double] = []
        finiteYs.reserveCapacity(sampleCount)

        for i in 0..<sampleCount {
            let x = xMin + Double(i) * step
            do {
                let y = try evaluate(compiled, x: x, angleMode: angleMode)
                if y.isFinite {
                    samples.append(GraphSample(x: x, y: y))
                    finiteYs.append(y)
                } else {
                    samples.append(GraphSample(x: x, y: nil))
                }
            } catch MathError.evaluationCostExceeded(let limit) {
                throw MathError.evaluationCostExceeded(limit: limit)
            } catch {
                samples.append(GraphSample(x: x, y: nil))
            }
        }

        let (yMin, yMax) = computeVerticalBounds(from: finiteYs)
        return GraphData(samples: samples, xMin: xMin, xMax: xMax, yMin: yMin, yMax: yMax)
    }

    private func computeVerticalBounds(from values: [Double]) -> (Double, Double) {
        guard !values.isEmpty else {
            return (-5.0, 5.0)
        }

        let sorted = values.sorted()
        let count = sorted.count
        let rawMin = sorted.first ?? -5.0
        let rawMax = sorted.last ?? 5.0
        let rawSpan = rawMax - rawMin

        let lowBound: Double
        let highBound: Double
        if count >= 12 {
            let q1 = sorted[count / 4]
            let q3 = sorted[(count * 3) / 4]
            let iqr = max(q3 - q1, 1e-6)
            if !rawSpan.isFinite || (rawSpan > 50.0 * iqr && rawSpan > 100.0) {
                let fenceLow = q1 - 4.0 * iqr
                let fenceHigh = q3 + 4.0 * iqr
                let filtered = sorted.filter { $0 >= fenceLow && $0 <= fenceHigh }
                if let fMin = filtered.first, let fMax = filtered.last {
                    lowBound = fMin
                    highBound = fMax
                } else {
                    lowBound = rawMin
                    highBound = rawMax
                }
            } else {
                lowBound = rawMin
                highBound = rawMax
            }
        } else {
            lowBound = rawMin
            highBound = rawMax
        }

        let span = highBound - lowBound
        guard span.isFinite else {
            return (-5.0, 5.0)
        }
        if span < 1e-9 {
            let center = lowBound
            let pad = max(1.0, Swift.abs(center) * 0.25)
            return (center - pad, center + pad)
        }

        let padding = span * 0.12
        return (lowBound - padding, highBound + padding)
    }

    // MARK: - AST Evaluation

    private func evalNode(
        _ node: MathNode,
        x: Double?,
        angleMode: AngleMode,
        steps: inout Int
    ) throws -> Double {
        steps += 1
        if steps > limits.maxEvaluationSteps {
            throw MathError.evaluationCostExceeded(limit: limits.maxEvaluationSteps)
        }

        switch node {
        case .number(let value):
            return value

        case .variable:
            guard let xValue = x else {
                throw MathError.missingVariableValue
            }
            return xValue

        case .unaryPlus(let child):
            return try evalNode(child, x: x, angleMode: angleMode, steps: &steps)

        case .unaryMinus(let child):
            let val = try evalNode(child, x: x, angleMode: angleMode, steps: &steps)
            return -val

        case .percent(let child):
            let val = try evalNode(child, x: x, angleMode: angleMode, steps: &steps)
            return val * 0.01

        case .binary(let op, let lhsNode, let rhsNode):
            let lhs = try evalNode(lhsNode, x: x, angleMode: angleMode, steps: &steps)
            let rhs = try evalNode(rhsNode, x: x, angleMode: angleMode, steps: &steps)
            return try evaluateBinary(op, lhs: lhs, rhs: rhs)

        case .function(let fn, let argNodes):
            var evaluatedArgs: [Double] = []
            evaluatedArgs.reserveCapacity(argNodes.count)
            for argNode in argNodes {
                let value = try evalNode(argNode, x: x, angleMode: angleMode, steps: &steps)
                evaluatedArgs.append(value)
            }
            return try evaluateFunction(fn, args: evaluatedArgs, angleMode: angleMode)
        }
    }

    private func evaluateBinary(_ op: BinaryOp, lhs: Double, rhs: Double) throws -> Double {
        let result: Double
        switch op {
        case .add:
            result = lhs + rhs
        case .subtract:
            result = lhs - rhs
        case .multiply:
            result = lhs * rhs
        case .divide:
            if rhs == 0 {
                throw MathError.divisionByZero
            }
            result = lhs / rhs
        case .power:
            return try evaluatePower(base: lhs, exponent: rhs)
        }

        guard result.isFinite else {
            throw MathError.overflow
        }
        return result
    }

    private func evaluatePower(base: Double, exponent: Double) throws -> Double {
        if base == 0 && exponent < 0 {
            throw MathError.divisionByZero
        }
        if base < 0 && exponent.rounded() != exponent {
            throw MathError.mathDomainError(
                Tr("Negatif tabanda kesirli üs tanımsız", "Fractional power of a negative base is undefined")
            )
        }
        let result = Foundation.pow(base, exponent)
        if result.isNaN {
            throw MathError.mathDomainError(Tr("Üs işlemi tanımsız", "Exponentiation is undefined"))
        }
        if !result.isFinite {
            throw MathError.overflow
        }
        return result
    }

    private func evaluateFunction(
        _ fn: MathFunction,
        args: [Double],
        angleMode: AngleMode
    ) throws -> Double {
        switch fn {
        case .sin:
            return evaluateSin(args[0], angleMode: angleMode)

        case .cos:
            return evaluateCos(args[0], angleMode: angleMode)

        case .tan:
            return try evaluateTan(args[0], angleMode: angleMode)

        case .asin:
            let v = args[0]
            guard v >= -1.0 && v <= 1.0 else {
                throw MathError.mathDomainError(Tr("asin [-1, 1] aralığında olmalı", "asin requires input in [-1, 1]"))
            }
            let rad = Foundation.asin(v)
            return angleMode == .deg ? rad * 180.0 / Double.pi : rad

        case .acos:
            let v = args[0]
            guard v >= -1.0 && v <= 1.0 else {
                throw MathError.mathDomainError(Tr("acos [-1, 1] aralığında olmalı", "acos requires input in [-1, 1]"))
            }
            let rad = Foundation.acos(v)
            return angleMode == .deg ? rad * 180.0 / Double.pi : rad

        case .atan:
            let rad = Foundation.atan(args[0])
            return angleMode == .deg ? rad * 180.0 / Double.pi : rad

        case .sqrt:
            let v = args[0]
            guard v >= 0 else {
                throw MathError.mathDomainError(
                    Tr("Karekök negatif olamaz", "Square root of a negative number is undefined")
                )
            }
            return Foundation.sqrt(v)

        case .cbrt:
            return Foundation.cbrt(args[0])

        case .root:
            let degree = args[0]
            let radicand = args[1]
            guard degree != 0 else {
                throw MathError.mathDomainError(Tr("Kök derecesi sıfır olamaz", "Root degree cannot be zero"))
            }
            if radicand >= 0 {
                if radicand == 0 && degree < 0 {
                    throw MathError.divisionByZero
                }
                let result = Foundation.pow(radicand, 1.0 / degree)
                guard result.isFinite else { throw MathError.overflow }
                return result
            } else {
                if degree.rounded() == degree && Swift.abs(degree) < 1e15 {
                    let intDegree = Int64(degree.rounded())
                    if intDegree % 2 != 0 {
                        let result = -Foundation.pow(-radicand, 1.0 / degree)
                        guard result.isFinite else { throw MathError.overflow }
                        return result
                    }
                }
                throw MathError.mathDomainError(
                    Tr("Negatif sayının çift kökü tanımsız", "Even root of a negative number is undefined")
                )
            }

        case .ln:
            let v = args[0]
            guard v > 0 else {
                throw MathError.mathDomainError(Tr("ln pozitif sayı gerektirir", "ln requires a positive number"))
            }
            return Foundation.log(v)

        case .log:
            if args.count == 1 {
                let v = args[0]
                guard v > 0 else {
                    throw MathError.mathDomainError(Tr("log pozitif sayı gerektirir", "log requires a positive number"))
                }
                return Foundation.log10(v)
            } else {
                let base = args[0]
                let v = args[1]
                guard base > 0 && base != 1 && v > 0 else {
                    throw MathError.mathDomainError(
                        Tr("Geçersiz logaritma tabanı veya değeri", "Invalid logarithm base or value")
                    )
                }
                let result = Foundation.log(v) / Foundation.log(base)
                guard result.isFinite else { throw MathError.overflow }
                return result
            }

        case .exp:
            let result = Foundation.exp(args[0])
            guard result.isFinite else {
                throw MathError.overflow
            }
            return result

        case .abs:
            return Swift.abs(args[0])

        case .pow:
            return try evaluatePower(base: args[0], exponent: args[1])
        }
    }

    private func normalizedDegrees(_ deg: Double) -> Double {
        let mod = deg.truncatingRemainder(dividingBy: 360.0)
        return mod < 0 ? mod + 360.0 : mod
    }

    private func evaluateSin(_ value: Double, angleMode: AngleMode) -> Double {
        if angleMode == .deg {
            let norm = normalizedDegrees(value)
            if norm == 0 || norm == 180 { return 0 }
            if norm == 90 { return 1 }
            if norm == 270 { return -1 }
            return Foundation.sin(norm * Double.pi / 180.0)
        }
        return Foundation.sin(value)
    }

    private func evaluateCos(_ value: Double, angleMode: AngleMode) -> Double {
        if angleMode == .deg {
            let norm = normalizedDegrees(value)
            if norm == 90 || norm == 270 { return 0 }
            if norm == 0 { return 1 }
            if norm == 180 { return -1 }
            return Foundation.cos(norm * Double.pi / 180.0)
        }
        return Foundation.cos(value)
    }

    private func evaluateTan(_ value: Double, angleMode: AngleMode) throws -> Double {
        if angleMode == .deg {
            let norm = normalizedDegrees(value)
            if norm == 90 || norm == 270 {
                throw MathError.mathDomainError(
                    Tr(
                        "tan(\(CalculatorFormatter.format(value))°) tanımsız",
                        "tan(\(CalculatorFormatter.format(value))°) is undefined"
                    )
                )
            }
            if norm == 0 || norm == 180 { return 0 }
            if norm == 45 || norm == 225 { return 1 }
            if norm == 135 || norm == 315 { return -1 }
            let rad = norm * Double.pi / 180.0
            let cosVal = Foundation.cos(rad)
            guard Swift.abs(cosVal) > 1e-12 else {
                throw MathError.mathDomainError(Tr("tan tanımsız", "tan is undefined"))
            }
            return Foundation.tan(rad)
        } else {
            let cosVal = Foundation.cos(value)
            guard Swift.abs(cosVal) > 1e-12 else {
                throw MathError.mathDomainError(Tr("tan tanımsız", "tan is undefined"))
            }
            let result = Foundation.tan(value)
            guard result.isFinite else {
                throw MathError.mathDomainError(Tr("tan tanımsız", "tan is undefined"))
            }
            return result
        }
    }
}

// MARK: - Result Formatting

enum CalculatorFormatter {
    private static let posixLocale = Locale(identifier: "en_US_POSIX")

    static func format(_ value: Double) -> String {
        guard value.isFinite else {
            return Tr("Tanımsız", "Undefined")
        }
        let clean = value == 0 ? 0.0 : value
        let magnitude = Swift.abs(clean)

        if magnitude > 0 && (magnitude >= 1e10 || magnitude < 1e-6) {
            let raw = String(format: "%.6e", locale: posixLocale, clean)
            return compactScientific(raw)
        }

        let formatter = NumberFormatter()
        formatter.locale = posixLocale
        formatter.numberStyle = .decimal
        formatter.usesGroupingSeparator = false
        formatter.minimumFractionDigits = 0
        formatter.maximumFractionDigits = 10

        let formatted = formatter.string(from: NSNumber(value: clean)) ?? String(clean)
        return formatted == "-0" ? "0" : formatted
    }

    static func formatAxisTick(_ value: Double) -> String {
        guard value.isFinite else { return "" }
        let clean = Swift.abs(value) < 1e-12 ? 0.0 : value
        let mag = Swift.abs(clean)
        if mag > 0 && (mag >= 1e4 || mag < 1e-2) {
            return compactScientific(String(format: "%.1e", locale: posixLocale, clean))
        }
        let formatter = NumberFormatter()
        formatter.locale = posixLocale
        formatter.numberStyle = .decimal
        formatter.usesGroupingSeparator = false
        formatter.minimumFractionDigits = 0
        formatter.maximumFractionDigits = 2
        let text = formatter.string(from: NSNumber(value: clean)) ?? String(clean)
        return text == "-0" ? "0" : text
    }

    private static func compactScientific(_ raw: String) -> String {
        let parts = raw.lowercased().split(separator: "e", maxSplits: 1)
        guard parts.count == 2 else { return raw }
        var mantissa = String(parts[0])
        if mantissa.contains(".") {
            while mantissa.last == "0" {
                mantissa.removeLast()
            }
            if mantissa.last == "." {
                mantissa.removeLast()
            }
        }
        let expInt = Int(parts[1]) ?? 0
        // Uppercase, because a lowercase e before a sign reads as Euler's number when pasted back.
        return "\(mantissa)E\(expInt)"
    }
}
