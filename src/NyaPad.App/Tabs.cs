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
            var step = -Math.Sign(e.Delta);
            var next = Current + step;
            while (next >= 0 && next < tabs.Length && tabs[next].Button.Visibility != Visibility.Visible) next += step;
            if (step != 0 && next >= 0 && next < tabs.Length) Open(next);
        };
        Bar = bar;
        host.Content = tabs[0].Content;
        tabs[0].Button.IsChecked = true;
    }

    /// <summary>For a section this controller has nothing for.</summary>
    public void Show(int tab, bool visible, string? name = null)
    {
        tabs[tab].Button.Show(visible);
        if (name != null) tabs[tab].Button.Content = name;
        if (!visible && Current == tab) Open(0);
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
