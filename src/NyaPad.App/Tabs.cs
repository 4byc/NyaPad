using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NyaPad.App;

/// <summary>Sections next to each other, one visible at a time. The mouse wheel over the names moves sideways too.</summary>
sealed class Tabs
{
    readonly ContentControl host = new() { Focusable = false };
    readonly (RadioButton Button, UIElement Content)[] tabs;

    public FrameworkElement Bar { get; }
    public FrameworkElement Content => host;
    public int Current { get; private set; }

    public Tabs(string group, params (string Name, UIElement Content)[] sections)
    {
        tabs = [.. sections.Select((s, i) =>
        {
            var b = Ui.Radio("Choice", group, s.Name, () => Open(i));
            b.Content = s.Name;
            b.Margin = new Thickness(0, 0, 8, 8);
            return (b, s.Content);
        })];
        var bar = Ui.Wrap(tabs.Select(t => t.Button));
        bar.Background = System.Windows.Media.Brushes.Transparent; // so the wheel works between the names
        bar.Margin = new Thickness(0, 0, 0, 6);
        bar.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            Open(Math.Clamp(Current - Math.Sign(e.Delta), 0, tabs.Length - 1));
        };
        Bar = bar;
        host.Content = tabs[0].Content;
        tabs[0].Button.IsChecked = true;
    }

    public void Open(int next)
    {
        tabs[next].Button.IsChecked = true;
        if (next == Current) return;
        host.Content = tabs[next].Content;
        Motion.EnterParts(host, next > Current ? 70 : -70, 0);
        Current = next;
    }
}
