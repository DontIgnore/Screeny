using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Screeny.Localization;
using Screeny.Logging;
using Screeny.Ocr;
using Screeny.Ocr.Tesseract;

namespace Screeny.Settings;

internal sealed class OcrEnginePanel
{
    private readonly ComboBox _picker = new() { MinWidth = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly TesseractModels _models;
    private readonly PreciseOcrPanel? _paddle;
    private string? _statusKey;

    internal StackPanel Root { get; } = new() { Margin = new Thickness(28, 12, 0, 0) };
    internal OcrEngineChoice Selected => _picker.SelectedItem is ComboBoxItem { Tag: OcrEngineChoice choice }
        ? choice : OcrEngineChoice.Windows;

    internal OcrEnginePanel(OcrEngineChoice selected, TesseractModels models, PreciseOcrPanel? paddle)
    {
        _models = models;
        _paddle = paddle;
        var title = new TextBlock();
        Loc.Bind(title, TextBlock.TextProperty, "OcrEngine.Label");
        title.SetResourceReference(FrameworkElement.StyleProperty, "Body");
        Loc.Bind(_picker, AutomationProperties.NameProperty, "OcrEngine.Label");
        AutomationProperties.SetAutomationId(_picker, "OcrEngine");
        _status.SetResourceReference(FrameworkElement.StyleProperty, "Caption");
        Add(OcrEngineChoice.Windows, "OcrEngine.Windows");
        Add(OcrEngineChoice.Paddle, "OcrEngine.Paddle");
        _picker.Items.Add(new ComboBoxItem { Tag = OcrEngineChoice.Tesseract, Content = "Tesseract" });
        Root.Children.Add(title);
        Root.Children.Add(_picker);
        Root.Children.Add(_status);
        if (paddle is not null) Root.Children.Add(paddle.Root);

        _picker.SelectionChanged += (_, _) => { _statusKey = null; Refresh(); };
        Select(selected);
    }

    internal void Select(OcrEngineChoice choice)
        => _picker.SelectedItem = _picker.Items.OfType<ComboBoxItem>().First(item => Equals(item.Tag, choice));

    internal async Task<bool> PrepareAsync(CancellationToken ct)
    {
        SetStatus("OcrEngine.Preparing");
        try
        {
            await Task.Run(() =>
            {
                TesseractOcr.CheckRuntime();
                return _models.PrepareAsync(ct);
            }, ct);
            SetStatus(null);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return false; }
        catch (Exception ex)
        {
            Log.Error("Tesseract preparation failed", ex);
            SetStatus(ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException
                ? "OcrEngine.RuntimeUnavailable" : "OcrEngine.DownloadFailed");
            return false;
        }
    }

    internal void RefreshLanguage()
    {
        _paddle?.Refresh();
        Refresh();
    }

    internal void Refresh()
    {
        _status.Visibility = Selected == OcrEngineChoice.Tesseract ? Visibility.Visible : Visibility.Collapsed;
        if (Selected == OcrEngineChoice.Tesseract)
        {
            var key = _statusKey ?? (_models.ArePresent ? "OcrEngine.Offline"
                : _models.CanDownload ? "OcrEngine.DownloadHint" : "OcrEngine.LocalSourceRequired");
            _status.Text = Loc.T(key);
        }
        if (_paddle is not null)
            _paddle.Root.Visibility = Selected == OcrEngineChoice.Paddle || _paddle.RemovalPending
                ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Add(OcrEngineChoice choice, string key)
    {
        var item = new ComboBoxItem { Tag = choice };
        Loc.Bind(item, ContentControl.ContentProperty, key);
        _picker.Items.Add(item);
    }

    private void SetStatus(string? key)
    {
        _statusKey = key;
        Refresh();
    }
}
