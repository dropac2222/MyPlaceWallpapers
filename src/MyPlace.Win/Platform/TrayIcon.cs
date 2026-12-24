using System;
using MyPlace.Core.Localization;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace MyPlace.Win.Platform;

/// <summary>
/// Значок в трее: щелчок — быстрое управление, двойной щелчок — главное окно, правый щелчок — меню.
/// Через него же показываются уведомления.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly IntPtr _hIcon;
    private readonly WinForms.Timer _click;

    public TrayIcon(Action open, Action quick, Action next, Action togglePause, Func<bool> isPaused, Action exit)
    {
        using var bitmap = DrawIcon();
        _hIcon = bitmap.GetHicon();

        var menu = new WinForms.ContextMenuStrip();
        var openItem = menu.Items.Add("", null, (_, _) => open());
        var quickItem = menu.Items.Add("", null, (_, _) => quick());
        var nextItem = menu.Items.Add("", null, (_, _) => next());
        var pauseItem = new WinForms.ToolStripMenuItem();
        pauseItem.Click += (_, _) => togglePause();
        menu.Items.Add(pauseItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        var exitItem = menu.Items.Add("", null, (_, _) => exit());
        menu.Opening += (_, _) =>
        {
            openItem.Text = L.T("Открыть MyPlace Wallpapers");
            quickItem.Text = L.T("Быстрое управление");
            nextItem.Text = L.T("Следующие обои");
            pauseItem.Text = L.T("Автоматическая смена на паузе");
            pauseItem.Checked = isPaused();
            exitItem.Text = L.T("Выход");
        };

        _icon = new WinForms.NotifyIcon
        {
            Icon = Drawing.Icon.FromHandle(_hIcon),
            Text = "MyPlace Wallpapers",
            ContextMenuStrip = menu,
            Visible = true,
        };
        // Ждём, не окажется ли щелчок двойным.
        _click = new WinForms.Timer { Interval = WinForms.SystemInformation.DoubleClickTime };
        _click.Tick += (_, _) => { _click.Stop(); quick(); };
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) _click.Start(); };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != WinForms.MouseButtons.Left) return;
            _click.Stop();
            open();
        };
    }

    public void Notify(string text)
    {
        _icon.BalloonTipTitle = "MyPlace Wallpapers";
        _icon.BalloonTipText = text.Length > 250 ? text[..250] : text;
        _icon.ShowBalloonTip(5000);
    }

    private static Drawing.Bitmap DrawIcon()
    {
        var bitmap = new Drawing.Bitmap(32, 32);
        using var g = Drawing.Graphics.FromImage(bitmap);
        g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Drawing.Color.Transparent);
        using var back = new Drawing.SolidBrush(Drawing.Color.FromArgb(108, 140, 255));
        g.FillEllipse(back, 1, 1, 30, 30);
        using var white = new Drawing.SolidBrush(Drawing.Color.White);
        g.FillEllipse(white, 10, 7, 12, 12); // «булавка» места
        g.FillPolygon(white, new[] { new Drawing.Point(10, 15), new Drawing.Point(22, 15), new Drawing.Point(16, 26) });
        g.FillEllipse(back, 13, 10, 6, 6);
        return bitmap;
    }

    public void Dispose()
    {
        _click.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        NativeMethods.DestroyIcon(_hIcon);
    }
}
