using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Trận pháp Mộc: hàng rào cành leo uốn vòm đan vào dây móc quanh mép vùng, rêu lan trên đất, cỏ mọc, lá bay xoáy thấp và bào tử xanh.
/// Mỗi đợt sát thương: dưới chân từng kẻ trúng, rễ gai phá đất vọt lên từ mọi phía rồi quật vào người, lá bung lên; hàng rào siết vào trong.
/// </summary>
public sealed class WoodFormationPreset : FormationPreset
{
    private const int Vines = 64, Arches = 58, RootsPerTarget = 4, Tufts = 260, Drifting = 90, LeavesPerTarget = 7, Spores = 80;
    private const float LashSeconds = 0.9f;
    private readonly NativePalette _p = NativePalette.Wood;
    private readonly SolidBatch _vines, _arches, _roots, _grass, _leaves;
    private readonly BillboardBatch _dust;
    private readonly MeshInstance3D _moss;
    private readonly SparkBatch _sparks;
    private readonly int _vineCount, _archCount;

    public WoodFormationPreset(float radius, float interval) : base(radius, interval, NativePalette.Wood.Light)
    {
        _vineCount = Math.Max(26, Budget.Count(Vines));
        _archCount = Math.Max(26, Budget.Count(Arches));
        _moss = AddGround(new Color("26331a"), new Color("4a5c2a"), NativePalette.Wood.Edge, 0.8f, 0f);
        _arches = AddSolids(_archCount, ElementMeshes.Arch, SolidLook.VineBark, "Arches");
        _roots = AddSolids(MaxTargets * RootsPerTarget, ElementMeshes.Root, SolidLook.RootBark, "Roots");
        _dust = AddSmoke(MaxTargets, new Color(0.34f, 0.29f, 0.19f), new Color(0.36f, 0.42f, 0.2f));
        _vines = AddSolids(_vineCount, ElementMeshes.Vine, SolidLook.VineBark, "Vines");
        _grass = AddSolids(Budget.Count(Tufts), ElementMeshes.Grass, SolidLook.LeafGreen, "Grass", shadows: false);
        _leaves = AddSolids(Budget.Count(Drifting) + MaxTargets * LeavesPerTarget, ElementMeshes.Leaf, SolidLook.LeafGreen, "Leaves", shadows: false);
        _sparks = AddSparks(Spores);
    }

    protected override void OnPlaced() => _moss.Mesh = GroundDisc(1f, 0.04f);

    protected override void Draw(float t, float env, int wave, float age, float surge)
    {
        _vines.Clear(); _arches.Clear(); _roots.Clear(); _dust.Clear(); _grass.Clear(); _leaves.Clear(); _sparks.Clear();
        _vines.Material.SetShaderParameter(Interned.Name("clock"), t);
        _grass.Material.SetShaderParameter(Interned.Name("clock"), t);
        _arches.Material.SetShaderParameter(Interned.Name("clock"), t);
        _dust.Material.SetShaderParameter(Interned.Name("clock"), t);
        DrawGround(_moss, t, env, wave, age, surge);
        if (env > 0.002f)
        {
            for (int i = 0; i < Targets.Count; i++) Lash(i, Targets[i], StrikeAge, env);
            Hedge(t, env, surge);
            Meadow(t, surge);
            Drift(t, env);
            Pollen(t, env);
        }
        _vines.Flush(); _arches.Flush(); _roots.Flush(); _dust.Flush(); _grass.Flush(); _leaves.Flush(); _sparks.Flush();
    }

    /// <summary>Phần đã mọc: lan theo <paramref name="delay"/>, co lại ở pha tắt.</summary>
    private float Grown(float t, float delay, float seconds) =>
        MathF.Min(Smooth((t - delay) / seconds), Smooth((Life - t) / FormationTimeline.FadeSeconds));

    private void Hedge(float t, float env, float surge)
    {
        for (int i = 0; i < _vineCount; i++)
        {
            var (a, r) = FormationTimeline.Perimeter(i, _vineCount, FenceRadius, Seed, 0.4f, FenceJitter);
            var rng = new VfxStream(Seed, 6100 + i);
            float grown = Grown(t, 0.25f * rng.Next(), 0.55f);
            float size = 1.8f + 1.1f * rng.Next();
            // Trục +X của dây (hướng móc) quay vào tâm, lệch tới ±60° để hàng rào rối tự nhiên; mỗi đợt quất ngả vào trong.
            float yaw = MathF.PI - a + (rng.Next() - 0.5f) * 2.1f;
            float whip = 0.5f * surge * (0.5f + 0.5f * rng.Next());
            var basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Back, 0.12f - whip);
            _vines.Emit(new Transform3D(basis.Scaled(Vector3.One * size), OnGround(a, r, -0.05f)),
                new Color(rng.Next(), 0.12f + 0.5f * surge * env, grown, 0.05f + 0.06f * surge));
        }
        for (int i = 0; i < _archCount; i++)
        {
            var (a, r) = FormationTimeline.Perimeter(i, _archCount, FenceRadius, Seed + 5, 0.4f, FenceJitter);
            var rng = new VfxStream(Seed, 6400 + i);
            // Trục X của vòm nằm dọc theo mép vùng, lệch nhẹ; vòm dài hơn khoảng cách giữa hai vòm nên đan chéo vào nhau.
            float yaw = MathF.Atan2(-MathF.Cos(a), -MathF.Sin(a)) + (rng.Next() - 0.5f) * 0.9f + (i % 2 == 0 ? MathF.PI : 0);
            float size = 0.85f + 0.45f * rng.Next(), tall = 1.2f + 1.3f * rng.Next();
            var basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, (rng.Next() - 0.5f) * 0.7f - 0.15f * surge);
            _arches.Emit(new Transform3D(basis.ScaledLocal(new Vector3(size, size * tall, size)), OnGround(a, r, -0.08f)),
                new Color(rng.Next(), 0.08f + 0.4f * surge * env, Grown(t, 0.15f + 0.3f * rng.Next(), 0.6f), 0));
        }
    }

    /// <summary>Rễ gai quanh một nạn nhân: vọt lên hơi ngửa ra, quật móc vào người, rồi rút lại vào lòng đất; đất bụi và lá bung theo.</summary>
    private void Lash(int index, Vector3 target, float age, float env)
    {
        float k = age / LashSeconds;
        if (k >= 1) return;
        var rng = new VfxStream(Seed + 409, StrikeIndex * 64 + index);
        float turn = rng.Next() * MathF.Tau, seed = rng.Next();
        float grown = MathF.Min(Smooth(k / 0.14f), Smooth((1 - k) / 0.3f)), whip = Smooth((k - 0.14f) / 0.18f);
        for (int j = 0; j < RootsPerTarget; j++)
        {
            float b = turn + (j + 0.4f * rng.Next()) * MathF.Tau / RootsPerTarget, size = 1.95f + 0.6f * rng.Next();
            // Trục +X là phía móc, quay về nạn nhân: ngửa ra sau khi vọt lên rồi ngả hẳn vào khi quật.
            var basis = new Basis(Vector3.Up, MathF.PI - b) * new Basis(Vector3.Back, 0.3f * (1 - whip) - 0.5f * whip);
            _roots.Emit(new Transform3D(basis.Scaled(Vector3.One * size * env), Beside(target, b, 1.25f, -0.06f - 0.5f * (1 - grown))),
                new Color(rng.Next(), 0.5f * MathF.Exp(-age * 5), grown, 0.03f));
        }
        float puff = 1.2f + 1.8f * age;
        _dust.Emit(target + new Vector3(0, 0.25f + 0.35f * age, 0), puff, puff, new Color(seed, env * 0.6f * (1 - k), k, 0));
        for (int j = 0; j < LeavesPerTarget; j++)
        {
            float b = rng.Next() * MathF.Tau, up = 1.6f + 1.4f * rng.Next(), leaf = rng.Next(), burst = 1 - MathF.Exp(-age * 4);
            // Lực cản gió: bật nhanh rồi lơ lửng.
            float h = 0.3f + up * burst * 0.7f - 0.35f * age * age;
            Leaf(Beside(target, b + age * 0.4f, (0.4f + 1.1f * leaf) * burst, h), age * 9 + j, env * 0.2f * (1 - Smooth((k - 0.65f) / 0.35f)), leaf, 0.35f * (1 - k));
        }
    }

    private void Meadow(float t, float surge)
    {
        int n = Budget.Count(Tufts);
        for (int i = 0; i < n; i++)
        {
            var rng = new VfxStream(Seed, 7000 + i);
            // Rải hoa hướng dương: đều trên cả vùng.
            float u = MathF.Sqrt((i + 0.5f) / n), a = i * 2.39996f + rng.Next() * 0.5f;
            float grown = Grown(t, 0.1f + 0.45f * u, 0.35f);
            if (grown <= 0.01f) continue;
            float size = (0.26f + 0.3f * rng.Next()) * grown;
            _grass.Emit(new Transform3D(new Basis(Vector3.Up, rng.Next() * MathF.Tau).Scaled(new Vector3(size * 1.2f, size, size * 1.2f)), OnGround(a, u * Radius * 0.97f, -0.02f)),
                new Color(rng.Next(), 0.05f + 0.25f * surge, 1, 0.12f));
        }
    }

    private void Leaf(Vector3 p, float spin, float size, float seed, float glow)
    {
        var basis = new Basis(new Vector3(MathF.Sin(seed * 40), 1, MathF.Cos(seed * 31)).Normalized(), spin) * new Basis(Vector3.Right, spin * 0.7f + seed * 6);
        _leaves.Emit(new Transform3D(basis.Scaled(Vector3.One * size), p), new Color(seed, glow, 1, 0));
    }

    /// <summary>Lá bay thấp thành dòng xoáy quanh tâm, nhấp nhô theo gió.</summary>
    private void Drift(float t, float env)
    {
        int n = Budget.Count(Drifting);
        var rng = new VfxStream(Seed, 79);
        for (int i = 0; i < n; i++)
        {
            float d = Radius * (0.3f + 0.72f * MathF.Sqrt(rng.Next())), a = rng.Next() * MathF.Tau + t * (0.9f - 0.06f * d);
            float h = 0.25f + 1.3f * rng.Next(), seed = rng.Next();
            Leaf(OnGround(a, d, h + 0.22f * MathF.Sin(t * 2 + i)), t * (2 + 2 * seed) + i, env * (0.13f + 0.1f * seed), seed, 0.1f);
        }
    }

    private void Pollen(float t, float env)
    {
        int n = Budget.Count(Spores);
        var rng = new VfxStream(Seed, 77);
        for (int i = 0; i < n; i++)
        {
            float h = (rng.Next() + t * 0.16f) % 1, a = rng.Next() * MathF.Tau + h, d = Radius * MathF.Sqrt(rng.Next());
            var p = OnGround(a, d, 0.1f + h * 2.4f);
            _sparks.Emit(p, Vector3.Up, 0.018f, 0.022f, i % 3 == 0 ? _p.Core : _p.Spark, env * 0.8f * MathF.Sin(h * MathF.PI) * (0.6f + 0.4f * MathF.Sin(t * 3 + i)));
        }
    }

    protected override float LightEnergy(float t, float surge) => 1.1f + 0.12f * MathF.Sin(t * 2.1f) + 1.2f * surge;
}