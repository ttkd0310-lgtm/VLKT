using System;
using System.Collections.Generic;
using Godot;

namespace VLKT.Presentation.Vfx.Mdx;

/// <summary>
/// Particle emitter loại 2 của MDX, mô phỏng đúng cách trình xem chuẩn (mdx-m3-viewer) làm:
/// sinh hạt theo đường khoá emissionRate, bắn theo latitude/variation/speed, trọng lực, màu/kích thước 3 đoạn theo timeMiddle,
/// ô atlas theo head/tail interval, hạt đầu là billboard, hạt đuôi kéo dài theo vận tốc.
/// </summary>
public sealed class MdxParticleEmitter
{
    /// <summary>Game gốc ở mức hiệu ứng cao nhân đôi tốc độ sinh hạt (theo trình xem chuẩn).</summary>
    public const float EmissionScale = 2f;
    private const int FloatsPerInstance = 20;
    private const int MaxParticles = 600;

    private struct Particle { public Vector3 Pos, Vel; public float Health; public bool Tail; public float Facing; }

    private readonly MdxParticleDef _d;
    private readonly MdxSidecar _sc;
    private readonly Node3D _owner;
    private readonly Func<Transform3D> _xform;
    private readonly MultiMeshInstance3D _mmi;
    private readonly MultiMesh _mm;
    private readonly Particle[] _p = new Particle[MaxParticles];
    private readonly float[] _buf = new float[MaxParticles * FloatsPerInstance];
    private int _alive;
    private float _carry;
    private float _lastKey = -1;
    private readonly RandomNumberGenerator _rng = new();
    private readonly bool _followScale;
    private float _nodeScale = 1f;

    public int Alive => _alive;
    public float Lifespan => _d.Lifespan;
    public MdxParticleDef Def => _d;

    /// <param name="followScale">Cỡ hạt và trọng lực nhân theo cỡ của nút phát.</param>
    public MdxParticleEmitter(MdxParticleDef d, MdxSidecar sc, Node3D owner, Func<Transform3D> nodeTransform, bool followScale = false)
    {
        _followScale = followScale;
        _d = d; _sc = sc; _owner = owner; _xform = nodeTransform;
        _rng.Randomize();
        var quad = new QuadMesh { Size = new Vector2(2, 2) };
        _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = quad, InstanceCount = MaxParticles, VisibleInstanceCount = 0 };
        var mat = MdxMaterials.Make(d.Texture, MdxMaterials.BlendOfEmitter(d.FilterMode), atlas: true);
        _mmi = new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = mat, TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-500, -500, -500), new Vector3(1000, 1000, 1000)) };
        owner.AddChild(_mmi);
    }

    private float Scalar(MdxTrack? tr, float seqStart, float seqEnd, float tMs, float def)
        => tr != null && tr.TrySample(tMs, seqStart, seqEnd, _sc.GlobalSequences, out var v) ? v[0] : def;

    /// <summary>Cập nhật một bước. emitting=false khi hiệu ứng đã bị huỷ (hạt cũ vẫn bay hết đời).</summary>
    public void Update(float dt, float tMs, float seqStart, float seqEnd, bool emitting)
    {
        float vis = Scalar(_d.Tracks.Visibility, seqStart, seqEnd, tMs, 1f);
        if (emitting && vis > 0.5f)
        {
            float rate = Scalar(_d.Tracks.EmissionRate, seqStart, seqEnd, tMs, _d.EmissionRate) * EmissionScale;
            if (_d.Squirt != 0)
            {
                if (Math.Abs(rate - _lastKey) > 1e-4f) _carry += rate;
                _lastKey = rate;
            }
            else _carry += rate * dt;
            while (_carry >= 1f && _alive < MaxParticles - 2)
            {
                _carry -= 1f;
                if (_d.Head) Emit(false, seqStart, seqEnd, tMs);
                if (_d.Tail) Emit(true, seqStart, seqEnd, tMs);
            }
            if (_carry > 4f) _carry = 0;
        }
        if (_followScale) _nodeScale = _xform().Basis.X.Length();
        Simulate(dt);
        Render();
    }

    private void Emit(bool tail, float seqStart, float seqEnd, float tMs)
    {
        float w = Scalar(_d.Tracks.Width, seqStart, seqEnd, tMs, _d.Width) * 0.5f;
        float l = Scalar(_d.Tracks.Length, seqStart, seqEnd, tMs, _d.Length) * 0.5f;
        float lat = Mathf.DegToRad(Scalar(_d.Tracks.Latitude, seqStart, seqEnd, tMs, _d.Latitude));
        float variation = Scalar(_d.Tracks.Variation, seqStart, seqEnd, tMs, _d.Variation);
        float speed = Scalar(_d.Tracks.Speed, seqStart, seqEnd, tMs, _d.Speed);
        float gravity = Scalar(_d.Tracks.Gravity, seqStart, seqEnd, tMs, _d.Gravity);
        var xf = _xform();
        // Trục Z của WC3 là trục lên; chuyển sang Godot (x, z, -y) nên hướng bắn là (sin b, cos b·cos a, -cos b·sin a).
        float a = _rng.RandfRange(-lat, lat);
        float b = _d.LineEmitter ? 0f : _rng.RandfRange(-lat, lat);
        var dirLocal = new Vector3(Mathf.Sin(b), Mathf.Cos(b) * Mathf.Cos(a), -Mathf.Cos(b) * Mathf.Sin(a));
        var offLocal = new Vector3(_rng.RandfRange(-w, w), 0, _rng.RandfRange(-l, l));
        var vel = dirLocal * (speed * (1f + _rng.RandfRange(-variation, variation)));
        Vector3 pos;
        if (_d.ModelSpace) { pos = offLocal; }
        else { pos = xf * offLocal; vel = xf.Basis * vel; }
        var p = new Particle { Pos = pos, Vel = vel, Health = _d.Lifespan, Tail = tail };
        if (_d.XyQuad) p.Facing = Mathf.Atan2(-vel.Z, vel.X) - Mathf.Pi + Mathf.Pi / 8f;
        _gravity = gravity;
        _p[_alive++] = p;
    }

    private float _gravity;

    private void Simulate(float dt)
    {
        for (int i = 0; i < _alive; i++)
        {
            ref var p = ref _p[i];
            p.Health -= dt;
            if (p.Health > 0) { p.Vel.Y -= _gravity * (_d.ModelSpace ? 1f : _nodeScale) * dt; p.Pos += p.Vel * dt; }
        }
        for (int i = _alive - 1; i >= 0; i--)
            if (_p[i].Health <= 0) { _p[i] = _p[--_alive]; }
    }

    private void Render()
    {
        var cam = _owner.GetViewport()?.GetCamera3D();
        var cb = cam != null ? cam.GlobalTransform.Basis : Basis.Identity;
        var camZ = cb.Z;
        var xf = _xform();
        float tm = Mathf.Clamp(_d.TimeMiddle, 0.001f, 0.999f);
        int cols = Math.Max(1, _d.Columns), rows = Math.Max(1, _d.Rows);
        for (int i = 0; i < _alive; i++)
        {
            var p = _p[i];
            float factor = Mathf.Clamp((_d.Lifespan - p.Health) / Math.Max(1e-4f, _d.Lifespan), 0f, 1f);
            int seg; float f;
            if (factor < tm) { seg = 0; f = factor / tm; } else { seg = 1; f = Math.Min(1f, (factor - tm) / (1f - tm)); }
            float scale = Mathf.Lerp(_d.SegmentScaling[seg], _d.SegmentScaling[seg + 1], f) * _nodeScale;
            var c0 = _d.SegmentColors[seg]; var c1 = _d.SegmentColors[seg + 1];
            float alpha = Mathf.Lerp(_d.SegmentAlphas[seg], _d.SegmentAlphas[seg + 1], f) / 255f;
            var color = new Color(Mathf.Lerp(c0[0], c1[0], f), Mathf.Lerp(c0[1], c1[1], f), Mathf.Lerp(c0[2], c1[2], f), alpha);
            var intervals = p.Tail ? _d.TailIntervals : _d.HeadIntervals;
            float cell = Cell(intervals.Length > seg ? intervals[seg] : null, f, cols * rows);
            var pos = _d.ModelSpace ? xf * p.Pos : p.Pos;
            Basis basis;
            if (p.Tail)
            {
                var end = pos; var start = end - (_d.ModelSpace ? xf.Basis * p.Vel : p.Vel) * _d.TailLength;
                var dir = (end - start); var mid = (start + end) * 0.5f;
                var axis = dir.LengthSquared() > 1e-8f ? dir.Normalized() : Vector3.Up;
                var normal = camZ.Cross(axis).Normalized();
                basis = new Basis(-dir * 0.5f, normal * scale, camZ);
                pos = mid;
            }
            else if (_d.XyQuad)
            {
                var x = new Vector3(Mathf.Cos(p.Facing), 0, -Mathf.Sin(p.Facing));
                var z = Vector3.Up; var y = z.Cross(x);
                basis = new Basis(x * scale, y * scale, z);
            }
            else basis = new Basis(cb.X * scale, cb.Y * scale, cb.Z);
            Write(i, basis, pos, color, cell, cols, rows);
        }
        _mm.VisibleInstanceCount = _alive;
        _mm.Buffer = _buf;
    }

    private static float Cell(float[]? iv, float factor, int total)
    {
        if (iv == null || iv.Length < 3) return 0;
        float count = iv[1] - iv[0];
        if (count > 0) return Math.Min(iv[0] + (float)Math.Floor(count * iv[2] * factor) % count, total - 1);
        return iv[0];
    }

    private void Write(int i, Basis b, Vector3 o, Color c, float cell, int cols, int rows)
    {
        int k = i * FloatsPerInstance;
        _buf[k + 0] = b.X.X; _buf[k + 1] = b.Y.X; _buf[k + 2] = b.Z.X; _buf[k + 3] = o.X;
        _buf[k + 4] = b.X.Y; _buf[k + 5] = b.Y.Y; _buf[k + 6] = b.Z.Y; _buf[k + 7] = o.Y;
        _buf[k + 8] = b.X.Z; _buf[k + 9] = b.Y.Z; _buf[k + 10] = b.Z.Z; _buf[k + 11] = o.Z;
        _buf[k + 12] = c.R; _buf[k + 13] = c.G; _buf[k + 14] = c.B; _buf[k + 15] = c.A;
        float col = cell % cols, row = (float)Math.Floor(cell / cols);
        _buf[k + 16] = col / cols; _buf[k + 17] = row / rows; _buf[k + 18] = 1f / cols; _buf[k + 19] = 1f / rows;
    }

    public void Free() { if (GodotObject.IsInstanceValid(_mmi)) _mmi.QueueFree(); }
}
