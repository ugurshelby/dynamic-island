import XCTest
@testable import Kenar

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
}
