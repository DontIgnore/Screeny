using System.Windows.Input;
using Screeny.Overlay;
using Screeny.Settings;

namespace Screeny.Tests.Overlay;

public class QuickCopyTests
{
    [Theory]
    [InlineData(QuickCopyButton.Right, MouseButton.Left, SelectionIntent.Edit)]
    [InlineData(QuickCopyButton.Right, MouseButton.Right, SelectionIntent.Copy)]
    [InlineData(QuickCopyButton.Right, MouseButton.XButton1, SelectionIntent.None)]
    [InlineData(QuickCopyButton.Left, MouseButton.Left, SelectionIntent.Copy)]
    [InlineData(QuickCopyButton.Left, MouseButton.Right, SelectionIntent.Edit)]
    [InlineData(QuickCopyButton.Mouse4, MouseButton.Left, SelectionIntent.Edit)]
    [InlineData(QuickCopyButton.Mouse4, MouseButton.XButton1, SelectionIntent.Copy)]
    [InlineData(QuickCopyButton.Mouse4, MouseButton.XButton2, SelectionIntent.None)]
    [InlineData(QuickCopyButton.Mouse5, MouseButton.XButton2, SelectionIntent.Copy)]
    [InlineData(QuickCopyButton.Mouse5, MouseButton.Right, SelectionIntent.None)]
    [InlineData(QuickCopyButton.Off, MouseButton.Left, SelectionIntent.Edit)]
    [InlineData(QuickCopyButton.Off, MouseButton.Right, SelectionIntent.None)]
    public void ButtonMeaning(QuickCopyButton setting, MouseButton button, SelectionIntent expected)
        => Assert.Equal(expected, QuickCopyRules.IntentOf(button, setting));

    [Fact]
    public void EditingIsReachableWithAnySetting()
    {
        foreach (var setting in Enum.GetValues<QuickCopyButton>())
            Assert.Contains(new[] { MouseButton.Left, MouseButton.Right }, b => QuickCopyRules.IntentOf(b, setting) == SelectionIntent.Edit);
    }

    [Theory]
    [InlineData(MouseButton.Right, false, 300, 200, 1.0, true)]  // click
    [InlineData(MouseButton.Right, true, 300, 200, 1.0, false)]
    [InlineData(MouseButton.Right, true, 5, 4, 1.0, true)]       // shaky click
    [InlineData(MouseButton.Right, true, 12, 12, 2.0, true)]     // the same on a 200% monitor
    [InlineData(MouseButton.Left, false, 0, 0, 1.0, false)]      // left click takes the window
    [InlineData(MouseButton.XButton1, false, 0, 0, 1.0, false)]
    public void RightClickStepsBack(MouseButton button, bool dragged, int w, int h, double dpi, bool expected)
        => Assert.Equal(expected, QuickCopyRules.IsStepBack(button, dragged, new PixelRect(10, 10, w, h), dpi));

    [Fact]
    public void UnknownButtonFallsBackToRight()
        => Assert.Equal(QuickCopyButton.Right, new AppSettings { QuickCopyButton = (QuickCopyButton)42 }.Normalize().QuickCopyButton);
}
