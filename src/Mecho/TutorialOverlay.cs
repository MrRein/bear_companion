using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static Mecho.Ui;

namespace Mecho;

/// <summary>
/// Обиколката „Как се живее с Мечо?“ на екрана: квадратче около нещото, за което се говори
/// (мечокът, лентите, таб…), и до него балонче с текста и само „Добре, стига“. Квадратчето не
/// пречи на цъкането (кликовете минават през него), а балончето не взима фокуса – менюто под
/// него не се затваря.
/// </summary>
public sealed class TutorialOverlay
{
    private readonly Window _frame;
    private readonly Window _panel;

    /// <summary>Пак най-отгоре (над мечока и менюто), без да взима фокуса.</summary>
    public void Raise()
    {
        foreach (var w in new[] { _frame, _panel })
            if (w.IsVisible) NativeMethods.BringToTop(new System.Windows.Interop.WindowInteropHelper(w).Handle);
    }
    private readonly TextBlock _text;
    private readonly WrapPanel _buttons = new() { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
    private readonly DispatcherTimer _timer;
    private Func<Rect?> _target = () => null;
    private Func<Rect?>? _area;
    private string? _place;
    private DateTime _fadeAt;
    private bool _placed;
    private double _phase;

    public event Action? Stopped;

    public TutorialOverlay()
    {
        // Квадратчето: черен контур и мед, пулсира леко.
        _frame = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            ResizeMode = ResizeMode.NoResize,
            Content = new Border
            {
                BorderBrush = Ink,
                BorderThickness = Px(1),
                Child = new Border { BorderBrush = Honey, BorderThickness = Px(1), Child = new Border { BorderBrush = Ink, BorderThickness = new Thickness(Math.Max(1, P / 2)) } },
            },
            IsHitTestVisible = false,
        };
        _frame.SourceInitialized += (_, _) => NativeMethods.MakeClickThrough(new WindowInteropHelper(_frame).Handle);

        _text = Wrapped("", 300);
        var body = new StackPanel { MaxWidth = 340 };
        body.Children.Add(_text);
        body.Children.Add(_buttons);
        _panel = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            FontFamily = GameFont,
            FontSize = Body,
            Foreground = Ink,
            UseLayoutRounding = true,
            Content = Frame(body, new Thickness(10, 8, 10, 8)),
        };
        _panel.SourceInitialized += (_, _) => NativeMethods.MakeNoActivate(new WindowInteropHelper(_panel).Handle);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _timer.Tick += (_, _) => Update();
    }

    public bool IsShown => _panel.IsVisible;

    /// <summary>Нова стъпка: текстът, кое да се огражда (или нищо) и надписът на бутона.</summary>
    public void Show(string text, Func<Rect?> target, string button = "Добре, стига") =>
        Show(text, target, new[] { (button, (Action)Stop, false) });

    /// <summary>Стъпка с бутони (напред, избор, „Стига“…). Бутон с Do = null – спира обиколката.</summary>
    public void Show(string text, Func<Rect?> target, IReadOnlyList<(string Label, Action? Do, bool Primary)> buttons, string? place = null, Func<Rect?>? area = null, bool frame = true)
    {
        _place = place;
        _showFrame = frame;
        _area = area;
        // Плавно: новото балонче изплува (не се появява рязко).
        _panel.BeginAnimation(UIElement.OpacityProperty, null);
        _panel.Opacity = 0;
        _fadeAt = DateTime.Now;
        SetRichText(_text, text);
        _buttons.Children.Clear();
        foreach (var (label, act, primary) in buttons)
        {
            var b = Button(label, () => (act ?? Stop)(), primary: primary);
            b.Margin = new Thickness(6, 0, 0, 0);
            _buttons.Children.Add(b);
        }
        _target = target;
        if (!_panel.IsVisible) _panel.Show();
        _timer.Start();
        Update();
    }

    private bool _showFrame = true;

    public void Close()
    {
        _placed = false;
        _timer.Stop();
        _frame.Hide();
        _panel.Hide();
    }

    private void Stop()
    {
        Close();
        Stopped?.Invoke();
    }

    private void Update()
    {
        var target = _target();
        _phase += 0.12;
        var screen = SystemParameters.WorkArea;
        double pad = 2 * P;
        if (target is Rect t && !t.IsEmpty)
        {
            var r = new Rect(t.X - pad, t.Y - pad, t.Width + 2 * pad, t.Height + 2 * pad);
            _frame.Left = r.X;
            _frame.Top = r.Y;
            _frame.Width = r.Width;
            _frame.Height = r.Height;
            _frame.Opacity = 0.75 + 0.25 * Math.Sin(_phase);
            if (!_showFrame) { if (_frame.IsVisible) _frame.Hide(); }   // само балончето до него, без квадратче
            else if (!_frame.IsVisible) _frame.Show();
            screen = AreaOf(t);
            PlacePanel(r, screen);
        }
        else
        {
            if (_frame.IsVisible) _frame.Hide();
            _panel.UpdateLayout();
            // Нищо за ограждане (или е превъртяно навън): в средата на менюто, ако е отворено.
            var c = _area?.Invoke() is Rect m && !m.IsEmpty ? m : screen;
            Glide(c.Left + (c.Width - _panel.ActualWidth) / 2, c.Top + (c.Height - _panel.ActualHeight) / 2);
        }
        // Изплуване (за ~250 мс).
        _panel.Opacity = Math.Clamp((DateTime.Now - _fadeAt).TotalMilliseconds / 250, 0, 1);
        // Над всичко (и над менюто) – но не над изскачащите менюта (Време, Етикет…), докато са отворени.
        if (PixelPopup.Last is { IsOpen: true }) return;
        NativeMethods.BringToTop(new WindowInteropHelper(_frame).Handle);
        NativeMethods.BringToTop(new WindowInteropHelper(_panel).Handle);
    }

    /// <summary>Балончето – под квадратчето, ако има място; иначе над него; иначе встрани.</summary>
    private void PlacePanel(Rect r, Rect screen)
    {
        _panel.UpdateLayout();
        double w = _panel.ActualWidth, h = _panel.ActualHeight, gap = 3 * P;
        // „Вдясно“ (напр. до прозорчето за нова задача), ако има място.
        if (_place == "right" && r.Right + gap + w <= screen.Right)
        {
            Glide(r.Right + gap, Math.Clamp(r.Y, screen.Top, Math.Max(screen.Top, screen.Bottom - h)));
            return;
        }
        // „Встрани“ (напр. до боровинките – да не ги закрива): вдясно, ако има място, иначе вляво.
        if (_place == "side")
        {
            double sx = r.Right + gap + w <= screen.Right ? r.Right + gap : Math.Max(screen.Left, r.Left - gap - w);
            Glide(sx, Math.Clamp(r.Y + r.Height / 2 - h / 2, screen.Top, Math.Max(screen.Top, screen.Bottom - h)));
            return;
        }
        double x = Math.Clamp(r.X + r.Width / 2 - w / 2, screen.Left, Math.Max(screen.Left, screen.Right - w));
        double y = r.Bottom + gap;
        if (y + h > screen.Bottom) y = r.Top - gap - h;
        if (y < screen.Top)
        {
            y = Math.Clamp(r.Y, screen.Top, Math.Max(screen.Top, screen.Bottom - h));
            x = r.Right + gap + w <= screen.Right ? r.Right + gap : Math.Max(screen.Left, r.Left - gap - w);
        }
        Glide(x, y);
    }

    /// <summary>Балончето отива плавно на новото място (първия път – направо).</summary>
    private void Glide(double x, double y)
    {
        if (!_placed || double.IsNaN(_panel.Left))
        {
            _panel.Left = x;
            _panel.Top = y;
            _placed = true;
            return;
        }
        double k = 0.3;
        _panel.Left += (x - _panel.Left) * k;
        _panel.Top += (y - _panel.Top) * k;
        if (Math.Abs(x - _panel.Left) < 0.5) _panel.Left = x;
        if (Math.Abs(y - _panel.Top) < 0.5) _panel.Top = y;
    }

    /// <summary>Работната площ на екрана, на който е квадратчето.</summary>
    private static Rect AreaOf(Rect r)
    {
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)));
        var wa = screen.WorkingArea;
        // Екраните са в пиксели; при мащаб различен от 100% – грубо в DIP по основния мащаб.
        double k = Ui.Dpi;
        return new Rect(wa.Left / k, wa.Top / k, wa.Width / k, wa.Height / k);
    }

    /// <summary>
    /// Видимата част на елемента на екрана: отрязано по всички превъртания над него и по
    /// прозореца (иначе квадратчето „виси във въздуха“ под края). null – не се вижда.
    /// </summary>
    public static Rect? VisibleRect(FrameworkElement? e)
    {
        if (ScreenRect(e) is not Rect r) return null;
        for (DependencyObject? d = VisualTreeHelper.GetParent(e!); d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is ScrollViewer sv && sv.ActualHeight > 0 && ScreenRect(sv) is Rect vp) r.Intersect(vp);
            if (d is Window w && ScreenRect(w.Content as FrameworkElement) is Rect wr) r.Intersect(wr);
            if (r.IsEmpty || r.Width < 2 || r.Height < 2) return null;
        }
        return r;
    }

    /// <summary>Мястото на елемент от менюто на екрана (в DIP), или null, ако не се вижда.</summary>
    public static Rect? ScreenRect(FrameworkElement? e)
    {
        if (e == null || !e.IsVisible || e.ActualWidth <= 0) return null;
        var source = PresentationSource.FromVisual(e);
        if (source?.CompositionTarget == null) return null;
        var from = source.CompositionTarget.TransformFromDevice;
        var a = from.Transform(e.PointToScreen(new Point(0, 0)));
        var b = from.Transform(e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight)));
        return new Rect(a, b);
    }
}
