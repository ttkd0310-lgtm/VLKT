using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>
/// Tàng Kiếm ải 5 (zXs nhánh n060, zK8): rút 5 Du Long Kiếm ra thứ tự ngũ hành ngẫu nhiên, rồi cắm vào 5 đài theo thứ tự đó.
/// Cắm đủ 5 lần thì Đại Trưởng Lão hết phong ấn, đúng hay sai đều tính.
/// </summary>
public sealed class SwordAltarRitual
{
    public const int Swords = 5;
    /// <summary>Mỗi lần cắm sai: công cơ bản × 1,3 (cộng dồn nhân) và Ab +0,1.</summary>
    public const double WrongAttackMult = 1.3, WrongDamageImmunity = 0.1;

    /// <summary>Đài kiếm n061..n065 → hệ 1..5 (Kim, Mộc, Thủy, Hỏa, Thổ), tâm theo toạ độ WC3.</summary>
    public static readonly (string UnitId, ElementType Element, double X, double Y)[] Altars =
    {
        ("n061", ElementType.Kim, 27904, 20224), ("n062", ElementType.Moc, 28928, 20224), ("n063", ElementType.Thuy, 29440, 18944),
        ("n064", ElementType.Hoa, 28928, 17664), ("n065", ElementType.Tho, 27904, 17664),
    };

    private readonly List<ElementType> _order = new();

    public IReadOnlyList<ElementType> Order => _order;
    public int Inserted { get; private set; }
    public int Wrong { get; private set; }
    public bool Released => Inserted == Swords;

    /// <summary>Phá một thanh kiếm: chọn ngẫu nhiên một hệ chưa ra. None (VoHe) nếu đã rút đủ.</summary>
    public ElementType Draw(Random rng)
    {
        var left = Altars.Select(a => a.Element).Where(e => !_order.Contains(e)).ToArray();
        if (left.Length == 0) return ElementType.VoHe;
        var e = left[rng.Next(left.Length)];
        _order.Add(e);
        return e;
    }

    /// <summary>Cắm kiếm vào một đài. Trả về đúng/sai; null nếu đã cắm đủ 5. Vị trí chưa rút kiếm luôn là sai (SLW = 0).</summary>
    public bool? Insert(ElementType altar)
    {
        if (Released) return null;
        bool ok = Inserted < _order.Count && _order[Inserted] == altar;
        Inserted++;
        if (!ok) Wrong++;
        return ok;
    }
}

/// <summary>Thư Viện Thạch Cổ ải 4 (xnhq, hvdy): chờ người chơi khởi động; mỗi 6 giây một Ngự Hồn Thạch, 15 lần; hơn 3 viên còn sống là thất bại.</summary>
public sealed class StoneFormation
{
    public const double IntervalSeconds = 6;
    public const int Waves = 15, MaxAlive = 3;

    public enum Step { None, Spawn, SpawnAndBoss }

    private double _timer;
    public bool Started { get; private set; }
    public int Spawned { get; private set; }

    public bool Start()
    {
        if (Started) return false;
        return Started = true;
    }

    public Step Tick(double dt)
    {
        if (!Started || Spawned >= Waves) return Step.None;
        _timer += dt;
        if (_timer < IntervalSeconds) return Step.None;
        _timer -= IntervalSeconds;
        Spawned++;
        return Spawned == Waves ? Step.SpawnAndBoss : Step.Spawn;
    }

    public static bool Failed(int aliveStones) => aliveStones > MaxAlive;
}

/// <summary>Sát lục chi khí (SzA) gọi Sát Lục Quỷ Đế ở Huyết Hồn Thạch (lajys). SzA tính theo nửa điểm: hiển thị = SzA / 2.</summary>
public static class SatLucRules
{
    public const int SummonCost = 600;            // = 300 đạo
    public const double BossLifetimeSeconds = 600;

    public static int GainFor(bool isBoss, bool isElite) => isBoss ? 6 : isElite ? 4 : 2;

    public static void OnKill(ProgressionState p, bool isBoss, bool isElite) =>
        p.SatLucChiKhi = (int)Math.Min(int.MaxValue, (long)p.SatLucChiKhi + GainFor(isBoss, isElite));

    public static bool TrySummon(ProgressionState p)
    {
        if (p.SatLucChiKhi < SummonCost) return false;
        p.SatLucChiKhi = 0;
        return true;
    }
}
