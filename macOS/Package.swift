// swift-tools-version: 6.0
import PackageDescription

let package = Package(
    name: "Screeny",
    defaultLocalization: "en",
    platforms: [.macOS(.v14)],
    products: [.executable(name: "Screeny", targets: ["Screeny"])],
    targets: [
        .binaryTarget(
            name: "libtesseract",
            url: "https://github.com/caetanonetodev/libtesseract/releases/download/1.0.0/libtesseract-1.0.0.xcframework.zip",
            checksum: "8ba1efff4945c5d0dbdec0a274ce44d4b74d34a3e9f5d649f0ebf7d6e8e7b265"
        ),
        .target(
            name: "ScreenyKit",
            dependencies: ["libtesseract"],
            resources: [.copy("Resources/Strings")],
            swiftSettings: [.swiftLanguageMode(.v5)],
            linkerSettings: [.linkedLibrary("c++"), .linkedLibrary("z")]
        ),
        .executableTarget(name: "Screeny", dependencies: ["ScreenyKit"], swiftSettings: [.swiftLanguageMode(.v5)]),
        .testTarget(name: "ScreenyKitTests", dependencies: ["ScreenyKit"], swiftSettings: [.swiftLanguageMode(.v5)]),
    ]
)
