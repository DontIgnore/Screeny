using System.Net.Http;
using System.Security.Cryptography;

namespace Screeny.Ocr.Tesseract;

internal sealed class TesseractModels(string folder, bool dev, string? localSource)
{
    private static readonly Uri ModelBase = new(
        "https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/87416418657359cb625c412a48b6e1d6d41c29bd/");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };
    private static readonly (string Name, int Size, string Sha256)[] Models =
    [
        ("eng.traineddata", 4_113_088, "7d4322bd2a7749724879683fc3912cb542f19906c83bcc1a52132556427170b2"),
        ("rus.traineddata", 3_861_738, "e16e5e036cce1d9ec2b00063cf8b54472625b9e14d893a169e2b0dedeb4df225"),
    ];

    internal string Folder { get; } = folder;
    internal bool CanDownload => !dev || localSource is not null;

    internal bool ArePresent => Models.All(model => File.Exists(Path.Combine(Folder, model.Name)));

    internal async Task VerifyInstalledAsync()
    {
        foreach (var model in Models)
        {
            var path = Path.Combine(Folder, model.Name);
            if (!await MatchesAsync(path, model.Size, model.Sha256, CancellationToken.None).ConfigureAwait(false))
                throw new InvalidDataException($"Invalid Tesseract model: {model.Name}.");
        }
    }

    internal async Task PrepareAsync(CancellationToken ct)
    {
        foreach (var model in Models)
        {
            ct.ThrowIfCancellationRequested();
            var path = Path.Combine(Folder, model.Name);
            if (File.Exists(path) && await MatchesAsync(path, model.Size, model.Sha256, ct).ConfigureAwait(false))
                continue;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            await using var source = dev
                ? File.OpenRead(Path.Combine(localSource ?? throw new InvalidOperationException("No local model source."), model.Name))
                : await Http.GetStreamAsync(new Uri(ModelBase, model.Name), timeout.Token).ConfigureAwait(false);
            // Read at most one byte beyond the pinned size, even if the source supplies no content length.
            var data = new byte[model.Size + 1];
            int length = await source.ReadAtLeastAsync(data, data.Length, throwOnEndOfStream: false, timeout.Token)
                .ConfigureAwait(false);
            if (length != model.Size || !HasHash(SHA256.HashData(data.AsSpan(0, length)), model.Sha256))
                throw new InvalidDataException($"Invalid Tesseract model: {model.Name}.");

            Directory.CreateDirectory(Folder);
            var temp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                await File.WriteAllBytesAsync(temp, data.AsMemory(0, length), ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                File.Move(temp, path, overwrite: true);
            }
            finally { File.Delete(temp); }
        }
    }

    private static async Task<bool> MatchesAsync(string path, int size, string sha256, CancellationToken ct)
    {
        await using var file = File.OpenRead(path);
        return file.Length == size && HasHash(await SHA256.HashDataAsync(file, ct).ConfigureAwait(false), sha256);
    }

    private static bool HasHash(byte[] hash, string expected)
        => Convert.ToHexString(hash).Equals(expected, StringComparison.OrdinalIgnoreCase);
}
