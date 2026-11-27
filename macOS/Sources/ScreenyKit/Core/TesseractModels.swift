import CryptoKit
import Foundation

enum OcrEngine: String, Codable, CaseIterable {
    case vision, tesseract
    var title: String { self == .vision ? "Apple Vision" : "Tesseract" }
}

/// A language file becomes visible to the OCR engine only after its checksum matches the pinned model.
actor TesseractModels {
    static let shared = TesseractModels()
    private static let base = URL(string: "https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/87416418657359cb625c412a48b6e1d6d41c29bd/")!
    private static let models = [
        ("eng.traineddata", 4_113_088, "7d4322bd2a7749724879683fc3912cb542f19906c83bcc1a52132556427170b2"),
        ("rus.traineddata", 3_861_738, "e16e5e036cce1d9ec2b00063cf8b54472625b9e14d893a169e2b0dedeb4df225"),
    ]
    private let directory: URL
    private let installed: [URL]
    private let fetch: @Sendable (URL) async throws -> Data
    private var pending: Task<URL, Error>?

    init(directory: URL = AppSettings.supportFolder.appendingPathComponent("Models/Tesseract"),
         installed: [URL] = ["/opt/homebrew/share/tessdata", "/usr/local/share/tessdata", "/opt/local/share/tessdata"].map { URL(fileURLWithPath: $0) },
         fetch: @escaping @Sendable (URL) async throws -> Data = { url in
             let (data, response) = try await URLSession.shared.data(from: url)
             guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw URLError(.badServerResponse) }
             return data
         }) {
        self.directory = directory
        self.installed = installed
        self.fetch = fetch
    }

    func prepare() async throws -> URL {
        if let pending { return try await pending.value }
        let task = Task { try await installMissingFiles() }
        pending = task
        defer { pending = nil }
        return try await task.value
    }

    private func installMissingFiles() async throws -> URL {
        let fm = FileManager.default
        try fm.createDirectory(at: directory, withIntermediateDirectories: true)
        for (name, size, digest) in Self.models {
            let destination = directory.appendingPathComponent(name)
            func verified(_ data: Data) -> Bool {
                data.count == size && SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined() == digest
            }
            func localData(_ url: URL) -> Data? {
                guard (try? url.resourceValues(forKeys: [.fileSizeKey]).fileSize) == size,
                      let data = try? Data(contentsOf: url, options: .mappedIfSafe), verified(data) else { return nil }
                return data
            }
            if localData(destination) != nil { continue }
            var data: Data?
            for root in installed {
                if let copy = localData(root.appendingPathComponent(name)) { data = copy; break }
            }
            if let data { try data.write(to: destination, options: .atomic) }
            else {
                let downloaded = try await fetch(Self.base.appendingPathComponent(name))
                guard verified(downloaded) else { throw URLError(.cannotDecodeContentData) }
                try downloaded.write(to: destination, options: .atomic)
            }
        }
        return directory
    }
}
