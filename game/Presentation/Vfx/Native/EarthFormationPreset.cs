using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Trận pháp Thổ: vành gai đá nhiều sắc độ trồi lên quanh mép vùng như tường ngục, mặt đất nứt toác sâu tối, bụi cuộn dày.
/// Mỗi đợt sát thương: dưới chân từng kẻ trúng, đất vỡ thành hố, một cụm gai đá đâm khỏi đất chụm vào người rồi thụt xuống, sỏi văng và bụi phụt; khe nứt ửng sáng theo.
/// </summary>
public sealed class EarthFormationPreset : FormationPreset
{
    private const int Wall = 84, Rubble = 70, PerCluster = 6, PebblesPerTarget = 12, LipStones = 6, DustPuffs = 44;
    private const float StabSeconds = 0.75f;
    private const float CraterRadius = 1.45f, CraterSeconds = 0.98f;
    private readonly SolidBatch _spikes, _pebbles, _craters;
    private readonly BillboardBatch _dust;
    private readonly MeshInstance3D _ground;
    private readonly int _wallCount;

    public EarthFormationPreset(float radius, float interval) : base(radius, interval, NativePalette.Earth.Light)
    {
        _wallCount = Math.Max(32, Budget.Count(Wall));
        _ground = AddGround(new Color("2e2721"), new Color("5a4d40"), new Color("d8883a"), 0.85f, 1f);
        _spikes = AddSolids(_wallCount + MaxTargets * PerCluster, ElementMeshes.Spike, SolidLook.Stone, "Spikes");
        _pebbles = AddSolids(MaxTargets * (PebblesPerTarget + LipStones) + Budget.Count(Rubble), ElementMeshes.Rock, SolidLook.Stone, "Pebbles");
        _craters = AddShaded(MaxTargets, ElementMeshes.Crater, ElementVolumeShaders.Crater, "Craters", 0);
        _dust = AddSmoke(Budget.Count(DustPuffs) + 2 * MaxTargets, new Color(0.47f, 0.43f, 0.37f), new Color(0.36f, 0.32f, 0.27f));
    }

    protected override void OnPlaced() => _ground.Mesh = GroundDisc(1f, 0.04f);

    protected override void Draw(float t, float env, int wave, float age, float surge)
    {
        _spikes.Clear(); _pebbles.Clear(); _craters.Clear(); _dust.Clear();
        _dust.Material.SetShaderParameter(Interned.Name("clock"), t);
        DrawGround(_ground, t, env, wave, age, surge);
        if (env > 0.002f)
        {
            Debris(t);
            Rampart(t, env, surge);
            for (int i = 0; i < Targets.Count; i++)
            {
                Pit(i, Targets[i], StrikeAge, env);
                Erupt(i, Targets[i], StrikeAge, env);
            }
            Dust(t, env, surge);
        }
        _spikes.Flush(); _pebbles.Flush(); _craters.Flush(); _dust.Flush();
    }

    /// <summary>Gai trồi khỏi đất: vọt quá đích rồi lún lại.</summary>
    private static float Thrust(float x) => x <= 0 ? 0 : Smooth(x / 0.13f) * (1 + 0.18f * MathF.Exp(-MathF.Max(0, x - 0.13f) * 9));

    private void Spike(Vector3 ground, float height, float width, float up, float yaw, Vector3 leanAxis, float lean, float seed, float glow)
    {
        if (up <= 0.01f) return;
        var basis = new Basis(leanAxis, lean) * new Basis(Vector3.Up, yaw);
        _spikes.Emit(new Transform3D(basis.ScaledLocal(new Vector3(width, height, width)), ground - Vector3.Up * height * (1.05f - up)), new Color(seed, glow, 1, 0));
    }

    private void Rampart(float t, float env, float surge)
    {
        float fade = Smooth((Life - t) / FormationTimeline.FadeSeconds);
        for (int i = 0; i < _wallCount; i++)
        {
            var (a, r) = FormationTimeline.Perimeter(i, _wallCount, FenceRadius, Seed, 0.5f, FenceJitter);
            var rng = new VfxStream(Seed, 6200 + i);
            // Mọc lan thành vòng từ hai phía trong 0.35 s.
            float delay = 0.35f * MathF.Abs(MathF.Sin(a * 0.5f + Seed % 7)) + 0.05f * rng.Next();
            float up = MathF.Min(Thrust(t - delay), fade) * (0.9f + 0.1f * surge * (0.5f + rng.Next()));
            float tall = 1.4f + 2f * rng.Next() * rng.Next();
            var axis = new Vector3(MathF.Sin(a), 0, -MathF.Cos(a));
            Spike(OnGround(a, r), tall, 1.15f + 0.7f * rng.Next(), up, rng.Next() * MathF.Tau, axis, (rng.Next() - 0.25f) * 0.55f, rng.Next(), 0.35f * surge * env);
        }
    }

    /// <summary>Đá vụn nằm quanh chân tường, che chỗ gai đâm khỏi đất.</summary>
    private void Debris(float t)
    {
        int n = Budget.Count(Rubble);
        for (int i = 0; i < n; i++)
        {
            var (a, r) = FormationTimeline.Perimeter(i, n, FenceRadius - 0.35f, Seed + 9, 0.5f, 0.45f);
            var rng = new VfxStream(Seed, 6600 + i);
            float size = (0.14f + 0.34f * rng.Next() * rng.Next()) * MathF.Min(Smooth((t - 0.2f - 0.3f * rng.Next()) / 0.15f), Smooth((Life - t) / FormationTimeline.FadeSeconds));
            var basis = new Basis(new Vector3(rng.Next(), 0.4f, rng.Next()).Normalized(), rng.Next() * 6).Scaled(Vector3.One * size);
            _pebbles.Emit(new Transform3D(basis, OnGround(a, r, size * 0.25f)), new Color(rng.Next(), 0, 1, 0));
        }
    }

    /// <summary>Hố đất vỡ dưới chân nạn nhân, nghiêng theo dốc: bật ra trong 0.13 s, miệng hố có đá tảng, rồi lấp lại trước đợt kế.</summary>
    private void Pit(int index, Vector3 target, float age, float env)
    {
        float close = Smooth((age - 0.68f) / (CraterSeconds - 0.68f));
        if (age <= 0 || close >= 1) return;
        var rng = new VfxStream(Seed + 733, StrikeIndex * 64 + index);
        float radius = CraterRadius * Smooth(age / 0.13f) * (0.9f + 0.2f * rng.Next()) * env, yaw = rng.Next() * MathF.Tau, seed = rng.Next();
        if (radius < 0.02f) return;
        const float step = 0.8f;
        var up = new Vector3(Ground(target.X - step, target.Z) - Ground(target.X + step, target.Z), 2 * step, Ground(target.X, target.Z - step) - Ground(target.X, target.Z + step)).Normalized();
        var tilt = new Basis(new Quaternion(Vector3.Up, up));
        // Miệng hố bật cao lúc vỡ rồi lún về chỗ.
        float rise = radius * (1 + 0.45f * MathF.Exp(-age * 9)), sink = -0.45f * radius * close;
        var basis = tilt * new Basis(Vector3.Up, yaw);
        _craters.Emit(new Transform3D(basis.ScaledLocal(new Vector3(radius, rise, radius)), target + up * sink), new Color(seed, 1.1f * MathF.Exp(-age * 4), 1, 0));
        for (int i = 0; i < LipStones; i++)
        {
            float a = yaw + (i + 0.6f * rng.Next()) * MathF.Tau / LipStones, size = (0.16f + 0.26f * rng.Next()) * radius;
            var at = target + tilt * new Vector3(MathF.Cos(a) * radius, 0.3f * rise, MathF.Sin(a) * radius) + up * sink;
            var turned = new Basis(new Vector3(rng.Next(), 0.5f, rng.Next()).Normalized(), rng.Next() * 6);
            _pebbles.Emit(new Transform3D(turned.Scaled(Vector3.One * size * (1 - close)), at), new Color(rng.Next(), 0, 1, 0));
        }
    }

    /// <summary>Cụm gai dưới chân một nạn nhân: gai quanh người chụm mũi vào trong, một gai cao sau lưng, sỏi nẩy và bụi phụt.</summary>
    private void Erupt(int index, Vector3 target, float age, float env)
    {
        if (age > 1) return;
        var rng = new VfxStream(Seed + 409, StrikeIndex * 64 + index);
        float turn = rng.Next() * MathF.Tau, big = 0.85f + 0.35f * rng.Next();
        for (int k = 0; k < PerCluster; k++)
        {
            float b = turn + (k + 0.35f * rng.Next()) * MathF.Tau / PerCluster, off = 0.75f + 0.25f * rng.Next();
            float up = MathF.Min(Thrust(age - 0.018f * k), Smooth((StabSeconds - age) / 0.28f));
            float tall = (k == 0 ? 2.8f : 1.8f) * big * (0.8f + 0.4f * rng.Next()), yaw = rng.Next() * MathF.Tau, seed = rng.Next();
            Spike(Beside(target, b, off), tall, 1.25f * big, up * env, yaw, new Vector3(MathF.Sin(b), 0, -MathF.Cos(b)), -0.42f, seed, 0.6f * MathF.Exp(-age * 5));
        }
        for (int k = 0; k < 2 && age < StabSeconds; k++)
        {
            float puff = (k == 0 ? 1.3f : 0.9f) + 2.2f * age, life = age / StabSeconds;
            _dust.Emit(target + new Vector3(0.3f * (k * 2 - 1), 0.3f + (k == 0 ? 0.7f : 1.8f) * age, 0), puff, puff, new Color((index * 0.37f + k * 0.5f) % 1, env * 0.7f * (1 - life), life, 0));
        }
        for (int k = 0; k < PebblesPerTarget; k++)
        {
            float b = rng.Next() * MathF.Tau, up = 1.8f + 2.2f * rng.Next(), seed = rng.Next(), speed = 0.8f + 1.6f * rng.Next();
            float air = MathF.Min(age, up / 4.9f), slide = age - air;
            // Chạm đất nẩy thêm một nhịp thấp rồi trượt chậm dần (crater.js).
            float y = up * air - 4.9f * air * air + MathF.Max(0, 0.3f * up * slide - 4.9f * slide * slide), run = air + 0.15f * (1 - MathF.Exp(-slide * 3.2f));
            float size = (0.07f + 0.1f * seed) * env * (1 - Smooth((age - 0.8f) / 0.2f));
            var basis = new Basis(new Vector3(seed, 0.5f, 1 - seed).Normalized(), (air + 0.3f * slide) * 11 + k).Scaled(Vector3.One * size);
            _pebbles.Emit(new Transform3D(basis, Beside(target, b, 0.3f + speed * run, y + size * 0.4f)), new Color(seed, 0, 1, 0));
        }
    }

    private void Dust(float t, float env, float surge)
    {
        int n = Budget.Count(DustPuffs);
        var rng = new VfxStream(Seed, 133);
        for (int i = 0; i < n; i++)
        {
            float life = (rng.Next() + t * 0.2f) % 1, a = i * MathF.Tau / n + rng.Next() * 0.4f;
            float size = 1.5f + 2.1f * life;
            _dust.Emit(OnGround(a, Radius * (0.93f + 0.14f * rng.Next()), 0.3f + 0.9f * life), size, size,
                new Color(rng.Next(), env * (0.72f + 0.25f * surge) * MathF.Sin(life * MathF.PI), life, 0));
        }
    }

    protected override float LightEnergy(float t, float surge) => 1.1f + 1.3f * surge;
}