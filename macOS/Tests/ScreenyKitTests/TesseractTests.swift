import AppKit
import XCTest
@testable import ScreenyKit

@MainActor
final class TesseractTests: XCTestCase {
    private func picker(in controller: SettingsWindowController) throws -> NSPopUpButton {
        func find(_ view: NSView) -> NSPopUpButton? {
            if view.identifier?.rawValue == "ocr-engine" { return view as? NSPopUpButton }
            return view.subviews.lazy.compactMap(find).first
        }
        return try XCTUnwrap(controller.window?.contentView.flatMap(find))
    }

    private func choose(_ engine: OcrEngine, in picker: NSPopUpButton) {
        picker.selectItem(withTitle: engine.title)
        XCTAssertTrue(picker.sendAction(picker.action, to: picker.target))
    }

    func testFailedDownloadKeepsVisionAndDoesNotInstallInvalidBytes() async throws {
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: folder) }
        let models = TesseractModels(directory: folder, installed: [], fetch: { _ in Data("corrupt".utf8) })
        let services = FakeServices(folder: folder)
        let controller = SettingsWindowController(services: services, models: models)
        let popup = try picker(in: controller)
        choose(.tesseract, in: popup)
        for _ in 0..<100 where popup.titleOfSelectedItem != OcrEngine.vision.title {
            try await Task.sleep(for: .milliseconds(20))
        }
        XCTAssertEqual(popup.titleOfSelectedItem, OcrEngine.vision.title)
        XCTAssertEqual(services.settings.ocrEngine, .vision)
        XCTAssertFalse(FileManager.default.fileExists(atPath: folder.appendingPathComponent("eng.traineddata").path))
        let old = try JSONDecoder().decode(AppSettings.self, from: Data("{}".utf8))
        XCTAssertEqual(old.ocrEngine, .vision)
    }

    func testSelectDownloadRecognizeOfflineAndSwitchBack() async throws {
        guard ProcessInfo.processInfo.environment["SCREENY_LIVE_OCR_TESTS"] == "1" else {
            throw XCTSkip("Set SCREENY_LIVE_OCR_TESTS=1 to download the pinned language models.")
        }
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: folder) }
        let services = FakeServices(folder: folder)
        let models = TesseractModels(directory: folder, installed: [])
        let controller = SettingsWindowController(services: services, models: models)
        let popup = try picker(in: controller)
        choose(.tesseract, in: popup)
        let prepared = try await models.prepare()
        XCTAssertEqual(prepared, folder)
        for _ in 0..<100 where services.settings.ocrEngine != .tesseract { try await Task.sleep(for: .milliseconds(20)) }
        XCTAssertEqual(services.settings.copy().ocrEngine, .tesseract)

        let width = 550, height = 120
        let ctx = try XCTUnwrap(CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
                                          space: PixelImage.colorSpace, bitmapInfo: PixelImage.bitmapInfo))
        ctx.setFillColor(CGColor(gray: 1, alpha: 1)); ctx.fill(CGRect(x: 0, y: 0, width: width, height: height))
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
        for (i, text) in ["Screeny Privacy", "Привет мир"].enumerated() {
            NSAttributedString(string: text, attributes: [.font: NSFont.systemFont(ofSize: 24), .foregroundColor: NSColor.black])
                .draw(at: CGPoint(x: 20, y: 75 - 44 * i))
        }
        NSGraphicsContext.restoreGraphicsState()
        let image = try XCTUnwrap(ctx.makeImage())
        let offline = TesseractModels(directory: folder, installed: [], fetch: { _ in
            XCTFail("Installed models must work offline"); throw URLError(.notConnectedToInternet)
        })
        let layout = try await OcrService.recognize(image, engine: services.settings.ocrEngine, models: offline)
        XCTAssertEqual(layout.textOf(nil), "Screeny Privacy\nПривет мир")
        let word = layout.word(2)
        XCTAssertGreaterThan(word.box.midY, layout.word(0).box.midY)
        XCTAssertEqual(layout.wordAt(CGPoint(x: word.box.midX, y: word.box.midY)).map { layout.textOf([$0]) }, "Привет")
        // Losing a single file must not trigger a second download of the other language.
        let russian = folder.appendingPathComponent("rus.traineddata")
        let installedRussian = try Data(contentsOf: russian)
        try FileManager.default.removeItem(at: russian)
        let repair = TesseractModels(directory: folder, installed: [], fetch: { url in
            XCTAssertEqual(url.lastPathComponent, "rus.traineddata")
            return installedRussian
        })
        _ = try await repair.prepare()
        XCTAssertEqual(try Data(contentsOf: russian), installedRussian)
        choose(.vision, in: popup)
        XCTAssertEqual(services.settings.ocrEngine, .vision)
        let vision = try await OcrService.recognize(image, engine: services.settings.ocrEngine, models: offline)
        XCTAssertTrue(vision.textOf(nil).contains("Privacy"))
    }
}
