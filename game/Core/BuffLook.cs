using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>
/// Kiểu hình của một buff / debuff trên người (hào quang, hạt bay, ấn dưới chân...). Mỗi kiểu có hình chuyển động riêng
/// để nhìn là biết loại hiệu ứng; trong cùng kiểu, <see cref="BuffLook.Seed"/> (băm từ Id buff) đổi sắc màu, chiều quay,
/// số hạt nên hai buff cùng loại vẫn khác nhau.
/// </summary>
public enum BuffMotif
{
    None,
    // Có lợi
    Power,      // tăng công / sát thương: lửa bốc quanh thân
    Guard,      // tăng phòng / giảm sát thương nhận: khiên vòm + ấn lục giác
    Swift,      // tốc chạy / tốc đánh / né: vệt gió quanh chân
    Vital,      // hồi máu, máu tối đa: đốm xanh lá bay lên
    Spirit,     // nội lực, hồi nội lực, hộ thể bằng nội lực: xoắn kép lam
    Precision,  // bạo kích / chính xác / xuyên phòng: bốn mũi sáng quay ngang ngực
    Immune,     // miễn / giải khống chế: vòng ấn vàng trắng ngang ngực
    Fortune,    // may mắn, kinh nghiệm, dược phẩm thường: lấp lánh vàng
    Toxin,      // tăng độc sát: khói độc xanh tím quanh tay
    Blessing,   // buff khác: vòng mảnh dưới chân + vài đốm
    // Bất lợi
    Stun,       // choáng: sao quay trên đầu
    Root,       // tê liệt / trói: ấn đất + gai mọc quanh chân
    Slow,       // làm chậm: băng vụn rơi + vòng sương dưới chân
    Seal,       // phong bế / điểm huyệt: ấn tím khoá trên đầu
    Confuse,    // hỗn loạn: đốm hồng chạy hình số 8 trên đầu
    Wounded,    // thọ thương: giọt máu rơi
    Knock,      // đánh ngã / đẩy lùi: chỉ loé lúc trúng
    Poison,     // trúng độc (DoT độc): bong bóng xanh bốc lên
    Burn,       // thiêu đốt: lửa đỏ cam phủ người
    Sunder,     // giảm phòng: mảnh khiên đỏ vỡ rơi
    Weaken,     // giảm công / giảm sát thương gây ra: mũi tên xám tím chúi xuống
    Curse,      // bất lợi khác: đốm tím sẫm quay chậm
}

public readonly record struct BuffLook(BuffMotif Motif, uint Seed, bool IsDebuff)
{
    /// <summary>Ngũ hành của chiêu sinh ra buff (như <c>Vfx.Element</c>); rỗng khi không rõ (dược phẩm, trang bị, buff của quái).</summary>
    public string Element { get; init; } = "";
    /// <summary>Ngoại lệ màu của chiêu (<see cref="VfxSpec.PaletteBase"/> / <see cref="VfxSpec.PaletteHighlight"/>).</summary>
    public Rgb? BaseOverride { get; init; }
    public Rgb? HighlightOverride { get; init; }
    /// <summary>Hình dùng đủ năm màu ngũ hành (<see cref="VfxSpec.FiveElements"/>).</summary>
    public bool FiveElements { get; init; }

    public bool Visible => Motif != BuffMotif.None;

    /// <summary>Thứ tự ưu tiên khi một người có nhiều buff (chỉ dựng vài hào quang cùng lúc): số lớn hơn hiện trước.</summary>
    public int Priority => Motif switch
    {
        BuffMotif.Stun => 100, BuffMotif.Seal => 90, BuffMotif.Root => 85, BuffMotif.Confuse => 80, BuffMotif.Slow => 70,
        BuffMotif.Burn => 65, BuffMotif.Poison => 60, BuffMotif.Wounded => 55, BuffMotif.Sunder => 50, BuffMotif.Weaken => 45,
        BuffMotif.Curse => 30, BuffMotif.Immune => 40, BuffMotif.Guard => 38, BuffMotif.Power => 36, BuffMotif.Precision => 34,
        BuffMotif.Swift => 32, BuffMotif.Spirit => 30, BuffMotif.Vital => 30, BuffMotif.Toxin => 28, BuffMotif.Fortune => 20,
        BuffMotif.Blessing => 10, _ => 0,
    };

    /// <summary>Có hào quang kéo dài (Knock chỉ loé lúc trúng).</summary>
    public bool HasAura => Visible && Motif != BuffMotif.Knock;
}

public static class BuffLooks
{
    /// <summary>Băm FNV-1a ổn định (không dùng string.GetHashCode vì đổi theo lần chạy).</summary>
    public static uint Hash(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) { h ^= c; h *= 16777619; }
        return h;
    }

    public static BuffLook For(BuffDefinition d, string element = "")
    {
        var motif = d.IsDebuff ? DebuffMotif(d) : BuffMotifOf(d);
        return new BuffLook(motif, Hash(d.Id), d.IsDebuff) { Element = element ?? "" };
    }

    private static BuffMotif DebuffMotif(BuffDefinition d)
    {
        var c = d.Control;
        if ((c & ControlStatus.Stun) != 0) return BuffMotif.Stun;
        if ((c & ControlStatus.Seal) != 0) return BuffMotif.Seal;
        if ((c & ControlStatus.Confuse) != 0) return BuffMotif.Confuse;
        if ((c & ControlStatus.Root) != 0) return BuffMotif.Root;
        if ((c & (ControlStatus.Knockdown | ControlStatus.Knockback)) != 0) return BuffMotif.Knock;
        if ((c & ControlStatus.Slow) != 0) return BuffMotif.Slow;
        if ((c & ControlStatus.Wounded) != 0) return BuffMotif.Wounded;
        if (d.TickRandomControls.Count > 0) return BuffMotif.Confuse;
        var words = Words(d.Name + " " + d.Id);
        bool dot = d.TickDamage > 0 || d.TickInterval > 0 && d.Modifiers.Count == 0;
        if (HasPhrase(words, "thieu", "dot") || HasPhrase(words, "dot", "chay") || HasPhrase(words, "boc", "chay") || words.Contains("burn") || words.Contains("fire"))
            return BuffMotif.Burn;
        if (dot && d.TickDamageKind == DamageKind.Poison || words.Contains("doc") || words.Contains("poison") || d.AuraPoisonFlat > 0) return BuffMotif.Poison;
        if (dot) return d.TickDamageKind == DamageKind.Internal ? BuffMotif.Curse : BuffMotif.Wounded;

        double def = 0, atk = 0, spd = 0;
        foreach (var m in d.Modifiers)
        {
            // Nhiều buff khai báo Value = 0 rồi điền theo cấp lúc chạy: chỉ xét loại chỉ số.
            double w = 1;
            switch (Group(m.Stat))
            {
                case BuffMotif.Guard: def += w; break;
                case BuffMotif.Power or BuffMotif.Precision: atk += w; break;
                case BuffMotif.Swift: spd += w; break;
            }
            if (m.Stat is StatKey.TakeExtraNgoaiPct or StatKey.TakeExtraNoiPct or StatKey.TakeExtraPoisonPct) def += w;
            if (m.Stat is StatKey.ReduceNgoaiDmgOutPct or StatKey.ReduceNoiDmgOutPct) atk += w;
        }
        foreach (var st in d.VictimStatPctMods.Select(m => m.Stat).Concat(d.ScaledMods.Select(m => m.Stat)))
        {
            switch (Group(st)) { case BuffMotif.Guard: def++; break; case BuffMotif.Power or BuffMotif.Precision: atk++; break; case BuffMotif.Swift: spd++; break; }
            if (st is StatKey.TakeExtraNgoaiPct or StatKey.TakeExtraNoiPct or StatKey.TakeExtraPoisonPct) def++;
            if (st is StatKey.ReduceNgoaiDmgOutPct or StatKey.ReduceNoiDmgOutPct) atk++;
        }
        if (spd > 0 && spd >= def && spd >= atk) return BuffMotif.Slow;
        if (def > 0 && def >= atk) return BuffMotif.Sunder;
        if (atk > 0) return BuffMotif.Weaken;
        return BuffMotif.Curse;
    }

    private static BuffMotif BuffMotifOf(BuffDefinition d)
    {
        if (d.Stealth) return BuffMotif.None;   // ẩn thân đã có hiệu ứng mờ người riêng
        if (d.ImmuneControls != ControlStatus.None || d.CleanseControls != ControlStatus.None || d.ControlImmuneWhileChanneling
            || d.NegateControls != ControlStatus.None || d.ControlCharges > 0)
            return BuffMotif.Immune;
        if (d.ManaShieldAbsorbBase > 0 || d.ManaShieldRatioBase > 0) return BuffMotif.Spirit;
        if (d.DamageNegateChancePct > 0 || d.DamageHalveChancePct > 0 || d.AttackedReflectGanCotScale > 0) return BuffMotif.Guard;

        var score = new Dictionary<BuffMotif, double>();
        void Add(BuffMotif m, double w) { if (m != BuffMotif.None) score[m] = score.GetValueOrDefault(m) + w; }
        foreach (var m in d.Modifiers) Add(Group(m.Stat), 1);
        foreach (var m in d.ScaledMods) Add(Group(m.Stat), 1);
        foreach (var m in d.VictimStatPctMods) Add(Group(m.Stat), 1);
        if (d.AttackerStunChance > 0 || d.DealtDamageReflectFlat > 0) Add(BuffMotif.Guard, 1);
        if (d.AttackedNoKhiChance > 0) Add(BuffMotif.Spirit, 1);
        foreach (var s in d.AllyAuraStats) Add(Group(s), 1);
        if (d.TickHeal > 0 || d.TickHealPctMaxHp > 0 || d.FullHealOnTick || d.AttackedHealChancePct > 0) Add(BuffMotif.Vital, 2);
        if (d.TickMpPctMaxMp > 0 || d.TickNoKhiGain > 0) Add(BuffMotif.Spirit, 2);
        if (d.AuraPoisonFlat > 0) Add(BuffMotif.Toxin, 2);
        if (d.TagDamageBonus != null || d.PetAttackBonusPct > 0) Add(BuffMotif.Power, 1);
        if (score.Count == 0)
        {
            var w = Words(d.Name + " " + d.Id);
            if (w.Contains("elixir") || w.Contains("duoc") || HasPhrase(w, "thien", "menh") || w.Contains("exp")) return BuffMotif.Fortune;
            return BuffMotif.Blessing;
        }
        // Hoà điểm: theo thứ tự khai báo (Power trước Guard...) để kết quả ổn định.
        return score.OrderByDescending(kv => kv.Value).ThenBy(kv => (int)kv.Key).First().Key;
    }

    /// <summary>Nhóm chỉ số → kiểu hình (dùng chung cho buff và debuff).</summary>
    public static BuffMotif Group(StatKey s) => s switch
    {
        StatKey.NgoaiCong or StatKey.NoiKich or StatKey.TangStNgoaiPct or StatKey.TangStNoiPct or StatKey.SucManh or StatKey.NoiCong
            or StatKey.DamageAmplificationPct or StatKey.AmDamagePct or StatKey.SectGearSkillBoost or StatKey.ProcDamageBonusPct
            or StatKey.NgoaiCongProcPct or StatKey.NoiCongProcPct or StatKey.NgoaiDmgPer150SucManhPct or StatKey.NoiDmgPer150NoiCongPct
            => BuffMotif.Power,
        StatKey.NgoaiPhong or StatKey.NoiPhong or StatKey.GiamStNgoaiPct or StatKey.GiamStNoiPct or StatKey.GiamStPhaiChiuPct
            or StatKey.MienDichPct or StatKey.HoaGiaiNguHanhPct or StatKey.TrietTieuNgoaiPct or StatKey.TrietTieuNoiPct
            or StatKey.PhongThuBaoKich or StatKey.PhongThuBaoKichPct or StatKey.GiamStBaoKichPct or StatKey.GanCot
            or StatKey.BlockChancePct or StatKey.BlockPct or StatKey.DamageTakenDivPct or StatKey.ReflectDamagePct
            or StatKey.KhangDocPct or StatKey.PoisonTakenReducePct or StatKey.KnockbackResistPct
            => BuffMotif.Guard,
        StatKey.TocChayPct or StatKey.TocDanhPct or StatKey.TocDanh or StatKey.TocChay or StatKey.NeTranh or StatKey.NeTranhPct
            or StatKey.ThanPhap or StatKey.TocDoXuatChieuPct or StatKey.DodgeCapBonus or StatKey.TrapSpeedPct
            or StatKey.DanceTimeReducePct or StatKey.SongTimeReducePct
            => BuffMotif.Swift,
        StatKey.MaxHp or StatKey.MaxHpPct or StatKey.HpRegenPer5s or StatKey.HpRegenPct or StatKey.HpPerGanCotBonus or StatKey.HieuLucThuocPct
            => BuffMotif.Vital,
        StatKey.MaxMp or StatKey.MaxMpPct or StatKey.MpRegenPct or StatKey.MpRegenPer5s
            => BuffMotif.Spirit,
        StatKey.BaoKich or StatKey.BaoKichPct or StatKey.StBaoKichPct or StatKey.BoQuaPhongThuBaoKichPct or StatKey.ChinhXac
            or StatKey.ChinhXacPct or StatKey.BoQuaNeTranhPct or StatKey.PhaDichPct or StatKey.VoCuPct or StatKey.CritCapBonus
            => BuffMotif.Precision,
        StatKey.SlowDurationReducePct or StatKey.RootDurationReducePct or StatKey.StunDurationReducePct or StatKey.SealDurationReducePct
            or StatKey.ConfuseDurationReducePct or StatKey.ControlDurationReducePct or StatKey.WoundRateReducePct or StatKey.SlowRateReducePct
            or StatKey.RootRateReducePct or StatKey.StunRateReducePct or StatKey.SealRateReducePct or StatKey.ConfuseRateReducePct
            or StatKey.ControlRateReducePct or StatKey.ControlImmunePct or StatKey.SlowImmunePct or StatKey.SealImmunePct
            or StatKey.ConfuseImmunePct or StatKey.WoundDurationReducePct
            => BuffMotif.Immune,
        StatKey.DocSat or StatKey.TiLeDocSatPct => BuffMotif.Toxin,
        StatKey.MayMan or StatKey.ExpBonusPct => BuffMotif.Fortune,
        _ => BuffMotif.None,
    };

    private static List<string> Words(string s)
        => Fold(s).Split(new[] { ' ', '_', '-', ':', '(', ')', ',', '.' }, StringSplitOptions.RemoveEmptyEntries).ToList();

    private static bool HasPhrase(List<string> w, string a, string b)
    {
        for (int i = 0; i + 1 < w.Count; i++) if (w[i] == a && w[i + 1] == b) return true;
        return false;
    }

    /// <summary>Bỏ dấu tiếng Việt, chữ thường (để dò tên buff: "Thiêu đốt" → "thieu dot").</summary>
    public static string Fold(string s)
    {
        var norm = s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(norm.Length);
        foreach (char c in norm)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c == 'đ' ? 'd' : c);
        }
        return sb.ToString();
    }
}

/// <summary>
/// Tra định nghĩa đầy đủ của buff theo Id (khai báo trong chiêu). Client chỉ nhận Id / tên / chỉ số của buff qua mạng,
/// nên cần bảng này để biết buff là khống chế gì, có sát thương theo nhịp không...
/// </summary>
public sealed class BuffCatalog
{
    private readonly Dictionary<string, BuffDefinition> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, VfxSpec> _vfxById = new(StringComparer.Ordinal);

    public BuffCatalog(IEnumerable<SkillDefinition> skills)
    {
        foreach (var sk in skills)
            foreach (var b in BuffIcons.FindBuffs(sk))
            {
                if (string.IsNullOrEmpty(b.Id)) continue;
                _byId.TryAdd(b.Id, b);
                // Buff dùng chung nhiều chiêu: lấy hình (ngũ hành, ngoại lệ màu) của chiêu đầu tiên có khai báo ngũ hành.
                if (sk.Vfx is { Element.Length: > 0 } vfx) _vfxById.TryAdd(b.Id, vfx);
            }
    }

    public BuffDefinition? Find(string id) => _byId.TryGetValue(id, out var d) ? d : null;

    /// <summary>Ngũ hành của chiêu sinh ra buff; rỗng khi buff không thuộc chiêu nào có ngũ hành.</summary>
    public string ElementOf(string id) => _vfxById.TryGetValue(id, out var v) ? v.Element : "";

    /// <summary>
    /// Kiểu hình của buff kèm màu của chiêu sinh ra nó. Buff đang ép một ngũ hành cho người mang (vd. đổi theo trận kỳ) thì vẽ
    /// đúng hành đó thay cho hành của chiêu và cho năm màu: <paramref name="currentElement"/> (host báo qua sự kiện buff) hoặc
    /// <see cref="BuffDefinition.OverrideElement"/> của bản buff thật.
    /// </summary>
    public BuffLook LookFor(BuffDefinition def, string currentElement = "")
    {
        _vfxById.TryGetValue(def.Id, out var v);
        string forced = currentElement is { Length: > 0 } ? currentElement : def.OverrideElement?.ToString() ?? "";
        return BuffLooks.For(def, forced.Length > 0 ? forced : v?.Element ?? "") with
        {
            BaseOverride = ParseHex(v?.PaletteBase), HighlightOverride = ParseHex(v?.PaletteHighlight),
            FiveElements = forced.Length == 0 && (v?.FiveElements ?? false),
        };
    }

    private static Rgb? ParseHex(string? hex)
        => hex is { Length: 6 } h && h.All(Uri.IsHexDigit) ? Rgb.FromHex(h) : null;

    /// <summary>Định nghĩa dùng để chọn hình: bản đầy đủ trong chiêu nếu có, không thì chính bản được gửi tới.</summary>
    public BuffDefinition Resolve(BuffDefinition seen)
    {
        if (Find(seen.Id) is not { } full) return seen;
        // Bản đầy đủ thiếu cờ bất lợi mà bản thật có (buff dựng lại trong code) → giữ cờ của bản thật.
        return full.IsDebuff == seen.IsDebuff ? full : seen;
    }

    /// <summary>Client chỉ biết Id (sự kiện buff trên quái): đoán từ Id khi không có trong chiêu nào.</summary>
    public BuffDefinition ResolveId(string id, string? name = null)
    {
        if (Find(id) is { } full) return full;
        string f = BuffLooks.Fold(id);
        var guess = new BuffDefinition { Id = id, Name = name ?? id, IsDebuff = true };
        if (f.StartsWith("stun")) guess.Control = ControlStatus.Stun;
        else if (f.Contains("slow")) guess.Control = ControlStatus.Slow;
        else if (f.Contains("root")) guess.Control = ControlStatus.Root;
        else if (f.Contains("seal") || f.Contains("silence")) guess.Control = ControlStatus.Seal;
        else if (f.Contains("confuse")) guess.Control = ControlStatus.Confuse;
        else if (f.Contains("wound")) guess.Control = ControlStatus.Wounded;
        else if (f.Contains("knock")) guess.Control = ControlStatus.Knockdown;
        else if (f.StartsWith("dot") || f.Contains("poison")) 
        {
            guess.TickDamage = 1; guess.TickInterval = 1;
            // Độc của đòn đánh quái / thú cưng ("dot_...") không nằm trong danh mục chiêu; máy khách chỉ nhận mã nên đặt tên ở đây.
            if (f.StartsWith("dot")) { guess.IndependentInstances = true; guess.Name = name ?? "Trúng độc"; }
        }
        return guess;
    }
}
