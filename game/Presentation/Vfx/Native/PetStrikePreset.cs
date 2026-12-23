using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Một người trúng đòn thú: vị trí chân (toạ độ thế giới) và độ cao ngực (mét).</summary>
public readonly record struct PetVictim(Vector3 Feet, float Chest);

/// <summary>Một đợt của đòn thú: chỗ con thú, chiều cao, hướng đánh, số thứ tự đòn (để đổi bên), đợt thứ mấy, và những người trúng.</summary>
public sealed record PetBlow(Vector3 Pet, float PetHeight, Vector3 Facing, int Turn, int Wave, IReadOnlyList<PetVictim> Victims)
{
    public static readonly PetBlow None = new(Vector3.Zero, 2f, Vector3.Right, 0, 0, Array.Empty<PetVictim>());
}

/// <summary>
/// Hình một đợt đòn của thú triệu hồi, đặt tại tâm đòn. Ngắn (dư âm dưới nửa giây) vì thú đánh liên tục; đòn hiện trên đúng người trúng.
/// </summary>
public abstract class PetStrikePreset : GuPreset
{
    protected const int MaxVictims = 8;
    public PetBlow Blow { get; set; } = PetBlow.None;

    /// <summary>Bán kính đòn (mét), lấy từ dữ liệu đòn của thú; đòn của boss chỉ trúng một người nên thu về quanh người đó.</summary>
    protected float Radius { get; private set; }
    /// <summary>Đòn chỉ trúng một người (boss đánh thường): hình gom quanh người trúng.</summary>
    protected bool Focused { get; private set; }
    /// <summary>Đòn to theo thân con thú (1 = thú cao chừng 2,4 m).</summary>
    protected float Bulk => Math.Clamp(Blow.PetHeight / 2.4f, 1f, 1.8f);
    private Func<float, float, float>? _ground;
    private readonly List<PetVictim> _local = new();
    private bool _ready;

    protected PetStrikePreset(float radius) => Radius = radius;

    protected static float WaveRadius(string unit) =>
        CuongThiAttacks.ByUnit.TryGetValue(unit, out var v) && v.Length > 0 ? (float)(v[0].RadiusWc3 / 64.0) : 0;

    public void FocusOn(float reach) { Radius = reach; Focused = true; }

    /// <summary>Đòn chạy thẳng: từ chân thú đi hết tầm; đòn một người thì chỉ quanh người đó.</summary>
    protected Vector3 LineFrom(float length, out float run)
    {
        run = Focused ? Radius * 2 : length;
        return Focused ? -Radial(Heading, 0, Radius) : PetAt;
    }

    protected float Ground(float x, float z) => _ground!(x, z);
    /// <summary>Người trúng theo toạ độ hiệu ứng (gốc = tâm đòn).</summary>
    protected IReadOnlyList<PetVictim> Victims => _local;
    /// <summary>Chỗ con thú theo toạ độ hiệu ứng.</summary>
    protected Vector3 PetAt { get; private set; }
    /// <summary>Góc của hướng đánh (rad, quanh trục đứng, theo <see cref="GuPreset.Radial"/>).</summary>
    protected float Heading { get; private set; }
    protected int Side => Blow.Turn % 2 == 0 ? 1 : -1;

    protected sealed override void Draw(float t)
    {
        if (!_ready)
        {
            _ready = true;
            _ground = GroundNow(10, Math.Max(2f, Radius));
            int max = Budget.Detail < 0.5f ? MaxVictims / 2 : MaxVictims;
            for (int i = 0; i < Blow.Victims.Count && i < max; i++) _local.Add(new PetVictim(Root.ToLocal(Blow.Victims[i].Feet), Blow.Victims[i].Chest));
            PetAt = Root.ToLocal(Blow.Pet);
            Heading = MathF.Atan2(Blow.Facing.Z, Blow.Facing.X);
            Begin();
        }
        DrawBlow(t);
    }

    /// <summary>Lô vệt chém bám quỹ đạo vũ khí (xem <see cref="SlashTrail"/>).</summary>
    protected SolidBatch Slashes(int capacity, SlashLook look, string name = "Slashes")
    {
        var s = Shaded(capacity, SongMeshes.Arc, SlashTrail.Shader, name, 2);
        SlashTrail.Paint(s, look);
        return s;
    }

    /// <summary>Gọi một lần khi đã biết mặt đất và người trúng.</summary>
    protected virtual void Begin() { }
    protected abstract void DrawBlow(float t);

    /// <summary>0 → 1 → 0: lên nhanh trong rise giây, hết ở cuối life.</summary>
    protected static float Pulse(float t, float rise, float life) => Smooth(t / rise) * (1 - Smooth((t - rise) / Math.Max(0.01f, life - rise)));
}
