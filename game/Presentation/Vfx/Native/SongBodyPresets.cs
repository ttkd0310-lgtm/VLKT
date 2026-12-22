using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Vật nhẹ bay kèm khí kình.</summary>
public enum QiMote { Drop, Petal, Feather }

/// <summary>
/// Khí quấn trên người: màu, độ cao giữa vùng quấn (0..1 chiều cao người), nửa bề rộng vùng quấn, số cung, độ nhô khỏi thân (m), tốc độ quay (rad/s, âm = ngược),
/// loại vật bay kèm và số lượng. Fall: vật rơi dần khỏi người. Pulse: loé theo chu kỳ (giây). Flare: loé khi buff phát huy.
/// </summary>
public sealed record QiBind(QiLook Look, float Height, float Band, int Arcs, float Lift, float Turn, QiMote Mote, int Motes, bool Fall = false, float Pulse = 0, bool Flare = false);

/// <summary>Khí kình quấn quanh một phần thân suốt thời gian buff / debuff; lúc đầu khép từ ngoài vào, lúc hết thì bung ra và tan.</summary>
public sealed class QiBindPreset : BodyPreset
{
    private readonly QiBind _b;
    private readonly SolidBatch _qi, _motes;

    public QiBindPreset(QiBind bind)
    {
        _b = bind;
        _qi = Qi(bind.Arcs, bind.Look, 0.34f, sweep: true);
        _motes = bind.Mote switch
        {
            QiMote.Petal => Plumes(bind.Motes, SongMeshes.Petal, PlumeLook.Peach, "Petals"),
            QiMote.Feather => Plumes(bind.Motes, SongMeshes.Feather, PlumeLook.Raven, "Feathers"),
            _ => Solids(bind.Motes, ElementMeshes.Drop, ClearDrop, "Drops"),
        };
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        var rng = new VfxStream(Seed, 3);
        float leave = Leaving(t), close = 1 - Smooth(t / 0.35f), flash = 0;
        if (_b.Pulse > 0) flash = MathF.Exp(-(t % _b.Pulse) * 6);
        if (_b.Flare) flash = MathF.Max(flash, MathF.Exp(-(t - ProcAt) * 5));
        for (int i = 0, n = Amount(_b.Arcs); i < n; i++)
        {
            float k = _b.Arcs > 1 ? i / (float)(_b.Arcs - 1) * 2 - 1 : 0, h = _b.Height + _b.Band * k, seed = rng.Next();
            float a = t * _b.Turn * (0.8f + 0.4f * rng.Next()) + i * 2.4f, r = Girth(Math.Min(h, 0.8f)) + _b.Lift + 0.8f * close + 0.6f * leave + 0.12f * flash;
            var tilt = Basis.FromEuler(new Vector3(0.36f * (rng.Next() - 0.5f), 0, 0.36f * (rng.Next() - 0.5f)));
            Arc(_qi, Vector3.Up * h * BodyHeight, tilt, a, (2.5f + 1.3f * rng.Next()) * MathF.Sign(-_b.Turn), r, 0.12f + 0.1f * flash, shown * (0.7f + 0.5f * flash), leave * 0.8f, seed);
        }
        for (int i = 0, n = Amount(_b.Motes); i < n; i++)
        {
            float a = rng.Next() * MathF.Tau, h = _b.Height + _b.Band * (rng.Next() * 2 - 1) * 1.3f, seed = rng.Next(), size = 1, lift = _b.Lift * (0.7f + 0.7f * rng.Next());
            if (_b.Fall)
            {
                float k = (seed + t * (0.35f + 0.25f * rng.Next())) % 1;
                h = Mathf.Lerp(h + 0.05f, 0.02f, k * k);
                size = MathF.Sin(MathF.PI * MathF.Pow(k, 0.6f));
                lift += 0.22f * k;
            }
            a += t * _b.Turn * (0.6f + 0.5f * rng.Next());
            var at = Skin(a, Math.Clamp(h, 0.01f, 1.2f), lift + 0.9f * close + 0.7f * leave);
            if (_b.Mote == QiMote.Drop) _motes.Emit(new Transform3D(Basis.FromScale(new Vector3(1, 1.4f, 1) * 0.045f * size * shown), at), new Color(seed, 0.1f, 1, 0));
            else _motes.Emit(Tumble(at, (_b.Mote == QiMote.Petal ? 0.17f : 0.30f) * size, seed, t), new Color(seed, shown, 0.2f * flash, 0));
        }
    }
}

/// <summary>Thiên Âm hộ thể: màng nước mỏng ôm sát người, bị đánh thì gợn sóng ở phía bị đánh, hết thì tan từ ngoài.</summary>
public sealed class WaterFilmPreset : BodyPreset
{
    private readonly SolidBatch _film, _drops;

    public WaterFilmPreset()
    {
        _film = Shaded(1, GuMeshes.Shell, SongShaders.Film, "Film", 2);
        _drops = Solids(10, ElementMeshes.Drop, ClearDrop, "Drops");
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        float r = Girth(0.5f) + 0.28f, half = BodyHeight * 0.56f, side = 0;
        if (ProcTarget is { } from && Root.IsInsideTree())
        {
            var p = Root.ToLocal(from);
            side = MathF.Atan2(p.Z, p.X);
        }
        _film.Emit(new Transform3D(Basis.FromScale(new Vector3(r, half, r) * (1 + 0.15f * Leaving(t))), Vector3.Up * half), new Color(Seed % 97 / 97f, shown, Sat((t - ProcAt) / 0.6f), side));
        for (int i = 0; i < 10; i++)
        {
            var rng = new VfxStream(Seed, i);
            float k = (rng.Next() + t * 0.6f) % 1;
            var at = Radial(rng.Next() * MathF.Tau, BodyHeight * (0.75f - 0.75f * k * k), r * (0.9f + 0.15f * k));
            _drops.Emit(new Transform3D(Basis.FromScale(new Vector3(1, 1.6f, 1) * 0.035f * MathF.Sin(k * MathF.PI) * shown), at), new Color(rng.Next(), 0.1f, 1, 0));
        }
    }
}
