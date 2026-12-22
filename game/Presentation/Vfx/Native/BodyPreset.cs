using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Hình bám trên người suốt thời gian một buff / debuff (gốc ở bàn chân, tính theo mét). <see cref="BuffFeedback"/> cập nhật thời gian còn lại
/// và số lần còn dùng, báo khi buff phát huy tác dụng, và gọi <see cref="EndEarly"/> khi buff mất để hình tự kết thúc tử tế.
/// </summary>
public abstract class BodyPreset : GuPreset
{
    private float _endAt = -1;

    /// <summary>Chiều cao người mang (mét).</summary>
    public float BodyHeight { get; set; } = 2.1f;
    /// <summary>Nửa bề ngang thân (mét); 0 thì suy từ chiều cao theo dáng người thường.</summary>
    public float BodyGirth { get; set; }

    /// <summary>
    /// Lấy cỡ người mang: chiều cao theo xương đầu đang đứng (khung bao lưới thường cao hơn thật), không có xương đầu thì theo khung bao;
    /// nửa bề ngang theo cạnh hẹp của khung bao (vũ khí chìa một bên không làm phình thân).
    /// </summary>
    public void Fit(Node3D actor)
    {
        if (!actor.IsInsideTree()) return;
        Aabb box = default;
        bool any = false;
        foreach (var node in actor.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D { Mesh: not null, Visible: true } mesh || mesh.Skeleton.IsEmpty || mesh.Skin == null) continue;
            var part = mesh.GlobalTransform * mesh.GetAabb();
            box = any ? box.Merge(part) : part;
            any = true;
        }
        if (!any) return;
        var skull = HeadOffset(actor);
        float head = skull.Y;
        // Đầu chúi hẳn ra trước: dáng gù, lưng là mặt trên của thân.
        Stooped = head > 0 && new Vector2(skull.X, skull.Z).Length() > 0.2f * head;
        BodyHeight = Math.Clamp(head > 0 ? head * 1.09f : (box.End.Y - actor.GlobalPosition.Y) * 0.85f, 0.9f, 6f);
        BodyGirth = Math.Clamp(Math.Min(box.Size.X, box.Size.Z) * 0.5f * 0.42f, 0.115f * BodyHeight, 0.3f * BodyHeight);
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[VFX] fit box={box.Size} height={BodyHeight} girth={BodyGirth} stooped={Stooped}");
    }

    /// <summary>Quái đi khom: đồ bám sau lưng phải đặt lên trên lưng, không thì chìm trong thân.</summary>
    protected bool Stooped { get; private set; }

    /// <summary>Vị trí xương đầu so với chân (mét); 0 khi model không có xương tên head.</summary>
    private static Vector3 HeadOffset(Node3D actor)
    {
        foreach (var node in actor.FindChildren("*", "Skeleton3D", true, false))
        {
            if (node is not Skeleton3D bones) continue;
            for (int i = 0; i < bones.GetBoneCount(); i++)
            {
                string name = bones.GetBoneName(i).ToLowerInvariant();
                if (!name.Contains("head") || name.Contains("over") || name.Contains("nub")) continue;
                var at = (bones.GlobalTransform * bones.GetBoneGlobalPose(i)).Origin - actor.GlobalPosition;
                if (at.Y > 0.5f) return at;
            }
        }
        return Vector3.Zero;
    }

    /// <summary>Số giây buff còn lại; âm khi không biết.</summary>
    public float Remaining { get; set; } = -1;
    /// <summary>Số lần tác dụng còn lại của buff; 0 khi buff không đếm lần.</summary>
    public int Charges { get; set; }
    /// <summary>Bản nhẹ cho đồng đội: khoảng nửa số vật.</summary>
    public bool Lite { get; set; }

    protected float ProcAt { get; private set; } = -100;
    protected Vector3? ProcTarget { get; private set; }
    private bool _procPending;

    /// <summary>Thời gian hình kết thúc sau khi buff mất (giây).</summary>
    protected virtual float Outro => 0.5f;

    public override float Life => _endAt >= 0 ? _endAt + Outro : 1f;

    public override void EndEarly(float t) { if (_endAt < 0) _endAt = t; }

    public override void Proc(Vector3? other)
    {
        _procPending = true;
        ProcTarget = other;
    }

    /// <summary>0 khi đang còn hiệu lực, tăng tới 1 trong lúc kết thúc.</summary>
    protected float Leaving(float t)
    {
        float start = _endAt >= 0 ? _endAt : Hold > 0 ? Hold - Outro : float.MaxValue;
        return Sat((t - start) / Outro);
    }

    protected sealed override void Draw(float t)
    {
        if (_procPending) { _procPending = false; ProcAt = t; }
        DrawBody(t, Smooth(t / 0.4f) * (1 - Smooth(Leaving(t))));
    }

    /// <param name="shown">0..1: hiện dần lúc đầu, tắt dần lúc kết thúc.</param>
    protected abstract void DrawBody(float t, float shown);

    protected int Amount(int full) => Lite ? Math.Max(1, (full + 1) / 2) : full;

    /// <summary>Bán kính thân ở độ cao h (0..1 theo chiều cao người): chân, hông, vai, đầu.</summary>
    protected float Girth(float h)
    {
        float k = h < 0.45f ? Mathf.Lerp(0.1f, 0.165f, h / 0.45f)
            : h < 0.76f ? 0.165f
            : Mathf.Lerp(0.165f, 0.07f, Sat((h - 0.76f) / 0.24f));
        return k * (BodyGirth > 0 ? BodyGirth / 0.165f : BodyHeight);
    }

    /// <summary>Điểm trên mặt thân tại góc a, độ cao h (0..1), nhô ra lift mét.</summary>
    protected Vector3 Skin(float a, float h, float lift = 0) => Radial(a, h * BodyHeight, Girth(h) + lift);

    /// <summary>Sợi quấn sát thân từ góc a, đi turn radian, độ cao từ h đến h2; chia đoạn ngắn để ôm tròn theo thân.</summary>
    protected void Wrap(SolidBatch batch, float a, float turn, float h, float h2, float lift, float radius, float opacity, float seed, float tilt = 0)
    {
        int n = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(turn) / 0.32f));
        var from = Skin(a, h + tilt * MathF.Sin(seed * 40), lift);
        for (int i = 1; i <= n; i++)
        {
            float k = i / (float)n;
            var to = Skin(a + turn * k, Mathf.Lerp(h, h2, k) + tilt * MathF.Sin(turn * k + seed * 40), lift);
            Thread(batch, from, to, radius, opacity, seed);
            from = to;
        }
    }

    /// <summary>Con trùng bám trên thân: heading 0 = bò vòng quanh, π/2 = bò lên.</summary>
    protected Transform3D OnSkin(float a, float h, float heading, float size, float lift = 0)
    {
        var around = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a));
        var f = around * MathF.Cos(heading) + Vector3.Up * MathF.Sin(heading);
        return Pose(Skin(a, h, lift), f, Radial(a, 0, 1), size);
    }
}
