using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Mecho;

// Първото пускане (подаръкът): мечокът не просто се появява, а влиза като в сценка.
// Първо в средата на екрана: лента „Мечо зарежда…“ (около 10 с), после изчезва. Мечокът
// леко наднича от десния ъгъл и пак се скрива. След 10 с от ъгъла (без да се вижда)
// идва балонче „Ъъъъм. Има ли Патутници тук?“, после „Добре, излизам.“ – и излиза
// оттам, откъдето бяха балончетата: „А! Здравей, Тут. Аз съм Мечо. Ще бъда твоя
// помощник.“ След това – обиколката „Как се живее с Мечо?“.
// Само за съвсем нов запис (FirstRunDone още не е вдигнат); прекъсне ли се – не се повтаря.
public sealed partial class PetWindow
{
    private bool _introPending;   // нов запис: при OnStart вместо поздрав – сценката
    private bool _intro;          // сценката тече (не се скита, не излиза в екрана сам)

    /// <summary>Колко трае лентата „Мечо зарежда…“ при първото пускане.</summary>
    internal const double LoadSeconds = 10;

    private double _introStart;

    private void StartIntro()
    {
        _intro = true;
        _introStart = Now;
        _peeking = true;
        var area = Area;
        double half = HalfWidth;
        double gone = area.Right + half * 1.3;    // изцяло зад ръба
        double peek = area.Right + half * 0.55;   // подава се малко
        double inside = area.Right - half * 3;
        _x = gone;
        _y = Ground(area.Bottom);
        _facingLeft = true;
        SetIdle();
        UpdateLayoutAndWindow();

        // „Мечо зарежда…“ в средата на екрана; като свърши – надничането, и 6–7 с след
        // лентата първото балонче иззад ръба.
        var loading = new LoadingWindow(PixelSize, LoadSeconds);
        loading.Show();
        Later(LoadSeconds, () => loading.Close());
        Later(LoadSeconds + 0.5, () => WalkTo(peek, () =>
        {
            _facingLeft = true;
            Play("idle", length: 1.8, after: () => WalkTo(gone, () =>
            {
                _facingLeft = true;
                Later(Math.Max(0.5, LoadSeconds + 6.5 - (Now - _introStart)), () =>
                {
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
            }));
        }));
        // Резерва: нещо е прекъснало сценката (влачене, падане…) – не остава зад ръба.
        Later(60 + LoadSeconds, () => { if (_intro) EndIntro(); });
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
/// „Мечо зарежда…“: лентата (assets/ui/loading_bar.png – 11 кадъра един под друг, горе
/// пълна, долу празна) се пълни за seconds секунди, точките се редуват „.“, „..“, „...“.
/// Не взима фокуса и кликовете минават през нея.
/// </summary>
internal sealed class LoadingWindow : Window
{
    private const int Frames = 11, FrameW = 43, FrameH = 12, Step = 15;
    private readonly Image _bar = new() { SnapsToDevicePixels = true, Stretch = Stretch.Fill };
    private readonly TextBlock _dots = new() { Width = 30, TextAlignment = TextAlignment.Left };
    private readonly BitmapSource?[] _frames = new BitmapSource?[Frames];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(0.1) };
    private readonly DateTime _start = DateTime.Now;
    private readonly double _seconds;

    internal int ShownFrame { get; private set; } = -1;
    internal string Dots => _dots.Text;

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
        Title = "Мечо зарежда";

        if (Ui.LoadIcon("loading_bar") is { } strip)
            for (int i = 0; i < Frames; i++)
            {
                int y = (Frames - 1 - i) * Step;   // кадър 0 – празна (най-долу)
                if (y + FrameH <= strip.PixelHeight && FrameW <= strip.PixelWidth)
                    _frames[i] = new CroppedBitmap(strip, new Int32Rect(0, y, FrameW, FrameH));
            }
        double px = Math.Max(2, pixelSize);
        _bar.Width = FrameW * px;
        _bar.Height = FrameH * px;
        RenderOptions.SetBitmapScalingMode(_bar, BitmapScalingMode.NearestNeighbor);

        var text = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3 * px) };
        var label = new TextBlock { Text = "Мечо зарежда" };
        foreach (var t in new[] { label, _dots })
        {
            t.FontFamily = Ui.GameFont;
            t.FontSize = Ui.Body * 1.5;
            t.FontWeight = FontWeights.Bold;
            t.Foreground = Ui.Ink;
        }
        _dots.Width = Ui.Body * 2;
        text.Children.Add(label);
        text.Children.Add(_dots);
        var stack = new StackPanel();
        stack.Children.Add(text);
        stack.Children.Add(_bar);
        Content = new Border
        {
            Background = Ui.Cream, BorderBrush = Ui.Ink, BorderThickness = new Thickness(px),
            Padding = new Thickness(5 * px, 4 * px, 5 * px, 5 * px), Child = stack,
        };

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

    private void Tick()
    {
        double t = (DateTime.Now - _start).TotalSeconds;
        int f = Math.Clamp((int)(t / _seconds * Frames), 0, Frames - 1);
        if (f != ShownFrame) { ShownFrame = f; _bar.Source = _frames[f]; }
        _dots.Text = new string('.', 1 + (int)(t / 0.5) % 3);   // . .. ... . .. ...
    }
}
