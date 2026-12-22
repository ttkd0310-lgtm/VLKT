using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Trận pháp Hỏa: một vòng lửa thật dựng đứng quanh mép vùng (lưỡi lửa billboard trụ, cao thấp không đều, bùng lên mỗi đợt),
/// các đám lửa nhỏ cháy rải rác trong vùng, than hồng bốc lên, khói xám cuộn từ vòng lửa,
/// và đèn cam ở tâm chiếu sáng cả vùng. Mỗi đợt sát thương: lửa mép bùng cao, và dưới chân từng kẻ trúng một cột lửa xoáy nhiều vỏ phụt lên trùm lấy người, đỉnh cuộn muội, than bắn tung.
/// </summary>
public sealed class FireFormationPreset : FormationPreset
{
    private const int EdgeFlames = 96, PatchFlames = 22, Embers = 140, PillarFlames = 4, Shells = 4, SootPerTarget = 2, EmbersPerTarget = 12, SmokePuffs = 26;
    private const float PatchCycle = 1.7f, PillarSeconds = 0.85f;
    private readonly NativePalette _p = NativePalette.Fire;
    private readonly BillboardBatch _flames, _smoke;
    private readonly SparkBatch _sparks;
    private readonly SolidBatch _shells;

    public FireFormationPreset(float radius, float interval) : base(radius, interval, NativePalette.Fire.Light)
    {
        _smoke = new BillboardBatch(Math.Max(4, Budget.Count(SmokePuffs)) + MaxTargets * SootPerTarget, ElementShaders.Smoke, "Smoke", 0);
        _flames = new BillboardBatch(Budget.Count(EdgeFlames) + Budget.Count(PatchFlames) + MaxTargets * PillarFlames, ElementShaders.Flame, "Flames", 2);
        Root.AddChild(_smoke.Node);
        Root.AddChild(_flames.Node);
        _shells = AddShaded(MaxTargets * Shells, ElementMeshes.Tube, ElementVolumeShaders.FlameShell, "Shells", 1);
        _sparks = AddSparks(Embers + 12 * EmbersPerTarget);
    }

    protected override void Draw(float t, float env, int wave, float age, float surge)
    {
        _flames.Clear(); _shells.Clear(); _smoke.Clear(); _sparks.Clear();
        _flames.Material.SetShaderParameter(Interned.Name("clock"), t + (Seed % 97) * 0.1f);
        _smoke.Material.SetShaderParameter(Interned.Name("clock"), t);
        if (env > 0.002f)
        {
            EdgeRing(t, env, surge);
            Patches(t, env);
            RisingEmbers(t, env);
            for (int i = 0; i < Targets.Count; i++) Pillar(i, Targets[i], StrikeAge, env);
            Smoke(t, env);
        }
        _flames.Flush(); _shells.Flush(); _smoke.Flush(); _sparks.Flush();
    }

    /// <summary>Vòng lửa mép: lưỡi lửa cách nhau ~0.5 m, rộng 1.4..1.9 m nên chồng lên nhau thành bức tường liền, cao 1.5..2.6 m, lắc theo nhịp riêng, bùng thêm tới 60% mỗi đợt.</summary>
    private void EdgeRing(float t, float env, float surge)
    {
        int n = Budget.Count(EdgeFlames);
        for (int i = 0; i < n; i++)
        {
            var (a, r) = FormationTimeline.Perimeter(i, n, FenceRadius, Seed, 0.35f, FenceJitter);
            var rng = new VfxStream(Seed, 5000 + i);
            float tall = 1.5f + 1.1f * rng.Next(), wide = 1.4f + 0.5f * rng.Next();
            float flicker = 0.86f + 0.14f * MathF.Sin(t * (6 + 3 * rng.Next()) + i * 1.7f);
            // Lửa mọc lên theo độ hiện (không bật cả cột một lúc) và bùng lệch nhịp nhẹ quanh vòng.
            float rise = env * (1 + 0.6f * surge * (0.7f + 0.3f * MathF.Sin(a * 3 + t)));
            float h = tall * flicker * rise;
            var p = OnGround(a, r);
            _flames.Emit(p, wide * (0.6f + 0.4f * env), h, new Color(rng.Next(), 0.55f + 0.45f * env, surge, 0));
        }
    }

    /// <summary>Đám lửa nhỏ trong vùng: mỗi đám cháy một chu kỳ 1.7 s (bùng, cháy, lụi) rồi chuyển chỗ khác.</summary>
    private void Patches(float t, float env)
    {
        int n = Budget.Count(PatchFlames);
        for (int i = 0; i < n; i++)
        {
            float local = t / PatchCycle + i * 0.618f;
            int cycle = (int)MathF.Floor(local);
            float phase = local - cycle;
            var rng = new VfxStream(Seed + (uint)i * 31, cycle);
            float a = rng.Next() * MathF.Tau, d = Radius * 0.88f * MathF.Sqrt(rng.Next());
            float life = MathF.Sin(phase * MathF.PI);
            float h = (0.35f + 0.45f * rng.Next()) * life * env;
            _flames.Emit(OnGround(a, d), 0.45f + 0.3f * rng.Next(), h, new Color(rng.Next(), 0.7f * life, 0, 0));
        }
    }

    /// <summary>Than hồng: bốc lên 3.5 m trong ~2.9 s, xoáy nhẹ, tắt dần khi lên cao; dày hơn gần vòng lửa.</summary>
    private void RisingEmbers(float t, float env)
    {
        int n = Budget.Count(Embers);
        var rng = new VfxStream(Seed, 77);
        for (int i = 0; i < n; i++)
        {
            float r0 = rng.Next(), h = (r0 + t * 0.35f) % 1;
            float a = rng.Next() * MathF.Tau + h * 2.2f;
            float d = Radius * (0.35f + 0.65f * MathF.Sqrt(rng.Next()));
            var p = OnGround(a, d, h * 3.5f);
            var dir = new Vector3(-MathF.Sin(a) * 0.3f, 1, MathF.Cos(a) * 0.3f);
            _sparks.Emit(p, dir, 0.011f, 0.04f, i % 5 == 0 ? _p.Spark : _p.Edge, env * 0.7f * (1 - h) * MathF.Min(1, h * 8));
        }
    }

    /// <summary>
    /// Cột lửa trùm một nạn nhân: các vỏ lồng nhau xoắn ngược chiều, lưỡi lửa nhỏ liếm quanh chân, muội cuộn ở đỉnh; than bay lên rồi rơi theo trọng lực.
    /// </summary>
    private void Pillar(int index, Vector3 target, float age, float env)
    {
        float k = age / PillarSeconds;
        if (k >= 1) return;
        var rng = new VfxStream(Seed + 913, StrikeIndex * 64 + index);
        float turn = rng.Next() * MathF.Tau, seed = rng.Next(), rise = Smooth(age / 0.12f) * (1 - Smooth((k - 0.5f) / 0.5f));
        int shells = Budget.Detail >= 1 ? Shells : Shells - 1;
        for (int i = 0; i < shells; i++)
        {
            // Vỏ trong hẹp và cao, vỏ ngoài rộng và thấp hơn.
            float layer = i / (float)(shells - 1), wide = (0.5f + 0.5f * layer) * (0.45f + 0.55f * rise), tall = (4.6f - 1.3f * layer) * (0.25f + 0.75f * Smooth(age / 0.16f));
            _shells.Emit(new Transform3D(Basis.FromScale(new Vector3(wide, tall, wide)), target),
                new Color((seed + i * 0.37f) % 1, rise * env, age + seed * 3, (i % 2 == 0 ? 1 : -1) * 4.6f));
        }
        for (int i = 0; i < PillarFlames; i++)
        {
            float b = turn + i * MathF.Tau / PillarFlames, tall = 1.3f + 0.7f * rng.Next(), wide = 0.9f + 0.4f * rng.Next();
            float flicker = 0.88f + 0.12f * MathF.Sin(age * 24 + i * 2.1f);
            _flames.Emit(Beside(target, b, 0.62f), wide * (0.15f + 0.85f * MathF.Sqrt(rise)) * env, tall * rise * flicker * env, new Color(rng.Next(), 0.5f * rise, rise, 0));
        }
        for (int i = 0; i < SootPerTarget; i++)
        {
            float late = Sat((age - 0.12f - 0.1f * i) / (PillarSeconds - 0.22f)), size = 0.9f + 1.5f * late;
            if (late <= 0) continue;
            _smoke.Emit(target + new Vector3(0.35f * (i * 2 - 1), 4.3f + 1.6f * late, 0), size, size, new Color((seed + i * 0.5f) % 1, env * 0.4f * MathF.Sin(late * MathF.PI), late, 0));
        }
        for (int i = 0; i < EmbersPerTarget; i++)
        {
            float b = rng.Next() * MathF.Tau, up = 3.2f + 2.6f * rng.Next(), v = 0.5f + 1.3f * rng.Next();
            var dir = new Vector3(MathF.Cos(b) * v, up - 9.8f * age, MathF.Sin(b) * v);
            _sparks.Emit(target + new Vector3(dir.X * age, 0.1f + up * age - 4.9f * age * age, dir.Z * age), dir, 0.014f, 0.1f, _p.Spark, env * 0.9f * (1 - k));
        }
    }

    /// <summary>Khói: cuộn từ vòng lửa lên 5 m trong ~5.5 s, nở từ 1.2 m tới 3.6 m, loãng dần.</summary>
    private void Smoke(float t, float env)
    {
        int n = Math.Max(4, Budget.Count(SmokePuffs));
        var rng = new VfxStream(Seed, 131);
        for (int i = 0; i < n; i++)
        {
            float r0 = rng.Next(), life = (r0 + t * 0.18f) % 1;
            float a = i * MathF.Tau / n + rng.Next() * 0.4f + life * 0.5f;
            float d = Radius * (0.92f + 0.12f * rng.Next()) - life * 0.8f;
            var p = OnGround(a, d, 1.1f + life * 5f);
            float size = 1.2f + life * 2.4f;
            _smoke.Emit(p, size, size, new Color(rng.Next(), env * 0.42f * MathF.Sin(life * MathF.PI), life, 0));
        }
    }

    protected override float LightEnergy(float t, float surge) =>
        2.2f + 0.35f * MathF.Sin(t * 11.3f) + 0.25f * MathF.Sin(t * 17.9f + 1.3f) + 2.4f * surge;
}
