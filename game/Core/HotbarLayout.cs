using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>
/// Gán kỹ năng vào ô phím tắt của thanh hành động (theo nhân vật). Mặc định mỗi ô giữ kỹ năng có Hotkey trùng tên ô;
/// người chơi kéo thả để đổi chỗ thì lưu thành ghi đè. Chỉ là tuỳ chỉnh giao diện nên lưu cục bộ, không đi qua mạng.
/// </summary>
public sealed class HotbarLayout
{
    /// <summary>Ô phím → mã kỹ năng ("" = ô trống cố ý).</summary>
    public Dictionary<string, string> Overrides { get; set; } = new();
    /// <summary>Loại bình đã chọn cho ô 1 và ô 2; rỗng = tự dùng loại mạnh nhất (<see cref="PotionSlotRules"/>).</summary>
    public string HpPotionId { get; set; } = "";
    public string MpPotionId { get; set; } = "";

    public string PotionId(bool hp) => hp ? HpPotionId : MpPotionId;
    public void ChoosePotion(bool hp, string itemId) { if (hp) HpPotionId = itemId; else MpPotionId = itemId; }

    /// <summary>Kỹ năng đang nằm ở ô <paramref name="slot"/>, hoặc null nếu trống.</summary>
    public string? Resolve(string slot, IEnumerable<SkillDefinition> branchSkills)
    {
        var skills = branchSkills.ToList();
        if (Overrides.TryGetValue(slot, out var id))
            return id.Length > 0 && skills.Any(s => s.Id == id) ? id : null;
        // Mặc định: kỹ năng có Hotkey trùng ô, trừ khi đã bị kéo sang ô khác
        var def = skills.FirstOrDefault(s => string.Equals(s.Hotkey, slot, StringComparison.OrdinalIgnoreCase));
        if (def == null) return null;
        return Overrides.Values.Contains(def.Id) ? null : def.Id;
    }

    /// <summary>Đặt kỹ năng vào một ô; kỹ năng cũ của ô đó chuyển sang ô nguồn của kỹ năng mới (đổi chỗ).</summary>
    public void Assign(string slot, string skillId, IReadOnlyCollection<SkillDefinition> branchSkills, IEnumerable<string> allSlots)
    {
        string? prevInSlot = Resolve(slot, branchSkills);
        string? fromSlot = allSlots.FirstOrDefault(s => Resolve(s, branchSkills) == skillId);
        Overrides[slot] = skillId;
        if (fromSlot != null && fromSlot != slot) Overrides[fromSlot] = prevInSlot ?? "";
    }

    public static HotbarLayout Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<HotbarLayout>(File.ReadAllText(path)) ?? new HotbarLayout();
        }
        catch (Exception ex) when (ex is JsonException or IOException) { }
        return new HotbarLayout();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this));
    }
}
