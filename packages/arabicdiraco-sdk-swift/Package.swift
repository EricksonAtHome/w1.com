// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "ArabicDiracoSdk",
    platforms: [
        .iOS(.v15),
        .macOS(.v12),
        .tvOS(.v15),
        .watchOS(.v8)
    ],
    products: [
        .library(name: "ArabicDiracoSdk", targets: ["ArabicDiracoSdk"]),
    ],
    targets: [
        .target(name: "ArabicDiracoSdk", dependencies: []),
        .testTarget(name: "ArabicDiracoSdkTests", dependencies: ["ArabicDiracoSdk"]),
    ]
)
