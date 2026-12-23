using System;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Các bước "ui-capture after sumon": chọn nhiệm vụ, đi nhanh tới bãi, gọi và hạ Tinh Anh, về trả nhiệm vụ.</summary>
public partial class UiCapture
{
    private void BuildSuMonSteps()
    {
        _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-sumon-" + Guid.NewGuid().ToString("N"));
        _steps.Add(("", () => _main.StartHostGame("sumon_ui", "HiepKhach", "thieu_lam", "tuc_gia", false), 5));
        RepeatableQuestState St() => _main.Net.LocalSession!.Progression.Repeatable;
        void Check(string what, bool ok) => GD.Print($"[SUMON] {what} {(ok ? "PASS" : "FAIL")}");
        double startX = 0, startZ = 0, reached = 0;
        double Moved() => double.Hypot(_main.Net.LocalSession!.Entity.X - startX, _main.Net.LocalSession!.Entity.Z - startZ);
        double Near(string unit) => _main.Net.Mobs.Values.Where(m => m.entity.UnitTypeId == unit)
            .Min(m => double.Hypot(m.entity.X - _main.Net.LocalSession!.Entity.X, m.entity.Z - _main.Net.LocalSession!.Entity.Z));
        void OpenPanel()
        {
            var win = (NpcDialogWindow)_main.Ui.Windows.Open("npc")!;
            win.SetNpc("", "[Chưởng Môn] Huyền Từ Phương Trượng", "n02L");
            win.OpenSuMon(_main.Net.LocalSession!);
        }

        _steps.Add(("offers", () =>
        {
            _main.Hud.NewHud?.HideTutorial();
            var s = _main.Net.LocalSession!;
            s.Entity.Level = 60;
            s.Entity.BaseStats.MaxHp += 10_000_000;   // nhân vật thử không có trang bị: không để bị quái hạ giữa chừng
            s.Entity.CurrentHp = s.Entity.GetEffectiveStats().MaxHp;
            St().TanThuStage = TanThuRules.FinalStage;
            St().SuMonPoints = 45;
            OpenPanel();
        }, 1.0));
        _steps.Add(("task", () =>
        {
            Check("offers=3", St().SuMonOffers.Count == 3);
            GD.Print($"[SUMON] offers {string.Join(" / ", St().SuMonOffers.Select(o => $"{o.Kind}:{o.UnitId}x{o.Count}"))}");
            St().SuMonOffers[0] = new SuMonOffer(SuMonKind.Sweep, 18, "", 40, 5);   // Cóc Độc: bãi gần điểm Xa Phu nên thử nhanh
            _main.Net.DoUiAction("su_mon_pick", "", "", 0);
            OpenPanel();
        }, 1.0));
        _steps.Add(("", () =>
        {
            _main.Ui.Windows.Close("npc");
            startX = _main.Net.LocalSession!.Entity.X; startZ = _main.Net.LocalSession!.Entity.Z;
            var r = _main.Net.DoUiAction("su_mon_go", "target");
            Check($"travel start ({r.Message})", r.Ok);
        }, 4));
        _steps.Add(("riding", () => { reached = Moved(); GD.Print($"[SUMON] stop moved={reached:F0} mob={Near(SuMonRules.TargetUnit(St())):F0}m"); }, 9));
        _steps.Add(("arrived", () =>
        {
            Check($"arrived mob={Near(SuMonRules.TargetUnit(St())):F0}m", Near(SuMonRules.TargetUnit(St())) < 15);
            St().SuMonRemaining = St().SuMonTotal / 2;
        }, 3));
        _steps.Add(("elite", () =>
        {
            var elite = _main.Net.Mobs.Values.Select(m => m.entity).FirstOrDefault(e => e.Id.StartsWith("smelite_"));
            Check($"elite {elite?.Name}", elite != null);
            if (elite == null) return;
            elite.CurrentHp = 1;
            _main.Net.SendAttackMob(elite.Id);
        }, 7));
        _steps.Add(("elite-down", () =>
        {
            Check($"elite counts ten (remaining {St().SuMonRemaining}/{St().SuMonTotal})", St().SuMonEliteDone && St().SuMonRemaining <= St().SuMonTotal / 2 - 10);
            St().SuMonRemaining = 0;
        }, 0.6));
        _steps.Add(("", () =>
        {
            var s = _main.Net.LocalSession!;
            GD.Print($"[SUMON] alive={s.Entity.IsAlive}");
            var r = _main.Net.DoUiAction("su_mon_go", "master");
            Check($"return start ({r.Message})", r.Ok);
        }, 12));
        _steps.Add(("home", () =>
        {
            var e = _main.Net.LocalSession!.Entity;
            var m = _main.World.WorldSpawns!.Npcs.First(n => n.UnitId == "n02L");
            double d = double.Hypot(e.X - m.X / 64.0, e.Z + m.Y / 64.0);
            Check($"home master={d:F0}m", d < 8);
        }, 0.5));
        _steps.Add(("next-offers", () =>
        {
            var r = _main.Net.DoUiAction("shop_slot", "123");
            Check($"turn in points={St().SuMonPoints} offers={St().SuMonOffers.Count}", r.Ok && St().SuMonPoints == 45 + SuMonRules.EarnRate && St().SuMonOffers.Count == 3);
            OpenPanel();
        }, 1.0));
    }
}
