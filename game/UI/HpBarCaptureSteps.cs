using System;
using System.Collections.Generic;

namespace VLKT.UI;

/// <summary>
/// Kịch bản chụp kiểm tra thanh máu ("ui-capture hpbars"): dựng hình nộm, ép máu người chơi / quái / boss
/// về các mức cố định rồi chụp ở các mốc thời gian sau đòn đánh và sau khi hồi máu.
/// Chạy: Godot --path game -- ui-capture hpbars
/// </summary>
public static class HpBarCaptureSteps
{
    public static void Append(List<(string name, Action setup, double wait)> steps, MainController main)
    {
        void Mob(string id, double ratio)
        {
            if (main.Net.Mobs.TryGetValue(id, out var m)) m.entity.CurrentHp = m.entity.GetEffectiveStats().MaxHp * ratio;
        }
        void Player(double ratio)
        {
            if (main.Net.Sessions.TryGetValue(1, out var s)) s.Entity.CurrentHp = s.Entity.GetEffectiveStats().MaxHp * ratio;
        }
        void Set(double player, double mob, double boss) { Player(player); Mob("dummy_0", mob); Mob("dummy_2", mob * 0.9); Mob("dummy_3", boss); }

        steps.Add(("", () => main.StartHostGame("capture", "HiepKhach", "thieu_lam", "tuc_gia"), 7));
        steps.Add(("", () =>
        {
            main.Net.SendChatOrCommand("/dummies");
            if (main.Net.Mobs.TryGetValue("dummy_3", out var b)) b.entity.IsBoss = true;
        }, 1.0));
        steps.Add(("", () => { Set(0.92, 0.85, 0.9); main.SelectActor("M_dummy_3"); }, 1.2));
        steps.Add(("hp-a-idle", () => { }, 0.1));
        steps.Add(("", () => Set(0.45, 0.5, 0.55), 0.05));
        steps.Add(("hp-b-hit-005s", () => { }, 0.0));
        steps.Add(("hp-c-hit-040s", () => { }, 0.3));
        steps.Add(("hp-d-hit-120s", () => { }, 0.8));
        // Dồn đòn nhỏ liên tục 1.5 giây: vệt phải rút dần chứ không đông cứng
        double p = 0.45, m = 0.5, bo = 0.55;
        for (int i = 0; i < 15; i++)
        {
            p -= 0.015; m -= 0.02; bo -= 0.012;
            double pp = p, mm = m, bb = bo;
            steps.Add(("", () => Set(pp, mm, bb), 0.1));
        }
        steps.Add(("hp-e-burst", () => { }, 0.0));
        steps.Add(("", () => Set(0.14, 0.12, 0.2), 1.6));
        steps.Add(("hp-f-low", () => { }, 0.0));
        steps.Add(("", () => Set(0.6, 0.12, 0.7), 0.15));
        steps.Add(("hp-g-heal-015s", () => { }, 0.0));
        // Debuff trên đầu người chơi: một khống chế ngắn (cam) và một độc dài (tím), thanh phải rút dần
        steps.Add(("", () =>
        {
            if (!main.Net.Sessions.TryGetValue(1, out var s)) return;
            s.Entity.CurrentMp = s.Entity.GetEffectiveStats().MaxMp * 0.4;
            // Không dùng choáng/tê liệt ở đây để nhân vật vẫn đứng yên bình thường; màu khống chế lấy theo Control
            s.Entity.Buffs.Apply(new VLKT.Core.BuffDefinition { Id = "cap_poison", Name = "Trúng độc", IsDebuff = true, Duration = 8 }, "capture");
            s.Entity.Buffs.Apply(new VLKT.Core.BuffDefinition { Id = "cap_ice", Name = "Hàn Dạ Tư Quân", IsDebuff = true, Duration = 6 }, "capture");
            s.Entity.Buffs.Apply(new VLKT.Core.BuffDefinition { Id = "cap_fire", Name = "Oanh Lôi Phù (thiêu đốt)", IsDebuff = true, Duration = 5 }, "capture");
            s.Entity.Buffs.Apply(new VLKT.Core.BuffDefinition { Id = "cap_root", Name = "Tê liệt", IsDebuff = true, Duration = 3, Control = VLKT.Core.ControlStatus.Root }, "capture");
        }, 0.3));
        steps.Add(("hp-h-debuff-start", () => { }, 0.0));
        steps.Add(("hp-i-debuff-2s", () => { }, 2.0));
    }
}
