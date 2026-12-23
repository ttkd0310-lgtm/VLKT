using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Trận pháp Kim: một vòng kiếm vàng rơi xuống cắm quanh mép vùng, chuôi loé sáng; bụi kim loại lấp lánh trong vùng.
/// Mỗi đợt sát thương, trên từng kẻ trúng: ba đường kiếm khí hình lưỡi liềm nối nhau chém chéo qua người (chỉ kiếm khí, không có kiếm thật đánh địch).
/// </summary>
public sealed class MetalFormationPreset : FormationPreset
{
    private const int Swords = 34, Glitter = 110, Slashes = 3, Ghosts = 3, HitSparks = 14, ShedSparks = 6, Dust = 22;
    private const float SlashGap = 0.09f, HitAt = 0.09f, StrikeSeconds = 0.8f;
    private const float DropSeconds = 0.2f, DropHeight = 6f, SwordHeight = 2.9f, SlashSeconds = 0.34f, SlashReach = 2.4f;
    private readonly NativePalette _p = NativePalette.Metal;
    private readonly SolidBatch _swords, _slashes;
    private readonly BillboardBatch _dust;
    private readonly SparkBatch _sparks;

    public MetalFormationPreset(float radius, float interval) : base(radius, interval, NativePalette.Metal.Light)
    {
        // Kiếm là ranh giới vùng: mức Thấp vẫn giữ đủ 18 thanh để đọc được mép.
        SwordCount = Math.Max(18, Budget.Count(Swords));
        _swords = AddSolids(SwordCount, ElementMeshes.Sword, SolidLook.GoldSword, "Swords");
        _slashes = AddShaded(MaxTargets * Slashes * Ghosts, ElementMeshes.Crescent, ElementShaders.Slash, "Slashes", 2);
        _dust = AddSmoke(Budget.Count(Dust) + MaxTargets, new Color(0.42f, 0.34f, 0.18f), new Color(0.75f, 0.55f, 0.2f));
        _sparks = AddSparks(Glitter + Swords * 4 + 12 * (HitSparks + Slashes * ShedSparks));
    }

    private int SwordCount { get; }

    protected override void Draw(float t, float env, int wave, float age, float surge)
    {
        _swords.Clear(); _slashes.Clear(); _dust.Clear(); _sparks.Clear();
        _dust.Material.SetShaderParameter(Interned.Name("clock"), t);
        _slashes.Material.SetShaderParameter(Interned.Name("clock"), t);
        if (env > 0.002f)
        {
            Ring(t, env, surge);
            Glint(t, env);
            for (int i = 0; i < Targets.Count; i++) Execute(i, Targets[i], StrikeAge, env);
            Haze(t, env);
        }
        _swords.Flush(); _slashes.Flush(); _dust.Flush(); _sparks.Flush();
    }

    private void Ring(float t, float env, float surge)
    {
        float fade = Smooth((Life - t) / FormationTimeline.FadeSeconds);
        for (int i = 0; i < SwordCount; i++)
        {
            var (a, r) = FormationTimeline.Perimeter(i, SwordCount, FenceRadius, Seed, 0.2f, FenceJitter);
            var rng = new VfxStream(Seed, 6000 + i);
            float land = 0.08f + 0.4f * rng.Next() + DropSeconds, since = t - land;
            float drop = Sat(-since / DropSeconds);
            if (drop >= 1) continue;
            float tilt = 0.1f + 0.12f * rng.Next(), shake = since > 0 ? MathF.Exp(-since * 7) * 0.12f : 0;
            tilt += MathF.Sin(t * 70 + i * 2.1f) * (shake + 0.035f * surge);
            // Ngả ra ngoài một chút, mặt lưỡi quay ngẫu nhiên; tan thì chìm lại xuống đất.
            var axis = new Vector3(MathF.Sin(a), 0, -MathF.Cos(a));
            float h = SwordHeight * (0.85f + 0.3f * rng.Next());
            var basis = new Basis(axis, tilt) * new Basis(Vector3.Up, rng.Next() * MathF.Tau);
            var p = OnGround(a, r, drop * DropHeight - 0.16f * h - (1 - fade) * h);
            float shine = 0.6f + 1.8f * surge + 2.5f * shake * 8 + 0.3f * MathF.Sin(t * 2.3f + i);
            _swords.Emit(new Transform3D(basis.Scaled(Vector3.One * h), p), new Color(rng.Next(), MathF.Max(0.1f, shine) * env, 1, 0));
            if (since is > 0 and < 0.35f)
                for (int k = 0; k < 4; k++)
                {
                    float b = rng.Next() * MathF.Tau, v = 1.5f + 2 * rng.Next();
                    var o = OnGround(a, r) + new Vector3(MathF.Cos(b) * since * v, 0.05f + 3f * since - 6 * since * since, MathF.Sin(b) * since * v);
                    _sparks.Emit(o, new Vector3(MathF.Cos(b), 1.5f - 6 * since, MathF.Sin(b)), 0.012f, 0.1f, _p.Spark, 1.4f * (1 - since / 0.35f));
                }
        }
    }

    /// <summary>Bụi kim: mỗi hạt đứng gần như yên và chớp ngắn khi "lật mặt".</summary>
    private void Glint(float t, float env)
    {
        int n = Budget.Count(Glitter);
        var rng = new VfxStream(Seed, 78);
        for (int i = 0; i < n; i++)
        {
            float a = rng.Next() * MathF.Tau + t * 0.05f, d = Radius * MathF.Sqrt(rng.Next()), h = 0.1f + 1.7f * rng.Next();
            float flash = MathF.Pow(0.5f + 0.5f * MathF.Sin(t * (2 + 3 * rng.Next()) + i * 1.9f), 10);
            var p = OnGround(a, d, h + 0.12f * MathF.Sin(t * 0.8f + i));
            _sparks.Emit(p, Vector3.Up, 0.014f, 0.05f, i % 4 == 0 ? _p.Core : _p.Edge, env * flash * 1.3f);
        }
    }

    /// <summary>Đòn vào một nạn nhân: ba đường kiếm khí chém chéo, tia lửa và bụi ở chân.</summary>
    private void Execute(int index, Vector3 target, float age, float env)
    {
        if (age > StrikeSeconds) return;
        var rng = new VfxStream(Seed + 311, StrikeIndex * 64 + index);
        float turn = rng.Next() * MathF.Tau, seed = rng.Next();
        for (int i = 0; i < Slashes; i++)
        {
            float k = (age - SlashGap * i) / SlashSeconds, a = turn + i * 2.2f;
            if (k is <= 0 or >= 1) continue;
            float gain = env * Smooth(k / 0.1f) * (1 - Smooth((k - 0.55f) / 0.45f));
            // Lưỡi liềm: +X của lưới là hướng tiến; các đường nghiêng xen kẽ ngược nhau.
            var basis = new Basis(Vector3.Up, -a) * new Basis(Vector3.Right, (0.5f + 0.35f * seed) * (i % 2 == 0 ? 1 : -1));
            for (int j = 0; j < Ghosts; j++)
            {
                float u = MathF.Max(0, k - j * 0.07f), along = SlashReach * (2 * (1 - (1 - u) * (1 - u)) - 1);
                _slashes.Emit(new Transform3D(basis.Scaled(Vector3.One * (1.75f - 0.15f * j)), Beside(target, a, along, 1.05f + 0.15f * i)),
                    new Color((seed + i * 0.4f) % 1, gain * (j == 0 ? 1.6f : 0.5f / j), 1, 0));
            }
            // Tia lửa rơi lại dọc hai cánh của lưỡi, bay ngược hướng chém.
            float front = SlashReach * (2 * (1 - (1 - k) * (1 - k)) - 1);
            for (int j = 0; j < ShedSparks; j++)
            {
                float arc = ((j + 0.5f) / ShedSparks - 0.5f) * 2.4f, back = 0.25f + 1.1f * ((seed * 7 + j * 0.618f) % 1);
                var on = basis * (new Vector3(MathF.Cos(arc) - 1, 0, MathF.Sin(arc)) * 1.75f);
                _sparks.Emit(Beside(target, a, front - back, 1.05f + 0.15f * i) + on, basis.X, 0.011f, 0.22f, j % 2 == 0 ? _p.Core : _p.Spark, gain * 1.2f);
            }
        }
        float since = age - HitAt;
        if (since <= 0) return;
        float puff = 0.8f + 1.6f * since;
        _dust.Emit(target + new Vector3(0, 0.2f + 0.3f * since, 0), puff, puff, new Color(seed, env * 0.5f * (1 - Sat(since / 0.7f)), Sat(since), 0));
        if (since > 0.35f) return;
        for (int j = 0; j < HitSparks; j++)
        {
            float b = rng.Next() * MathF.Tau, v = 1.4f + 2.6f * rng.Next(), up = 1.5f + 2.5f * rng.Next(), h = j % 2 == 0 ? 0.05f : 1f;
            var dir = new Vector3(MathF.Cos(b) * v, up - 9.8f * since, MathF.Sin(b) * v);
            _sparks.Emit(target + new Vector3(dir.X * since, h + up * since - 4.9f * since * since, dir.Z * since), dir, 0.012f, 0.11f, _p.Spark, env * 1.2f * (1 - since / 0.35f));
        }
    }

    private void Haze(float t, float env)
    {
        int n = Budget.Count(Dust);
        var rng = new VfxStream(Seed, 132);
        for (int i = 0; i < n; i++)
        {
            float life = (rng.Next() + t * 0.22f) % 1, a = i * MathF.Tau / n + rng.Next() * 0.4f + t * 0.05f;
            float size = 1.1f + 1.3f * life;
            _dust.Emit(OnGround(a, Radius * (0.95f + 0.08f * rng.Next()), 0.35f + 0.5f * life), size, size,
                new Color(rng.Next(), env * 0.3f * MathF.Sin(life * MathF.PI), life, 0));
        }
    }

    protected override float LightEnergy(float t, float surge) => 1.5f + 0.15f * MathF.Sin(t * 3.1f) + 2f * surge;
}