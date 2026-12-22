using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Khối tụ lôi khi gồng (gather của Eteru, combat/accents.js): cầu năng lượng phồng theo nhịp gồng, vầng điện 9 cành quanh cầu,
/// tia lửa xoáy hút vào tâm theo góc vàng, đèn sáng dần. Duy trì tới khi người gọi huỷ.
/// </summary>
public sealed class ChargeOrbPreset : NativePreset
{
    private const float Reach = 0.5f, WindUp = 0.6f;
    private readonly NativePalette _p = NativePalette.Thunder;
    private readonly DischargeMesh _mesh;
    private readonly SparkBatch _sparks;
    private readonly LightningDraw _bolts;
    private readonly SurfacePart _orb;
    private readonly OmniLight3D? _light;
    private readonly float[] _samples;

    public ChargeOrbPreset()
    {
        _mesh = AddDischarge(_p);
        _sparks = AddSparks(48);
        _bolts = new LightningDraw(_mesh, _sparks, Budget, _p);
        _orb = AddOrb(_p, 1f);
        _light = AddLight(_p.Light, 5f);
        var rng = new VfxStream(Seed, 11);
        _samples = new float[Budget.Count(40)];
        for (int i = 0; i < _samples.Length; i++) _samples[i] = rng.Next();
    }

    public override float Life => WindUp;

    public override void Tick(float t)
    {
        _mesh.Reset(); _sparks.Clear();
        _bolts.Begin(t);
        float wind = Sat(t / WindUp), gain = Smooth(wind);
        float size = Reach * (0.53f + 0.67f * wind) * (1 + 0.045f * MathF.Sin(t * 13));
        _orb.Set("clock", t);
        _orb.Node.Visible = true;
        _orb.Node.Scale = Vector3.One * size * 0.42f;
        _orb.Set("gain", 0.4f + 0.6f * gain);
        _bolts.Corona(Vector3.Zero, (0.22f + 0.78f * wind) * Reach * 1.3f, gain, Seed + 718, 9);
        for (int j = 0; j < _samples.Length; j++)
        {
            float a = j * 2.39996f + wind * 3.1f, rnd = _samples[j], k = (t * 0.93f + rnd) % 1;
            float spread = Reach * 2.2f * (0.08f + MathF.Pow(1 - k, 1.37f));
            var d = new Vector3(MathF.Sin(a), MathF.Cos(a) * 1.14f, MathF.Sin(7 * a) * 0.69f);
            // Hạt bay vào tâm: hướng vệt ngược với d.
            _sparks.Emit(d * spread, -d, 0.008f + 0.01f * rnd, 0.024f + spread * 0.09f, j % 2 == 1 ? _p.Spark : _p.Core, gain * (1.2f + k));
        }
        if (_light != null) _light.LightEnergy = gain * 2.35f * (0.85f + 0.15f * MathF.Sin(t * 31));
        _mesh.Flush(); _sparks.Flush();
    }
}

/// <summary>
/// Cầu sét bay (đạn): cầu nhỏ với vầng điện lách tách, phía sau kéo một dải sét đuôi và tia lửa rơi lại trong không gian thế giới
/// (đuôi không quay theo đạn). Duy trì tới khi người gọi huỷ.
/// </summary>
public sealed class LightningOrbMissilePreset : NativePreset
{
    private const int TrailPoints = 17;
    private const float TrailStep = 0.14f;
    private readonly NativePalette _p = NativePalette.Thunder;
    private readonly DischargeMesh _mesh, _trailMesh;
    private readonly SparkBatch _sparks, _trailSparks;
    private readonly LightningDraw _bolts;
    private readonly SurfacePart _orb, _flare;
    private readonly OmniLight3D? _light;
    private readonly Vector3[] _history = new Vector3[TrailPoints];
    private readonly Vector3[] _trail = new Vector3[TrailPoints];
    private int _filled;

    public LightningOrbMissilePreset()
    {
        _mesh = AddDischarge(_p);
        _sparks = AddSparks(24);
        _bolts = new LightningDraw(_mesh, _sparks, Budget, _p);
        _orb = AddOrb(_p, 0.3f);
        _flare = AddFlare(_p, 1.6f);
        _trailMesh = AddDischarge(_p, 1.8f);
        _trailMesh.Node.TopLevel = true;
        _trailSparks = AddSparks(48);
        _trailSparks.Node.TopLevel = true;
        _light = AddLight(_p.Light, 6f);
    }

    public override float Life => 1f;

    public override void Tick(float t)
    {
        _mesh.Reset(); _sparks.Clear(); _trailMesh.Reset(); _trailSparks.Clear();
        _bolts.Begin(t);
        float gain = Smooth(t / 0.08f);
        _orb.Node.Visible = true;
        _orb.Set("clock", t);
        _orb.Set("gain", gain);
        _flare.Show(1f, 0.55f * gain * (0.8f + 0.2f * MathF.Sin(t * 47)));
        _bolts.Corona(Vector3.Zero, 0.75f, 0.9f * gain, Seed + (uint)(t * 9), 5);
        Trail(t, gain);
        if (_light != null) _light.LightEnergy = 2.2f * gain * (0.65f + 0.35f * MathF.Sin(MathF.Floor(t * 30) * 13.7f));
        _mesh.Flush(); _sparks.Flush(); _trailMesh.Flush(); _trailSparks.Flush();
    }

    private void Trail(float t, float gain)
    {
        if (!Root.IsInsideTree()) return;
        var here = Root.GlobalPosition;
        if (_filled == 0) { for (int i = 0; i < TrailPoints; i++) _history[i] = here; _filled = 1; }
        // Mỗi khi đi thêm TrailStep mét thì đẩy lịch sử; điểm đầu luôn bám tâm cầu.
        if (here.DistanceTo(_history[1]) >= TrailStep)
        {
            for (int i = TrailPoints - 1; i > 0; i--) _history[i] = _history[i - 1];
            _filled = Math.Min(TrailPoints, _filled + 1);
        }
        _history[0] = here;
        int tick = (int)MathF.Floor(t * 22);
        for (int i = 0; i < TrailPoints; i++)
        {
            float u = i / (float)(TrailPoints - 1);
            var jitter = new Vector3(MathF.Sin(i * 7.3f + tick * 1.7f), MathF.Cos(i * 5.1f + tick * 2.3f), MathF.Sin(i * 3.7f - tick * 1.1f));
            _trail[i] = _history[i] + jitter * (0.16f * u);
        }
        if (_filled > 2) _trailMesh.Draw(_trail, (_filled - 1) / (float)(TrailPoints - 1), 0.24f, 0.95f * gain, 0.9f, 0.05f);
        var rng = new VfxStream(Seed, 91);
        for (int i = 1; i < _filled; i++)
        {
            float r = rng.Next(), fall = (t * 1.7f + r) % 1;
            var p = _history[i] + new Vector3(rng.Next() - 0.5f, -fall * 0.6f, rng.Next() - 0.5f) * 0.5f;
            _trailSparks.Emit(p, Vector3.Down + new Vector3(r - 0.5f, 0, 0), 0.012f, 0.06f, i % 3 == 0 ? _p.Core : _p.Spark, gain * (1 - fall) * (1 - i / (float)TrailPoints) * 1.6f);
        }
    }
}
