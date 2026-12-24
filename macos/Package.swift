// swift-tools-version: 5.9
import PackageDescription

let package = Package(name: "Kenar", platforms: [.macOS(.v13)], targets: [
    .executableTarget(name: "Kenar"),
    .testTarget(name: "KenarTests", dependencies: ["Kenar"])
])
