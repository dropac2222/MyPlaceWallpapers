using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MyPlace.Core.Models;
using MyPlace.Win.Platform;

namespace MyPlace.Win;

/// <summary>Цветовые темы. Палитра строится в коде и подставляется первым словарём ресурсов приложения.</summary>
public static class Theme
{
    public static bool Lightning { get; private set; }
    public static bool IsDark { get; private set; } = true;
    public static event Action? Changed;

    // Порядок: фон, меню, карточка, наведение, поле, линия, выделение, текст, приглушённый, акцент, текст на акценте
    private static readonly string[] Keys =
    {
        "BgBrush", "SidebarBrush", "CardBrush", "CardHoverBrush", "InputBrush", "LineBrush",
        "SelectionBrush", "TextBrush", "MutedBrush", "AccentBrush", "AccentTextBrush",
    };

    private static Color Hex(string value) => (Color)ColorConverter.ConvertFromString(value);

    private static Color[] Palette(params string[] colors) => Array.ConvertAll(colors, Hex);

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    public static bool TryParseColor(string? text, out Color color)
    {
        color = Colors.Black;
        text = (text ?? "").Trim();
        if (text.Length != 7 || text[0] != '#') return false;
        for (int i = 1; i < 7; i++)
            if (!Uri.IsHexDigit(text[i])) return false;
        color = Hex(text);
        return true;
    }

    private static Color[] Custom(Color c)
    {
        var black = Colors.Black;
        var white = Colors.White;
        var accent = Luminance(c) < 0.45 ? Mix(c, white, 0.45) : c;
        return new[]
        {
            Mix(c, black, 0.86), Mix(c, black, 0.80), Mix(c, black, 0.72), Mix(c, black, 0.60), Mix(c, black, 0.84),
            Mix(c, black, 0.45), Mix(c, black, 0.50), Hex("#F2F3F5"), Mix(Mix(c, white, 0.55), Hex("#9396A1"), 0.5),
            accent, Luminance(accent) > 0.55 ? Hex("#0B0C0F") : white,
        };
    }

    public static void Apply(AppSettings settings)
    {
        var colors = settings.Theme switch
        {
            "white" => Palette("#F3F4F8", "#FFFFFF", "#FFFFFF", "#E7E9F0", "#F6F7FA", "#CDD0DA", "#DCE4FF", "#1B1D24", "#5F6370", "#3457D5", "#FFFFFF"),
            "blue" => Palette("#0C1424", "#101D35", "#162846", "#203862", "#0F1B31", "#2C4672", "#234C8A", "#EAF1FF", "#9DB1D3", "#4DA3FF", "#04111F"),
            "lilac" => Palette("#18132A", "#201A36", "#292145", "#372D5A", "#1C1731", "#4B3F70", "#4C3B80", "#F2ECFF", "#B3A7D1", "#BBA0FF", "#1A0F35"),
            "fullblack" => Palette("#000000", "#000000", "#000000", "#242424", "#000000", "#6A6A6A", "#3A3A3A", "#FFFFFF", "#C4C4C4", "#FFFFFF", "#000000"),
            "custom" => Custom(TryParseColor(settings.CustomColor, out var c) ? c : Hex("#2F6F5E")),
            _ => Palette("#0E0F12", "#141519", "#1B1C21", "#292B32", "#121317", "#353741", "#2B3458", "#ECEDEF", "#9598A4", "#6C8CFF", "#0B1022"),
        };

        IsDark = Luminance(colors[0]) < 0.5;
        Lightning = settings.LightningFrame;

        var dictionary = new ResourceDictionary();
        for (int i = 0; i < Keys.Length; i++)
            dictionary[Keys[i]] = Frozen(colors[i]);
        dictionary["DangerBrush"] = Frozen(Hex(IsDark ? "#FF8189" : "#B8323D"));
        dictionary["WarnBrush"] = Frozen(Hex(IsDark ? "#E9BC5E" : "#8F5B00"));
        // В чёрных темах карточки отделяются белой линией.
        dictionary["CardLineBrush"] = Frozen(settings.Theme == "fullblack" ? Hex("#6A6A6A") : Colors.Transparent);
        Application.Current.Resources.MergedDictionaries[0] = dictionary;

        foreach (Window window in Application.Current.Windows) StyleTitleBar(window);
        Changed?.Invoke();
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>Тёмный заголовок окна в тёмных темах.</summary>
    public static void StyleTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        int dark = IsDark ? 1 : 0;
        NativeMethods.DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
    }
}
