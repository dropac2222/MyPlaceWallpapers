using System;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Models;

namespace MyPlace.Win.UI;

/// <summary>Размещает картинку или видео: заполнение, вписывание или растягивание с выбранным положением.</summary>
public sealed class FitPanel : Panel
{
    private Size _source;
    private FitMode _fit;
    private double _x = 0.5, _y = 0.5;

    public FitPanel() => ClipToBounds = true;

    public void Set(Size source, FitMode fit, double x, double y)
    {
        _source = source;
        _fit = fit;
        _x = x;
        _y = y;
        InvalidateArrange();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren) child.Measure(availableSize);
        return new Size(
            double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var rect = new Rect(finalSize);
        if (_fit != FitMode.Stretch && _source.Width > 0 && _source.Height > 0)
        {
            double sx = finalSize.Width / _source.Width, sy = finalSize.Height / _source.Height;
            double scale = _fit == FitMode.Fill ? Math.Max(sx, sy) : Math.Min(sx, sy);
            double w = _source.Width * scale, h = _source.Height * scale;
            rect = new Rect((finalSize.Width - w) * _x, (finalSize.Height - h) * _y, w, h);
        }
        foreach (UIElement child in InternalChildren) child.Arrange(rect);
        return finalSize;
    }
}
