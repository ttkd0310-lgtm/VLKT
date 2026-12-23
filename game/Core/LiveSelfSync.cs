using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Trạng thái "sống" của chính người chơi cho client: hồi chiêu, buff, máu/nội lực (HUD đọc từ phiên gương).</summary>
public sealed class LiveSelfDto
{
    public Dictionary<string, double> Cooldowns { get; set; } = new();
    /// <summary>Giãn cách dược phẩm còn lại (giây), dùng chung cho mọi cấp thuốc cùng loại.</summary>
    public double HpPotionCooldown { get; set; }
    public double MpPotionCooldown { get; set; }
    public List<LiveBuffDto> Buffs { get; set; } = new();
    public double Hp { get; set; }
    public double Mp { get; set; }
    public int NoKhi { get; set; }
    // Giá trị đổi liên tục khi đánh quái: đi theo trạng thái sống thay vì đẩy lại cả file nhân vật.
    public int Level { get; set; }
    public long Exp { get; set; }
    public long Silver { get; set; }
    public long Gold { get; set; }
    /// <summary>Tốc độ chạy hiệu lực (đơn vị WC3) và có đi được không: máy khách dùng để dự đoán di chuyển.</summary>
    public double MoveSpeed { get; set; }
    public bool CanMove { get; set; } = true;
    /// <summary>Việc đang làm có thanh tiến độ (thu thập, mở rương): nhãn rỗng = không làm gì.</summary>
    public string WorkLabel { get; set; } = "";
    /// <summary>Trạng thái phụ bản đang chạy (JSON), vài lần mỗi giây; rỗng nếu lượt gửi này không kèm.</summary>
    public string DungeonJson { get; set; } = "";
    public double WorkTotal { get; set; }
    public double WorkRemaining { get; set; }
    /// <summary>Nơi cần tới của việc đang làm (x, z), để máy khách dựng cột sáng; null nếu không có.</summary>
    public double[]? Mark { get; set; }
    /// <summary>Sự kiện dọc đường gần đó (x, z), để vẽ dấu trên bản đồ nhỏ.</summary>
    public double[]? Event { get; set; }
    /// <summary>Thông tin chỉ host có mà Auto của máy khách cần (thú, bẫy, quái quanh mình). Null = host cũ không gửi.</summary>
    public LiveAutoDto? Auto { get; set; }
}

/// <summary>
/// Dữ liệu cho Auto ở máy khách: client không chạy mô phỏng nên không tự biết thú triệu hồi, buff trên thú,
/// số bẫy đang đặt, quái đang đánh ai, buff/ngũ hành của quái. Thiếu mấy thứ này Auto gọi lại thú/buff thú liên tục,
/// bỏ chiêu cần thú và tranh quái của người khác.
/// </summary>
public sealed class LiveAutoDto
{
    public List<string> PetKinds { get; set; } = new();
    public List<LiveAutoBuffDto> PetBuffs { get; set; } = new();
    public Dictionary<string, int> TrapCounts { get; set; } = new();
    /// <summary>Quái sống gần người chơi, khoá = mã thực thể (giống khoá "M_" bỏ tiền tố ở client).</summary>
    public Dictionary<string, LiveAutoMobDto> Mobs { get; set; } = new();
    /// <summary>Buff trên đồng đội (khoá = mã thực thể "player_..."), để phái hỗ trợ không buff lại người đã có.</summary>
    public Dictionary<string, List<LiveAutoBuffDto>> AllyBuffs { get; set; } = new();
}

public sealed class LiveAutoBuffDto
{
    public string Id { get; set; } = "";
    public double Remaining { get; set; }
    public bool IsDebuff { get; set; }
    public ControlStatus Control { get; set; }
}

public sealed class LiveAutoMobDto
{
    public string Target { get; set; } = "";
    public ElementType Element { get; set; }
    public List<LiveAutoBuffDto> Buffs { get; set; } = new();
}

public sealed class LiveBuffDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string IconPath { get; set; } = "";
    public bool IsDebuff { get; set; }
    public double Remaining { get; set; }
    public int Stacks { get; set; } = 1;
    public List<StatModifier> Modifiers { get; set; } = new();
}

/// <summary>Dựng / áp trạng thái sống host → phiên gương client (pha 9).</summary>
public static class LiveSelfSync
{
    /// <param name="iconOf">Host tra icon buff (BuffIcons) để client có icon đúng cả với khống chế / DoT mà client không có định nghĩa.</param>
    public static LiveSelfDto Build(CombatEntity e, Func<BuffDefinition, string?>? iconOf = null) => new()
    {
        Cooldowns = new Dictionary<string, double>(e.SkillCooldowns),
        HpPotionCooldown = e.Potions.HpCooldownRemaining, MpPotionCooldown = e.Potions.MpCooldownRemaining,
        Buffs = e.Buffs.ActiveBuffs.Select(b => new LiveBuffDto
        {
            Id = b.Def.Id, Name = b.Def.Name, IconPath = iconOf?.Invoke(b.Def) ?? b.Def.IconPath, IsDebuff = b.Def.IsDebuff, Remaining = b.Remaining, Stacks = b.Stacks,
            Modifiers = b.Def.Modifiers.ToList(),
        }).ToList(),
        Hp = e.CurrentHp, Mp = e.CurrentMp, NoKhi = e.NoKhi,
        Level = e.Level, Exp = e.Exp, Silver = e.Inventory?.Silver ?? 0, Gold = e.Inventory?.Gold ?? 0,
        MoveSpeed = e.GetEffectiveStats().EffectiveMoveSpeed,
        CanMove = e.Buffs.CanMove && !e.IsDisplaced && !e.IsChanneling && !e.IsDancing && e.AnimState != FerryRide.AnimState && e.AnimState != SwordFlight.AnimState,
    };

    /// <summary>Client: áp trạng thái sống lên thực thể gương (buff chỉ để hiển thị và tính chỉ số trong cửa sổ).</summary>
    public static void Apply(CombatEntity e, LiveSelfDto dto)
    {
        e.SkillCooldowns.Clear();
        foreach (var (k, v) in dto.Cooldowns) e.SkillCooldowns[k] = v;
        e.Potions.MirrorCooldowns(dto.HpPotionCooldown, dto.MpPotionCooldown);
        e.Buffs.Clear();
        foreach (var b in dto.Buffs)
        {
            var def = new BuffDefinition { Id = b.Id, Name = b.Name, IconPath = b.IconPath ?? "", IsDebuff = b.IsDebuff, Duration = b.Remaining, MaxStacks = Math.Max(1, b.Stacks) };
            def.Modifiers.AddRange(b.Modifiers);
            e.Buffs.Replace(def, e.Id);
            if (e.Buffs.ActiveBuffs.LastOrDefault() is { } inst) inst.Stacks = b.Stacks;
        }
        e.CurrentHp = dto.Hp;
        e.CurrentMp = dto.Mp;
        e.NoKhi = dto.NoKhi;
        if (dto.Level > 0) { e.Level = dto.Level; e.Exp = dto.Exp; }
        if (e.Inventory != null && dto.Level > 0) { e.Inventory.Silver = dto.Silver; e.Inventory.Gold = dto.Gold; }
    }

}
