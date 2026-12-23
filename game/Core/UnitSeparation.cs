using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Va chạm giữa các unit như WC3 (unit không đứng chồng lên nhau): sau bước di chuyển, đẩy các quái đang chồng
/// vòng va chạm ra khỏi nhau. Quái–quái mỗi bên lùi một nửa phần chồng; quái chồng lên vật cản cố định
/// (anh hùng, quái bị trói/choáng, hình nhân) thì quái lùi trọn phần chồng. Mọi cú đẩy đi qua PathingMap
/// nên không đẩy quái vào tường. Lưới không gian ô <see cref="CellSize"/> m để tránh O(n²) với hàng nghìn quái.
/// </summary>
public static class UnitSeparation
{
    public const double CellSize = 2.0;
    /// <summary>Số vòng giải chồng mỗi tick; 2 vòng đủ để đám đông tản đều mà không giật.</summary>
    public const int Iterations = 2;

    private readonly struct Body
    {
        public readonly CombatEntity Entity;
        public readonly bool Movable;
        public Body(CombatEntity entity, bool movable) { Entity = entity; Movable = movable; }
    }

    /// <summary>
    /// Quái có được đẩy không: còn sống, không phải hình nhân, không bị hất/trói/choáng, có tốc chạy,
    /// và không đang khoá hoạt ảnh (vung đòn, ra chiêu) — unit WC3 đang đánh đứng vững, kẻ đến sau phải vòng qua.
    /// </summary>
    public static bool IsMovable(CombatEntity e) =>
        e.IsAlive && !e.IsStaticDummy && !e.Paused && !e.IsDisplaced && e.Buffs.CanMove && e.BaseStats.TocChay > 0
        && e.ActionLockTimer <= 0;

    /// <param name="mobs">Quái đang hoạt động (đã lọc theo tầm người chơi).</param>
    /// <param name="blockers">Vật cản không bị đẩy (anh hùng, hộ tống...).</param>
    public static void Resolve(IReadOnlyList<CombatEntity> mobs, IReadOnlyList<CombatEntity> blockers, PathingMap? pathing)
    {
        if (mobs.Count == 0) return;
        var bodies = new List<Body>(mobs.Count + blockers.Count);
        foreach (var m in mobs) if (m.IsAlive) bodies.Add(new Body(m, IsMovable(m)));
        foreach (var b in blockers) if (b.IsAlive) bodies.Add(new Body(b, false));

        for (int iter = 0; iter < Iterations; iter++)
        {
            var grid = BuildGrid(bodies);
            bool anyOverlap = false;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (!bodies[i].Movable) continue;
                anyOverlap |= PushOutOfNeighbours(bodies, grid, i, pathing);
            }
            if (!anyOverlap) break;
        }
    }

    private static Dictionary<(int, int), List<int>> BuildGrid(List<Body> bodies)
    {
        var grid = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < bodies.Count; i++)
        {
            var key = Cell(bodies[i].Entity.X, bodies[i].Entity.Z);
            if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>(4);
            list.Add(i);
        }
        return grid;
    }

    private static (int, int) Cell(double x, double z) => ((int)Math.Floor(x / CellSize), (int)Math.Floor(z / CellSize));

    /// <summary>Đẩy body i ra khỏi mọi body chồng lên nó ở 9 ô quanh; trả về true nếu có chồng.</summary>
    private static bool PushOutOfNeighbours(List<Body> bodies, Dictionary<(int, int), List<int>> grid, int i, PathingMap? pathing)
    {
        var a = bodies[i].Entity;
        var (cx, cz) = Cell(a.X, a.Z);
        double pushX = 0, pushZ = 0;
        bool overlap = false;
        for (int gx = cx - 1; gx <= cx + 1; gx++)
        for (int gz = cz - 1; gz <= cz + 1; gz++)
        {
            if (!grid.TryGetValue((gx, gz), out var list)) continue;
            foreach (int j in list)
            {
                if (j == i) continue;
                var b = bodies[j].Entity;
                double minDist = a.CollisionRadius + b.CollisionRadius;
                double dx = a.X - b.X, dz = a.Z - b.Z;
                double d2 = dx * dx + dz * dz;
                if (d2 >= minDist * minDist) continue;
                overlap = true;
                double d = Math.Sqrt(d2);
                if (d < 1e-4)
                {
                    // Trùng tâm: tách theo hướng cố định suy từ thứ tự để hai bên không cùng đi một hướng.
                    double ang = (i * 2.399963 + j * 0.7) % (2 * Math.PI);
                    dx = Math.Cos(ang); dz = Math.Sin(ang); d = 1.0;
                    double push = minDist * (bodies[j].Movable ? 0.5 : 1.0);
                    pushX += dx * push; pushZ += dz * push;
                    continue;
                }
                double share = bodies[j].Movable ? 0.5 : 1.0;
                double amount = (minDist - d) * share;
                pushX += dx / d * amount;
                pushZ += dz / d * amount;
            }
        }
        if (!overlap) return false;

        // Giới hạn một lần đẩy để không văng xa khi nhiều quái dồn cùng chỗ.
        double len = Math.Sqrt(pushX * pushX + pushZ * pushZ);
        double maxPush = a.CollisionRadius;
        if (len > maxPush) { pushX *= maxPush / len; pushZ *= maxPush / len; }
        double nx = a.X + pushX, nz = a.Z + pushZ;
        if (pathing != null)
        {
            if (!pathing.TryResolveStep(a.X, a.Z, nx, nz, PathingMap.DefaultActorRadius, out nx, out nz)) return true;
        }
        a.X = nx;
        a.Z = nz;
        return true;
    }
}
