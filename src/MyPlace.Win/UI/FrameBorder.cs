using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MyPlace.Win.UI;

/// <summary>
/// Рамка карточки. В стиле Lightning Frame по краю рисуется неровная «электрическая» линия.
/// Рисунок статичный (без анимации) и не заходит на содержимое.
/// </summary>
public sealed class FrameBorder : Border
{
    public FrameBorder()
    {
        SetResourceReference(BackgroundProperty, "CardBrush");
        SetResourceReference(BorderBrushProperty, "CardLineBrush");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(20);
        Margin = new Thickness(0, 0, 0, 16);
        Loaded += (_, _) => Theme.Changed += InvalidateVisual;
        Unloaded += (_, _) => Theme.Changed -= InvalidateVisual;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!Theme.Lightning || ActualWidth < 40 || ActualHeight < 30) return;
        if (TryFindResource("AccentBrush") is not Brush accent) return;

        var random = new Random((int)ActualWidth * 397 ^ (int)ActualHeight);
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            double w = ActualWidth, h = ActualHeight;
            var corners = new[] { new Point(4, 4), new Point(w - 4, 4), new Point(w - 4, h - 4), new Point(4, h - 4) };
            context.BeginFigure(corners[0], false, true);
            for (int side = 0; side < 4; side++)
            {
                Point a = corners[side], b = corners[(side + 1) % 4];
                var along = b - a;
                double length = along.Length;
                along.Normalize();
                var across = new Vector(-along.Y, along.X);
                for (double d = 9 + random.NextDouble() * 9; d < length - 6; d += 7 + random.NextDouble() * 14)
                    context.LineTo(a + along * d + across * (random.NextDouble() * 7 - 3.5), true, false);
                context.LineTo(b, true, false);
            }
        }
        geometry.Freeze();

        var glow = accent.Clone();
        glow.Opacity = 0.22;
        dc.DrawGeometry(null, new Pen(glow, 5), geometry);
        dc.DrawGeometry(null, new Pen(accent, 1.3), geometry);
    }
}
