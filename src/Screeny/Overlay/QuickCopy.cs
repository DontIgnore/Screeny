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
    /// Click or drag, by how far the pointer itself moved from press to release: the area may be thin on purpose or widened
    /// by snapping. Copying replaces the clipboard and closes the overlay, and the right button also steps back, so both
    /// forgive a shaky hand more than selecting for editing does (<paramref name="dragged"/> — its 3 px threshold).
    /// </summary>
    public static bool IsClick(MouseButton button, SelectionIntent intent, bool dragged, PixelPoint from, PixelPoint to, double dpiScale)
    {
        if (!dragged) return true;
        if (button == MouseButton.Left && intent == SelectionIntent.Edit) return false;
        return Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)) < 8 * dpiScale;
    }
}
