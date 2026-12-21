using System;

namespace Mecho;

// Първото пускане (подаръкът): мечокът не просто се появява, а влиза като в сценка.
// Леко наднича от десния ъгъл и пак се скрива. След 10 с от ъгъла (без да се вижда)
// идва балонче „Ъъъъм. Има ли Патутници тук?“, после „Добре, излизам.“ – и излиза
// оттам, откъдето бяха балончетата: „А! Здравей, Тут. Аз съм Мечо. Ще бъда твоя
// помощник.“ След това – обиколката „Как се живее с Мечо?“.
// Само за съвсем нов запис (FirstRunDone още не е вдигнат); прекъсне ли се – не се повтаря.
public sealed partial class PetWindow
{
    private bool _introPending;   // нов запис: при OnStart вместо поздрав – сценката
    private bool _intro;          // сценката тече (не се скита, не излиза в екрана сам)

    private void StartIntro()
    {
        _intro = true;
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

        Later(2.5, () => WalkTo(peek, () =>
        {
            _facingLeft = true;
            Play("idle", length: 1.8, after: () => WalkTo(gone, () =>
            {
                _facingLeft = true;
                Later(10, () =>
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
        Later(60, () => { if (_intro) EndIntro(); });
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
