using Screeny.Settings;

namespace Screeny.Ocr;

public enum OcrEngineChoice
{
    Windows,
    Paddle,
    Tesseract,
}

public static class OcrEngineChoiceExtensions
{
    public static OcrEngineChoice SelectedOcrEngine(this AppSettings settings)
        => settings.TesseractOcr ? OcrEngineChoice.Tesseract
            : settings.PreciseOcr ? OcrEngineChoice.Paddle : OcrEngineChoice.Windows;

    public static void SelectOcrEngine(this AppSettings settings, OcrEngineChoice choice)
    {
        settings.PreciseOcr = choice == OcrEngineChoice.Paddle;
        settings.TesseractOcr = choice == OcrEngineChoice.Tesseract;
    }
}
