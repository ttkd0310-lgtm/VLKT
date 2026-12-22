using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

// Tích hợp Dã Tẩu / Sư Môn / Tân Thủ (port JASS) vào phiên chơi — logic thuần nằm ở Core/RepeatableQuests.cs.
public partial class CoopNetworkManager
{
    private Dictionary<int, string>? _jassItemRuntimeIds;

    /// <summary>Chỉ số vật phẩm JASS → id runtime (Links của sandbox); trang bị nhóm 51/80 nếu đã có dữ liệu map_equip_N.</summary>
    internal string? ResolveJassItem(int index)
    {
        _jassItemRuntimeIds ??= (Content.Sandbox?.Links ?? Array.Empty<MapItemLink>())
            .Where(l => l.RuntimeId != null).ToDictionary(l => l.ItemId, l => l.RuntimeId!);
        if (_jassItemRuntimeIds.TryGetValue(index, out var id) && Content.Items.ContainsKey(id)) return id;
        string gear = $"map_equip_{index}";
        return Content.Items.ContainsKey(gear) ? gear : null;
    }

    private Dictionary<string, int>? _runtimeToJassItem;

    /// <summary>Id runtime → chỉ số vật phẩm JASS (ngược với ResolveJassItem).</summary>
    internal int? JassIndexOfItem(string runtimeId)
    {
        _runtimeToJassItem ??= (Content.Sandbox?.Links ?? Array.Empty<MapItemLink>())
            .Where(l => l.RuntimeId != null).GroupBy(l => l.RuntimeId!).ToDictionary(g => g.Key, g => g.First().ItemId);
        return _runtimeToJassItem.TryGetValue(runtimeId, out int j) ? j : null;
    }

    internal string ActionCoMauFeed(PlayerSession s, string csv)
    {
        if (!CoMauRules.HasCoMau(s.Entity, Content.Skills)) return "Chỉ Ngũ Độc Cổ Sư mới nuôi Cổ Mẫu.";
        var ids = csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return CoMauRules.FeedMany(s.Progression.CoMau, ids, JassIndexOfItem, id => s.Inventory.RemoveItem(id, 1),
            CoMauRules.KeepLossChancePct(s.Entity), _rng);
    }

    internal string JassUnitName(string unitId)
    {
        if (Content.Sandbox?.Units.TryGetValue(unitId, out var u) == true && !string.IsNullOrWhiteSpace(u.Name)) return u.Name;
        return Content.Mobs.Values.FirstOrDefault(m => m.RawUnitId == unitId)?.Name ?? unitId;
    }

    internal RepeatableQuestEnv BuildRepeatableEnv(PlayerSession s) => new()
    {
        Prog = s.Progression,
        Inv = s.Inventory,
        Hero = s.Entity,
        Rng = Random.Shared,
        ResolveItem = ResolveJassItem,
        IsStackable = id => !Content.Items.TryGetValue(id, out var d) || d.Slot == EquipSlot.None,
        UnitName = JassUnitName,
        PartySuMonTargets = PartySuMonTargets(s),
        SuMonBossPresent = SuMonBossPresent,
    };

    /// <summary>Slot cửa hàng NPC 36/37/38 (Dã Tẩu) và 123/124/125 (Sư Môn).</summary>
    public string ActionRepeatableQuest(long peerId, int slotId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        var env = BuildRepeatableEnv(s);
        var res = slotId switch
        {
            36 => DaTauRules.Talk(env),
            37 => DaTauRules.Cancel(env),
            38 => DaTauRules.ClaimMilestone(env),
            123 => SuMonRules.Talk(env),
            124 => SuMonRules.Cancel(env),
            125 => SuMonRules.ClaimMilestone(env),
            _ => env.Done(false),
        };
        if (res.Ok)
        {
            RefreshEntityModifiers(s);
            OnAudioEvent?.Invoke("quest_complete");
        }
        return res.Message;
    }

    /// <summary>Mục NPC 133 (z_Q): Nhiệm vụ Bang Hội.</summary>
    internal string ActionGuildQuest(PlayerSession s)
    {
        var res = GuildQuestRules.Talk(BuildRepeatableEnv(s));
        if (res.Ok) RefreshEntityModifiers(s);
        return res.Message;
    }

    /// <summary>Mở hội thoại với NPC: tiến chuỗi Tân Thủ nếu NPC đúng bước hiện tại.</summary>
    public string ActionNpcTalk(long peerId, string unitId)
    {
        if (!Sessions.TryGetValue(peerId, out var s) || string.IsNullOrWhiteSpace(unitId)) return "";
        var res = StoryTalk(s, unitId);   // z_y: mọi chuỗi cốt truyện, kể cả Tân Thủ (chuỗi 15)
        if (res == null) return "";
        if (res.Ok) { RefreshEntityModifiers(s); OnAudioEvent?.Invoke("quest_new"); }
        return res.Message;
    }

    /// <summary>Bỏ qua chuỗi Tân Thủ (người chơi lại): hoàn tất mọi bước còn lại và nhận đủ phần thưởng.</summary>
    public string ActionTanThuSkip(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        var env = BuildRepeatableEnv(s);
        int levelBefore = s.Entity.Level;
        var res = TanThuRules.SkipAll(env);
        if (s.Entity.Level > levelBefore || res.Ok)
        {
            RefreshEntityModifiers(s);
            OnAudioEvent?.Invoke(s.Entity.Level > levelBefore ? "levelup" : "quest_complete");
        }
        return res.Message;
    }

    /// <summary>Ghi nhận kết liễu quái cho Sư Môn và bước thí luyện Tân Thủ.</summary>
    private void RecordRepeatableKill(PlayerSession killer, CombatEntity mob)
    {
        var env = BuildRepeatableEnv(killer);
        RecordSuMonKill(killer, mob);
        string? gq = GuildQuestRules.OnKill(env.State, mob.UnitTypeId);
        if (gq != null) SendSystemMsgToPeer(killer.PeerId, gq);
        StoryKill(killer, mob);   // zfw / zfx
    }
}
