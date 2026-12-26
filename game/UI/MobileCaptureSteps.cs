using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Chụp và thử giao diện điện thoại: "ui-capture mobile touch-ui". Bơm sự kiện chạm thật (nhiều ngón) vào Godot rồi
/// kiểm tra nhân vật có đi, có dừng, chiêu có ra; sai thì thoát với mã khác 0.
/// </summary>
public partial class UiCapture
{
    private void Touch(int finger, Vector2 logical, bool pressed)
    {
        // Sự kiện bơm vào dùng toạ độ cửa sổ; nút nằm theo toạ độ logic.
        var p = GetViewport().GetFinalTransform() * logical;
        Input.ParseInputEvent(new InputEventScreenTouch { Index = finger, Position = p, Pressed = pressed });
    }

    private void Drag(int finger, Vector2 logical) =>
        Input.ParseInputEvent(new InputEventScreenDrag { Index = finger, Position = GetViewport().GetFinalTransform() * logical });

    private void Tap(Vector2 logical) { Touch(0, logical, true); Touch(0, logical, false); }

    /// <summary>Đếm lỗi rồi chạy tiếp để một lượt chạy cho thấy mọi chỗ hỏng; bước cuối mới thoát mã 4.</summary>
    private int _mobileFails;

    private void Check(string what, bool ok)
    {
        GD.Print($"[MOBILE] {(ok ? "OK  " : "SAI ")} {what}");
        if (!ok) { GD.PushError("[MOBILE] " + what); _mobileFails++; }
    }

    private void BuildMobileSteps()
    {
        _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-mobile-" + Guid.NewGuid().ToString("N"));
        CombatEntity Hero() => _main.Net.LocalSession!.Entity;
        TouchHud Hud() => _main.Hud.NewHud!.Touch!;
        double x0 = 0, z0 = 0;
        var stick = new Vector2(130, 370);
        _steps.Add(("", () => _main.StartHostGame("mobile_ui", "HiepKhach", "thieu_lam", "tuc_gia"), 5));
        _steps.Add(("01-hud", () =>
        {
            var s = _main.Net.LocalSession!;
            foreach (var id in _main.Content.Sects["thieu_lam"].Branches.First(b => b.Id == "tuc_gia").SkillIds) s.Entity.SkillLevels[id] = 1;
            GD.Print($"[MOBILE] logical={GetViewport().GetVisibleRect().Size} hud={Hud().Size}");
        }, 1.0));
        // Ngón 0 giữ joystick, ngón 1 lật trang rồi giữ và kéo một chiêu.
        _steps.Add(("", () => { x0 = Hero().X; z0 = Hero().Z; Touch(0, stick, true); Drag(0, stick + new Vector2(-60, 0)); }, 1.2));
        _steps.Add(("02-walk", () => Check($"gạt trái thì đi sang trái ({Hero().X - x0:F2} m)", Hero().X < x0 - 1), 0.1));
        _steps.Add(("", () => { var p = Hud().PadCenter("flip"); Touch(1, p, true); Touch(1, p, false); }, 0.3));
        _steps.Add(("", () => { Check("ngón thứ hai lật được trang chiêu khi đang đi", Hud().Page == 1); x0 = Hero().X; }, 0.5));
        _steps.Add(("", () => Check("lật trang không làm dừng bước", Hero().X < x0 - 0.5), 0));
        _steps.Add(("", () => Touch(0, stick, false), 0.6));
        _steps.Add(("", () => { x0 = Hero().X; }, 0.5));
        _steps.Add(("", () => Check("nhả joystick thì dừng", Math.Abs(Hero().X - x0) < 0.05), 0));
        _steps.Add(("", () => Tap(Hud().PadCenter("flip")), 0.3));
        _steps.Add(("03-aim", () => { var p = Hud().PadCenter("skill3"); Touch(0, p, true); Drag(0, p + new Vector2(-70, -20)); }, 0.4));
        _steps.Add(("", () => { var p = Hud().PadCenter("skill3"); Touch(0, p + new Vector2(-70, -20), false); }, 0.4));
        _steps.Add(("", () => Check($"thả ra thì chiêu vào hồi ({string.Join(",", Hero().SkillCooldowns.Keys)})", Hero().SkillCooldowns.Any(c => c.Value > 0)), 0));
        _steps.Add(("04-cooldown", () => { }, 0.1));
        CombatEntity? mob = null;
        double hp = 0;
        _steps.Add(("", () =>
        {
            // Trong thành không có quái nên sang bãi luyện công. Boss có thể đứng cạnh nên cho nhân vật bất tử trong lúc thử.
            _main.Net.ActionTeleport(1, "ngoai_o_bien_kinh");
            Hero().Invulnerable = true;
            var near = _main.Net.Mobs.Values.Select(m => m.entity).Where(m => m is { IsAlive: true, Invulnerable: false })
                .OrderBy(m => double.Hypot(m.X - Hero().X, m.Z - Hero().Z)).FirstOrDefault();
            Check("có quái để thử nút Đánh", near != null);
            if (near != null) { Hero().X = near.X + 3; Hero().Z = near.Z; }
        }, 1.0));
        _steps.Add(("", () => Tap(Hud().PadCenter("attack")), 0.2));
        _steps.Add(("", () =>
        {
            if (_main.Net.Mobs.TryGetValue(_main.Net.LocalSession!.AutoAttackTargetMobId, out var m)) { mob = m.entity; hp = mob.CurrentHp; }
            Check($"nút Đánh tự chọn quái gần ({mob?.Name})", mob != null);
        }, 2.5));
        _steps.Add(("04b-attack", () => { if (mob != null) Check($"đánh thường gây sát thương ({hp:F0} → {mob.CurrentHp:F0})", mob.CurrentHp < hp); }, 0.1));
        _steps.Add(("", () => { _main.Net.ActionTeleport(1, "bien_kinh"); Hero().Invulnerable = false; }, 0.8));
        _steps.Add(("05-menu", () => Tap(Hud().PadCenter("menu")), 0.6));
        _steps.Add(("", () => { Check("chạm Menu mở cửa sổ menu", _main.Ui.Windows.IsOpen("touch_menu")); _main.Ui.Windows.CloseAll(); }, 0.3));
        _steps.Add(("", () =>
        {
            var inv = _main.Net.LocalSession!.Inventory;
            inv.Bag.Insert(0, new ItemInstance { ItemId = "eq_1336_diet_yen_dao", EnhanceLevel = 10 });
            Tap(Hud().PadCenter("bag"));
        }, 0.6));
        _steps.Add(("", () =>
        {
            var slot = _main.Ui.Windows.Get("inventory")!.FindChildren("*", "Control", true, false).OfType<ItemSlot>()
                .First(i => i.IsVisibleInTree() && i.TooltipProvider?.Invoke().Contains("Diệt Yên Đao") == true);
            Tap(slot.GetGlobalTransform() * (slot.Size / 2));
        }, 0.5));
        _steps.Add(("06-inventory", () => Check("chạm món đồ hiện bảng thông tin",
            GetTree().Root.FindChildren("*", "PanelContainer", true, false).OfType<TouchItemPanel>().Any(p => p.Visible)), 0.2));
        int n = 7;
        foreach (string id in new[] { "character", "skills", "quests", "mattich", "kinhmach", "map", "progression", "lichduyet", "activity", "guild", "lifeskill", "autoplay", "wiki", "settings", "pause" })
        {
            string name = $"{n++:00}-{id}";
            _steps.Add(("", () => { _main.Ui.Windows.CloseAll(); _main.Ui.Windows.Open(id); }, 0.5));
            _steps.Add((name, () =>
            {
                var w = _main.Ui.Windows.Get(id)!;
                var r = new Rect2(w.GlobalPosition, w.Size * w.Scale);
                Check($"{id} nằm gọn trong màn hình (co {w.Scale.X:F2})", GetViewport().GetVisibleRect().Grow(1).Encloses(r));
            }, 0.1));
        }
        _steps.Add(("", () => _main.Ui.Windows.CloseAll(), 0.2));
        _steps.Add(($"{n}-npc", () => _main.Hud.OpenNpcDialog("npc_tiem_duoc"), 0.8));
        _steps.Add(("", () => { if (_mobileFails > 0) GetTree().Quit(4); }, 0.1));
    }
}
