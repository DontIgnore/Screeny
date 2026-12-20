using System.Windows;
using System.Windows.Media;
using Screeny.Themes;

namespace Screeny.Overlay;

/// <summary>
/// Dimming with “hole” under selection, window highlight under cursor, selection border and handles.
/// Drawn in screenshot pixels (inside PixelCanvas), so 1 unit = 1 device pixel.
/// </summary>
public sealed class DimLayer : FrameworkElement
{
    private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)));
    private static readonly Color Ink = Color.FromRgb(0x29, 0x25, 0x24); // dark with white: visible on any screenshot
    public bool SolidOutline { get; set; }
    private static readonly Pen SolidPen = Freeze(new Pen(Brushes.White, 3));
    private static readonly Pen BorderPen = Freeze(new Pen(Brushes.White, 1));
    private static readonly Pen BorderDashPen = Freeze(new Pen(new SolidColorBrush(Ink), 1) { DashStyle = new DashStyle([4, 4], 0) });
    private static readonly Pen HandlePen = Freeze(new Pen(new SolidColorBrush(Ink), 1));

    // Accent may differ between screenshots (Windows accent), and the overlay is new for each one.
    private readonly Brush _hintFill = Freeze(new SolidColorBrush(Color.FromArgb(0x1A, AccentManager.Hint.R, AccentManager.Hint.G, AccentManager.Hint.B)));
    private readonly Pen _hintPen = Freeze(new Pen(new SolidColorBrush(AccentManager.Hint), 2));

    private PixelRect? _hole, _hint;
    private bool _showHandles;
    private double _dpiScale = 1.0;

    public DimLayer() => IsHitTestVisible = false;

    public PixelRect? Hole { get => _hole; set { if (_hole == value) return; _hole = value; InvalidateVisual(); } }
    public PixelRect? Hint { get => _hint; set { if (_hint == value) return; _hint = value; InvalidateVisual(); } }
    public bool ShowHandles { get => _showHandles; set { if (_showHandles == value) return; _showHandles = value; InvalidateVisual(); } }
    public double DpiScale { get => _dpiScale; set { if (_dpiScale == value) return; _dpiScale = value; InvalidateVisual(); } }

    protected override void OnRender(DrawingContext dc)
    {
        var full = new Rect(0, 0, ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height);
        if (_hole is { IsEmpty: false } hole)
        {
            DrawDimAround(dc, full, hole.ToRect());
            // Keep the entire stroke outside the captured pixels.
            var pen = SolidOutline ? SolidPen : BorderPen;
            var border = hole.ToRect();
            border.Inflate(pen.Thickness / 2, pen.Thickness / 2);
            dc.DrawRectangle(null, pen, border);
            if (!SolidOutline) dc.DrawRectangle(null, BorderDashPen, border);
            if (_showHandles) DrawHandles(dc, hole);
        }
        else
        {
            dc.DrawRectangle(DimBrush, null, full);
        }

        if (_hint is { IsEmpty: false } hint)
            dc.DrawRectangle(_hintFill, _hintPen, new Rect(hint.X + 1, hint.Y + 1, Math.Max(0, hint.Width - 2), Math.Max(0, hint.Height - 2)));
    }

    /// <summary>Dimming by four rectangles around hole (top, bottom, left, right) — without CombinedGeometry.</summary>
    private static void DrawDimAround(DrawingContext dc, Rect full, Rect hole)
    {
        hole.Intersect(full);
        if (hole.IsEmpty) { dc.DrawRectangle(DimBrush, null, full); return; }
        DrawIfAny(dc, full.Left, full.Top, full.Width, hole.Top - full.Top);              // top
        DrawIfAny(dc, full.Left, hole.Bottom, full.Width, full.Bottom - hole.Bottom);     // bottom
        DrawIfAny(dc, full.Left, hole.Top, hole.Left - full.Left, hole.Height);           // left
        DrawIfAny(dc, hole.Right, hole.Top, full.Right - hole.Right, hole.Height);        // right
    }

    private static void DrawIfAny(DrawingContext dc, double x, double y, double w, double h)
    {
        if (w > 0 && h > 0) dc.DrawRectangle(DimBrush, null, new Rect(x, y, w, h));
    }

    private void DrawHandles(DrawingContext dc, PixelRect r)
    {
        double s = Math.Round(7 * _dpiScale), h = s / 2;
        double cx = r.X + r.Width / 2.0, cy = r.Y + r.Height / 2.0;
        DrawHandle(dc, r.X, r.Y, s, h); DrawHandle(dc, cx, r.Y, s, h); DrawHandle(dc, r.Right, r.Y, s, h);
        DrawHandle(dc, r.Right, cy, s, h); DrawHandle(dc, r.Right, r.Bottom, s, h); DrawHandle(dc, cx, r.Bottom, s, h);
        DrawHandle(dc, r.X, r.Bottom, s, h); DrawHandle(dc, r.X, cy, s, h);
    }

    private static void DrawHandle(DrawingContext dc, double x, double y, double s, double h)
        => dc.DrawRectangle(Brushes.White, HandlePen, new Rect(Math.Round(x - h) + 0.5, Math.Round(y - h) + 0.5, s, s));

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }
}
