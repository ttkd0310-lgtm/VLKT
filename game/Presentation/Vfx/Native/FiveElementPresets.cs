using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Thứ tự trùng <see cref="NativePalette.FiveElements"/>.</summary>
public enum VfxElement { Metal, Water, Wood, Fire, Earth }

/// <summary>Năm quả cầu ngũ hành: cầu năng lượng, quầng sáng và đuôi hạt; vị trí do hiệu ứng dùng nó quyết định mỗi khung.</summary>
public sealed class FiveOrbs
{
    public const int Count = 5;
    private readonly SurfacePart[] _orbs, _halos;

    public FiveOrbs(Func<NativePalette, SurfacePart> orb, Func<NativePalette, SurfacePart> halo)
    {
        _orbs = Array.ConvertAll(NativePalette.ElementOrbs, p => orb(p));
        _halos = Array.ConvertAll(NativePalette.ElementOrbs, p => halo(p));
    }

    public void Place(int i, Vector3 p, float radius, float gain, float t)
    {
        _orbs[i].Node.Position = p;
        _orbs[i].Set("clock", t + i * 3.1f);
        _orbs[i].Show(radius, gain * 0.55f);
        _halos[i].Node.Position = p;
        _halos[i].Show(radius * 6f, gain * 0.2f);
    }
}

/// <summary>
/// Hào quang ngũ hành quanh người (gốc ở chân): năm quả cầu năm màu bay vòng ngang ngực, mỗi quả kéo đuôi hạt thành dải,
/// bụi sáng năm màu bốc lên, đèn thấp đổi màu lần lượt theo hệ. Duy trì tới khi người gọi huỷ.
/// </summary>
public sealed class FiveElementAuraPreset : NativePreset
{
    private const int TailParts = 16, Motes = 50;
    private const float Reach = 1.15f, Speed = 2.1f;
    private readonly FiveOrbs _orbs;
    private readonly SparkBatch _sparks;
    private readonly OmniLight3D? _light;

    public FiveElementAuraPreset()
    {
        _orbs = new FiveOrbs(p => AddOrb(p, 1f), p => AddFlare(p));
        _sparks = AddSparks(FiveOrbs.Count * TailParts + Motes);
        _light = AddLight(Colors.White, 4.5f);
        if (_light != null) _light.Position = new Vector3(0, 0.7f, 0);
    }

    public override float Life => 1f;

    private static Vector3 Orbit(int i, float t, float rise)
    {
        float a = i * MathF.Tau / FiveOrbs.Count + t * Speed;
        float r = Reach * rise;
        return new Vector3(MathF.Cos(a) * r, 0.35f + 0.75f * rise + 0.28f * MathF.Sin(t * 1.7f + i * 1.9f), MathF.Sin(a) * r);
    }

    public override void Tick(float t)
    {
        _sparks.Clear();
        float rise = Smooth(t / 0.6f);
        int tail = Budget.Count(TailParts);
        for (int i = 0; i < FiveOrbs.Count; i++)
        {
            var pal = NativePalette.ElementOrbs[i];
            _orbs.Place(i, Orbit(i, t, rise), 0.13f, rise, t);
            for (int j = 1; j <= tail; j++)
            {
                float u = j / (float)tail, back = MathF.Max(0, t - u * 0.55f);
                var p = Orbit(i, back, Smooth(back / 0.6f));
                var d = Orbit(i, back + 0.02f, rise) - p;
                _sparks.Emit(p, d, 0.045f * (1 - 0.8f * u), 0.17f, u < 0.5f ? pal.Edge : pal.Body, rise * 0.75f * (1 - u) * (1 - u));
            }
        }
        int n = Budget.Count(Motes);
        var rng = new VfxStream(Seed, 5);
        for (int i = 0; i < n; i++)
        {
            float h = (rng.Next() + t * 0.4f) % 1, a = rng.Next() * MathF.Tau + t * 0.8f, r = 0.45f + 0.8f * rng.Next();
            _sparks.Emit(new Vector3(MathF.Cos(a) * r, h * 2.2f, MathF.Sin(a) * r), Vector3.Up, 0.01f, 0.05f, NativePalette.ElementOrbs[i % 5].Spark, rise * 0.6f * MathF.Sin(h * MathF.PI));
        }
        if (_light != null)
        {
            float cycle = t * 0.9f; int k = (int)cycle;
            _light.LightColor = NativePalette.ElementOrbs[k % 5].Light.Lerp(NativePalette.ElementOrbs[(k + 1) % 5].Light, Smooth(cycle - k));
            _light.LightEnergy = rise * 1.3f;
        }
        _sparks.Flush();
    }
}

/// <summary>
/// Ngũ hành tụ về người (gốc ở chân): năm quả cầu mọc từ đất quanh người, xoáy ốc vào ngang ngực càng lúc càng nhanh.
/// <c>merge</c>: tới nơi thì nhập làm một và loé sáng rồi tắt (chiêu hoà ngũ hành); không thì giữ quay sát người tới khi huỷ (gồng).
/// </summary>
public sealed class FiveElementGatherPreset : NativePreset
{
    private const int TailParts = 14, FlashSparks = 50;
    private const float FlashSeconds = 0.5f;
    private readonly float _wind;
    private readonly bool _merge;
    private readonly FiveOrbs _orbs;
    private readonly SurfacePart _flash;
    private readonly SparkBatch _sparks;
    private readonly OmniLight3D? _light;

    public FiveElementGatherPreset(float windUp, bool merge)
    {
        _wind = windUp; _merge = merge;
        _orbs = new FiveOrbs(p => AddOrb(p, 1f), p => AddFlare(p));
        _flash = AddFlare(NativePalette.Metal, 2f);
        _sparks = AddSparks(FiveOrbs.Count * TailParts + FlashSparks);
        _light = AddLight(new Color("fff0d8"), 5f);
        if (_light != null) _light.Position = new Vector3(0, 0.9f, 0);
    }

    public override float Life => _merge ? _wind + FlashSeconds : _wind;

    private Vector3 Path(int i, float t)
    {
        float k = Sat(t / _wind), a = i * MathF.Tau / FiveOrbs.Count + 5.5f * k * k + 2.4f * t;
        float r = Mathf.Lerp(2.3f, _merge ? 0f : 0.62f, Smooth(k));
        return new Vector3(MathF.Cos(a) * r, 0.1f + 1.15f * Smooth(k * 1.1f), MathF.Sin(a) * r);
    }

    public override void Tick(float t)
    {
        _sparks.Clear();
        float after = t - _wind, gain = Smooth(t / 0.2f) * (_merge ? 1 - Smooth(after / 0.08f) : 1);
        int tail = Budget.Count(TailParts);
        for (int i = 0; i < FiveOrbs.Count; i++)
        {
            var pal = NativePalette.ElementOrbs[i];
            _orbs.Place(i, Path(i, t), 0.1f + 0.06f * Sat(t / _wind), gain, t);
            for (int j = 1; j <= tail && gain > 0.01f; j++)
            {
                float u = j / (float)tail, back = t - u * 0.4f;
                if (back < 0) break;
                var p = Path(i, back);
                _sparks.Emit(p, Path(i, back + 0.02f) - p, 0.04f * (1 - 0.75f * u), 0.2f, u < 0.5f ? pal.Edge : pal.Body, gain * 0.75f * (1 - u) * (1 - u));
            }
        }
        float flash = _merge && after > -0.05f ? Smooth((after + 0.05f) / 0.05f) * MathF.Exp(-MathF.Max(0, after) * 9) : 0;
        _flash.Node.Position = new Vector3(0, 1.2f, 0);
        _flash.Show(1.1f + 0.8f * Sat(after / 0.2f), flash * 0.4f);
        if (_merge && after > 0) Scatter(after);
        if (_light != null) _light.LightEnergy = gain * 1.2f * Sat(t / _wind) + 1.4f * flash;
        _sparks.Flush();
    }

    private void Scatter(float after)
    {
        int n = Budget.Count(FlashSparks);
        var rng = new VfxStream(Seed, 9);
        float k = Sat(after / FlashSeconds), reach = 1.7f * (1 - MathF.Exp(-after * 7));
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.39996f, y = rng.Next() * 1.6f - 0.5f;
            var d = new Vector3(MathF.Cos(a), y, MathF.Sin(a)).Normalized();
            _sparks.Emit(new Vector3(0, 1.2f, 0) + d * reach * (0.5f + 0.6f * rng.Next()), d, 0.014f, 0.12f, NativePalette.ElementOrbs[i % 5].Edge, 0.9f * (1 - k));
        }
    }
}

/// <summary>
/// Quang cầu bay thuộc một hệ: cầu sáng cách đất 0.8 m, đuôi hạt để lại trong không gian thế giới. Mỗi quả dựng ra lấy hệ kế tiếp,
/// nên một loạt năm quả luôn đủ năm hệ. Duy trì tới khi người gọi huỷ.
/// </summary>
public sealed class FiveElementMissilePreset : NativePreset
{
    private const int TrailPoints = 26, Shed = 26;
    private const float TrailStep = 0.09f, Height = 0.8f;
    private static int _next;
    private readonly NativePalette _p = NativePalette.ElementOrbs[_next++ % 5];
    private readonly SurfacePart _orb, _halo;
    private readonly SparkBatch _trail;
    private readonly OmniLight3D? _light;
    private readonly Vector3[] _history = new Vector3[TrailPoints];
    private int _filled;

    public FiveElementMissilePreset()
    {
        _orb = AddOrb(_p, 1f);
        _halo = AddFlare(_p, 1f);
        _orb.Node.Position = _halo.Node.Position = new Vector3(0, Height, 0);
        _trail = AddSparks(TrailPoints + Shed);
        _trail.Node.TopLevel = true;
        _light = AddLight(_p.Light, 3.5f);
        if (_light != null) _light.Position = new Vector3(0, Height, 0);
    }

    public override float Life => 1f;

    public override void Tick(float t)
    {
        _trail.Clear();
        float gain = Smooth(t / 0.1f), pulse = 1 + 0.06f * MathF.Sin(t * 19);
        _orb.Set("clock", t);
        _orb.Show(0.26f * pulse, 0.6f * gain);
        _halo.Show(1.5f * pulse, 0.28f * gain);
        if (_light != null) _light.LightEnergy = 1.7f * gain;
        if (Root.IsInsideTree()) Trail(t, gain);
        _trail.Flush();
    }

    private void Trail(float t, float gain)
    {
        var here = Root.GlobalTransform * new Vector3(0, Height, 0);
        if (_filled == 0) { Array.Fill(_history, here); _filled = 1; }
        if (here.DistanceTo(_history[1]) >= TrailStep)
        {
            for (int i = TrailPoints - 1; i > 0; i--) _history[i] = _history[i - 1];
            _filled = Math.Min(TrailPoints, _filled + 1);
        }
        _history[0] = here;
        for (int i = 1; i < _filled; i++)
        {
            float u = i / (float)TrailPoints;
            _trail.Emit(_history[i], _history[i - 1] - _history[i], 0.13f * (1 - u) * (1 - u) + 0.01f, 0.15f, u < 0.5f ? _p.Edge : _p.Body, gain * 0.7f * (1 - u));
        }
        var rng = new VfxStream(Seed, 91);
        int n = Budget.Count(Shed);
        for (int i = 0; i < n; i++)
        {
            float k = (rng.Next() + t * 1.6f) % 1;
            var p = _history[Math.Min(_filled - 1, (int)(k * TrailPoints))] + new Vector3(rng.Next() - 0.5f, rng.Next() - 0.5f - 0.7f * k, rng.Next() - 0.5f) * 0.55f;
            _trail.Emit(p, Vector3.Down, 0.013f, 0.05f, _p.Spark, gain * (1 - k) * 0.7f);
        }
    }
}

/// <summary>
/// Ngũ hành nổ tại điểm đích: năm luồng sáng năm màu xoáy từ trên cao chập vào một điểm, loé trắng, rồi năm chùm hạt mỗi hệ một hướng
/// phụt lên và rơi xuống, bụi mỏng tản quanh. Sáng nhất ngay khung đầu vì sát thương tới sau 0.06 s.
/// </summary>
public sealed class FiveElementBurstPreset : NativePreset
{
    private const int PerPlume = 34, StreamParts = 28, Puffs = 14;
    private const float Reach = 3.9f, Seconds = 1.1f;
    private readonly SparkBatch _sparks;
    private readonly BillboardBatch _dust;
    private readonly SurfacePart _flash;
    private readonly OmniLight3D? _light;
    private bool _shaken;

    public FiveElementBurstPreset()
    {
        _dust = AddSmoke(Budget.Count(Puffs), new Color(0.45f, 0.43f, 0.42f), new Color(0.8f, 0.7f, 0.5f));
        _flash = AddFlare(NativePalette.Metal, 2f);
        _sparks = AddSparks(5 * (PerPlume + StreamParts));
        _light = AddLight(new Color("fff2da"), Reach + 3f);
        if (_light != null) _light.Position = new Vector3(0, 1.6f, 0);
    }

    public override float Life => Seconds;

    public override void Tick(float t)
    {
        if (!_shaken) { _shaken = true; NativeVfxJuice.Shake(Root, 0.05f); }
        _sparks.Clear(); _dust.Clear();
        _dust.Material.SetShaderParameter(Interned.Name("clock"), t);
        float flash = MathF.Exp(-t * 8);
        _flash.Node.Position = new Vector3(0, 0.9f, 0);
        _flash.Show(1.2f + 1f * Sat(t / 0.15f), 0.6f * flash);
        if (_light != null) _light.LightEnergy = 4f * MathF.Exp(-t * 5);
        Streams(t);
        Plumes(t);
        int n = Budget.Count(Puffs);
        var rng = new VfxStream(Seed, 21);
        for (int i = 0; i < n; i++)
        {
            float a = i * MathF.Tau / n + rng.Next() * 0.4f, r = Reach * 0.7f * (1 - MathF.Exp(-t * 4)) * (0.6f + 0.5f * rng.Next()), s = 0.7f + 1.5f * t;
            _dust.Emit(new Vector3(MathF.Cos(a) * r, 0.25f + 0.5f * t, MathF.Sin(a) * r), s, s, new Color(rng.Next(), 0.34f * Smooth(t / 0.08f) * (1 - Smooth(t / Seconds)), Sat(t), 0));
        }
        _sparks.Flush(); _dust.Flush();
    }

    private void Streams(float t)
    {
        int parts = Budget.Count(StreamParts);
        float fade = 1 - Smooth((t - 0.1f) / 0.35f);
        if (fade <= 0) return;
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < parts; j++)
            {
                float u = j / (float)parts, h = 5.5f * u * (1 - 0.5f * Sat(t / 0.45f));
                Vector3 At(float y) { float a = i * MathF.Tau / 5 + y * 1.1f - t * 9; float r = 0.12f + 0.2f * y; return new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r); }
                var p = At(h);
                _sparks.Emit(p, At(h + 0.05f) - p, 0.075f * (1 - 0.6f * u), 0.26f, NativePalette.ElementOrbs[i].Edge, 0.85f * fade * (1 - u));
            }
    }

    private void Plumes(float t)
    {
        int n = Budget.Count(PerPlume);
        var rng = new VfxStream(Seed, 22);
        for (int i = 0; i < 5; i++)
        {
            var pal = NativePalette.ElementOrbs[i];
            for (int j = 0; j < n; j++)
            {
                float a = (i + (rng.Next() - 0.5f) * 0.75f) * MathF.Tau / 5, speed = (0.35f + 0.65f * rng.Next()) * Reach / 0.85f, up = 3f + 3.4f * rng.Next();
                float y = 0.3f + up * t - 5.2f * t * t;
                if (y < 0) continue;
                var d = new Vector3(MathF.Cos(a) * speed, up - 10.4f * t, MathF.Sin(a) * speed);
                _sparks.Emit(new Vector3(MathF.Cos(a) * speed * t, y, MathF.Sin(a) * speed * t), d, 0.022f, 0.15f, j % 3 == 0 ? pal.Core : pal.Edge, 0.7f * (1 - Sat(t / Seconds)));
            }
        }
    }
}