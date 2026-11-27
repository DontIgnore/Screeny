import CoreGraphics
import Foundation
import libtesseract

enum TesseractOCR {
    static func recognize(_ image: CGImage, models: URL) throws -> OcrLayout {
        let failure = NSError(domain: "Screeny.OCR", code: 1,
                              userInfo: [NSLocalizedDescriptionKey: Loc.t("Mac.Ocr.RecognitionFailed")])
        guard let api = TessBaseAPICreate() else { throw failure }
        defer { TessBaseAPIDelete(api) }
        guard TessBaseAPIInit3(api, models.path, "eng+rus") == 0 else { throw failure }
        TessBaseAPISetPageSegMode(api, PSM_AUTO)
        let w = image.width, h = image.height
        guard let gray = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w,
                                   space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue),
              let pixels = gray.data else { throw failure }
        let bounds = CGRect(x: 0, y: 0, width: w, height: h)
        gray.setFillColor(gray: 1, alpha: 1)
        gray.fill(bounds)
        gray.draw(image, in: bounds)
        TessBaseAPISetImage(api, pixels.assumingMemoryBound(to: UInt8.self), Int32(w), Int32(h), 1, Int32(w))
        guard TessBaseAPIRecognize(api, nil) == 0 else { throw failure }
        guard let it = TessBaseAPIGetIterator(api) else { return .empty }
        defer { TessResultIteratorDelete(it) }
        let page = TessResultIteratorGetPageIteratorConst(it)
        var lines: [OcrLine] = [], words: [OcrWord] = []
        func finishLine() {
            if !words.isEmpty { lines.append(OcrLine(words: words, text: words.map(\.text).joined(separator: " "))) }
            words.removeAll(keepingCapacity: true)
        }
        repeat {
            if TessPageIteratorIsAtBeginningOf(page, RIL_TEXTLINE) != 0 { finishLine() }
            guard let text = TessResultIteratorGetUTF8Text(it, RIL_WORD) else { continue }
            defer { TessDeleteText(text) }
            let value = String(cString: text).trimmingCharacters(in: .whitespacesAndNewlines)
            var l: Int32 = 0, t: Int32 = 0, r: Int32 = 0, b: Int32 = 0
            if !value.isEmpty, TessPageIteratorBoundingBox(page, RIL_WORD, &l, &t, &r, &b) != 0, r > l, b > t {
                words.append(OcrWord(text: value, box: CGRect(x: Int(l), y: Int(t), width: Int(r - l), height: Int(b - t))))
            }
        } while TessResultIteratorNext(it, RIL_WORD) != 0
        finishLine()
        return OcrLayout(lines)
    }
}
