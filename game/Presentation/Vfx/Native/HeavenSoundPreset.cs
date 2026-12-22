using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Thiên Âm Trấn Hồn: những vòng khí khổng lồ xoay quanh người đàn thành một quả cầu âm thanh, mỗi nhịp siết lại rồi nổ ra vòm sóng âm quét tới đúng mép vùng.
/// Người trúng bị hai vòng khí ép vào ngực, hồn trắng bật khỏi xác rồi bị trấn trở lại. Nhịp thứ bảy, mười bốn nặng hơn. Đủ khúc: cầu khí thu về người đàn
/// (hồi sinh lực) rồi nổ ba vòm liền nhau; bị ngắt thì tan ngay.
/// </summary>
public sealed class HeavenSoundPreset : SongPreset
{
    private const int HeavyEvery = 7, Rings = 6, Domes = 4, Fronts = 5, Motes = 60;
    private const float Height = 1.9f, HitSeconds = 0.55f;
    private readonly SolidBatch _domes, _rings, _fronts, _grips;
    private readonly BillboardBatch _souls;
    private readonly SparkBatch _motes;
    private readonly OmniLight3D? _light;

    public HeavenSoundPreset(float reach) : base(0.6f, reach, 0.35f, 1.35f)
    {
        _domes = Shaded(Domes, SongMeshes.Dome, SongShaders.Dome, "Domes", 1);
        _rings = Qi(Rings * 2, QiLook.Heaven, 0.30f, sweep: true, name: "Rings");
        _fronts = Qi(Fronts * 4, QiLook.Heaven, 0.26f, sweep: true, name: "Fronts");
        _grips = Qi(MaxVictims * 2, QiLook.Heaven, 0.45f, sweep: true, name: "Grips");
        _souls = Boards(MaxVictims, SongShaders.Soul, "Souls", 2);
        _motes = Dust(Motes);
        _light = AddLight(new Color("e2f1ea"), 11);
    }

    private bool Heavy => Beats > 0 && Beats % HeavyEvery == 0;

    protected override void OnBeat()
    {
        if (Heavy) NativeVfxJuice.Shake(Root, 0.07f);
    }

    protected override void OnEnd()
    {
        if (Finished) NativeVfxJuice.Shake(Root, 0.14f);
    }

    protected override void Sing(float t)
    {
        if (Root.IsInsideTree()) Root.GlobalBasis = Basis.Identity;
        float end = t - EndAt, age = t - BeatAt;
        bool ending = end > 0, finale = ending && Finished;
        float live = Smooth(t / 0.5f) * (!ending ? 1 : 1 - Smooth((end - (finale ? 0.25f : 0)) / 0.3f));
        float draw = Beats == 0 ? Smooth(t / 0.6f) : Smooth((age - Interval * 0.4f) / (Interval * 0.55f));
        float flash = Beats > 0 ? MathF.Exp(-age * 6) * (Heavy ? 1.4f : 1) : 0;
        Sphere(t, live, finale ? Smooth(end / 0.45f) : 0, draw, flash);
        // Vòm của nhịp trước vẫn đang tan khi nhịp mới nổ.
        if (Beats > 0) Burst(age, Beats, Heavy ? 1.3f : 1);
        if (Beats > 1) Burst(age + Interval, Beats - 1, (Beats - 1) % HeavyEvery == 0 ? 1.3f : 1);
        if (finale)
            for (int i = 0; i < 2; i++) Burst(end - 0.4f - 0.18f * i, 900 + i, 1.5f - 0.2f * i);
        for (int i = 0; i < Victims.Count; i++) Seize(i, Victims[i], t - StruckAt);
        Drift(t, live, finale ? end : -1);
        if (_light != null) { _light.Position = Vector3.Up * 2.6f; _light.LightEnergy = live * (0.5f + 1.4f * flash); }
    }

    /// <summary>Quả cầu khí: các vòng lớn xoay lệch trục nhau, siết vào khi lấy đà và bật nở ở nhịp.</summary>
    private void Sphere(float t, float live, float gather, float draw, float flash)
    {
        float size = (3.1f - 0.55f * draw + 0.45f * flash) * (0.5f + 0.5f * Smooth(t / 0.6f)) * (1 - 0.8f * gather);
        for (int i = 0; i < Rings; i++)
        {
            float spin = (i % 2 == 0 ? 1 : -1) * t * (1.5f + 0.22f * i) + i * 1.7f, r = size * (1 - 0.07f * i);
            var tilt = Basis.FromEuler(new Vector3(0.95f * MathF.Sin(i * 2.1f + t * 0.35f), i * 1.05f, 0.95f * MathF.Cos(i * 1.3f + t * 0.28f)));
            float span = (i % 2 == 0 ? 1 : -1) * 3.6f;
            Arc(_rings, Vector3.Up * Height, tilt, spin, span, r, 0.12f, live * (0.62f + 0.35f * flash), 0, i * 0.17f);
            Arc(_rings, Vector3.Up * Height, tilt, spin + MathF.PI, span * 0.6f, r * 0.93f, 0.1f, live * (0.35f + 0.4f * flash), 0, i * 0.17f + 0.4f);
        }
    }

    /// <summary>Vòm sóng âm nở từ người đàn tới đúng Reach, chân vòm là các vệt khí đuổi nhau.</summary>
    private void Burst(float age, int beat, float power)
    {
        float travel = MathF.Min(0.42f, Interval * 0.75f), k = Sat(age / travel), gone = Sat((age - travel * 0.55f) / (travel * 0.45f + 0.28f));
        if (age < 0 || gone >= 1) return;
        var rng = new VfxStream(Seed + 57, beat);
        float r = 1.2f + (Reach - 1.2f) * (1 - MathF.Pow(1 - k, 2.2f)), seed = rng.Next(), turn = rng.Next() * MathF.Tau;
        _domes.Emit(new Transform3D(Basis.FromScale(new Vector3(r, r * 0.42f, r)), Vector3.Zero), new Color(seed, MathF.Min(1.3f, power), gone, k));
        float way = beat % 2 == 0 ? 1 : -1;
        for (int i = 0; i < Fronts; i++)
        {
            float a = turn + i * MathF.Tau / Fronts + way * 1.3f * k;
            var p = Radial(a, 0, r);
            Arc(_fronts, Vector3.Up * (Floor(p.X, p.Z) + 0.35f), Flat, a, way * 1.75f, r, 0.6f * power, 0.8f, gone, (seed + i * 0.21f) % 1);
        }
    }

    private static readonly Basis Flat = Basis.Identity;

    /// <summary>Một nạn nhân: hai vòng khí chéo nhau ép vào ngực ngay lúc trúng, hồn bật lên rồi bị dìm về xác.</summary>
    private void Seize(int index, Vector3 foot, float age)
    {
        if (age > HitSeconds) return;
        var rng = new VfxStream(Seed + 331, Beats * 32 + index);
        float seed = rng.Next(), yaw = rng.Next() * MathF.Tau, size = Heavy ? 1.35f : 1;
        float shut = Smooth(age / 0.2f), gone = Sat((age - 0.16f) / 0.3f);
        var chest = foot + Vector3.Up * 1.15f;
        for (int s = -1; s <= 1; s += 2)
            Arc(_grips, chest, new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, s * 0.75f), s * (yaw + 4.5f * age), s * 4.6f, (1.35f - 0.75f * shut) * size, 0.12f, 1, gone, (seed + s * 0.3f + 1) % 1);
        // Bật lên nhanh, bị kéo về chậm dần rồi biến mất trong xác.
        float rise = MathF.Sin(MathF.PI * MathF.Pow(Sat(age / 0.46f), 0.55f));
        _souls.Emit(foot + new Vector3(0.12f * MathF.Sin(age * 60 + seed * 9) * (1 - shut), 0.9f + 0.9f * rise * size, 0), 1.9f * size, (1.2f + 1.9f * rise) * size, new Color(seed, 0.95f * MathF.Min(1, rise * 1.6f), 0, 0));
    }

    /// <summary>Bụi sáng bị nhịp đẩy ra xa; ở đoạn kết thì chảy ngược về người đàn.</summary>
    private void Drift(float t, float live, float end)
    {
        for (int i = 0, n = Budget.Count(Motes); i < n; i++)
        {
            var rng = new VfxStream(Seed + 5, i);
            float a = rng.Next() * MathF.Tau, k = (rng.Next() + t * 0.55f) % 1, y = 0.2f + 2.4f * rng.Next(), r = 1.2f + (Reach - 1.4f) * k;
            float shown = live * MathF.Sin(k * MathF.PI);
            var p = Radial(a, y, r);
            var dir = Radial(a, 0, 1);
            if (end >= 0)
            {
                float pull = Smooth(end / 0.55f);
                p = p.Lerp(Vector3.Up * 1.2f, pull);
                shown = 1 - Smooth((end - 0.4f) / 0.2f);
            }
            _motes.Emit(p, dir, 0.012f, 0.12f, new Color("eaf6ee"), 0.7f * shown);
        }
    }
}
