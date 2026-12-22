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
            "54" => EventNpcRules.UpgradeGear(env, EventNpcRules.TuQuangViemDe, Content.Items.ContainsKey),
            "80" => EventNpcRules.UpgradeGear(env, EventNpcRules.LongDang, Content.Items.ContainsKey),
            "122" => EventNpcRules.UpgradeGear(env, EventNpcRules.PhungVu, Content.Items.ContainsKey),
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
        return r.Message;
    }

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
    private void ApplyWorldBossReward(PlayerSession killer, CombatEntity mob, WorldBossKillReward rw)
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

        var kenv = BuildRepeatableEnv(killer);
        kenv.State.EnterMatch(killer.Progression.ActivityMatchId);
        kenv.GiveBac(rw.KillerSilver);
        int b2 = KinhMachCatalog.ResolveWc3SectIndex(killer.Entity.SectId, killer.Entity.Branch);
        var drops = WorldBossRewards.Roll(rw, _rng, () => EventNpcRules.RollTuyetThe(kenv.State, b2, _rng));
        foreach (var (slot, qty) in drops.Stones)
        {
            EventItemRules.GiveStone(kenv, slot, qty);
            SendSystemMsgToPeer(killer.PeerId, $"Nhận được {qty} {(slot == 1 ? "Mảnh Thiên Thạch" : slot == 2 ? "Thiên Thạch" : "Thiên Thạch Tinh Thạch")}!");
        }

        int k = 0;
        foreach (int jass in drops.Items)
        {
            string? id = ResolveJassItem(jass);
            if (id == null) { GD.Print($"[WORLDBOSS] thiếu vật phẩm JASS {jass}"); continue; }
            var def = Content.Items.GetValueOrDefault(id);
            var loot = new GroundLoot
            {
                ZoneId = killer.ZoneId, ItemId = id, Quantity = 1, DisplayName = def?.Name ?? id,
                Rarity = def?.Rarity ?? ItemRarity.Green,
                X = mob.X + Math.Cos(k * 2.1) * 1.5, Z = mob.Z + Math.Sin(k * 2.1) * 1.5
            };
            GroundLoots[loot.LootId] = loot;
            k++;
        }
    }
}
