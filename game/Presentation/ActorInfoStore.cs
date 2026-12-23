using System.Collections.Generic;
using VLKT.Core;

namespace VLKT.Presentation;

/// <summary>Thông tin một thực thể thấy được, lấy từ snapshot mạng gần nhất. Kind: P người chơi, C đồng hành, M quái, L vật rơi.</summary>
public sealed record ActorInfo(string Key, string Kind, string Name, int Level, float Hp, float MaxHp, bool IsBoss, int ChuyenSinh, float X, float Z, string UnitTypeId, ElementType Element = ElementType.VoHe);

/// <summary>
/// Kho thông tin thực thể cho HUD (khung mục tiêu, khung đồng đội, minimap, thanh máu trên đầu).
/// Chỉ MainController ghi (qua Update/RemoveMissing khi nhận snapshot); phần còn lại chỉ đọc.
/// </summary>
public sealed class ActorInfoStore
{
    private readonly Dictionary<string, ActorInfo> _items = new();

    public IReadOnlyDictionary<string, ActorInfo> All => _items;

    public ActorInfo? Get(string key) => _items.GetValueOrDefault(key);

    public void Update(ActorInfo info) => _items[info.Key] = info;

    public void RemoveMissing(HashSet<string> seen)
    {
        foreach (var k in new List<string>(_items.Keys))
            if (!seen.Contains(k)) _items.Remove(k);
    }

    public void Clear() => _items.Clear();
}
