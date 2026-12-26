using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// HUD điện thoại: joystick bên trái; bên phải là đánh thường, 5 chiêu mỗi trang + nút lật trang, khinh công, bình, Auto.
/// Nút chiến đấu tự nhận từng ngón tay (không qua Control/Button) vì Godot chỉ giả lập chuột cho một ngón,
/// nên Button thường không bấm được khi ngón khác đang giữ joystick. Hình vẽ nằm ở TouchHud.Draw.cs.
/// </summary>
public partial class TouchHud : Control
{
    private const int MouseFinger = 1000;            // chuột thật (PC, Moonlight) đóng vai một ngón tay
    private const int EmulatedDevice = -1;           // InputEvent.DEVICE_ID_EMULATION: chuột Godot giả lập từ ngón tay
    private const float AimDeadZone = 16f, AimFullDrag = 80f;
    private const float StickRadius = 70f, StickDeadZone = 0.18f;
    private const float TapMaxMove = 18f;
    private const double TapMaxSeconds = 0.4;

    private enum Role { Stick, Button, World }

    private sealed class Finger
    {
        public Role Role;
        public Pad? Pad;
        public Vector2 Start, Pos;
        public ulong StartMs;
    }

    /// <summary>Một nút tròn. <see cref="Slot"/> khác rỗng là nút chiêu (giữ để ngắm).</summary>
    private sealed class Pad
    {
        public string Id = "";
        public string Slot = "";
        public Vector2 Center;
        public float Radius;
        public bool Visible = true;
        public Action? Pressed;
        // Phần hiển thị
        public Texture2D? Icon;
        public string Text = "";
        public string Badge = "";
        public Color Ring = UiColors.JadeLight;
        public Color Back = UiColors.JadeDeep;
        public bool Dim;
        public double Cooldown, CooldownMax;
        public SkillDefinition? Skill;
    }

    private MainController _main = null!;
    private HudRoot _hud = null!;
    private readonly List<Pad> _pads = new();
    private readonly Pad[] _skillPads = new Pad[TouchSkillPages.PerPage];
    private Pad _attack = null!, _flip = null!, _dash = null!, _hp = null!, _mp = null!, _auto = null!, _ride = null!, _companion = null!, _tome = null!;
    private readonly Dictionary<int, Finger> _fingers = new();
    private bool _swallowMouse;
    private int _page;
    private List<string[]> _pages = new() { Array.Empty<string>() };
    private bool _pinching;
    /// <summary>Vừa đánh / gồng chiêu trong lúc giữ joystick: tạm ngừng lệnh đi tới khi gạt sang chỗ khác.</summary>
    private Vector2? _stickHeldAt;
    private bool _stickMoving;

    // Các khối mượn của HUD PC
    private VBoxContainer _left = null!, _center = null!, _bottom = null!;
    private Control _questClip = null!;
    private Panel _mapFrame = null!;
    private PanelContainer _ticker = null!;
    private Label _tickerText = null!;

    public void Initialize(MainController main, HudRoot hud)
    {
        _main = main;
        _hud = hud;
        Name = "TouchHud";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildPads();
        BuildPanels();
        Resized += LayoutAll;
        LayoutAll();
    }

    private Pad Add(string id, float radius, Action? pressed, string text = "", string icon = "")
    {
        var p = new Pad { Id = id, Radius = radius, Pressed = pressed, Text = text, Icon = icon.Length > 0 ? UiAssets.Load(icon) : null };
        _pads.Add(p);
        return p;
    }

    private void BuildPads()
    {
        _attack = Add("attack", 48, Attack, "Đánh");
        _attack.Ring = UiColors.GoldBright; _attack.Back = new Color(UiColors.CrimsonDark, 0.88f);
        for (int i = 0; i < _skillPads.Length; i++) _skillPads[i] = Add("skill" + i, 29, null);
        _flip = Add("flip", 22, FlipPage);
        _dash = Add("dash", 29, null);
        _dash.Slot = "C";
        _hp = Add("hp", 26, () => _hud.Actions.UsePotion?.Invoke(true));
        _mp = Add("mp", 26, () => _hud.Actions.UsePotion?.Invoke(false));
        _auto = Add("auto", 25, () => _main.AutoPlay.CycleTier(), "Auto");
        _tome = Add("tome", 25, () => { _main.AutoPlay.NotifyManualInput(); _main.Net.DoUiAction("jianghu", "cast"); }, "Sách");
        _ride = Add("ride", 23, () => _main.Net.DoUiAction("ngoai_hinh", "ride"), "Thú");
        _companion = Add("companion", 23, () => _main.Net.DoUiAction("companion"), "Bạn");
        Add("menu", 25, () => _main.Ui.Windows.Open("touch_menu"), "Menu");
        Add("bag", 25, () => _main.Ui.Windows.Open("inventory"), "Túi", "icons/shop/BTNruonghoatbat1.png");
        Add("map", 54, () => _main.Ui.Windows.Open("map"));
    }

    private static T Borrow<T>(T c, Node to) where T : Control
    {
        c.GetParent()?.RemoveChild(c);
        to.AddChild(c);
        return c;
    }

    private VBoxContainer Column(int gap)
    {
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", gap);
        AddChild(v);
        return v;
    }

    private void BuildPanels()
    {
        _left = Column(4);
        Borrow(_hud.Player, _left); Borrow(_hud.Party, _left);
        _questClip = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        Borrow(_hud.Quests, _questClip);
        _left.AddChild(_questClip);

        _center = Column(4);
        Borrow(_hud.Target, _center).SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        Borrow(_hud.Zone, _center).SizeFlagsHorizontal = SizeFlags.ShrinkCenter;

        _bottom = Column(4);
        Borrow(_hud.Cast, _bottom).SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        Borrow(_hud.Resources, _bottom).SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _ticker = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(300, 28) };
        _ticker.AddThemeStyleboxOverride("panel", VlktTheme.Flat(new Color(0.03f, 0.07f, 0.08f, 0.6f), new Color(UiColors.Jade, 0.4f), 5, 1, 8, 3));
        _tickerText = ScreenKit.Text("Chạm để mở khung chat", VlktTheme.FontTiny, UiColors.Text, true);
        _tickerText.ClipText = true;
        _tickerText.MouseFilter = MouseFilterEnum.Ignore;
        _ticker.AddChild(_tickerText);
        _ticker.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ToggleChat(); };
        _bottom.AddChild(_ticker);

        // Bản đồ nhỏ cắt tròn: chạm vào thì mở cửa sổ Bản Đồ (nút "map"), nên bản thân nó không nhận chạm.
        _mapFrame = new Panel { ClipChildren = ClipChildrenMode.Only, MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(104, 104) };
        _mapFrame.AddThemeStyleboxOverride("panel", VlktTheme.Flat(Colors.Black, Colors.Black, 52, 0, 0, 0));
        AddChild(_mapFrame);
        MoveChild(_mapFrame, 0);
        Borrow(_hud.Map, _mapFrame).MouseFilter = MouseFilterEnum.Ignore;

        Borrow(_hud.Exp, this).MouseFilter = MouseFilterEnum.Ignore;
        Borrow(_hud.Chat, this).Visible = false;
        _hud.Chat.Added += t => _tickerText.Text = Regex.Replace(t, @"\[/?[^\]]*\]", "").Replace('\n', ' ');
    }

    private void ToggleChat() => _hud.Chat.Visible = !_hud.Chat.Visible;

    private Vector4 _safe;

    private void LayoutAll()
    {
        if (_main == null || Size.X <= 0) return;
        _safe = TouchMode.SafeMargins(GetViewport());
        float l = _safe.X, t = _safe.Y, r = Size.X - _safe.Z, b = Size.Y - _safe.W;
        _left.Position = new Vector2(l, t);
        _questClip.CustomMinimumSize = new Vector2(250, 120);
        _center.Size = new Vector2(380, 0);
        _center.Position = new Vector2(Size.X / 2 - 190, t);
        _bottom.Size = new Vector2(380, 0);
        _mapFrame.Position = new Vector2(r - 104, t);
        _hud.Chat.Size = new Vector2(400, 230);
        _hud.Chat.Position = new Vector2(Size.X / 2 - 200, b - 230 - 40);
        _hud.Exp.CustomMinimumSize = Vector2.Zero;
        _hud.Exp.Position = new Vector2(0, Size.Y - 5);
        _hud.Exp.Size = new Vector2(Size.X, 5);

        var c = new Vector2(r - 64, b - 70);
        _attack.Center = c;
        // Vòng 5 chiêu quanh nút đánh thường, từ ngang bên trái lên tới đỉnh; nút lật trang nằm ngoài vòng.
        for (int i = 0; i < _skillPads.Length; i++) _skillPads[i].Center = Around(c, 134, 182 + i * 25.5f);
        _flip.Center = Around(c, 186, 225);
        _dash.Center = new Vector2(c.X - 95, b - 29);
        _mp.Center = new Vector2(_dash.Center.X - 60, b - 27);
        _hp.Center = new Vector2(_mp.Center.X - 57, b - 27);
        _auto.Center = new Vector2(r - 26, c.Y - 190);
        _tome.Center = new Vector2(r - 84, c.Y - 198);

        float mapX = r - 104, row1 = t + 26, row2 = t + 80;
        Get("map").Center = new Vector2(r - 52, t + 52);
        Get("menu").Center = new Vector2(mapX - 34, row1);
        Get("bag").Center = new Vector2(mapX - 92, row1);
        _ride.Center = new Vector2(mapX - 34, row2);
        _companion.Center = new Vector2(mapX - 92, row2);
        QueueRedraw();
    }

    private static Vector2 Around(Vector2 c, float radius, float degrees)
    {
        float a = Mathf.DegToRad(degrees);
        return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
    }

    /// <summary>Tâm nút theo toạ độ logic, và trang chiêu đang hiện (cho bước chụp/thử tự động).</summary>
    public Vector2 PadCenter(string id) => Get(id).Center;
    public int Page => _page;

    private Pad Get(string id) => _pads.First(p => p.Id == id);

    // ---- Dữ liệu ----

    public void Refresh(PlayerSession s)
    {
        var e = s.Entity;
        _pages = TouchSkillPages.Build(k => _hud.Actions.SkillAt(k) != null);
        _page = Mathf.Clamp(_page, 0, _pages.Count - 1);
        for (int i = 0; i < _skillPads.Length; i++)
        {
            _skillPads[i].Slot = i < _pages[_page].Length ? _pages[_page][i] : "";
            ShowSkill(_skillPads[i], e, s.AutoCastSkillId);
        }
        ShowSkill(_dash, e, "");
        _flip.Visible = _pages.Count > 1;
        _flip.Text = $"{_page + 1}/{_pages.Count}";
        ShowPotion(_hp, true, s, e.Potions.HpCooldownRemaining);
        ShowPotion(_mp, false, s, e.Potions.MpCooldownRemaining);
        var tier = s.AutoPlay.Tier;
        _auto.Text = tier == Core.AutoPlay.AutoPlayTier.Off ? "Auto" : VLKT.AutoPlay.AutoPlayDriver.TierLabel(tier);
        _auto.Ring = tier == Core.AutoPlay.AutoPlayTier.Off ? UiColors.JadeLight : UiColors.GoldBright;
        _tome.Visible = s.Progression.JianghuEquipped > 0;
        bool wears = s.Inventory.Equipped.ContainsKey(EquipSlot.Mount);
        _ride.Visible = NgoaiHinhRules.MountToRide(s.Progression, e, wears) != null;
        _ride.Ring = NgoaiHinhRules.IsRiding(s.Progression, e, wears) ? UiColors.GoldBright : UiColors.JadeLight;
        _companion.Ring = s.Companion != null ? UiColors.GoldBright : UiColors.JadeLight;
    }

    private void ShowSkill(Pad p, CombatEntity e, string autoCastId)
    {
        var sk = p.Slot.Length == 0 ? null : _hud.Actions.SkillAt(p.Slot);
        p.Skill = sk;
        p.Visible = sk != null;
        if (sk == null) return;
        int lv = e.SkillLevels.GetValueOrDefault(sk.Id, 0);
        p.Icon = UiAssets.Load(sk.IconPath);
        p.Text = p.Icon == null ? sk.Name[..1] : "";
        p.Dim = lv == 0 || e.CurrentMp < sk.ManaCost || ActionBar.LacksCost(sk, e, lv);
        p.Badge = lv == 0 ? "khoá" : "";
        p.Ring = sk.Id == autoCastId && autoCastId.Length > 0 ? UiColors.GoldBright : lv > 0 && e.CurrentMp < sk.ManaCost ? UiColors.Mp : UiColors.JadeLight;
        SetCooldown(p, e.SkillCooldowns.GetValueOrDefault(sk.Id, 0), sk.CooldownFor(e));
    }

    private void ShowPotion(Pad p, bool hp, PlayerSession s, double cooldown)
    {
        var items = _main.Content.Items;
        var rule = PotionSlotRules.Pick(s.Entity, s.Inventory, items, hp, _hud.Actions.Layout.PotionId(hp));
        string id = rule?.Id ?? (hp ? "pot_hp_1" : "pot_mp_1");
        int count = s.Inventory.Bag.Where(i => i.ItemId == id).Sum(i => i.Quantity);
        var def = items.GetValueOrDefault(id);
        p.Icon = def == null || string.IsNullOrEmpty(def.IconPath) ? null : UiAssets.Load(def.IconPath);
        p.Text = p.Icon == null ? (hp ? "Máu" : "Nội") : "";
        p.Badge = count.ToString();
        p.Ring = hp ? UiColors.Hp : UiColors.Mp;
        p.Dim = count == 0;
        SetCooldown(p, cooldown, PotionState.CooldownSeconds);
    }

    /// <summary>Giữ số đếm lùi tại máy nếu host chỉ lệch chút, để vòng hồi chiêu không giật ngược.</summary>
    private static void SetCooldown(Pad p, double remaining, double max)
    {
        if (Math.Abs(remaining - p.Cooldown) > 0.15 || remaining <= 0) p.Cooldown = remaining;
        p.CooldownMax = max;
    }

    // ---- Chạm ----

    private bool ControlsLive => IsVisibleInTree() && !_main.Hud.IsLobbyVisible && !_main.Ui.Windows.IsAnyOpen
                                 && !ConfirmDialog.IsOpen && !_hud.Death.Visible;

    private bool OverChat(Vector2 p) => _hud.Chat.Visible && _hud.Chat.GetGlobalRect().HasPoint(p);

    private Pad? PadAt(Vector2 p) => OverChat(p) ? null
        : _pads.Where(x => x.Visible && x.Center.DistanceTo(p) <= x.Radius + 5).OrderBy(x => x.Center.DistanceTo(p) - x.Radius).FirstOrDefault();

    /// <summary>Joystick hiện ở chỗ ngón tay đặt xuống, trong góc dưới bên trái.</summary>
    private bool InStickZone(Vector2 p) => !OverChat(p) && p.X < Size.X * 0.36f && p.Y > Size.Y * 0.45f
        && !_fingers.Values.Any(f => f.Role == Role.Stick);

    public override void _Input(InputEvent e)
    {
        switch (e)
        {
            case InputEventScreenTouch t:
                if (t.Pressed ? Begin(t.Index, t.Position) : End(t.Index, t.Position, t.Canceled)) GetViewport().SetInputAsHandled();
                break;
            case InputEventScreenDrag d:
                if (Move(d.Index, d.Position)) GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb when mb.Device == EmulatedDevice:
                // Chuột giả lập đi kèm ngón tay: nuốt nếu ngón đó thuộc nút chiến đấu, còn lại để Button thường nhận.
                if (mb.Pressed) _swallowMouse = ControlsLive && (PadAt(mb.Position) != null || InStickZone(mb.Position) || IsStickFingerAt(mb.Position));
                if (_swallowMouse) GetViewport().SetInputAsHandled();
                if (!mb.Pressed) _swallowMouse = false;
                break;
            case InputEventMouseMotion mm when mm.Device == EmulatedDevice:
                if (_swallowMouse) GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb:
                if (mb.Pressed ? Begin(MouseFinger, mb.Position) : End(MouseFinger, mb.Position, false)) GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseMotion mm:
                if (Move(MouseFinger, mm.Position)) GetViewport().SetInputAsHandled();
                break;
        }
    }

    private bool IsStickFingerAt(Vector2 p) => _fingers.Values.Any(f => f.Role == Role.Stick && f.Start.DistanceTo(p) < 1f);

    /// <summary>Chỉ những cú chạm không trúng giao diện nào mới tới đây: chạm vào thế giới hoặc chụm hai ngón.</summary>
    public override void _UnhandledInput(InputEvent e)
    {
        if (!ControlsLive) return;
        if (e is InputEventScreenTouch { Pressed: true } t) BeginWorld(t.Index, t.Position);
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb && mb.Device != EmulatedDevice) BeginWorld(MouseFinger, mb.Position);
    }

    private void BeginWorld(int id, Vector2 pos)
    {
        _hud.Chat.ReleaseInput();
        _fingers[id] = new Finger { Role = Role.World, Start = pos, Pos = pos, StartMs = Time.GetTicksMsec() };
        if (WorldFingers().Count >= 2) _pinching = true;
    }

    private List<Finger> WorldFingers() => _fingers.Values.Where(f => f.Role == Role.World).ToList();

    private bool Begin(int id, Vector2 pos)
    {
        if (!ControlsLive) return false;
        if (PadAt(pos) is { } pad)
        {
            _fingers[id] = new Finger { Role = Role.Button, Pad = pad, Start = pos, Pos = pos };
            QueueRedraw();
            return true;
        }
        if (!InStickZone(pos)) return false;
        _fingers[id] = new Finger { Role = Role.Stick, Start = pos, Pos = pos };
        _stickHeldAt = null;
        QueueRedraw();
        return true;
    }

    private bool Move(int id, Vector2 pos)
    {
        if (!_fingers.TryGetValue(id, out var f)) return false;
        if (f.Role == Role.World && _pinching)
        {
            var other = WorldFingers().FirstOrDefault(o => o != f);
            if (other != null)
            {
                float before = f.Pos.DistanceTo(other.Pos), after = pos.DistanceTo(other.Pos);
                if (before > 10f && after > 10f) _main.Wc3Cam.ZoomBy(before / after);
            }
        }
        f.Pos = pos;
        QueueRedraw();
        return f.Role != Role.World;
    }

    private bool End(int id, Vector2 pos, bool canceled)
    {
        if (!_fingers.Remove(id, out var f)) return false;
        f.Pos = pos;
        QueueRedraw();
        switch (f.Role)
        {
            case Role.Stick:
                StopStick();
                return true;
            case Role.Button:
                if (!canceled && ControlsLive) Release(f);
                return true;
            default:
                bool tap = !canceled && !_pinching && f.Start.DistanceTo(pos) <= TapMaxMove && Time.GetTicksMsec() - f.StartMs <= TapMaxSeconds * 1000;
                if (WorldFingers().Count == 0) _pinching = false;
                if (tap && ControlsLive) _main.TouchTapWorld(pos);
                return false;
        }
    }

    private void Release(Finger f)
    {
        var pad = f.Pad!;
        if (pad.Slot.Length == 0)
        {
            if (pad.Center.DistanceTo(f.Pos) <= pad.Radius + 20) pad.Pressed?.Invoke();
            return;
        }
        if (pad.Skill is not { } skill || CancelHit(f)) return;
        if (skill.IsPassive) { ToastService.Show($"{skill.Name} là kỹ năng bị động.", ToastKind.Info); return; }
        if (_main.TouchCast(pad.Slot, skill, AimOffset(f))) HoldStick();
    }

    /// <summary>Độ lệch ngắm (m) theo quãng kéo; null khi mới chỉ chạm hoặc chiêu không cần ngắm.</summary>
    private Vector2? AimOffset(Finger f)
    {
        if (f.Pad?.Skill is not { } skill || skill.Cast?.Targeting == SkillTargeting.Self) return null;
        var drag = f.Pos - f.Start;
        float len = drag.Length();
        if (len < AimDeadZone) return null;
        float k = Mathf.Clamp((len - AimDeadZone) / (AimFullDrag - AimDeadZone), 0.05f, 1f);
        return drag / len * k * _main.TouchAimRange(skill);
    }

    private Vector2 CancelCenter => new(Size.X - _safe.Z - 250, _safe.Y + 170);
    private const float CancelRadius = 34;
    private bool CancelHit(Finger f) => AimOffset(f) != null && f.Pos.DistanceTo(CancelCenter) <= CancelRadius + 8;

    private void Attack()
    {
        if (_main.TouchAttack()) HoldStick();
        else ToastService.Show("Không có quái ở gần.", ToastKind.Info, 1.5);
    }

    private void FlipPage()
    {
        _page = (_page + 1) % _pages.Count;
        if (_main.Net.LocalSession is { } s) Refresh(s);
        QueueRedraw();
    }

    private void HoldStick()
    {
        var stick = _fingers.Values.FirstOrDefault(f => f.Role == Role.Stick);
        _stickHeldAt = stick?.Pos;
        _stickMoving = false;
    }

    private void StopStick()
    {
        // Đang đánh hoặc gồng chiêu thì nhả joystick không được huỷ.
        if (_stickMoving) _main.TouchStop();
        _stickMoving = false;
        _stickHeldAt = null;
    }

    public override void _Process(double delta)
    {
        bool live = ControlsLive;
        if (Visible != !_main.Ui.Windows.IsAnyOpen) Visible = !_main.Ui.Windows.IsAnyOpen;
        if (!live)
        {
            if (_fingers.Count == 0) return;
            _fingers.Clear(); _pinching = false; _swallowMouse = false;
            StopStick();
            return;
        }
        // Màn hình hẹp: dời sang trái để không đè nút Máu.
        _bottom.Position = new Vector2(Mathf.Min(Size.X / 2 - 190, _hp.Center.X - 34 - 380), Size.Y - _safe.W - _bottom.GetCombinedMinimumSize().Y);
        _bottom.Size = new Vector2(380, 0);
        DriveStick();
        bool cooling = false;
        foreach (var p in _pads)
        {
            if (p.Cooldown <= 0) continue;
            p.Cooldown = Math.Max(0, p.Cooldown - delta);
            cooling = true;
        }
        if (cooling || _fingers.Count > 0) QueueRedraw();
    }

    private void DriveStick()
    {
        var stick = _fingers.Values.FirstOrDefault(f => f.Role == Role.Stick);
        if (stick == null) return;
        if (_stickHeldAt is { } held)
        {
            if (held.DistanceTo(stick.Pos) < 14f) return;
            _stickHeldAt = null;
        }
        var v = (stick.Pos - stick.Start) / StickRadius;
        if (v.Length() < StickDeadZone) { if (_stickMoving) { _main.TouchStop(); _stickMoving = false; } return; }
        _stickMoving = true;
        _main.TouchMove(v.Normalized());
    }
}
