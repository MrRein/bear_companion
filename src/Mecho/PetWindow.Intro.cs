using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Mecho;

// Първото пускане (подаръкът): мечокът не просто се появява, а влиза като в сценка.
// Първо в средата на екрана: лента „Зареждане на мечки…“ (около 10 с, още докато мечокът се зарежда), после изчезва. Мечокът
// не наднича (Тут не иска): стои зад десния ръб. 6–7 с след лентата иззад ъгъла (без да се вижда)
// идва балонче „Ъъъъм. Има ли Патутници тук?“, после „Добре, излизам.“ – и излиза
// оттам, откъдето бяха балончетата: „А! Здравей, Тут. Аз съм Мечо. Ще бъда твоя
// помощник.“ След това – обиколката „Как се живее с Мечо?“.
// Само за съвсем нов запис (FirstRunDone още не е вдигнат); прекъсне ли се – не се повтаря.
public sealed partial class PetWindow
{
    private bool _introPending;   // нов запис: при OnStart вместо поздрав – сценката
    private bool _intro;          // сценката тече (не се скита, не излиза в екрана сам)

    /// <summary>Колко трае лентата „Зареждане на мечки…“ при първото пускане.</summary>
    internal const double LoadSeconds = 10;

    /// <summary>Лентата, показана от App веднага при пускане (преди мечокът да се зареди).</summary>
    internal static LoadingWindow? EarlyLoading;

    private void StartIntro()
    {
        _intro = true;
        _peeking = true;
        var area = Area;
        double half = HalfWidth;
        double gone = area.Right + half * 1.3;    // изцяло зад ръба
        double inside = area.Right - half * 3;
        _x = gone;
        _y = Ground(area.Bottom);
        _facingLeft = true;
        SetIdle();
        UpdateLayoutAndWindow();

        // „Зареждане на мечки…“ в средата на екрана; 6–7 с след
        // лентата първото балонче иззад ръба.
        // Обикновено вече е на екрана (App я показва още преди мечока да се зареди).
        var loading = EarlyLoading ?? new LoadingWindow(PixelSize, LoadSeconds);
        EarlyLoading = null;
        if (!loading.IsVisible) loading.Show();
        double left = Math.Max(0, LoadSeconds - loading.Elapsed);
        Later(left, () => loading.Close());
        // Без надничане: стои зад ръба, 6–7 с след лентата – първото балонче.
        Later(left + 6.5, () =>
        {
            _facingLeft = true;
            IntroSay("Ъъъъм. Има ли Патутници тук?", 4);
            Later(5.5, () =>
            {
                IntroSay("Добре, излизам.", 2.5);
                Later(3, () => WalkTo(inside, () =>
                {
                    _facingLeft = true;
                    _peeking = false;
                    Play("happy");
                    IntroSay($"А! Здравей, {_save.OwnerName}. Аз съм Мечо. Ще бъда твоя помощник.", 5);
                    Later(5, EndIntro);
                }));
            });
        });
        // Резерва: нещо е прекъснало сценката (влачене, падане…) – не остава зад ръба.
        Later(60 + left, () => { if (_intro) EndIntro(); });
    }

    private bool _introSpeaking;

    /// <summary>Репликите на сценката – само те минават, докато тя тече (виж Say и Ask).</summary>
    private void IntroSay(string text, double seconds)
    {
        _introSpeaking = true;
        try { Say(text, seconds); }
        finally { _introSpeaking = false; }
    }

    private void EndIntro()
    {
        if (!_intro) return;
        _intro = false;
        _peeking = false;
        HideBubble();   // поздравът си отива, идва балончето на обиколката
        ClampX();
        if (!_save.TutorialDone && !SelfTest.Running) StartTutorial();
    }
}

/// <summary>
/// „Зареждане на мечки…“: лентата (assets/ui/loading_bar.png – 11 кадъра един под друг, горе
/// пълна, долу празна) се пълни за seconds секунди, точките се редуват „.“, „..“, „...“.
/// Не взима фокуса и кликовете минават през нея.
/// </summary>
internal sealed class LoadingWindow : Window
{
    private const int Frames = 11, FrameW = 43, FrameH = 12, Step = 15;
    private readonly Image _bar = new() { SnapsToDevicePixels = true, Stretch = Stretch.Fill };
    private readonly System.Collections.Generic.List<TextBlock> _dotLayers = new();
    private readonly BitmapSource?[] _frames = new BitmapSource?[Frames];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(0.1) };
    private readonly DateTime _start = DateTime.Now;
    private readonly double _seconds;

    internal int ShownFrame { get; private set; } = -1;
    internal double Elapsed => (DateTime.Now - _start).TotalSeconds;
    internal string Dots => _dotLayers.Count > 0 ? _dotLayers[^1].Text : "";

    public LoadingWindow(double pixelSize, double seconds)
    {
        _seconds = seconds;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Title = "Зареждане на мечки";

        if (Ui.LoadIcon("loading_bar") is { } strip)
            for (int i = 0; i < Frames; i++)
            {
                int y = (Frames - 1 - i) * Step;   // кадър 0 – празна (най-долу)
                if (y + FrameH <= strip.PixelHeight && FrameW <= strip.PixelWidth)
                    _frames[i] = new CroppedBitmap(strip, new Int32Rect(0, y, FrameW, FrameH));
            }
        double px = Math.Max(6, pixelSize * 2);   // голяма лента (двойно на мечока)
        _bar.Width = FrameW * px;
        _bar.Height = FrameH * px;
        RenderOptions.SetBitmapScalingMode(_bar, BitmapScalingMode.NearestNeighbor);

        // Бял текст с тъмен пикселен контур (чете се на всеки тапет), точно над лентата, в средата.
        double fs = Ui.Body;
        var text = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(fs * 1.2, 0, 0, 2 * px) };   // отляво място колкото точките
        text.Children.Add(Outlined("Зареждане на мечки", fs, null));
        text.Children.Add(Outlined("", fs, _dotLayers));
        ((FrameworkElement)text.Children[1]).Width = fs * 1.2;
        var stack = new StackPanel();
        stack.Children.Add(text);
        stack.Children.Add(_bar);
        stack.Margin = new Thickness(fs / 9 * 2);   // място за контура (иначе горният му ред се отрязва)
        Content = stack;   // само текст с пикселния шрифт точно над лентата, без рамка

        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) =>
        {
            NativeMethods.MakeClickThrough(new WindowInteropHelper(this).Handle);
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - ActualWidth) / 2;
            Top = work.Top + (work.Height - ActualHeight) / 2;
        };
        Closed += (_, _) => _timer.Stop();
        Tick();
        _timer.Start();
    }

    /// <summary>Текст с пикселния шрифт: бял, с тъмен контур от 1 точка на шрифта (8 тъмни копия отдолу).</summary>
    private static Grid Outlined(string value, double size, System.Collections.Generic.List<TextBlock>? layers)
    {
        var g = new Grid();
        double d = size / 9;   // една точка на Pixeloid
        var dark = new SolidColorBrush(Color.FromRgb(46, 34, 47));
        foreach (var (x, y) in new[] { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1), (0, 0) })
        {
            bool top = x == 0 && y == 0;
            var t = new TextBlock
            {
                Text = value, FontFamily = Ui.GameFont, FontSize = size, FontWeight = FontWeights.Bold,
                Foreground = top ? Brushes.White : dark, RenderTransform = new TranslateTransform(x * d, y * d),
            };
            TextOptions.SetTextRenderingMode(t, TextRenderingMode.Aliased);
            g.Children.Add(t);
            layers?.Add(t);
        }
        return g;
    }

    private void Tick()
    {
        double t = (DateTime.Now - _start).TotalSeconds;
        int f = Math.Clamp((int)(t / _seconds * Frames), 0, Frames - 1);
        if (f != ShownFrame) { ShownFrame = f; _bar.Source = _frames[f]; }
        string dots = new('.', 1 + (int)(t / 0.5) % 3);   // . .. ... . .. ...
        foreach (var d in _dotLayers) d.Text = dots;
    }
}
