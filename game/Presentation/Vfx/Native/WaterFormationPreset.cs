using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Trận pháp Thủy: mặt nước thật dâng lên bám theo địa hình (gợn sóng bắt sáng, vân sáng dưới nước, bờ tan không đều),
/// tia nước bắn quanh mép và sương thấp. Mỗi đợt sát thương: một con sóng lan từ tâm ra, dựng thành vương miện nước nơi nó đi qua, tới mép thì bắn tung; kẻ trúng bị nước dựng lên quanh người.
/// </summary>
public sealed class WaterFormationPreset : FormationPreset
{
    private const int EdgeJets = 84, Drops = 150, MistPuffs = 26, Beads = 300, InnerCrowns = 12, CrownsPerTarget = 2, BeadsPerTarget = 10;
    /// <summary>Tốc độ con sóng: tới mép sau 0.85 s, kịp trước đợt kế.</summary>
    private const float CrossSeconds = 0.85f;
    private readonly NativePalette _p = NativePalette.Water;
    private readonly BillboardBatch _jets, _mist;
    private readonly SparkBatch _sparks;
    private readonly SolidBatch _drops, _crowns;
    private const float CrownSeconds = 0.6f;
    private readonly MeshInstance3D _surface;
    private readonly ShaderMaterial _water;

    public WaterFormationPreset(float radius, float interval) : base(radius, interval, NativePalette.Water.Light)
    {
        _water = new ShaderMaterial { Shader = NativeVfxShaders.Get(ElementShaders.Water), RenderPriority = -1 };
        _water.SetShaderParameter("seed", Seed % 89);
        _water.SetShaderParameter("wave_speed", radius / CrossSeconds);
        _surface = new MeshInstance3D { Name = "Water", MaterialOverride = _water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        Root.AddChild(_surface);
        _mist = AddSmoke(Budget.Count(MistPuffs), new Color(0.5f, 0.66f, 0.74f), new Color(0.3f, 0.62f, 0.78f));
        _jets = AddBillboards(Budget.Count(EdgeJets), ElementShaders.Splash, "Jets", 2);
        _sparks = AddSparks(Drops);
        _drops = AddSolids(Budget.Count(Beads) + MaxTargets * BeadsPerTarget, ElementMeshes.Drop, SolidLook.WaterDrop, "Drops", shadows: false);
        _crowns = AddShaded(Budget.Count(InnerCrowns) + MaxTargets * CrownsPerTarget, ElementMeshes.Tube, ElementVolumeShaders.WaterCrown, "Crowns", 1);
    }

    protected override void OnPlaced() => _surface.Mesh = GroundDisc(1f, 0.07f);

    protected override void Draw(float t, float env, int wave, float age, float surge)
    {
        _jets.Clear(); _mist.Clear(); _sparks.Clear(); _drops.Clear(); _crowns.Clear();
        _surface.Visible = env > 0.002f;
        _water.SetShaderParameter(Interned.Name("clock"), t);
        _water.SetShaderParameter(Interned.Name("gain"), env);
        _water.SetShaderParameter(Interned.Name("wave_age"), wave < 0 ? 9f : age);
        _jets.Material.SetShaderParameter(Interned.Name("clock"), t + (Seed % 97) * 0.1f);
        _mist.Material.SetShaderParameter(Interned.Name("clock"), t);
        if (env > 0.002f)
        {
            // Con sóng của đợt trước chạm mép ở CrossSeconds: mép bắn cao lúc đó, không phải lúc đợt bắt đầu.
            float hit = (age - CrossSeconds + Interval) % Interval;
            float splash = t < CrossSeconds ? 0 : Smooth(hit / 0.08f) * MathF.Exp(-hit * 4f);
            Edge(t, env, splash);
            Inner(wave, age, env);
            Spray(t, hit, splash, env);
            Mist(t, env);
            Toss(t, env);
            for (int i = 0; i < Targets.Count; i++) Slam(i, Targets[i], StrikeAge, env);
        }
        _jets.Flush(); _mist.Flush(); _sparks.Flush(); _drops.Flush(); _crowns.Flush();
    }

    private void Edge(float t, float env, float splash)
    {
        int n = Budget.Count(EdgeJets);
        for (int i = 0; i < n; i++)
        {
            var (a, r) = FormationTimeline.Perimeter(i, n, FenceRadius, Seed, 0.35f, FenceJitter);
            var rng = new VfxStream(Seed, 5000 + i);
            float tall = 0.75f + 0.5f * rng.Next(), wide = 1.2f + 0.5f * rng.Next();
            float bob = 0.8f + 0.2f * MathF.Sin(t * (2.5f + 2 * rng.Next()) + i * 1.7f);
            _jets.Emit(OnGround(a, r), wide, tall * bob * env * (1 + 1.0f * splash * (0.6f + 0.4f * rng.Next())),
                new Color(rng.Next(), env * 0.85f, splash, 0));
        }
    }

    /// <summary>Vài vương miện nước nhỏ bật lên trong vùng ngay khi con sóng đi qua chúng.</summary>
    private void Inner(int wave, float age, float env)
    {
        if (wave < 0) return;
        int n = Budget.Count(InnerCrowns);
        var rng = new VfxStream(Seed + 71, wave);
        for (int i = 0; i < n; i++)
        {
            float a = rng.Next() * MathF.Tau, u = MathF.Sqrt(rng.Next()) * 0.85f, since = age - u * CrossSeconds;
            float size = 0.4f + 0.35f * rng.Next(), seed = rng.Next();
            Crown(OnGround(a, u * Radius, 0.05f), size, size * 1.5f, since / 0.5f, seed, env * 0.9f);
        }
    }

    private void Crown(Vector3 at, float radius, float height, float phase, float seed, float gain)
    {
        if (phase is <= 0 or >= 1) return;
        _crowns.Emit(new Transform3D(Basis.FromScale(new Vector3(radius, height, radius)), at), new Color(seed, gain, phase, 7 + MathF.Floor(seed * 4)));
    }

    /// <summary>Nước đập vào một nạn nhân: vương miện cao ôm quanh người, vương miện thấp loe rộng ở chân, giọt văng theo trọng lực.</summary>
    private void Slam(int index, Vector3 target, float age, float env)
    {
        if (age > 1) return;
        var rng = new VfxStream(Seed + 619, StrikeIndex * 64 + index);
        float seed = rng.Next();
        var at = target + Vector3.Up * 0.05f;
        Crown(at, 0.95f, 2.7f, age / CrownSeconds, seed, env);
        Crown(at, 1.45f, 1.2f, (age - 0.07f) / CrownSeconds, (seed + 0.43f) % 1, env * 0.85f);
        for (int i = 0; i < BeadsPerTarget; i++)
        {
            float a = rng.Next() * MathF.Tau, outward = 0.7f + 1.1f * rng.Next(), up = 3.6f + 2.4f * rng.Next(), y = 0.3f + up * age - 4.9f * age * age;
            float size = (0.07f + 0.09f * rng.Next()) * env;
            if (y < 0) continue;
            float stretch = 1 + 0.16f * MathF.Abs(up - 9.8f * age);
            _drops.Emit(new Transform3D(Basis.FromScale(new Vector3(size, size * stretch, size)), Beside(target, a, 0.6f + outward * age, y)), new Color(rng.Next(), 0.25f, 1, 0));
        }
    }
    /// <summary>Giọt nước văng ra khi sóng đập mép, rơi theo trọng lực.</summary>
    private void Spray(float t, float hit, float splash, float env)
    {
        if (splash <= 0 || hit > 0.8f) return;
        int n = Budget.Count(Drops);
        var rng = new VfxStream(Seed + 517, (int)MathF.Floor((t - CrossSeconds) / Interval));
        for (int i = 0; i < n; i++)
        {
            float a = rng.Next() * MathF.Tau, up = 2.4f + 2.4f * rng.Next(), outward = 0.3f + 1.1f * rng.Next();
            float y = 0.3f + up * hit - 4.9f * hit * hit;
            if (y < 0) continue;
            var dir = new Vector3(MathF.Cos(a) * outward, up - 9.8f * hit, MathF.Sin(a) * outward);
            _sparks.Emit(OnGround(a, Radius * 0.98f + outward * hit, y), dir, 0.016f, 0.06f, i % 3 == 0 ? _p.Core : _p.Spark, env * 0.55f * (1 - hit / 0.8f));
        }
    }

    /// <summary>Hạt nước tròn liên tục tung lên từ mép rồi rơi xuống, mỗi hạt một chu kỳ riêng.</summary>
    private void Toss(float t, float env)
    {
        int n = Budget.Count(Beads);
        for (int i = 0; i < n; i++)
        {
            var rng = new VfxStream(Seed, 5300 + i);
            float period = 0.65f + 0.35f * rng.Next(), clock = t / period + rng.Next(), turn = MathF.Floor(clock), s = (clock - turn) * period;
            var cast = new VfxStream(Seed + 23, i * 97 + (int)turn);
            float a = cast.Next() * MathF.Tau, up = 4.9f * period, y = up * s - 4.9f * s * s, drift = (cast.Next() - 0.5f) * 1.5f;
            float size = (0.045f + 0.1f * cast.Next() * cast.Next()) * env;
            // Kéo dài theo hướng bay khi nhanh, tròn lại ở đỉnh.
            float stretch = 1 + 0.16f * MathF.Abs(up - 9.8f * s);
            _drops.Emit(new Transform3D(Basis.Identity.Scaled(new Vector3(size, size * stretch, size)), OnGround(a, Radius * (0.94f + 0.1f * cast.Next()) + drift * s, 0.05f + y)), new Color(cast.Next(), 0.25f, 1, 0));
        }
    }

    private void Mist(float t, float env)
    {
        int n = Budget.Count(MistPuffs);
        var rng = new VfxStream(Seed, 131);
        for (int i = 0; i < n; i++)
        {
            float life = (rng.Next() + t * 0.16f) % 1, a = i * MathF.Tau / n + rng.Next() * 0.4f + life * 0.25f;
            float size = 1.5f + 1.6f * life;
            _mist.Emit(OnGround(a, Radius * (0.9f + 0.16f * rng.Next()), 0.4f + 0.7f * life), size, size,
                new Color(rng.Next(), env * 0.3f * MathF.Sin(life * MathF.PI), life, 0));
        }
    }

    protected override float LightEnergy(float t, float surge) => 1.4f + 0.2f * MathF.Sin(t * 2.7f) + 1.1f * surge;
}