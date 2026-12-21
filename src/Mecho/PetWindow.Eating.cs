using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Mecho;

// Ядене: държи парчето в лапите и яде бавно, с паузи, както пие напитките.
// Хапва (eat се върти няколко пъти), после само държи храната (eat_hold),
// после пак хапва… С всяка хапка изчезват пиксели отгоре надолу (накрая – около
// половината), а размерът остава същият. Храната е в лапите:
// точката е в eat_cup.png / eat_hold_cup.png и се мести с лапите кадър по кадър.
public sealed partial class PetWindow
{
    private Food? _eating;
    private bool _eatingLast;
    private int _bitesLeft, _bitesTotal;
    private readonly System.Windows.Controls.Image _held = new() { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private readonly Dictionary<BitmapSource, (int X, int Y)?> _heldPoints = new();
    private BitmapSource? _heldWhole;   // храната цяла – от нея се махат изядените пиксели

    /// <summary>
    /// Яде или пие: не се прекъсва с други неща („Момент, сега ям.“). say=false –
    /// без приказка (когато мечокът сам щеше да почне нещо друго).
    /// </summary>
    internal bool BusyEating(bool say = true)
    {
        bool eat = _eating != null, drink = _inScene && _scene == Scenes.Drink;
        if (!eat && !drink) return false;
        if (say) Say(eat ? R.Any("busy.eat") : R.Any("busy.drink"), 2);
        return true;
    }

    private void StartEating(Food food, BitmapSource bite, bool last)
    {
        _held.Source = _heldWhole = bite;
        _eating = food;
        _eatingLast = last;
        _bitesTotal = _bitesLeft = food.Bites > 0 ? food.Bites : 4 + _rng.Next(3);
        EatHold(1.5 + _rng.NextDouble());
    }

    private double _lastMealClick = -100;

    /// <summary>
    /// Яде или пие и го цъкнат два пъти бързо: „Да доям ли бързо?“ (за всяка храна и
    /// напитка). Да – изяжда/изпива я наведнъж (ситостта и без това вече я е получил).
    /// </summary>
    private bool OfferFinishQuick()
    {
        bool eating = _eating != null, drinking = _inScene && _scene == Scenes.Drink && _drinkFood != null;
        if (!eating && !drinking) return false;
        if (Now - _lastMealClick > 0.45)
        {
            _lastMealClick = Now;
            return false;   // първото цъкане – както досега („Момент, сега ям.“)
        }
        _lastMealClick = -100;
        Ask(new ChatQuestion(drinking ? "Да допия ли бързо?" : "Да доям ли бързо?",
            new ChatOption(drinking ? "Да, допий го" : "Да, дояж го", p => p.FinishMealQuick()),
            new ChatOption("Не, спокойно", _ => { })));
        return true;
    }

    /// <summary>Дояжда/допива наведнъж.</summary>
    internal void FinishMealQuick()
    {
        if (_eating != null)
        {
            Say("*ням-ням-ням* Готово!", 2);
            _afterAction = null;
            _bitesLeft = 0;
            SetIdle();
            EatDone();
        }
        else if (_inScene && _scene == Scenes.Drink && _drinkFood != null)
        {
            Say("*глът-глът* Готово!", 2);
            FinishDrink();
        }
    }

    /// <summary>Пауза: само държи храната (2–6 секунди), после хапва.</summary>
    private void EatHold(double seconds) => Play("eat_hold", length: seconds, after: EatBite);

    /// <summary>Една хапка: дъвче (анимацията – вдига храната и сдъвква три пъти – веднъж или два пъти).</summary>
    private void EatBite()
    {
        if (_eating is not { } food) return;
        if (_rng.Next(3) == 0) Say(Lines.Pick(FoodTalk.For(food).Chew, _save.OwnerName), 2);
        Play("eat", length: _lib.Get("eat").Duration * (1 + _rng.Next(2)), after: () =>
        {
            if (--_bitesLeft > 0)
            {
                if (_heldWhole != null) _held.Source = Nibbled(_heldWhole, 1 - (double)_bitesLeft / _bitesTotal);
                EatHold(2.5 + _rng.NextDouble() * 3.5);
            }
            else EatDone();
        });
    }

    private void EatDone()
    {
        var food = _eating;
        _eating = null;
        _held.Source = _heldWhole = null;
        if (food == null) return;
        if (_eatingLast && _food.Count == 0)
        {
            FinishedAll(food);
            Play("dance", length: 3);
        }
        // Изяде едно парче, а има още: понякога казва нещо кратко.
        else if (R.Has("ate.piece") && _rng.Next(10) < 3) Say(R.Pick("ate.piece", _save.OwnerName), 3);   // махнат раздел = мълчи
    }

    /// <summary>
    /// Отхапаното: от eaten 0 (цяло) до 1 (изядено) се махат до половината пиксели,
    /// отгоре надолу, но разбъркано (не по права линия). Редът е винаги един и същ за
    /// една рисунка. Прави се веднъж на хапка (4–6 пъти на ядене) – не забавя.
    /// </summary>
    private static BitmapSource Nibbled(BitmapSource whole, double eaten)
    {
        var src = whole.Format == System.Windows.Media.PixelFormats.Bgra32 ? whole
            : new FormatConvertedBitmap(whole, System.Windows.Media.PixelFormats.Bgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight;
        var px = new uint[w * h];
        src.CopyPixels(px, w * 4, 0);
        var rng = new Random(w * 7919 + h);
        var order = Enumerable.Range(0, px.Length).Where(i => px[i] >> 24 != 0)
            .Select(i => (i, key: i / w + rng.NextDouble() * 3)).OrderBy(p => p.key).Select(p => p.i).ToList();
        int gone = (int)Math.Round(Math.Clamp(eaten, 0, 1) * 0.5 * order.Count);
        for (int k = 0; k < gone; k++) px[order[k]] = 0;
        var bmp = BitmapSource.Create(w, h, whole.DpiX, whole.DpiY, System.Windows.Media.PixelFormats.Bgra32, null, px, w * 4);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>Изяде (или изпи) всичко: благодари за обяда/вечерята или казва нещо за яденето.</summary>
    private void FinishedAll(Food food)
    {
        Joy(JoyFed);
        CoreEngine.Bus.Publish(new Mecho.Core.FoodEaten(food.Id, Whole: true));
        TookMedicine(food);
        // Странното желание: доволен е, че Тут го е разбрала (и то вече не се иска).
        if (OddCravingNow?.Id == food.Id)
        {
            _save.OddCraving = "";
            Emote("heart", 4);
            Say(R.Pick("craving.odd.done", _save.OwnerName).Replace("{ястие}", food.Name.ToLowerInvariant()), 5);
            FulfillWish(food);
            WishFed();
            return;
        }
        // Каквото му се ядеше (точно това ястие или вид – супа, сандвич…): брои се като желание.
        bool wished = Wishes().Contains(food);
        bool group = GroupWish is { } g && g.Foods.Contains(food.Id);
        if (group) _save.FoodGroupUntil = DateTime.MinValue;
        bool thanked = (wished || group) && WishThanks(food);
        if (!thanked && !ThankForMeal()) Say(DoneLine(food), 4);
        FulfillWish(food);
        if (wished || group) WishFed();
    }

    /// <summary>
    /// Каквото му се иска сега (сърчицата в „Храна“ и разделът „Желание“). Всяка сутрин –
    /// нов списък: любимото за деня и в някои дни още едно-две. Изпълненото се маха;
    /// понякога след ядене се появява ново (за следващото хранене).
    /// </summary>
    public Food[] Wishes()
    {
        EnsureWishes();
        SpawnDueWishes();
        // Само докато трае (до края на храненето, за което се е появило) и ако може да се сготви сега.
        var now = DateTime.Now;
        return _save.WishList.Select(id => Kitchen.Foods.FirstOrDefault(f => f.Id == id))
            .Where(f => f != null && Kitchen.CanCook(f, _save)
                && _save.WishUntil.TryGetValue(f.Id, out var until) && until > now).ToArray()!;
    }

    /// <summary>
    /// Нов ден: желанията не са гарантирани – като събитие. Колко ще има днес: 0 (54%),
    /// 1 (36%), 2 (8%), 3 (2%), всяко в случаен час (7:30–20:30, поне час и половина
    /// едно от друго). Какво му се иска се решава чак тогава (SpawnDueWishes) – по храненето
    /// в този час и по това колко е гладен. Понякога – и тайно „странно“ желание.
    /// </summary>
    private void EnsureWishes()
    {
        string today = DayKey(DateTime.Today) + "|events";
        if (_save.WishDay == today) return;
        double roll = _rng.NextDouble();
        int count = roll < 0.54 ? 0 : roll < 0.90 ? 1 : roll < 0.98 ? 2 : 3;
        var times = new List<int>();   // минути от полунощ
        for (int tries = 0; times.Count < count && tries < 200; tries++)
        {
            int m = 7 * 60 + 30 + _rng.Next(13 * 60);
            if (times.All(t => Math.Abs(t - m) >= 90)) times.Add(m);
        }
        times.Sort();
        _save.WishTimes = string.Join(",", times);
        _save.WishUntil.Clear();
        CoreEngine.Bus.Send(new Mecho.Core.SetWishes(today, Array.Empty<string>()));
        var can = Kitchen.Foods.Where(f => f.Cost > 0 && f.Fullness >= 5 && Kitchen.Regular(f) && Kitchen.CanCook(f, _save)).ToList();
        PickOddCraving(today, can);
    }

    /// <summary>Дошъл ли е часът на някое от днешните желания: появява се (и го казва).</summary>
    private void SpawnDueWishes()
    {
        if (_save.WishTimes.Length == 0) return;
        var now = DateTime.Now;
        int minute = now.Hour * 60 + now.Minute;
        var times = _save.WishTimes.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).OrderBy(t => t).ToList();
        if (times[0] > minute) return;
        // Закъсняло с над 2 ч (беше спряна, зает, или имаше друго желание) – просто не се е случило.
        if (minute - times[0] > 120)
        {
            _save.WishTimes = string.Join(",", times.Skip(1));
            return;
        }
        // Само едно желание наведнъж: има ли друго (или е зает) – изчаква.
        if (AnyWant || !FreeForWish) return;
        _save.WishTimes = string.Join(",", times.Skip(1));
        SpawnWish(now, announce: true);
    }

    /// <summary>Има ли сега някакво желание (храна, вид храна, гушка, занимание) – тогава ново не идва.</summary>
    private bool AnyWant
    {
        get
        {
            var now = DateTime.Now;
            bool food = _save.WishList.Any(id => _save.WishUntil.TryGetValue(id, out var until) && until > now);
            return food || GroupWish != null || WantsPetting || CurrentDesire != null || now < _save.WishPauseUntil;
        }
    }

    /// <summary>
    /// Ново желание сега: логично за това хранене (закуска/обяд/вечеря/между храненията) и
    /// според глада – много гладен иска нещо солидно, леко гладен – нещо малко.
    /// </summary>
    internal Food? SpawnWish(DateTime now, bool announce)
    {
        EnsureWishes();   // първо днешният ден (иначе подреждането му би изтрило това желание)
        var meal = Kitchen.MealAt(now);
        // Много гладен: половината пъти иска вид храна (супа, сандвич, пица, нещо месно), не точно ястие.
        if (_save.Fullness < 25 && GroupWish == null && _rng.Next(2) == 0)
        {
            var groups = Kitchen.Groups.Where(g => g.Foods.Any(id => Kitchen.Foods.FirstOrDefault(f => f.Id == id) is { } f && Kitchen.CanCook(f, _save))).ToList();
            if (groups.Count > 0)
            {
                var g = groups[_rng.Next(groups.Count)];
                _save.FoodGroup = g.Id;
                _save.FoodGroupUntil = meal switch
                {
                    Kitchen.Meal.Breakfast => now.Date.AddHours(10.5),
                    Kitchen.Meal.Lunch => now.Date.AddHours(14.5),
                    Kitchen.Meal.Dinner => now.Date.AddHours(21),
                    _ => now.AddHours(2),
                };
                Persist();
                NotifyCare();
                if (announce && !IsQuiet && !IsAsleep && !InFocus)
                    Later(2, () =>
                    {
                        Mutter(R.Pick("wish.group." + g.Id, _save.OwnerName), 5);
                        Emote("hungry", 3);
                    });
                return Kitchen.Foods.First(f => f.Id == g.Foods.First(id => Kitchen.Foods.FirstOrDefault(x => x.Id == id) is { } x && Kitchen.CanCook(x, _save)));
            }
        }
        var can = Kitchen.Foods.Where(f => f.Cost > 0 && f.Fullness >= 2 && Kitchen.Regular(f) && Kitchen.CanCook(f, _save)
            && (Kitchen.MealsOf(f) & meal) != 0 && !_save.WishList.Contains(f.Id)).ToList();
        if (can.Count == 0) return null;
        double full = _save.Fullness;
        var fits = can.Where(f => full < 35 ? f.Fullness >= 30 : full < 65 ? f.Fullness is >= 12 and <= 35 : f.Fullness <= 15).ToList();
        if (fits.Count == 0) fits = can;
        var food = fits[_rng.Next(fits.Count)];
        if (!CoreEngine.Bus.Send(new Mecho.Core.AddWish(food.Id)).Ok) return null;
        // Трае до края на храненето (между храненията – два часа).
        var day = now.Date;
        _save.WishUntil[food.Id] = meal switch
        {
            Kitchen.Meal.Breakfast => day.AddHours(10.5),
            Kitchen.Meal.Lunch => day.AddHours(14.5),
            Kitchen.Meal.Dinner => day.AddHours(21),
            _ => now.AddHours(2),
        };
        Persist();
        NotifyCare();
        if (announce && !IsQuiet && !IsAsleep && !InFocus)
            Later(2, () =>
            {
                Mutter(R.Pick("wish.appear", _save.OwnerName).Replace("{ястие}", food.Name.ToLowerInvariant()), 5);
                Emote("hungry", 3);
            });
        return food;
    }

    // ── Странното желание ──

    /// <summary>
    /// Понякога (1 от 4 дни) за едно хранене му се яде нещо съвсем не на място (сладолед
    /// за закуска, пица следобед…). Не пише никъде – само го казва, като го цъкнеш или сам.
    /// </summary>
    private void PickOddCraving(string day, List<Food> can)
    {
        _save.OddCravingDay = day;
        _save.OddCraving = "";
        if (_rng.Next(4) != 0) return;
        var meal = new[] { Kitchen.Meal.Breakfast, Kitchen.Meal.Lunch, Kitchen.Meal.Dinner, Kitchen.Meal.Snack }[_rng.Next(4)];
        var odd = can.Where(f => (Kitchen.MealsOf(f) & meal) == 0 && !_save.WishList.Contains(f.Id)).ToList();
        if (odd.Count == 0) return;
        _save.OddCraving = odd[_rng.Next(odd.Count)].Id;
        _save.OddCravingMeal = (int)meal;
    }

    /// <summary>Странното желание – само в своето хранене, ако още не го е изял и може да се сготви.</summary>
    internal Food? OddCravingNow
    {
        get
        {
            EnsureWishes();
            if (_save.OddCraving.Length == 0 || _save.OddCravingDay != _save.WishDay) return null;
            if ((int)Kitchen.MealAt(DateTime.Now) != _save.OddCravingMeal) return null;
            var f = Kitchen.Foods.FirstOrDefault(x => x.Id == _save.OddCraving);
            return f != null && Kitchen.CanCook(f, _save) ? f : null;
        }
    }

    /// <summary>„Малко странно, но много ми се яде …“</summary>
    internal string OddCravingLine(Food f) => R.Pick("craving.odd", _save.OwnerName).Replace("{ястие}", f.Name.ToLowerInvariant());

    /// <summary>Получи желаното: маха го от списъка; понякога (рядко) му се дояжда нещо друго за следващия път.</summary>
    private void FulfillWish(Food food)
    {
        EnsureWishes();
        if (!CoreEngine.Bus.Send(new Mecho.Core.FulfillWish(food.Id)).Ok) return;
        Persist();
        NotifyCare();
    }

    /// <summary>
    /// Даде му каквото искаше: много рядко (5%, до 2 пъти на ден) ти връща страница от
    /// готварската книга, която пазеше. Лешниците идват от общата награда за желания.
    /// </summary>
    private bool WishThanks(Food food)
    {
        if (TodayRec.WishGifts >= 2 || _rng.NextDouble() >= 0.05 || Recipes.Next(_save) == null) return false;
        TodayRec.WishGifts++;
        string page = FindRecipePage();
        Say(Fill("wish.page", ("ястие", food.Name.ToLowerInvariant())) + page, 7);
        Emote("heart", 4);
        return true;
    }

    /// <summary>Изяде желаното ястие (или вид): доволен е и се брои в наградата за желания.</summary>
    private void WishFed()
    {
        TodayRec.DesiresMet++;
        WishPause();
        NoteContent();
        Emote("heart", 4);
        CountWish();
        Persist();
        NotifyCare();
    }

    // ── Вид храна, когато е много гладен („Иска супа“) ──

    /// <summary>Видът храна, който иска сега (докато трае и ако има какво да се сготви), или null.</summary>
    public Kitchen.FoodGroup? GroupWish =>
        Kitchen.GroupById(_save.FoodGroup) is { } g && DateTime.Now < _save.FoodGroupUntil
        && g.Foods.Any(id => Kitchen.Foods.FirstOrDefault(f => f.Id == id) is { } f && Kitchen.CanCook(f, _save)) ? g : null;

    /// <summary>
    /// Всичко, което сега би го зарадвало: желаните ястия, видът (всички супи…), а ако му се
    /// снаква / иска топло за пиене – и тези. За сърчицата в „Храна“ и раздела „Желания“.
    /// </summary>
    public Food[] WishedFoods()
    {
        var list = Wishes().ToList();
        void Add(Func<Food, bool> fits)
        {
            foreach (var f in Kitchen.Foods.Where(f => Kitchen.Regular(f) && Kitchen.CanCook(f, _save) && fits(f)))
                if (!list.Contains(f)) list.Add(f);
        }
        if (GroupWish is { } g) Add(f => g.Foods.Contains(f.Id));
        if (CurrentDesire == "snack") Add(Kitchen.IsSnack);
        if (CurrentDesire == "hotdrink") Add(Kitchen.IsHotDrink);
        return list.ToArray();
    }

    /// <summary>
    /// Изяде/изпи: понякога за точно това ядене, понякога общо („Беше вкусно!“).
    /// Ако и след това е под половината сит (и няма още храна на екрана) – казва, че
    /// още е гладен: след напитка „Сега бих хапнал нещо“, след ядене „Мм… още едно?“.
    /// </summary>
    private string DoneLine(Food food) =>
        _save.Fullness < StillHungryBelow && _food.Count == 0 && _cook == null && _pendingCook == null
            ? R.Pick(IsDrink(food) ? "drank.hungry" : "ate.stillhungry", _save.OwnerName)
            : DoneLineAny(food);

    /// <summary>Под толкова ситост след яденето още му се яде.</summary>
    internal const double StillHungryBelow = 50;

    private string DoneLineAny(Food food) => Wishes().Contains(food)
        ? R.Pick("craving.done", _save.OwnerName).Replace("{ястие}", food.Name.ToLowerInvariant())
        : _rng.Next(5) > 0 && FoodTalk.For(food).Done.Length > 0
        ? Lines.Pick(FoodTalk.For(food).Done, _save.OwnerName)
        : R.Pick(IsDrink(food) ? "drank.done" : "ate.done", _save.OwnerName);

    /// <summary>
    /// Храната в лапите: средата ѝ е на точката за този кадър; с всяка хапка е
    /// по-малка.
    /// </summary>
    private Rect HeldRect(Rect bear)
    {
        // Пие: рисунката на напитката (food_latte…) в лапата, на същата точка _cup.
        bool drinking = _cup != null && _anim.StartsWith("sit_drinking");
        if (drinking && _lib.GetProp(_cup!, 16, 16, 0).Image is var cup && !ReferenceEquals(_held.Source, cup)) _held.Source = cup;
        bool on = drinking || _anim is "eat" or "eat_hold" && _heldWhole != null && _held.Source != null && _state is BearState.Busy or BearState.Drag or BearState.Falling;
        _held.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (!on) return Rect.Empty;
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(_held, System.Windows.Media.BitmapScalingMode.NearestNeighbor);
        var img = (BitmapSource)_held.Source!;
        const double scale = 0.8;   // не се смалява – изяденото се маха като пиксели (Nibbled)
        double w = img.PixelWidth * PixelSize * scale, h = img.PixelHeight * PixelSize * scale;
        _held.Width = w;
        _held.Height = h;

        var (px, py) = HeldPoint() ?? (16, 21);
        if (_facingLeft) px = _lib.FrameWidth - 1 - px;
        double cx = bear.Left + (px + 0.5) * PixelSize, cy = bear.Top + (py + 0.5) * PixelSize;
        return new Rect(cx - w / 2, cy - h / 2, w, h);
    }

    /// <summary>Точката за храната в текущия кадър (от eat_cup.png).</summary>
    private (int X, int Y)? HeldPoint()
    {
        var strip = _lib.Layer(_anim, "cup");
        if (strip == null || strip.Length == 0) return null;
        var frame = strip[_lib.Get(_anim).IndexAt(_animTime) % strip.Length];
        if (_heldPoints.TryGetValue(frame, out var point)) return point;
        point = Dresser.FirstPoint(frame);
        _heldPoints[frame] = point;
        return point;
    }
}
