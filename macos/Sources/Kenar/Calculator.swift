import Foundation
import SwiftUI

// MARK: - Angle Mode & Engine Configuration

public enum AngleMode: String, CaseIterable, Equatable, Sendable {
    case rad
    case deg

    public var shortTitle: String {
        switch self {
        case .rad: return "RAD"
        case .deg: return "DER"
        }
    }
}

public struct CalculatorLimits: Equatable, Sendable {
    public let maxInputLength: Int
    public let maxTokens: Int
    public let maxDepth: Int
    public let maxASTNodes: Int
    public let maxEvaluationSteps: Int
    public let maxIntegralIntervals: Int
    public let maxGraphSamples: Int

    public init(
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

    public static let `default` = CalculatorLimits()
}

// MARK: - Math Errors

public enum MathError: Error, Equatable, LocalizedError, Sendable {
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

    public var errorDescription: String? {
        switch self {
        case .emptyExpression:
            return "İfade boş"
        case .inputTooLong(let limit):
            return "İfade çok uzun (maks. \(limit))"
        case .invalidCharacter(let ch):
            return "Geçersiz karakter: \(ch)"
        case .invalidNumber(let text):
            return "Geçersiz sayı: \(text)"
        case .unexpectedToken(let token):
            return "Beklenmeyen ifade: \(token)"
        case .mismatchedParentheses:
            return "Parantezler eşleşmiyor"
        case .unknownIdentifier(let name):
            return "Bilinmeyen sembol: \(name)"
        case .invalidArgumentCount(let fn, let expected, let got):
            return "\(fn) için \(expected) argüman gerekir (\(got))"
        case .maxDepthExceeded(let limit):
            return "Derinlik sınırı aşıldı (maks. \(limit))"
        case .expressionTooComplex(let limit):
            return "İfade çok karmaşık (maks. \(limit))"
        case .evaluationCostExceeded(let limit):
            return "Hesaplama sınırı aşıldı (maks. \(limit))"
        case .missingVariableValue:
            return "'x' değeri gerekli"
        case .divisionByZero:
            return "Sıfıra bölme hatası"
        case .mathDomainError(let detail):
            return detail.isEmpty ? "Tanım kümesi hatası" : detail
        case .overflow:
            return "Sayısal taşma"
        case .invalidBounds(let detail):
            return detail.isEmpty ? "Geçersiz sınır" : detail
        case .nonFiniteResult:
            return "Sonuç tanımsız"
        }
    }
}

// MARK: - Graph Data

public struct GraphSample: Equatable, Sendable {
    public let x: Double
    public let y: Double?

    public init(x: Double, y: Double?) {
        self.x = x
        self.y = y
    }
}

public struct GraphData: Equatable, Sendable {
    public let samples: [GraphSample]
    public let xMin: Double
    public let xMax: Double
    public let yMin: Double
    public let yMax: Double

    public init(samples: [GraphSample], xMin: Double, xMax: Double, yMin: Double, yMax: Double) {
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

    var canStartImplicitMultiplication: Bool {
        switch self {
        case .variable, .constant, .function, .leftParen, .sqrtPrefix, .cbrtPrefix:
            return true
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

    func tokenize(_ input: String) throws -> [MathToken] {
        if input.count > limits.maxInputLength {
            throw MathError.inputTooLong(limit: limits.maxInputLength)
        }

        let chars = Array(input)
        var rawTokens: [MathToken] = []
        var index = 0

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

            if (ch.isASCII && ch.isNumber) || ch == "." {
                let (value, nextIndex) = try scanNumber(chars: chars, start: index)
                rawTokens.append(.number(value))
                index = nextIndex
                continue
            }

            if ch.isLetter {
                let (token, nextIndex) = try scanIdentifier(chars: chars, start: index)
                rawTokens.append(token)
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
                rawTokens.append(.leftParen)
            case ")":
                rawTokens.append(.rightParen)
            case ",":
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

        // Insert implicit multiplication tokens where mathematically standard.
        var expanded: [MathToken] = []
        expanded.reserveCapacity(rawTokens.count)

        for token in rawTokens {
            if let prev = expanded.last,
               prev.canEndImplicitMultiplication,
               token.canStartImplicitMultiplication {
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

    private func scanNumber(chars: [Character], start: Int) throws -> (Double, Int) {
        var i = start
        var hasDigits = false
        var hasDot = false

        while i < chars.count {
            let ch = chars[i]
            if ch.isASCII && ch.isNumber {
                hasDigits = true
                i += 1
            } else if ch == "." {
                if hasDot {
                    throw MathError.invalidNumber(String(chars[start...i]))
                }
                hasDot = true
                i += 1
            } else {
                break
            }
        }

        if !hasDigits {
            throw MathError.invalidNumber(String(chars[start..<i]))
        }

        // Optional scientific notation exponent only when clearly followed by digits (or sign + digits).
        if i < chars.count && (chars[i] == "e" || chars[i] == "E") {
            let expStart = i
            var j = i + 1
            if j < chars.count && (chars[j] == "+" || chars[j] == "-") {
                j += 1
            }
            var expDigits = 0
            while j < chars.count && chars[j].isASCII && chars[j].isNumber {
                expDigits += 1
                j += 1
            }
            if expDigits > 0 {
                i = j
            } else {
                i = expStart
            }
        }

        let slice = String(chars[start..<i])
        guard let value = Double(slice) else {
            throw MathError.invalidNumber(slice)
        }
        guard value.isFinite else {
            throw MathError.overflow
        }
        return (value, i)
    }

    private func scanIdentifier(chars: [Character], start: Int) throws -> (MathToken, Int) {
        var i = start
        while i < chars.count && chars[i].isLetter {
            i += 1
        }
        let raw = String(chars[start..<i])
        let lower = raw.lowercased()

        if lower == "x" {
            return (.variable, i)
        }
        if lower == "pi" {
            return (.constant(.pi), i)
        }
        if lower == "e" {
            return (.constant(.e), i)
        }
        if let fn = MathFunction(rawValue: lower) {
            return (.function(fn), i)
        }
        throw MathError.unknownIdentifier(raw)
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
            throw MathError.unexpectedToken("son")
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
            throw MathError.unexpectedToken("son")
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
                throw MathError.unexpectedToken(currentToken?.displayLabel ?? "son")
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
                throw MathError.invalidArgumentCount(function: function.rawValue, expected: "1 veya 2", got: count)
            }
        default:
            guard count == 1 else {
                throw MathError.invalidArgumentCount(function: function.rawValue, expected: "1", got: count)
            }
        }
    }
}

// MARK: - Compiled Expression & Safe Calculator Engine

public struct CompiledExpression: Equatable, Sendable {
    let root: MathNode

    public var containsVariable: Bool {
        root.containsVariable
    }
}

public struct CalculatorEngine: Sendable {
    public let limits: CalculatorLimits

    public init(limits: CalculatorLimits = .default) {
        self.limits = limits
    }

    public func compile(_ expression: String) throws -> CompiledExpression {
        let tokenizer = MathTokenizer(limits: limits)
        let tokens = try tokenizer.tokenize(expression)
        let parser = MathParser(tokens: tokens, limits: limits)
        let ast = try parser.parse()
        return CompiledExpression(root: ast)
    }

    public func evaluate(
        _ expression: String,
        x: Double? = nil,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        let compiled = try compile(expression)
        return try evaluate(compiled, x: x, angleMode: angleMode)
    }

    public func evaluate(
        _ compiled: CompiledExpression,
        x: Double? = nil,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        if let xValue = x, !xValue.isFinite {
            throw MathError.invalidBounds("x sonlu olmalı")
        }
        var steps = 0
        let value = try evalNode(compiled.root, x: x, angleMode: angleMode, steps: &steps)
        guard value.isFinite else {
            throw MathError.nonFiniteResult
        }
        return value == 0 ? 0 : value
    }

    public func parseBound(_ text: String, angleMode: AngleMode = .rad) throws -> Double {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            throw MathError.invalidBounds("Sınır boş")
        }
        // Allow Turkish decimal comma for standalone numbers when no function call is present.
        let normalized: String
        if !trimmed.contains("(") && trimmed.contains(",") {
            normalized = trimmed.replacingOccurrences(of: ",", with: ".")
        } else {
            normalized = trimmed
        }
        let compiled = try compile(normalized)
        guard !compiled.containsVariable else {
            throw MathError.invalidBounds("Sınır 'x' içeremez")
        }
        let value = try evaluate(compiled, x: nil, angleMode: angleMode)
        guard value.isFinite else {
            throw MathError.invalidBounds("Sınır sonlu olmalı")
        }
        return value
    }

    public func derivative(
        of expression: String,
        at x0: Double,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        guard x0.isFinite else {
            throw MathError.invalidBounds("x₀ sonlu olmalı")
        }
        let compiled = try compile(expression)
        return try derivative(of: compiled, at: x0, angleMode: angleMode)
    }

    public func derivative(
        of compiled: CompiledExpression,
        at x0: Double,
        angleMode: AngleMode = .rad
    ) throws -> Double {
        guard x0.isFinite else {
            throw MathError.invalidBounds("x₀ sonlu olmalı")
        }
        // Ensure function itself is defined at x0 to catch vertical asymptotes / domain singularities.
        _ = try evaluate(compiled, x: x0, angleMode: angleMode)

        let h = max(1e-4, Swift.abs(x0) * 1e-4)

        // 5-point central difference stencil (O(h^4) accuracy) when surrounding points are in domain.
        if let fPlus2 = try? evaluate(compiled, x: x0 + 2 * h, angleMode: angleMode),
           let fPlus1 = try? evaluate(compiled, x: x0 + h, angleMode: angleMode),
           let fMinus1 = try? evaluate(compiled, x: x0 - h, angleMode: angleMode),
           let fMinus2 = try? evaluate(compiled, x: x0 - 2 * h, angleMode: angleMode) {
            let result = (-fPlus2 + 8.0 * fPlus1 - 8.0 * fMinus1 + fMinus2) / (12.0 * h)
            guard result.isFinite else {
                throw MathError.nonFiniteResult
            }
            return result == 0 ? 0 : result
        }

        // Fallback to 2-point central difference.
        if let fPlus1 = try? evaluate(compiled, x: x0 + h, angleMode: angleMode),
           let fMinus1 = try? evaluate(compiled, x: x0 - h, angleMode: angleMode) {
            let result = (fPlus1 - fMinus1) / (2.0 * h)
            guard result.isFinite else {
                throw MathError.nonFiniteResult
            }
            return result == 0 ? 0 : result
        }

        // Fallback to one-sided difference at domain boundaries (e.g. sqrt(x) near 0).
        let f0 = try evaluate(compiled, x: x0, angleMode: angleMode)
        if let fPlus1 = try? evaluate(compiled, x: x0 + h, angleMode: angleMode) {
            let result = (fPlus1 - f0) / h
            guard result.isFinite else {
                throw MathError.nonFiniteResult
            }
            return result == 0 ? 0 : result
        }
        if let fMinus1 = try? evaluate(compiled, x: x0 - h, angleMode: angleMode) {
            let result = (f0 - fMinus1) / h
            guard result.isFinite else {
                throw MathError.nonFiniteResult
            }
            return result == 0 ? 0 : result
        }

        throw MathError.mathDomainError("Türev bu noktada tanımsız")
    }

    public func integral(
        of expression: String,
        from a: Double,
        to b: Double,
        angleMode: AngleMode = .rad,
        intervals: Int = 200
    ) throws -> Double {
        let compiled = try compile(expression)
        return try integral(of: compiled, from: a, to: b, angleMode: angleMode, intervals: intervals)
    }

    public func integral(
        of compiled: CompiledExpression,
        from a: Double,
        to b: Double,
        angleMode: AngleMode = .rad,
        intervals: Int = 200
    ) throws -> Double {
        guard a.isFinite && b.isFinite else {
            throw MathError.invalidBounds("Sınırlar sonlu olmalı")
        }
        guard intervals >= 2 else {
            throw MathError.invalidBounds("Aralık sayısı en az 2 olmalı")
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

        // Composite Simpson's rule requires an even number of subintervals.
        let n = intervals % 2 == 0 ? intervals : min(intervals + 1, limits.maxIntegralIntervals)
        let evenN = n % 2 == 0 ? n : n - 1
        let h = span / Double(evenN)

        var sum = try evaluate(compiled, x: low, angleMode: angleMode)
        sum += try evaluate(compiled, x: high, angleMode: angleMode)

        for i in 1..<evenN {
            let x = low + Double(i) * h
            let fx = try evaluate(compiled, x: x, angleMode: angleMode)
            sum += (i % 2 == 0 ? 2.0 : 4.0) * fx
        }

        let result = sign * sum * (h / 3.0)
        guard result.isFinite else {
            throw MathError.overflow
        }
        return result == 0 ? 0 : result
    }

    public func sampleGraph(
        expression: String,
        xMin: Double,
        xMax: Double,
        sampleCount: Int = 160,
        angleMode: AngleMode = .rad
    ) throws -> GraphData {
        guard xMin.isFinite && xMax.isFinite && xMin < xMax else {
            throw MathError.invalidBounds("x min < x maks olmalı")
        }
        guard (xMax - xMin).isFinite else {
            throw MathError.invalidBounds("x aralığı çok büyük")
        }
        guard sampleCount >= 2 else {
            throw MathError.invalidBounds("Örnek sayısı en az 2 olmalı")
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
                if y.isFinite && Swift.abs(y) < 1e9 {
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

        // Clamp extreme asymptote spikes using interquartile window when enough samples exist.
        let lowBound: Double
        let highBound: Double
        if count >= 12 {
            let q1 = sorted[count / 4]
            let q3 = sorted[(count * 3) / 4]
            let iqr = max(q3 - q1, 1e-6)
            let fenceLow = q1 - 4.0 * iqr
            let fenceHigh = q3 + 4.0 * iqr
            let filtered = sorted.filter { $0 >= fenceLow && $0 <= fenceHigh }
            if let fMin = filtered.first, let fMax = filtered.last {
                lowBound = fMin
                highBound = fMax
            } else {
                lowBound = sorted.first ?? -5.0
                highBound = sorted.last ?? 5.0
            }
        } else {
            lowBound = sorted.first ?? -5.0
            highBound = sorted.last ?? 5.0
        }

        let span = highBound - lowBound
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
            throw MathError.mathDomainError("Negatif tabanda kesirli üs tanımsız")
        }
        let result = Foundation.pow(base, exponent)
        if result.isNaN {
            throw MathError.mathDomainError("Üs işlemi tanımsız")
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
                throw MathError.mathDomainError("asin [-1, 1] aralığında olmalı")
            }
            let rad = Foundation.asin(v)
            return angleMode == .deg ? rad * 180.0 / Double.pi : rad

        case .acos:
            let v = args[0]
            guard v >= -1.0 && v <= 1.0 else {
                throw MathError.mathDomainError("acos [-1, 1] aralığında olmalı")
            }
            let rad = Foundation.acos(v)
            return angleMode == .deg ? rad * 180.0 / Double.pi : rad

        case .atan:
            let rad = Foundation.atan(args[0])
            return angleMode == .deg ? rad * 180.0 / Double.pi : rad

        case .sqrt:
            let v = args[0]
            guard v >= 0 else {
                throw MathError.mathDomainError("Karekök negatif olamaz")
            }
            return Foundation.sqrt(v)

        case .cbrt:
            return Foundation.cbrt(args[0])

        case .root:
            let degree = args[0]
            let radicand = args[1]
            guard degree != 0 else {
                throw MathError.mathDomainError("Kök derecesi sıfır olamaz")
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
                throw MathError.mathDomainError("Negatif sayının çift kökü tanımsız")
            }

        case .ln:
            let v = args[0]
            guard v > 0 else {
                throw MathError.mathDomainError("ln pozitif sayı gerektirir")
            }
            return Foundation.log(v)

        case .log:
            if args.count == 1 {
                let v = args[0]
                guard v > 0 else {
                    throw MathError.mathDomainError("log pozitif sayı gerektirir")
                }
                return Foundation.log10(v)
            } else {
                let base = args[0]
                let v = args[1]
                guard base > 0 && base != 1 && v > 0 else {
                    throw MathError.mathDomainError("Geçersiz logaritma tabanı veya değeri")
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
            return Foundation.sin(value * Double.pi / 180.0)
        }
        return Foundation.sin(value)
    }

    private func evaluateCos(_ value: Double, angleMode: AngleMode) -> Double {
        if angleMode == .deg {
            let norm = normalizedDegrees(value)
            if norm == 90 || norm == 270 { return 0 }
            if norm == 0 { return 1 }
            if norm == 180 { return -1 }
            return Foundation.cos(value * Double.pi / 180.0)
        }
        return Foundation.cos(value)
    }

    private func evaluateTan(_ value: Double, angleMode: AngleMode) throws -> Double {
        if angleMode == .deg {
            let norm = normalizedDegrees(value)
            if norm == 90 || norm == 270 {
                throw MathError.mathDomainError("tan(\(CalculatorFormatter.format(value))°) tanımsız")
            }
            if norm == 0 || norm == 180 { return 0 }
            if norm == 45 || norm == 225 { return 1 }
            if norm == 135 || norm == 315 { return -1 }
            let rad = value * Double.pi / 180.0
            let cosVal = Foundation.cos(rad)
            guard Swift.abs(cosVal) > 1e-12 else {
                throw MathError.mathDomainError("tan tanımsız")
            }
            return Foundation.tan(rad)
        } else {
            let cosVal = Foundation.cos(value)
            guard Swift.abs(cosVal) > 1e-12 else {
                throw MathError.mathDomainError("tan tanımsız")
            }
            let result = Foundation.tan(value)
            guard result.isFinite else {
                throw MathError.mathDomainError("tan tanımsız")
            }
            return result
        }
    }
}

// MARK: - Result Formatting

public enum CalculatorFormatter {
    private static let posixLocale = Locale(identifier: "en_US_POSIX")

    public static func format(_ value: Double) -> String {
        guard value.isFinite else {
            return "Tanımsız"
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

    public static func formatAxisTick(_ value: Double) -> String {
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
        return "\(mantissa)e\(expInt)"
    }
}

// MARK: - View Model & Modes

enum CalculatorMode: String, CaseIterable, Identifiable {
    case calculator = "Hesap"
    case calculus = "Analiz"
    case graph = "Grafik"

    var id: String { rawValue }
}

@MainActor
final class CalculatorViewModel: ObservableObject {
    @Published var mode: CalculatorMode = .calculator
    @Published var angleMode: AngleMode = .rad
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

    var hasVariableX: Bool {
        expression.contains("x") || expression.contains("X")
    }

    func selectMode(_ newMode: CalculatorMode) {
        mode = newMode
        switch newMode {
        case .calculator:
            break
        case .calculus:
            if !expression.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
                computeDerivative()
                computeIntegral()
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
        guard !expression.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
        switch mode {
        case .calculator:
            evaluateExpression()
        case .calculus:
            computeDerivative()
            computeIntegral()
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
        insert(CalculatorFormatter.format(ans))
    }

    func submitCurrentMode() {
        switch mode {
        case .calculator:
            evaluateExpression()
        case .calculus:
            computeDerivative()
            computeIntegral()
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
            errorMessage = "Hesaplama hatası"
        }
    }

    func computeDerivative() {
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
            displayResult = derivativeResultText
            lastAnswer = dfx
            derivativeError = nil
            errorMessage = nil
        } catch let error as MathError {
            derivativeError = error.localizedDescription
            derivativeResultText = "—"
            functionAtPointText = nil
        } catch {
            derivativeError = "Türev hesaplanamadı"
            derivativeResultText = "—"
            functionAtPointText = nil
        }
    }

    func computeIntegral() {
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
            displayResult = integralResultText
            lastAnswer = result
            integralError = nil
            errorMessage = nil
        } catch let error as MathError {
            integralError = error.localizedDescription
            integralResultText = "—"
        } catch {
            integralError = "İntegral hesaplanamadı"
            integralResultText = "—"
        }
    }

    func refreshGraph() {
        let trimmed = expression.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            graphData = nil
            graphError = "Grafik için ifade girin"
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
            graphError = "Grafik çizilemedi"
        }
    }

    func zoomGraph(factor: Double) {
        do {
            let xMin = try engine.parseBound(graphXMinText, angleMode: angleMode)
            let xMax = try engine.parseBound(graphXMaxText, angleMode: angleMode)
            let center = (xMin + xMax) * 0.5
            let halfSpan = max(1e-4, min(1e5, (xMax - xMin) * 0.5 * factor))
            graphXMinText = CalculatorFormatter.format(center - halfSpan)
            graphXMaxText = CalculatorFormatter.format(center + halfSpan)
            refreshGraph()
        } catch {
            graphXMinText = "-10"
            graphXMaxText = "10"
            refreshGraph()
        }
    }

    func applyGraphPreset(minText: String, maxText: String) {
        graphXMinText = minText
        graphXMaxText = maxText
        refreshGraph()
    }
}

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
            .scaleEffect(configuration.isPressed ? 0.96 : 1.0)
            .animation(.easeOut(duration: 0.08), value: configuration.isPressed)
    }
}

// MARK: - Main Calculator View (306 x 372 pt)

public struct Calculator: View {
    @StateObject private var viewModel = CalculatorViewModel()

    public init() {}

    public var body: some View {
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

    // MARK: - Header Bar (Mode Picker + RAD/DER)

    private var headerBar: some View {
        HStack(spacing: 8) {
            HStack(spacing: 2) {
                ForEach(CalculatorMode.allCases) { item in
                    let isSelected = viewModel.mode == item
                    Button {
                        viewModel.selectMode(item)
                    } label: {
                        Text(item.rawValue)
                            .font(.system(size: 11, weight: isSelected ? .semibold : .medium, design: .rounded))
                            .foregroundStyle(isSelected ? Color.white : Color.white.opacity(0.68))
                            .frame(maxWidth: .infinity, maxHeight: .infinity)
                            .background(
                                RoundedRectangle(cornerRadius: 5.5, style: .continuous)
                                    .fill(isSelected ? CalcTheme.accentBlue : Color.clear)
                            )
                    }
                    .buttonStyle(.plain)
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
                    prompt: Text("İfade girin (ör. sin(x)+x^2)")
                        .foregroundColor(Color.white.opacity(0.34))
                )
                .textFieldStyle(.plain)
                .font(.system(size: 13.5, weight: .medium, design: .monospaced))
                .foregroundStyle(Color.white)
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
                .help("Geri sil")

                Button {
                    viewModel.clear()
                } label: {
                    Text("C")
                        .font(.system(size: 11, weight: .semibold, design: .rounded))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .destructive, cornerRadius: 5))
                .frame(width: 22, height: 22)
                .help("Temizle")
            }
            .frame(height: 26)

            Rectangle()
                .fill(Color.white.opacity(0.08))
                .frame(height: 0.5)

            HStack(alignment: .firstTextBaseline, spacing: 6) {
                Text(viewModel.hasVariableX ? "f(x)" : (viewModel.errorMessage == nil ? "Sonuç" : "Hata"))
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
                } else {
                    Text(viewModel.displayResult)
                        .font(.system(size: 18, weight: .semibold, design: .rounded))
                        .monospacedDigit()
                        .foregroundStyle(Color.white)
                        .lineLimit(1)
                        .minimumScaleFactor(0.6)
                        .textSelection(.enabled)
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
                calcKey("sin", variant: .function) { viewModel.insert("sin(") }
                calcKey("cos", variant: .function) { viewModel.insert("cos(") }
                calcKey("tan", variant: .function) { viewModel.insert("tan(") }
                calcKey("ln", variant: .function) { viewModel.insert("ln(") }
                calcKey("log", variant: .function) { viewModel.insert("log(") }
            }
            HStack(spacing: 4) {
                calcKey("√", variant: .function) { viewModel.insert("sqrt(") }
                calcKey("∛", variant: .function) { viewModel.insert("cbrt(") }
                calcKey("xʸ", variant: .function) { viewModel.insert("^") }
                calcKey("π", variant: .function) { viewModel.insert("pi") }
                calcKey("e", variant: .function) { viewModel.insert("e") }
            }
            HStack(spacing: 4) {
                calcKey("(", variant: .function) { viewModel.insert("(") }
                calcKey(")", variant: .function) { viewModel.insert(")") }
                calcKey("x", variant: .operator) { viewModel.insert("x") }
                calcKey("⌫", variant: .operator) { viewModel.backspace() }
                calcKey("C", variant: .destructive) { viewModel.clear() }
            }
            HStack(spacing: 4) {
                calcKey("7", variant: .number) { viewModel.insert("7") }
                calcKey("8", variant: .number) { viewModel.insert("8") }
                calcKey("9", variant: .number) { viewModel.insert("9") }
                calcKey("÷", variant: .operator) { viewModel.insert("/") }
                calcKey("x²", variant: .function) { viewModel.insert("^2") }
            }
            HStack(spacing: 4) {
                calcKey("4", variant: .number) { viewModel.insert("4") }
                calcKey("5", variant: .number) { viewModel.insert("5") }
                calcKey("6", variant: .number) { viewModel.insert("6") }
                calcKey("×", variant: .operator) { viewModel.insert("*") }
                calcKey("abs", variant: .function) { viewModel.insert("abs(") }
            }
            HStack(spacing: 4) {
                calcKey("1", variant: .number) { viewModel.insert("1") }
                calcKey("2", variant: .number) { viewModel.insert("2") }
                calcKey("3", variant: .number) { viewModel.insert("3") }
                calcKey("−", variant: .operator) { viewModel.insert("-") }
                calcKey("Ans", variant: .function) { viewModel.insertLastAnswer() }
            }
            HStack(spacing: 4) {
                calcKey("0", variant: .number) { viewModel.insert("0") }
                calcKey(".", variant: .number) { viewModel.insert(".") }
                calcKey("%", variant: .function) { viewModel.insert("%") }
                calcKey("+", variant: .operator) { viewModel.insert("+") }
                calcKey("=", variant: .accent) { viewModel.evaluateExpression() }
            }
        }
    }

    private func calcKey(_ title: String, variant: KeyVariant, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: title.count > 2 ? 11.5 : 13.5, weight: variant == .number || variant == .accent ? .semibold : .medium, design: .rounded))
                .lineLimit(1)
        }
        .buttonStyle(CharcoalKeyButtonStyle(variant: variant, cornerRadius: 7))
    }

    // MARK: - Mode 2: Calculus (Derivative & Definite Integral)

    private var calculusView: some View {
        VStack(spacing: 8) {
            // Quick math symbol bar for f(x)
            HStack(spacing: 4) {
                quickChip("x") { viewModel.insert("x") }
                quickChip("^") { viewModel.insert("^") }
                quickChip("√") { viewModel.insert("sqrt(") }
                quickChip("sin") { viewModel.insert("sin(") }
                quickChip("cos") { viewModel.insert("cos(") }
                quickChip("π") { viewModel.insert("pi") }
                quickChip("(") { viewModel.insert("(") }
                quickChip(")") { viewModel.insert(")") }
            }
            .frame(height: 24)

            // Derivative Card
            VStack(alignment: .leading, spacing: 6) {
                HStack {
                    Text("Sayısal Türev")
                        .font(.system(size: 11.5, weight: .semibold, design: .rounded))
                    Text("f'(x₀)")
                        .font(.system(size: 11, weight: .medium, design: .monospaced))
                        .foregroundStyle(CalcTheme.accentBlue)
                    Spacer()
                    Button {
                        viewModel.computeDerivative()
                    } label: {
                        Text("Hesapla")
                            .font(.system(size: 10.5, weight: .semibold, design: .rounded))
                            .padding(.horizontal, 8)
                    }
                    .buttonStyle(CharcoalKeyButtonStyle(variant: .accent, cornerRadius: 6))
                    .frame(width: 64, height: 22)
                }

                HStack(spacing: 6) {
                    Text("x₀ =")
                        .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.68))

                    compactInputField(text: $viewModel.derivativePointText, placeholder: "1") {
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
                    Text("Belirli İntegral")
                        .font(.system(size: 11.5, weight: .semibold, design: .rounded))
                    Text("∫ f(x) dx")
                        .font(.system(size: 11, weight: .medium, design: .monospaced))
                        .foregroundStyle(CalcTheme.accentBlue)
                    Spacer()
                    Button {
                        viewModel.computeIntegral()
                    } label: {
                        Text("Hesapla")
                            .font(.system(size: 10.5, weight: .semibold, design: .rounded))
                            .padding(.horizontal, 8)
                    }
                    .buttonStyle(CharcoalKeyButtonStyle(variant: .accent, cornerRadius: 6))
                    .frame(width: 64, height: 22)
                }

                HStack(spacing: 6) {
                    Text("a =")
                        .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.68))

                    compactInputField(text: $viewModel.integralLowerText, placeholder: "0") {
                        viewModel.computeIntegral()
                    }
                    .frame(height: 24)

                    Text("b =")
                        .font(.system(size: 11.5, weight: .medium, design: .monospaced))
                        .foregroundStyle(Color.white.opacity(0.68))

                    compactInputField(text: $viewModel.integralUpperText, placeholder: "1") {
                        viewModel.computeIntegral()
                    }
                    .frame(height: 24)
                }

                Text("Simpson yöntemi · 200 aralık (pi, -2 vb. desteklenir)")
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

    private func quickChip(_ title: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: 10.5, weight: .medium, design: .monospaced))
        }
        .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 6))
    }

    private func compactInputField(
        text: Binding<String>,
        placeholder: String,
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
        .onSubmit(onSubmit)
    }

    // MARK: - Mode 3: Compact Function Graph (Canvas)

    private var graphView: some View {
        VStack(spacing: 6) {
            // Bounds & Zoom Controls
            HStack(spacing: 4) {
                Text("x:")
                    .font(.system(size: 11, weight: .medium, design: .monospaced))
                    .foregroundStyle(Color.white.opacity(0.65))

                compactInputField(text: $viewModel.graphXMinText, placeholder: "-10") {
                    viewModel.refreshGraph()
                }
                .frame(width: 58, height: 24)

                Text("…")
                    .font(.system(size: 11))
                    .foregroundStyle(Color.white.opacity(0.45))

                compactInputField(text: $viewModel.graphXMaxText, placeholder: "10") {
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
                .help("Uzaklaştır")

                Button {
                    viewModel.zoomGraph(factor: 0.65)
                } label: {
                    Text("+")
                        .font(.system(size: 13, weight: .semibold))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 6))
                .frame(width: 24, height: 24)
                .help("Yakınlaştır")

                Button {
                    viewModel.refreshGraph()
                } label: {
                    Text("Çiz")
                        .font(.system(size: 11, weight: .semibold, design: .rounded))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .accent, cornerRadius: 6))
                .frame(width: 44, height: 24)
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
                        Text(viewModel.graphError ?? "Fonksiyon girin ve Çiz'e basın")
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
                    Text("Örnek: sin(x), x^2-4")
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

                Button {
                    viewModel.applyGraphPreset(minText: "-10", maxText: "10")
                } label: {
                    Text("±10")
                        .font(.system(size: 10, weight: .medium, design: .monospaced))
                }
                .buttonStyle(CharcoalKeyButtonStyle(variant: .function, cornerRadius: 5))
                .frame(width: 36, height: 22)
            }
            .frame(height: 22)
        }
    }
}

// MARK: - Canvas Function Graph Renderer

private struct FunctionGraphCanvas: View {
    let data: GraphData

    var body: some View {
        Canvas { context, size in
            guard size.width > 8, size.height > 8 else { return }

            let inset: CGFloat = 10
            let plotRect = CGRect(
                x: inset,
                y: inset,
                width: size.width - inset * 2,
                height: size.height - inset * 2
            )

            let xSpan = max(data.xMax - data.xMin, 1e-9)
            let ySpan = max(data.yMax - data.yMin, 1e-9)

            func mapX(_ x: Double) -> CGFloat {
                let ratio = (x - data.xMin) / xSpan
                return plotRect.minX + CGFloat(ratio) * plotRect.width
            }

            func mapY(_ y: Double) -> CGFloat {
                let ratio = (y - data.yMin) / ySpan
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

            // Curve path with discontinuity / asymptote break protection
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

                // Clip extreme points outside extended plot bounds
                if y < data.yMin - ySpan * 2.0 || y > data.yMax + ySpan * 2.0 {
                    isDrawingSegment = false
                    lastY = nil
                    continue
                }

                let point = CGPoint(x: mapX(sample.x), y: mapY(y))
                if let prevY = lastY, Swift.abs(y - prevY) > jumpThreshold {
                    isDrawingSegment = false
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

            // Compact corner axis labels
            let labelFont = Font.system(size: 8.5, weight: .medium, design: .monospaced)
            let labelColor = Color.white.opacity(0.55)

            context.draw(
                Text(CalculatorFormatter.formatAxisTick(data.yMax))
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.minX + 3, y: plotRect.minY + 1),
                anchor: .topLeading
            )
            context.draw(
                Text(CalculatorFormatter.formatAxisTick(data.yMin))
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.minX + 3, y: plotRect.maxY - 1),
                anchor: .bottomLeading
            )
            context.draw(
                Text(CalculatorFormatter.formatAxisTick(data.xMin))
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.minX + 3, y: plotRect.maxY - 11),
                anchor: .bottomLeading
            )
            context.draw(
                Text(CalculatorFormatter.formatAxisTick(data.xMax))
                    .font(labelFont)
                    .foregroundColor(labelColor),
                at: CGPoint(x: plotRect.maxX - 3, y: plotRect.maxY - 1),
                anchor: .bottomTrailing
            )
        }
    }
}
