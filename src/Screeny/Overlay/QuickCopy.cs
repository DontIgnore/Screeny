using System.Windows.Input;

namespace Screeny.Overlay;

/// <summary>Mouse button that selects an area and copies it right away, without the panel.</summary>
public enum QuickCopyButton { Right, Left, Mouse4, Mouse5, Off }

/// <summary>What releasing the mouse after selecting an area does.</summary>
public enum SelectionIntent { None, Edit, Copy }

public static class QuickCopyRules
{
    /// <summary>
    /// What a drag with <paramref name="button"/> means. With quick copy on the left button the right one opens the panel,
    /// so editing always stays reachable.
    /// </summary>
    public static SelectionIntent IntentOf(MouseButton button, QuickCopyButton quick) => (button, quick) switch
    {
        (MouseButton.Left, QuickCopyButton.Left) => SelectionIntent.Copy,
        (MouseButton.Left, _) => SelectionIntent.Edit,
        (MouseButton.Right, QuickCopyButton.Right) => SelectionIntent.Copy,
        (MouseButton.Right, QuickCopyButton.Left) => SelectionIntent.Edit,
        (MouseButton.XButton1, QuickCopyButton.Mouse4) => SelectionIntent.Copy,
        (MouseButton.XButton2, QuickCopyButton.Mouse5) => SelectionIntent.Copy,
        _ => SelectionIntent.None,
    };

    /// <summary>
    /// Right button without a real drag steps back, as it always did. A hand that shakes during the click must not replace
    /// the clipboard with a few pixels, so a very thin area counts as a click too.
    /// </summary>
    public static bool IsStepBack(MouseButton button, bool dragged, PixelRect area, double dpiScale)
        => button == MouseButton.Right && (!dragged || Math.Min(area.Width, area.Height) < 8 * dpiScale);
}
