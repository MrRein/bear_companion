using System;
using System.Collections.Generic;
using System.Linq;

namespace Mecho;

/// <summary>
/// За какво си говори мечокът, когато го цъкнеш. Първо проверява дали му трябва
/// нещо (храна, сън), иначе избира случайна тема (не същата като миналия път).
/// </summary>
public static class Conversations
{
    private static readonly Random Rng = new();
    private static int _lastTopic = -1;
    private static readonly Queue<int> Recent = new();   // да не се повтарят скоро

    private static ChatOption Reply(string label, string answer) => new(label, p => p.Say(answer, 5));

    private static string Pick(params string[] lines) => Lines.PickAny(lines);

    /// <summary>„Няма ли да правим нещо?“: мечо-доро, таймер, задача, бележка.</summary>
    public static ChatQuestion WorkOffer(PetWindow pet) => new($"Какво ще правим, {pet.Save.OwnerName}?",
        new ChatOption($"Мечо-доро ({pet.PomodoroMode.Focus} мин)", p => p.StartFocus()),
        new ChatOption("Таймер", p => p.OpenMenu(MenuWindow.PomodoroTab, workPart: 1)),
        new ChatOption("Ще запиша задача", p => p.OpenMenu(MenuWindow.TasksTab)),
        new ChatOption("Ще запиша бележка", p => p.OpenMenu(MenuWindow.NotesTab)),
        new ChatOption("Не сега", p => p.Cheer("Добре! Тук съм, ако потрябвам.")),
        new ChatOption("🌴 Днес не се работи", p => { p.SetWorkPlan(PetWindow.PlanNo); p.Say(R.Pick("plan.no", p.Save.OwnerName), 5); }));

    /// <summary>„Ще се работи ли днес?“ (веднъж на ден; „още не знам“ – пак по-късно).</summary>
    public static ChatQuestion WorkPlan(PetWindow pet, bool again) => new(R.Pick(again ? "plan.ask.again" : "plan.ask", pet.Save.OwnerName),
        new ChatOption("💪 Да, ще работим", p => { p.SetWorkPlan(PetWindow.PlanYes); p.Say(R.Pick("plan.yes", p.Save.OwnerName), 5); }),
        new ChatOption("🙂 Малко, по-леко", p => { p.SetWorkPlan(PetWindow.PlanLight); p.Say(R.Pick("plan.light", p.Save.OwnerName), 5); }),
        new ChatOption("🌴 Не, днес почивам", p => { p.SetWorkPlan(PetWindow.PlanNo); p.Say(R.Pick("plan.no", p.Save.OwnerName), 5); }),
        new ChatOption("🤔 Още не знам", p => { p.SetWorkPlan(PetWindow.PlanLater); p.Say(R.Pick("plan.later", p.Save.OwnerName), 4); }));

    /// <summary>Колко често при цъкане пита за храна по нивото на глада (1 – страшно … 6 – леко).</summary>
    internal static double HungerAskChance(int level) => level switch
    {
        1 => 0.35,
        2 => 0.2,
        3 => 0.08,
        _ => 0,      // „добре“ и нагоре (над 50) – не пита за храна при цъкане
    };

    /// <summary>Колко често при цъкане пита за сън/кафе по нивото на умората (само уморен – под 35).</summary>
    internal static double TiredAskChance(int level) => level switch
    {
        1 => 0.3,
        2 => 0.15,
        _ => 0,
    };

    /// <summary>
    /// Въпросникът (anketi.txt) и разговорите (razgovori.txt) – засега изключени: при цъкане
    /// са само вградените теми. true – пак се ползват.
    /// </summary>
    public const bool UseTextTalks = false;

    public static ChatQuestion Next(PetWindow pet)
    {
        var s = pet.Save;
        string name = s.OwnerName;

        if (pet.IsAsleep)
        {
            string when = pet.WakeText;
            return new ChatQuestion(Lines.Pick(Lines.PokedAsleep, name) + (when.Length > 0 ? $" (ще стане {when})" : ""),
                new ChatOption("☀️ Събуди го", p => p.WakeUp()),
                new ChatOption("🤫 Остави го да спи", _ => { }));
        }
        // Гладен: не всеки път пита за храна – колкото е по-гладен, толкова по-често;
        // а ако вече се готви (или храната го чака), изобщо не пита.
        if (!pet.FoodComing && PetWindow.NeedLevel(s.Fullness) is int level && Rng.NextDouble() < HungerAskChance(level))
            return Hungry(pet);
        // Странното желание: понякога, като го цъкнеш, си признава (и без да е много гладен).
        if (!pet.FoodComing && pet.OddCravingNow is { } odd && Rng.Next(3) == 0)
            return new ChatQuestion(pet.OddCravingLine(odd),
                new ChatOption($"{odd.Icon} Сготви {odd.Name.ToLowerInvariant()}", p => p.Cook(odd)),
                Reply("Наистина странно 😄", R.Any("craving.odd.no")));
        if (s.Energy < PetWindow.TiredBelow && PetWindow.NeedLevel(s.Energy) is int tired && Rng.NextDouble() < TiredAskChance(tired))
        {
            // Денем – дрямка за малко; вечер – лека нощ.
            int h = DateTime.Now.Hour;
            int nap = pet.NapMinutes;
            var options = new List<ChatOption>
            {
                PetWindow.LateForBed ? new("🌙 Лягай за деня", p => p.SleepForDay()) : new($"😴 Дремни {nap} мин", p => p.TakeNap(nap)),
            };
            // Най-много 2 неща за енергия (кафе, чай…) – случайни от тези, които може да направи.
            options.AddRange(Kitchen.Foods
                .Where(f => f.Energy > 0 && Kitchen.CanCook(f, s))
                .OrderBy(_ => Rng.Next())
                .Take(2)
                .Select(f => new ChatOption($"{f.Icon} {f.Name} ({Kitchen.CostOf(f, s)} 🌰)", p => p.Cook(f))));
            options.Add(Reply("Още малко, моля", "Добре… *клепачите му падат*"));
            return new ChatQuestion(R.Any("conv.tired"), options.ToArray());
        }
        if (pet.IsReading && Rng.Next(2) == 0)
        {
            return new ChatQuestion(R.Any("conv.reading"),
                new ChatOption("🚶 Да, стани", p => p.GetUp()),
                Reply("📖 Чети си", R.Any("conv.reading.keep")));
        }

        // Понякога – въпрос от въпросника (за Тут: как рисува, какво обича…).
        if (UseTextTalks && pet.MaybeSurvey() is { } survey) return survey;

        // Темите от convo.txt и обикновените разговори от razgovori.txt (без скорошните).
        var topics = Topics.Select(t => t.Ask)
            .Concat((UseTextTalks ? Talks.TopLevel : Array.Empty<Talks.Talk>()).Select(t => (Func<PetWindow, ChatQuestion>)(p => Talks.Ask(p, t))))
            .ToList();
        if (topics.Count == 0) return WorkOffer(pet);   // convo.txt е празен/изтрит
        int i, tries = 0;
        do i = Rng.Next(topics.Count);
        while ((i == _lastTopic || Recent.Contains(i)) && ++tries < 50);
        _lastTopic = i;
        Recent.Enqueue(i);
        while (Recent.Count > Math.Min(40, topics.Count / 2)) Recent.Dequeue();
        return topics[i](pet);
    }

    // ───────────────────────── Темите от assets/convo.txt ─────────────────────────

    public sealed record ConvoOption(string Label, string Reply, bool Always);

    /// <summary>Една тема (или вариант на тема: id#1, id#2…) от convo.txt.</summary>
    public sealed record ConvoTalk(string Id, string Group, string Name, string Question, ConvoOption[] Options, string? If, int Pick, string? Code);

    public static string ConvoPath => System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "convo.txt");

    private static Dictionary<string, ConvoTalk>? _convo;

    public static IReadOnlyDictionary<string, ConvoTalk> Convo => _convo ??= LoadConvo(ConvoPath);

    public static Dictionary<string, ConvoTalk> LoadConvo(string path)
    {
        var result = new Dictionary<string, ConvoTalk>();
        if (!System.IO.File.Exists(path)) return result;
        string? id = null, name = null, question = null, cond = null, code = null;
        int pick = 0;
        var options = new List<ConvoOption>();
        void Flush()
        {
            if (id != null && (code != null || (question != null && options.Count > 0)))
            {
                int hash = id.IndexOf('#');
                result[id] = new ConvoTalk(id, hash > 0 ? id[..hash] : id, name ?? id, question ?? "", options.ToArray(), cond, pick, code);
            }
            id = name = question = cond = code = null;
            pick = 0;
            options.Clear();
        }
        foreach (var raw in System.IO.File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("//")) continue;
            if (line.StartsWith("==="))
            {
                Flush();
                var parts = line[3..].Split('|', 2);
                id = parts[0].Trim();
                name = parts.Length > 1 ? parts[1].Trim() : null;
            }
            else if (line.StartsWith("@ако ")) cond = line[5..].Trim();
            else if (line.StartsWith("@избери ") && int.TryParse(line[8..].Trim(), out int n)) pick = n;
            else if (line.StartsWith("@код ")) code = line[5..].Trim();
            else if (line.StartsWith('?')) question = line[1..].Trim();
            else if (line.StartsWith('-') && line.Contains('|'))
            {
                int bar = line.IndexOf('|');
                string label = line[1..bar].Trim();
                bool always = label.StartsWith('*');
                options.Add(new ConvoOption(always ? label[1..].Trim() : label, line[(bar + 1)..].Trim(), always));
            }
        }
        Flush();
        return result;
    }

    /// <summary>Темите (без „_“ отпред – тях ги пита само друга тема) по реда във файла – и за Dev прозореца.</summary>
    internal static IReadOnlyList<(string Name, Func<PetWindow, ChatQuestion> Ask)> Topics =>
        Convo.Values.Where(t => !t.Group.StartsWith('_')).GroupBy(t => t.Group)
            .Select(g => (g.First().Name, (Func<PetWindow, ChatQuestion>)(p => AskGroup(p, g.Key)))).ToList();

    private static bool Passes(PetWindow pet, string? cond) => cond switch
    {
        null => true,
        "чете" => pet.IsReading,
        "не чете" => !pet.IsReading,
        "вечер" => DateTime.Now.Hour >= 17,
        "не вечер" => DateTime.Now.Hour < 17,
        _ => true,
    };

    /// <summary>Темата (един от вариантите ѝ, който пасва сега).</summary>
    private static ChatQuestion AskGroup(PetWindow pet, string group)
    {
        var fits = Convo.Values.Where(t => t.Group == group && Passes(pet, t.If)).ToList();
        return fits.Count == 0 ? WorkOffer(pet) : AskTalk(pet, fits[Rng.Next(fits.Count)]);
    }

    private static string Fill(PetWindow pet, string text) =>
        System.Text.RegularExpressions.Regex.Replace(
            text.Replace("{име}", pet.Save.OwnerName).Replace("{минути}", pet.PomodoroMode.Focus.ToString()),
            @"\[\[([^\]]+)\]\]", m => R.Has(m.Groups[1].Value) ? R.Pick(m.Groups[1].Value, pet.Save.OwnerName) : "");

    private static ChatQuestion AskTalk(PetWindow pet, ConvoTalk t)
    {
        if (t.Code == "най-вкусното") return Tastiest(pet);
        var options = t.Options;
        if (t.Pick > 0)
            options = options.Where(o => !o.Always).OrderBy(_ => Rng.Next()).Take(t.Pick).Concat(options.Where(o => o.Always)).ToArray();
        return new ChatQuestion(Fill(pet, t.Question), options.Select((o, i) => new ChatOption(o.Label, p => Answer(p, o, i + 1))).ToArray());
    }

    /// <summary>Избра бутона: прави действията (!…), казва отговора и пита следващото (>>).</summary>
    private static void Answer(PetWindow p, ConvoOption o, int place)
    {
        string reply = o.Reply.Replace("{N}", place.ToString());
        string? next = null;
        int arrow = reply.LastIndexOf(">>", StringComparison.Ordinal);
        if (arrow >= 0)
        {
            next = reply[(arrow + 2)..].Trim();
            reply = reply[..arrow].Trim();
        }
        var words = reply.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var actions = new List<string>();
        while (words.Count > 0 && words[^1].StartsWith('!') && words[^1].Length > 1)
        {
            actions.Insert(0, words[^1][1..]);
            words.RemoveAt(words.Count - 1);
        }
        string text = Fill(p, string.Join(' ', words));
        foreach (var a in actions)
            switch (a)
            {
                case "мечо-доро": p.StartFocus(); break;
                case "задачи": p.OpenMenu(MenuWindow.TasksTab); break;
                case "бележки": p.OpenMenu(MenuWindow.NotesTab); break;
                case "почивка": p.RestToo(); break;
                case "зар": p.RollDice(); break;
                case "прегръдка": p.Pet(invited: true); break;
                case "идея": p.Ask(Idea()); break;
                case "скица": p.Ask(SketchPrompt()); break;
                case "остани": p.StayHere(); break;
                case "стани": p.GetUp(); break;
            }
        if (text.Length > 0)
        {
            if (actions.Contains("радост")) p.Cheer(text);
            else p.Say(text, 4 + text.Length * 0.03);
        }
        if (next != null && Convo.TryGetValue(next, out var follow))
        {
            if (text.Length == 0) p.Ask(AskTalk(p, follow));
            else p.AskAfter(3.5 + text.Length * 0.04, AskTalk(p, follow));
        }
    }

    /// <summary>Обяд: „Ти няма ли да обядваш?“</summary>
    public static ChatQuestion Lunch() => new("Ти няма ли да обядваш?",
        Reply("🍽️ Да, сега ще ходя", "Хайде, трябва да се хапчи!"),
        Reply("✅ Вече обядвах", "Ааа, добре, аз се притесних."),
        Reply("🙅 Не, днес няма", "Неее, трябва да се храниш. Хапни, моля те."));

    /// <summary>Цъкнаха го, докато прави нещо: да спре ли.</summary>
    public static ChatQuestion StopAction(PetWindow pet, string what) => new(R.Any("conv.stop.ask").Replace("{какво}", what).Replace("{Какво}", Capital(what)),
        new ChatOption("■ Да, спри", p => { p.StopAction(); p.Say(R.Any("conv.stop.yes"), 3); }),
        Reply("Не, продължавай", R.Any("conv.stop.no")));

    public static ChatQuestion StopFocus(PetWindow pet)
    {
        bool pomodoro = pet.PomodoroFocus;
        int left = (int)Math.Ceiling((pomodoro ? pet.PomodoroLeft : pet.TimerLeft).TotalMinutes);
        return new ChatQuestion(pomodoro ? $"Остават {left} мин. от мечо-дорото. Искаш ли да спрем?" : $"Остават {left} мин. от работния таймер. Да го спрем ли?",
            new ChatOption("■ Да, спри го", p => { if (pomodoro) p.StopPomodoro(); else p.StopTimer(); }),
            Reply("🍯 Не, продължаваме", R.Any("conv.stopfocus.no")));
    }

    /// <summary>
    /// Гладен е: не всички храни, а най-много три – това, което му се яде днес,
    /// безплатните боровинки (ако храстът е дал) и нещо евтино. Ако няма нищо
    /// за готвене – казва, че трябва да поработят за лешници.
    /// </summary>
    private static ChatQuestion Hungry(PetWindow pet)
    {
        var s = pet.Save;
        var picks = new List<Food>();
        // Странното желание (ако е сега) – първо; после желанията за това хранене (същите като в „Желание“).
        var odd = pet.OddCravingNow;
        if (odd != null) picks.Add(odd);
        var wishes = pet.WishedFoods();
        picks.AddRange(wishes.Where(f => !picks.Contains(f)));
        var berries = Kitchen.Foods.First(f => f.Cost == 0);
        if (Kitchen.BerriesIn(s) == 0) picks.Add(berries);
        var cheap = Kitchen.Foods.Where(f => f.Cost > 0 && f.Fullness >= 10 && Kitchen.CanCook(f, s) && !picks.Contains(f))
            .OrderBy(f => Kitchen.CostOf(f, s)).FirstOrDefault();
        if (cheap != null && picks.Count < 3) picks.Add(cheap);
        var options = picks.Take(2).Select(f => new ChatOption(
                Kitchen.CostOf(f, s) == 0 ? $"{f.Icon} {f.Name} (безплатни)" : $"{f.Icon} {f.Name} ({Kitchen.CostOf(f, s)} 🌰)",
                p => p.Cook(f)))
            .ToList();
        options.Add(new ChatOption("🍳 Отвори кухнята", p => p.OpenMenu(MenuWindow.FoodTab)));
        options.Add(Reply("По-късно", "Добре… *къркор*"));
        bool nothing = picks.All(f => f.Cost == 0) && wishes.Length == 0;
        string ask = odd != null ? pet.OddCravingLine(odd)
            : wishes is { Length: > 0 } c
            ? R.Pick("hungry.craving", s.OwnerName).Replace("{ястие}", c[0].Name.ToLowerInvariant())
            : nothing ? R.Pick("hungry.nothing", s.OwnerName) : "Гладен съм… ще ме нахраниш ли?";
        return new ChatQuestion(ask, options.ToArray());
    }

    // ───────────────────────── Генератори (ползват се от convo.txt) ─────────────────────────

    /// <summary>Генератор на идеи: механика + тема + ограничение.</summary>
    public static ChatQuestion Idea()
    {
        string[] mechanics =
        {
            "зарове", "карти", "плочки", "поставяне на работници", "търг", "блъф",
            "събиране на комплекти", "строене на тесте", "рисуване", "пясъчен часовник",
        };
        string[] themes =
        {
            "пчели", "пирати", "зимен сън", "кухня", "космос", "горски пощальони",
            "изгубени чорапи", "дракони-готвачи", "библиотека", "пикник",
        };
        string[] limits =
        {
            "само един зар", "най-много 10 карти", "само за двама", "трае 5 минути", "без нито една дума",
            "всички печелят или губят заедно", "всеки ход е таен", "играе се на една салфетка",
        };
        string idea = $"Игра с {mechanics[Rng.Next(mechanics.Length)]} за {themes[Rng.Next(themes.Length)]}. " +
                      $"Ограничение: {limits[Rng.Next(limits.Length)]}.";
        return new ChatQuestion(idea,
            new ChatOption("🎲 Още една!", p => p.Ask(Idea())),
            new ChatOption("📝 Запиши я в бележките", p =>
            {
                p.AddNote("Идея", idea, pinned: true, quiet: true);
                p.Cheer("Записах я в бележките!");
            }),
            Reply("Стига толкова", "Добре! Отивам да я прототипирам."));
    }

    private static ChatQuestion Tastiest(PetWindow pet)
    {
        var options = Kitchen.Foods
            .Where(f => f.Fullness >= 10)
            .Take(4)
            .Select(f => Reply($"{f.Icon} {f.Name}", $"Знаех си! {f.Name} са най-вкусни!"))
            .ToList();
        options.Add(Reply("😋 Всичко!", "Ето затова те обичам."));
        return new ChatQuestion("Кое е най-вкусното на света?", options.ToArray());
    }

    /// <summary>Тема за скица: герой + действие + особеност.</summary>
    public static ChatQuestion SketchPrompt()
    {
        string[] who =
        {
            "Мечок", "Заек-пощальон", "Бибка-готвачка", "Сънлив бухал", "Таралеж-рокер", "Гномче-архитект",
            "Пчела-детектив", "Котка-астронавт", "Жаба-балерина", "Охлюв-състезател",
        };
        string[] doing =
        {
            "кара тротинетка", "пече мечешки картофки", "се крие от дъжда", "чете под одеялото", "танцува на маса",
            "лови пуканки с уста", "носи огромен пакет", "заспива на работа", "се оглежда в локва", "хвърля зар",
        };
        string[] twist =
        {
            "само с три цвята", "в 5 минути", "с една непрекъсната линия", "отгоре, като птица", "в стил стара гравюра",
            "като 4 кадъра анимация", "силует, без детайли", "с огромни емоции", "отдолу, като мравка", "в квадратче 3×3 см",
        };
        string prompt = $"{who[Rng.Next(who.Length)]} {doing[Rng.Next(doing.Length)]}. {Capital(twist[Rng.Next(twist.Length)])}.";
        return new ChatQuestion(prompt,
            new ChatOption("🎲 Друга тема", p => p.Ask(SketchPrompt())),
            new ChatOption("📝 Запиши я", p =>
            {
                p.AddNote("Тема за рисуване", prompt, pinned: true, quiet: true);
                p.Cheer("Записах я в бележките!");
            }),
            new ChatOption("🍯 Пусни мечо-доро", p => p.StartFocus()),
            Reply("Стига толкова", "Нарисувай я и ми я покажи!"));
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
}
