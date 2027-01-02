using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Mecho;

/// <summary>
/// „Mecho.exe --selftest“: пуска мечока с всичко отключено и минава през менюто,
/// магазина, кътчетата, готвенето и гардероба. Всяка грешка се записва в
/// selftest.log и изходният код е 1. GitHub Actions го пуска преди всяка нова
/// версия, за да не излезе версия, която пада.
/// </summary>
public static class SelfTest
{
    public static string LogPath => Path.Combine(SaveData.Folder, "selftest.log");

    /// <summary>Тече самопроверка (тогава обиколката не се пуска сама).</summary>
    public static bool Running { get; private set; }

    public static int Run()
    {
        Running = true;
        Directory.CreateDirectory(SaveData.Folder);
        File.WriteAllText(LogPath, "");
        var errors = new List<string>();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        PixelLook.Register();
        app.DispatcherUnhandledException += (_, e) =>
        {
            errors.Add(e.Exception.ToString());
            Log("ГРЕШКА: " + e.Exception);
            e.Handled = true;
        };
        app.Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                await Steps(errors);
            }
            catch (Exception ex)
            {
                errors.Add(ex.ToString());
                Log("ГРЕШКА: " + ex);
            }
            // Кои картинки на менюто изобщо се показаха (за чистене на неползваните).
            Log("ползвани спрайтове: " + string.Join(" ", UiSkin.Used.OrderBy(n => n)));
            Log(errors.Count == 0 ? "OK" : $"{errors.Count} грешки");
            // Накрая пак – само първият ред на всяка (иначе се губят в дългия лог).
            foreach (var e in errors) Log("  ✗ " + e.Split('\n')[0].Trim());
            app.Shutdown(errors.Count == 0 ? 0 : 1);
        });
        // Ако нещо увисне, след 14 минути спираме с грешка.
        var watchdog = new DispatcherTimer { Interval = TimeSpan.FromMinutes(14) };
        watchdog.Tick += (_, _) =>
        {
            Log("ГРЕШКА: тестът увисна");
            app.Shutdown(2);
        };
        watchdog.Start();
        // И от друга нишка: ако самият прозорец е увиснал (тогава горният не тиктака),
        // след 11 минути записва докъде е стигнал и спира – логът се вижда в CI.
        var hardStop = new System.Threading.Timer(_ =>
        {
            Log("ГРЕШКА: тестът увисна (стъпката по-горе не свърши)");
            Environment.Exit(3);
        }, null, TimeSpan.FromMinutes(11), System.Threading.Timeout.InfiniteTimeSpan);
        int code = app.Run();
        hardStop.Dispose();
        return code;
    }

    public static void Log(string line)
    {
        Console.WriteLine(line);
        try { File.AppendAllText(LogPath, line + Environment.NewLine); }
        catch (Exception) { }
    }

    private static async Task Steps(List<string> errors)
    {
        var save = new SaveData { Hazelnuts = 10000, FirstRunDone = true, StartWithWindows = false };
        var pet = new PetWindow(save);
        pet.Show();
        await Step("старт", () => { }, 1500);
        // Обновяването трие само файловете от старата версия, които новата няма.
        await Step("обновяване: стари файлове", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "MechoUpdateTest");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string app = Path.Combine(root, "app"), fresh = Path.Combine(root, "new");
            void Put(string dir, params string[] files)
            {
                foreach (var f in files)
                {
                    string path = Path.Combine(dir, f);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, "x");
                }
            }
            Put(fresh, "Mecho.exe", "assets/ui/menu/default/tab.png");
            File.WriteAllLines(Path.Combine(fresh, "files.txt"), new[] { "Mecho.exe", "assets/ui/menu/default/tab.png", "files.txt" });
            // По-стара версия без files.txt: трие се само ненужното в assets.
            Put(app, "Mecho.exe", "notes.txt", "assets/ui/skin/tab.png", "assets/ui/menu/default/tab.png");
            var gone = Updater.Obsolete(app, fresh).Select(x => x.Replace('\\', '/')).ToArray();
            if (gone.Length != 1 || gone[0] != "assets/ui/skin/tab.png") throw new Exception("без списък: " + string.Join(", ", gone));
            // Със стар files.txt: трие се каквото е било там, а го няма в новата; нищо извън папката.
            File.WriteAllLines(Path.Combine(app, "files.txt"), new[] { "Mecho.exe", "old.dll", "assets/ui/skin/tab.png", "../outside.txt", "files.txt" });
            // Файл в assets, който го няма и в стария списък (от много стара версия/сложен на ръка) – също се маха.
            Put(app, "assets/stray/old.png");
            gone = Updater.Obsolete(app, fresh).Select(x => x.Replace('\\', '/')).OrderBy(x => x).ToArray();
            if (string.Join("|", gone) != "assets/stray/old.png|assets/ui/skin/tab.png|old.dll") throw new Exception("със списък: " + string.Join(", ", gone));
            Directory.Delete(root, true);
        }, 100);
        await Step("жив Мечо: хроника и мисли", () =>
        {
            int before = pet.Journal.Moments.Count;
            pet.Remember("selftest", 2, ("какво", "проба"));
            if (pet.Journal.Moments.Count != before + 1 || pet.Journal.LastOf("selftest")?.Fact("какво") != "проба") throw new Exception("хрониката не запомни");
            if (pet.Journal.FirstDay == DateTime.MinValue) throw new Exception("няма първи ден");
            if (pet.Think("няма.такъв.ключ", 10)) throw new Exception("мисъл без реплики не бива да чака");
            var talk = Mecho.Engine.CoreSetup.Talk ?? throw new Exception("няма режисьор");
            string said = "";
            pet.CoreEngine.Bus.Subscribe<Mecho.Core.SpeakNow>(new object(), s => said = s.Thought.Key);
            pet.CoreEngine.Bus.Send(new Mecho.Core.Think("dev.test", 10));
            talk.Tick();
            if (said != "dev.test") throw new Exception("важната мисъл не се каза");
            // Наблюденията (фаза 3): модулът е вътре и знае какво става.
            if (Mecho.Engine.CoreSetup.Care?.Context is not { } careCtx || careCtx().Now.Date != DateTime.Today) throw new Exception("наблюденията нямат обстановка");
            if (pet.CoreEngine.Bus.Send(new Mecho.Core.Think("care.badday", 4)).Ok != R.Has("care.badday")) throw new Exception("мисъл без реплики не бива да чака (от ядрото)");
            pet.CoreEngine.Bus.Send(new Mecho.Core.ClearThoughts());
            // Мнението: таговете се четат, модулът е вътре, ястие с тегло „heavy“ сутрин мрънка/отказва.
            if (Mecho.Engine.CoreSetup.Opinion is not { } op) throw new Exception("няма модул за мнение");
            if (!PetWindow.HasOpinionTag("food:soup_veg", "heavy") || !PetWindow.HasOpinionTag("cloth:hoodie", "warm")) throw new Exception("opinion.json не се чете");
            var breakfast = new Mecho.Core.OpinionInput("cook", "soup_veg", new HashSet<string> { "heavy" }, DateTime.Today.AddHours(8), 70, 70, false, false, false);
            if (op.Evaluate(breakfast).Stance is not (Mecho.Core.Stance.Grumbles or Mecho.Core.Stance.Refuses)) throw new Exception("манджа на закуска – без мнение");
            // Откъде е: наградата от сандъчето помни сандъчето.
            if (Clothes.All.FirstOrDefault(g => !g.Hidden && g.Price > 0 && !pet.Save.OwnedClothes.Contains(g.Id)) is { } cloth)
            {
                bool wardrobe = pet.Save.Owned.Contains(Kitchen.Wardrobe);
                if (!wardrobe) pet.Save.Owned.Add(Kitchen.Wardrobe);
                pet.SelfTestGrant("cloth:" + cloth.Id, "от сандъчето на „Проба“");
                if (pet.Journal.OriginOf(cloth.Id)?.From != "от сандъчето на „Проба“") throw new Exception("не помни откъде е дрехата: " + pet.Journal.OriginOf(cloth.Id)?.From);
                if (pet.OriginNote(cloth.Id) is not { } note || !note.StartsWith("От сандъчето")) throw new Exception("няма подсказка откъде е");
                pet.Save.OwnedClothes.Remove(cloth.Id);
                if (!wardrobe) pet.Save.Owned.Remove(Kitchen.Wardrobe);
            }
        }, 300);
        await Step("проект: нов мечок почва без проект – само зинчето", () =>
        {
            var s = pet.Save;
            var keep = (s.ProjectType, s.GuidedStart, s.ProjectPaid, s.ProjectPoints, s.HallOfFame.ToList());
            s.ProjectType = ""; s.GuidedStart = true; s.HallOfFame.Clear();
            if (pet.HasActiveProject || !pet.NoProject) throw new Exception("нов мечок, а има проект");
            if (pet.ProjectChoices.Count != 1 || pet.ProjectChoices[0] != PetWindow.ZineProject) throw new Exception("в началото трябва да е само зинчето");
            pet.StartProject(PetWindow.ZineProject);
            if (!pet.HasActiveProject || pet.ProjectStages.Length != 6) throw new Exception("зинчето не почна");
            if (pet.ProjectTier(5) != 'X' || pet.ProjectTier(0) != 'N') throw new Exception("сандъчетата на зинчето: " + s.ProjectTiers);
            // Първо бюрото, второ гардеробът (и стативът за рисунките), трето магазинът.
            if (!pet.ProjectRewardPlan(0).Contains("up:" + Kitchen.Desk) || !pet.ProjectRewardPlan(1).Contains("up:" + Kitchen.Easel)
                || !pet.ProjectRewardPlan(1).Contains("up:" + Kitchen.Wardrobe) || !PetWindow.RewardItems(pet.ProjectRewardPlan(2)).Contains("shop"))
                throw new Exception("наградите на зинчето");
            if (DailyOffer.ShopOpen(s)) throw new Exception("нов мечок, а магазинът е отворен преди третото сандъче");
            if (!PetWindow.RewardItems(pet.ProjectRewardPlan(5)).Contains("goal")) throw new Exception("първият проект не показва „Мечо цел“");
            if (!pet.ProjectRewardPlan(5).Contains("rank:wood_1")) throw new Exception("във финалното сандъче няма награда за проект (дървено жълъдче I)");
            if (PetWindow.RankFor(1) != "wood_1" || PetWindow.RankFor(4) != "wood_4" || PetWindow.RankFor(5) != "stone_1" || PetWindow.RankFor(9) != "bronze_1" || PetWindow.RankFor(12) != "bronze_4"
                || PetWindow.RankFor(80) != "bronze_4")
                throw new Exception("наградите за проекти по брой");
            if (PetWindow.RankTiers.Length != 12 || PetWindow.RankName("stone_2") != "Каменно жълъдче II" || PetWindow.RankNormalize("ruby_3") != "bronze_4" || PetWindow.RankNormalize("mythril") != "bronze_4")
                throw new Exception("жълъдчетата: имена/стари значки");
            foreach (var (tid, _) in PetWindow.RankTiers)
                if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "assets", "ui", PetWindow.RankIcon(tid) + ".png"))) throw new Exception("липсва картинка " + tid);
            int pages = Enumerable.Range(0, 6).Sum(i => PetWindow.RewardItems(pet.ProjectRewardPlan(i)).Count(x => x == "page"));
            if (pages != Recipes.Pages) throw new Exception("страниците рецепта в зинчето: " + pages + " (първата рецепта трябва да е в зинчето)");
            // След първия проект – изборът е от всички видове.
            s.HallOfFame.Add(new FameEntry { Kind = "Зинче с рисунки", Type = "zine", Name = "Проба" });
            if (pet.ProjectChoices.Count < 2) throw new Exception("след първото зинче няма избор");
            (s.ProjectType, s.GuidedStart, s.ProjectPaid, s.ProjectPoints) = (keep.Item1, keep.Item2, keep.Item3, keep.Item4);
            s.HallOfFame.Clear(); s.HallOfFame.AddRange(keep.Item5);
            s.ProjectPlan.Clear(); s.ProjectTiers = ""; s.ProjectGot.Clear();
        }, 100);
        await Step("loot_list: рядкост и цени", () =>
        {
            foreach (var c in PetWindow.AllLootCodes().Where(c => Rarities.PriceGroup(c) != null))
                if (Loot.RarityOf(c) == null) throw new Exception("няма рядкост: " + c);
            var tee = Clothes.All.First(g => g.Id == "tee_red");
            int want = Loot.SettingInt("цена дрехи " + Rarities.Name(Loot.RarityOf("cloth:tee_red")!.Value), -1);
            if (tee.Price != want) throw new Exception($"цената на дрехата не е по рядкостта: {tee.Price} ≠ {want}");
            if (Backdrops.All[0].Price != 0 || Furniture.Catalog[Kitchen.Couch][0].Price != 0) throw new Exception("безплатното стана платено");
            // Безценното в офертата е рядко, обикновеното – често.
            var rng = new Random(7);
            var codes = Loot.Rows.Where(r => r.Code.StartsWith("cloth:")).Select(r => r.Code).ToList();
            int legend = 0, common = 0;
            for (int i = 0; i < 4000; i++)
            {
                var r = Loot.RarityOf(Loot.RollByRarity(Loot.Offer, codes, rng)!);
                if (r == Rarity.Legendary) legend++;
                if (r == Rarity.Common) common++;
            }
            if (legend > 4000 * 0.04 || common < 4000 * 0.4) throw new Exception($"офертата: безценни {legend}, обикновени {common} от 4000");
        }, 100);
        await Step("loot_list: всички предмети", () =>
        {
            if (Loot.LoadError != null) throw new Exception("loot_list.xlsx не се чете: " + Loot.LoadError);
            var codes = Loot.Rows.Select(r => r.Code).ToHashSet();
            var missing = PetWindow.AllLootCodes().Where(c => !codes.Contains(c)).ToList();
            if (missing.Count > 0) throw new Exception("липсват в loot_list (пусни tools/make_loot_list.py): " + string.Join(", ", missing));
            // Скиновете без рисунка са извън играта, но редовете им остават в таблицата (за когато се нарисуват).
            var offSkins = Furniture.Catalog.SelectMany(kv => kv.Value.Select(k => $"skin:{kv.Key}:{k.Id}")).ToHashSet();
            offSkins.UnionWith(Kitchen.Off.Select(id => "up:" + id));
            var unknown = codes.Where(c => !PetWindow.AllLootCodes().Contains(c) && !offSkins.Contains(c)).ToList();
            if (unknown.Count > 0) throw new Exception("непознати кодове в loot_list: " + string.Join(", ", unknown));
            foreach (var src in Loot.Sources)
                if (!Loot.Rows.Any(r => r.W(src) > 0)) throw new Exception("празна колона: " + src);
            // Всеки вид неща, който се продава, трябва и да пада отнякъде (пижамите бяха 0 навсякъде).
            foreach (var pre in new[] { "pajama:", "cloth:", "page", "coupon:" })
                if (!Loot.Rows.Any(r => r.Code.StartsWith(pre) && Loot.Sources.Any(s => r.W(s) > 0)))
                    throw new Exception("от наградите никога не пада: " + pre);
            if (Math.Abs(Mecho.Core.GiftsModule.BaseChance - Loot.Setting("Подарък шанс за ден %", 70) / 100) > 1e-9) throw new Exception("шансът за подарък не е от loot_list");
        }, 100);
        await pet.SelfTestSteps(Step);

        async Task Step(string name, Action action, int waitMs)
        {
            Log("• " + name);
            int before = errors.Count;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                errors.Add($"„{name}“: {ex}");
                Log($"ГРЕШКА в „{name}“: {ex}");
            }
            await Task.Delay(waitMs);
            if (errors.Count > before) Log($"  ↑ грешка по време на „{name}“");
        }
    }
}

public sealed partial class PetWindow
{
    private Mecho.Core.NeedsChanged? _coreNeeds;
    private readonly object _coreListener = new();   // самопроверката слуша с този собственик (не с мечока – той има свои абонаменти)

    /// <summary>Стъпките на самопроверката (имат достъп до всичко вътре в мечока).</summary>
    /// <summary>Снимка на прозорец за проверка на окото (MechoSelfTest/shots, качва се в GitHub като artifact).</summary>
    /// <summary>Натиска Enter в полето (както от клавиатурата).</summary>
    private static void PressEnter(UIElement target)
    {
        var src = PresentationSource.FromVisual(target) ?? throw new Exception("полето не се вижда");
        target.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, src, 0, System.Windows.Input.Key.Enter) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
        target.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, src, 0, System.Windows.Input.Key.Enter) { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent });
    }

    /// <summary>Цъкане с левия бутон (натискане и пускане) върху копче.</summary>
    private static void Click(UIElement e)
    {
        e.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        e.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
    }

    private static FrameworkElement? FindTagged(DependencyObject root, string tag)
    {
        if (root is FrameworkElement f && f.Tag as string == tag) return f;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindTagged(VisualTreeHelper.GetChild(root, i), tag) is { } found) return found;
        return null;
    }

    /// <summary>Всички елементи от вид T в прозореца (по визуалното дърво).</summary>
    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            if (d is T t) yield return t;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) stack.Push(VisualTreeHelper.GetChild(d, i));
        }
    }

    private static void Shot(Window w, string name)
    {
        w.UpdateLayout();
        if (w.Content is FrameworkElement v) Shot(v, name);
    }

    /// <summary>
    /// Кое в прозореца не е спрайт: снимка nosprite_&lt;страница&gt;.png с оградени неща
    /// (червено – рамка/заобляне от кода; синьо – от шаблон на контрола; оранжево – фигура:
    /// линия, кръг, път) и списък nosprite.txt.
    /// </summary>
    private static void ShotNoSprites(Window w, string page)
    {
        try
        {
            if (w.Content is not FrameworkElement root) return;
            root.UpdateLayout();
            var marks = new List<(Rect R, Color C, string What)>();
            bool Seen(FrameworkElement e) => e.IsVisible && e.ActualWidth >= 1 && e.ActualHeight >= 1;
            static bool Ink(Brush? x) => x is SolidColorBrush { Color.A: > 0 } || x is GradientBrush || x is ImageBrush || x is DrawingBrush || x is VisualBrush;
            string Label(DependencyObject d)
            {
                var t = FindAll<System.Windows.Controls.TextBlock>(d).Select(x => x.Text).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                return t == null ? "" : "„" + (t.Length > 30 ? t[..30] + "…" : t) + "“";
            }
            Rect Where(FrameworkElement e) => Rect.Intersect(e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize)), new Rect(root.RenderSize));
            foreach (var b in FindAll<System.Windows.Controls.Border>(root))
            {
                if (!Seen(b) || UiSkin.Get(b) != null || UiSkin.Why(b) == "спрайт") continue;
                var t = b.BorderThickness;
                bool rounded = Math.Max(Math.Max(b.CornerRadius.TopLeft, b.CornerRadius.TopRight), Math.Max(b.CornerRadius.BottomLeft, b.CornerRadius.BottomRight)) > 0;
                // Права линия или прав контур без заобляне е и без това пикселен – не се брои.
                bool line = Ink(b.BorderBrush) && b.BorderBrush is not ImageBrush && t.Left + t.Top + t.Right + t.Bottom > 0 && rounded;
                bool round = Ink(b.Background) && rounded;
                bool fancy = b.Background is GradientBrush || b.BorderBrush is GradientBrush;
                if (b.TemplatedParent is System.Windows.Controls.Primitives.RepeatButton) continue;
                if (!line && !round && !fancy && !(b.TemplatedParent is System.Windows.Controls.Control && Ink(b.BorderBrush))) continue;
                var c = b.TemplatedParent != null ? Colors.DodgerBlue : Colors.Red;
                marks.Add((Where(b), c, $"{(b.TemplatedParent != null ? "шаблон " + b.TemplatedParent.GetType().Name : "рамка")} {(int)b.ActualWidth}×{(int)b.ActualHeight}" +
                    $"{(line ? " контур" : "")}{(round ? " заоблена" : "")}{(fancy ? " преливка" : "")} – {UiSkin.Why(b)} {Label(b)}"));
            }
            foreach (var sh in FindAll<System.Windows.Shapes.Shape>(root))
            {
                if (!Seen(sh) || !Ink(sh.Fill) && !Ink(sh.Stroke)) continue;
                // Правите правоъгълници (линиите на часовете, сенките) са пикселни.
                if (sh is System.Windows.Shapes.Rectangle { RadiusX: 0, RadiusY: 0 } rc && !(rc.Fill is GradientBrush)) continue;
                marks.Add((Where(sh), Colors.Orange, $"фигура {sh.GetType().Name} {(int)sh.ActualWidth}×{(int)sh.ActualHeight} {Label(VisualTreeHelper.GetParent(sh) ?? sh)}"));
            }
            marks.RemoveAll(m => m.R.IsEmpty || m.R.Width < 1 || m.R.Height < 1);
            var dpi = VisualTreeHelper.GetDpi(root);
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY),
                96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            bmp.Render(root);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(bmp, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                int n = 0;
                foreach (var (r, c, _) in marks)
                {
                    n++;
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(50, c.R, c.G, c.B)), new Pen(new SolidColorBrush(c), 2), r);
                    var num = new FormattedText(n.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface("Arial"), 10, Brushes.White, dpi.PixelsPerDip);
                    dc.DrawRectangle(new SolidColorBrush(c), null, new Rect(r.X, r.Y, num.Width + 4, num.Height));
                    dc.DrawText(num, new Point(r.X + 2, r.Y));
                }
            }
            var outBmp = new RenderTargetBitmap(bmp.PixelWidth, bmp.PixelHeight, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            outBmp.Render(dv);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(outBmp));
            string dir = Path.Combine(SaveData.Folder, "shots");
            Directory.CreateDirectory(dir);
            using (var file = File.Create(Path.Combine(dir, "nosprite_" + page + ".png"))) png.Save(file);
            var lines = new List<string> { $"── {page}: {marks.Count} ──" };
            int i = 0;
            foreach (var (_, _, what) in marks) lines.Add($"{++i,3}. {what}");
            File.AppendAllLines(Path.Combine(dir, "nosprite.txt"), lines);
        }
        catch (Exception ex)
        {
            SelfTest.Log("снимка nosprite " + page + ": " + ex.Message);
        }
    }

    /// <summary>Първият родител от вида T, за който ok казва „да“.</summary>
    private static T? FindAncestor<T>(DependencyObject d, Func<T, bool> ok) where T : DependencyObject
    {
        for (var p = VisualTreeHelper.GetParent(d); p != null; p = VisualTreeHelper.GetParent(p))
            if (p is T t && ok(t)) return t;
        return null;
    }

    /// <summary>Снимка на част (например изскачащо меню).</summary>
    private static void Shot(FrameworkElement v, string name)
    {
        try
        {
            v.UpdateLayout();
            if (v.ActualWidth < 1) return;
            var dpi = VisualTreeHelper.GetDpi(v);
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(v.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(v.ActualHeight * dpi.DpiScaleY),
                96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            // През VisualBrush: част от прозореца се рисува от (0,0), а не на мястото си в прозореца.
            // Цял прозорец – направо; част – през VisualBrush точно с размера ѝ (без разтягане).
            if (VisualTreeHelper.GetParent(v) == null || v.Parent is Window) bmp.Render(v);
            else
            {
                var dv = new DrawingVisual();
                var brush = new VisualBrush(v);
                using (var dc = dv.RenderOpen())
                    dc.DrawRectangle(brush, null, new Rect(0, 0, v.ActualWidth, v.ActualHeight));
                bmp.Render(dv);
            }
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            string dir = Path.Combine(SaveData.Folder, "shots");
            Directory.CreateDirectory(dir);
            using var file = File.Create(Path.Combine(dir, name + ".png"));
            png.Save(file);
        }
        catch (Exception ex)
        {
            SelfTest.Log("снимка " + name + ": " + ex.Message);
        }
    }

    /// <summary>
    /// Проверка на подредбата (без очи): текстове, които се режат (не се събират и не се
    /// пренасят), и неща, които излизат извън прозореца. Пише се в MechoSelfTest/layout.txt.
    /// </summary>
    private static void LayoutReport(Window w, string name)
    {
        w.UpdateLayout();
        if (w.Content is FrameworkElement root) LayoutReport(root, name);
    }

    private static void LayoutReport(FrameworkElement root, string name)
    {
        try
        {
            root.UpdateLayout();
            var lines = new List<string> { $"== {name}: {root.ActualWidth:0}×{root.ActualHeight:0}" };
            double dpi = VisualTreeHelper.GetDpi(root).PixelsPerDip;
            int cut = 0, outside = 0, texts = 0, clipped = 0;
            var seen = new Dictionary<string, int>();
            void Walk(DependencyObject d)
            {
                if (d is UIElement { IsVisible: false }) return;
                if (d is System.Windows.Controls.TextBlock tb && tb.ActualWidth > 0 && !string.IsNullOrEmpty(tb.Text))
                {
                    texts++;
                    var ft = new FormattedText(tb.Text, System.Globalization.CultureInfo.CurrentCulture, tb.FlowDirection,
                        new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.Black, dpi);
                    double need = ft.WidthIncludingTrailingWhitespace + tb.Padding.Left + tb.Padding.Right;
                    if (tb.TextWrapping == TextWrapping.NoWrap && need > tb.ActualWidth + 1.5)
                    {
                        cut++;
                        string line = $"  реже се ({tb.ActualWidth:0} < {need:0}{(tb.TextTrimming != TextTrimming.None ? ", с …" : "")}): „{Ui.Shorten(tb.Text, 50)}“";
                        seen[line] = seen.TryGetValue(line, out int n) ? n + 1 : 1;
                    }
                    // Текстът е цял, но копчето около него е по-тясно (рамката го реже) – „Мечо-доро“ → „Мечс“.
                    else
                    {
                        FrameworkElement? box = null;
                        var a = VisualTreeHelper.GetParent(tb);
                        for (int k = 0; a != null && k < 8; k++, a = VisualTreeHelper.GetParent(a))
                            if (a is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Border { Cursor: { } } && a is FrameworkElement fe && fe.Cursor == System.Windows.Input.Cursors.Hand)
                            {
                                box = (FrameworkElement)a;
                                break;
                            }
                        if (box != null && box.ActualWidth > 0)
                        {
                            try
                            {
                                var r = tb.TransformToAncestor(box).TransformBounds(new Rect(0, 0, Math.Min(tb.ActualWidth, need), tb.ActualHeight));
                                if (r.Right > box.ActualWidth + 1 || r.Left < -1)
                                {
                                    cut++;
                                    string line = $"  реже се в копчето ({box.ActualWidth:0} < {r.Right:0}): „{Ui.Shorten(tb.Text, 50)}“";
                                    seen[line] = seen.TryGetValue(line, out int n) ? n + 1 : 1;
                                }
                            }
                            catch (InvalidOperationException) { }
                        }
                    }
                }
                if (d is FrameworkElement f && f != root && f.ActualWidth > 0 && f.IsVisible)
                {
                    try
                    {
                        var r = f.TransformToAncestor(root).TransformBounds(new Rect(0, 0, f.ActualWidth, f.ActualHeight));
                        bool insideScroll = false;
                        for (var a = VisualTreeHelper.GetParent(f); a != null; a = VisualTreeHelper.GetParent(a))
                            if (a is System.Windows.Controls.ScrollViewer sv)
                            {
                                insideScroll = true;
                                // Страница без хоризонтален скрол: копче, което излиза вдясно, просто изчезва.
                                if (f.Cursor == System.Windows.Input.Cursors.Hand && f is not System.Windows.Controls.Primitives.Thumb && sv.HorizontalScrollBarVisibility == System.Windows.Controls.ScrollBarVisibility.Disabled
                                    && sv.ViewportWidth > 0 && sv.IsVisible)
                                {
                                    var inSv = f.TransformToAncestor(sv).TransformBounds(new Rect(0, 0, f.ActualWidth, f.ActualHeight));
                                    if (inSv.Right > sv.ViewportWidth + 2 && clipped++ < 15)
                                        lines.Add($"  копче излиза вдясно ({inSv.Right:0} > {sv.ViewportWidth:0}): {Describe(f)}");
                                }
                                break;
                            }
                        if (!insideScroll && (r.Right > root.ActualWidth + 2 || r.Bottom > root.ActualHeight + 2) && outside++ < 15)
                            lines.Add($"  излиза навън: {f.GetType().Name} {r.Left:0},{r.Top:0} {r.Width:0}×{r.Height:0}" +
                                (f is System.Windows.Controls.TextBlock t2 ? $" „{Ui.Shorten(t2.Text, 40)}“" : ""));
                    }
                    catch (InvalidOperationException) { }
                }
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Walk(VisualTreeHelper.GetChild(d, i));
            }
            Walk(root);
            foreach (var (line, n) in seen.Take(40)) lines.Add(n > 1 ? $"{line}  ×{n}" : line);
            lines.Add($"  текстове {texts}, режат се {cut}, излизат {outside}, копчета вдясно {clipped}");
            File.AppendAllLines(Path.Combine(SaveData.Folder, "layout.txt"), lines);
        }
        catch (Exception ex)
        {
            SelfTest.Log("подредба " + name + ": " + ex.Message);
        }
    }

    /// <summary>Какво е това (за доклада): текстът вътре, ако има.</summary>
    private static string Describe(FrameworkElement f)
    {
        var text = new List<string>();
        void Find(DependencyObject d)
        {
            if (text.Count > 2) return;
            if (d is System.Windows.Controls.TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text)) text.Add(tb.Text);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Find(VisualTreeHelper.GetChild(d, i));
        }
        Find(f);
        return f.GetType().Name + (text.Count > 0 ? " „" + Ui.Shorten(string.Join(" ", text), 40) + "“" : "");
    }

    internal async Task SelfTestSteps(Func<string, Action, int, Task> step)
    {
        await step("умора: обикновен ден за теста", () =>
        {
            _nextNapAsk = double.MaxValue;
            SetDayKind(DayKind.Normal);
            // Без сами изскачащи спомени и въпроси по време на проверката.
            _save.MemoryDay = _save.MemoryLaterDay = DateTime.Today.ToString("yyyy-MM-dd");
            // На машината за проверка няма мишка и клавиатура: „Тут пише“ би замразил мечока.
            _save.CalmWhileTyping = false;
            _save.TutorialDone = true;
        }, 100);
        await step("гардеробът е заключен", () =>
        {
            OpenMenu(MenuWindow.WardrobeTab);
            _menu!.UpdateLayout();
            if (AtWardrobe) throw new Exception("гардеробът дойде, без да е купен");
        }, 400);
        await step("оферта на деня", () =>
        {
            var t = new SaveData();
            if (DailyOffer.Today(t).Any(k => k.StartsWith("g:") || k.StartsWith("bg:"))) throw new Exception("дрехи без гардероб");
            t.Owned.Add(Kitchen.Wardrobe);
            var first = DailyOffer.Today(t).ToList();
            if (first.Count != DailyOffer.Count || first.Distinct().Count() != first.Count || first.Any(k => DailyOffer.Resolve(k) == null))
                throw new Exception("офертата е грешна: " + string.Join(",", first));
            if (!DailyOffer.Today(t).SequenceEqual(first)) throw new Exception("офертата се смени в същия ден");
            if (first.Select(DailyOffer.GroupOf).Distinct().Count() != first.Count) throw new Exception("две неща от един вид: " + string.Join(",", first));
            t.Owned.Add(Kitchen.Couch);
            for (int i = 0; i < 20; i++)
                if (DailyOffer.Today(t, force: true).Count(k => k.StartsWith("skin:couch")) > 1) throw new Exception("повече от един диван");
            t.Owned.Remove(Kitchen.Couch);
            t.OfferItems = first.ToList();
            // „Купуват“ се дрехите, тапетите и пижамите; другото (скинове…) не е купено и може да излезе пак.
            var bought = new List<string>();
            foreach (var k in first)
            {
                if (DailyOffer.Resolve(k) is Garment g) t.OwnedClothes.Add(g.Id);
                else if (DailyOffer.Resolve(k) is Backdrop b) t.Owned.Add("bg_" + b.Id);
                else if (DailyOffer.Resolve(k) is PajamaSet p) t.OwnedClothes.Add(p.Key);
                else continue;
                bought.Add(k);
            }
            t.OfferDay = "2000-01-01";
            var next = DailyOffer.Today(t);
            if (next.Any(bought.Contains)) throw new Exception("купено излезе пак: " + string.Join(",", next.Where(bought.Contains)));
            if (DailyOffer.Today(t).Any(k => k.StartsWith("skin:"))) throw new Exception("скин без диван/легло");
            t.OfferItems = new List<string> { "skin:pot:copper" };
            t.OfferDay = DateTime.Today.ToString("yyyy-MM-dd");
            if (DailyOffer.Today(t).Contains("skin:pot:copper")) throw new Exception("друг вид на тенджера без тенджера");
            _menu!.Hide();
        }, 400);
        await step("скин по подразбиране", () =>
        {
            // В играта са само скиновете с рисунка; без рисунка скинът го няма (не се продава, не се облича).
            foreach (var (item, all) in Furniture.Catalog)
            {
                if (!Kitchen.All.Any(u => u.Id == item)) throw new Exception("скин за непознат предмет: " + item);
                foreach (var k in all)
                    if (k.Id != Furniture.Classic && Furniture.SkinsFor(item).Contains(k) != (Furniture.Ready(k) && !Kitchen.IsOff(item)))
                        throw new Exception("скин без рисунка е в играта (или обратно): " + k.Prop);
            }
            var t = new SaveData();
            var paid = Furniture.ByItem.Values.SelectMany(x => x).FirstOrDefault(k => k.Price > 0);
            var missing = Furniture.Catalog.Values.SelectMany(x => x).FirstOrDefault(k => !Furniture.Ready(k));
            if (missing != null)
            {
                // Купен (от стар запис), но без рисунка: остава обикновеният.
                t.Skins[missing.Item] = missing.Id;
                t.Owned.Add($"skin_{missing.Item}_{missing.Id}");
                if (Furniture.Current(t, missing.Item).Id != Furniture.Classic) throw new Exception("сложен е скин без рисунка: " + missing.Prop);
                t.Skins.Remove(missing.Item);
            }
            if (paid == null) return;
            t.Skins[paid.Item] = paid.Id;
            if (Furniture.Current(t, paid.Item).Id != Furniture.Classic) throw new Exception("некупен скин е сложен");
            t.Owned.Add($"skin_{paid.Item}_{paid.Id}");
            if (Furniture.Current(t, paid.Item).Id != paid.Id) throw new Exception("купеният скин не е сложен");
        }, 100);
        await step("лампа: кога свети", () =>
        {
            if (!IsDark(new DateTime(2026, 1, 10, 17, 30, 0)) || IsDark(new DateTime(2026, 1, 10, 12, 0, 0))) throw new Exception("зимата");
            if (IsDark(new DateTime(2026, 7, 10, 19, 0, 0)) || !IsDark(new DateTime(2026, 7, 10, 23, 0, 0))) throw new Exception("лятото");
            if (!IsDark(new DateTime(2026, 7, 11, 3, 0, 0))) throw new Exception("нощем");
            _save.Owned.Add(Kitchen.Lamp);
            SetLamp(true);
            UpdateLamp();
            if (Kitchen.IsOff(Kitchen.Lamp))
            {
                if (_lampWindow != null || R.Has("lamp.on")) throw new Exception("изключената лампа излезе (или говори за нея)");
                _save.Owned.Remove(Kitchen.Lamp);
                return;
            }
            if (_lampWindow == null) throw new Exception("сложената лампа я няма");
            SetLamp(false);
            UpdateLamp();
            if (_lampWindow != null) throw new Exception("прибраната лампа остана");
            SetLamp(true);
            _save.Owned.Remove(Kitchen.Lamp);
            UpdateLamp();
            if (_lampWindow != null) throw new Exception("лампа без лампа");
        }, 300);
        await step("плетене и китара", () =>
        {
            if (IsAsleep) WakeUp();
            foreach (var (scene, item, tool) in new[] { (Scenes.Knit, Kitchen.YarnBasket, "knitting"), (Scenes.Guitar, Kitchen.Guitar, "guitar") })
            {
                if (!_save.Owned.Contains(item)) _save.Owned.Add(item);
                StartScene(scene, 60);
                if (_scene != scene) throw new Exception("не седна: " + scene.Id);
                if (!EffectiveOutfit.TryGetValue(Clothes.Tool.Id, out var held) || held != tool) throw new Exception("няма предмет в лапите: " + scene.Id);
                UpdateFrame();
                LeaveScene();
            }
            if (Furniture.SkinsFor(Kitchen.Guitar).FirstOrDefault(k => k.Id != Furniture.Classic) is { } gs)
            {
                _save.Skins[Kitchen.Guitar] = gs.Id;
                _save.Owned.Add($"skin_guitar_{gs.Id}");
                StartScene(Scenes.Guitar, 60);
                if (!EffectiveOutfit.TryGetValue(Clothes.Tool.Id, out var uke) || uke != "guitar_" + gs.Id) throw new Exception("скинът на китарата не се вижда");
                UpdateFrame();
                LeaveScene();
            }
            _save.Skins.Remove(Kitchen.Guitar);
            _save.Owned.Remove(Kitchen.YarnBasket);
            _save.Owned.Remove(Kitchen.Guitar);
        }, 600);
        await step("видове мечо-доро", () =>
        {
            foreach (var mode in PomodoroModes)
            {
                SetPomodoroMode(mode.Id);
                if (FocusLength.TotalMinutes != mode.Focus || BreakLength.TotalMinutes != mode.Break) throw new Exception("грешен вид " + mode.Id);
            }
            StartFocus();
            SetPomodoroMode("25");
            if (PomodoroMode.Id != "90") throw new Exception("видът се смени по време на работа");
            OpenMenu(MenuWindow.PomodoroTab);
            _menu!.UpdateLayout();
            StopPomodoro();
            SetPomodoroMode("25");
        }, 600);
        await step("рецепти от страници", () =>
        {
            var t = new SaveData();
            // Страниците се събират от самото начало – и без уред (рецептата чака уреда).
            if (Recipes.Next(t) == null) throw new Exception("без уред няма какво да се учи от страници");
            if (Kitchen.HasRecipe(Kitchen.Foods.First(f => f.Id == "sandwich_ham"), t)) throw new Exception("сандвичът с шунка е отключен от самото начало");
            if (!Kitchen.HasRecipe(Kitchen.Foods.First(f => f.Id == "sandwich_veg"), t)) throw new Exception("сандвичът с домат не е отключен");
            // Учат се само рецепти за уреди, които ги има: с всички уреди – всички рецепти.
            foreach (var u in Kitchen.Upgrades) t.Owned.Add(u.Id);
            int learned = 0, pages = 0;
            while (Recipes.Next(t) is { } next)
            {
                int need = Recipes.PagesFor(next), got = 0;
                Food? done = null;
                while (done == null)
                {
                    done = Recipes.AddPage(t);
                    got++;
                    pages++;
                    if (got > need) throw new Exception($"{next.Id}: повече от {need} страници");
                }
                if (got != Recipes.Pages || !Kitchen.HasRecipe(done, t)) throw new Exception($"{done.Id}: грешно отключване ({got} страници)");
                learned++;
            }
            // Всичко без рецептата по подразбиране (сандвичът с домат) се учи от страници – и сандвичите.
            if (learned != Kitchen.Foods.Count(f => f.Cost > 0 && Kitchen.Regular(f) && !Kitchen.IsDefaultRecipe(f)))
                throw new Exception("не всички рецепти се научиха");
            // Всеки уред идва със своята първа рецепта.
            foreach (var tool in new[] { Kitchen.Pot, Kitchen.Pan, Kitchen.Oven, Kitchen.CoffeeMachine, Kitchen.Kettle, Kitchen.Jug,
                Kitchen.Mixer, Kitchen.SandwichMaker, Kitchen.IceCream, Kitchen.Grill })
                if (Kitchen.DefaultRecipe(tool) == null) throw new Exception("уред без рецепта: " + tool);
            if (Recipes.AddPage(t) != null) throw new Exception("страница след всичко");
            FindRecipePage();
            OpenMenu(MenuWindow.FoodTab);
            _menu!.UpdateLayout();
        }, 400);
        await step("доставка", () =>
        {
            _save.Hazelnuts += 100;
            var pot = Kitchen.Upgrades.First(u => u.Id == Kitchen.Pot);
            _save.Owned.Remove(Kitchen.Pot);
            _save.Owned.Remove(Kitchen.RecipeId(Kitchen.Foods.First(f => f.Id == "soup_veg")));
            TodayRec.UpgradesBought = 0;
            Buy(pot);
            if (Kitchen.Owns(_save, Kitchen.Pot)) throw new Exception("тенджерата е отключена преди доставката");
            if (GoalChoices.Any(u => u.Id == Kitchen.Pot)) throw new Exception("поръчаната тенджера пак е в магазина");
            _nextDelivery = 0;
        }, 2500);
        await step("доставката пада", () => { if (_parcel == null) throw new Exception("няма кашон"); }, 3000);
        await step("доставката се отваря", () => { OpenParcel(); }, 2500);
        await step("доставката свърши", () =>
        {
            if (_parcel != null) throw new Exception("кашончето остана");
            if (!Kitchen.Owns(_save, Kitchen.Pot) || _save.Ordered.Contains(Kitchen.Pot)) throw new Exception("тенджерата не се отключи");
            if (!Kitchen.HasRecipe(Kitchen.Foods.First(f => f.Id == "soup_veg"), _save)) throw new Exception("тенджерата дойде без супата");
            _trip = null;
            SetIdle();
        }, 300);
        await step("доставка: „само да отворя доставката“", () =>
        {
            ClearDeliveries();
            _holdParcelTrip = true;
            Deliver("📦", "Тест", size: 0);
            _nextDelivery = 0;
        }, 2500);
        await step("доставка: каза му да почива", () =>
        {
            _holdParcelTrip = false;
            try
            {
                if (_parcel == null || !_parcelLanded) throw new Exception("няма кашон");
                SetIdle();
                Relax(Scenes.Reading);
                if (_trip == null) throw new Exception("не тръгна първо към кашона");
                if (!_trip.StayPut || _trip.Scene != Scenes.Reading) throw new Exception("забрави какво му казах");
            }
            finally
            {
                ClearDeliveries();
                GetUp();
            }
        }, 300);
        double tripX = 0;
        await step("доставка: спира четенето и отива", () =>
        {
            ClearDeliveries();
            SetIdle();
            StartScene(Scenes.Reading, quiet: true);
            tripX = _x;
            Deliver("📦", "Тест", size: 0);
            _nextDelivery = 0;
        }, 2500);
        await step("доставка: тръгна към кашона", () => { if (_trip == null || _inScene) throw new Exception("не тръгна към кашона"); }, 6000);
        await step("доставка: отваря", () => { if (_parcel != null) OpenParcel(); }, 9000);
        await step("доставка: върна се да чете", () =>
        {
            if (_parcel != null) throw new Exception("кашончето остана");
            if (_trip != null || !_inScene || _scene != Scenes.Reading) throw new Exception("не се върна в кътчето");
            if (Math.Abs(_x - tripX) > 2) throw new Exception("не е на старото място");
            GetUp();
        }, 300);
        await step("отключи всичко", DevUnlockAll, 200);
        for (int tab = 0; tab <= MenuWindow.MoreTab; tab++)
        {
            int t = tab;
            await step($"меню, таб {t}", () =>
            {
                OpenMenu(t);
                _menu!.UpdateLayout();
            }, 400);
        }
        await step("магазин: целта и офертата", () => _menu!.SelfTestShop(), 400);
        await step("задачи и история", () =>
        {
            int nuts = _save.Hazelnuts, total = _save.TasksDoneTotal;
            AddTask("Тестова задача", 2);
            SetTaskDone(_save.Tasks[^1], true);
            // Вълна 4б: наградата и броячът са от ядрото (TasksModule).
            if (_save.Hazelnuts != nuts + 2 || _save.TasksDoneTotal != total + 1) throw new Exception("задачата не плати през ядрото");
            OpenMenuPage(MenuWindow.PageToday);
            if (!PlannerIsOpen) throw new Exception("„Днес“ не се отвори");
        }, 400);
        await step("затвори менюто", () => _menu!.Hide(), 300);

        foreach (var scene in Scenes.All.Where(s => s.Unlock == null || !Kitchen.IsOff(s.Unlock)))   // без изключените (Kitchen.Off)
        {
            var sc = scene;
            await step($"кътче {sc.Id}", () => Relax(sc), 1200);
        }
        await step("почивай си на случаен принцип", RelaxRandom, 800);
        await step("стани", GetUp, 500);

        // Всички стари ястия, по едно за всеки нов уред и всички в два уреда (иначе тестът става твърде дълъг).
        var newTools = new System.Collections.Generic.HashSet<string>();
        var toCook = Kitchen.Foods.Where(f => f.Id is "berries" or "popcorn" or "meatballs" or "potatoes" or "coffee" or "tea" or "juice_orange" or "juice_berry"
            || f.Prep != null || (f.Tool != null && Kitchen.IsDefaultRecipe(f) && newTools.Add(f.Tool))).ToList();
        foreach (var food in toCook)
        {
            var f = food;
            if (f.Prep != null)
            {
                await step($"готви {f.Id}: първа стъпка", () =>
                {
                    _save.CoffeeTimes.Clear();
                    Cook(f);
                    StartPendingCook();
                    if (_cook?.Tool != f.Prep)
                        throw new Exception($"не почна от {f.Prep} (каза: „{BubbleTextForTest}“; готви: {_cook?.Food.Id}, яде: {_eating?.Id}, " +
                            $"пие: {_inScene && _scene == Scenes.Drink}, спи: {IsResting}, лешници: {_save.Hazelnuts}, храна: {_food.Count}, състояние: {_state})");
                }, 1000);
                await step($"готви {f.Id}: втори уред", () =>
                {
                    DevFinishCooking();
                }, 1200);
                await step($"готови {f.Id}: в главния уред", () =>
                {
                    if (_cook?.Tool != f.Tool) throw new Exception("не мина в " + f.Tool);
                    DevFinishCooking();
                }, 4000);
                await step("изчисти храната", DevClearFood, 300);
                continue;
            }
            await step($"готви {f.Id}", () =>
            {
                _save.BerriesReadyAt = DateTime.MinValue;
                _save.CoffeeTimes.Clear();
                Cook(f);
                StartPendingCook();
            }, 1500);
            await step($"готово: {f.Id}", DevFinishCooking, 5000);
            await step("изчисти храната", DevClearFood, 300);
        }

        await step("два уреда: мечокът сам пренася", () =>
        {
            var two = Kitchen.Foods.First(f => f.Prep != null);
            _save.CoffeeTimes.Clear();
            Cook(two);
            StartPendingCook();
            if (_cook?.Stage != 0) throw new Exception("не почна от първия уред");
            _cook.PopAt = Now - 16;   // готово отдавна: сам минава във втория уред
        }, 1000);
        await step("два уреда: във втория уред", () =>
        {
            if (_cook?.Stage != 1) throw new Exception("първата стъпка чака цъкане");
            DevFinishCooking();
        }, 4000);
        await step("изчисти храната", DevClearFood, 300);
        await step("готвене: идва за края", () =>
        {
            TestCook(Kitchen.Foods.First(f => f.Tool == Kitchen.Pan));
            _cook!.PopAt = Now + 3;
        }, 6000);
        await step("готвене: уредът чака мечока", DevFinishCooking, 3000);
        await step("храната на парчета", () => { foreach (var f in _food) f.UpdateLayout(); DevClearFood(); }, 300);
        await step("готово: чака цъкване", () =>
        {
            TestCook(Kitchen.Foods.First(f => f.Tool == Kitchen.Pan));
            _cook!.PopAt = Now;
        }, 1500);
        await step("готово: цъкнато", () =>
        {
            if (_cook is not { Popped: false }) throw new Exception("храната излезе, без да цъкнеш уреда");
            CookerClicked();
        }, 4000);
        await step("след цъкването", () =>
        {
            if (_cook is { Popped: false }) throw new Exception("цъкването не извади храната");
            DevClearFood();
        }, 300);
        await step("уредът пада плавно", () =>
        {
            TestCook(Kitchen.Foods.First(f => f.Tool == Kitchen.Pot));
            var w = _cook!.Window;
            double ground = w.Bottom;
            w.Place(CookerArt(""), PixelSize, w.CenterX, ground - 200);
            w.FallTo(w.CenterX, ground);
            if (!w.IsFalling) throw new Exception("уредът не пада");
        }, 1500);
        await step("уредът кацна", () =>
        {
            if (_cook!.Window.IsFalling) throw new Exception("уредът не кацна");
            StopCooking();
        }, 500);
        await step("уредът върху мечока", () =>
        {
            TestCook(Kitchen.Foods.First(f => f.Tool == Kitchen.Oven));
            _x = _cook!.Window.CenterX;
            SetIdle();
        }, 4000);
        await step("мечокът отстъпи до уреда", () =>
        {
            if (OverlapsCooker(_cook!, _x)) throw new Exception("още стои в уреда");
            StopCooking();
        }, 500);
        await step("сок в каничка", () =>
        {
            TestCook(Kitchen.Foods.First(f => f.Tool == Kitchen.Jug));
            if (_cook?.Tool != Kitchen.Jug) throw new Exception("сокът не е в каничка");
            DevFinishCooking();
        }, 4000);
        await step("яде: храната към устата", () =>
        {
            DevClearFood();
            StartEating(Kitchen.Foods.First(f => f.Id == "meatballs"), _lib.GetProp("food_meatballs", 16, 16, 0).Image, last: true);
        }, 2500);
        await step("яде: хапва", () =>
        {
            if (_anim is not ("eat" or "eat_hold") || HeldPoint() == null) throw new Exception("не държи храната в лапите");
            EatBite();
        }, 1500);
        await step("яде: свършва", () =>
        {
            _bitesLeft = 1;
            EatDone();
            foreach (var f in Kitchen.Foods) _ = FoodTalk.For(f);
        }, 500);
        await step("яде: зает с нещо – оставя го и яде", () =>
        {
            DevClearFood();
            StartScene(Scenes.Reading, quiet: true);
            SpawnFood(Kitchen.Foods.First(f => f.Id == "meatballs"), 1, 0, new Point(_x, _bearRect.Top), fromCooker: false);
            var f1 = _food.Last();
            f1.DevAge(5);
            EatFood(f1);
            if (_inScene || _anim is not ("eat" or "eat_hold")) throw new Exception("в кътче: не почна да яде (" + _anim + ")");
            _bitesLeft = 1;
            EatDone();
            SetState(BearState.Walk, "walk");
            SpawnFood(Kitchen.Foods.First(f => f.Id == "meatballs"), 1, 0, new Point(_x, _bearRect.Top), fromCooker: false);
            var f2 = _food.Last();
            f2.DevAge(5);
            EatFood(f2);
            if (_anim is not ("eat" or "eat_hold")) throw new Exception("докато върви: не почна да яде (" + _anim + ")");
            _bitesLeft = 1;
            EatDone();
            SetIdle();
        }, 800);
        await step("забравената храна се разчиства", () =>
        {
            SpawnFood(Kitchen.Foods[0], 1, 0, new Point(_x, _bearRect.Top), fromCooker: false);
            foreach (var f in _food) f.DevAge(FoodLifetime + 1);
        }, 600);
        await step("балончето: веднага над мечока", () =>
        {
            Say("Тест на балончето – трябва да е точно над мечока.", 3);
            if (!_bubbleWindow.Showing) throw new Exception("балончето не се показа");
            double bottom = _bubbleWindow.Top + _bubbleWindow.ActualHeight;
            double mid = _bubbleWindow.Left + _bubbleWindow.ActualWidth / 2;
            if (bottom > _bearRect.Top + 1 || Math.Abs(mid - (_bearRect.Left + _bearRect.Width / 2)) > _bearRect.Width + 300)
                throw new Exception($"балончето не е над мечока ({_bubbleWindow.Left:0},{_bubbleWindow.Top:0} спрямо {_bearRect})");
            if (Width > 400 * Math.Max(1, BearScale / 3.0)) throw new Exception("прозорецът на мечока е твърде голям: " + Width);
        }, 300);
        await step("балончето: скрива се с мечока", () =>
        {
            Hide();
            if (_bubbleWindow.Showing) throw new Exception("балончето остана без мечока");
            Show();
            HideBubble();
            if (_bubbleWindow.Showing) throw new Exception("балончето не се скри");
        }, 300);
        await step("пеперуда: в свой прозорец", () =>
        {
            SetIdle();
            StartChase();
        }, 600);
        await step("пеперуда: лети", () =>
        {
            if (!_butterflyWindow.Showing) throw new Exception("пеперудата не се вижда");
            _bfActive = false;
            SetIdle();
        }, 300);
        await step("пеперуда: отлетя", () =>
        {
            if (_butterflyWindow.Showing) throw new Exception("пеперудата остана");
        }, 200);
        await step("скрий мечока", () =>
        {
            if (_food.Count > 0) throw new Exception("храната не се разчисти");
            SpawnFood(Kitchen.Foods[0], 1, 0, new Point(_x, _bearRect.Top), fromCooker: false);
            Hide();
            if (_food.Any(f => f.IsVisible)) throw new Exception("храната не се скри");
        }, 500);
        await step("покажи мечока", () =>
        {
            Show();
            if (_food.Any(f => !f.IsVisible)) throw new Exception("храната не се показа");
            DevClearFood();
        }, 800);
        await step("готвене: спри", () =>
        {
            var pot = Kitchen.Foods.First(f => f.Tool == Kitchen.Pot);
            Cook(pot);
            StartPendingCook();
            // Вълна 3: какво се готви е в ядрото (оттам се продължава след рестарт).
            if (CoreEngine.Store.Get<Mecho.Core.CookingState>().FoodId != pot.Id || _save.CookFood != pot.Id)
                throw new Exception("готвенето не е в ядрото");
            _save.Energy = 50;
            GoToSleep();
            if (IsAsleep || _save.SleepingByChoice) throw new Exception("заспа, докато се готви");
            AskStopCooking();
            _chat?.Hide();
            StopCooking();
            if (CoreEngine.Store.Get<Mecho.Core.CookingState>().Cooking) throw new Exception("спряното готвене остана в ядрото");
        }, 800);
        await step("готвене и мечо-доро заедно", () =>
        {
            Cook(Kitchen.Foods.First(f => f.Tool == Kitchen.Oven));
            StartPendingCook();
            StartFocus();
        }, 1500);
        await step("готово по време на работа", () => { DevFinishCooking(); }, 5000);
        await step("спри мечо-дорото", () => { StopPomodoro(); DevClearFood(); }, 1000);
        await step("пие чай", () => { DevClearFood(); StartDrinking(Kitchen.Foods.First(f => f.Id == "tea")); }, 6000);
        await step("пие сок", () => StartDrinking(Kitchen.Foods.First(f => f.Id == "juice_orange")), 6000);
        await step("пиене: всички кадри", () =>
        {
            foreach (var anim in new[] { "sit_drinking", "sit_drinking_sip", "sit_drinking_blow" })
                for (int i = 0; i < 42; i++)
                    _dresser.Frame(_lib, anim, i, _save.Outfit);
            LeaveScene();
        }, 300);
        string? oldShirt = null;
        await step("гардероб докато чете: не идва", () =>
        {
            if (!Kitchen.Owns(_save, Kitchen.Wardrobe)) _save.Owned.Add(Kitchen.Wardrobe);
            DevClearFood();
            if (IsAsleep) WakeUp();
            if (_inScene) LeaveScene();
            SetIdle();
            StartScene(Scenes.Reading, 300);
            OpenMenu(MenuWindow.WardrobeTab);
            if (AtWardrobe || _scene != Scenes.Reading) throw new Exception("гардеробът прекъсна четенето само с отварянето на таба");
        }, 500);
        await step("гардероб докато чете: смени дреха", () =>
        {
            oldShirt = _save.Outfit.TryGetValue("shirt", out var o) ? o : null;
            var shirt = Clothes.All.First(g => g.SlotId == "shirt" && !g.Hidden && Clothes.Owns(_save, g) && g.Id != oldShirt);
            Wear(shirt);
            if (_closet == null || _inScene) throw new Exception("не спря да отиде до гардероба");
            // Видимото облекло по пътя (без пижамата – тя зависи от часа на проверката).
            ((IReadOnlyDictionary<string, string>?)_shownOutfit ?? _save.Outfit).TryGetValue("shirt", out var shown);
            if (shown != oldShirt) throw new Exception("преоблече се пред очите ни по пътя");
        }, 4000);
        await step("гардероб докато чете: гардеробът дойде", () =>
        {
            if (!AtWardrobe) throw new Exception("гардеробът не дойде след смяната");
            _menu!.Hide();
        }, 5000);
        await step("гардероб докато чете: пак чете", () =>
        {
            if (_closet != null || !_inScene || _scene != Scenes.Reading) throw new Exception("не се върна да чете");
            if (_sceneUntil <= Now) throw new Exception("забрави колко му оставаше");
            LeaveScene();
        }, 300);
        await step("гардероб", () => { OpenMenu(MenuWindow.WardrobeTab); _menu!.SelfTestWardrobe(); }, 800);
        await step("гардероб: рядкост на плочките", () =>
        {
            // Блузи от всяка рядкост – за снимката (лентичките и рамките).
            if (!_save.Owned.Contains(Kitchen.Wardrobe)) _save.Owned.Add(Kitchen.Wardrobe);
            foreach (var r in Rarities.All)
                foreach (var g in Clothes.All.Where(g => g.SlotId == "shirt" && !g.Hidden && Loot.RarityOf("cloth:" + g.Id) == r).Take(2))
                    if (!Clothes.Owns(_save, g)) _save.OwnedClothes.Add(g.Id);
            OpenMenu(MenuWindow.WardrobeTab);
            _menu!.SelfTestWardrobeSection("shirt");
            _menu.UpdateLayout();
            Shot(_menu, "wardrobe_rarity");
        }, 600);
        LoadingWindow? loading = null;
        await step("първо пускане: „Зареждане на мечки…“", () =>
        {
            loading = new LoadingWindow(PixelSize, 1.2);
            loading.Show();
        }, 700);
        await step("първо пускане: лентата се пълни, точките се сменят", () =>
        {
            var w = loading!;
            if (Ui.LoadIcon("loading_bar") == null) throw new Exception("няма assets/ui/loading_bar.png");
            if (w.ShownFrame < 3) throw new Exception("лентата не се пълни (кадър " + w.ShownFrame + ")");
            if (w.Dots.Length is < 1 or > 3) throw new Exception("точките не са . .. ...");
            var work = SystemParameters.WorkArea;
            if (Math.Abs(w.Left + w.ActualWidth / 2 - (work.Left + work.Width / 2)) > 2) throw new Exception("не е в средата на екрана");
            Shot(w, "loading");
            w.Close();
            if (LoadSeconds < 8 || LoadSeconds > 12) throw new Exception("зареждането не е около 10 секунди");
        }, 100);
        await step("скин на менюто", () =>
        {
            foreach (var t in UiThemes.All)
            {
                if (!UiThemes.Owns(_save, t)) _save.Owned.Add(t.Key);
                UseUiTheme(t);
                if (((System.Windows.Media.SolidColorBrush)Ui.Honey).Color != t.Honey) throw new Exception("скинът не се сложи: " + t.Id);
                UiThemes.Preview(t);
                _menu!.SelfTestWardrobe();
            }
            UseUiTheme(UiThemes.All[0]);
        }, 600);
        foreach (var g in Clothes.All)
        {
            var garment = g;
            await step($"облечи {garment.Id}", () => Wear(garment), 1200);
        }
        foreach (var b in Backdrops.All)
        {
            var backdrop = b;
            await step($"фон {backdrop.Id}", () => UseBackdrop(backdrop), 150);
        }
        await step("всички анимации облечен", () =>
        {
            foreach (var anim in new[] { "idle", "walk", "sleep", "eat", "happy", "dance", "read", "focus", "cook", "bounce",
                                         "sad", "think", "tired", "walk_tired", "sleep_peek", "drag", "fall", "eat_hold" })
            {
                if (_lib.Layer(anim, "shirt") == null) throw new Exception($"няма шаблон за блуза: {anim} (assets/clothes/layers)");
                for (int i = 0; i < 8; i++) _dresser.Frame(_lib, anim, i, _save.Outfit);
            }
        }, 200);
        await step("дрехи от clothes.json и шал под ръцете", () =>
        {
            if (Clothes.Find("tee_navy") == null) throw new Exception("clothes.json не се зареди");
            if (_lib.Layer("eat", "front") == null) throw new Exception("няма слой front за eat");
            if (_lib.Layer("idle", "sleeves") == null) throw new Exception("няма слой sleeves (ръкави)");
            foreach (var kind in new[] { "tee", "blouse", "sweater", "shirt", "gloves", "shoes", "pants", "hat", "scarf", "pajama" })
                if (_lib.Clothes("icons/" + kind) == null) throw new Exception("няма картинка за гардероба: " + kind);
            foreach (var g in Clothes.All.Where(g => !g.Hidden))
                if (_dresser.Preview(_lib, g) == null) throw new Exception("няма картинка за " + g.Id);
            foreach (var p in Clothes.PajamaSets)
                if (_dresser.Preview(_lib, Clothes.PajamaIcon(p)) == null) throw new Exception("няма иконка за пижама " + p.Id);
            if (Clothes.Find("plaid_shirt")?.Kind != "shirt" || Clothes.Find("beanie")?.Kind != "hat") throw new Exception("ризата/шапката не са с общата иконка");
            foreach (var shirt in new[] { "tee_white", "sweater_red" })
            {
                _save.Outfit["shirt"] = shirt;
                _save.Outfit["glasses"] = "round";
                _save.Outfit["hat"] = "beanie";
                foreach (var anim in new[] { "idle", "eat", "happy", "read" }) _dresser.Frame(_lib, anim, 0, _save.Outfit);
            }
            if (_lib.Layer("read", "book") == null || _lib.Clothes("book_6") == null) throw new Exception("няма книгите");
            foreach (var book in new[] { "book_1", "book_6" })
            {
                _dresser.Book = book;
                _dresser.Frame(_lib, "read", 0, _save.Outfit);
            }
            _save.OwnedClothes.Add("tee_navy");
            _save.Outfit["neck"] = "scarf_red";
            for (int i = 0; i < 4; i++) _dresser.Frame(_lib, "eat", i, _save.Outfit);
        }, 200);
        await step("аксесоари", () =>
        {
            foreach (var g in Clothes.All.Where(g => g.SlotId is "glasses" or "neck")) Wear(g);
            foreach (var anim in new[] { "idle", "walk", "read", "dance", "sleep" })
                for (int i = 0; i < 4; i++) _dresser.Frame(_lib, anim, i, _save.Outfit);
        }, 800);
        await step("пижама", () =>
        {
            var night = new Dictionary<string, string>(_save.Outfit);
            foreach (var p in Clothes.PajamaSets)
            {
                foreach (var (slot, id) in Clothes.PajamaOutfit(p)) night[slot] = id;
                foreach (var anim in new[] { "idle", "sleep", "read_sleep" })
                    for (int i = 0; i < 4; i++) _dresser.Frame(_lib, anim, i, night);
                if (Clothes.Find(p.Top) == null || Clothes.Find(p.Pants) == null) throw new Exception("пижама без дрехи: " + p.Id);
            }
            // Без нито една пижама: няма пижама вечер, нито пижамен ден (идва с първата).
            var hadPj = Clothes.PajamaSets.Where(p => _save.OwnedClothes.Contains(p.Key)).Select(p => p.Key).ToList();
            foreach (var k in hadPj) _save.OwnedClothes.Remove(k);
            if (Clothes.HasPajama(_save) || Clothes.CurrentPajama(_save) != null || PajamaTime) throw new Exception("пижама без да е отключена");
            CoreEngine.Bus.Send(new Mecho.Core.StartGameEvent(Mecho.Core.GameEvents.PajamaDay, Force: true));
            if (PajamaDay) throw new Exception("пижамен ден без пижама");
            // Първата пижама – веднага пижамен ден (и сънчо шапчицата с нея).
            _save.OwnedClothes.Add("pajama_mint");
            if (!FirstPajama(true) || !PajamaDay) throw new Exception("първата пижама не пусна пижамен ден");
            CoreEngine.Bus.Send(new Mecho.Core.EndGameEvent(Mecho.Core.GameEvents.PajamaDay, "тест"));
            _save.OwnedClothes.Remove("pajama_mint");
            foreach (var k in hadPj) _save.OwnedClothes.Add(k);
            if (!_save.OwnedClothes.Contains("pajama_classic")) _save.OwnedClothes.Add("pajama_classic");
            // Некупена пижама не се облича; купената – да.
            _save.Pajama = "stars";
            _save.OwnedClothes.Remove("pajama_stars");
            if (Clothes.CurrentPajama(_save)?.Id != "classic") throw new Exception("некупена пижама");
            _save.OwnedClothes.Add("pajama_stars");
            if (Clothes.CurrentPajama(_save)?.Id != "stars") throw new Exception("купената пижама не е сложена");
            _save.Pajama = "classic";
            SetPajamas(false);
            SetPajamas(true);
        }, 300);
        await step("скинове", () =>
        {
            foreach (var skin in Furniture.SkinsFor(Kitchen.Couch)) UseSkin(skin);
            Relax(Scenes.Reading);
            foreach (var skin in Furniture.SkinsFor(Kitchen.Bed)) UseSkin(skin);
            foreach (var skin in Furniture.ByItem.Values.SelectMany(x => x)) UseSkin(skin);
            foreach (var p in Clothes.PajamaSets) { UsePajama(p); PajamaPreview(p); }
            foreach (var skin in Furniture.ByItem.Values.SelectMany(x => x)) if (Furniture.Owns(_save, skin)) SkinImage(skin);
        }, 1000);
        await step("мащаб: за всичко нарисувано", () =>
        {
            var probe = new CookerWindow("Тест: мащаб");
            probe.Place(RadioArt, PixelSize, Area.Left + 200, Area.Bottom);
            SetBearScale(5);
            if (Math.Abs(probe.ArtWidth - RadioArt.PixelWidth * PixelSize) > 0.5) throw new Exception("предметът не смени размера си с мащаба");
            SetBearScale(1);
            SetBearScale(3);
            if (Math.Abs(probe.ArtWidth - RadioArt.PixelWidth * PixelSize) > 0.5) throw new Exception("предметът не се върна в мащаба");
            probe.Close();
        }, 800);
        await step("съблечи", Undress, 1200);
        await step("затвори менюто", () => _menu!.Hide(), 500);
        await step("подарък: тръгва", DevGiftNow, 3000);
        await step("подарък: в средата", DevGiftDrop, 1500);
        await step("подарък: отваряне", () => OpenGift(_giftWindow!), 1500);
        await step("подарък: още един", () => { DevGiftDrop(); OpenGift(_giftWindow!); }, 1000);
        await step("подарък: нов ден", DevGiftNewDay, 500);
        await step("емоции", () =>
        {
            foreach (var e in new[] { "heart", "zzz", "idea", "exclaim", "question", "note", "sweat", "hungry", "cold", "sparkle", "happy", "sad" })
            {
                if (Ui.LoadIcon(System.IO.Path.Combine("no_bubble", "emote_" + e)) == null && Ui.LoadIcon("emote_" + e) == null) throw new Exception("няма рисунка за емоция " + e);
                Emote(e);
                if (CurrentEmote != e) throw new Exception("емоцията не се показа: " + e);
                UpdateLayoutAndWindow();
            }
            // think е лента с кадри („.“ → „...“).
            Emote("think");
            if (CurrentEmote != "think" || _emoteFrames is not { Length: > 1 }) throw new Exception("think не е с кадри");
            UpdateLayoutAndWindow();
        }, 800);
        await step("рисунките по папки (food, kitchen, furniture, skins)", () =>
        {
            foreach (var name in new[] { "food_pizza_margarita", "food_meatballs", "cook_oven", "cook_oven_b",
                                         "couch", "plant_sunflower_3", "gift_red", "shop_couch" })
                if (!_lib.HasProp(name)) throw new Exception("не намира рисунката " + name);
            if (Ui.LoadIcon("food_pizza_margarita") == null) throw new Exception("няма иконка food_pizza_margarita");
        }, 200);
        await step("храната: всяко ястие има рисунка и излиза като една порция; бързо доядане", () =>
        {
            foreach (var f in Kitchen.Foods)
            {
                if (!_lib.HasProp("food_" + f.ArtId)) throw new Exception("няма рисунка food_" + f.ArtId);
                if (f.Count != 1) throw new Exception(f.Id + ": излиза на " + f.Count + " парчета, а трябва една порция");
            }
            if (Kitchen.CookedArt(Kitchen.Foods.First(f => f.Id == "popcorn"), _lib.HasProp) != "food_popcorn") throw new Exception("пуканките още са на парчета");
            if (Kitchen.Foods.First(f => f.Id == "popcorn").Bites < 10) throw new Exception("пуканките не се ядат дълго");
            // Яде – цъкаш два пъти: пита; „Да“ – доядва веднага.
            var meat = Kitchen.Foods.First(f => f.Id == "meatballs");
            StartEating(meat, _lib.GetProp(Kitchen.CookedArt(meat, _lib.HasProp), 16, 16, 0).Image, last: false);
            _lastMealClick = -100;
            if (OfferFinishQuick() || !OfferFinishQuick() || !ChatIsOpen) throw new Exception("двойното цъкане не пита „Да доям ли бързо?“");
            _chat?.Hide();
            FinishMealQuick();
            if (_eating != null) throw new Exception("не доя");
        }, 300);
        await step("храната се отхапва (пиксели, не смаляване)", () =>
        {
            var food = _lib.GetProp("food_cookies", 16, 16, 0).Image;
            static int Opaque(BitmapSource b)
            {
                var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
                var p = new uint[c.PixelWidth * c.PixelHeight];
                c.CopyPixels(p, c.PixelWidth * 4, 0);
                return p.Count(v => v >> 24 != 0);
            }
            var half = Nibbled(food, 1);
            int all = Opaque(food), left = Opaque(half);
            if (half.PixelWidth != food.PixelWidth || half.PixelHeight != food.PixelHeight) throw new Exception("размерът се смени");
            if (left >= all || left < all * 0.4) throw new Exception($"изядени: {all - left} от {all}");
        }, 300);
        await step("закачени задачи и бележки", () =>
        {
            AddTask("Тестова задача за прозорчето", 2);
            AddNote("Тестова бележка");
            SetPinned(PinWindow.Tasks, true);
            SetPinned(PinWindow.Notes, true);
            if (!IsPinned(PinWindow.Tasks) || !IsPinned(PinWindow.Notes)) throw new Exception("не се закачи");
            NotifyCare();
        }, 600);
        await step("задача към мечо-дорото", () =>
        {
            var t = _save.Tasks.First(x => x.Title == "Тестова задача за прозорчето");
            StartFocusOn(t);
            if (FocusTask != t || !InFocus) throw new Exception("мечо-дорото не е по задачата");
            UpdateTimerTag();
            if (!_timerTagShown!.Contains("Тестова")) throw new Exception("задачата не е на табелката");
            StopPomodoro();
            SetTaskDone(t, true);
            if (FocusTask != null) throw new Exception("свършена задача остана текуща");
            SetPinned(PinWindow.Tasks, false);
            SetPinned(PinWindow.Notes, false);
            if (IsPinned(PinWindow.Tasks)) throw new Exception("не се откачи");
            DeleteNote(_save.Notes.First(n => n.Text == "Тестова бележка"));
        }, 600);
        await step("спомени от вчера", () =>
        {
            // Спомените сами не изскачат по време на теста (иначе въпросът пречи на следващите стъпки).
            _save.MemoryDay = _save.MemoryLaterDay = DateTime.Today.ToString("yyyy-MM-dd");
            var y = DayKey(DateTime.Today.AddDays(-1));
            _save.Days.RemoveAll(d => d.Date == y);
            _save.Days.Insert(Math.Max(0, _save.Days.Count - 1), new DayRecord
            {
                Date = y, Pomodoros = 7, WorkMinutes = 200, TasksDone = 4, BigTasks = 1, Foods = { "berries", "berries" },
                FavFed = true, Petted = 5, WokeEarly = true, NapWoken = true, BedAt = DateTime.Today.AddHours(-2),
                MinFullness = 10, MinEnergy = 10, Hobbies = { "reading", "knit" }, Bought = { "тенджера" }, Clothes = 4,
            });
            for (int i = 0; i < 30; i++)
            {
                if (!MorningMemory()) throw new Exception("няма спомен, а вчера е имало много");
                _chat?.Hide();
            }
            LaterMemory();
            // Какво му се яде = желанието (без отделна „любима храна“).
            if (FavoriteFood != null && !Wishes().Contains(FavoriteFood)) throw new Exception("„какво му се яде“ не е от желанията");
            _save.FavFoodSaid = false;
            SayFavoriteWish();
            HideBubble();
        }, 400);
        await step("градинка", () =>
        {
            if (!_save.Owned.Contains(Kitchen.PlantPot)) _save.Owned.Add(Kitchen.PlantPot);
            if (IsAsleep) WakeUp();
            DevClearFood();
            if (_inScene) LeaveScene();
            StartScene(Scenes.Plant, 120);
            if (_gardenWindow == null) throw new Exception("няма градинка");
            // Расте от грижите (8 мин – фаза, най-много 2 на ден) и бавно сам (5 дни).
            _save.PlantStage = 2;
            _save.PlantGrowToday = 0;
            _save.PlantGrowDay = "";
            _save.PlantCareMinutes = 8;
            GrowPlant(fromCare: true);
            if (_save.PlantStage != 3) throw new Exception("растението не порасна от грижите");
            GrowPlant(fromCare: true);
            GrowPlant(fromCare: true);
            if (_save.PlantStage != 4) throw new Exception("порасна повече от 2 фази за ден");
            _save.PlantLastGrow = DateTime.Now.AddDays(-11);
            GrowPlantByTime();
            if (_save.PlantStage != 6) throw new Exception("не порасна само с времето (2 фази за 11 дни)");
            // Стига до ръба, издърпва саксията и почва грижите.
            for (int i = 0; i < 3000 && _gardenPhase < 2; i++) UpdateGarden(Now + i * 0.1);
            if (_gardenPhase != 2 || _plantOut < 1) throw new Exception($"не издърпа саксията (фаза {_gardenPhase}, навън {_plantOut:0.0})");
            foreach (var t in new[] { "wateringcan", "shovel", "scissors" })
                if (!Clothes.All.Any(g => g.Id == t)) throw new Exception("няма инструмент " + t);
            for (int i = 0; i < 40; i++) UpdateGarden(Now + i * 0.1);
            // Капчици от лейката.
            _gardenWaterUntil = Now + 5;
            _plantTool = "wateringcan";
            _anim = "doing";
            for (int i = 0; i < 10; i++) { _nextDrop = 0; UpdateDrops(Now, 0.016); }
            if (_drops.Count == 0) throw new Exception("лейката не капе");
            UpdateLayoutAndWindow();
        }, 1500);
        await step("градинка: свърши", () =>
        {
            LeaveScene();
            if (!_plantPushing) throw new Exception("не бута саксията обратно");
            _plantPushing = false;
            _plantOut = 0;
            HideGarden();
            if (_gardenWindow is { Showing: true }) throw new Exception("саксията не се прибра");
            UpdateDrops(Now, 0.016);
            if (_drops.Count > 0) throw new Exception("капчиците останаха");
        }, 300);
        await step("табелка: иконката е на средата на цифрите", () =>
        {
            _save.PomodoroPhase = PomodoroPhase.Off;
            StartFocus();
            UpdateTimerTag();
            UpdateLayoutAndWindow();
            _timerTag.UpdateLayout();
            SelfTest.Log($"   табелка: иконката е отместена с {Ui.LastIconOffset:0.##} спрямо цифрите ({_timerTag.ActualWidth:0}×{_timerTag.ActualHeight:0})");
            if (_timerRow.Children.Count < 2) throw new Exception("табелката е без иконка или без време");
            StopPomodoro();
            if (!R.Has("walk.leave.work") || R.Has("lamp.ask") == Kitchen.IsOff(Kitchen.Lamp)) throw new Exception("няма реплики за разходка по време на работа / лампа");
            for (int l = 1; l < 6; l++)
                if (Conversations.HungerAskChance(l) < Conversations.HungerAskChance(l + 1)) throw new Exception("по-гладен трябва да пита по-често");
        }, 300);
        await step("главни реплики за храната", () =>
        {
            foreach (var k in new[] { "tool.any.start", "tool.any.during", "tool.any.check", "tool.any.sit", "tool.any.almost", "tool.any.pop",
                                      "food.any.receive", "food.any.chew", "food.any.done", "drink.any.receive", "drink.any.chew", "drink.any.done" })
                if (!R.Has(k)) throw new Exception("няма главни реплики " + k);
            if (R.Has("memory.missed") || R.Has("app.adobe.photoshop")) throw new Exception("спомените / програмите не са закоментирани");
            foreach (var f in Kitchen.Foods)
            {
                var t = FoodTalk.For(f, f.Tool);
                if (t.Receive.Length == 0 || t.Chew.Length == 0 || t.Done.Length == 0) throw new Exception(f.Id + ": няма какво да каже, като яде");
                if (f.Tool != null && f.Id != "berries" && t.During.Length == 0) throw new Exception(f.Id + ": мълчи, докато се готви");
                if (t.Receive.Concat(t.During).Concat(t.Pop).Any(l => l.Contains("{ястие}") || l.Contains("{уред}") || l.Contains("{Уред}") || l.Contains("{Ястие}")))
                    throw new Exception(f.Id + ": остана {ястие}/{уред}");
            }
            if (!FoodTalk.For(Kitchen.Foods.First(f => f.Id == "latte"), Kitchen.CoffeeMachine).Chew.Intersect(R.Get("drink.any.chew")).Any())
                throw new Exception("лате не отпива като напитка");
        }, 300);
        await step("теми от convo.txt", () =>
        {
            if (Conversations.Topics.Count < 20) throw new Exception($"темите в convo.txt са само {Conversations.Topics.Count}");
            var known = new[] { "радост", "мечо-доро", "задачи", "бележки", "почивка", "зар", "прегръдка", "идея", "скица", "остани", "стани" };
            foreach (var t in Conversations.Convo.Values)
                foreach (var o in t.Options)
                {
                    int arrow = o.Reply.LastIndexOf(">>", StringComparison.Ordinal);
                    if (arrow >= 0 && !Conversations.Convo.ContainsKey(o.Reply[(arrow + 2)..].Trim())) throw new Exception($"{t.Id}: няма продължение {o.Reply[(arrow + 2)..].Trim()}");
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(o.Reply + " " + t.Question, @"\[\[([^\]]+)\]\]"))
                        if (!R.Has(m.Groups[1].Value.Replace("{N}", "1"))) throw new Exception($"{t.Id}: няма реплики {m.Groups[1].Value}");
                    foreach (var w in o.Reply.Split(' ').Where(w => w.StartsWith('!') && w.Length > 1))
                        if (!known.Contains(w[1..])) throw new Exception($"{t.Id}: непознато действие {w}");
                }
            foreach (var (name, ask) in Conversations.Topics)
            {
                var q = ask(this);
                if (q.Options.Length < 2 || q.Text.Contains("[[") || q.Text.Contains('{')) throw new Exception($"темата „{name}“ не се показва както трябва: {q.Text}");
            }
            Ask(Conversations.Topics[0].Ask(this));
            _chat?.Hide();
        }, 300);
        await step("разговори от razgovori.txt", () =>
        {
            if (Talks.TopLevel.Length < 100) throw new Exception($"разговорите са само {Talks.TopLevel.Length}");
            foreach (var t in Talks.All.Values)
                foreach (var o in t.Options)
                    if (o.Next != null && !Talks.All.ContainsKey(o.Next)) throw new Exception($"{t.Id}: няма продължение {o.Next}");
            Ask(Talks.Ask(this, Talks.TopLevel[0]));
            _chat?.Hide();
        }, 300);
        await step("радио и хранилка", () =>
        {
            foreach (var id in new[] { Kitchen.Radio, Kitchen.Feeder })
                if (!_save.Owned.Contains(id)) _save.Owned.Add(id);
            bool feeder = !Kitchen.IsOff(Kitchen.Feeder);   // изключена засега – само проверка, че не излиза
            SetRadio(true);
            SetFeeder(true);
            UpdateRadio(Now);
            UpdateFeeder(Now, 0.03);
            if (_radioWindow == null || (_feederWindow == null) == feeder) throw new Exception("радиото или хранилката не се появиха (или изключената хранилка излезе)");
            if (!RadioPlaying) throw new Exception("сложеното радио не свири");
            _save.FeederFood = 2;
            _nextBird = 0;
            UpdateFeeder(Now, 0.03);
            if (feeder && _birdPhase != 1) throw new Exception("птичката не долетя");
            for (int i = 0; i < 60; i++) UpdateFeeder(Now, 0.1);
            SetRadio(false);
            SetFeeder(false);
            UpdateRadio(Now);
            UpdateFeeder(Now, 0.03);
            if (_radioWindow != null || _feederWindow != null) throw new Exception("не се прибраха");
        }, 300);
        await step("уреди: сам сложеното радио се маха, сложеното от Тут остава", () =>
        {
            bool instant = InstantModes;
            InstantModes = true;
            if (_inScene) LeaveScene();
            SetRadio(false);
            UpdateRadio(Now);
            StartScene(Scenes.Music, quiet: true);
            UpdateRadio(Now);
            if (!RadioPlaying || !_save.RadioAuto || _radioWindow == null) throw new Exception("за танца не сложи радиото");
            if (_sideProp != null) throw new Exception("второ радио до мечока");
            LeaveScene();
            UpdateRadio(Now);
            if (RadioPlaced || _radioWindow != null) throw new Exception("сам сложеното радио остана");
            SetRadio(true);
            SetRadioOn(false);
            UpdateRadio(Now);
            StartScene(Scenes.Music, quiet: true);
            if (!RadioPlaying || _save.RadioAuto) throw new Exception("радиото на Тут не се пусна за танца");
            LeaveScene();
            UpdateRadio(Now);
            if (!RadioPlacedByOwner || _save.RadioOn) throw new Exception("радиото на Тут трябва да остане (и пак изключено)");
            // Само по едно: излишно радио се затваря.
            var extra = new CookerWindow("Радио");
            extra.Show();
            CloseDuplicatePlaceables();
            if (extra.IsVisible) throw new Exception("две радиа");
            SetRadio(false);
            UpdateRadio(Now);
            // Растението: сложено от Тут – остава след грижата.
            if (!_save.Owned.Contains(Kitchen.PlantPot)) _save.Owned.Add(Kitchen.PlantPot);
            SetPlant(true);
            UpdatePlacedPlant();
            // Сложеното стои в свой прозорец – мести се с мишката като другите предмети.
            if (_potWindow is not { IsVisible: true }) throw new Exception("сложеното растение не се вижда");
            if (_gardenWindow is { Showing: true }) throw new Exception("растението се вижда два пъти");
            StartScene(Scenes.Plant, quiet: true);
            UpdatePlacedPlant();
            if (_potWindow != null) throw new Exception("в градинката саксията остана и в своя прозорец");
            LeaveScene();
            UpdatePlacedPlant();
            if (!_save.PlantPlaced || _potWindow is not { IsVisible: true }) throw new Exception("сложеното растение изчезна след грижата");
            SetPlant(false);
            UpdatePlacedPlant();
            if (_potWindow != null || _gardenWindow is { Showing: true }) throw new Exception("растението не се прибра");
            InstantModes = instant;
        }, 300);
        await step("предмети: прави нещото само до предмета, иначе се връща", () =>
        {
            bool instant = InstantModes;
            InstantModes = true;
            if (_inScene) LeaveScene();
            SetIdle();
            if (!_save.Owned.Contains(Kitchen.PlantPot)) _save.Owned.Add(Kitchen.PlantPot);
            var area = Area;
            _x = area.Left + area.Width * 0.3;
            SetPlant(true);
            _save.PlantX = area.Left + area.Width * 0.7;
            StartScene(Scenes.Plant, quiet: true);
            _gardenPhase = 2;
            _x = area.Left + area.Width * 0.2;   // „вдигнат и пуснат“ далече от растението
            _tickDt = 0.1;
            UpdateScene(Now);
            if (!_anchorWalk || !_anim.StartsWith("walk")) throw new Exception("далече от растението, а не тръгна към него: " + _anim);
            for (int i = 0; i < 400 && _anchorWalk; i++) UpdateScene(Now);
            if (_anchorWalk || !NearAnchor(PlantAnchor)) throw new Exception("не стигна до растението");
            if (_anim.StartsWith("walk")) throw new Exception("стигна, но не продължи с растението");
            // Вдигнат: виси с „drag“, не полива във въздуха.
            LiftUp();
            if (_anim != "drag") throw new Exception("вдигнат, но анимацията е " + _anim);
            SetState(BearState.Couch, "idle");
            LeaveScene();
            SetPlant(false);
            SetIdle();
            InstantModes = instant;
        }, 300);
        await step("желания: изпълненото се маха", () =>
        {
            _save.WishDay = "";
            // Желанията са събития (може днес да няма): тестът си пуска едно сега. Не е много
            // гладен – иначе понякога иска вид храна („Иска супа“), а не точно ястие.
            _save.Fullness = 60;
            _save.FoodGroup = "";
            var spawned = SpawnWish(DateTime.Now, announce: false) ?? throw new Exception("не се появи желание");
            // Без насрочени за днес (иначе след изпълнението може да изникне същото ястие наново).
            _save.WishTimes = "";
            var w = Wishes();
            if (w.Length == 0) throw new Exception("няма желания");
            // Проверява се новото: по-старите от деня (от по-ранно хранене) още може да траят.
            if (spawned is Food sf && !Kitchen.FitsNow(sf, DateTime.Now)) throw new Exception($"желание не за това хранене: {sf.Id} в {DateTime.Now:HH:mm}");
            bool fulfilled = false;
            var listener = new object();
            CoreEngine.Bus.Subscribe<Mecho.Core.WishFulfilled>(listener, x => fulfilled |= x.FoodId == w[0].Id);
            FulfillWish(w[0]);
            CoreEngine.Bus.Unsubscribe(listener);
            if (Wishes().Contains(w[0])) throw new Exception("изпълненото желание остана");
            if (!fulfilled) throw new Exception("няма сигнал WishFulfilled");
            _save.WishDay = "";
            HideBubble();
        }, 300);
        await step("плавен преход: „Почивай си“ мисли, после почва", () =>
        {
            InstantModes = false;
            if (IsAsleep) WakeUp();
            DevClearFood();
            if (_inScene) LeaveScene();
            SetIdle();
            RelaxRandom();
            if (_inScene) throw new Exception("почна веднага, без да помисли");
            if (_modeDecideAt <= Now) throw new Exception("няма пауза за мислене");
            _modeDecideAt = 0;
            SetIdle();
            _stateTime = 99;
            UpdateIdle(Now);
            if (!_inScene && !_onTrampoline) throw new Exception("след паузата не избра занимание");
            InstantModes = true;
            GetUp();
        }, 300);
        await step("скорост", () => SelfTest.Log("   " + PerfSummary()), 100);
        await step("въпросник: бутон, свободен отговор, файл и спомен", () =>
        {
            if (Survey.All.Count < 10) throw new Exception("въпросникът е празен");
            if (Survey.Plain("✏️ С молив") != "С молив") throw new Exception("етикетът не се чисти: " + Survey.Plain("✏️ С молив"));
            var q = Survey.All["draw_tool"];
            var chat = Survey.Ask(this, q);
            if (chat.FreeText == null || chat.Options.Length < 3) throw new Exception("няма поле или бутони");
            chat.Options[0].Do(this);
            if (_save.Answers["draw_tool"].Text != "С молив") throw new Exception("бутонът не се запомни");
            chat.FreeText(this, "с туш и перо");
            if (_save.Answers["draw_tool"] is not { Free: true, Text: "с туш и перо" }) throw new Exception("написаното не се запомни");
            if (!System.IO.File.ReadAllText(Survey.AnswersPath).Contains("с туш и перо")) throw new Exception("няма го в otgovori.txt");
            string? remark = Survey.RemarkFor(_save, new Random(1));
            if (remark == null || remark.Contains('{')) throw new Exception("спомен: " + remark);
            foreach (var x in Survey.All.Values)
                if (x.Text.Length == 0 || (x.Options.Length == 0 && x.FreeReplies.Length == 0)) throw new Exception("празен въпрос " + x.Id);
            _save.Answers.Clear();
            HideBubble();
        }, 200);
        await step("„Ще се работи ли днес?“ сменя колко пита за работа", () =>
        {
            SetWorkPlan(PlanNo);
            double no = WorkPlanFactor;
            SetWorkPlan(PlanYes);
            if (no >= 0.5 || WorkPlanFactor <= 1) throw new Exception("планът не влияе");
            SetWorkPlan(PlanNo);
            NoteWorkStarted();
            if (WorkPlan != PlanYes) throw new Exception("пуснатата работа не направи деня работен");
            var chat = Conversations.WorkPlan(this, again: false);
            if (chat.Options.Length != 4 || chat.Text.Contains('{')) throw new Exception("въпросът за деня");
            _save.WorkPlan = "";
            _save.WorkPlanDay = "";
        }, 200);
        await step("реплики с {храна}: всички полета се попълват", () =>
        {
            foreach (var key in new[] { "memory.onefood", "memory.feast" })
                foreach (var l in R.Get(key))
                {
                    string line = R.Put(R.Put(R.Put(l, "храна", "мед"), "храна2", "чай"), "име", "Тут");
                    if (line.Contains('{')) throw new Exception($"{key}: остана празно поле в „{line}“");
                }
        }, 100);
        await step("поздрав за всяка част от деня", () =>
        {
            for (int h = 0; h < 24; h++)
                if (!R.Has("greet." + Lines.DaySlot(new DateTime(2026, 1, 1, h, 0, 0)))) throw new Exception($"няма поздрав за {h} ч.");
            foreach (var k in new[] { "greet.back.morning", "greet.back.day", "greet.back.evening", "greet.back.night", "greet.long", "greet.restart" })
                if (!R.Has(k)) throw new Exception("няма " + k);
        }, 100);
        SelfTest.Log("• тест за скорост (доклад)");
        try
        {
            await RunPerfReport();
            foreach (var line in System.IO.File.ReadAllLines(PerfReportPath)) SelfTest.Log("   " + line);
        }
        catch (Exception e) { SelfTest.Log("   тестът за скорост не мина: " + e.Message); }
        await step("нива на глад и умора", () =>
        {
            foreach (var (v, lvl) in new[] { (0.0, 1), (20.0, 1), (21.0, 2), (35.0, 2), (36.0, 3), (50.0, 3), (51.0, 4), (65.0, 4), (66.0, 5), (80.0, 5), (81.0, 6), (95.0, 6) })
                if (NeedLevel(v) != lvl) throw new Exception($"{v} трябва да е ниво {lvl}");
            if (NeedLevel(96) != null) throw new Exception("над 95 няма ниво");
            for (int l = 1; l <= 6; l++)
                foreach (var k in new[] { "hunger", "tired" })
                    if (!R.Has($"need.{k}.{l}")) throw new Exception($"няма реплики need.{k}.{l}");
        }, 100);
        await step("погалване: само когато иска; скритият брояч дава лешници", () =>
        {
            if (BusyEating() || IsResting || IsAsleep) return;
            _save.PetOpenUntil = DateTime.MinValue;
            int count = _save.PetCount;
            Pet();
            if (_save.PetCount != count) throw new Exception("погали се, без да иска");
            _save.PetGoal = _save.PetCount + 1;
            _save.PetOpenUntil = DateTime.Now.AddMinutes(5);
            if (!WantsPetting) throw new Exception("не иска, а трябва");
            int nuts = _save.Hazelnuts;
            Pet();
            int got = _save.Hazelnuts - nuts;
            if (got is < 5 or > 10) throw new Exception("голямата награда не е 5–10 лешника: " + got);
            if (_save.PetCount != 0 || _save.PetGoal < 5) throw new Exception("броячът не започна отначало");
            if (WantsPetting) throw new Exception("след погалването пак иска");
            if (!TodayRecord.Events.Any(e => e.Text == "Погален")) throw new Exception("погалването не е в дневника");
            // Мисията: стигнеш ли я – лешници веднъж, новата почва от утре.
            var rec = TodayRecord;
            var (mid, mstart, mdone, mday) = (_save.MissionId, _save.MissionStart, _save.MissionDone, _save.MissionDoneDay);
            _save.MissionId = "desires20";
            _save.MissionStart = DateTime.Today.ToString("yyyy-MM-dd");
            _save.MissionDone = false;
            int petted = rec.DesiresMet;
            rec.DesiresMet = 20;
            int before = _save.Hazelnuts, items = _save.Owned.Count + _save.OwnedClothes.Count + _save.CouponCodes.Count + _save.RecipePages;
            CheckBearGoal();
            if (!_save.MissionDone || (_save.Hazelnuts <= before && _save.Owned.Count + _save.OwnedClothes.Count + _save.CouponCodes.Count + _save.RecipePages <= items)) throw new Exception("мисията не даде награда");
            int after = _save.Hazelnuts;
            CheckBearGoal();
            if (_save.Hazelnuts != after) throw new Exception("мисията плати два пъти");
            if (CurrentMission.Text != "Изпълни му 20 желания") throw new Exception("новата мисия почна още днес");
            rec.DesiresMet = petted;
            (_save.MissionId, _save.MissionStart, _save.MissionDone, _save.MissionDoneDay) = (mid, mstart, mdone, mday);
            // Желание: появява се в часа си и се изпълнява с разходка/диван.
            _save.Desire = "rest";
            _save.DesireUntil = DateTime.Now.AddMinutes(5);
            if (CurrentDesire != "rest") throw new Exception("желанието не се вижда");
            int met = rec.DesiresMet;
            FulfilDesire("rest");
            if (CurrentDesire != null || rec.DesiresMet != met + 1) throw new Exception("желанието не се изпълни");
            // Едно желание наведнъж: докато иска нещо друго, гушката изчаква; после идва.
            _save.WishUntil.Clear();
            _save.WishTimes = "";
            _save.DesireTimes = "";
            _save.FoodGroup = "";
            string nowMin = ((int)DateTime.Now.TimeOfDay.TotalMinutes).ToString();
            _save.WishPauseUntil = DateTime.MinValue;
            _save.Desire = "walk";
            _save.DesireUntil = DateTime.Now.AddMinutes(5);
            _save.PetTimes = nowMin;
            UpdatePetting();
            if (WantsPetting) throw new Exception("гушката дойде, докато иска разходка");
            if (_save.PetTimes.Length == 0) throw new Exception("гушката не изчака, а пропадна");
            _save.Desire = "";
            _save.WishPauseUntil = DateTime.MinValue;   // часът почивка след желание – тук не чакаме
            if (FreeForWish)
            {
                UpdatePetting();
                if (!WantsPetting) throw new Exception("дошлият час не отвори погалването");
            }
            _save.PetOpenUntil = DateTime.MinValue;

            // Иска да чете: сам не избира четенето (чака теб); твоето „Чети“ го изпълнява.
            if (CanDo(Scenes.Reading))
            {
            _save.Desire = "scene:reading";
            _save.DesireUntil = DateTime.Now.AddMinutes(5);
            for (int i = 0; i < 30; i++)
                if (Scenes.Fun.Where(f => CanDo(f) && !WantedScene(f)).Any(f => f == Scenes.Reading)) throw new Exception("сам би избрал желаното четене");
            int metBefore = rec.DesiresMet;
            StartRandomRelax(null);
            if (CurrentFun == Scenes.Reading) throw new Exception("сам седна да чете, а го искаше от теб");
            if (rec.DesiresMet != metBefore || CurrentDesire != "scene:reading") throw new Exception("сам изпълни желанието");
            GetUp();
            Relax(Scenes.Reading);
            if (CurrentDesire != null || rec.DesiresMet != metBefore + 1) throw new Exception("твоето „Чети“ не изпълни желанието");
            GetUp();

            // Не иска нещо, което тъкмо е правил.
            if (!DoingOrDid("scene:reading")) throw new Exception("пак би поискал четене веднага");
            }

            // Много гладен: вид храна (супа) – коя да е от тях го радва.
            _save.FoodGroup = "soup";
            _save.FoodGroupUntil = DateTime.Now.AddMinutes(30);
            if (!_save.Owned.Contains(Kitchen.Pot)) _save.Owned.Add(Kitchen.Pot);
            if (!_save.Owned.Contains(Kitchen.RecipeId(Kitchen.Foods.First(x => x.Id == "soup_roast")))) _save.Owned.Add(Kitchen.RecipeId(Kitchen.Foods.First(x => x.Id == "soup_roast")));
            if (GroupWish?.Id != "soup") throw new Exception("„Иска супа“ не се вижда");
            if (!WishedFoods().Any(x => x.Id == "soup_roast")) throw new Exception("печената супа няма сърчице при „Иска супа“");
            _save.FoodGroup = "";
        }, 300);
        await step("подарък в лапите", () =>
        {
            _giftWindow?.Close();
            _save.GiftPending = false;
            PresentGift();
            if (_giftRun != GiftRun.Holding || !_save.GiftPending) throw new Exception("не го подаде");
            if (_anim != GiftHoldAnim) throw new Exception("не държи подаръка с hold: " + _anim);
            UpdateLayoutAndWindow();
            if (_carry.Visibility != Visibility.Visible) throw new Exception("подаръкът не се вижда в лапите");
        }, 1500);
        await step("подарък: цъкаш – пуска го, долита в средата и се отваря", () =>
        {
            if (!OpenHeldGift()) throw new Exception("цъкането не го подаде");
            if (_giftWindow == null) throw new Exception("подаръкът не долетя");
        }, 2500);
        // На бавна машина анимацията закъснява – още малко време, ако още не е отворен.
        if (_save.GiftPending) await step("подарък: още малко", () => { }, 3000);
        await step("подарък: отворен", () =>
        {
            if (_save.GiftPending) throw new Exception($"подаръкът не се отвори сам (прозорец: {(_giftWindow == null ? "няма" : _giftWindow.IsVisible ? "вижда се" : "скрит")}, {_giftWindow?.DebugState}, път: {_giftRun})");
            _chat?.Hide();
        }, 500);
        await step("подарък: прекъснат – оставя го в средата", () =>
        {
            _giftWindow?.Close();
            _save.GiftPending = false;
            PresentGift();
            SetIdle();          // прекъсна го (вдигнат, заспа…)
            UpdateGifts(Now);
            if (_giftRun != GiftRun.None || _giftWindow == null || !_save.GiftPending) throw new Exception("не го остави в средата");
            _giftWindow.Close();
            _save.GiftPending = false;
            _chat?.Hide();
        }, 1500);
        await step("подарък: затвори", () => { _giftWindow?.Close(); SetIdle(); }, 300);
        await step("разходка", () =>
        {
            if (IsAsleep) WakeUp();
            if (_inScene) LeaveScene();
            SetIdle();
            GoForWalk(1);
            if (!OnWalk) throw new Exception("не тръгна на разходка");
        }, 6000);
        await step("разходка: повикай го", () =>
        {
            ReturnFromWalk(called: true);
            if (OnWalk || !IsVisible) throw new Exception("не се върна");
        }, 3000);
        await step("сам излиза на разходка", () =>
        {
            SetIdle();
            GoForWalk(2, solo: true);
            if (!OnWalk || !_save.WalkSolo) throw new Exception("не тръгна сам");
        }, 4000);
        await step("сам: връща се и казва какво е правил", () =>
        {
            ReturnFromWalk(called: false);
            if (OnWalk || _save.WalkSolo || !IsVisible) throw new Exception("не се върна от самостоятелната разходка");
            if (!R.Has("walk.leave.solo") || !R.Has("walk.back.solo") || !R.Has("wish.nuts") || !R.Has("wish.page")) throw new Exception("няма реплики за самостоятелна разходка");
        }, 3000);
        await step("цял екран: излиза", () =>
        {
            SetIdle();
            FullscreenNow = () => true;
            _nextFullscreenCheck = 0;
            UpdateFullscreen(Now);                          // the count starts
            if (OnWalk) throw new Exception("излезе веднага, без да изчака");
            _fullscreenSince = Now - FullscreenLeaveAfter - 1;
            _nextFullscreenCheck = 0;
            UpdateFullscreen(Now);
            if (!OnWalk || !_save.WalkFullscreen) throw new Exception("не излезе при цял екран");
            if (!R.Has("walk.leave.fullscreen") || !R.Has("walk.back.fullscreen")) throw new Exception("няма реплики за цял екран");
        }, 4000);
        await step("цял екран: връща се, като свърши", () =>
        {
            FullscreenNow = () => false;
            _nextFullscreenCheck = 0;
            UpdateFullscreen(Now);
            if (!_save.WalkFullscreen) throw new Exception("върна се веднага – трябва да изчака няколко минути");
            _fullscreenOffSince = Now - FullscreenBackAfter - 1;
            _nextFullscreenCheck = 0;
            UpdateFullscreen(Now);
            if (OnWalk || _save.WalkFullscreen) throw new Exception("не се върна, след като цял екран свърши");
            FullscreenNow = DetectFullscreen;
        }, 3000);
        await step("желание: рядко страница рецепта; иначе се брои като желание", () =>
        {
            _save.Fullness = Math.Max(_save.Fullness, 60);
            if (Wishes().Length == 0) SpawnWish(DateTime.Now, announce: false);
            var wishes = Wishes();
            if (wishes.Length == 0) throw new Exception("няма желания");
            int nuts = _save.Hazelnuts, pages = _save.RecipePages;
            string? next = _save.NextRecipe;
            if (Recipes.Next(_save) != null)
            {
                bool thanked = false;
                for (int i = 0; i < 600 && !thanked; i++)
                {
                    TodayRec.WishGifts = 0;
                    thanked = WishThanks(wishes[0]);
                }
                if (!thanked) throw new Exception("не даде страница рецепта за 600 опита");
                if (_save.RecipePages == pages && _save.NextRecipe == next) throw new Exception("нищо не даде");
                if (_save.Hazelnuts != nuts) throw new Exception("за храна-желание още дава отделни лешници");
            }
            TodayRec.WishGifts = 2;
            if (WishThanks(wishes[0])) throw new Exception("даде повече от 2 пъти на ден");
            int met = TodayRec.DesiresMet;
            WishFed();
            if (TodayRec.DesiresMet != met + 1) throw new Exception("изяденото желание не се брои");
            HideBubble();
        }, 400);
        await step("задача с описание + закачен прозорец свит/разгънат", () =>
        {
            AddTask("Задача с описание", 1, "Подробности за задачата");
            var t = _save.Tasks.Last();
            if (t.Description != "Подробности за задачата") throw new Exception("описанието не се запази");
            SetPinned(PinWindow.Tasks, true);
            var pin = _pins[PinWindow.Tasks];
            pin.Height = 333;
            _save.PinTasks.H = 333;
            pin.UpdateLayout();
            double right = pin.Left + pin.ActualWidth;
            pin.ToggleCollapse();
            pin.UpdateLayout();
            if (!pin.IsIcon || pin.ActualWidth > 120 || pin.ActualHeight > 120) throw new Exception($"смаленото не е иконка ({pin.ActualWidth:0}×{pin.ActualHeight:0})");
            if (Math.Abs(pin.Left + pin.ActualWidth - right) > 3) throw new Exception("иконката не е на мястото на таблото");
            pin.ToggleCollapse();
            pin.UpdateLayout();
            if (pin.IsIcon) throw new Exception("не се разгъна");
            if (Math.Abs(pin.Height - 333) > 2) throw new Exception($"след разгъване е {pin.Height:0}, а беше 333");
            SetPinned(PinWindow.Tasks, false);
            DeleteTask(t);
            if (_save.Tasks.Any(x => x.Id == t.Id)) throw new Exception("изтритата задача остана в ядрото");
        }, 600);
        await step("копчето с мечока в таблото отваря и затваря менюто", () =>
        {
            ToggleMenuFrom(MenuWindow.TasksTab, MenuOpenOrJustClosed);
            if (!MenuIsOpen) throw new Exception("не се отвори");
            ToggleMenuFrom(MenuWindow.TasksTab, MenuOpenOrJustClosed);
            if (MenuIsOpen) throw new Exception("не се затвори");
        }, 400);
        await step("въпрос при отворено меню: менюто стои", () =>
        {
            ToggleMenuFrom(MenuWindow.TasksTab, MenuOpenOrJustClosed);
            if (!MenuIsOpen) throw new Exception("менюто не се отвори");
            _menu!.Activate();
            Ask(new ChatQuestion("Тест: кое?", new ChatOption("Това", _ => { }), new ChatOption("Онова", _ => { })));
        }, 800);
        await step("отговорено: менюто още е отворено", () =>
        {
            if (!MenuIsOpen) throw new Exception("менюто се затвори, като Мечо попита");
            _chat!.AnswerFor(0);
        }, 800);
        await step("след отговора менюто е отворено", () =>
        {
            if (!MenuIsOpen) throw new Exception("менюто се затвори след отговора");
            _menu!.Hide();
        }, 300);
        await step("седмица: дни, местене, маркиране", () =>
        {
            var today = TaskToday;
            AddTask("Тест седмица А", 1, quiet: true);
            AddTask("Тест седмица Б", 2, day: today.AddDays(1), tag: "work", minutes: 30, quiet: true);
            AddTask("Тест седмица В", 1, someday: true, quiet: true);
            var a = _save.Tasks.Single(x => x.Title == "Тест седмица А");
            var b = _save.Tasks.Single(x => x.Title == "Тест седмица Б");
            var c = _save.Tasks.Single(x => x.Title == "Тест седмица В");
            if (a.Day != today || b.Day != today.AddDays(1) || c.Day != null) throw new Exception("дните не са верни");
            if (!OrderedTasks().Any(x => x.Id == a.Id) || OrderedTasks().Any(x => x.Id == b.Id)) throw new Exception("„днес“ показва грешните");
            MoveTask(c, today, before: a.Id);
            MarkTask(a, star: true, tag: "work");
            var a2 = _save.Tasks.Single(x => x.Id == a.Id);
            if (!a2.Star || a2.Tag != "work") throw new Exception("не се маркира");
            OpenPlanner();
            Work!.SetView(WorkView.View.Week);
            Work.UpdateLayout();
            if (!PlannerIsOpen) throw new Exception("седмицата не се отвори");
            // Пак отворена – същата (не втора).
            var first = Work;
            OpenPlanner();
            if (Work != first) throw new Exception("отвори втора седмица");
            // Пак отворена „Работа“ е на „Днес“; тестовете по-долу са за „Седмица“.
            if (Work!.CurrentView != WorkView.View.Today) throw new Exception("„Работа“ не се отвори на „Днес“");
            Work.SetView(WorkView.View.Week);
            NotifyCare();
            Work.UpdateLayout();
            Shot(_menu!, "planner_1_open");
            LayoutReport(_menu!, "planner_1_open");
        }, 800);
        DateTime stripFirst = default;
        int stripCount = 0;
        await step("задачи: лентата с дните – назад", () =>
        {
            var p = Work!;
            p.UpdateLayout();
            if (!p.Ready) throw new Exception("лентата не застана на днес");
            if (p.ColumnsShown != p.DayCount) throw new Exception($"колони {p.ColumnsShown}, дни {p.DayCount}");
            stripFirst = p.FirstDay;
            stripCount = p.DayCount;
            p.TestScrollTo(0);
            p.UpdateLayout();
        }, 700);
        await step("задачи: лентата с дните – напред", () =>
        {
            var p = Work!;
            if (p.FirstDay >= stripFirst || p.DayCount <= stripCount) throw new Exception("назад не се добавиха дни");
            if (p.DayCount > 120) throw new Exception($"лентата расте без край: {p.DayCount} дни");
            if (p.Offset < 1) throw new Exception("след добавянето назад лентата не е на същото място");
            stripCount = p.DayCount;
            p.TestScrollTo(1e6);
            p.UpdateLayout();
        }, 700);
        await step("задачи: лентата с дните – днес", () =>
        {
            var p = Work!;
            if (p.DayCount <= stripCount) throw new Exception("напред не се добавиха дни");
            if (p.DayCount > 140) throw new Exception($"лентата расте без край: {p.DayCount} дни");
            p.TestScrollToDay(TaskToday);
            p.UpdateLayout();
            if (p.ColumnsShown != p.DayCount) throw new Exception("колоните не отговарят на дните след разширяване");
            if (p.VisibleCards(TaskToday) < 2) throw new Exception($"днес се виждат {p.VisibleCards(TaskToday)} картички");
            if (p.TestBackShown()) throw new Exception("„Към днес“ се вижда, а сме на днес");
            var (onDay, back) = p.TestWheelOneDay();
            if (!onDay) throw new Exception("колелцето спря между дните");
            if (!back) throw new Exception("един ден от днес, а „Към днес“ го няма");
            p.TestScrollToDay(TaskToday);
            p.UpdateLayout();
        }, 600);
        await step("задачи: подробности, стъпки, повторение, копие", () =>
        {
            var p = Work!;
            var a = _save.Tasks.Single(x => x.Title == "Тест седмица А");
            p.TestSelect(a.Id);
            if (TaskCardWindow.For(a.Id) == null) throw new Exception("картата на задачата не се отвори");
            AddTaskStep(a, "Първа стъпка");
            AddTaskStep(a, "Втора стъпка с много дълго име, което трябва да се пренесе на следващия ред, без да се реже");
            var st = _save.Tasks.Single(x => x.Id == a.Id).StepList;
            SetTaskStepDone(a, st[0].Id, true);
            MarkTask(a, minutes: 45);
            var a2 = _save.Tasks.Single(x => x.Id == a.Id);
            if (a2.StepList.Count != 2 || !a2.StepList[0].Done ) throw new Exception("стъпки");
            AddTask("Дълго име: Подготовка на презентацията за клиента с всички графики и бележки към тях преди срещата", 3,
                "Описание, което също е доста дълго и трябва да се съкрати красиво на картичката.", tag: "personal", minutes: 90, quiet: true);
            NotifyCare();
            p.UpdateLayout();
            Shot(_menu!, "planner_2_details");
            LayoutReport(_menu!, "planner_2_details");
            if (TaskCardWindow.For(a.Id) is { } card)
            {
                MarkTask(a2, priority: 1, due: TaskToday.AddDays(3));
                card.UpdateLayout();
                Shot(card, "task_card");
                LayoutReport(card, "task_card");
                card.Close();
            }
            NewTaskWindow.Show(this, TaskToday, near: _menu);
            if (NewTaskWindow.Current is { } nw)
            {
                nw.UpdateLayout();
                Shot(nw, "task_new");
                LayoutReport(nw, "task_new");
                nw.Close();
            }
            else throw new Exception("„Нова задача“ не се отвори");
            DuplicateTask(a2);
            if (_save.Tasks.Count(x => x.Title.StartsWith("Тест седмица А")) != 2) throw new Exception("няма копие");
        }, 600);
        await step("задачи: изтрий и отмени, търсене", () =>
        {
            var p = Work!;
            var copy = _save.Tasks.Single(x => x.Title == "Тест седмица А (копие)");
            DeleteTask(copy);
            if (!p.ToastShown) throw new Exception("няма „Отмени“");
            p.TestUndo();
            if (!_save.Tasks.Any(x => x.Id == copy.Id)) throw new Exception("„Отмени“ не върна задачата");
            DeleteTask(_save.Tasks.Single(x => x.Id == copy.Id));
            p.TestSearch("презентацията");
            p.UpdateLayout();
            if (p.VisibleCards(TaskToday) != 1) throw new Exception($"търсенето показва {p.VisibleCards(TaskToday)} за днес");
            p.TestSearch("");
            p.UpdateLayout();
        }, 500);
        await step("работа: днес и сега", () =>
        {
            var p = Work!;
            p.SetView(WorkView.View.Today);
            p.UpdateLayout();
            if (p.CurrentView != WorkView.View.Today || p.SideShown != "None") throw new Exception("„Днес“ не се отвори: " + p.SideShown);
            if (p.TodayCards < 2) throw new Exception($"в „Днес“ се виждат {p.TodayCards} задачи");
            // „Днес по часове“: задача в 10:00 за час – блокче в графика.
            var sched = _save.Tasks.Single(x => x.Title == "Тест седмица А");
            ScheduleTask(sched, TaskToday.AddHours(10), 60);
            p.Refresh(true);
            p.UpdateLayout();
            if (p.TimelineBlocks < 1) throw new Exception($"в графика няма блокче ({p.TimelineBlocks})");
            if (_save.Tasks.Single(x => x.Id == sched.Id).Start != TaskToday.AddHours(10)) throw new Exception("часът не се записа");
            Shot(_menu!, "work_today");
            LayoutReport(_menu!, "work_today");
            p.SetView(WorkView.View.Calendar);
            p.UpdateLayout();
            if (p.CalendarBlocks < 1) throw new Exception($"в календара няма блокче ({p.CalendarBlocks})");
            Shot(_menu!, "work_calendar");
            LayoutReport(_menu!, "work_calendar");
            p.TestCalendarMode(2);
            p.UpdateLayout();
            Shot(_menu!, "work_calendar_month");
            LayoutReport(_menu!, "work_calendar_month");
            p.TestCalendarMode(0);
            p.UpdateLayout();
            if (p.CalendarBlocks < 1) throw new Exception($"в деня няма блокче ({p.CalendarBlocks})");
            Shot(_menu!, "work_calendar_day");
            LayoutReport(_menu!, "work_calendar_day");
            p.TestCalendarMode(1);
            p.SetView(WorkView.View.Backlog);
            p.UpdateLayout();
            Shot(_menu!, "work_backlog");
            LayoutReport(_menu!, "work_backlog");
            p.SetView(WorkView.View.Today);
            p.UpdateLayout();
            var a = _save.Tasks.Single(x => x.Title == "Тест седмица А");
            StartFocusOn(a);
            p.UpdateLayout();
            Shot(_menu!, "work_today_focus");
            LayoutReport(_menu!, "work_today_focus");
            StopPomodoro();
        }, 600);
        await step("работа: като човек – нова задача, карта, график", () =>
        {
            var p = Work!;
            p.SetView(WorkView.View.Today);
            p.UpdateLayout();
            var today = TaskToday;
            // Нова задача: пиша името и натискам Enter.
            NewTaskWindow.Show(this, today, near: _menu);
            var nw = NewTaskWindow.Current ?? throw new Exception("„Нова задача“ не се отвори");
            nw.UpdateLayout();
            nw.TitleBox.Text = "Човешка задача";
            PressEnter(nw.TitleBox);
            if (NewTaskWindow.Current != null) throw new Exception("„Нова задача“ не се затвори след Enter");
            var human = _save.Tasks.SingleOrDefault(x => x.Title == "Човешка задача") ?? throw new Exception("Enter не добави задачата");
            if (human.Day != today) throw new Exception("новата задача не е за днес");
            // Празно име + Enter – нищо не се добавя, прозорецът остава.
            int before = _save.Tasks.Count;
            NewTaskWindow.Show(this, today, near: _menu);
            var nw2 = NewTaskWindow.Current ?? throw new Exception("„Нова задача“ не се отвори пак");
            PressEnter(nw2.TitleBox);
            if (NewTaskWindow.Current == null || _save.Tasks.Count != before) throw new Exception("празна задача се добави или затвори прозореца");
            nw2.Close();

            // Картата: бележките се записват.
            p.TestSelect(human.Id);
            var card = TaskCardWindow.For(human.Id) ?? throw new Exception("картата не се отвори");
            card.NotesBox.Text = "Бележка от теста";
            card.TestSave();
            if (_save.Tasks.Single(x => x.Id == human.Id).Description != "Бележка от теста") throw new Exception("бележките не се записаха");
            card.Close();

            // Графикът: пускам задачата в 9:00, местя я с час надолу, разтягам я с половин час.
            p.Refresh(true);
            p.UpdateLayout();
            var tl = p.TodayTimeline ?? throw new Exception("графикът го няма");
            tl.TestDrop(_save.Tasks.Single(x => x.Id == human.Id), 0, 9);
            var h1 = _save.Tasks.Single(x => x.Id == human.Id);
            if (h1.Start != today.AddHours(9) || h1.Minutes != 30) throw new Exception($"пускането в 9:00: {h1.Start:HH:mm}, {h1.Minutes} мин");
            tl.Refresh(true);
            if (!tl.TestDrag(human.Id, 60, resize: false)) throw new Exception("блокчето не е в графика");
            var h2 = _save.Tasks.Single(x => x.Id == human.Id);
            if (h2.Start != today.AddHours(10)) throw new Exception($"местенето с час: {h2.Start:HH:mm}");
            tl.Refresh(true);
            if (!tl.TestDrag(human.Id, 30, resize: true)) throw new Exception("блокчето изчезна след местенето");
            var h3 = _save.Tasks.Single(x => x.Id == human.Id);
            if (h3.Minutes != 60 || h3.Start != today.AddHours(10)) throw new Exception($"разтягането: {h3.Start:HH:mm}, {h3.Minutes} мин");
            // Задачите без час не са в графика (нито бледо): само избраните.
            tl.Refresh(true);
            if (tl.GhostCount > _save.Tasks.Count(x => x.Day == today && x.Done && x.Start == null))
                throw new Exception("задачи без час се показват в графика");
            // „Махни от графика“.
            ScheduleTask(_save.Tasks.Single(x => x.Id == human.Id), null);
            if (_save.Tasks.Single(x => x.Id == human.Id).Start != null) throw new Exception("не се махна от графика");

            // Backlog: „следващата седмица“ отпреди 10 дни – дошло е време.
            var back = AddTask("Задача от Backlog", 1, someday: true, quiet: true, bucket: TaskItem.NextWeek) ?? throw new Exception("задачата за Backlog не се добави");
            int at = TaskState.Open.FindIndex(x => x.Id == back.Id);
            PutTask(back with { BucketAt = today.AddDays(-10) }, at);
            p.Refresh(true);
            p.UpdateLayout();
            if (p.DueCount < 1 || !p.TodayHas("due")) throw new Exception("„Дойде времето“ не излезе");
            MoveTask(_save.Tasks.Single(x => x.Id == back.Id), today);
            if (p.DueCount != 0) throw new Exception("задачата остана в „Дойде времето“");

            // „План за деня“ и „Край на деня“ ги няма – и поканите им не излизат.
            _save.PlannedDay = _save.PlanSeenDay = _save.ShutdownDay = _save.ShutdownSeenDay = "";
            p.Refresh(true);
            p.UpdateLayout();
            if (p.TodayHas("invite:План за деня") || p.TodayHas("invite:Край на деня")) throw new Exception("поканата за план/край на деня пак излиза");

            // Часовете за деня: пита, докато не кажеш; после – лента.
            _save.DayEnd.Clear();
            _save.UsualEnd = -1;
            _save.RestDays[today.ToString("yyyy-MM-dd")] = false; // и в събота/неделя – работен ден за теста
            p.Refresh(true);
            p.UpdateLayout();
            if (!p.TodayAsksHours) throw new Exception("не пита колко часа");
            p.TestHours(today, 18 * 60);
            p.UpdateLayout();
            if (p.TodayAsksHours) throw new Exception("пак пита за часовете");

            // Изскачащите менюта: снимка и подредба.
            var anchorEl = p.TestAnchor;
            var fresh = _save.Tasks.Single(x => x.Id == human.Id);
            void PopupCheck(string name, Action open)
            {
                open();
                if (PixelPopup.LastBox is { } box && PixelPopup.Last is { IsOpen: true } pop)
                {
                    box.UpdateLayout();
                    Shot(box, name);
                    LayoutReport(box, name);
                    pop.IsOpen = false;
                }
                else throw new Exception("менюто не се отвори: " + name);
            }
            PopupCheck("popup_task", () => PixelPopup.Show(anchorEl, null, TaskCards.TaskEntries(this, fresh, null)));
            PopupCheck("popup_tag", () => PixelPopup.Show(anchorEl, "Етикет", TaskCards.TagEntries(this, fresh)));
            PopupCheck("popup_priority", () => PixelPopup.Show(anchorEl, "Приоритет", TaskCards.PriorityEntries(this, fresh)));
            PopupCheck("popup_when", () => DayPicker.Show(anchorEl, today, today, _ => { }, pickBucket: _ => { }));

            // Таблото за ден: утре → днес (едно табло, сменя деня); смалява се и се разгъва на същото място; второ цъкане – откача.
            PinDay(today.AddDays(1));
            if (!IsPinned(PinWindow.Tasks) || BoardDay != today.AddDays(1)) throw new Exception("таблото не закачи утре");
            PinDay(today);
            if (!IsPinned(PinWindow.Tasks) || BoardDay != today) throw new Exception("таблото не се смени на днес");
            var board = _pins[PinWindow.Tasks];
            board.UpdateLayout();
            Shot(board, "board_day");
            double bx = board.Left, by = board.Top;
            board.ToggleCollapse();
            board.UpdateLayout();
            Shot(board, "board_icon");
            board.ToggleCollapse();
            board.UpdateLayout();
            if (Math.Abs(board.Left - bx) > 4 || Math.Abs(board.Top - by) > 4) throw new Exception($"таблото се премести при смаляване: {bx:0},{by:0} → {board.Left:0},{board.Top:0}");
            PinDay(today);
            if (IsPinned(PinWindow.Tasks)) throw new Exception("второто цъкане не откачи таблото");
            _save.PinTasksDay = "";

            foreach (var t in _save.Tasks.Where(x => x.Title is "Човешка задача" or "Задача от Backlog").ToList()) DeleteTask(t);
            _save.DayEnd.Clear();
            _save.RestDays.Clear();
            _save.UsualEnd = -1;
            _save.PlannedDay = _save.PlanSeenDay = "";
            HideBubble();
        }, 600);
        await step("работа: преглед на седмицата", () =>
        {
            var p = Work!;
            p.SetView(WorkView.View.Review);
            p.UpdateLayout();
            var monday = WorkView.WeekOf(TaskToday);
            if (!AddWeekGoal(monday.AddDays(7), "Тестова цел")) throw new Exception("целта не се добави");
            SetWeekThoughts(monday, "добре", "по-рано");
            FinishWeekReview(monday);
            if (!WeekReviewFor(monday).Done || WeekReviewFor(monday.AddDays(7)).Goals.Count != 1) throw new Exception("прегледът не се запази");
            p.UpdateLayout();
            Shot(_menu!, "work_review");
            LayoutReport(_menu!, "work_review");
            _save.WeekReviews.Clear();
            HideBubble();
            p.SetView(WorkView.View.Week);
        }, 600);
        await step("проектът на Мечо: етапите вървят с работата", () =>
        {
            ProjectNoRewards = true;
            try
            {
                void Reset()
                {
                    _save.ProjectPoints = 0; _save.ProjectPaid = 0; _save.GameName = ""; _save.ProjectPlan.Clear(); _save.ProjectGot.Clear();
                    _save.ProjectOpened.Clear(); _save.ProjectOpenedInit = true; _save.ProjectTiers = ""; _save.HallOfFame.Clear();
                    _save.ProjectAnswers.Clear(); _save.ProjectBank = 0; _save.ProjectType = BoardGameProject.Id;
                }
                Reset();
                AddProjectPoints(59);
                if (_save.ProjectPaid != 0) throw new Exception("етапът мина преди 60 точки");
                AddProjectPoints(1);
                if (_save.ProjectPaid != 1 || ProjectNow.Stage != 1) throw new Exception("60 точки, а етап 1 не мина");
                // Сандъчето чака (и въпросът за темата): работата се пази настрана, етапът не мърда.
                if (!ProjectBlocked) throw new Exception("проектът не чака неотвореното сандъче");
                AddProjectPoints(500);
                if (_save.ProjectPaid != 1 || _save.ProjectBank < 500) throw new Exception("проектът продължи без отворено сандъче");
                ClaimProjectReward(0);
                if (PendingQuestion?.Key != "theme" || !ProjectBlocked) throw new Exception("не чака отговор за темата");
                AnswerProject(PendingQuestion!, "Космос");
                // Отложената работа влиза – но спира на следващия етап със сандъче (не го прескача).
                if (_save.ProjectPaid != 2 || !ProjectBlocked) throw new Exception("отложената работа не спря на етап 2: " + _save.ProjectPaid);
                if (_save.ProjectPoints > ProjectTotalTo(1) + 1e-6) throw new Exception("линията мина отвъд чакащия етап");
                double banked = _save.ProjectBank;
                if (banked <= 0) throw new Exception("излишъкът не се запази");
                ClaimProjectReward(1);
                if (PendingQuestion?.Key != "goal" || _save.ProjectBank < banked) throw new Exception("не чака въпроса за играчите");
                AnswerProject(PendingQuestion!, "Събират мед");
                if (_save.ProjectPaid < 3 && _save.ProjectBank >= banked) throw new Exception("отложената работа не продължи след сандъчето");
                // До края: отваря сандъчетата (в обратен ред – може в какъвто ред искаш) и отговаря.
                for (int guard = 0; guard < 200 && !ProjectDone; guard++)
                {
                    AddProjectPoints(400);
                    for (int k = ProjectStages.Length - 1; k >= 0; k--) ClaimProjectReward(k);
                    if (PendingQuestion is { } q) AnswerProject(q, q.Key == "name" ? "Горски тайни" : "Тест");
                }
                for (int k = 0; k < ProjectStages.Length; k++) ClaimProjectReward(k);
                if (!ProjectDone || ProjectHasClaim || HasActiveProject) throw new Exception("проектът не завърши");
                // Кутията вече не е в „Неща“ – трофеят е в „Завършени проекти“, със статистиките.
                if (_save.HallOfFame.Count != 1 || _save.HallOfFame[0].Chests != ProjectStages.Length || _save.HallOfFame[0].DoneDay.Length == 0)
                    throw new Exception("завършеният проект няма статистики");
                if (_save.HallOfFame.Count != 1 || _save.HallOfFame[0].Name != "Горски тайни" || !_save.HallOfFame[0].Facts.Any(x => x.Contains("Космос")))
                    throw new Exception("играта не влезе в „Завършени проекти“ както трябва");
                // Ценността: 7 обикновени, 5 ценни, 3 много ценни (втората половина), специалното накрая.
                string tiers = _save.ProjectTiers;
                if (tiers.Length != ProjectStages.Length || tiers.Count(c => c == 'N') != 7 || tiers.Count(c => c == 'S') != 5 || tiers.Count(c => c == 'G') != 3 || tiers[^1] != 'X'
                    || tiers.Take(ProjectStages.Length / 2).Contains('G')) throw new Exception("сандъчетата не са подредени както трябва: " + tiers);
                // Работата по етапа: при масичката (ако я има), иначе бюрото.
                if (StageNeeds(3) != Kitchen.BoardGame || StageNeeds(7) != Kitchen.Easel || StageNeeds(8) != Kitchen.Desk) throw new Exception("етапите искат други неща");
                if (ProjectDefs.Any(d => d.Stages.Any(s => s.Needs == Kitchen.Computer))) throw new Exception("работи на компютъра (той е за почивка – работата е на лаптопа на бюрото)");
                _focusItem = Kitchen.BoardGame;
                if (Kitchen.Owns(_save, Kitchen.BoardGame) && Kitchen.Owns(_save, Kitchen.Desk) && FurnishingFor(Scenes.Focus)?.Kind != Kitchen.Desk) throw new Exception("работата по настолната игра не е на бюрото");
                _focusItem = null;
                // Снимката: етап 3, сандъчето на етап 2 чака.
                Reset();
                _save.ProjectAnswers["theme"] = "Космос"; _save.ProjectAnswers["goal"] = "Събират мед";
                // Един завършен проект – за снимката на „Завършени проекти“ (menu_bear).
                _save.HallOfFame.Add(new FameEntry { Id = "selftest-zine", Kind = "Зинче с рисунки", Type = ZineProject.Id, Name = "Горски дневник", Facts = new List<string> { "Тема: Гората" }, Done = "2.11.2026",
                    Started = "2026-10-28", DoneDay = "2026-11-02", WorkMinutes = 410, Tasks = 12, Chests = 6, Items = 11, Nuts = 23, Rare = 1 });
                _save.HallOfFame.Add(new FameEntry { Id = "selftest-boardgame", Kind = "Настолна игра", Type = BoardGameProject.Id, Name = "Горски тайни", Facts = new List<string> { "Тема: Космос", "Играчите: Събират мед", "Главен герой: Таралежът" }, Done = "22.11.2026",
                    Started = "2026-11-03", DoneDay = "2026-11-22", WorkMinutes = 2350, Tasks = 48, Chests = 16, Items = 34, Nuts = 71, Rare = 5 });
                var cw = CompletedProjectsWindow.Show(this);
                cw?.UpdateLayout();
                if (cw != null) { Shot(cw, "completed_projects"); cw.Close(); }
                // Всеки завършен проект – своя корица от вида си, никоя два пъти.
                if (_save.HallOfFame.Any(f => !f.Cover.StartsWith("projects/" + f.Type + "_"))) throw new Exception("завършен проект без корица от вида си");
                if (_save.HallOfFame.Select(f => f.Cover).Distinct().Count() != _save.HallOfFame.Count) throw new Exception("една корица на два проекта");
                OpenMenu(MenuWindow.BearTab);
                _menu!.SelfTestShowProjects();
                Shot(_menu, "menu_projects");
                // Плочката във всеки цвят на медала.
                foreach (var (rid, _) in RankTiers.Where(t => t.Id.EndsWith("_1")))
                {
                    _save.RankBadge = rid;
                    _menu.SelfTestShowProjects();
                    Shot(_menu.DoneProjectsBox, "plaque_" + rid);
                }
                _save.RankBadge = "";
                _save.ProjectPaid = 2; _save.ProjectPoints = 60 + 90 + 40; _save.ProjectOpened.Add(0); _save.GameName = "Горски тайни";
                if (!ProjectRewardShown(2) || ProjectRewardShown(3)) throw new Exception("видими са награди отвъд сегашния етап");
                if (ProjectNow.Info.Steps.Length != 3 || ProjectStepsDone != 1) throw new Exception("подетапите: " + ProjectStepsDone + " от " + ProjectNow.Info.Steps.Length);
                string p3 = ProjectRewardPlan(3);
                if (ProjectRewardPlan(3) != p3 || ProjectRewardLabel(p3).Length == 0) throw new Exception("наградата се мени или няма име");
                var pw = ProjectWindow.Open(this, null, 1, "");
                pw.UpdateLayout();
                // Невидимите сандъчета не се теглят предварително (иначе – без дрехи, ако гардеробът дойде по-късно).
                if (_save.ProjectPlan.Skip(5).Any(p => p.Length > 0)) throw new Exception("наградите отвъд видимото са теглени предварително");
                Shot(pw, "project_window");
                LayoutReport(pw, "project_window");
                pw.TestOpened(0, "nuts:6|coupon:pct25|slot:hat");
                pw.UpdateLayout();
                Shot(pw, "project_opened");
                pw.Close();
                // За снимката на „Мечо“: по средата на първия етап.
                Reset();
                _save.ProjectPoints = 30;
                HideBubble();
            }
            finally { ProjectNoRewards = false; }
        }, 300);
        await step("задачи: бързо писане и затваряне", () =>
        {
            SetPinned(PinWindow.Tasks, true);
            _pins[PinWindow.Tasks].UpdateLayout();
            Shot(_pins[PinWindow.Tasks], "board_tasks");
            LayoutReport(_pins[PinWindow.Tasks], "board_tasks");
            // Всяка страница на менюто – при началния и при най-малкия размер: нищо да не се реже и да не изчезва.
            OpenMenu(MenuWindow.BearTab);
            // За снимката на „Храна“: една нова рецепта (значка „НОВО!“ и число на раздела).
            var glowTest = Kitchen.Foods.FirstOrDefault(f => f.Cost > 0 && Kitchen.HasRecipe(f, _save) && !_save.GlowNew.Contains(f.Id));
            if (glowTest != null) _save.GlowNew.Add(glowTest.Id);
            foreach (var small in new[] { false, true })
            {
                foreach (var page in new[] { MenuWindow.PageBear, MenuWindow.PageFood, MenuWindow.PageShop, MenuWindow.PageNotes, MenuWindow.PageMore,
                    MenuWindow.PageToday, MenuWindow.PageFocus, MenuWindow.PageWeek,
                    MenuWindow.PageCalendar, MenuWindow.PageBacklog, MenuWindow.PageReview })
                {
                    _menu!.SelfTestPage(page);
                    _menu.SelfTestSize(small);
                    _menu.UpdateLayout();
                    Shot(_menu, $"menu_{page}{(small ? "_small" : "")}");
                    LayoutReport(_menu, $"menu_{page}{(small ? "_small" : "")}");
                    if (!small) ShotNoSprites(_menu, page);
                    if (page == MenuWindow.PageFood && glowTest != null && !FindAll<System.Windows.Controls.TextBlock>(_menu).Any(t => t.Text == "НОВО!"))
                        throw new Exception("новата рецепта е без значка „НОВО!“");
                }
            }
            if (glowTest != null)
            {
                // Без светеща рамка; мине ли мишката през плочката – „НОВО!“ изчезва.
                _menu!.SelfTestPage(MenuWindow.PageFood);
                _menu.SelfTestSize(false);
                _menu.UpdateLayout();
                var badge = FindAll<System.Windows.Controls.TextBlock>(_menu).FirstOrDefault(t => t.Text == "НОВО!");
                var holder = badge == null ? null : FindAncestor<System.Windows.Controls.Grid>(badge, g => g.Children.Count == 2);
                if (holder == null) throw new Exception("няма плочка с „НОВО!“");
                if (FindAll<System.Windows.Shapes.Rectangle>(holder).Any(r => r.Effect != null)) throw new Exception("новата рецепта още свети с рамка");
                holder.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
                if (_save.GlowNew.Contains(glowTest.Id)) throw new Exception("мина с мишката, а „НОВО!“ остана");
                _save.GlowNew.Remove(glowTest.Id);
            }
            // Началните рецепти (портокаловият сок, сандвичът) не са „нови“.
            LearnOwnedDefaultRecipes();
            if (_save.GlowNew.Contains("juice_orange")) throw new Exception("портокаловият сок е „НОВО!“ от самото начало");
            // Кутиите от кода трябва да са станали спрайтове boxes/*.png (UiSkin.AutoSkin).
            SelfTest.Log($"  кутии-спрайтове: {UiSkin.AutoCount}");
            foreach (var g in FindAll<System.Windows.Controls.Border>(_menu!).Where(x => x.BorderBrush != null || UiSkin.Get(x) != null).GroupBy(UiSkin.Why).OrderByDescending(g => g.Count()))
                SelfTest.Log($"    {g.Key}: {g.Count()}");
            // Кои шаблони с кои цветове (контур / фон) – по всички страници (за рамките на ръка).
            {
                var named = typeof(Ui).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                    .Where(f => f.GetValue(null) is SolidColorBrush).GroupBy(f => ((SolidColorBrush)f.GetValue(null)!).Color).ToDictionary(g => g.Key, g => g.First().Name);
                string N(Color c) => c.A == 0 ? "-" : (named.TryGetValue(c, out var n) ? n : "") + $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
                var looks = new Dictionary<string, int>();
                var pages = new[] { MenuWindow.PageBear, MenuWindow.PageFood, MenuWindow.PageShop, MenuWindow.PageNotes, MenuWindow.PageMore,
                    MenuWindow.PageToday, MenuWindow.PageFocus, MenuWindow.PageWeek, MenuWindow.PageCalendar, MenuWindow.PageBacklog, MenuWindow.PageReview };
                foreach (var page in pages)
                {
                    _menu!.SelfTestPage(page);
                    _menu.UpdateLayout();
                    foreach (var bd in FindAll<System.Windows.Controls.Border>(_menu))
                        if (bd.IsVisible && UiSkin.AutoLook(bd) is { } lk)
                        {
                            string k = $"{lk.Name,-9} контур {N(lk.Line),-22} фон {N(lk.Fill)}";
                            looks[k] = looks.GetValueOrDefault(k) + 1;
                        }
                }
                SelfTest.Log("  кутии по вид:");
                foreach (var kv in looks.OrderByDescending(kv => kv.Value)) SelfTest.Log($"    {kv.Value,4}  {kv.Key}");
            }
            if (UiSkin.AutoCount == 0) throw new Exception("нито една кутия не стана спрайт (boxes/*.png)");
            // По-голям мащаб (като Windows на 125% и 150%).
            foreach (var zoom in new[] { 1.25, 1.5 })
            {
                _save.UiZoom = zoom;
                _menu!.ApplyZoom();
                _menu.SelfTestSize(false);
                foreach (var page in new[] { MenuWindow.PageBear, MenuWindow.PageToday, MenuWindow.PageWeek, MenuWindow.PageCalendar })
                {
                    _menu.SelfTestPage(page);
                    _menu.UpdateLayout();
                    LayoutReport(_menu, $"zoom{zoom * 100:0}_{page}");
                }
            }
            _save.UiZoom = 1;
            _menu!.ApplyZoom();
            _menu.SelfTestSize(false);
            // Всички цветове на менюто – Мечо и Седмица (снимки за преглед).
            foreach (var theme in UiThemes.All)
            {
                if (!UiThemes.Owns(_save, theme)) _save.Owned.Add(theme.Key);
                UseUiTheme(theme);
                foreach (var page in new[] { MenuWindow.PageBear, MenuWindow.PageWeek })
                {
                    _menu.SelfTestPage(page);
                    _menu.UpdateLayout();
                    Shot(_menu, $"theme_{theme.Id}_{page}");
                    LayoutReport(_menu, $"theme_{theme.Id}_{page}");
                }
            }
            UseUiTheme(UiThemes.All[0]);
            _menu!.SelfTestSize(null);
            _menu.Hide();
            SetPinned(PinWindow.Tasks, false);
            ClosePlanner();
            if (PlannerIsOpen) throw new Exception("седмицата не се затвори");
            foreach (var t in _save.Tasks.Where(x => x.Title.StartsWith("Тест седмица") || x.Title.StartsWith("Дълго име")).ToList()) DeleteTask(t);
        }, 500);
        await step("обиколка: начало и избор", () =>
        {
            StartTutorial();
            if (_tutorialStep != 0 || _tutorial is not { IsShown: true }) throw new Exception("обиколката не се показа");
            if (TutorialTarget("bear") == null) throw new Exception("няма квадратче около мечока");
            TutorialEvent("next");                  // на първата се избира – „напред“ не бива да мине
            StartTutorial(1);                       // „Да, хайде.“
        }, 500);
        // Всяка стъпка: квадратчето е около нещо, после се прави каквото пише (или „Напред“).
        for (int k = 1; k < TutorialSteps.Length - 1; k++)
        {
            int stepNo = k;
            await step($"обиколка: стъпка {stepNo}", () =>
            {
                if (_tutorialStep != stepNo) throw new Exception($"обиколката е на стъпка {_tutorialStep}, а трябва {stepNo}");
                var st = TutorialSteps[stepNo];
                bool noTarget = st.Target != "none" && TutorialTarget(st.Target) == null;
                if (st.Next)
                {
                    if (!TutorialWaitsNext) throw new Exception("стъпката „разгледай“ не чака „Напред“");
                    if (_menu != null && _menu.IsVisible && !TutorialLocksMenu) throw new Exception("менюто може да се затвори по време на обиколката");
                    // Нищо в менюто не се натиска на „разгледай“ (освен местенето на задачи).
                    if (st.Allow != "drag" && _menu != null && _menu.IsVisible && TutorialAllowsClick(new Point(_menu.Left + 20, _menu.Top + 20), false, _menu))
                        throw new Exception("на „разгледай“ менюто се цъка");
                    TutorialEvent("next");
                    if (noTarget) throw new Exception($"няма квадратче около „{st.Target}“");
                    return;
                }
                TutorialEvent("next");               // „напред“ не бива да прескача стъпка с действие
                switch (st.Until)
                {
                    case "menu": OpenMenu(MenuWindow.BearTab); break;
                    case "newtask": NewTaskWindow.Show(this, TaskToday, near: _menu); break;
                    case "taskadded": TutorialTaskAdded(false); break;
                    case "cook:berries": Cook(Kitchen.Foods.First(f => f.Cost == 0)); break;
                    case "ate:berries": DevClearFood(); TutorialEvent("ate:berries"); break;
                    case { } u when u.StartsWith("page:"): _menu!.ShowPage(u[5..]); break;
                }
                if (st.Until == "taskadded") Dispatcher.BeginInvoke(() => NewTaskWindow.Current?.Close());
                if (noTarget) throw new Exception($"няма квадратче около „{st.Target}“");
            }, 450);
        }
        await step("обиколка: край", () =>
        {
            if (_tutorialStep != TutorialSteps.Length - 1) throw new Exception("не стигна до последната стъпка: " + _tutorialStep);
            // По време на урока менюто се мести и му се мени размерът (дръжката), но бутоните не се натискат.
            if (_menu is { IsVisible: true } mw)
            {
                var grip = FindAll<System.Windows.Controls.Primitives.ResizeGrip>(mw).FirstOrDefault();
                if (grip == null || !IsWindowChrome(grip, mw)) throw new Exception("урокът спира дръжката за размер на менюто");
                var anyButton = FindAll<FrameworkElement>(mw).FirstOrDefault(f => f.Cursor == System.Windows.Input.Cursors.Hand && f.IsVisible);
                if (anyButton != null && IsWindowChrome(anyButton, mw)) throw new Exception("урокът пуска бутоните като „рамка“");
                var mover = FindAll<FrameworkElement>(mw).FirstOrDefault(f => f.Cursor == System.Windows.Input.Cursors.SizeAll);
                if (mover == null || !IsWindowChrome(mover, mw)) throw new Exception("урокът спира местенето на менюто");
            }
            StartTutorial(TutorialSteps.Length);    // „Да!“ на последната
            _menu?.Hide();
            if (!_save.TutorialDone || _tutorial is { IsShown: true }) throw new Exception("обиколката не се затвори");
        }, 500);
        await step("сандвич на масата", () =>
        {
            var sandwich = Kitchen.Foods.First(f => f.Id == "sandwich_veg");
            if (!Kitchen.CanCook(sandwich, new SaveData())) throw new Exception("сандвичът не е винаги отключен");
            if (Kitchen.CategoryOf(sandwich) == "Напитки") throw new Exception("грешна категория");
            TestCook(sandwich);
            if (_cook?.Tool != Kitchen.Table) throw new Exception("сандвичът не е на масата");
            EndCooking(food: null);
            DevClearFood();
            Sounds.Play(_save);
        }, 1500);
        await step("ядро: работи, модулите са пуснати, мостът пуска сигнали", () =>
        {
            if (!CoreEngine.Started) throw new Exception("ядрото не е пуснато");
            if (CoreEngine.Modules.Modules.FirstOrDefault(m => m.Id == "legacy.bridge") is not { Status: Mecho.Core.ModuleStatus.Running })
                throw new Exception("мостът към стария код не работи");
            // Вълна 1: лешниците, притежаваното и предметите на земята са само в ядрото.
            foreach (var id in new[] { "economy", "placement", "bear", "needs", "kitchen", "work", "tasks", "wardrobe", "gifts", "garden", "events", "interactions" })
                if (!CoreEngine.Modules.IsRunning(id)) throw new Exception($"модулът {id} не работи");
            int nuts = CoreEngine.Store.Get<Mecho.Core.WalletState>().Nuts;
            if (_save.Hazelnuts != nuts || _save.LegacyHazelnuts != 0) throw new Exception("лешниците не са в ядрото");
            var needs = CoreEngine.Store.Get<Mecho.Core.NeedsState>();
            if (Math.Abs(needs.Energy - _save.Energy) > 0.001 || _save.LegacyEnergy != 0) throw new Exception("нуждите не са в ядрото");
            int before = nuts;
            _save.Hazelnuts += 3;   // стар код → команда → ядро
            if (CoreEngine.Store.Get<Mecho.Core.WalletState>().Nuts != before + 3) throw new Exception("старият код не пише в ядрото");
            _save.Hazelnuts -= 3;
            _save.Owned.Add("selftest_item");
            if (!CoreEngine.Store.Get<Mecho.Core.InventoryState>().Has("selftest_item")) throw new Exception("притежаваното не е в ядрото");
            _save.Owned.Remove("selftest_item");
            string tmp = System.IO.Path.Combine(SaveData.Folder, "core_check.json");
            _save.Core = CoreEngine.Store.Export();
            _save.SaveTo(tmp);
            string json = System.IO.File.ReadAllText(tmp);
            if (json.Contains("\"Hazelnuts\"") || json.Contains("\"Owned\"") || json.Contains("\"WishList\"") || json.Contains("\"CookFood\"") || json.Contains("\"PomodoroPhase\"") || json.Contains("\"TimerEndsAt\"") || json.Contains("\"TimerIsWork\"") || json.Contains("\"TaskHistory\"") || json.Contains("\"CouchSkin\"") || json.Contains("\"PlantStage\"") || json.Contains("\"GiftDay\"")) throw new Exception("старите полета пак се записват (двоен източник)");
            if (!json.Contains("economy.wallet")) throw new Exception("ядрото не е в записа");
            _coreNeeds = null;
            CoreEngine.Bus.Subscribe<Mecho.Core.NeedsChanged>(_coreListener, s => _coreNeeds = s);
            _save.Energy = Math.Max(0, _save.Energy - 20);
        }, 1600);
        await step("ядро: NeedsChanged дойде по шината", () =>
        {
            CoreEngine.Bus.Unsubscribe(_coreListener);
            if (_coreNeeds == null) throw new Exception("мостът не пусна NeedsChanged за 1,5 с");
            if (CoreEngine.Modules.Modules.Any(m => m.Status == Mecho.Core.ModuleStatus.Faulted)) throw new Exception("има спрян модул");
            if (_save.Core == null && !CoreEngine.Store.IsDirty) PersistNow();
        }, 200);
        await step("developer панел", () =>
        {
            var dev = new DevWindow(this);
            dev.Show();
            dev.UpdateLayout();
            Shot(dev, "dev_window");
            dev.Close();
        }, 500);
        await step("developer: Dev Mode (всичко) и връщане", () =>
        {
            if (DevMode) SetDevMode(false);
            int owned = _save.Owned.Count, nuts = _save.Hazelnuts;
            SetDevMode(true);
            if (!DevMode || !Kitchen.Upgrades.All(u => _save.Owned.Contains(u.Id))) throw new Exception("Dev Mode не отключи всичко");
            SetDevMode(false);
            if (DevMode || _save.Owned.Count != owned || _save.Hazelnuts != nuts) throw new Exception("Dev Mode не върна прогреса");
            if (!DevPasswordOk("mecho") || DevPasswordOk("tut")) throw new Exception("паролата не се проверява");
        }, 500);
        await step("developer: живот, времето, разговори", () =>
        {
            foreach (var (group, label, act) in DevCommands())
            {
                if (group is not ("Живот" or "Времето и печицата" or "Разговори и въпроси")) continue;
                try { act(); }
                catch (Exception e) { throw new Exception($"„{label}“: {e.Message}"); }
                _chat?.UpdateLayout();
                _chat?.Hide();
            }
            EndVisitor();
            SetHeaterPlaced(false);
            _save.Owned.Remove(Kitchen.Heater);
            _tempC = null;
            Weather.Fake(-1, 0);
            GetUp();
            SetIdle();
        }, 2000);
        await step("SOS", () =>
        {
            var list = Motivations.Parse("- https://example.com Пример\n- [Име](https://example.org)\n- Текст\nдруго");
            if (list.Count != 3 || list[0].Name != "Пример" || list[1].Link != "https://example.org" || list[2].Link != null)
                throw new Exception("Motivations.Parse");
            Sos();
            _chat?.UpdateLayout();
        }, 800);
        await step("SOS: друго", () => { Sos(); _chat?.Hide(); }, 500);
        await step("седи", () => { if (_inScene) LeaveScene(); StartScene(Scenes.Sit, quiet: false); }, 800);
        await step("сам решава: почивка или работа", () =>
        {
            LeaveScene();
            _freeUntil = 0;
            if (!FreeCycleStep() || !AutoMode || !(RelaxesRandomly || WorksRandomly)) throw new Exception("не избра сам");
        }, 1000);
        await step("часовник почивка/работа", () =>
        {
            var monday = new DateTime(2026, 10, 12);
            if (WorkChance(monday.AddHours(10)) < 0.8 || WorkChance(monday.AddHours(12.75)) > 0.2 ||
                WorkChance(monday.AddHours(15)) < 0.7 || WorkChance(monday.AddHours(20)) > 0.3 || WorkChance(monday.AddDays(5).AddHours(11)) > 0.3)
                throw new Exception("грешен часовник");
            StopAction();
            if (AutoMode || _inScene) throw new Exception("не спря");
        }, 500);
        await step("работи си", () => { WorkRandom(); if (!WorksRandomly) throw new Exception("не работи"); }, 1000);
        await step("цъкнат: реплики според заниманието и състоянието", () =>
        {
            double energy = _save.Energy, full = _save.Fullness;
            var live = Scenes.All.Where(s => s.Unlock == null || !Kitchen.IsOff(s.Unlock)).ToArray();   // изключените мълчат
            var ids = live.Select(s => (s.Id, Group: Scenes.Work.Contains(s) ? "work" : "relax")).Append(("sit", "relax")).Append(("focus", "work"));
            // „Тъкмо {какво}… Да спра ли?“: всяко занимание казва какво прави в първо лице
            // (не името от менюто – „Играй настолна игра“).
            foreach (var sc in live.Append(Scenes.Focus).Append(Scenes.Sit))
            {
                if (string.IsNullOrWhiteSpace(sc.Doing) || char.IsUpper(sc.Doing[0]) || sc.Doing == sc.Name)
                    throw new Exception($"„{sc.Id}“ няма какво прави в първо лице");
                if (sc != Scenes.Focus && sc != Scenes.Sit && sc != Scenes.Trampoline && !R.Has($"scene.{sc.Id}.intent"))
                    throw new Exception("няма намерение за " + sc.Id);
            }
            if (Scenes.All.Select(x => x.Name).Distinct().Count() != Scenes.All.Length) throw new Exception("две занимания с едно име");
            foreach (var (id, group) in ids)
            {
                if (!R.Has("poke." + id)) throw new Exception("няма реплики за " + id);
                foreach (var (e, f) in new[] { (80.0, 80.0), (10.0, 80.0), (80.0, 10.0), (10.0, 10.0) })
                {
                    _save.Energy = e;
                    _save.Fullness = f;
                    if (string.IsNullOrWhiteSpace(PokeLine(id, group))) throw new Exception($"празна реплика за {id} ({e}/{f})");
                }
            }
            _save.Energy = energy;
            _save.Fullness = full;
        }, 200);
        await step("цъкнат: първо казва нещо, второто пита дали да спре", () =>
        {
            _offerUntil = 0;
            _lunchAskUntil = 0;
            _heaterAskUntil = 0;
            _napAskUntil = 0;
            _lastActionPoke = -100;
            _chatOpenAtPress = false;
            if (ChatIsOpen) _chat!.Hide();
            _save.Energy = 60;
            // Нищо от предишните стъпки да не пречи (яде, пие, работи, на разходка…).
            if (_eating != null) { _eating = null; _held.Source = null; }
            if (_inScene) LeaveScene();
            if (_save.PomodoroPhase != PomodoroPhase.Off) StopPomodoro();
            if (TimerRunning) StopTimer();
            if (OnWalk) ReturnFromWalk(called: true);
            DevClearFood();
            // Доставка от покупките в предишните стъпки: кашонът пада в случаен момент и
            // Relax → OpenParcelFirst го праща към него (затова понякога „върви“, а не чете).
            ClearDeliveries();
            HideBubble();
            // Без плавния преход и без недовършена разходка/връщане от предишните стъпки
            // (иначе понякога още върви, когато се проверява – нестабилен тест).
            bool instant = InstantModes;
            InstantModes = true;
            _walkingOut = _walkingBack = _peeking = false;
            SetIdle();
            Relax(Scenes.Reading);
            InstantModes = instant;
            if (!InAction)
                throw new Exception($"не седна да чете: фокус={InFocus}, кътче={_inScene}/{_scene?.Id}, състояние={_state}/{_anim}, яде={_eating != null}, храна={WaitingForFood}, разходка={OnWalk}, спи={IsAsleep}");
            OnLeftClick();
            if (ChatIsOpen) throw new Exception("първото цъкване пита, вместо да каже нещо");
            OnLeftClick();
            if (!ChatIsOpen) throw new Exception("второто цъкване не пита дали да спре");
            _chat!.Hide();
            GetUp();
        }, 500);
        await step("цъкнат, докато работи си", () =>
        {
            Ask(Conversations.StopAction(this, CurrentActionName));
            _chat?.UpdateLayout();
            _chat?.Hide();
            GetUp();
        }, 500);
        await step("обяд: въпрос", () => { Ask(Conversations.Lunch()); _chat?.UpdateLayout(); _chat?.Hide(); }, 300);
        await step("студено: печица", () =>
        {
            bool had = Kitchen.Owns(_save, Kitchen.Heater);
            _save.Owned.Remove(Kitchen.Heater);
            _tempC = 3;
            TalkAboutWeather();
            if (WeatherText == null) throw new Exception("няма текст за времето");
            _save.Owned.Add(Kitchen.Heater);
            SetHeaterPlaced(false);
            TalkAboutWeather();
            if (!TakeHeaterQuestion()) throw new Exception("не пита за печицата");
            _chat?.UpdateLayout();
            _chat?.Hide();
            SetHeater(true);
            UpdateHeater(Now);
            if (_heaterWindow == null) throw new Exception("печицата не се показа");
            TalkAboutWeather();
            WarmUpByHeater();
            _nextCloserLine = 0;
            AskHeaterCloser(Now);
            if (!had) _save.Owned.Remove(Kitchen.Heater);
        }, 1500);
        await step("горещо: изгася печицата", () =>
        {
            _tempC = 30;
            _save.Owned.Add(Kitchen.Heater);
            TalkAboutWeather();
            _ = Warmth;
            if (_save.HeaterOn) throw new Exception("в жегата печицата остана включена");
            SetHeaterPlaced(false);
            UpdateHeater(Now);
            if (_heaterWindow != null) throw new Exception("печицата не изчезна");
            _save.Owned.Remove(Kitchen.Heater);
            _tempC = null;
            GetUp();
            SetIdle();
        }, 800);
        await step("реплики без повторение", () =>
        {
            var deck = Enumerable.Range(0, 8).Select(i => $"тест {i} {{0}}").ToArray();
            var seen = new HashSet<string>();
            for (int i = 0; i < deck.Length; i++) seen.Add(Lines.Pick(deck, "Тут"));
            if (seen.Count != deck.Length) throw new Exception("репликите се повтарят");
            for (int i = 0; i < 40; i++) if (string.IsNullOrEmpty(Lines.Chat("Тут"))) throw new Exception("празна приказка");
            for (int i = 0; i < 40; i++) Conversations.Next(this);
        }, 200);
        await step("студ по нива", () =>
        {
            foreach (var (t, lvl) in new[] { (22.0, 0), (15.0, 0), (10.0, 0), (5.0, 0), (4.0, 2), (0.0, 2), (-1.0, 3), (-4.0, 3), (-5.0, 4), (-10.0, 4) })
            {
                _tempC = t;
                if (ColdLevel != lvl) throw new Exception($"{t}°C: ниво {ColdLevel}, а трябва {lvl}");
                TalkAboutWeather();
                if (WeatherText == null) throw new Exception("няма текст");
            }
            _tempC = null;
        }, 300);
        await step("хълца", Hiccup, 9000);
        await step("киха", Sneeze, 4000);
        await step("намира нещо", FindSomething, 3500);
        await step("любимото място", () => { _nextFavSpot = 0; GoToFavSpot(); }, 6000);
        await step("сутрешен ритуал", () => { _save.RitualDay = ""; MorningRitual(); }, 6000);
        await step("гост: пчеличка", () => { SetIdle(); StartVisitor(); _visitorX = _x - _visitorDir * 150; }, 2500);
        await step("пчеличката кръжи", () =>
        {
            if (_visitor == null) throw new Exception("пчеличката я няма");
            if (!_visitorGreeted) throw new Exception("не дойде до мечока");
        }, 6000);
        await step("пчеличката отлетя", () => { if (_visitor != null) EndVisitor(); }, 300);
        await step("времето и настроението", () =>
        {
            foreach (var k in new[] { "rain", "heavyrain", "snow", "storm", "fog", "windy", "frost", "heat", "cold", "cool", "sunny", "cloudy" })
                if (R.Get("weather." + k).Length == 0) throw new Exception("няма реплики за " + k);
            Joy(JoyPetted); Joy(JoyFed); Joy(JoyWorked);
            if (JoyToday != 3) throw new Exception("настроението не се брои");
            for (int i = 0; i < 12; i++) MoodLine();
            Say(R.Pick("away.echo", _save.OwnerName), 1);
            Say(R.Pick("welcome.back", _save.OwnerName), 1);
            SetIdle();
        }, 500);
        await step("желания и какво му се яде", () =>
        {
            _nextWish = 0;
            UpdateWishes(Now);
            var c = Wishes();
            if (c.Any(f => !Kitchen.CanCook(f, _save))) throw new Exception("иска нещо, което не може да се сготви");
            // Желанията са за сегашното хранене (закуска – закуска…); странното – не е между тях.
            if (c.Any(f => !Kitchen.FitsNow(f, DateTime.Now))) throw new Exception("желание не за това хранене");
            if (OddCravingNow is { } odd && Kitchen.FitsNow(odd, DateTime.Now)) throw new Exception("странното желание не е странно");
            if (Kitchen.Foods.Any(f => Kitchen.MealsOf(f) == Kitchen.Meal.None)) throw new Exception("храна без хранене");
            if (!R.Has("craving.odd") || !R.Has("craving.odd.done") || !R.Has("craving.odd.no") || !R.Has("wish.appear")) throw new Exception("няма реплики за желанията");
            double full = _save.Fullness;
            _save.Fullness = 10;
            Ask(Conversations.Next(this));
            _chat?.UpdateLayout();
            _chat?.Hide();
            _save.Fullness = full;
            for (int i = 0; i < 20; i++) MoodLine();
            if (c.Length > 0) DoneLine(c[0]);
            var plain = new System.Windows.Controls.TextBlock();
            Ui.SetRichText(plain, "*прозява се* Добре… *търка очи*");
        }, 300);
        await step("целта в магазина", () =>
        {
            var removed = new[] { Kitchen.Wardrobe, Kitchen.Pot, Kitchen.Pan, Kitchen.Radio, Kitchen.Easel, Kitchen.YogaMat }
                .Where(id => _save.Owned.Remove(id)).ToList();
            _save.GoalId = null;
            _save.GoalChoices.Clear();
            if (Goal != null || GoalChoices.Count != 1 || GoalChoices[0].Id != Kitchen.Wardrobe)
                throw new Exception("в началото изборът не е само гардеробът");
            RerollGoal(Kitchen.Wardrobe);
            if (GoalRerollUsed || GoalChoices[0].Id != Kitchen.Wardrobe) throw new Exception("гардеробът се смени с „Друго“");
            OpenMenu(MenuWindow.ShopTab);
            _menu!.UpdateLayout();
            ChooseGoal(Kitchen.Wardrobe);
            if (Goal?.Id != Kitchen.Wardrobe) throw new Exception("гардеробът не стана цел");
            _save.Hazelnuts += Goal.Price;
            TodayRec.UpgradesBought = 0;
            TakeGoal();
            if (Kitchen.Owns(_save, Kitchen.Wardrobe)) throw new Exception("гардеробът е отключен преди доставката");
            if (GoalChoices.Any(u => u.Id == Kitchen.Wardrobe)) throw new Exception("поръчаният гардероб пак е в избора");
            ReceiveOrdersNow();
            if (!Kitchen.Owns(_save, Kitchen.Wardrobe)) throw new Exception("гардеробът не се купи");
            if (WardrobeBonus.Any(id => !_save.OwnedClothes.Contains(id))) throw new Exception("гардеробът дойде без тениската и дънките");
            var c = GoalChoices;
            if (c.Count != 3) throw new Exception("изборът не е от три");
            if (!c.Any(u => u.Id is Kitchen.Pot or Kitchen.Pan)) throw new Exception("няма тенджера/тиган в избора");
            RerollGoal(c[0].Id);
            if (!GoalRerollUsed) throw new Exception("„Друго“ не сработи");
            ChooseGoal(GoalChoices[1].Id);
            var d = Goal ?? throw new Exception("не се избра цел");
            _menu!.SelfTestShop();
            _save.Hazelnuts += d.Price;
            TodayRec.UpgradesBought = 0;
            TakeGoal();
            ReceiveOrdersNow();
            if (!Kitchen.Owns(_save, d.Id)) throw new Exception("целта не се купи");
            if (GoalChoices.Count == 0 && Goal == null && !AllGoalsDone) throw new Exception("няма нов избор");
            // Дневният лимит: след 2–3 покупки „Купи“ не купува, до утре.
            TodayRec.UpgradesBought = UpgradeLimitToday;
            if (!ShopSoldOut) throw new Exception("лимитът за деня не сработи");
            if (GoalChoices.FirstOrDefault() is { } extra)
            {
                int nuts = _save.Hazelnuts;
                Buy(extra);
                if (_save.Hazelnuts != nuts || _save.Ordered.Contains(extra.Id)) throw new Exception("купи над дневния лимит");
            }
            TodayRec.UpgradesBought = 0;
            _menu!.Hide();
            foreach (var id in removed) if (!_save.Owned.Contains(id)) _save.Owned.Add(id);
            _save.GoalId = null;
            _save.GoalChoices.Clear();
            ClearDeliveries();
        }, 800);
        await step("предложение за работа", () => { Ask(Conversations.WorkOffer(this)); _chat?.UpdateLayout(); _chat?.Hide(); }, 500);
        await step("обяд", () => { UpdateMeals(); ThankForMeal(); }, 300);
        await step("сън в леглото", GoToSleep, 1500);
        await step("събуди", WakeUp, 1000);
        await step("сън: за определено време", () =>
        {
            _save.Energy = 50;
            Sleep(90);
            if (_save.NapUntil < DateTime.Now.AddMinutes(89)) throw new Exception("не легна за 90 мин");
        }, 3500);
        await step("сън: казва кога ще стане", () =>
        {
            if (!IsAsleep) throw new Exception("не заспа");
            if (!WakeText.StartsWith("след")) throw new Exception("не казва кога ще стане: " + WakeText);
            Ask(Conversations.Next(this));
            _chat?.UpdateLayout();
            _chat?.Hide();
            WakeUp();
        }, 1000);
        await step("сън: лягай за деня", () =>
        {
            if (IsAsleep || _save.NapUntil != DateTime.MinValue) throw new Exception("не стана");
            SleepForDay();
            var until = _save.NapUntil;
            if (!_save.SleepForDay || until.Hour < 8 || until.Hour > 10 || until <= DateTime.Now) throw new Exception("за деня: става в " + until);
            WakeUp();
            if (_save.SleepForDay || _save.SleepingByChoice) throw new Exception("не се събуди");
            SetIdle();
        }, 1500);
        await step("спри: спира каквото прави", () =>
        {
            Relax(Scenes.Reading);
            StopDoing();
            if (_inScene || _save.StayPut) throw new Exception("не спря");
        }, 300);
        await step("мечо-доро подред", () =>
        {
            SetPomodoroSeries(2);
            int done = 0, today = _save.PomodorosToday;
            var listener = new object();
            CoreEngine.Bus.Subscribe<Mecho.Core.PomodoroFocusDone>(listener, _ => done++);
            StartFocus();
            if (PomodoroNumber != 1) throw new Exception("не е първото");
            _save.PomodoroEndsAt = DateTime.Now;
            UpdatePomodoro();
            if (_save.PomodoroPhase != PomodoroPhase.Break) throw new Exception("няма почивка");
            UpdateTimerTag();
            _save.PomodoroEndsAt = DateTime.Now;
            UpdatePomodoro();
            if (_save.PomodoroPhase != PomodoroPhase.Focus || PomodoroNumber != 2) throw new Exception("второто не почна само");
            _save.PomodoroEndsAt = DateTime.Now;
            UpdatePomodoro();
            _save.PomodoroEndsAt = DateTime.Now;
            UpdatePomodoro();
            if (_save.PomodoroPhase != PomodoroPhase.Off) throw new Exception("поредицата не свърши");
            CoreEngine.Bus.Unsubscribe(listener);
            // Вълна 4: краят го засича ядрото (WorkModule) и брои там.
            if (done != 2) throw new Exception($"ядрото пусна PomodoroFocusDone {done} пъти, а не 2");
            if (_save.PomodorosToday != today + 2) throw new Exception("броячът за днес не е от ядрото");
            SetPomodoroSeries(1);
            GetUp();
            SetIdle();
        }, 500);
        await step("таймер: почивка", () =>
        {
            int nuts = _save.Hazelnuts;
            StartTimer(1, "", "rest");
            if (!RestTimer || !RelaxesRandomly) throw new Exception("не почива");
            UpdateTimerTag();
            _save.TimerEndsAt = DateTime.Now;
            UpdateTimer();
            if (TimerRunning || RelaxesRandomly) throw new Exception("не стана след почивката");
            if (_save.Hazelnuts != nuts) throw new Exception("почивката даде лешници");
            StartTimer(1, "", "work");
            if (!WorkTimer) throw new Exception("работният не работи");
            StopTimer();
            _save.TimerKind = "work";
            GetUp();
            SetIdle();
        }, 500);
        await step("не заспива сам", () =>
        {
            if (IsAsleep) throw new Exception("още спи");
            _save.Energy = 2;
            SetIdle();
        }, 2500);
        await step("уморен, но буден", () =>
        {
            if (IsAsleep) throw new Exception("заспа сам");
        }, 200);
        await step("дреме над книжката", () =>
        {
            Relax(Scenes.Reading);
            _save.Energy = 10;
        }, 1200);
        double dozeEnergy = 0;
        await step("дреме: енергията не се вдига", () =>
        {
            if (_anim != "read_sleep") throw new Exception("не дреме над книжката, а " + _anim);
            dozeEnergy = _save.Energy;
        }, 1500);
        await step("дреме: стряска се", () =>
        {
            if (_save.Energy > dozeEnergy + 0.001) throw new Exception("енергията се вдига от дрямката");
            if (!StartleFromDoze() || _anim != "read") throw new Exception("не се стресна");
        }, 500);
        await step("вдигнат продължава да чете", () =>
        {
            LiftUp();
            if (!_inScene) throw new Exception("спря да чете");
            _vy = 0;
            SetState(BearState.Falling, _anim);
        }, 1500);
        await step("пуснат: пак чете", () =>
        {
            if (!_inScene) throw new Exception("не се върна към книжката");
            GetUp();
        }, 500);
        await step("сутрешна енергия", () =>
        {
            _save.MorningRefill = "";
            _save.Energy = 10;
            MorningRefresh(fromStart: true);
            int hour = DateTime.Now.Hour;
            if (hour is >= 5 and < 12 ? _save.Energy != MorningEnergy() : _save.Energy != 10) throw new Exception("сутрешната енергия е " + _save.Energy);
            _save.WentToBed = DateTime.Today.AddHours(2);
            if (MorningEnergy() > 65) throw new Exception("легнал в 2 ч., а сутрин е бодър");
            _save.WentToBed = default;
            SetDayKind(DayKind.BadNight);
            if (MorningEnergy() > 70) throw new Exception("не е спал добре, а е бодър");
            SetDayKind(DayKind.Normal);
            _save.Energy = 80;
        }, 200);
        await step("умора: видът на деня", () =>
        {
            var seen = new HashSet<DayKind>();
            for (int i = 0; i < 400; i++) seen.Add(PickDayKind(DateTime.Today));
            if (seen.Count < 5) throw new Exception("малко видове дни: " + seen.Count);
            _save.LastLazy = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");
            for (int i = 0; i < 300; i++)
                if (PickDayKind(DateTime.Today) == DayKind.Lazy) throw new Exception("мързелив два дни подред");
            _save.LastLazy = "";
            _save.DayKindDate = "";
            EnsureDayKind();
            if (_save.DayKindDate != DateTime.Today.ToString("yyyy-MM-dd")) throw new Exception("денят не се избра");
            SetDayKind(DayKind.Normal);
        }, 200);
        await step("умора: часът", () =>
        {
            var d = new DateTime(2026, 10, 14);   // сряда
            if (TimeFactor(d.AddHours(10), DayKind.Normal) >= 1) throw new Exception("сутрин не е свеж");
            if (TimeFactor(d.AddHours(14), DayKind.Normal) <= 1) throw new Exception("следобед не отпада");
            if (TimeFactor(d.AddHours(20), DayKind.Normal) <= 1) throw new Exception("вечер не му се доспива");
            if (TimeFactor(d.AddHours(23), DayKind.Normal) < 4) throw new Exception("късно не е изморен");
            if (TimeFactor(d.AddHours(22.5), DayKind.NightOwl) >= 1) throw new Exception("нощната птица е уморена в 22:30");
        }, 100);
        await step("умора: работата уморява, почивката помага", () =>
        {
            _save.Energy = 60;
            StartFocus();
            if (EnergyRate() >= 0) throw new Exception("работата не уморява");
            double normal = EnergyRate();
            SetDayKind(DayKind.Energetic);
            if (EnergyRate() <= normal) throw new Exception("енергичният се уморява колкото обикновения");
            SetDayKind(DayKind.Lazy);
            if (EnergyRate() >= normal) throw new Exception("мързеливият се уморява по-малко");
            if (!InFocus || _scene != Scenes.Focus) throw new Exception("мързеливият отказа работа");
            SetDayKind(DayKind.Normal);
            StopPomodoro();
            GetUp();
            StartScene(Scenes.Reading, quiet: true);
            _save.Energy = 40;
            double tired = EnergyRate();
            _save.Energy = 70;
            double ok = EnergyRate();
            _save.Energy = 85;
            double fresh = EnergyRate();
            if (!(tired > ok && ok > 0 && fresh == 0)) throw new Exception($"почивката: {tired:0.0} / {ok:0.0} / {fresh:0.0}");
            _save.Energy = 40;
            DevOverload();
            GetUp();
            StartFocus();
            double over = EnergyRate();
            _workStreak = 0;
            if (over >= EnergyRate()) throw new Exception("претовареният не се уморява повече");
            StopPomodoro();
            GetUp();
            _save.Energy = 80;
        }, 300);
        await step("умора: почивка при мечо-доро", () =>
        {
            StartFocus();
            _save.PomodoroEndsAt = DateTime.Now;
            UpdatePomodoro();
            if (_save.PomodoroPhase != PomodoroPhase.Break) throw new Exception("няма почивка");
        }, 4000);
        await step("умора: почива си в почивката", () =>
        {
            if (!(_onTrampoline || (_inScene && _scene != null && Scenes.Fun.Contains(_scene))))
                throw new Exception("не седна да почива");
            _save.PomodoroEndsAt = DateTime.Now;
            UpdatePomodoro();
            if (_inScene || _onTrampoline) throw new Exception("не стана след почивката");
            SetIdle();
        }, 300);
        await step("умора: пита за дрямка", () =>
        {
            AskNap(20);
            if (!TakeNapQuestion()) throw new Exception("няма въпрос");
            _chat?.UpdateLayout();
            _chat?.Hide();
            _nextNapAsk = double.MaxValue;
            _save.Energy = 50;   // не „уморен“: иначе прозявката е по-бавна
            TakeNap(1);
            if (_save.NapUntil == DateTime.MinValue) throw new Exception("не легна да дремне");
        }, 4000);
        await step("умора: дреме", () =>
        {
            bool asleep = IsAsleep;
            _save.NapUntil = DateTime.Now;
            if (!asleep) throw new Exception("не заспа");
        }, 1000);
        await step("умора: събуди се от дрямката", () =>
        {
            if (IsAsleep || _save.NapUntil != DateTime.MinValue) throw new Exception("не стана от дрямката");
            _save.Energy = 80;
            SetIdle();
        }, 200);
        await step("вдигнат по време на работа", () =>
        {
            StartFocus();
        }, 2500);
        await step("вдигнат: работата тече", () =>
        {
            if (_scene != Scenes.Focus) throw new Exception("не работи");
            LiftUp();
            if (!InFocus) throw new Exception("вдигането спря работата");
            _vy = 0;
            SetState(BearState.Falling, _anim);
        }, 8000);
        await step("пуснат: пак работи", () =>
        {
            if (_scene != Scenes.Focus) throw new Exception("не се върна на бюрото");
            StopPomodoro();
        }, 1000);
        await step("събития: болен ден – лекарството е само днес", () =>
        {
            var med = Kitchen.Foods.First(f => f.Id == Kitchen.Medicine);
            CoreEngine.Bus.Send(new Mecho.Core.EndGameEvent(Mecho.Core.GameEvents.SickDay, "тест"));
            if (Kitchen.CanCook(med, _save)) throw new Exception("лекарството се продава и без да е болен");
            CoreEngine.Bus.Send(new Mecho.Core.StartGameEvent(Mecho.Core.GameEvents.SickDay, Force: true));
            if (!IsSick || !Kitchen.CanCook(med, _save)) throw new Exception("болен е, а лекарството го няма");
            if (CoreEngine.Modifiers.Get(Mecho.Core.Mods.EnergyDrain) <= 1) throw new Exception("болен, а не се уморява повече");
            if (Wishes().Contains(med) || OddCravingNow == med) throw new Exception("лекарството е желание");
            TookMedicine(med);
            if (IsSick || Kitchen.CanCook(med, _save)) throw new Exception("лекарството не го излекува");
            HideBubble();
        }, 300);
        await step("тайни съобщения: криптиране, въпрос с поле, отговорът стига до страницата", () =>
        {
            string key = RemoteChat.NewKey(), topic = RemoteChat.NewTopic();
            string enc = RemoteChat.Encrypt(key, "{\"text\":\"Здрасти, Тут! 🐻\"}");
            if (RemoteChat.Decrypt(key, enc) != "{\"text\":\"Здрасти, Тут! 🐻\"}") throw new Exception("криптирането не се връща същото");
            if (RemoteChat.Decrypt(RemoteChat.NewKey(), enc) != null) throw new Exception("чужд ключ разкрива съобщението");
            if (enc.Contains("Тут")) throw new Exception("текстът се вижда в криптираното");
            var sent = new List<(string Topic, string Json)>();
            RemoteChat.SendHook = (t, j) => sent.Add((t, j));
            var (oldT, oldK, oldS) = (_save.RemoteTopic, _save.RemoteKey, _save.RemoteSince);
            try
            {
                (_save.RemoteTopic, _save.RemoteKey) = (topic, key);
                _chat?.Hide();
                SayRemote(("msg1", "Какво правиш днес?"));
                if (!ChatIsOpen) throw new Exception("съобщението не е казано");
                if (_save.RemoteSince != "msg1") throw new Exception("казаното не е запомнено");
                if (!sent.Any(x => x.Json.Contains("\"seen\"") && x.Topic == topic + "b")) throw new Exception("страницата не разбира, че е казано");
                var box = FindAll<System.Windows.Controls.TextBox>(_chat!).FirstOrDefault(b => b.IsVisible) ?? throw new Exception("няма поле за отговор");
                box.Text = "Рисувам!";
                box.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, System.Windows.Input.Key.Enter)
                    { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent });
                if (!sent.Any(x => x.Json.Contains("Рисувам!") && x.Json.Contains("reply") && x.Json.Contains("Какво правиш днес?"))) throw new Exception("отговорът не стигна до страницата");
                if (ChatIsOpen) throw new Exception("след отговора въпросът остана отворен");
            }
            finally
            {
                RemoteChat.SendHook = null;
                (_save.RemoteTopic, _save.RemoteKey, _save.RemoteSince) = (oldT, oldK, oldS);
                _chat?.Hide();
            }
        }, 300);
        await step("тайни съобщения: истински път през ntfy.sh (само предупреждение)", () =>
        {
            string key = RemoteChat.NewKey(), topic = RemoteChat.NewTopic();
            try
            {
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                var body = new System.Net.Http.StringContent(RemoteChat.Encrypt(key, "{\"text\":\"проба\"}"));
                http.PostAsync(RemoteChat.Server + topic + "a", body).GetAwaiter().GetResult().EnsureSuccessStatusCode();
                var got = RemoteChat.Poll(topic, key, "all").GetAwaiter().GetResult();
                SelfTest.Log(got.Any(m => m.Text == "проба") ? "  ntfy.sh: съобщението мина и се разкри" : "  ПРЕДУПРЕЖДЕНИЕ: ntfy.sh не върна съобщението");
            }
            catch (Exception ex) { SelfTest.Log("  ПРЕДУПРЕЖДЕНИЕ: ntfy.sh не се стигна: " + ex.Message); }
        }, 100);
        await step("събития: пижамен ден – по пижама и денем", () =>
        {
            CoreEngine.Bus.Send(new Mecho.Core.StartGameEvent(Mecho.Core.GameEvents.PajamaDay, Force: true));
            var outfit = EffectiveOutfit;
            foreach (var (slot, id) in Clothes.PajamaOutfit(Clothes.CurrentPajama(_save)!, _save.Nightcap))
                if (!outfit.TryGetValue(slot, out var worn) || worn != id) throw new Exception("в пижамен ден не е по пижама");
            bool cap = _save.Nightcap;
            SetNightcap(false);
            if (EffectiveOutfit.ContainsKey(Clothes.Hat.Id)) throw new Exception("без сънчо шапчицата пак е с шапка");
            SetNightcap(true);
            if (!EffectiveOutfit.TryGetValue(Clothes.Hat.Id, out var nc) || nc != Clothes.Nightcap) throw new Exception("сънчо шапчицата не се слага");
            SetNightcap(cap);
            if (!ActiveEventNames().Contains("Пижамен ден")) throw new Exception("менюто не казва, че е пижамен ден");
            CoreEngine.Bus.Send(new Mecho.Core.EndGameEvent(Mecho.Core.GameEvents.PajamaDay, "тест"));
            if (PajamaDay) throw new Exception("пижамният ден не свърши");
            HideBubble();
        }, 300);
        await step("събития: Коледа вдига шанса за подарък; пеперуда", () =>
        {
            CoreEngine.Bus.Send(new Mecho.Core.StartGameEvent(Mecho.Core.GameEvents.Christmas, Force: true));
            if (CoreEngine.Modifiers.Get(Mecho.Core.Mods.GiftChance) <= 1) throw new Exception("по Коледа подаръците не са по-чести");
            CoreEngine.Bus.Send(new Mecho.Core.EndGameEvent(Mecho.Core.GameEvents.Christmas, "тест"));
            CoreEngine.Bus.Send(new Mecho.Core.StartGameEvent(Mecho.Core.GameEvents.Butterfly, Force: true));
            CoreEngine.Bus.Send(new Mecho.Core.EndGameEvent(Mecho.Core.GameEvents.Butterfly, "тест"));
            if (CoreEngine.Store.Get<Mecho.Core.EventsState>().Active.Count != 0) throw new Exception("останаха активни събития");
            if (CoreEngine.Modules.Modules.Any(m => m.Status == Mecho.Core.ModuleStatus.Faulted)) throw new Exception("има спрян модул");
            _bfActive = false;
            SetIdle();
            HideBubble();
        }, 300);
        await step("ядро: растение и вид през ядрото", () =>
        {
            int stage = _save.PlantStage;
            _save.PlantStage = 3;
            if (CoreEngine.Store.Get<Mecho.Core.PlantState>().Stage != 3) throw new Exception("растението не е в ядрото");
            _save.PlantStage = stage;
            string? hat = _save.Outfit.TryGetValue("hat", out var h) ? h : null;
            _save.Outfit["hat"] = "selftest_hat";
            if (CoreEngine.Store.Get<Mecho.Core.LooksState>().Worn("hat") != "selftest_hat") throw new Exception("облеклото не е в ядрото");
            if (hat == null) _save.Outfit.Remove("hat"); else _save.Outfit["hat"] = hat;
        }, 200);
        await step("каталог: всяко кътче – с нужните предмети и правилната седалка", () =>
        {
            DevUnlockAll();
            bool instant = InstantModes;
            InstantModes = true;
            if (_inScene) LeaveScene();
            // Мечокът трябва да се вижда: скрит ли е, сложените от него мебели (постелката) се прибират веднага.
            if (!IsVisible) Show();
            SetIdle();
            // Музиката и растението първо отиват до предмета (котва) – те имат свои стъпки.
            foreach (var sc in Scenes.All.Where(x => x != Scenes.Trampoline && x != Scenes.Music && x != Scenes.Plant && (x.Unlock == null || !Kitchen.IsOff(x.Unlock))))
            {
                if (!CanDo(sc)) throw new Exception($"всичко е купено, а „{sc.Name}“ не може");
                StartScene(sc, quiet: true);
                // Една стъпка: ако мебелта вече е сложена, мечокът застава на нея (бързият режим не ходи).
                if (_inScene && _scene == sc) FollowSceneAnchor(sc, 0);
                if (!_inScene || _scene != sc) throw new Exception($"не седна: {sc.Name}");
                var pose = Behaviour.PostureOf(_anim);
                if (_seatProp != null && pose != Behaviour.Posture.Sit && !Behaviour.IsFloorSeat(sc.Seat))
                    throw new Exception($"„{sc.Name}“: стои прав ({_anim}) върху седалка");
                if (sc.Seat != null && pose == Behaviour.Posture.Sit && _seatProp == null && sc.Seat != "couch")
                    throw new Exception($"„{sc.Name}“: седи, а седалката я няма");
                if (sc == Scenes.Yoga && _seatProp == null)
                    throw new Exception($"йога без постелка (вижда се: {IsVisible}, постелката е сложена: {FurniturePlaced(Kitchen.YogaMat)}, поза: {_anim})");
                LeaveScene();
            }
            // Без бюро „Работи на бюрото“ не става (и не казва „сядам на бюрото“).
            _save.Owned.Remove(Kitchen.Desk);
            if (CanDo(Scenes.Desk)) throw new Exception("работи на бюро, което го няма");
            _save.Owned.Add(Kitchen.Desk);
            // На бюрото: „пише прав“ е права поза – столчето изчезва, после се връща; „мисли“ е седнал (на столчето).
            StartScene(Scenes.Desk, quiet: true);
            _anim = "write";
            UpdateScene(Now);
            if (_seatProp != null) throw new Exception("пише прав върху столчето");
            _anim = "think";
            UpdateScene(Now);
            if (_seatProp == null) throw new Exception("мисли на земята, а седи на бюрото");
            _anim = "focus";
            UpdateScene(Now);
            if (_seatProp == null) throw new Exception("седна, а столчето не се върна");
            // focus – лаптопът е на бюрото; draw – рисува върху бюрото (без лаптоп). Седи зад бюрото, отляво.
            UpdateFurnishings();
            var deskF = FurnishingOf(Kitchen.Desk)!;
            if (!deskF.Shown.EndsWith("_laptop")) throw new Exception("работи на лаптопа, а на бюрото го няма (" + deskF.Shown + ")");
            if (deskF.Window is { } dw && Math.Abs(_x - (dw.Bounds.Left + dw.Bounds.Width / 2 - 10 * PixelSize)) > 1 && _x > Area.Left + HalfWidth + 1)
                throw new Exception("на лаптопа не седи точно зад бюрото");
            _anim = "draw";
            UpdateScene(Now);
            UpdateFurnishings();
            if (deskF.Shown.EndsWith("_laptop")) throw new Exception("рисува, а лаптопът още е на бюрото");
            if (!deskF.Shown.EndsWith("_book")) throw new Exception("рисува, а на бюрото няма книга (" + deskF.Shown + ")");
            if (deskF.Window is { } dw2 && Math.Abs(_x - (dw2.Bounds.Left + dw2.Bounds.Width / 2 - 8 * PixelSize)) > 1 && _x > Area.Left + HalfWidth + 1)
                throw new Exception("рисува, а не седи точно зад бюрото");
            // Без самопроверъчния пряк път: смяната лаптоп ↔ книга не го вдига да върви (иначе
            // върви–сяда–върви всеки кадър и анимациите трепкат).
            InstantModes = false;
            try
            {
                foreach (var an in new[] { "focus", "draw", "read", "focus", "think", "draw", "focus" })
                {
                    _anim = an;
                    for (int i = 0; i < 3; i++) FollowSceneAnchor(Scenes.Desk, 1 / 30.0);
                    if (_anchorWalk || _anim.StartsWith("walk")) throw new Exception("на бюрото: смяна към " + an + " го вдигна да върви (трепкане)");
                    if (deskF.Window is { } dw4 && Math.Abs(_x - (dw4.Bounds.Left + dw4.Bounds.Width / 2 - DeskSeatOffset)) > 0.5 && _x > Area.Left + HalfWidth + 1)
                        throw new Exception("на бюрото: при " + an + " не е на мястото си");
                }
            }
            finally { InstantModes = true; }
            // Мисли (не пише/рисува/работи) – празното бюро.
            _anim = "think";
            UpdateFurnishings();
            if (deskF.Shown.EndsWith("_book") || deskF.Shown.EndsWith("_laptop")) throw new Exception("мисли, а бюрото не е празно (" + deskF.Shown + ")");
            // На бюрото пише/рисува с draw, не с write; дрямката се иска само ако наистина е уморен.
            if (Scenes.Desk.Cycle.Concat(Scenes.Board.Cycle).Concat(FocusAnims).Any(x => x.StartsWith("write") || x == "focus_write"))
                throw new Exception("на бюрото ползва write вместо draw");
            double en = _save.Energy;
            _save.Energy = 70;
            if (Desires.First(d => d.Kind == "nap").Possible!(this)) throw new Exception("при 70 % енергия иска да дремне");
            _save.Energy = en;
            // Компютърът и настолната игра – видове на същото бюро; столчето е по маркера (на левия край на плота).
            foreach (var (sc, look) in new[] { (Scenes.Gaming, "_computer"), (Scenes.Board, "_boardgame"), (Scenes.BoardPlay, "_boardgame") })
            {
                if (!_save.Owned.Contains(sc.Unlock!)) _save.Owned.Add(sc.Unlock!);
                LeaveScene();
                StartScene(sc, quiet: true);
                if (FurnishingFor(sc)?.Kind != Kitchen.Desk) throw new Exception(sc.Id + ": не е на бюрото");
                if (_inScene && _scene == sc) FollowSceneAnchor(sc, 0);
                _anim = sc.Anim;
                UpdateScene(Now);
                UpdateFurnishings();
                if (!deskF.Shown.EndsWith(look)) throw new Exception(sc.Id + ": на бюрото не е " + look + " (" + deskF.Shown + ")");
                if (Math.Abs(DeskSeatOffset - (12 - DeskSeatMarker[look]) * PixelSize) > 0.01) throw new Exception(sc.Id + ": столчето не е по маркера");
                if (SpriteLibrary.PropFile("desk" + look) == null) throw new Exception("няма рисунка desk" + look);
                if (deskF.Window is { } dw3 && Math.Abs(_x - (dw3.Bounds.Left + dw3.Bounds.Width / 2 - (12 - DeskSeatMarker[look]) * PixelSize)) > 1 && _x > Area.Left + HalfWidth + 1)
                    throw new Exception(sc.Id + ": мечокът не седи на маркера на бюрото");
            }
            // Без бюро мечо-дорото не пуска focus/draw (няма на какво).
            _save.Owned.Remove(Kitchen.Desk);
            if (FocusAnims.Any(a => a is "focus" or "draw")) throw new Exception("без бюро работи на лаптоп/рисува във въздуха");
            _save.Owned.Add(Kitchen.Desk);
            // Продаден компютър насред играта: става (проверява се в следващата стъпка).
            LeaveScene();
            StartScene(Scenes.Gaming, quiet: true);
            _save.Owned.Remove(Kitchen.Computer);
            InstantModes = instant;
        }, 400);
        await step("каталог: махнат предмет спира заниманието", () =>
        {
            bool stillGaming = _inScene && _scene == Scenes.Gaming;
            _save.Owned.Add(Kitchen.Computer);
            if (_inScene) LeaveScene();
            SetIdle();
            HideBubble();
            if (stillGaming) throw new Exception("играе на компютър, който го няма");
        }, 300);
        await step("мебели: няма я – слага я сам", () =>
        {
            foreach (var kind in FurnitureKinds) SetFurniture(kind, false);
            StartScene(Scenes.Gaming, quiet: true);
            var p = CoreEngine.Store.Get<Mecho.Core.PlacementState>().Get(Kitchen.Desk);
            if (!p.Placed || p.Owner != Mecho.Core.PlacedBy.Bear) throw new Exception("не сложи бюрото сам (за компютъра)");
            if (_sideProp != null) throw new Exception("компютърът е нарисуван и до мечока");
            if (FurnishingOf(Kitchen.Computer) != null || FurnishingOf(Kitchen.BoardGame) != null) throw new Exception("компютърът/настолната игра са отделни мебели, а са част от бюрото");
        }, 600);
        await step("мебели: в свой прозорец, свърши ли – изчезва", () =>
        {
            if (FurnishingOf(Kitchen.Desk)?.Window == null) throw new Exception("бюрото (с компютъра) не е на земята");
            LeaveScene();
            SetIdle();
        }, 600);
        await step("мебели: сложеното от Тут остава", () =>
        {
            // Кратко прекъсване не прибира мебелта (да не мига); след FurnitureGrace секунди – да.
            if (!FurniturePlaced(Kitchen.Desk)) throw new Exception("бюрото изчезна веднага щом стана");
            if (FurnishingOf(Kitchen.Desk) is { } pc) pc.UnneededSince = Now - FurnitureGrace - 1;
            UpdateFurnishings();
            if (FurniturePlaced(Kitchen.Desk)) throw new Exception("сам сложеното бюро не се прибра");
            ToggleFromMenu(Kitchen.Couch);
            if (!FurniturePlaced(Kitchen.Couch)) throw new Exception("Тут сложи дивана, а го няма");
            StartScene(Scenes.Reading, quiet: true);
            if (_sceneNear?.Kind != Kitchen.Couch) throw new Exception("не отива на дивана");
            UpdateScene(Now);
            if (_seatProp == null || _seatKind != Kitchen.Couch) throw new Exception("седна, а диванът не е под него");
        }, 600);
        await step("мебели: диванът е под него, после пак в прозореца си", () =>
        {
            if (FurnishingOf(Kitchen.Couch)?.Window is { IsVisible: true }) throw new Exception("диванът е два пъти (и под мечока, и в прозореца)");
            LeaveScene();
            SetIdle();
        }, 600);
        await step("мебели: прозорецът се пази (скрит), не се затваря", () =>
        {
            // A warmed spare window is handed out again, and parking keeps it instead of closing.
            var w = NewRadioWindow();
            w.Warm();
            if (w.IsVisible) throw new Exception("затопленият прозорец се вижда");
            _spareWindows[w.Title] = w;
            var again = Unpark("Радио");
            if (!ReferenceEquals(again, w)) throw new Exception("не взе пазения прозорец");
            CookerWindow? held = again;
            Park(ref held);
            if (held != null || !_spareWindows.ContainsKey("Радио")) throw new Exception("не го запази при прибиране");
            Unpark("Радио")?.Close();
        }, 300);
        await step("мебели: прибиране – веднага", () =>
        {
            if (!FurniturePlaced(Kitchen.Couch)) throw new Exception("диванът на Тут изчезна след четенето");
            ToggleFromMenu(Kitchen.Couch);
            if (FurniturePlaced(Kitchen.Couch)) throw new Exception("не се прибра веднага");
            ToggleFromMenu(Kitchen.Couch);
            ToggleFromMenu(Kitchen.Desk);
        }, 400);
        await step("изключения: диванът е зад мечока, бюрото – пред него", () =>
        {
            var couch = FurnishingOf(Kitchen.Couch)?.Window;
            var desk = FurnishingOf(Kitchen.Desk)?.Window;
            if (couch == null || desk == null) throw new Exception("диванът/бюрото не са на земята");
            if (couch.Owner != null || !IsBehind(couch)) throw new Exception("диванът не е зад мечока");
            if (!ReferenceEquals(desk.Owner, this) || IsBehind(desk)) throw new Exception("бюрото не е пред мечока");
            ToggleFromMenu(Kitchen.Couch);
            ToggleFromMenu(Kitchen.Desk);
        }, 400);
        await step("настолна игра: седи на столчето и сменя заниманията", () =>
        {
            StartScene(Scenes.Board, quiet: true);
            UpdateScene(Now);
            if (_seatProp == null) throw new Exception("работи върху играта прав");
            _nextCycle = 0;
            string before = _anim;
            UpdateScene(Now);
            if (Scenes.Board.Cycle.Count(_lib.Has) > 1 && _anim == before) throw new Exception("не смени анимацията");
            LeaveScene();
            SetIdle();
        }, 400);
        await step("кътче до далечна мебел: тръгва с ходене (не „чете“ насред пода)", () =>
        {
            bool instant = InstantModes;
            InstantModes = false;
            try
            {
                var area = Area;
                double far = _x > area.Left + area.Width / 2 ? area.Left + area.Width * 0.15 : area.Right - area.Width * 0.15;
                SetFurniture(Kitchen.Couch, true, far);
                StartScene(Scenes.Reading, quiet: true);
                if (!_anim.StartsWith("walk")) throw new Exception("първо „" + _anim + "“, а диванът е далече");
                if (_seatProp != null) throw new Exception("диванът е под него, а още върви");
            }
            finally
            {
                InstantModes = instant;
                LeaveScene();
                SetIdle();
                SetFurniture(Kitchen.Couch, false);
            }
        }, 400);
        await step("заседне ли по пътя към мебелта – тя идва при него", () =>
        {
            bool instant = InstantModes;
            InstantModes = false;
            try
            {
                var area = Area;
                double far = _x > area.Left + area.Width / 2 ? area.Left + area.Width * 0.15 : area.Right - area.Width * 0.15;
                SetFurniture(Kitchen.Couch, true, far);
                StartScene(Scenes.Reading, quiet: true);
                UpdateScene(Now);
                if (!_anchorWalk) throw new Exception("не тръгна към дивана");
                // Като че ли 7 секунди не мърда (ръбът го спира).
                _anchorBest = 0;
                _anchorBestAt = Now - 7;
                _anchorSeen = Now;
                UpdateScene(Now);
                if (Math.Abs(PlacementOf(Kitchen.Couch).X - _x) > SpriteWidth) throw new Exception("заседна, а диванът не дойде при него");
            }
            finally
            {
                InstantModes = instant;
                LeaveScene();
                SetIdle();
                SetFurniture(Kitchen.Couch, false);
            }
        }, 400);
        await step("лапите: четка само на статива (не докато слага бюрото)", () =>
        {
            var empty = new Dictionary<string, string>();
            StartScene(Scenes.Desk, quiet: true);
            _anim = "doing";
            if (WithCup(empty).ContainsKey(Clothes.Tool.Id)) throw new Exception("на бюрото с предмет в лапите (" + WithCup(empty)[Clothes.Tool.Id] + ")");
            LeaveScene();
            StartScene(Scenes.PaintFun, quiet: true);
            _anim = "doing_sit";
            if (!WithCup(empty).TryGetValue(Clothes.Tool.Id, out var brush) || !brush.StartsWith("paintbrush")) throw new Exception("на статива без четка");
            LeaveScene();
            SetIdle();
        }, 300);
        await step("няколко екрана: на един екран не излиза; прекъснат – пак влиза от ъгъла", () =>
        {
            SetIdle();
            var a = Area;
            if (OnOtherScreen(a.Left + a.Width / 2)) throw new Exception("целта на същия екран се води „друг екран“");
            if (OnOtherScreen(a.Left + a.Width / 2, a.Bottom - 1)) throw new Exception("целта на същия екран (с височина) се води „друг екран“");
            if (System.Windows.Forms.Screen.AllScreens.Length == 1 && OnOtherScreen(a.Right + 500))
                throw new Exception("с един екран тръгва да излиза");
            // Излязъл е през ъгъла (скрит), а нещо го прекъсва: влиза от ъгъла с ходене.
            _hopTarget = a.Left + a.Width * 0.3;
            _hopTargetY = double.NaN;
            _hop = Hop.Away;
            _hopAt = Now + 100;
            _hopTouched = Now - 1;   // никое ходене (обикновено или до кътчето) вече не го води
            Hide();
            SetIdle();
            if (!CrossingAbandoned) throw new Exception("не усети, че минаването е прекъснато");
            CancelCrossing();
            if (!IsVisible) throw new Exception("остана скрит след прекъснато минаване");
            if (_state != BearState.Walk || _hop != Hop.Entering) throw new Exception("прекъснат, не влиза с ходене");
            if (_x > a.Left) throw new Exception("не влиза от ъгъла до нещото (левия)");
        }, 300);
        await step("няколко екрана: влиза от ъгъла и после е на земята", () =>
        {
            if (Hopping && _state != BearState.Walk) throw new Exception("влизането спря насред ръба");
            _hop = Hop.None;
            SetIdle();
            // Скрит – не пита нищо (въпросите не излизат до празното място).
            _menu?.Hide();
            _chat?.Hide();
            Hide();
            Ask(new ChatQuestion("Тест: скрит?", new ChatOption("Да", _ => { })));
            if (ChatIsOpen) throw new Exception("скрит мечок пита");
            ShowBear();
        }, 2500);
        await step("лапите: картите на настолната игра наистина се рисуват", () =>
        {
            var empty = new Dictionary<string, string>();
            // Рисува мечока с предмета и без него: картинките трябва да се различават.
            bool Drawn(string anim, string tool)
            {
                var bare = new Dresser().Frame(_lib, anim, 0, empty);
                var with = new Dresser().Frame(_lib, anim, 0, new Dictionary<string, string> { [Clothes.Tool.Id] = tool });
                int stride = bare.PixelWidth * 4;
                var a = new byte[stride * bare.PixelHeight];
                var b = new byte[stride * with.PixelHeight];
                bare.CopyPixels(a, stride, 0);
                with.CopyPixels(b, stride, 0);
                return !a.AsSpan().SequenceEqual(b);
            }
            foreach (var scene in new[] { Scenes.Board, Scenes.BoardPlay })
            {
                StartScene(scene, quiet: true);
                _anim = "doing_sit";
                if (!WithCup(empty).TryGetValue(Clothes.Tool.Id, out var cards) || !cards.StartsWith("cards_")) throw new Exception(scene.Id + ": без карти в лапите");
                if (_lib.Clothes("tool_" + cards) == null) throw new Exception("няма рисунка tool_" + cards);
                if (!Drawn("doing_sit", cards)) throw new Exception(scene.Id + ": картите не се рисуват");
                LeaveScene();
            }
            SetIdle();
        }, 400);
        await step("програмите на Тут: познава ги и има реплики за всеки вид", () =>
        {
            var kinds = LoadAppKinds();
            if (AppKind("Photoshop", "") != "adobe.photoshop") throw new Exception("не познава Photoshop");
            if (AppKind("chrome", "Котки – YouTube") != "browser.youtube") throw new Exception("не познава YouTube в браузъра");
            if (AppKind("nqkakva_programa", "") != null) throw new Exception("познава непозната програма");
            if (!AppsOn) return;   // реакциите на програми са изключени, репликите им са закоментирани
            foreach (var kind in kinds.Values.Distinct())
                if (AppLinesKey(kind) == null) throw new Exception("няма реплики за програми от вида " + kind);
            foreach (var kind in new[] { "browser.youtube", "browser.pinterest", "browser.art", "browser.mail", "browser.video", "browser.social" })
                if (AppLinesKey(kind) != "app." + kind) throw new Exception("няма свои реплики: " + kind);
            foreach (var key in new[] { "app.ask.working", "app.ask.working.no", "app.ask.working.yes", "app.rest.over",
                         "app.ask.longdraw", "app.ask.longdraw.yes", "app.ask.longdraw.no", "app.ask.drawrest", "app.ask.drawrest.no",
                         "app.ask.pomodoro", "app.ask.pomodoro.no", "app.ask.gamefocus", "app.ask.gamefocus.stop", "app.ask.gamefocus.short", "app.ask.lategame", "app.ask.lategame.yes", "app.ask.lategame.no",
                         "app.ask.movie", "app.ask.movie.yes", "app.ask.movie.no", "app.ask.render", "app.ask.render.no", "app.ask.mail", "app.ask.mail.no",
                         "app.ask.dance", "app.ask.dance.no", "app.call.after", "app.call.good", "app.call.tired",
                         "reminder.added", "reminder.now", "reminder.missed", "reminder.done" })
                if (!R.Has(key)) throw new Exception("няма реплики: " + key);
            bool lateNow = DateTime.Now.Hour >= 23 || DateTime.Now.Hour < 4;   // късно – нарочно пита „Последна игра ли е?“
            if (!lateNow && AppQuestion("game") != null && !WorksRandomly) throw new Exception("пита „Ти работиш ли?“, а не работи");
        }, 200);
        await step("напомняния: повторения, готово, отлагане", () =>
        {
            var fri = new DateTime(2026, 10, 23, 9, 0, 0);   // петък
            if (NextDue(fri, "weekdays", fri) != fri.AddDays(3)) throw new Exception("делничното след петък не е в понеделник");
            if (NextDue(fri, "daily", fri.AddDays(2.5)) != fri.AddDays(3)) throw new Exception("всекидневното не прескача пропуснатите дни");
            if (NextDue(new DateTime(2026, 1, 31, 8, 0, 0), "monthly", new DateTime(2026, 1, 31, 9, 0, 0)).Month != 2) throw new Exception("месечното");
            int before = _save.Reminders.Count;
            var due = DateTime.Now.AddHours(2);
            AddReminder("Тест: полей цветята", due, "daily");
            var r = _save.Reminders.Last();
            if (_save.Reminders.Count != before + 1 || r.Due != due) throw new Exception("не се добави");
            CompleteReminder(r);
            if (!_save.Reminders.Contains(r) || r.Due != due.AddDays(1) && r.Due != due) throw new Exception("повтарящото се изчезна след „Готово“");
            SnoozeReminder(r, TimeSpan.FromMinutes(10));
            if (r.Due > DateTime.Now.AddMinutes(11)) throw new Exception("не се отложи");
            DeleteReminder(r);
            AddReminder("Тест: веднъж", DateTime.Now.AddMinutes(5), "none");
            var once = _save.Reminders.Last();
            CompleteReminder(once);
            if (_save.Reminders.Contains(once)) throw new Exception("еднократното остана след „Готово“");
            if (WhenText(DateTime.Today.AddHours(14.5)) != "днес в 14:30") throw new Exception("„днес в 14:30“: " + WhenText(DateTime.Today.AddHours(14.5)));
            OpenMenu(MenuWindow.NotesTab);
            HideBubble();
        }, 400);
        await step("бележка: име, съдържание, табло", () =>
        {
            var n = AddNote("Пазар", "мляко и мед", pinned: false, quiet: true) ?? throw new Exception("бележката не се записа");
            if (n.Title != "Пазар" || n.Text != "мляко и мед" || n.Pinned) throw new Exception("името/съдържанието/таблото не се записаха");
            if (n.Label != "Пазар") throw new Exception("напомнянето трябва да е с името");
            SetNotePinned(n, true);
            if (!n.Pinned) throw new Exception("не се закачи в таблото");
            SetPinned(PinWindow.Notes, true);
            SetPinned(PinWindow.Notes, false);
            DeleteNote(n);
            if (Ui.Shorten("абвгдежзий", 5) != "абвгд…") throw new Exception("Shorten");
        }, 300);
        await step("бележки: история – изтритата се връща", () =>
        {
            var n = AddNote("Тест: история", "", pinned: true, quiet: true)!;
            DeleteNote(n);
            if (_save.Notes.Contains(n) || !_save.NoteHistory.Contains(n) || n.Deleted == null) throw new Exception("изтритата не е в историята");
            RestoreNote(n);
            if (!_save.Notes.Contains(n) || _save.NoteHistory.Contains(n) || n.Deleted != null) throw new Exception("не се върна");
            DeleteNote(n);
            PurgeNote(n);
            if (_save.NoteHistory.Contains(n)) throw new Exception("не се изтри завинаги");
            OpenNew(PinWindow.Notes);
            OpenNew(PinWindow.Tasks);
            _menu?.Hide();
        }, 400);
        await step("редактиране и подредба (задачи и бележки)", () =>
        {
            AddTask("Тест: стара", 1);
            AddTask("Тест: нова", 1);
            var task = _save.Tasks.First(x => x.Title == "Тест: стара");
            EditTask(task, "Тест: поправена", 3, "описание");
            var edited = _save.Tasks.First(x => x.Id == task.Id);
            if (edited.Title != "Тест: поправена" || edited.Size != 3 || edited.Description != "описание") throw new Exception("задачата не се поправи");
            // Редът е този, в който са наредени (влаченето = MoveTask преди друга).
            var nova = _save.Tasks.First(x => x.Title == "Тест: нова");
            MoveTask(nova, TaskToday, before: task.Id);
            if (OrderedTasks().Where(x => x.Title.StartsWith("Тест:")).First().Id != nova.Id) throw new Exception("редът не следва влаченето");
            foreach (var x in _save.Tasks.Where(x => x.Title.StartsWith("Тест:")).ToList()) DeleteTask(x);
            var n = AddNote("Тест", "текст", pinned: false, quiet: true)!;
            EditNote(n, "Тест: поправена", "нов текст", pinned: true);
            if (n.Title != "Тест: поправена" || n.Text != "нов текст" || !n.Pinned) throw new Exception("бележката не се поправи");
            if (OrderedNotes().First() != n) throw new Exception("закачената бележка не е горе");
            DeleteNote(n);
            PurgeNote(n);
        }, 300);
        await step("задачи: табло (📌 / 📍)", () =>
        {
            AddTask("Тест: табло", 1);
            var t = _save.Tasks.Last(x => x.Title == "Тест: табло");
            if (!TaskOnBoard(t)) throw new Exception("новата задача трябва да е в таблото");
            SetTaskOnBoard(t, false);
            if (TaskOnBoard(t)) throw new Exception("не се махна от таблото");
            SetTaskOnBoard(t, true);
            if (!TaskOnBoard(t) || _save.TasksOffBoard.Contains(t.Id)) throw new Exception("не се върна в таблото");
            DeleteTask(t);
        }, 300);
        await step("напомняне към бележка", () =>
        {
            var n = AddNote("Тест: бележка с напомняне", quiet: true) ?? throw new Exception("бележката не се записа");
            SetNoteReminder(n, DateTime.Now.AddMinutes(30), "none");
            SetNoteReminder(n, DateTime.Now.AddMinutes(60), "daily");
            if (_save.Reminders.Count(r => r.NoteId == n.Id) != 1 || ReminderFor(n)?.Repeat != "daily") throw new Exception("бележката трябва да има едно напомняне");
            DeleteNote(n);
            if (_save.Reminders.Any(r => r.NoteId == n.Id)) throw new Exception("напомнянето остана без бележката");
            if (MinutesText(90) != "1 ч 30 мин" || MinutesText(15) != "15 мин") throw new Exception("MinutesText");
            _menu?.Hide();
        }, 200);
        NoteItem? popNote = null;
        await step("напомняне: скрит – влиза с ходене от ръба", () =>
        {
            popNote = AddNote("Тест: появи се", quiet: true)!;
            SetNoteReminder(popNote, DateTime.Now.AddMinutes(-1), "none");
            if (_inScene) LeaveScene();
            SetIdle();
            _x = Area.Left + SpriteWidth;   // близо до ръба – кратко ходене
            HideBubble();
            Hide();
            PopInForReminder(ReminderFor(popNote)!);
            if (!IsVisible || _state != BearState.Walk) throw new Exception("не влиза с ходене да напомни");
            if (_x > Area.Left) throw new Exception("не влиза иззад ръба");
        }, 4500);
        await step("напомняне: стигна и пита", () =>
        {
            if (!ChatIsOpen) throw new Exception("влезе, но не напомни");
            DeleteNote(popNote!);
            _chat?.Hide();
        }, 8000);
        await step("напомняне: пак излиза с ходене и се скрива", () =>
        {
            if (IsVisible) throw new Exception("не излезе след напомнянето");
            ShowBear();
            SetIdle();
        }, 300);
        await step("легло: колко да спи", () =>
        {
            AskSleepTime();
            if (!ChatIsOpen) throw new Exception("не пита колко да спи");
            _chat?.Hide();
        }, 400);
        await step("вдигнат: заниманието чака", () =>
        {
            StartScene(Scenes.Write, quiet: true);
            _sceneUntil = Now + 100;
            LiftUp();
            if (_anim != "drag" || !_inScene) throw new Exception("вдигнат: не е drag или спря");
            _liftedAt = Now - 30;
            ResumeAfterLift();
            if (_sceneUntil < Now + 125) throw new Exception("времето на заниманието течеше, докато висеше");
            SetState(BearState.Falling, _anim);
        }, 800);
        await step("вдигнат: пак пише", () =>
        {
            if (!_inScene || _scene != Scenes.Write) throw new Exception("не се върна към тефтера");
            LeaveScene();
            SetIdle();
        }, 300);
        await step("предмети: печицата знае кога ѝ трябва", () =>
        {
            if (!Kitchen.Owns(_save, Kitchen.Heater)) _save.Owned.Add(Kitchen.Heater);
            double x = _x;
            double Weight(string action) => ItemActionsForTest().Where(a => a.Kind == Kitchen.Heater && a.Action == action).Select(a => a.Weight).DefaultIfEmpty(0).First();
            _tempC = 3;
            SetHeaterPlaced(true);
            SetHeater(false);
            UpdateHeater(Now);
            if (_heaterWindow == null || !_save.HeaterPlaced) throw new Exception("изключената печица не стои на земята");
            if (Weight("turn_on") <= 0) throw new Exception("студено, а не иска да пусне печицата");
            if (Weight("turn_off") > 0) throw new Exception("студено, а иска да я спре");
            SetHeater(true);
            UpdateHeater(Now);
            _x = _heaterWindow!.CenterX;
            _nextItemBonus = 0;
            UpdateItems(Now);
            if (!CoreEngine.Modifiers.Sources.Contains("item.heater")) throw new Exception("до печицата в студа няма бонус");
            _tempC = 30;
            if (Weight("turn_off") <= 0) throw new Exception("жега е, а не иска да спре печицата");
            SetHeaterPlaced(false);
            UpdateHeater(Now);
            _nextItemBonus = 0;
            UpdateItems(Now);
            if (CoreEngine.Modifiers.Sources.Contains("item.heater")) throw new Exception("прибраната печица още дава бонус");
            _tempC = null;
            _x = x;
        }, 300);
        await step("предмети: всеки сложен предмет има какво да прави", () =>
        {
            DevUnlockAll();
            SetLamp(true);
            SetRadio(true);
            SetFeeder(true);
            SetPlant(true);
            UpdateLamp();
            UpdateRadio(Now);
            UpdateFeeder(Now, 0);
            foreach (var kind in new[] { Kitchen.Lamp, Kitchen.Radio, Kitchen.Feeder, Kitchen.PlantPot }.Where(k => !Kitchen.IsOff(k)))
            {
                var acts = ItemActionsForTest().Where(a => a.Kind == kind).ToList();
                if (acts.Count == 0) throw new Exception($"{kind} е сложен, а мечокът не го „вижда“");
                if (!acts.Any(a => a.Weight > 0)) throw new Exception($"{kind}: няма какво да прави с него");
                foreach (var a in acts)
                    if (!R.Has($"item.{kind}.{a.Action}") && a.Action is "love" or "cozy" or "proud")
                        throw new Exception($"липсват реплики item.{kind}.{a.Action}");
            }
            SetLamp(false);
            SetRadio(false);
            SetFeeder(false);
            SetPlant(false);
            UpdateLamp();
            UpdateRadio(Now);
            UpdateFeeder(Now, 0);
            _nextItemBonus = 0;
            UpdateItems(Now);
            if (CoreEngine.Modifiers.Sources.Any(s => s.StartsWith("item."))) throw new Exception("прибраните предмети още дават бонус");
            HideBubble();
        }, 400);
        await step("всички реплики са във файла", () =>
        {
            if (R.Keys.Count < 200) throw new Exception("repliki.txt не се зареди");
            // Изключените спомени / програми са закоментирани във файла – не се броят.
            var missing = R.MissingKeys.Where(k => (MemoriesOn || !k.StartsWith("memory.")) && (AppsOn || !k.StartsWith("app."))).ToList();
            if (missing.Count > 0) throw new Exception("липсват: " + string.Join(", ", missing));
        }, 100);
    }

    /// <summary>Developer: всичко купено (уреди, рецепти, дрехи, фонове).</summary>
    internal void DevUnlockAll()
    {
        foreach (var u in Kitchen.Upgrades) if (!_save.Owned.Contains(u.Id)) _save.Owned.Add(u.Id);
        foreach (var f in Kitchen.Foods) if (!_save.Owned.Contains(Kitchen.RecipeId(f))) _save.Owned.Add(Kitchen.RecipeId(f));
        foreach (var b in Backdrops.All) if (!_save.Owned.Contains("bg_" + b.Id)) _save.Owned.Add("bg_" + b.Id);
        foreach (var g in Clothes.All) if (!_save.OwnedClothes.Contains(g.Id)) _save.OwnedClothes.Add(g.Id);
        foreach (var k in Furniture.ByItem.Values.SelectMany(x => x))
            if (!_save.Owned.Contains($"skin_{k.Item}_{k.Id}")) _save.Owned.Add($"skin_{k.Item}_{k.Id}");
        foreach (var p in Clothes.PajamaSets) if (!_save.OwnedClothes.Contains(p.Key)) _save.OwnedClothes.Add(p.Key);
        Persist();
        NotifyCare();
    }

    /// <summary>Developer: махни храната от екрана.</summary>
    /// <summary>Self-test: готви (на CI никой не пипа мишката и мечокът заспива: първо го буди).</summary>
    private void TestCook(Food food)
    {
        DevClearFood();
        if (_cook != null) EndCooking(food: null);
        if (IsAsleep) WakeUp();
        Cook(food);
        StartPendingCook();
        if (_cook == null)
            throw new Exception("не готви: " + string.Concat(_bubbleText.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text)));
    }

    internal void DevClearFood()
    {
        foreach (var f in _food.ToList()) f.Close();
        _food.Clear();
    }
}
