using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Phần vẽ của HUD điện thoại: nút tròn, vòng hồi chiêu, joystick và đường ngắm.</summary>
public partial class TouchHud
{
    private const int Segments = 32;
    private static readonly Vector2[] Unit = Enumerable.Range(0, Segments)
        .Select(i => new Vector2(Mathf.Cos(i * Mathf.Tau / Segments), Mathf.Sin(i * Mathf.Tau / Segments))).ToArray();
    private static readonly Vector2[] UnitUv = Unit.Select(u => u * 0.46f + new Vector2(0.5f, 0.5f)).ToArray();
    private readonly Vector2[] _ringBuf = new Vector2[Segments];

    public override void _Draw()
    {
        if (_main == null) return;
        var aiming = _fingers.Values.FirstOrDefault(f => f.Role == Role.Button && f.Pad!.Slot.Length > 0 && AimOffset(f) != null);
        if (aiming != null) DrawAim(aiming);
        DrawStick();
        foreach (var p in _pads) if (p.Visible) DrawPad(p, _fingers.Values.Any(f => f.Pad == p));
        if (aiming != null)
        {
            var thumb = aiming.Pad!.Center + (aiming.Pos - aiming.Start).LimitLength(AimFullDrag);
            DrawArc(aiming.Pad.Center, AimFullDrag, 0, Mathf.Tau, 48, new Color(UiColors.GoldBright, 0.7f), 2, true);
            DrawCircle(thumb, 15, new Color(UiColors.GoldBright, 0.85f));
            DrawCircle(CancelCenter, CancelRadius, new Color(UiColors.Crimson, CancelHit(aiming) ? 1f : 0.7f));
            DrawArc(CancelCenter, CancelRadius, 0, Mathf.Tau, 32, Colors.White, 2, true);
            CenterText(CancelCenter, "Huỷ", VlktTheme.FontBody, Colors.White);
        }
    }

    private void DrawPad(Pad p, bool pressed)
    {
        float r = pressed ? p.Radius * 0.94f : p.Radius;
        if (p.Id == "map") { DrawArc(p.Center, 52, 0, Mathf.Tau, 48, UiColors.JadeLight, 2.5f, true); return; }
        DrawCircle(p.Center, r, new Color(p.Back, 0.82f));
        if (p.Icon != null)
        {
            for (int i = 0; i < Segments; i++) _ringBuf[i] = p.Center + Unit[i] * (r - 2);
            DrawColoredPolygon(_ringBuf, p.Dim ? new Color(0.45f, 0.45f, 0.5f) : Colors.White, UnitUv, p.Icon);
        }
        if (p.Cooldown > 0.05 && p.CooldownMax > 0) DrawCooldown(p, r - 2);
        DrawArc(p.Center, r, 0, Mathf.Tau, 40, pressed ? UiColors.GoldBright : p.Ring, 2.5f, true);
        if (p.Cooldown > 0.05) CenterText(p.Center, p.Cooldown >= 10 ? $"{Math.Ceiling(p.Cooldown):F0}" : $"{p.Cooldown:F1}", VlktTheme.FontHeader, Colors.White);
        else if (p.Text.Length > 0 && p.Icon == null) CenterText(p.Center, p.Text, p.Radius > 40 ? VlktTheme.FontHeader : p.Text.Length > 4 ? 11 : VlktTheme.FontTiny, UiColors.GoldBright);
        if (p.Badge.Length > 0) CenterText(p.Center + new Vector2(0, r - 8), p.Badge, VlktTheme.FontTiny, Colors.White);
    }

    private void DrawCooldown(Pad p, float r)
    {
        float left = (float)Math.Clamp(p.Cooldown / p.CooldownMax, 0, 1);
        int n = Math.Max(2, (int)Math.Ceiling(left * Segments));
        var pts = new Vector2[n + 2];
        pts[0] = p.Center;
        float end = -Mathf.Pi / 2 + Mathf.Tau, start = end - left * Mathf.Tau;
        for (int i = 0; i <= n; i++)
        {
            float a = start + (end - start) * i / n;
            pts[i + 1] = p.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
        // Gần trọn vòng thì đa giác quạt tự chạm mép, Godot không tách tam giác được: tô cả hình tròn.
        if (left > 0.97f) DrawCircle(p.Center, r, new Color(0, 0, 0, 0.62f));
        else DrawColoredPolygon(pts, new Color(0, 0, 0, 0.62f));
    }

    private void DrawStick()
    {
        var stick = _fingers.Values.FirstOrDefault(f => f.Role == Role.Stick);
        var c = stick?.Start ?? new Vector2(_safe.X + 105, Size.Y - _safe.W - 95);
        float alpha = stick == null ? 0.35f : 0.75f;
        DrawCircle(c, StickRadius, new Color(UiColors.JadeDeep, alpha * 0.6f));
        DrawArc(c, StickRadius, 0, Mathf.Tau, 48, new Color(UiColors.JadeLight, alpha), 2, true);
        var knob = c + (stick == null ? Vector2.Zero : (stick.Pos - stick.Start).LimitLength(StickRadius));
        DrawCircle(knob, 28, new Color(UiColors.JadeLight, alpha));
    }

    /// <summary>Vòng tầm đánh quanh nhân vật và đường tới điểm ngắm, chiếu từ mặt đất lên màn hình.</summary>
    private void DrawAim(Finger f)
    {
        if (_main.LocalActorPos is not { } me || AimOffset(f) is not { } offset || f.Pad!.Skill is not { } skill) return;
        var color = CancelHit(f) ? UiColors.Error : UiColors.GoldBright;
        GroundRing(me, _main.TouchAimRange(skill), new Color(UiColors.JadeLight, 0.7f), 2);
        var point = me + new Vector3(offset.X, 0, offset.Y);
        var a = Project(me); var b = Project(point);
        DrawLine(a, b, new Color(color, 0.85f), 4, true);
        bool line = skill.Cast?.Targeting == SkillTargeting.Facing;
        GroundRing(point, line ? 0.6f : 1.5f, color, 3);
    }

    private Vector2 Project(Vector3 p) => _main.Wc3Cam.Camera.UnprojectPosition(p);

    private void GroundRing(Vector3 center, float radius, Color color, float width)
    {
        var pts = new Vector2[Segments + 1];
        for (int i = 0; i <= Segments; i++)
            pts[i] = Project(center + new Vector3(Unit[i % Segments].X, 0, Unit[i % Segments].Y) * radius);
        DrawPolyline(pts, color, width, true);
    }

    private void CenterText(Vector2 c, string text, int size, Color color)
    {
        var font = GetThemeDefaultFont();
        var dim = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var pos = new Vector2(c.X - dim.X / 2, c.Y + (font.GetAscent(size) - font.GetDescent(size)) / 2);
        DrawStringOutline(font, pos, text, HorizontalAlignment.Left, -1, size, 5, new Color(0, 0, 0, 0.9f));
        DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, color);
    }
}
