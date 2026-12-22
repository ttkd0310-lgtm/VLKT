using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Vô Ảnh Ma Cổ: vùng tiến chậm về trước. Mỗi giây một tấm lưới tơ căng trên các cọc tơ quanh tâm đợt đó, mép đúng bán kính sát thương; cổ trùng gần
/// trong suốt bò trong vùng; giữa vùng là con Ma Cổ lớn bò chậm theo, trước mỗi đợt nó chồm lên rồi giáng xuống đúng lúc sát thương nổ: sương đen
/// dội ra tới mép, móng bóng ma đâm từ đất lên quanh từng người trúng và tơ bật từ lưới vào họ. Lưới đứng yên trên đất trong khi vùng (nút hiệu ứng) đi tiếp.
/// </summary>
public sealed class ShadowWebPreset : GuZonePreset
{
    private const int Spokes = 14, Rings = 4, Webs = 3, Beetles = 5, Talons = 5, MaxVictims = 8, Puffs = 26, Shards = 44;
    private const float Weave = 0.55f, Linger = 1.15f;
    private readonly float _speed, _interval;
    private readonly int _waves;
    private const float MatronSize = 2.8f, Rear = 0.42f;
    private readonly SolidBatch _silk, _bugs, _matron, _talons, _shards;
    private readonly BillboardBatch _mist, _surge;
    private readonly SparkBatch _eyes;
    private readonly OmniLight3D? _light;
    private int _slams;

    /// <param name="speed">Tốc độ vùng tiến (m/s) dọc +X của nút.</param>
    public ShadowWebPreset(float radius, float speed, float interval, int waves) : base(radius)
    {
        _speed = speed; _interval = interval; _waves = waves;
        _silk = Threads((Spokes * (Rings + 3)) * Webs + 8 * 5, new("aebf9e"), new("e4f5d0"), "Web");
        _bugs = Insects(Beetles, GuMeshes.Beetle, GuLook.Shadow, "Shadows", ghost: true);
        _matron = Insects(1, GuMeshes.Matron, GuLook.Matron, "Matron", ghost: true, shadows: true);
        _matron.Material.SetShaderParameter("ghost", 0.3f);
        _matron.Material.SetShaderParameter("pattern", 1f);
        _matron.Material.SetShaderParameter("gait", 5f);
        _talons = Insects(Talons * MaxVictims, GuMeshes.Talon, GuLook.Matron, "Talons", ghost: true);
        _talons.Material.SetShaderParameter("ghost", 0.12f);
        _shards = Solids(Math.Max(16, Budget.Count(Shards)), ElementMeshes.Drop, ShadowDrop, "Shards");
        _mist = Mist(Math.Max(12, Budget.Count(24)), new("10180f"), new("2f4630"));
        _surge = Mist(Math.Max(14, Budget.Count(Puffs)), new("0d140d"), new("3d5a3c"));
        _eyes = Dust(24);
        _light = AddLight(new("a9d88a"), 5f);
    }

    protected override float Outro => 1.1f;

    protected override void DrawZone(float t, float leave)
    {
        var ground = GroundNow(12, Radius * 1.45f);
        float alive = 1 - leave;
        int first = Math.Max(0, (int)MathF.Floor((t - Linger) / _interval) - 1);
        for (int w = first; w < Math.Min(_waves, first + 4); w++) Web(t, w, alive, ground);
        Matron(t, alive, leave, ground);
        Surge(t, alive, ground);
        var rng = new VfxStream(Seed, 2);
        for (int i = 0; i < Beetles; i++)
        {
            float a = MathF.Tau * i / Beetles + rng.Next(), r = Radius * (0.25f + 0.6f * rng.Next()), w = 0.25f + 0.25f * rng.Next(), size = 0.85f + 0.45f * rng.Next();
            Vector2 At(float s) => new(MathF.Cos(a + s * w) * r + 0.4f * MathF.Sin(s * 1.3f + a), MathF.Sin(a + s * w) * r);
            var p = At(t); var q = At(t + 0.05f);
            float show = Smooth((t - 0.1f * i) / 0.5f) * alive;
            _bugs.Emit(Pose(new Vector3(p.X, ground(p.X, p.Y) + 0.02f, p.Y), new Vector3(q.X - p.X + _speed * 0.05f, 0, q.Y - p.Y), Vector3.Up, size * show), new Color(rng.Next(), 0.06f, 0.8f, 0));
        }
        for (int i = 0, n = Math.Max(12, Budget.Count(24)); i < n; i++)
        {
            float a = rng.Next() * MathF.Tau - t * 0.35f, r = (Radius - 1.1f) * MathF.Sqrt(rng.Next()), s = 2.2f + rng.Next();
            var p = Radial(a, 0, r);
            _mist.Emit(new Vector3(p.X, ground(p.X, p.Z) + 0.35f, p.Z), s, s, new Color(rng.Next(), 0.4f * Smooth(t / 0.5f) * alive, 0.4f, 0));
        }
        Snares(t, alive, ref rng);
    }

    /// <summary>Số giây vùng còn di chuyển kể từ mốc since; sau đợt cuối thì vùng đứng yên.</summary>
    private float Travelled(float t, float since) => MathF.Min(t, _waves * _interval) - since;

    /// <summary>Ma Cổ: trồi từ sương lên, lơ lửng bò theo vùng; trước mỗi đợt chồm đầu lên rồi giáng xuống đúng nhịp. Hết vùng thì chìm lại vào sương.</summary>
    private void Matron(float t, float alive, float leave, Func<float, float, float> ground)
    {
        float up = Smooth(t / 0.75f), next = (MathF.Floor(t / _interval) + 1) * _interval, wait = next - t, since = t - (next - _interval);
        bool more = next <= _waves * _interval + 0.01f, landed = t >= _interval && t <= _waves * _interval + 0.5f;
        float rear = more && wait < Rear ? Smooth(1 - wait / Rear) : 0;
        float slam = landed && since < 0.32f ? 1 - Smooth(since / 0.32f) : 0;
        if (since < 0.09f && landed && more) rear = Math.Max(rear, 1 - since / 0.09f);
        float pitch = 0.62f * rear - 0.2f * slam + 0.05f * MathF.Sin(t * 1.7f), sway = 0.12f * MathF.Sin(t * 0.8f);
        var forward = new Vector3(MathF.Cos(pitch), MathF.Sin(pitch), sway);
        var back = new Vector3(-MathF.Sin(pitch), MathF.Cos(pitch), 0);
        float size = MatronSize * (0.6f + 0.4f * up) * (1 - 0.35f * leave);
        float y = ground(2.4f * (1 - Smooth(t / 3.5f)), 0) + 0.18f + 0.1f * MathF.Sin(t * 1.3f) + 0.55f * rear - 0.12f * slam - 1.7f * (1 - up) - 1.4f * leave;
        // Trồi lên trước mặt người thi triển (lúc đầu tâm vùng trùng chỗ họ đứng), rồi lùi dần về tâm.
        float ahead = 2.4f * (1 - Smooth(t / 3.5f));
        var at = new Vector3(ahead - 0.25f * rear + 0.3f * slam, y, 0);
        var pose = Pose(at, forward, back, size);
        _matron.Emit(pose, new Color(0.4f, 0.02f + 0.1f * slam + 0.04f * rear, 1.1f, 0));
        // Tám mắt sáng lạnh trên đầu.
        for (int i = 0; i < 8; i++)
        {
            int row = i / 2;
            float e = 0.2f + 0.24f * row, a = (i % 2 == 0 ? 1 : -1) * (0.3f + 0.2f * row);
            var eye = pose * (new Vector3(0.42f, 0.31f, 0) + new Vector3(0.155f * MathF.Cos(e) * MathF.Cos(a), 0.125f * MathF.Sin(e), 0.135f * MathF.Cos(e) * MathF.Sin(a)));
            _eyes.Emit(eye, forward, (0.04f - 0.006f * row) * size / MatronSize, 0.045f - 0.006f * row, new Color("d6ff9e"), up * alive * (1.3f + 1.6f * Math.Max(rear, slam)));
        }
        if (_light != null) { _light.Position = at + new Vector3(1.2f, 1.6f, 0); _light.LightEnergy = up * alive * (0.35f + 1.3f * slam); }
        int hits = landed ? Math.Min(_waves, (int)MathF.Floor(t / _interval)) : _slams;
        if (hits > _slams) { _slams = hits; NativeVfxJuice.Shake(Root, 0.045f); }
    }

    /// <summary>Mỗi cú giáng: sương đen dội sát đất từ dưới Ma Cổ ra tới mép vùng, mảnh bóng tối bắn lên.</summary>
    private void Surge(float t, float alive, Func<float, float, float> ground)
    {
        int wave = Math.Min(_waves, (int)MathF.Floor(t / _interval));
        float age = t - wave * _interval, shift = -_speed * Travelled(t, wave * _interval);
        if (wave < 1 || age > 0.85f) return;
        var rng = new VfxStream(Seed + (uint)wave * 131u, 5);
        float go = 1 - MathF.Pow(1 - Sat(age / 0.6f), 2.4f);
        for (int i = 0, n = Math.Max(14, Budget.Count(Puffs)); i < n; i++)
        {
            float a = MathF.Tau * (i + rng.Next() * 0.8f) / n, r = (Radius - 0.9f) * go * (0.72f + 0.28f * rng.Next()), s = 1.2f + 1.7f * go;
            var p = Radial(a, 0, r) + Vector3.Right * shift;
            _surge.Emit(new Vector3(p.X, ground(p.X, p.Z) + 0.35f + 0.3f * go, p.Z), s, s * 0.8f, new Color(rng.Next(), 0.78f * alive * Smooth(age / 0.06f) * (1 - Smooth((age - 0.25f) / 0.6f)), 0.5f, 0));
        }
        float floor = ground(0, 0);
        for (int i = 0, n = Math.Max(16, Budget.Count(Shards)); i < n; i++)
        {
            float a = rng.Next() * MathF.Tau, v = 2.5f + 5f * rng.Next();
            Fling(_shards, Radial(a, floor + 0.15f, 1.1f) + Vector3.Right * shift, Radial(a, 1.6f + 2.2f * rng.Next(), v), age, (0.05f + 0.05f * rng.Next()) * (1 - Sat(age / 0.8f)), floor, 0.35f, rng.Next());
        }
    }

    private void Web(float t, int wave, float alive, Func<float, float, float> ground)
    {
        float due = (wave + 1) * _interval, age = t - due;
        if (age < -Weave || age > Linger) return;
        float grown = Smooth((age + Weave) / Weave), fade = (1 - Smooth((age - 0.55f) / (Linger - 0.55f))) * alive;
        float shift = -_speed * Travelled(t, due), snap = age is > 0 and < 0.25f ? 1 - age / 0.25f : 0;
        uint seed = Seed + (uint)wave * 977u;
        var rng = new VfxStream(seed, 3);
        float turn = rng.Next();
        var jitter = new float[Spokes];
        for (int i = 0; i < Spokes; i++) jitter[i] = (rng.Next() - 0.5f) * 0.22f;
        Vector3 Node(int i, float k)
        {
            int m = i % Spokes;
            float a = MathF.Tau * (m + jitter[m]) / Spokes + turn, r = Radius * k;
            float x = MathF.Cos(a) * r + shift, z = MathF.Sin(a) * r;
            return new Vector3(x, ground(x, z) + 0.16f + 0.4f * k + 0.1f * snap, z);
        }
        for (int i = 0; i < Spokes; i++)
        {
            var rim = Node(i, 1);
            // Cọc tơ ở mép: hai sợi chụm từ đất lên nút lưới.
            var foot = rim with { Y = rim.Y - 0.56f };
            var side = new Vector3(-(rim.Z), 0, rim.X - shift).Normalized() * 0.16f;
            float post = 0.9f * fade * Smooth((age + Weave) / 0.2f);
            Thread(_silk, foot + side, rim, 0.022f, post, i * 0.07f);
            Thread(_silk, foot - side, rim, 0.022f, post, i * 0.07f + 0.5f);
            Thread(_silk, rim, rim.Lerp(Node(i, 0), grown), 0.015f, 0.85f * fade, i * 0.13f, 6, 0.16f);
            for (int k = 1; k <= Rings; k++)
            {
                float at = k == Rings ? 1 : 0.16f + 0.23f * k, laid = Smooth((grown - (1 - at) * 0.8f) * 5);
                Thread(_silk, Node(i, at), Node(i + 1, at), k == Rings ? 0.017f : 0.011f, 0.8f * fade * laid, i * 0.11f + k * 0.3f, 0, 0.07f * at);
            }
        }
    }

    /// <summary>Tơ bật từ chung quanh quấn vào từng người vừa trúng.</summary>
    private void Snares(float t, float alive, ref VfxStream rng)
    {
        float since = t - StruckAt;
        if (since is < 0 or > 0.85f) return;
        // Móng của Ma Cổ đâm vút lên quanh người trúng, khép vào rồi rút xuống.
        float stab = Smooth(since / 0.1f) * (1 - Smooth((since - 0.42f) / 0.35f)), grip = Smooth((since - 0.06f) / 0.16f);
        float hit = Smooth(since / 0.09f), fade = 1 - Smooth((since - 0.35f) / 0.35f);
        foreach (var v in LocalVictims())
        {
            for (int i = 0; i < Talons; i++)
            {
                float a = MathF.Tau * i / Talons + rng.Next() * 0.7f, tall = (1.7f + 0.7f * rng.Next()) * stab;
                if (tall < 0.05f) continue;
                Vector3 inward = -Radial(a, 0, 1), side = inward.Cross(Vector3.Up);
                float lean = 0.05f + 0.28f * grip;
                var axis = (Vector3.Up + inward * lean).Normalized();
                _talons.Emit(new Transform3D(new Basis(axis.Cross(side).Normalized() * -tall, axis * tall, side * tall), v + Radial(a, -0.05f, 0.95f)), new Color(rng.Next(), 0.04f + 0.22f * (1 - Smooth(since / 0.3f)), 0, 0));
            }
            for (int i = 0; i < 5; i++)
            {
                float a = MathF.Tau * i / 5 + rng.Next() * 0.8f;
                var from = v + Radial(a, 0.12f, 1.3f + 0.5f * rng.Next());
                var to = v + Radial(a, 0.6f + 0.7f * rng.Next(), 0.3f);
                Thread(_silk, from, from.Lerp(to, hit), 0.02f, 0.95f * fade * alive, rng.Next(), 14, 0.12f * (1 - hit));
            }
        }
    }
}
