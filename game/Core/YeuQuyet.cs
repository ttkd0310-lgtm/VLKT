using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một yếu quyết của nhánh: chỉ số 1..12 (ô kỹ năng = Index + 1), qd = QdBase + c2 × QdPer, qo = QoBase + c2 × QoPer.</summary>
public sealed record YeuQuyetRow(int Index, string Name, string Desc, string CaoCapDesc, int QdBase, int QdPer, int QoBase, int QoPer)
{
    public int SkillSlot => Index + 1;
}

/// <summary>
/// Hiệu lực yếu quyết đang khảm theo ô kỹ năng (map gốc: W9 / uO là cờ, qd / qo là giá trị, khóa theo ô 1..14).
/// W9 bật khi yếu quyết của ô đó được khảm vào mật tịch; uO thêm khi yếu quyết đó là Cao Cấp.
/// </summary>
/// <summary>Hiệu lực lúc khảm một yếu quyết: Stat += giá trị × Scale, hoặc (CooldownSkillSlot > 0) giãn cách ô đó = CooldownBase − giá trị.</summary>
public sealed record YeuQuyetEquip(int Slot, bool CaoCap, StatKey Stat, double Scale)
{
    public int CooldownSkillSlot { get; init; }
    public double CooldownBase { get; init; }
    /// <summary>Giới hạn ô Tụ Khí / Nộ Khí cộng thêm giá trị (TLVT Thất Bảo Chiếu Quyết: Sne &lt; 10 + qd).</summary>
    public bool MaxNoKhi { get; init; }
    public static YeuQuyetEquip Cooldown(int slot, bool caoCap, int skillSlot, double baseSeconds) =>
        new(slot, caoCap, default, 0) { CooldownSkillSlot = skillSlot, CooldownBase = baseSeconds };
}

public sealed class MatTichMods
{
    public static readonly MatTichMods None = new();
    private readonly bool[] _w9 = new bool[16], _uo = new bool[16];
    private readonly int[] _qd = new int[16], _qo = new int[16];

    public bool W9(int slot) => slot is > 0 and < 16 && _w9[slot];
    public bool UO(int slot) => slot is > 0 and < 16 && _uo[slot];
    /// <summary>qd của ô (0 nếu chưa khảm).</summary>
    public int Qd(int slot) => slot is > 0 and < 16 ? _qd[slot] : 0;
    /// <summary>qo của ô (chỉ có khi yếu quyết Cao Cấp).</summary>
    public int Qo(int slot) => slot is > 0 and < 16 ? _qo[slot] : 0;

    private readonly List<StatModifier> _stats = new();
    private readonly Dictionary<int, double> _cooldowns = new();
    /// <summary>Chỉ số cộng thêm từ các yếu quyết đang khảm.</summary>
    public IReadOnlyList<StatModifier> Stats => _stats;
    /// <summary>Giãn cách mới của ô kỹ năng (BlzSetUnitAbilityCooldown lúc khảm), null nếu không đổi.</summary>
    public double? CooldownOf(int skillSlot) => _cooldowns.TryGetValue(skillSlot, out var c) ? c : null;
    public bool Any => _w9.Any(b => b);
    /// <summary>Ô tụ khí tối đa cộng thêm.</summary>
    public int NoKhiCapBonus { get; private set; }

    internal void AddEquip(YeuQuyetEquip e)
    {
        if (e.CaoCap ? !UO(e.Slot) : !W9(e.Slot)) return;
        int v = e.CaoCap ? Qo(e.Slot) : Qd(e.Slot);
        if (e.MaxNoKhi) NoKhiCapBonus += v;
        else if (e.CooldownSkillSlot > 0) _cooldowns[e.CooldownSkillSlot] = e.CooldownBase - v;
        else _stats.Add(new StatModifier($"yeu_quyet:{e.Slot}{(e.CaoCap ? "cc" : "")}", e.Stat, v * e.Scale));
    }

    private readonly Dictionary<string, double> _gates = new();
    /// <summary>Giá trị điều kiện ngoài mật tịch (MatTichModDef.Gate), 0 nếu không có.</summary>
    public double Gate(string name) => _gates.TryGetValue(name, out var v) ? v : 0;
    public bool HasGates => _gates.Count > 0;

    /// <summary>Bản có thêm các điều kiện Xg/XF/Nx15/Nx30 (giá trị 0 bị bỏ).</summary>
    public MatTichMods WithGates(IEnumerable<KeyValuePair<string, double>> gates)
    {
        var m = ReferenceEquals(this, None) ? new MatTichMods() : this;
        foreach (var (k, v) in gates)
            if (v != 0) m._gates[k] = v; else m._gates.Remove(k);
        return m;
    }

    internal void Set(int slot, bool caoCap, int qd, int qo)
    {
        _w9[slot] = true; _uo[slot] = caoCap; _qd[slot] = qd; _qo[slot] = caoCap ? qo : 0;
    }
}

public static class YeuQuyetRules
{
    public const int SlotCountMax = 5;
    /// <summary>Vật phẩm map 220: Yếu Quyết Tàn Quyển (mảnh nâng Cao Cấp).</summary>
    public const int TanQuyenMapItem = 220;

    // z_g applies one level and VsF(30) only to an existing, unfinished manual.
    public static bool UseTuChan(ProgressionState player, Inventory inventory, string itemId, out string message)
    {
        if (player.MatTichTier <= 0 || player.MatTichLevel <= 0)
        { message = "Bạn vẫn chưa nhận Mật Tịch!"; return false; }
        if (player.MatTichLevel >= 100)
        { message = "Mật Tịch đã đạt cấp độ tối đa!"; return false; }
        if (!inventory.TryConsume(itemId, 1))
        { message = "Không còn Tu Chân Yếu Quyết."; return false; }
        player.MatTichLevel++;
        player.MatTichPower += 30;
        message = $"Mật Tịch đã tăng lên cấp {player.MatTichLevel}. Lực chiến +30.";
        return true;
    }

    public static string UpgradeWithInventory(ProgressionState player, Inventory inventory, string piece, int index)
    {
        long Total() => inventory.Gold * RepeatableQuestConst.Fh + inventory.Silver;
        return Upgrade(player, bac => Total() >= bac, bac =>
        {
            long remaining = Total() - bac;
            inventory.Gold = remaining / RepeatableQuestConst.Fh;
            inventory.Silver = remaining % RepeatableQuestConst.Fh;
            return true;
        }, _ => inventory.CountOf(piece), n => inventory.TryConsume(piece, n), index);
    }

    public static YeuQuyetRow? Row(int b2, int index) =>
        YeuQuyetData.ByB2.TryGetValue(b2, out var rows) && index is >= 1 and <= 12 ? rows[index - 1] : null;

    /// <summary>c2 của z_z / z_L và số ô khảm của z_c: Cao Cấp = 5, Sơ Cấp = qV / 20.</summary>
    public static int Tier(ProgressionState p) => p.MatTichTier >= 2 ? SlotCountMax : p.MatTichTier > 0 ? Math.Clamp(p.MatTichLevel / 20, 0, SlotCountMax) : 0;

    public static bool Owns(ProgressionState p, int index) => p.Repeatable.YeuQuyet.Contains(index);
    public static bool IsCaoCap(ProgressionState p, int index) => p.YeuQuyetCaoCap.Contains(index);

    /// <summary>Ô mật tịch 1..5 (mảng 5 phần tử, 0 = trống).</summary>
    public static int[] Slots(ProgressionState p)
    {
        var s = new int[SlotCountMax];
        for (int i = 0; i < SlotCountMax && i < p.YeuQuyetSlots.Count; i++) s[i] = p.YeuQuyetSlots[i];
        return s;
    }

    public static bool IsEquipped(ProgressionState p, int index) => Slots(p).Contains(index);

    /// <summary>z_c: khảm vào ô trống đầu tiên trong số ô đang mở.</summary>
    public static string Equip(ProgressionState p, int index)
    {
        if (!Owns(p, index)) return "Chưa sở hữu yếu quyết này!";
        if (IsEquipped(p, index)) return "Yếu quyết đang được sử dụng!";
        int open = Tier(p);
        var s = Slots(p);
        for (int i = 0; i < open; i++)
        {
            if (s[i] != 0) continue;
            s[i] = index;
            p.YeuQuyetSlots = s.ToList();
            return "";
        }
        return open == 0 ? "Cần tu luyện Mật Tịch đạt cấp 20 để khảm yếu quyết!" : "Mật tịch không còn ô trống!";
    }

    /// <summary>Tháo yếu quyết khỏi mật tịch.</summary>
    public static string Unequip(ProgressionState p, int index)
    {
        var s = Slots(p);
        int i = Array.IndexOf(s, index);
        if (i < 0) return "Yếu quyết chưa được khảm!";
        s[i] = 0;
        p.YeuQuyetSlots = s.ToList();
        return "";
    }

    /// <summary>zs3a: giá (chỉ số + 1) × FZ bạc và (chỉ số + 1) Yếu Quyết Tàn Quyển, giảm một nửa theo yêu cầu người dùng (mảnh làm tròn lên); trả về (bạc, số mảnh).</summary>
    public static (long Bac, int Pieces) UpgradeCost(int index) => ((index + 1L) * RepeatableQuestConst.Fh * 5, (index + 2) / 2);

    /// <summary>zs3a theo đúng thứ tự kiểm tra: đủ bạc, sở hữu Mật Tịch Cao Cấp và yếu quyết chưa nâng, đã tháo khỏi mật tịch, đủ mảnh.</summary>
    public static string Upgrade(ProgressionState p, Func<long, bool> hasBac, Func<long, bool> spendBac, Func<int, int> pieceCount, Func<int, bool> spendPieces, int index)
    {
        var (bac, pieces) = UpgradeCost(index);
        if (!hasBac(bac)) return "Không đủ ngân lượng!";
        if (!Owns(p, index) || IsCaoCap(p, index) || p.MatTichTier < 2) return "Phải sở hữu mật tịch cao cấp và yếu quyết chưa nâng cấp!";
        if (IsEquipped(p, index)) return "Cần tách yếu quyết ra khỏi mật tịch!";
        if (pieceCount(pieces) < pieces || !spendPieces(pieces)) return "Không đủ Mảnh Yếu Quyết Cao Cấp!";
        spendBac(bac);
        p.YeuQuyetCaoCap.Add(index);
        return "";
    }

    /// <summary>Giá trị điều kiện ngoài mật tịch: Xg/XF của trang bị môn phái, Nx[15]/Nx[30] = cấp huyệt Bách Li / Tinh Minh.</summary>
    public static Dictionary<string, double> Gates(ProgressionState p, CombatStats st) => new()
    {
        ["Xg"] = st.SectGearSpecial,
        ["XF"] = st.SectGearSkillBoost,
        ["Nx15"] = p.Acupoints.GetValueOrDefault("nham_15"),
        ["Nx30"] = p.Acupoints.GetValueOrDefault("doc_15"),
    };

    /// <summary>z_H / z_z / z_L: hiệu lực các yếu quyết đang khảm (ô vượt số ô đang mở thì không tính).</summary>
    public static MatTichMods Compute(ProgressionState p, int b2)
    {
        int c2 = Tier(p);
        if (c2 <= 0) return MatTichMods.None;
        var m = new MatTichMods();
        var s = Slots(p);
        for (int i = 0; i < c2; i++)
        {
            if (s[i] == 0 || !Owns(p, s[i]) || Row(b2, s[i]) is not { } r) continue;
            m.Set(r.SkillSlot, IsCaoCap(p, s[i]), r.QdBase + c2 * r.QdPer, r.QoBase + c2 * r.QoPer);
        }
        if (YeuQuyetData.EquipByB2.TryGetValue(b2, out var eq))
            foreach (var e in eq) m.AddEquip(e);
        return m;
    }
}
