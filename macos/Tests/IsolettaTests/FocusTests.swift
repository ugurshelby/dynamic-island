import XCTest
@testable import Isoletta

final class FocusTests: XCTestCase {
    func testPauseResumeAndSleep() {
        let t = Date()
        var timer = Focus()
        timer.reset(65)
        timer.toggle(t)
        timer.toggle(t.addingTimeInterval(5))
        XCTAssertEqual(timer.remaining, 60)
        XCTAssertFalse(timer.tick(t.addingTimeInterval(300)))
        timer.toggle(t.addingTimeInterval(310))
        XCTAssertTrue(timer.tick(t.addingTimeInterval(400)))
        XCTAssertFalse(timer.tick(t.addingTimeInterval(401)))
        XCTAssertFalse(timer.active)
    }

    func testLimits() {
        var timer = Focus()
        timer.reset(-1)
        XCTAssertEqual(timer.length, 1)
        timer.reset(90000)
        XCTAssertEqual(Focus.time(timer.remaining), "23:59:59")
    }

    func testAdjustPlusMinusFiveMinutes() {
        let t = Date()
        var timer = Focus()
        timer.reset(1500)
        timer.toggle(t)

        let afterOneMin = t.addingTimeInterval(60)
        timer.adjust(by: 300, now: afterOneMin)
        XCTAssertEqual(timer.remaining, 1740)
        XCTAssertEqual(timer.length, 1740)
        XCTAssertTrue(timer.active)
        XCTAssertFalse(timer.tick(afterOneMin.addingTimeInterval(1739)))
        XCTAssertEqual(timer.remaining, 1)
        XCTAssertTrue(timer.tick(afterOneMin.addingTimeInterval(1740)))
        XCTAssertEqual(timer.remaining, 0)
        XCTAssertFalse(timer.active)
        XCTAssertTrue(timer.finished)

        timer.reset(180)
        timer.toggle(t)
        timer.adjust(by: -300, now: t)
        XCTAssertEqual(timer.remaining, 1)
        XCTAssertTrue(timer.active)
        XCTAssertTrue(timer.tick(t.addingTimeInterval(1)))
        XCTAssertTrue(timer.finished)

        timer.reset(600)
        timer.toggle(t)
        timer.toggle(t.addingTimeInterval(100))
        XCTAssertNil(timer.end)
        XCTAssertEqual(timer.remaining, 500)
        timer.adjust(by: 300, now: t.addingTimeInterval(120))
        XCTAssertNil(timer.end)
        XCTAssertEqual(timer.remaining, 800)
        XCTAssertEqual(timer.length, 800)
        timer.adjust(by: -300, now: t.addingTimeInterval(130))
        XCTAssertEqual(timer.remaining, 500)

        timer.reset(86200)
        timer.toggle(t)
        timer.adjust(by: 300, now: t)
        XCTAssertEqual(timer.remaining, 86399)
        XCTAssertEqual(timer.length, 86399)

        timer.reset(600)
        timer.adjust(by: 300, now: t)
        XCTAssertEqual(timer.remaining, 600)
        XCTAssertFalse(timer.active)
    }

    func testCrossingSleep() {
        let t = Date()
        var timer = Focus()
        timer.reset(1800)
        timer.toggle(t)

        XCTAssertFalse(timer.tick(t.addingTimeInterval(600)))
        XCTAssertEqual(timer.remaining, 1200)
        XCTAssertTrue(timer.active)
        XCTAssertFalse(timer.finished)

        XCTAssertTrue(timer.tick(t.addingTimeInterval(9000)))
        XCTAssertEqual(timer.remaining, 0)
        XCTAssertFalse(timer.active)
        XCTAssertNil(timer.end)
        XCTAssertTrue(timer.finished)

        XCTAssertFalse(timer.tick(t.addingTimeInterval(9001)))
        XCTAssertTrue(timer.finished)

        timer.toggle(t.addingTimeInterval(9005))
        XCTAssertTrue(timer.active)
        XCTAssertFalse(timer.finished)
        XCTAssertEqual(timer.remaining, 1800)
    }
}
