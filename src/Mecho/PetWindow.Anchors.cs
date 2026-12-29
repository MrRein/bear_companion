using System;
using System.Windows;

namespace Mecho;

/// <summary>
/// Предмет, до който трябва да е мечокът, за да прави нещо с него (бърка в
/// тенджерата, поли растението, танцува до радиото, топли се до печицата).
/// Target – къде е предметът сега (null = няма го вече); Gap – колко встрани от
/// ръба му застава мечокът (средата на мечока). Мебелите: SideDir – от коя страна на
/// мечока трябва да е предметът, за да пасне на анимацията (иначе мечокът се обръща);
/// Seat – сяда/ляга върху предмета (застава в средата му).
/// </summary>
internal sealed record ItemAnchor(string Kind, Func<Rect?> Target, double Gap, int SideDir = 0, bool Seat = false);

// Занимания, вързани за предмет. Правилото е едно за всички:
//  • анимацията за предмета (поливане, бъркане, танц…) върви само докато мечокът е
//    до предмета;
//  • вдигнат ли е – виси с „drag“ (не полива във въздуха); пуснат далече – отива
//    обратно до предмета и там продължава;
//  • преместен ли е предметът (Тут влачи печицата/радиото/уреда) – мечокът отива при него;
//  • изчезне ли предметът – заниманието свършва.
// Кътчетата (растение, радио, печица, сяда до уреда) пазят котвата в _sceneNear;
// кратките неща (бъркане, пълнене на хранилката) – в _busyNear (свършват, ако се отдалечи).
public sealed partial class PetWindow
{
    private ItemAnchor? _sceneNear;
    private ItemAnchor? _busyNear;
    private bool _anchorWalk;
    private double _anchorBest = double.MaxValue, _anchorBestAt;   // докъде е стигнал и кога (заседне ли – мебелта идва при него)
    private double _anchorSeen;
    private bool _anchorHopped;                                    // вече мина веднъж на другия екран за това занимание
    private double _tickDt = 0.033;

    // ── Котвите на предметите ──

    /// <summary>
    /// Къде е предмет на земята: прозорецът му, а ако още не е направен (току-що
    /// сложен) – запомненото място. null – предметът го няма.
    /// </summary>
    private Rect? ItemBounds(CookerWindow? w, bool placed, double savedX, double artW, double artH)
    {
        if (!placed) return null;
        if (w != null) return w.Bounds;
        if (double.IsNaN(savedX)) return null;
        double ww = artW * PixelSize, hh = artH * PixelSize;
        return new Rect(savedX - ww / 2, Area.Bottom - hh, ww, hh);
    }

    private ItemAnchor RadioAnchor => new("radio", () => ItemBounds(_radioWindow, RadioPlaced, _save.RadioX, 14, 12), SpriteWidth * 0.45);

    private ItemAnchor HeaterAnchor => new("heater", () => ItemBounds(_heaterWindow, _save.HeaterPlaced && Kitchen.Owns(_save, Kitchen.Heater), _save.HeaterX, 20, 22), SpriteWidth * 0.4);

    private ItemAnchor CookerAnchor => new("cooker", () => _cook?.Window.Bounds, SpriteWidth * 0.35);

    private ItemAnchor FeederAnchor => new("feeder", () => ItemBounds(_feederWindow, FeederPlaced, _save.FeederX, 16, 28), SpriteWidth * 0.35);

    /// <summary>Саксията (на мястото си до ръба или там, където Тут я е сложила).</summary>
    private ItemAnchor PlantAnchor => new("plant", () =>
    {
        if (!Kitchen.Owns(_save, Kitchen.PlantPot)) return null;
        double w = PlantW * PixelSize;
        return new Rect(PlantSpot - w / 2, _y - PlantH * PixelSize, w, PlantH * PixelSize);
    }, PlantGap - PlantW * PixelSize / 2);

    /// <summary>Котвата на кътчето, ако то е за предмет (иначе null – кътчето е „в него“).</summary>
    private ItemAnchor? AnchorFor(Scene scene) =>
        scene == Scenes.Music && Kitchen.Owns(_save, Kitchen.Radio) ? RadioAnchor
        : scene == Scenes.Plant ? PlantAnchor
        : FurnishingFor(scene) is { } f ? FurnitureAnchor(f, scene)
        : null;

    /// <summary>Къде застава до предмета: от страната, от която е (саксията до ръба – само откъм екрана).</summary>
    private (double Spot, bool FaceLeft) AnchorSpot(ItemAnchor a, Rect r)
    {
        if (a.Kind == "plant") return (CareSpot, _plantSide < 0);
        double cx = r.Left + r.Width / 2;
        if (a.Seat) return (cx, false);
        if (a.Kind == Kitchen.Desk)   // зад бюрото, винаги отляво (до ръба на екрана – колкото може)
            return (Math.Max(cx - DeskSeatOffset, AreaAt(cx, r.Bottom - 1).Left + HalfWidth), false);
        int side = _x < cx ? -1 : 1;
        var area = AreaAt(cx, r.Bottom - 1);
        double spot = cx + side * (r.Width / 2 + a.Gap);
        if (spot - HalfWidth < area.Left || spot + HalfWidth > area.Right) spot = cx - side * (r.Width / 2 + a.Gap);
        // Мебел: анимацията е нарисувана с предмета откъм SideDir – от другата страна се обръща.
        if (a.SideDir != 0) return (spot, Math.Sign(cx - spot) != a.SideDir);
        return (spot, spot > cx);
    }

    /// <summary>
    /// До предмета ли е: средата на мечока е най-много на Gap + половин мечок от ръба
    /// на предмета (от която и да е страна) – колкото да го стигне с лапа.
    /// </summary>
    private bool NearAnchor(ItemAnchor a)
    {
        if (a.Target() is not { } r) return false;
        double fromEdge = Math.Max(0, Math.Abs(_x - (r.Left + r.Width / 2)) - r.Width / 2);
        return fromEdge <= Math.Max(0, a.Gap) + SpriteWidth * 0.45;
    }

    /// <summary>
    /// Кътче за предмет: далече ли е – върви към него (без анимацията за предмета) и
    /// връща true; стигнал е – продължава заниманието. Предметът го няма – свършва.
    /// </summary>
    private bool FollowSceneAnchor(Scene scene, double dt)
    {
        if (_sceneNear is not { } a) return false;
        if (scene == Scenes.Plant && _gardenPhase < 2) return false;   // още изнася саксията
        if (a.Target() is not { } r)
        {
            _anchorWalk = false;
            LeaveScene();
            return true;
        }
        var (spot, faceLeft) = AnchorSpot(a, r);
        bool furniture = a.Seat || a.SideDir != 0;
        // Самопроверката не чака разходки: веднага е на мястото си.
        if (furniture && InstantModes)
        {
            bool walking = _anchorWalk;
            _anchorWalk = false;
            if (walking || Math.Abs(_x - spot) > 0.5 || _facingLeft != faceLeft)
            {
                _x = spot;
                _facingLeft = faceLeft;
                LoadSceneArt(scene, _anim);
            }
            return false;
        }
        // Достатъчно близо е – прави си нещото; иначе отива точно до мястото
        // (до мебелта – точно на мястото си, за да пасне на столчето/дивана).
        // Седнал на бюрото: смяната на анимацията (лаптоп ↔ книга) мести мястото с до 4 пиксела –
        // това не е „далече“; само го премества точно (долу), без да тръгва да върви.
        bool seatedAtDesk = a.Kind == Kitchen.Desk && !_anchorWalk;
        bool near = a.Kind == "plant" ? Math.Abs(_x - spot) <= SpriteWidth * 0.35
            : furniture ? Math.Abs(_x - spot) <= PixelSize * (seatedAtDesk ? 4.5 : 2)
            : NearAnchor(a);
        if (!_anchorWalk && near)
        {
            if (furniture && _facingLeft != faceLeft) _facingLeft = faceLeft;
            if (a.Kind == Kitchen.Desk && Math.Abs(_x - spot) > 0.5) _x = spot;   // точно зад бюрото (focus/draw са на различно място)
            return false;
        }
        if (Math.Abs(_x - spot) > PixelSize)
        {
            if (!_anchorWalk)
            {
                _anchorWalk = true;
                _animTime = 0;
                _anchorBest = double.MaxValue;
                _anchorBestAt = Now;
            }
            // Предметът е на друг екран: излиза през ръба на своя и влиза от ръба на неговия (PetWindow.Screens.cs).
            // Мина ли веднъж, а пак „не е тук“ – не обикаля в кръг: мебелта идва при него.
            double cy = r.Top + r.Height / 2;
            if (_anchorHopped && !Hopping && furniture && OnOtherScreen(r.Left + r.Width / 2, cy))
            {
                BringFurnitureHere(a);
                return true;
            }
            bool wasHopping = Hopping;
            if (UpdateCrossing(r.Left + r.Width / 2, dt, cy)) return true;
            if (wasHopping)
            {
                _anchorHopped = true;
                _anchorBest = double.MaxValue;
                _anchorBestAt = Now;
            }
            // Не се приближава 6 секунди (ръбът на екрана го спира…): мебелта идва при него – без засядане.
            // (Беше спрян – вдигнат, пауза – броенето почва отначало.)
            double dist = Math.Abs(_x - spot);
            if (Now - _anchorSeen > 1) _anchorBestAt = Now;
            _anchorSeen = Now;
            if (dist < _anchorBest - PixelSize)
            {
                _anchorBest = dist;
                _anchorBestAt = Now;
            }
            else if (furniture && !InstantModes && Now - _anchorBestAt > 6)
            {
                BringFurnitureHere(a);
                return true;
            }
            double dir = Math.Sign(spot - _x);
            _facingLeft = dir < 0;
            _x += dir * Math.Min(Math.Abs(spot - _x), (IsExhausted ? WalkSpeed * 0.6 : WalkSpeed) * dt);
            string walk = IsExhausted ? "walk_tired" : "walk";
            if (_anim != walk)
            {
                _anim = walk;
                _animTime = 0;
            }
            return true;
        }
        if (_anchorWalk)
        {
            // Стигна: продължава с предмета.
            _anchorWalk = false;
            _facingLeft = faceLeft;
            if (scene == Scenes.Plant) NextCare(Now);
            else
            {
                if (furniture) _x = spot;
                _anim = SceneAnim(scene);
                _animTime = 0;
                LoadSceneArt(scene, _anim);   // седна на дивана/постелката – вече е под него
            }
        }
        return false;
    }

    /// <summary>Резервата: не може да стигне мебелта – тя се мести до него (на неговия екран).</summary>
    private void BringFurnitureHere(ItemAnchor a)
    {
        _anchorBest = double.MaxValue;
        _anchorBestAt = Now;
        _anchorHopped = false;
        if (FurnishingOf(a.Kind) is not { } f) return;
        var area = Area;
        double w = FurnitureWidth(f);
        double x = a.Seat ? _x : _x + (_x < area.Left + area.Width / 2 ? 1 : -1) * (w / 2 + Math.Max(0, a.Gap));
        x = Math.Clamp(x, area.Left + w / 2, Math.Max(area.Left + w / 2, area.Right - w / 2));
        if (f.Window != null) f.Window.FallTo(x, area.Bottom);
        CoreEngine.Bus.Send(new Mecho.Core.MoveItem(f.Kind, x));
        Persist();
    }

    /// <summary>Кратко нещо с предмет (бърка, пълни хранилката): отдалечи ли се – спира.</summary>
    private bool BusyLostAnchor() => _busyNear is { } a && !NearAnchor(a);

    /// <summary>Като Play, но докато е до предмета (иначе спира и прави нещо друго).</summary>
    private void PlayNear(ItemAnchor anchor, string anim, double length = 0, Action? after = null)
    {
        Play(anim, length: length, after: after);
        _busyNear = anchor;
    }
}
