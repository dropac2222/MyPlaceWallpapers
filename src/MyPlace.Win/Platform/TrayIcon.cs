using System;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace MyPlace.Win.Platform;

/// <summary>Простой значок в системном трее: двойной щелчок открывает окно, правый щелчок — меню.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ToolStripMenuItem _pauseItem;
    private readonly IntPtr _hIcon;

    public TrayIcon(Action open, Action next, Action togglePause, Func<bool> isPaused, Action exit)
    {
        using var bitmap = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Drawing.Color.Transparent);
            using var back = new Drawing.SolidBrush(Drawing.Color.FromArgb(108, 140, 255));
            g.FillEllipse(back, 1, 1, 30, 30);
            using var white = new Drawing.SolidBrush(Drawing.Color.White);
            g.FillEllipse(white, 10, 7, 12, 12);                                   // «булавка» места
            g.FillPolygon(white, new[] { new Drawing.Point(10, 15), new Drawing.Point(22, 15), new Drawing.Point(16, 26) });
            using var hole = new Drawing.SolidBrush(Drawing.Color.FromArgb(108, 140, 255));
            g.FillEllipse(hole, 13, 10, 6, 6);
        }
        _hIcon = bitmap.GetHicon();

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Открыть MyPlace Wallpapers", null, (_, _) => open());
        menu.Items.Add("Следующие обои", null, (_, _) => next());
        _pauseItem = new WinForms.ToolStripMenuItem("Автоматическая смена на паузе");
        _pauseItem.Click += (_, _) => togglePause();
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => exit());
        menu.Opening += (_, _) => _pauseItem.Checked = isPaused();

        _icon = new WinForms.NotifyIcon
        {
            Icon = Drawing.Icon.FromHandle(_hIcon),
            Text = "MyPlace Wallpapers",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => open();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        NativeMethods.DestroyIcon(_hIcon);
    }
}
