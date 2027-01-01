using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NyaPad.App;

/// <summary>The picture of an app, with a green dot while it is open.</summary>
sealed class AppIcon : Grid
{
    readonly Image image = new() { Stretch = Stretch.Uniform };
    readonly TextBlock none;
    readonly Border dot;

    public AppIcon(double size)
    {
        (Width, Height, VerticalAlignment) = (size, size, VerticalAlignment.Center);
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        none = Ui.Glyph("\uE7FC", size * 0.72);
        (none.HorizontalAlignment, none.Foreground) = (HorizontalAlignment.Center, Theme.Muted);
        dot = new Border
        {
            Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = Theme.Ok, BorderBrush = Theme.Card, BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -4, -4), Visibility = Visibility.Collapsed,
        };
        foreach (var e in (UIElement[])[none, image, dot]) Children.Add(e);
    }

    public void Show(ImageSource? icon, bool live)
    {
        image.Source = icon;
        none.Visibility = icon == null ? Visibility.Visible : Visibility.Collapsed;
        dot.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
    }
}
