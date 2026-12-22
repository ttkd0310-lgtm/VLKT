using System;
using System.Collections.Generic;
using Godot;

namespace VLKT.Presentation;

public enum FloatKind { Damage, Crit, Taken, Heal, Dodge, Immune, Exp, Silver, HpPercent }

/// <summary>
/// Chữ nổi trong thế giới (sát thương, bạo kích, hồi máu, né...). Tái sử dụng tối đa <see cref="MaxActive"/> nhãn;
/// khi đầy thì bỏ chữ cũ nhất để không tạo hàng trăm node khi đánh AoE. Mỗi chữ lệch ngẫu nhiên để không chồng lên nhau.
/// </summary>
public partial class FloatingTextPool : Node3D
{
    public const int MaxActive = 40;
    private readonly Queue<Label3D> _free = new();
    private readonly LinkedList<(Label3D lbl, Tween tw)> _active = new();
    private readonly RandomNumberGenerator _rng = new();

    public static (string text, Color color, int size) Style(FloatKind k, float value) => k switch
    {
        FloatKind.HpPercent => ($"-{value:F0}% HP", Colors.Red, 34),
        FloatKind.Crit => ($"{value:F0}!", new Color(1.0f, 0.62f, 0.12f), 52),
        FloatKind.Taken => ($"-{value:F0}", new Color(1.0f, 0.30f, 0.28f), 34),
        FloatKind.Heal => ($"+{value:F0}", new Color(0.45f, 0.95f, 0.50f), 34),
        FloatKind.Dodge => ("Né", new Color(0.72f, 0.74f, 0.78f), 30),
        FloatKind.Immune => ("Miễn nhiễm", new Color(0.72f, 0.74f, 0.78f), 28),
        FloatKind.Exp => ($"+{value:F0} kinh nghiệm", new Color(0.85f, 0.65f, 1.0f), 28),
        FloatKind.Silver => ($"+{value:F0} bạc", new Color(0.92f, 0.94f, 0.98f), 28),
        _ => ($"{value:F0}", new Color(1f, 1f, 1f), 36),
    };

    public void Spawn(Vector3 worldPos, FloatKind kind, float value = 0)
    {
        if (!VLKT.UI.UiSettings.ShowDamageNumbers) return;
        if (kind is FloatKind.Damage or FloatKind.Crit or FloatKind.Taken or FloatKind.Heal && value <= 0) return;
        var (text, color, size) = Style(kind, value);
        var lbl = Acquire();
        lbl.Text = text; lbl.Modulate = color; lbl.FontSize = size; lbl.Visible = true;
        Vector3 start = worldPos + new Vector3(_rng.RandfRange(-0.6f, 0.6f), 1.6f + _rng.RandfRange(0f, 0.4f), _rng.RandfRange(-0.4f, 0.4f));
        lbl.GlobalPosition = start;
        lbl.Scale = Vector3.One * (kind == FloatKind.Crit ? 0.6f : 1f);
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(lbl, "global_position:y", start.Y + 1.7f, 0.9).SetEase(Tween.EaseType.Out);
        if (kind == FloatKind.Crit) tw.TweenProperty(lbl, "scale", Vector3.One * 1.15f, 0.18).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(lbl, "modulate:a", 0f, 0.35).SetDelay(0.6);
        var node = _active.AddLast((lbl, tw));
        tw.Chain().TweenCallback(Callable.From(() => Release(node)));
        while (_active.Count > MaxActive) Release(_active.First!);
    }

    /// <summary>
    /// Tên chiêu phụ vừa phát động (JASS V5y): chữ vàng, bay lên chậm, sống 1 giây, luôn hiện kể cả khi tắt số sát thương.
    /// </summary>
    public void SpawnProcName(Vector3 worldPos, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var lbl = Acquire();
        lbl.Text = text; lbl.Modulate = ProcNameColor; lbl.FontSize = 34; lbl.Visible = true;
        lbl.Scale = Vector3.One;
        Vector3 start = worldPos + new Vector3(-0.5f, 2.2f, 0f);
        lbl.GlobalPosition = start;
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(lbl, "global_position:y", start.Y + 0.9f, 1.0);
        tw.TweenProperty(lbl, "modulate:a", 0f, 0.3).SetDelay(0.7);
        var node = _active.AddLast((lbl, tw));
        tw.Chain().TweenCallback(Callable.From(() => Release(node)));
        while (_active.Count > MaxActive) Release(_active.First!);
    }

    /// <summary>|cffffff00 của map gốc.</summary>
    public static readonly Color ProcNameColor = new(1f, 1f, 0f);

    /// <summary>
    /// PixelSize cho Label3D FixedSize: chữ giữ cùng cỡ trên màn ở mọi mức zoom. Với FOV 36° trên màn 1080p,
    /// cỡ trên màn ≈ FontSize × 0,57 px (sát thương thường 36 → ~20 px, chí mạng 52 → ~30 px).
    /// </summary>
    public const float ScreenTextPixelSize = 0.00034f;

    private Label3D Acquire()
    {
        if (_free.Count > 0) return _free.Dequeue();
        var l = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8, NoDepthTest = true, FixedSize = true, PixelSize = ScreenTextPixelSize, Shaded = false, TopLevel = true };
        AddChild(l);
        return l;
    }

    private void Release(LinkedListNode<(Label3D lbl, Tween tw)> node)
    {
        if (node.List == null) return;
        var (lbl, tw) = node.Value;
        tw.Kill();
        _active.Remove(node);
        if (IsInstanceValid(lbl)) { lbl.Visible = false; _free.Enqueue(lbl); }
    }
}
