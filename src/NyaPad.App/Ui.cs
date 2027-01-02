using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>Small builders for what the pages are made of.</summary>
static class Ui
{
    public static Color Color(Rgb c) => System.Windows.Media.Color.FromRgb(c.R, c.G, c.B);

    public static Brush Brush(Rgb c)
    {
        var b = new SolidColorBrush(Color(c));
        b.Freeze();
        return b;
    }

    public static TextBlock T(string text, double size = 13.5, Brush? fg = null, bool bold = false, double top = 0) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = fg ?? Theme.Text,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Margin = new Thickness(0, top, 0, 0),
        TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>The name of a card.</summary>
    public static TextBlock Heading(string text)
    {
        var t = T(text, 15, bold: true);
        t.Margin = new Thickness(0, 0, 0, 5);
        return t;
    }

    public static TextBlock Title(string text)
    {
        var t = T(text, 22, bold: true);
        t.Margin = new Thickness(0, 0, 0, 14);
        return t;
    }

    public static TextBlock Glyph(string code, double size = 16) => new()
    {
        Text = code,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = size,
        Foreground = Theme.Text,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static Border Card(UIElement child, Brush? background = null, Brush? border = null) => new()
    {
        Background = background ?? Theme.Card,
        BorderBrush = border ?? Theme.CardBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(22),
        Padding = new Thickness(20, 16, 20, 16),
        Margin = new Thickness(0, 0, 0, 14),
        Child = child,
    };

    public static StackPanel Stack(params UIElement[] children)
    {
        var s = new StackPanel();
        foreach (var c in children) s.Children.Add(c);
        return s;
    }

    /// <summary>A row of buttons that wraps in a narrow window.</summary>
    public static WrapPanel Buttons(params Button[] buttons)
    {
        var w = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var b in buttons)
        {
            b.Margin = new Thickness(0, 0, 10, 0);
            w.Children.Add(b);
        }
        return w;
    }

    public static Button Button(string text, Action click, bool primary = false)
    {
        var b = new Button { Content = text, Style = (Style)Application.Current.FindResource(primary ? "PrimaryButton" : "GhostButton") };
        if (!primary)
        {
            b.FontSize = 13;
            b.Padding = new Thickness(14, 9, 14, 9);
        }
        b.Click += (_, _) => click();
        return Motion.Press(b);
    }

    public static UIElement Show(this UIElement e, bool visible)
    {
        if (visible && e.Visibility != Visibility.Visible) Motion.Fade(e);
        e.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        return e;
    }

    public static Slider Bar(string name, double max, double step)
    {
        var s = new Slider { Maximum = max, SmallChange = step, LargeChange = step * 2 };
        AutomationProperties.SetName(s, name);
        return s;
    }

    public static RadioButton Radio(string style, string group, string name, Action click)
    {
        var b = new RadioButton { Style = (Style)Application.Current.FindResource(style), GroupName = group };
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return Motion.Press(b);
    }

    public static WrapPanel Wrap(IEnumerable<UIElement> items)
    {
        var w = new WrapPanel();
        foreach (var i in items) w.Children.Add(i);
        return w;
    }

    /// <summary>A setting: its name, the control, and its value on the right.</summary>
    public static DockPanel Row(string label, UIElement control, TextBlock? value = null, double width = 92)
    {
        var row = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
        var name = T(label, fg: Theme.Muted);
        (name.Width, name.VerticalAlignment) = (width, VerticalAlignment.Center);
        row.Children.Add(name);
        if (value != null)
        {
            (value.Width, value.VerticalAlignment, value.TextAlignment) = (48, VerticalAlignment.Center, TextAlignment.Right);
            DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(value);
        }
        row.Children.Add(control);
        return row;
    }

    /// <summary>A setting with its name above the control, for choices that need the whole width.</summary>
    public static StackPanel Under(string label, UIElement control)
    {
        var name = T(label, fg: Theme.Muted, top: 5);
        name.Margin = new Thickness(0, 5, 0, 5);
        return Stack(name, control);
    }

    /// <summary>The name for screen readers, and the same one under the mouse.</summary>
    public static void Call(this FrameworkElement e, string name)
    {
        if (AutomationProperties.GetName(e) == name) return;
        AutomationProperties.SetName(e, name);
        e.ToolTip = name;
    }

    /// <summary>A dropdown. Picking calls <paramref name="picked"/> with the place in the list.</summary>
    public static ComboBox Pick(string name, IEnumerable<string> items, Action<int> picked)
    {
        var box = new ComboBox();
        foreach (var i in items) box.Items.Add(i);
        AutomationProperties.SetName(box, name);
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0) picked(box.SelectedIndex);
        };
        // Otherwise scrolling the page over a dropdown would change it by accident
        box.PreviewMouseWheel += (_, e) =>
        {
            if (box.IsDropDownOpen) return;
            e.Handled = true;
            (box.Parent as UIElement)?.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
        };
        return box;
    }

    public static CheckBox Check(string text, Action<bool> changed)
    {
        var box = new CheckBox { Content = text, Style = (Style)Application.Current.FindResource("Check"), FontSize = 13.5 };
        box.Click += (_, _) => changed(box.IsChecked == true);
        return box;
    }

    /// <summary>Dims what does not apply now.</summary>
    public static void Enable(this FrameworkElement e, bool on) => (e.IsEnabled, e.Opacity) = (on, on ? 1 : 0.45);

    /// <summary>A round button with only a symbol.</summary>
    public static Button Icon(string glyph, string name, Action click)
    {
        var b = new Button { Content = Glyph(glyph, 14), Style = (Style)Application.Current.FindResource("IconButton"), ToolTip = name, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return Motion.Press(b);
    }

    /// <summary>A title with a way back to the page before it.</summary>
    public static DockPanel Head(string title, Action back)
    {
        var button = Icon("\uE72B", L.T("Back", "Kembali"), back);
        button.Background = Theme.Card;
        button.Margin = new Thickness(0, 0, 12, 0);
        var text = Title(title);
        (text.Margin, text.VerticalAlignment, text.TextWrapping, text.TextTrimming) = (default, VerticalAlignment.Center, TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        row.Children.Add(button);
        row.Children.Add(text);
        return row;
    }
}
