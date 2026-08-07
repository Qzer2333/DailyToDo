using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DailyToDo.ViewModels;

namespace DailyToDo;

public partial class WidgetWindow : Window
{
    private const double EdgeMargin = 8;
    private const double MinExpandedWidth = 240;
    private const double MinExpandedHeight = 120;

    private ResizeEdge _resizeEdge = ResizeEdge.None;
    private bool _resizing;
    private double _startLeft, _startTop, _startWidth, _startHeight;
    private Point _startPoint;
    private bool _pinned = true;

    public WidgetWindow()
    {
        InitializeComponent();
    }

    private TodayViewModel? Vm => DataContext as TodayViewModel;

    private enum ResizeEdge { None, Left, Right, Top, Bottom }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        PositionTopRight();
        MaxHeight = SystemParameters.WorkArea.Height - 20;
        Topmost = _pinned;
        PinIcon.Fill = (Brush)FindResource(_pinned ? "AccentBrush" : "TextSecondary");
    }

    private void PositionTopRight()
    {
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - ActualWidth - EdgeMargin;
        Top = wa.Top + EdgeMargin;
    }

    private void SnapToEdge()
    {
        var wa = SystemParameters.WorkArea;
        if (Math.Abs(Left + ActualWidth - wa.Right) < Math.Abs(Left - wa.Left))
            Left = wa.Right - ActualWidth - EdgeMargin;
        else
            Left = wa.Left + EdgeMargin;
        if (Math.Abs(Top + ActualHeight - wa.Bottom) < Math.Abs(Top - wa.Top))
            Top = wa.Bottom - ActualHeight - EdgeMargin;
        else
            Top = wa.Top + EdgeMargin;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is System.Windows.Controls.Primitives.ButtonBase) return;
        try { DragMove(); } catch { /* released before drag started */ }
        SnapToEdge();
    }

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        _pinned = !_pinned;
        Topmost = _pinned;
        PinIcon.Fill = (Brush)FindResource(_pinned ? "AccentBrush" : "TextSecondary");
    }

    private void RestoreMain_Click(object sender, RoutedEventArgs e) =>
        (Application.Current as App)?.ShowMainWindow();

    // ---------- completion strike animation (mirrors the web UI) ----------

    private void RowCheck_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox cb || cb.DataContext is not TaskRowViewModel row || cb.IsChecked != true) return;

        var container = FindAncestor<ContentPresenter>(cb);
        var line = container?.FindName("StrikeLine") as FrameworkElement;
        var scale = container?.FindName("StrikeScale") as ScaleTransform;
        var title = container?.FindName("RowTitle") as TextBlock;
        var root = container?.FindName("RowRoot") as FrameworkElement;

        if (line == null || scale == null)
        {
            row.IsCompleted = true; // fallback: instant
            return;
        }

        if (title != null) title.Foreground = (Brush)FindResource("CompletedBrush");
        line.Opacity = 1;

        var strike = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(450))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        strike.Completed += (_, _) =>
        {
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            fade.Completed += (_, _) => row.IsCompleted = true;
            (root ?? (FrameworkElement)cb).BeginAnimation(OpacityProperty, fade);
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, strike);
    }

    // ---------- manual resize (transparent windows can't use native resizing) ----------

    private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_resizeEdge == ResizeEdge.None) return;
        _resizing = true;
        SizeToContent = SizeToContent.Manual;
        MaxHeight = SystemParameters.WorkArea.Height - 20;
        ListScroll.MaxHeight = double.PositiveInfinity;
        _startLeft = Left; _startTop = Top; _startWidth = Width; _startHeight = Height;
        _startPoint = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
    }

    private void Window_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_resizing)
        {
            var p = e.GetPosition(this);
            var dx = p.X - _startPoint.X;
            var dy = p.Y - _startPoint.Y;
            var w = _startWidth;
            var h = _startHeight;
            var l = _startLeft;
            var t = _startTop;

            if (_resizeEdge is ResizeEdge.Right or ResizeEdge.Left)
            {
                w = _resizeEdge == ResizeEdge.Right
                    ? Math.Max(MinExpandedWidth, _startWidth + dx)
                    : Math.Max(MinExpandedWidth, _startWidth - dx);
                if (_resizeEdge == ResizeEdge.Left) l = _startLeft + (_startWidth - w);
            }
            if (_resizeEdge is ResizeEdge.Top or ResizeEdge.Bottom)
            {
                h = _resizeEdge == ResizeEdge.Bottom
                    ? Math.Max(MinExpandedHeight, _startHeight + dy)
                    : Math.Max(MinExpandedHeight, _startHeight - dy);
                if (_resizeEdge == ResizeEdge.Top) t = _startTop + (_startHeight - h);
            }

            Width = w; Height = h; Left = l; Top = t;
            e.Handled = true;
            return;
        }

        var pos = e.GetPosition(this);
        const double zone = 6;
        var edge = ResizeEdge.None;
        if (pos.X <= zone) edge = ResizeEdge.Left;
        else if (pos.X >= ActualWidth - zone) edge = ResizeEdge.Right;
        else if (pos.Y <= zone) edge = ResizeEdge.Top;
        else if (pos.Y >= ActualHeight - zone) edge = ResizeEdge.Bottom;
        _resizeEdge = edge;

        Cursor = edge switch
        {
            ResizeEdge.Left or ResizeEdge.Right => Cursors.SizeWE,
            ResizeEdge.Top or ResizeEdge.Bottom => Cursors.SizeNS,
            _ => Cursors.Arrow
        };
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_resizing) return;
        _resizing = false;
        ReleaseMouseCapture();
        e.Handled = true;
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match) return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}


