using System;
using Godot;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Cấu hình một đòn sét chạm đất (gốc toạ độ ở mặt đất tại điểm chạm).</summary>
/// <param name="SkyBolts">Số tia từ trời (tia đầu ở tâm, các tia sau rải quanh <paramref name="Scatter"/>).</param>
/// <param name="Strength">Cỡ tia chính; tia phụ bằng 0.55 lần.</param>
/// <param name="Stagger">Độ trễ chạm giữa các tia trời (giây).</param>
/// <param name="WaveRadius">Bán kính sóng xung kích (đi 12 m/s như Eteru); 0 = không có.</param>
/// <param name="Nova">Sóng kiểu nova: thêm vòng nghiêng, nan hoa sáng, hạt bắn thẳng lên.</param>
/// <param name="GroundArcs">Số tia sét bò mặt đất toả từ tâm.</param>
/// <param name="ArcHeight">Độ cao gốc các tia mặt đất (0.15 = nổ sát đất, 0.7 = cầu điện nổ ngang hông).</param>
/// <param name="RuneFlavor">Ấn dưới chân: -1 không, 0 lục giác vàng đất, 1 vòng ngắm, 2 tổ ong.</param>
/// <param name="Shake">Độ rung camera lúc chạm.</param>
/// <param name="Burst">Số hạt nổ kiểu explosion.js (0 = chỉ tia lửa chạm).</param>
/// <param name="SkyHeight">Độ cao gốc tia trời (đáy mây khi có mây).</param>
/// <param name="CloudRadius">Bán kính đám mây giông trên đầu; 0 = không có mây.</param>
public sealed record LightningImpactSpec(
    int SkyBolts, float Strength, float Scatter, float Stagger, float WaveRadius, bool Nova,
    int GroundArcs, float ArcReach, float ArcHeight, int RuneFlavor, float RuneRadius,
    float Shake, float LightRange, float ScorchRadius, int ContactSparks, int Burst, float SkyHeight = 9f, float CloudRadius = 0);

/// <summary>
/// Sét đánh xuống (Thunder Court / Arc Urchin của Eteru): ấn ngắm mọc ra, tia dẫn lao xuống trong 0.08 s, chạm thì
/// sáng ngược (return stroke) + vầng điện + kim sáng + tia lửa văng + sóng xung kích + đèn chớp nhấp nháy + vết cháy.
/// </summary>
public sealed class LightningImpactPreset : NativePreset
{
    private const float Launch = 0.08f, Flight = 0.08f, Contact = Launch + Flight, Hold = 0.23f;

    private readonly LightningImpactSpec _s;
    private readonly NativePalette _p = NativePalette.Thunder;
    private readonly DischargeMesh _mesh;
    private readonly SparkBatch _sparks;
    private readonly LightningDraw _bolts;
    private readonly SurfacePart? _rune, _wave, _ring;
    private readonly SurfacePart _flare;
    private readonly OmniLight3D? _light;
    private readonly Decal? _scorch;
    private readonly StormCloud? _cloud;
    private readonly Vector3[] _skyFrom, _skyTo;
    private bool _shook;

    public LightningImpactPreset(LightningImpactSpec spec)
    {
        _s = spec;
        _mesh = AddDischarge(_p);
        _sparks = AddSparks(spec.ContactSparks + spec.Burst + 24 * (spec.SkyBolts + spec.GroundArcs) + 40 + (spec.CloudRadius > 0 ? 60 : 0));
        _bolts = new LightningDraw(_mesh, _sparks, Budget, _p);
        if (spec.RuneFlavor >= 0) _rune = AddSeal(spec.RuneFlavor == 1 ? _p : NativePalette.Earth, spec.RuneFlavor);
        if (spec.WaveRadius > 0) _wave = AddWave(_p, false);
        if (spec.Nova || spec.SkyBolts > 1) _ring = AddWave(_p, true);
        _flare = AddFlare(_p, 1f);
        _light = AddLight(_p.Light, spec.LightRange);
        if (_light != null) _light.Position = new Vector3(0, 0.6f, 0);
        _scorch = StrikeAccents.AddScorch(Root, spec.ScorchRadius, _p.Edge);
        if (spec.CloudRadius > 0) _cloud = new StormCloud(Root, spec.SkyHeight, spec.CloudRadius, Seed, _p);
        _skyFrom = new Vector3[spec.SkyBolts];
        _skyTo = new Vector3[spec.SkyBolts];
        var rng = new VLKT.Core.VfxStream(Seed, 5);
        for (int i = 0; i < spec.SkyBolts; i++)
        {
            float a = i * 2.39996f + rng.Next() * 6.283f;
            _skyTo[i] = i == 0 ? Vector3.Zero : new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * spec.Scatter * (0.75f + 0.25f * rng.Next());
            float lean = 0.6f + 1.2f * rng.Next(), la = rng.Next() * 6.283f;
            _skyFrom[i] = _skyTo[i] + new Vector3(MathF.Cos(la) * lean, spec.SkyHeight, MathF.Sin(la) * lean);
        }
    }

    public override float Life => Contact + _s.Stagger * Math.Max(0, _s.SkyBolts - 1) + 2.4f;

    public override void Tick(float t)
    {
        _mesh.Reset(); _sparks.Clear();
        _bolts.Begin(t);
        float age = t - Contact;
        Rune(t, age);
        for (int i = 0; i < _s.SkyBolts; i++)
        {
            float c = Contact + i * _s.Stagger, strength = i == 0 ? _s.Strength : _s.Strength * 0.55f;
            float progress = t >= c ? 1 : Sat((t - (c - Flight)) / Flight);
            if (progress <= 0) continue;
            _bolts.Strike(new StrikeShot(_skyFrom[i], _skyTo[i], t - c, progress, Hold, true, strength, Seed + (uint)i * 97), 0);
            StrikeAccents.ContactSparks(_sparks, _skyTo[i], t - c, strength, Budget.Count(i == 0 ? _s.ContactSparks : _s.ContactSparks / 3), Seed + (uint)i, _p);
            StrikeAccents.Needles(_sparks, _skyTo[i] + Vector3.Up * 0.1f, t - c, strength, i == 0 ? 6 : 3, Seed + (uint)i, _p);
        }
        Cloud(t, age);
        GroundArcs(t);
        if (_s.Burst > 0) Explosion(age);
        Wave(age);
        float flash = age < 0 ? 0 : 1 - Smooth(age / 0.22f);
        _flare.Node.Position = new Vector3(0, 0.25f, 0);
        _flare.Show(1.1f * _s.Strength * (1 + age * 1.5f), flash * 0.6f);
        Light(t, age);
        StrikeAccents.UpdateScorch(_scorch, age, 2.2f, _p.Edge);
        if (!_shook && age >= 0) { _shook = true; NativeVfxJuice.Shake(Root, _s.Shake); }
        _mesh.Flush(); _sparks.Flush();
    }

    /// <summary>Ấn mọc ra trước khi sét đánh, quay chậm, tắt dần 0.57 s sau khi tia tắt (mark của sky.js).</summary>
    private void Rune(float t, float age)
    {
        if (_rune == null) return;
        float wind = Smooth((t + 0.09f) / (Launch + 0.09f));
        float after = age - Hold;
        float gain = wind * (1 - Smooth(after / 0.57f)) * (_s.RuneFlavor == 1 ? 0.57f : 0.9f);
        _rune.Set("stamp", -t * 1.35f);
        _rune.Show(_s.RuneRadius * (0.35f + 0.65f * wind) * (1 + 0.04f * Math.Max(0, age)), gain);
    }

    /// <summary>Mây kéo đến trong 0.35 s, đứng tới 1.35 s rồi tan 0.4 s; lòng mây loé khi tia giáng xuống.</summary>
    private void Cloud(float t, float age)
    {
        if (_cloud == null) return;
        float gain = Smooth(t / 0.35f) * (1 - Smooth((t - 1.35f) / 0.4f));
        float flash = age >= 0 ? 1 - Smooth(age / 0.25f) : 0.5f * Sat((t - Launch) / Flight);
        _cloud.Update(t, gain, flash, _sparks, _p);
    }

    private void GroundArcs(float t)
    {
        if (_s.GroundArcs <= 0) return;
        // Cầu điện nổ ngang hông (ArcHeight cao) thì phóng ngay từ đầu; nova sát đất thì phóng khi tia trời chạm.
        float start = _s.ArcHeight > 0.4f ? 0.02f : Contact;
        var rng = new VLKT.Core.VfxStream(Seed, 77);
        var from = new Vector3(0, _s.ArcHeight, 0);
        for (int i = 0; i < _s.GroundArcs; i++)
        {
            float a = i * 6.2832f / _s.GroundArcs + rng.Next() * 0.6f, reach = _s.ArcReach * (0.7f + 0.3f * rng.Next());
            float launch = start + rng.Next() * 0.05f, contact = launch + 0.07f;
            float progress = t >= contact ? 1 : Sat((t - launch) / 0.07f);
            if (progress <= 0) continue;
            var to = new Vector3(MathF.Cos(a) * reach, 0, MathF.Sin(a) * reach);
            _bolts.Strike(new StrikeShot(from, to, t - contact, progress, 0.2f, false, 0.55f, Seed + 500 + (uint)i), 0);
        }
        if (_s.ArcHeight > 0.4f) _bolts.Corona(from, 0.55f, 1 - Smooth((t - 0.25f) / 0.2f), Seed + 718, 9, 0);
    }

    /// <summary>Hạt nổ (explosion.js): bắn theo góc vàng, chậm dần theo 1 - e^(-3.1 dt), rơi; nova có tia phụt thẳng lên.</summary>
    private void Explosion(float age)
    {
        if (age < 0 || age > 1.2f) return;
        float limit = Math.Max(1f, _s.WaveRadius), fade = 1 - Smooth((age - 0.37f) / 0.83f);
        var rnd = new VLKT.Core.VfxStream(Seed, 173);
        int n = Budget.Count(_s.Burst);
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.399963f, launch = rnd.Next() * 0.105f, speed = 0.4f + rnd.Next() * 0.83f, lift = rnd.Next(), size = rnd.Next();
            float dt = age - launch;
            if (dt <= 0) continue;
            bool jet = _s.Nova && i % 5 == 0;
            float reach = Math.Min(age * 12, limit * speed * (1 - MathF.Exp(-dt * 3.1f)));
            var dir = jet ? new Vector3(0.16f * MathF.Sin(a), 1.2f + 0.29f * lift, 0.16f * MathF.Cos(a))
                          : new Vector3(MathF.Cos(a), lift * 0.97f - 0.28f, MathF.Sin(a));
            var p = dir * reach;
            p.Y += dt * (2.5f - 5.7f * dt);
            if (p.Y < 0) continue;
            dir.Y -= dt * 0.79f;
            _sparks.Emit(p, dir, 0.009f + 0.019f * size, (0.052f + 0.41f * size) * (1 - 0.73f * Sat(age)), i % 4 != 0 ? _p.Spark : _p.Core, fade * (0.8f + 0.7f * size));
        }
    }

    private void Wave(float age)
    {
        if (_wave == null || age < 0) { _wave?.Show(0, 0); _ring?.Show(0, 0); return; }
        float limit = _s.WaveRadius, radius = Math.Min(limit, age * 12);
        float front = 1 - Smooth((age - limit / 12) / 0.35f);
        _wave.Set("age", age);
        _wave.Set("nova", _s.Nova ? 1f : 0f);
        _wave.Show(radius, front * 0.7f);
        if (_ring == null) return;
        _ring.Set("age", age);
        _ring.Node.Position = new Vector3(0, 0.23f * (0.29f + radius * 0.86f), 0);
        _ring.Node.Rotation = new Vector3(0.28f + age * 0.46f, Seed % 7, 0);
        _ring.Show(radius * 0.92f, front * 0.5f);
    }

    /// <summary>Đèn: le lói theo tia dẫn, chớp mạnh khi chạm rồi nhấp nháy 30 nhịp/giây (strobe của arcLightning.js).</summary>
    private void Light(float t, float age)
    {
        if (_light == null) return;
        float strobe = 0.65f + 0.35f * MathF.Sin(MathF.Floor(t * 30) * 13.7f);
        float energy = age < 0 ? 0.8f * Sat((t - Launch) / Flight) : 3.5f * _s.Strength * (1 - Smooth(age / 0.32f)) * strobe;
        _light.LightEnergy = energy;
        _light.Visible = energy > 0.01f;
    }
}
