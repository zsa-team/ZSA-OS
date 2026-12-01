using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace ZsaOs.Indeks;

public static class WizardPresentation
{
    public static void ShowStep(Panel track, TextBlock number, FrameworkElement body, int step, int count, bool animate)
    {
        var accent = (Brush)track.FindResource("IndeksBlue");
        var rule = (Brush)track.FindResource("IndeksRule");
        if (track.Children.Count == 0)
            for (int i = 0; i < count; i++)
                track.Children.Add(new Border { Height = 4, Margin = new Thickness(0,0,4,0) });

        number.Text = $"{step} / {count}";
        for (int i = 0; i < count; i++)
        {
            var bar = (Border)track.Children[i];
            bar.Background = i < step ? accent : rule;
            var scale = new ScaleTransform(1, 1);
            bar.RenderTransform = scale;
            if (animate && WindowMotion.Enabled && i + 1 == step)
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(0, 1, 160));
        }
        if (animate && WindowMotion.Enabled)
        {
            var offset = new TranslateTransform();
            body.RenderTransform = offset;
            offset.BeginAnimation(TranslateTransform.XProperty, Tween(8, 0, 160));
        }
    }

    public static void OpenInstaller(Control mark, FrameworkElement wordmark, FrameworkElement dot, FrameworkElement body)
    {
        if (!WindowMotion.Enabled || body.ActualWidth <= 0)
        {
            mark.Opacity = wordmark.Opacity = body.Opacity = 1;
            return;
        }
        mark.ApplyTemplate();
        foreach (var (name, offset) in new[] { ("UpperSlip", 32d), ("LowerSlip", -32d) })
        {
            if (mark.Template.FindName(name, mark) is not Path slip) continue;
            var move = new TranslateTransform();
            slip.RenderTransform = move;
            StartTween(move, TranslateTransform.XProperty, offset, 0, 115, 24);
        }
        StartTween(mark, UIElement.OpacityProperty, 0, 1, 60, 22);
        StartTween(wordmark, UIElement.OpacityProperty, 0, 1, 90, 130);
        StartTween(dot, UIElement.OpacityProperty, .15, 1, 45);
        var travel = new TranslateTransform();
        mark.RenderTransform = travel;
        StartTween(travel, TranslateTransform.XProperty, dot.TranslatePoint(new Point(), mark).X - mark.ActualWidth / 2, 0, 165, 70);
        var clip = new RectangleGeometry(new Rect(0, 0, 0, body.ActualHeight));
        body.Clip = clip;
        body.Opacity = 1;
        var reveal = new RectAnimation(new Rect(0,0,0,body.ActualHeight), new Rect(0,0,body.ActualWidth,body.ActualHeight),
            TimeSpan.FromMilliseconds(222)) { BeginTime = TimeSpan.FromMilliseconds(98), EasingFunction = new CubicEase() { EasingMode = EasingMode.EaseOut } };
        void Finish()
        {
            SystemParameters.StaticPropertyChanged -= PreferenceChanged;
            body.Unloaded -= OnUnloaded;
            if (body.Clip != clip) return;
            body.Clip = null;
            foreach (var element in new UIElement[] { mark, dot, wordmark })
            {
                element.BeginAnimation(UIElement.OpacityProperty, null);
                element.Opacity = 1;
            }
            mark.RenderTransform = Transform.Identity;
            foreach (var name in new[] { "UpperSlip", "LowerSlip" })
                if (mark.Template.FindName(name, mark) is Path slip) slip.RenderTransform = Transform.Identity;
        }
        void PreferenceChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (!WindowMotion.Enabled) body.Dispatcher.BeginInvoke(Finish);
        }
        void OnUnloaded(object sender, RoutedEventArgs args) => Finish();
        body.Unloaded += OnUnloaded;
        SystemParameters.StaticPropertyChanged += PreferenceChanged;
        reveal.Completed += (_, _) => Finish();
        clip.BeginAnimation(RectangleGeometry.RectProperty, reveal);
    }

    private static void StartTween(DependencyObject target, DependencyProperty property, double from, double to, int duration, int delay = 0)
    {
        var animatable = (IAnimatable)target;
        animatable.BeginAnimation(property, null);
        target.SetValue(property, from);
        var animation = Tween(from, to, duration, delay);
        animation.Completed += (_, _) => target.SetValue(property, to);
        animatable.BeginAnimation(property, animation);
    }

    private static DoubleAnimationUsingKeyFrames Tween(double from, double to, int duration, int delay = 0)
    {
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, TimeSpan.Zero));
        if (delay > 0) animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, TimeSpan.FromMilliseconds(delay)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(to, TimeSpan.FromMilliseconds(delay + duration),
            new CubicEase { EasingMode = EasingMode.EaseOut }));
        return animation;
    }
}
