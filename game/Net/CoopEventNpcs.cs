using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Pha 7c: lựa chọn NPC sự kiện / đổi vật phẩm (EventNpcRules), vật phẩm sự kiện z1U và thưởng hạ boss thế giới zCw.
/// </summary>
public partial class CoopNetworkManager
{
    /// <summary>ui action "event_npc": a = lựa chọn NPC (số), b = mã unit NPC đang nói chuyện.</summary>
    internal string ActionEventNpc(PlayerSession s, string opt, string npcUnit)
    {
        string npcName = Content.NpcCatalog.FindNpc(npcUnit, null)?.Name ?? "";
        var env = BuildRepeatableEnv(s);
        env.State.EnterMatch(s.Progression.ActivityMatchId);
        RepeatableResult r = opt switch
        {
            "37" => EventNpcRules.UseToaYeuChung(env),
            "54" or "80" or "122" or "83" or "119" or "120" or "125" or "126" =>
                EventNpcRules.UpgradeGear(env, EventNpcRules.GearUpgradeFor(int.Parse(opt))!, Content.Items.ContainsKey, Content.GearCodeOf),
            "52" => NpcServiceRewards.ClaimDangVu(env, BranchIndex(s), Content.NpcCatalog.GetShopSlot(NpcServiceRewards.DangVuShopSlot)?.OutputItemId),
            "67" or "68" or "69" => UseDungeonRitual(s, env, opt, npcUnit),
            "53" => NpcServiceRewards.ExchangeQuanCongBai(env),
            "106" => NpcServiceRewards.ClaimGuildWelfare(env),
            "112" => NpcServiceRewards.BuyTinhKhac(env, BranchIndex(s), id => Content.Items.GetValueOrDefault(id)?.Name),
            "132" => NpcServiceRewards.ClaimYeuThap(env, id => s.Progression.KinhMachItemUses.GetValueOrDefault(id) > 0),
            "97" => ClaimTietHa(s, env),
            "100" => EventItemRules.ClaimDieuGiay(env),
            "101" => EventItemRules.Craft(env, 1),
            "102" => EventItemRules.Craft(env, 2),
            "103" => EventItemRules.ClaimKyYeuLuuBut(env, 1),
            "104" => EventItemRules.ClaimKyYeuLuuBut(env, 2),
            "108" => EventNpcRules.ToggleTuyetThe(env),
            "116" => EventNpcRules.HeroMedalGemBag(env, 1),
            "117" => EventNpcRules.HeroMedalGemBag(env, 2),
            "136" => EventNpcRules.Exchange(env, 316, 100, 458, 1),
            "137" => EventNpcRules.Exchange(env, 458, 1, 316, 100),
            "141" => EventNpcRules.DaTauNpcItem(env, npcName),
            _ => new RepeatableResult(false, new List<string> { "Lựa chọn chưa được hỗ trợ." }),
        };
        if (r.Ok) OnAudioEvent?.Invoke("gold");
        return r.Message;
    }

    private static int BranchIndex(PlayerSession s) => KinhMachCatalog.ResolveWc3SectIndex(s.Entity.SectId, s.Entity.Branch);

    /// <summary>z1U: Dưa Hấu, Diều Giấy, Kỷ Yếu, Lưu Bút.</summary>
    private string? TryUseEventItem(PlayerSession s, ItemDefinition def)
    {
        if (JassIndexOfItem(def.Id) is not (>= EventItemRules.DuaHau and <= EventItemRules.LuuBut) || JassIndexOfItem(def.Id) is not int j)
            return null;
        var env = BuildRepeatableEnv(s);
        env.State.EnterMatch(s.Progression.ActivityMatchId);
        var r = EventItemRules.Use(env, j);
        if (r == null) return null;
        if (r.Ok) s.Inventory.RemoveItem(def.Id, 1);
        return r.Message;
    }

    private static string WorldBossUnitOf(string mobId)
    {
        var parts = mobId.Split('_');
        return parts.Length >= 3 && parts[0] == "wb" ? parts[1] : "";
    }

    /// <summary>zCw: thưởng hạ boss thế giới — cả đội nhận danh vọng/bạc/hoạt bát, người hạ nhận bạc + đá, vật phẩm rơi tại chỗ.</summary>
    private void OnWorldBossKillRewards(PlayerSession killer, CombatEntity mob)
    {
        string unit = WorldBossUnitOf(mob.Id);
        if (Content.WorldBosses?.KillRewards.GetValueOrDefault(unit) is not { } rw) return;
        ApplyWorldBossReward(killer, mob, rw);
    }

    /// <summary>zC9 cho cả đội, phần người nhận (bạc, đá) và vật phẩm rơi tại chỗ boss.</summary>
    /// <param name="rollDrops">Tạo bảng rơi cho từng người, khi chính bảng đó có phần ngẫu nhiên; bỏ trống thì dùng <paramref name="rw"/>.</param>
    private void ApplyWorldBossReward(PlayerSession killer, CombatEntity mob, WorldBossKillReward rw, Func<WorldBossKillReward>? rollDrops = null)
    {

        if (rw.Party is { } party)
            foreach (var p in Sessions.Values)
            {
                var env = BuildRepeatableEnv(p);
                env.GiveDanhVong(party.DanhVong);
                env.GiveBac(party.Silver);
                env.GiveHoatBat(party.HoatBat);
                SendSystemMsgToPeer(p.PeerId, $"Phần thưởng đánh bại {mob.Name}: {party.DanhVong} danh vọng, {party.Silver} bạc");
            }

        BuildRepeatableEnv(killer).GiveBac(rw.KillerSilver);
        // Mỗi người tung riêng; phù Tuyệt Thế chỉ đổi vũ khí của người đang dùng phù.
        foreach (var p in LootRecipients(killer, mob))
        {
            var env = BuildRepeatableEnv(p);
            env.State.EnterMatch(p.Progression.ActivityMatchId);
            int b2 = KinhMachCatalog.ResolveWc3SectIndex(p.Entity.SectId, p.Entity.Branch);
            var drops = WorldBossRewards.Roll(rollDrops?.Invoke() ?? rw, _rng, () => EventNpcRules.RollTuyetThe(env.State, b2, _rng));
            foreach (var (slot, qty) in drops.Stones)
            {
                EventItemRules.GiveStone(env, slot, qty);
                SendSystemMsgToPeer(p.PeerId, $"Nhận được {qty} {(slot == 1 ? "Mảnh Thiên Thạch" : slot == 2 ? "Thiên Thạch" : "Thiên Thạch Tinh Thạch")}!");
            }

            int k = 0;
            foreach (int jass in drops.Items)
            {
                string? id = ResolveJassItem(jass);
                if (id == null) { GD.Print($"[WORLDBOSS] thiếu vật phẩm JASS {jass}"); continue; }
                DropForEach(new[] { p }, killer.ZoneId, id, 1, mob.X + Math.Cos(k * 2.1) * 1.5, mob.Z + Math.Sin(k * 2.1) * 1.5);
                k++;
            }
        }
    }
}
