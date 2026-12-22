using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Gốc chung của hình khúc đàn (Nga My Tục Gia). Hình giữ suốt khúc đàn nhận nhịp thật do host báo (<see cref="Beat"/>, rồi
/// <see cref="Strike"/>), tự đo khoảng cách hai nhịp nên đúng cả khi khúc nhanh lên; bị ngắt thì tan ngay, đủ nhịp thì chạy đoạn kết.
/// </summary>
public abstract class SongPreset : GuPreset
{
    protected const int MaxVictims = 15;

    private readonly float _tail, _finale;
    private float _life = 1;
    private Func<float, float, float>? _ground;

    protected float Now { get; private set; }
    protected float BeatAt { get; private set; } = -99;
    protected int Beats { get; private set; }
    /// <summary>Giây giữa hai nhịp, đo từ nhịp thật.</summary>
    protected float Interval { get; private set; }
    protected float Reach { get; private set; }
    protected float EndAt { get; private set; } = float.PositiveInfinity;
    protected bool Finished { get; private set; }
    /// <summary>Chân các nạn nhân của nhịp mới nhất (toạ độ hiệu ứng).</summary>
    protected IReadOnlyList<Vector3> Victims { get; private set; } = Array.Empty<Vector3>();
    protected float StruckAt { get; private set; } = -99;

    /// <param name="tail">giây tan khi bị ngắt</param>
    /// <param name="finale">giây chạy đoạn kết khi đủ nhịp</param>
    protected SongPreset(float interval, float reach, float tail, float finale) { Interval = interval; Reach = reach; _tail = tail; _finale = finale; }

    public override float Life => _life;
    public override bool FadesItself => true;

    public override void SetReach(float radius) { Reach = radius; _ground = null; }

    public override void Beat()
    {
        if (Beats > 0) Interval = Math.Clamp(Now - BeatAt, 0.15f, 3f);
        BeatAt = Now;
        Beats++;
        OnBeat();
    }

    protected virtual void OnBeat() { }

    public override void Complete() => Finished = true;

    public override void EndEarly(float t)
    {
        EndAt = t;
        _life = t + (Finished ? _finale : _tail);
        OnEnd();
    }

    protected virtual void OnEnd() { }

    public override void Strike(IReadOnlyList<Vector3> victims)
    {
        if (!Root.IsInsideTree()) return;
        StruckAt = Now;
        int n = Math.Min(MaxVictims, victims.Count);
        var local = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            var p = Root.ToLocal(victims[i]);
            local[i] = p with { Y = Floor(p.X, p.Z) };
        }
        Victims = local;
    }

    protected sealed override void Draw(float t) { Now = t; Sing(t); }

    protected abstract void Sing(float t);

    /// <summary>Độ cao mặt đất trong toạ độ hiệu ứng (hiệu ứng đứng yên nên chỉ lấy mẫu một lần).</summary>
    protected float Floor(float x, float z) => (_ground ??= GroundNow(26, Reach + 2))(x, z);

    protected SolidBatch Drops(int capacity) => Solids(capacity, ElementMeshes.Drop, ClearDrop, "Drops");

    protected static void Bead(SolidBatch batch, Vector3 at, float size, float seed, float stretch = 1)
    {
        if (size > 0.002f) batch.Emit(new Transform3D(Basis.FromScale(new Vector3(size, size * stretch, size)), at), new Color(seed, 0.12f, 1, 0));
    }
}
