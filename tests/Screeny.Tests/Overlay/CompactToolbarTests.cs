using System.Windows;
using System.Windows.Input;
using Screeny.Editing;
using System.Windows.Controls.Primitives;
using Screeny.Overlay;
using Screeny.Overlay.Tools;
using Screeny.Settings;

namespace Screeny.Tests.Overlay;

[Collection(WpfControls.Name)]
public class CompactToolbarTests
{
    private static void Sta(Action body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error is not null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static ToolbarControl Create(bool compact)
    {
        var toolbar = new ToolbarControl();
        toolbar.ApplyFeatures(new AppSettings { CompactToolbar = compact });
        toolbar.SetActiveTool(ToolKind.Select);
        return toolbar;
    }

    private static ToolKind[] Tools(ToolbarControl t)
        => ToolbarControl.Tools.Select(x => x.Kind).Where(k => t.ToolButton(k).Visibility == Visibility.Visible).ToArray();

    private static bool Shown(ToolbarControl t, string name) => ((UIElement)t.FindName(name)).Visibility == Visibility.Visible;

    private static void Click(ToolbarControl t, string name) => Click((ButtonBase)t.FindName(name));
    private static void Click(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    [Theory]
    [InlineData("AAELWDHTNPFM")]
    [InlineData("BReLWDHTNPFM")]
    [InlineData("A")]
    [InlineData(null)]
    public void InvalidLettersRestoreDefaults(string? letters)
    {
        var settings = new AppSettings { ToolLetters = letters! }.Normalize();
        Assert.Equal(AppSettings.DefaultToolLetters, settings.ToolLetters);
    }

    [Fact]
    public void BlurCanReplacePixelateWithoutRemovingIt() => Sta(() =>
    {
        var t = Create(true);
        t.ApplyFeatures(new AppSettings { CompactToolbar = true, CompactBlur = true });
        Assert.Contains(ToolKind.Blur, Tools(t));
        Assert.DoesNotContain(ToolKind.Pixelate, Tools(t));
        Click(t, "MoreButton");
        Assert.Equal(ToolbarControl.Tools.Length, Tools(t).Length);
    });

    [Fact]
    public void LetterKeysAreOptionalAndKeepNumericBindings()
    {
        const string letters = AppSettings.DefaultToolLetters;
        Assert.Equal(ToolbarControl.Tools.Length, letters.Length);
        Assert.Null(AnnotationEditor.ToolForKey(Key.A));
        Assert.Equal(ToolKind.Select, AnnotationEditor.ToolForKey(Key.A, letters));
        Assert.Equal(ToolKind.Pen, AnnotationEditor.ToolForKey(Key.D, letters));
        Assert.Equal(ToolKind.Text, AnnotationEditor.ToolForKey(Key.T, letters));
        Assert.Equal(ToolKind.Rect, AnnotationEditor.ToolForKey(Key.A, "RAELWDHTNPFM"));
        Assert.Equal(ToolKind.Select, AnnotationEditor.ToolForKey(Key.D1, letters));
    }

    [Fact]
    public void Full_ShowsEverythingAndNoCompactButtons() => Sta(() =>
    {
        var t = Create(compact: false);
        Assert.Equal(ToolbarControl.Tools.Length, Tools(t).Length);
        Assert.False(Shown(t, "MoreButton"));
        Assert.False(Shown(t, "ColorToggle"));
        foreach (var name in new[] { "ColorPanel", "ThicknessBox", "RedoButton", "PinButton", "OcrButton", "BeautifyButton", "CancelButton", "CopyLabel" })
            Assert.True(Shown(t, name), name);
    });

    [Fact]
    public void Compact_ShowsCommonToolsAndExpands() => Sta(() =>
    {
        var t = Create(compact: true);
        Assert.Equal(ToolbarControl.CompactTools, Tools(t));
        foreach (var name in new[] { "ColorPanel", "ThicknessBox", "PipetteButton", "RedoButton", "PinButton", "OcrButton", "BeautifyButton", "CancelButton", "CopyLabel" })
            Assert.False(Shown(t, name), name);
        foreach (var name in new[] { "MoreButton", "ColorToggle", "UndoButton", "CopyButton" }) Assert.True(Shown(t, name), name);

        int changes = 0;
        t.LayoutChanged += () => changes++;
        Click(t, "ColorToggle");
        Assert.True(Shown(t, "ColorPanel"));
        Assert.True(Shown(t, "ThicknessBox"));

        Click(t, "MoreButton");
        Assert.Equal(ToolbarControl.Tools.Length, Tools(t).Length);
        Assert.False(Shown(t, "ColorToggle"));
        Click(t, "MoreButton");
        Assert.Equal(ToolbarControl.CompactTools, Tools(t));
        Assert.False(Shown(t, "ColorPanel"));
        Assert.Equal(3, changes);
    });

    [Fact]
    public void Compact_ShowsWhatIsSwitchedOn() => Sta(() =>
    {
        var t = Create(compact: true);
        t.SetActiveTool(ToolKind.Blur); // by key
        Assert.Contains(ToolKind.Blur, Tools(t));
        t.SetPipette(true);
        Assert.True(Shown(t, "PipetteButton"));
        t.SetPipette(false);
        Assert.False(Shown(t, "PipetteButton"));
        t.SetBeautify(true);
        Assert.True(Shown(t, "BeautifyButton"));
        t.SetTextMode(true);
        Assert.True(Shown(t, "OcrButton"));
        Assert.True(Shown(t, "CopyLabel"));

        t.SetActiveTool(ToolKind.Select);
        t.SetBeautify(false);
        t.SetTextMode(false);
        Assert.Equal(ToolbarControl.CompactTools, Tools(t));
        Assert.False(Shown(t, "BeautifyButton"));
        Assert.False(Shown(t, "OcrButton"));
    });

    [Fact]
    public void Compact_ClickOnActiveToolPutsItAway() => Sta(() =>
    {
        var t = Create(compact: true);
        ToolKind? changed = null;
        t.ToolChanged += k => changed = k;
        Click(t.ToolButton(ToolKind.Arrow));
        Assert.Equal(ToolKind.Arrow, changed);
        Click(t.ToolButton(ToolKind.Arrow));
        Assert.Equal(ToolKind.Select, changed);
    });

    [Fact]
    public void EditorKeepsFullPanel() => Sta(() =>
    {
        var t = new ToolbarControl();
        t.ConfigureForEditor(new AppSettings { CompactToolbar = true });
        Assert.Equal(ToolbarControl.Tools.Length, Tools(t).Length);
        Assert.False(Shown(t, "MoreButton"));
    });
}
