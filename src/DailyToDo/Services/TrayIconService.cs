using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DailyToDo.Services;

public static class IconUtil
{
    /// <summary>Loads the embedded letter-D icon; falls back to a runtime-drawn icon.</summary>
    public static Icon LoadAppIcon()
    {
        try
        {
            var stream = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/app.ico"))?.Stream;
            if (stream != null) return new Icon(stream);
        }
        catch { /* fall through to runtime icon */ }
        return CreateAppIcon();
    }

    public static Icon CreateAppIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = new GraphicsPath();
            const int r = 9;
            path.AddArc(1, 1, r * 2, r * 2, 180, 90);
            path.AddArc(32 - r * 2 - 1, 1, r * 2, r * 2, 270, 90);
            path.AddArc(32 - r * 2 - 1, 32 - r * 2 - 1, r * 2, r * 2, 0, 90);
            path.AddArc(1, 32 - r * 2 - 1, r * 2, r * 2, 90, 90);
            path.CloseFigure();

            using var bg = new SolidBrush(Color.FromArgb(91, 124, 250));
            g.FillPath(bg, path);

            using var pen = new Pen(Color.White, 3.2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(pen, new[] { new PointF(7, 17), new PointF(14, 24), new PointF(26, 9) });
        }

        var hIcon = bmp.GetHicon();
        using (var temp = Icon.FromHandle(hIcon))
        {
            var clone = (Icon)temp.Clone();
            DestroyIcon(hIcon);
            return clone;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}

/// <summary>System tray icon with an open/exit menu.</summary>
public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Action _openMain;
    private readonly Action _exit;

    public TrayIconService(Action openMain, Action exit)
    {
        _openMain = openMain;
        _exit = exit;

        _icon = new NotifyIcon
        {
            Text = "DailyToDo 每日任务",
            Icon = IconUtil.LoadAppIcon(),
            Visible = false
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("打开主界面", null, (_, _) => _openMain());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => _exit());
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) _openMain();
        };
    }

    public void Show() => _icon.Visible = true;

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}

