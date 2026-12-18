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
    [InlineData(MouseButton.Right, SelectionIntent.Copy, false, 2, 1, 1.0, true)]
    [InlineData(MouseButton.Right, SelectionIntent.Copy, true, 5, 4, 1.0, true)]     // shaky click
    [InlineData(MouseButton.Right, SelectionIntent.Copy, true, 12, 12, 2.0, true)]   // the same on a 200% monitor
    [InlineData(MouseButton.Right, SelectionIntent.Copy, true, 600, 3, 2.0, false)]  // thin area is still an area
    [InlineData(MouseButton.Right, SelectionIntent.Edit, true, 5, 4, 1.0, true)]
    [InlineData(MouseButton.Left, SelectionIntent.Copy, true, -5, 4, 1.0, true)]
    [InlineData(MouseButton.XButton1, SelectionIntent.Copy, true, 5, -7, 1.0, true)]
    [InlineData(MouseButton.XButton1, SelectionIntent.Copy, true, 0, -9, 1.0, false)]
    [InlineData(MouseButton.Left, SelectionIntent.Edit, true, 4, 4, 1.0, false)]     // selecting for editing: as before
    public void ClickIsJudgedByPointerTravel(MouseButton button, SelectionIntent intent, bool dragged, int dx, int dy, double dpi, bool expected)
        => Assert.Equal(expected, QuickCopyRules.IsClick(button, intent, dragged, new PixelPoint(100, 100), new PixelPoint(100 + dx, 100 + dy), dpi));

    [Fact]
    public void UnknownButtonFallsBackToRight()
        => Assert.Equal(QuickCopyButton.Right, new AppSettings { QuickCopyButton = (QuickCopyButton)42 }.Normalize().QuickCopyButton);
}
