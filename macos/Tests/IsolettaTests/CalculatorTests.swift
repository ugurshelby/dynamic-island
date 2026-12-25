import Foundation
#if canImport(SwiftUI)
import SwiftUI
#endif
import XCTest
@testable import Isoletta

final class CalculatorTests: XCTestCase {
    private var engine: CalculatorEngine!
    private var savedLanguage: Any?
    private var savedAngleMode: Any?

    override func setUp() {
        super.setUp()
        savedLanguage = UserDefaults.standard.object(forKey: Localization.key)
        savedAngleMode = UserDefaults.standard.object(forKey: CalculatorViewModel.angleModeKey)
        UserDefaults.standard.set("tr", forKey: Localization.key)
        UserDefaults.standard.removeObject(forKey: CalculatorViewModel.angleModeKey)
        engine = CalculatorEngine()
    }

    override func tearDown() {
        engine = nil
        if let savedLanguage {
            UserDefaults.standard.set(savedLanguage, forKey: Localization.key)
        } else {
            UserDefaults.standard.removeObject(forKey: Localization.key)
        }
        if let savedAngleMode {
            UserDefaults.standard.set(savedAngleMode, forKey: CalculatorViewModel.angleModeKey)
        } else {
            UserDefaults.standard.removeObject(forKey: CalculatorViewModel.angleModeKey)
        }
        super.tearDown()
    }

    func testFormattedResultReadsBackAsTheSameNumber() throws {
        for value in [1e-7, -2.5e-9, 1e10, 6.02e23] {
            XCTAssertEqual(try engine.evaluate(CalculatorFormatter.format(value)), value, accuracy: abs(value) * 1e-5)
        }
    }

    // MARK: - Basic Arithmetic & Precedence

    func testBasicArithmeticAndPrecedence() throws {
        XCTAssertEqual(try engine.evaluate("2 + 3 * 4"), 14.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("(2 + 3) * 4"), 20.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("10 - 3 - 2"), 5.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("20 / 4 / 2"), 2.5, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("12 × 3 ÷ 4 − 2"), 7.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("50% + 200 * 10%"), 20.5, accuracy: 1e-12)
    }

    func testUnaryOperatorsAndDecimals() throws {
        XCTAssertEqual(try engine.evaluate("-5"), -5.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("--5"), 5.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("+-5"), -5.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("3 * -2"), -6.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate(".5 + 1.25"), 1.75, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("1.5e-2 + 2e1"), 20.015, accuracy: 1e-12)
    }

    func testEulerConstantVsScientificNotation() throws {
        let e = Foundation.exp(1.0)
        XCTAssertEqual(try engine.evaluate("2e+1"), 2.0 * e + 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2e-1"), 2.0 * e - 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("1e+2"), e + 2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2e + 1"), 2.0 * e + 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2E+1"), 20.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2E-1"), 0.2, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("1.5e-2"), 0.015, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("1.5e+2"), 150.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("1.5E-2"), 0.015, accuracy: 1e-12)
    }

    func testImplicitMultiplication() throws {
        let e = Foundation.exp(1.0)
        XCTAssertEqual(try engine.evaluate("2(3 + 4)"), 14.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("(2 + 3)(4 + 1)"), 25.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2pi"), 2.0 * Double.pi, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2π"), 2.0 * Double.pi, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("sin(π/2)", angleMode: .rad), 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2e"), 2.0 * e, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2x^2 + 3x + 1", x: 2.0), 15.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("x(x + 1)", x: 4.0), 20.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2√9"), 6.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2sin(pi/2)", angleMode: .rad), 2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("pix", x: 2.0), 2.0 * Double.pi, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("ex", x: 3.0), 3.0 * e, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("xsin(x)", x: Double.pi / 2.0, angleMode: .rad), Double.pi / 2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("(5.0)2"), 10.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("π2"), 2.0 * Double.pi, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("50%2"), 1.0, accuracy: 1e-12)
    }

    func testDecimalCommaAndSemicolonArguments() throws {
        XCTAssertEqual(try engine.evaluate("1,5 + 2,5"), 4.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate(",5 + 1,25"), 1.75, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("sqrt(1,5)"), Foundation.sqrt(1.5), accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("(1,5)+1"), 2.5, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("1,5e-2"), 0.015, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("root(3; 27)"), 3.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("pow(1,5; 2)"), 2.25, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("pow(3,4)"), 81.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("log(2; 8)"), 3.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("log(1,5)"), Foundation.log10(1.5), accuracy: 1e-12)
        XCTAssertEqual(try engine.parseBound("sqrt(1,5)"), Foundation.sqrt(1.5), accuracy: 1e-12)
        XCTAssertEqual(try engine.parseBound("(1,5)+1"), 2.5, accuracy: 1e-12)

        XCTAssertThrowsError(try engine.evaluate("1,2,3")) { error in
            guard case .invalidNumber = error as? MathError else {
                return XCTFail("Expected invalidNumber, got \(error)")
            }
        }
    }

    func testSuperscriptPowers() throws {
        XCTAssertEqual(try engine.evaluate("x²", x: 3.0), 9.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("x³", x: 2.0), 8.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("sin(x)+x²", x: Double.pi / 2.0, angleMode: .rad), 1.0 + pow(Double.pi / 2.0, 2.0), accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2x² + 3x³", x: 2.0), 32.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("-3²"), -9.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("(-3)²"), 9.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("(1+2)³"), 27.0, accuracy: 1e-12)
    }

    // MARK: - Powers & Roots

    func testPowersAndRightAssociativity() throws {
        XCTAssertEqual(try engine.evaluate("2^3^2"), 512.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("-2^2"), -4.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("(-2)^2"), 4.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("2^-3"), 0.125, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("pow(3, 4)"), 81.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("0^0"), 1.0, accuracy: 1e-12)
    }

    func testRoots() throws {
        XCTAssertEqual(try engine.evaluate("sqrt(81)"), 9.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("√(9 + 16)"), 5.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("-√9"), -3.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("cbrt(27)"), 3.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("cbrt(-8)"), -2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("∛(-27)"), -3.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("root(4, 16)"), 2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("root(3, -8)"), -2.0, accuracy: 1e-12)
    }

    // MARK: - Trigonometry (RAD & DEG) & Transcendentals

    func testTrigonometryRadians() throws {
        XCTAssertEqual(try engine.evaluate("sin(0)", angleMode: .rad), 0.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("sin(pi / 2)", angleMode: .rad), 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("cos(pi)", angleMode: .rad), -1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("tan(pi / 4)", angleMode: .rad), 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("asin(1)", angleMode: .rad), Double.pi / 2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("acos(0)", angleMode: .rad), Double.pi / 2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("atan(1)", angleMode: .rad), Double.pi / 4.0, accuracy: 1e-12)
    }

    func testTrigonometryDegrees() throws {
        XCTAssertEqual(try engine.evaluate("sin(30)", angleMode: .deg), 0.5, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("sin(90)", angleMode: .deg), 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("sin(180)", angleMode: .deg), 0.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("cos(60)", angleMode: .deg), 0.5, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("cos(90)", angleMode: .deg), 0.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("tan(45)", angleMode: .deg), 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("asin(0.5)", angleMode: .deg), 30.0, accuracy: 1e-10)
        XCTAssertEqual(try engine.evaluate("acos(0.5)", angleMode: .deg), 60.0, accuracy: 1e-10)
        XCTAssertEqual(try engine.evaluate("atan(1)", angleMode: .deg), 45.0, accuracy: 1e-10)
        XCTAssertEqual(try engine.evaluate("sin(3600000000030)", angleMode: .deg), 0.5, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("cos(3600000000060)", angleMode: .deg), 0.5, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("tan(3600000000045)", angleMode: .deg), 1.0, accuracy: 1e-12)
    }

    func testLogExpAbs() throws {
        XCTAssertEqual(try engine.evaluate("ln(e)"), 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("log(1000)"), 3.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("log(2, 8)"), 3.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("exp(0)"), 1.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.evaluate("abs(-42.5)"), 42.5, accuracy: 1e-12)
    }

    // MARK: - Variable x & Bounds

    func testVariableHandling() throws {
        let compiled = try engine.compile("X^2 - 3*x + 2")
        XCTAssertTrue(compiled.containsVariable)
        XCTAssertEqual(try engine.evaluate(compiled, x: 5.0), 12.0, accuracy: 1e-12)

        XCTAssertThrowsError(try engine.evaluate("x + 1")) { error in
            XCTAssertEqual(error as? MathError, .missingVariableValue)
        }
    }

    func testParseBound() throws {
        XCTAssertEqual(try engine.parseBound("pi/2"), Double.pi / 2.0, accuracy: 1e-12)
        XCTAssertEqual(try engine.parseBound("-1,5"), -1.5, accuracy: 1e-12)
        XCTAssertEqual(try engine.parseBound("sqrt(4)"), 2.0, accuracy: 1e-12)

        XCTAssertThrowsError(try engine.parseBound("")) { error in
            guard case .invalidBounds = error as? MathError else {
                return XCTFail("Expected invalidBounds, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.parseBound("x + 1")) { error in
            guard case .invalidBounds = error as? MathError else {
                return XCTFail("Expected invalidBounds, got \(error)")
            }
        }
    }

    // MARK: - Numeric Derivative

    func testNumericDerivative() throws {
        XCTAssertEqual(try engine.derivative(of: "x^3", at: 2.0), 12.0, accuracy: 1e-7)
        XCTAssertEqual(try engine.derivative(of: "sin(x)", at: 0.0, angleMode: .rad), 1.0, accuracy: 1e-8)
        XCTAssertEqual(
            try engine.derivative(of: "sin(x)", at: 0.0, angleMode: .deg),
            Double.pi / 180.0,
            accuracy: 1e-8
        )
        XCTAssertEqual(try engine.derivative(of: "exp(2*x)", at: 0.0), 2.0, accuracy: 1e-7)
        XCTAssertEqual(try engine.derivative(of: "sqrt(x)", at: 4.0), 0.25, accuracy: 1e-8)
        XCTAssertEqual(try engine.derivative(of: "5", at: 3.0), 0.0, accuracy: 1e-10)
        XCTAssertEqual(try engine.derivative(of: "cos(x)", at: 0.0), 0.0, accuracy: 1e-8)
        XCTAssertEqual(try engine.derivative(of: "x^4", at: 0.0), 0.0, accuracy: 1e-8)
    }

    func testNumericDerivativeEdgeCases() throws {
        XCTAssertThrowsError(try engine.derivative(of: "1.0e-6 * abs(x)", at: 0.0)) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.derivative(of: "1E-10 * abs(x)", at: 0.0)) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.derivative(of: "cbrt(x)", at: 0.0)) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertEqual(try engine.derivative(of: "1.0e-9 * sin(50000*x)", at: 0.0), 5e-5, accuracy: 1e-8)
        XCTAssertEqual(try engine.derivative(of: "x + 1e10", at: 0.0), 1.0, accuracy: 1e-4)
        XCTAssertEqual(try engine.derivative(of: "x^2 + 1e12", at: 1.0), 2.0, accuracy: 1e-3)
        XCTAssertEqual(try engine.derivative(of: "sin(x)", at: 1e9, angleMode: .rad), Foundation.cos(1e9), accuracy: 1e-4)
        XCTAssertEqual(
            try engine.derivative(of: "sin(x)", at: 180000000.0, angleMode: .deg),
            Double.pi / 180.0,
            accuracy: 1e-7
        )
    }

    func testNumericDerivativeErrors() {
        XCTAssertThrowsError(try engine.derivative(of: "1/x", at: 0.0)) { error in
            XCTAssertEqual(error as? MathError, .divisionByZero)
        }
        XCTAssertThrowsError(try engine.derivative(of: "x^2", at: .nan)) { error in
            guard case .invalidBounds = error as? MathError else {
                return XCTFail("Expected invalidBounds, got \(error)")
            }
        }
    }

    // MARK: - Definite Integral

    func testDefiniteIntegral() throws {
        XCTAssertEqual(try engine.integral(of: "x^2", from: 0.0, to: 1.0), 1.0 / 3.0, accuracy: 1e-8)
        XCTAssertEqual(try engine.integral(of: "sin(x)", from: 0.0, to: Double.pi, angleMode: .rad), 2.0, accuracy: 1e-7)
        XCTAssertEqual(try engine.integral(of: "cos(x)", from: 0.0, to: Double.pi / 2.0, angleMode: .rad), 1.0, accuracy: 1e-7)
        XCTAssertEqual(try engine.integral(of: "exp(x)", from: 0.0, to: 1.0), Foundation.exp(1.0) - 1.0, accuracy: 1e-7)
        XCTAssertEqual(try engine.integral(of: "x^2", from: 1.0, to: 0.0), -1.0 / 3.0, accuracy: 1e-8)
        XCTAssertEqual(try engine.integral(of: "x^2 + 3", from: 2.0, to: 2.0), 0.0, accuracy: 1e-12)
    }

    func testDefiniteIntegralOscillatingAndNarrowPeaks() throws {
        XCTAssertEqual(try engine.integral(of: "sin(200*pi*x)^2", from: 0.0, to: 1.0), 0.5, accuracy: 1e-6)
        XCTAssertEqual(try engine.integral(of: "sin(100*pi*x)^2", from: 0.0, to: 1.0), 0.5, accuracy: 1e-6)
        let exactGaussian = Foundation.sqrt(Double.pi / 500.0)
        XCTAssertEqual(
            try engine.integral(of: "exp(-500*(x-0.05)^2)", from: -10.0, to: 10.0),
            exactGaussian,
            accuracy: 1e-6
        )
        XCTAssertEqual(
            try engine.integral(of: "exp(-500*(x-3.7)^2)", from: -10.0, to: 10.0),
            exactGaussian,
            accuracy: 1e-6
        )
    }

    func testDefiniteIntegralErrors() {
        XCTAssertThrowsError(try engine.integral(of: "sqrt(x)", from: -1.0, to: 1.0)) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.integral(of: "1/x", from: -1.0, to: 1.0, intervals: 100)) { error in
            XCTAssertEqual(error as? MathError, .divisionByZero)
        }
        XCTAssertThrowsError(try engine.integral(of: "1/x", from: -1.0, to: 2.0))
        XCTAssertThrowsError(try engine.integral(of: "1/x^2", from: -1.0, to: 2.0))
        XCTAssertThrowsError(try engine.integral(of: "tan(x)", from: 0.0, to: 2.0))
        XCTAssertThrowsError(try engine.integral(of: "x", from: 0.0, to: 1.0, intervals: 10_000)) { error in
            guard case .evaluationCostExceeded = error as? MathError else {
                return XCTFail("Expected evaluationCostExceeded, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.integral(of: "x", from: .infinity, to: 1.0)) { error in
            guard case .invalidBounds = error as? MathError else {
                return XCTFail("Expected invalidBounds, got \(error)")
            }
        }
    }

    // MARK: - Graph Sampling

    func testGraphSamplingSmoothAndDiscontinuous() throws {
        let sinGraph = try engine.sampleGraph(expression: "sin(x)", xMin: -Double.pi, xMax: Double.pi, sampleCount: 100)
        XCTAssertEqual(sinGraph.samples.count, 100)
        XCTAssertLessThanOrEqual(sinGraph.yMin, -1.0)
        XCTAssertGreaterThanOrEqual(sinGraph.yMax, 1.0)

        let sqrtGraph = try engine.sampleGraph(expression: "sqrt(x)", xMin: -4.0, xMax: 4.0, sampleCount: 81)
        XCTAssertEqual(sqrtGraph.samples.count, 81)
        XCTAssertNil(sqrtGraph.samples.first?.y)
        XCTAssertNotNil(sqrtGraph.samples.last?.y)

        let invGraph = try engine.sampleGraph(expression: "1/x", xMin: -2.0, xMax: 2.0, sampleCount: 81)
        XCTAssertTrue(invGraph.yMin.isFinite && invGraph.yMax.isFinite)
        XCTAssertNil(invGraph.samples[40].y)

        let peakGraph = try engine.sampleGraph(expression: "1/(1+100*x^2)", xMin: -10.0, xMax: 10.0, sampleCount: 161)
        XCTAssertGreaterThanOrEqual(peakGraph.yMax, 1.0)

        let largeGraph = try engine.sampleGraph(expression: "x^2 + 1e10", xMin: -10.0, xMax: 10.0, sampleCount: 41)
        XCTAssertTrue(largeGraph.samples.allSatisfy { $0.y != nil })
    }

    func testGraphSamplingErrors() {
        XCTAssertThrowsError(try engine.sampleGraph(expression: "x", xMin: 5.0, xMax: 5.0)) { error in
            guard case .invalidBounds = error as? MathError else {
                return XCTFail("Expected invalidBounds, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.sampleGraph(expression: "x", xMin: 0.0, xMax: 1.0, sampleCount: 5000)) { error in
            guard case .evaluationCostExceeded = error as? MathError else {
                return XCTFail("Expected evaluationCostExceeded, got \(error)")
            }
        }
    }

    // MARK: - Syntax, Domain & Safety Limit Errors

    func testSyntaxErrors() {
        XCTAssertThrowsError(try engine.evaluate("")) { error in
            XCTAssertEqual(error as? MathError, .emptyExpression)
        }
        XCTAssertThrowsError(try engine.evaluate("   ")) { error in
            XCTAssertEqual(error as? MathError, .emptyExpression)
        }
        XCTAssertThrowsError(try engine.evaluate("(1 + 2")) { error in
            XCTAssertEqual(error as? MathError, .mismatchedParentheses)
        }
        XCTAssertThrowsError(try engine.evaluate("1 + 2)")) { error in
            XCTAssertEqual(error as? MathError, .mismatchedParentheses)
        }
        XCTAssertThrowsError(try engine.evaluate("1 + * 2")) { error in
            guard case .unexpectedToken = error as? MathError else {
                return XCTFail("Expected unexpectedToken, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("()")) { error in
            guard case .unexpectedToken = error as? MathError else {
                return XCTFail("Expected unexpectedToken, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("2 + $")) { error in
            XCTAssertEqual(error as? MathError, .invalidCharacter("$"))
        }
        XCTAssertThrowsError(try engine.evaluate("eval(1+1)")) { error in
            XCTAssertEqual(error as? MathError, .unknownIdentifier("eval"))
        }
        XCTAssertThrowsError(try engine.evaluate("1.2.3")) { error in
            guard case .invalidNumber = error as? MathError else {
                return XCTFail("Expected invalidNumber, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("sin(1, 2)")) { error in
            guard case .invalidArgumentCount(let fn, _, let got) = error as? MathError else {
                return XCTFail("Expected invalidArgumentCount, got \(error)")
            }
            XCTAssertEqual(fn, "sin")
            XCTAssertEqual(got, 2)
        }
        XCTAssertThrowsError(try engine.evaluate("root(3)")) { error in
            guard case .invalidArgumentCount(let fn, _, let got) = error as? MathError else {
                return XCTFail("Expected invalidArgumentCount, got \(error)")
            }
            XCTAssertEqual(fn, "root")
            XCTAssertEqual(got, 1)
        }
    }

    func testDomainAndArithmeticErrors() {
        XCTAssertThrowsError(try engine.evaluate("1 / 0")) { error in
            XCTAssertEqual(error as? MathError, .divisionByZero)
        }
        XCTAssertThrowsError(try engine.evaluate("0 ^ -2")) { error in
            XCTAssertEqual(error as? MathError, .divisionByZero)
        }
        XCTAssertThrowsError(try engine.evaluate("sqrt(-1)")) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("root(2, -4)")) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("root(0, 8)")) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("ln(0)")) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("log(1, 10)")) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("asin(1.5)")) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("tan(90)", angleMode: .deg)) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("tan(pi / 2)", angleMode: .rad)) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("(-2)^0.5")) { error in
            guard case .mathDomainError = error as? MathError else {
                return XCTFail("Expected mathDomainError, got \(error)")
            }
        }
        XCTAssertThrowsError(try engine.evaluate("10^400")) { error in
            XCTAssertEqual(error as? MathError, .overflow)
        }
    }

    func testInputDepthAndCostLimits() {
        let longExpr = String(repeating: "1+", count: 150) + "1"
        XCTAssertThrowsError(try engine.evaluate(longExpr)) { error in
            guard case .inputTooLong = error as? MathError else {
                return XCTFail("Expected inputTooLong, got \(error)")
            }
        }

        let deepParens = String(repeating: "(", count: 30) + "1" + String(repeating: ")", count: 30)
        XCTAssertThrowsError(try engine.evaluate(deepParens)) { error in
            guard case .maxDepthExceeded = error as? MathError else {
                return XCTFail("Expected maxDepthExceeded, got \(error)")
            }
        }

        let deepUnary = String(repeating: "-", count: 30) + "1"
        XCTAssertThrowsError(try engine.evaluate(deepUnary)) { error in
            guard case .maxDepthExceeded = error as? MathError else {
                return XCTFail("Expected maxDepthExceeded, got \(error)")
            }
        }

        let tightComplexity = CalculatorEngine(limits: CalculatorLimits(maxTokens: 10, maxASTNodes: 10))
        XCTAssertThrowsError(try tightComplexity.evaluate("1+2+3+4+5+6+7")) { error in
            guard case .expressionTooComplex = error as? MathError else {
                return XCTFail("Expected expressionTooComplex, got \(error)")
            }
        }

        let tightSteps = CalculatorEngine(limits: CalculatorLimits(maxEvaluationSteps: 3))
        XCTAssertThrowsError(try tightSteps.evaluate("1 + 2 + 3 + 4")) { error in
            guard case .evaluationCostExceeded = error as? MathError else {
                return XCTFail("Expected evaluationCostExceeded, got \(error)")
            }
        }
    }

    // MARK: - Formatter, Localization & ViewModel

    func testDerivativeNeedsBothSides() throws {
        XCTAssertThrowsError(try engine.derivative(of: "sqrt(x)", at: 0))
        XCTAssertThrowsError(try engine.derivative(of: "abs(x)", at: 0))
        XCTAssertEqual(try engine.derivative(of: "sqrt(x)", at: 0.00001), 0.5 / sqrt(0.00001), accuracy: 0.001)
    }

    func testFormatter() {
        XCTAssertEqual(CalculatorFormatter.format(0.0), "0")
        XCTAssertEqual(CalculatorFormatter.format(-0.0), "0")
        XCTAssertEqual(CalculatorFormatter.format(42.0), "42")
        XCTAssertEqual(CalculatorFormatter.format(0.1 + 0.2), "0.3")
        XCTAssertEqual(CalculatorFormatter.format(1e12), "1E12")
        XCTAssertEqual(CalculatorFormatter.format(2.5e-7), "2.5E-7")
        XCTAssertEqual(CalculatorFormatter.format(.infinity), "Tanımsız")
    }

    func testLocalizationEnglishAndTurkish() {
        UserDefaults.standard.set("tr", forKey: Localization.key)
        XCTAssertEqual(CalculatorFormatter.format(.infinity), "Tanımsız")
        XCTAssertEqual(MathError.divisionByZero.errorDescription, "Sıfıra bölme hatası")
        XCTAssertEqual(CalculatorMode.calculus.title, "Analiz")

        UserDefaults.standard.set("en", forKey: Localization.key)
        XCTAssertEqual(CalculatorFormatter.format(.infinity), "Undefined")
        XCTAssertEqual(MathError.divisionByZero.errorDescription, "Division by zero")
        XCTAssertEqual(CalculatorMode.calculus.title, "Calculus")
    }

    func testViewModelModeSwitchingAndPersistence() throws {
        let vm = CalculatorViewModel()
        vm.expression = "x^2"
        vm.evaluateExpression()
        XCTAssertNotNil(vm.errorMessage)

        vm.displayResult = "42"
        vm.lastAnswer = 42.0
        vm.selectMode(.calculus)
        XCTAssertNil(vm.errorMessage)
        XCTAssertEqual(vm.derivativeResultText, "2")
        XCTAssertEqual(vm.displayResult, "42")
        XCTAssertEqual(vm.lastAnswer, 42.0)

        vm.computeDerivative()
        XCTAssertEqual(vm.displayResult, "2")
        XCTAssertEqual(vm.lastAnswer ?? .nan, 2.0, accuracy: 1e-8)

        vm.selectAngleMode(.deg)
        let reloaded = CalculatorViewModel()
        XCTAssertEqual(reloaded.angleMode, .deg)

        vm.clear()
        vm.lastAnswer = 1e-7
        vm.insertLastAnswer()
        vm.insert("2")
        XCTAssertEqual(try engine.evaluate(vm.expression), 2e-7, accuracy: 1e-18)
    }

    #if canImport(SwiftUI)
    @MainActor
    func testCalculatorViewKeepsItsModel() {
        let vm = CalculatorViewModel()
        let hosted = Calculator(viewModel: vm)
        let hostedBoxed: any View = hosted
        XCTAssertTrue(hostedBoxed is Calculator)
    }
    #endif
}
