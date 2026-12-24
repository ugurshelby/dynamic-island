// swift-tools-version: 5.9
import PackageDescription

let package = Package(name: "Marelo", platforms: [.macOS(.v13)], targets: [
    .executableTarget(name: "Marelo"),
    .testTarget(name: "MareloTests", dependencies: ["Marelo"])
])
