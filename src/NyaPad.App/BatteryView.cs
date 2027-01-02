using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>A battery symbol with its percentage. Hidden when the controller doesn't tell.</summary>
sealed class BatteryView : StackPanel
{
    const double Inside = 20;
    readonly Border fill = new() { HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2) };
    readonly TextBlock text = Ui.T("", 13, bold: true), bolt = Ui.Glyph("\uE945", 12);
    (int?, bool)? shown;

    public BatteryView()
    {
        (Orientation, VerticalAlignment) = (Orientation.Horizontal, VerticalAlignment.Center);
        Children.Add(new Border { Width = Inside + 6, Height = 14, BorderThickness = new Thickness(1.5), BorderBrush = Theme.Muted, CornerRadius = new CornerRadius(4), Padding = new Thickness(1.5), Child = fill, VerticalAlignment = VerticalAlignment.Center });
        Children.Add(new Border { Width = 2, Height = 6, Background = Theme.Muted, CornerRadius = new CornerRadius(0, 2, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        text.Margin = new Thickness(6, 0, 0, 0);
        bolt.Margin = new Thickness(4, 0, 0, 0);
        Children.Add(text);
        Children.Add(bolt);
    }

    public static string? Words(int? percent, bool charging) => percent is not { } p ? null : L.T($"Battery {p}%", $"Baterai {p}%") + (charging ? L.T(", charging", ", dicas") : "");

    public void Show(int? percent, bool charging)
    {
        if (shown == (percent, charging)) return;
        shown = (percent, charging);
        Visibility = percent == null ? Visibility.Collapsed : Visibility.Visible;
        if (percent is not { } p) return;
        var low = p <= NyaMood.LowBattery && !charging;
        fill.Width = Math.Max(2, Inside * Math.Clamp(p, 0, 100) / 100);
        fill.Background = low ? Theme.Bad : charging ? Theme.Ok : Theme.Text;
        text.Text = $"{p}%";
        text.Foreground = low ? Theme.Warn : Theme.Text;
        bolt.Visibility = charging ? Visibility.Visible : Visibility.Collapsed;
        ToolTip = Words(percent, charging);
    }
}
