using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NyaPad.App;

/// <summary>Short movements. All of them are off when animations are off in Windows.</summary>
static class Motion
{
    static readonly IEasingFunction Ease = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });

    /// <summary>Off for the pictures.</summary>
    public static bool Allowed { get; set; } = true;
    static bool On => Allowed && SystemParameters.ClientAreaAnimation;

    /// <summary>Fades in from a little to the side or below.</summary>
    public static void Enter(UIElement e, double fromX, double fromY = 0)
    {
        if (!On) return;
        var move = new TranslateTransform();
        e.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.XProperty, Animation(fromX, 0, 220));
        move.BeginAnimation(TranslateTransform.YProperty, Animation(fromY, 0, 220));
        Fade(e);
    }

    /// <summary>Fades in to the opacity the element already has.</summary>
    public static void Fade(UIElement e)
    {
        if (On) e.BeginAnimation(UIElement.OpacityProperty, Animation(0, null, 180));
    }

    /// <summary>A small jump, for Nya.</summary>
    public static void Hop(UIElement e)
    {
        if (!On) return;
        var move = new TranslateTransform();
        e.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -8, TimeSpan.FromMilliseconds(130)) { AutoReverse = true, EasingFunction = Ease, FillBehavior = FillBehavior.Stop });
    }

    /// <summary>Gives way a little while it is pressed.</summary>
    public static T Press<T>(T e) where T : FrameworkElement
    {
        e.RenderTransformOrigin = new Point(0.5, 0.5);
        void To(double size)
        {
            if (!On) return;
            if (e.RenderTransform is not ScaleTransform scale) e.RenderTransform = scale = new ScaleTransform(1, 1);
            var change = new DoubleAnimation(size, TimeSpan.FromMilliseconds(90)) { EasingFunction = Ease };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, change);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, change);
        }
        e.PreviewMouseLeftButtonDown += (_, _) => To(0.96);
        e.PreviewMouseLeftButtonUp += (_, _) => To(1);
        e.MouseLeave += (_, a) =>
        {
            if (a.LeftButton == MouseButtonState.Pressed) To(1);
        };
        return e;
    }

    static DoubleAnimation Animation(double from, double? to, int ms) =>
        new() { From = from, To = to, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = Ease, FillBehavior = FillBehavior.Stop };

    static IEasingFunction Frozen(EasingFunctionBase ease)
    {
        ease.Freeze();
        return ease;
    }
}
