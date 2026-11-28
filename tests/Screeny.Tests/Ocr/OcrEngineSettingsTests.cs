using Screeny.Ocr;
using Screeny.Settings;

namespace Screeny.Tests.Ocr;

public class OcrEngineSettingsTests
{
    [Fact]
    public void ExistingPaddleOptInSelectsPaddleOcr()
    {
        var settings = new AppSettings { PreciseOcr = true };
        Assert.Equal(OcrEngineChoice.Paddle, settings.SelectedOcrEngine());
    }

    [Theory]
    [InlineData(OcrEngineChoice.Windows, false, false)]
    [InlineData(OcrEngineChoice.Paddle, true, false)]
    [InlineData(OcrEngineChoice.Tesseract, false, true)]
    public void SelectionSetsOneEngine(OcrEngineChoice choice, bool paddle, bool tesseract)
    {
        var settings = new AppSettings { PreciseOcr = true, TesseractOcr = true };
        settings.SelectOcrEngine(choice);
        Assert.Equal(choice, settings.SelectedOcrEngine());
        Assert.Equal(paddle, settings.PreciseOcr);
        Assert.Equal(tesseract, settings.TesseractOcr);
    }
}
