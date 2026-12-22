using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation;

namespace VLKT.UI;

/// <summary>
/// Minimap vuông (dưới-trái): mặc định hiện toàn bộ bản đồ thế giới. Kéo chuột trái trên bản đồ để dời khung nhìn
/// sang vùng khác (thôi bám nhân vật), chuột phải hoặc nút ◎ để bám lại nhân vật. Chỉ vẽ nhân vật mình và người chơi
/// co-op (có tên; ra ngoài khung thì ghim ở mép), và boss thế giới. NPC và điểm thu thập chỉ hiện khi đã phóng to.
/// Bấm (không kéo) vào bản đồ để kéo camera tới đó (F1 để quay lại). Nút ⤢ phóng to / thu nhỏ khung minimap.
/// </summary>
public partial class Minimap : Control
{
    public const float WorldHalfExtent = 480f;       // bản đồ Godot trải từ -480 đến +480 theo X và Z
    private static readonly float[] Radii = { 60f, 110f, 200f, 320f, WorldHalfExtent };
    private const float DragThreshold = 4f;
    private const float LargeScale = 2f;

    public Action<float, float>? PanCamera;
    public Func<ActorInfoStore>? Actors;
    public Func<string>? LocalKey;
    public Func<ContentDatabase>? Content;
    public Func<VLKT.Net.PlayerSession?>? Session;
    public Func<System.Collections.Generic.IReadOnlyList<(string npcId, string name, Vector3 pos)>>? Npcs;
    /// <summary>Điểm cần tới của nhiệm vụ cốt truyện đang làm: vẽ ngôi sao vàng, ra ngoài khung thì ghim ở mép.</summary>
    public Func<System.Collections.Generic.IReadOnlyList<Vector2>>? QuestTargets;

    private Texture2D? _map;
    private int _zoom = Radii.Length - 1;
    private Vector2 _center;
    private Vector2 _playerPos;
    private bool _follow = true;
    private float _yaw;
    private Vector2 _lastPos;
    private readonly float _baseSize;
    private bool _large;
    private bool _pressing, _dragging;
    private Vector2 _pressPos;

    public Minimap(float size = 200)
    {
        _baseSize = size;
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public override void _Ready()
    {
        _map = UiAssets.Load("textures/minimap.png");
        TooltipService.Attach(this, "Bản đồ — kéo chuột trái để xem vùng khác, chuột phải / ◎ để về nhân vật.\n"
            + "Bấm để camera nhìn tới đó (F1 để quay lại). Cuộn chuột để phóng to / thu nhỏ, ⤢ để mở rộng khung.");
        AddZoomButton("+", new Vector2(4, 4), () => SetZoom(_zoom - 1));
        AddZoomButton("−", new Vector2(4, 32), () => SetZoom(_zoom + 1));
        AddZoomButton("◎", new Vector2(4, 60), Recenter);
        AddZoomButton("⤢", new Vector2(4, 88), ToggleLarge);
    }

    /// <summary>Bám lại nhân vật mình.</summary>
    public void Recenter() { _follow = true; _center = ClampCenter(_playerPos); QueueRedraw(); }

    private void ToggleLarge()
    {
        _large = !_large;
        float s = _large ? _baseSize * LargeScale : _baseSize;
        CustomMinimumSize = new Vector2(s, s);
        QueueRedraw();
    }

    /// <summary>Giữ khung nhìn trong bản đồ; ở mức toàn bản đồ thì luôn ở giữa.</summary>
    private Vector2 ClampCenter(Vector2 c)
    {
        float lim = Mathf.Max(0f, WorldHalfExtent - Radii[_zoom]);
        return new Vector2(Mathf.Clamp(c.X, -lim, lim), Mathf.Clamp(c.Y, -lim, lim));
    }

    private void AddZoomButton(string text, Vector2 pos, Action act)
    {
        var b = new Button { Text = text, Position = pos, CustomMinimumSize = new Vector2(24, 24), FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", VlktTheme.FontBody);
        b.Pressed += act;
        AddChild(b);
    }

    private void SetZoom(int z, Vector2? anchorLocal = null)
    {
        int nz = Math.Clamp(z, 0, Radii.Length - 1);
        if (nz == _zoom) return;
        // Cuộn chuột: giữ điểm dưới con trỏ đứng yên (chỉ khi đang xem tự do).
        Vector2? anchorWorld = anchorLocal is { } al && !_follow ? ToWorld(al) : null;
        _zoom = nz;
        if (_follow) _center = ClampCenter(_playerPos);
        else if (anchorWorld is { } aw && anchorLocal is { } al2)
        {
            float r = Radii[_zoom];
            _center = ClampCenter(aw - new Vector2((al2.X - Size.X / 2) / Size.X * 2 * r, (al2.Y - Size.Y / 2) / Size.Y * 2 * r));
        }
        else _center = ClampCenter(_center);
        QueueRedraw();
    }

    public void Tick()
    {
        var me = Actors?.Invoke().Get(LocalKey?.Invoke() ?? "");
        if (me != null)
        {
            var p = new Vector2(me.X, me.Z);
            if ((p - _lastPos).LengthSquared() > 0.01f) { _yaw = Mathf.Atan2(p.Y - _lastPos.Y, p.X - _lastPos.X); _lastPos = p; }
            _playerPos = p;
            if (_follow) _center = ClampCenter(p);
        }
        QueueRedraw();
    }

    private Vector2 ToLocal(float wx, float wz)
    {
        float r = Radii[_zoom];
        return new Vector2((wx - _center.X) / (2 * r) * Size.X + Size.X / 2, (wz - _center.Y) / (2 * r) * Size.Y + Size.Y / 2);
    }

    private Vector2 ToWorld(Vector2 local)
    {
        float r = Radii[_zoom];
        return new Vector2((local.X - Size.X / 2) / Size.X * 2 * r + _center.X, (local.Y - Size.Y / 2) / Size.Y * 2 * r + _center.Y);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.03f, 0.07f, 0.08f));
        if (_map != null)
        {
            // Ảnh bản đồ phủ [-480, 480]; cắt và kéo giãn theo tầm nhìn hiện tại
            var tl = ToLocal(-WorldHalfExtent, -WorldHalfExtent);
            var br = ToLocal(WorldHalfExtent, WorldHalfExtent);
            DrawTextureRect(_map, new Rect2(tl, br - tl), false);
        }
        DrawAreaLabel();
        var store = Actors?.Invoke();
        var content = Content?.Invoke();
        bool detail = _zoom <= 2;   // toàn bản đồ thì quá dày: NPC / điểm thu thập chỉ hiện khi đã phóng to
        if (detail && Npcs != null && content != null)
            foreach (var n in Npcs.Invoke())
            {
                var lp = ToLocal(n.pos.X, n.pos.Z);
                DrawDiamond(lp, NpcColor(content, n.npcId), 5);
                char mark = NpcQuestMarker.For(n.npcId, Session?.Invoke(), content);
                if (mark != '\0') DrawString(ThemeDB.FallbackFont, lp + new Vector2(-4, -7), mark.ToString(), HorizontalAlignment.Left, -1, 18, mark == '!' ? new Color(1f, 0.85f, 0.2f) : new Color(0.45f, 0.9f, 1f));
            }
        // Vùng thu thập kỹ năng sống: ô vuông màu theo nghề, mờ khi cấp nghề chưa đủ.
        var prog = Session?.Invoke()?.Progression;
        var view = new Rect2(-6, -6, Size.X + 12, Size.Y + 12);
        if (detail) foreach (var r in GatherNodes.Regions)
        {
            var c = r.Center;
            var lp = ToLocal((float)c.X, (float)c.Z);
            if (!view.HasPoint(lp)) continue;
            bool ok = prog == null || GatherNodes.Level(prog, r.Skill.Key) >= r.Tier;
            var col = GatherColors[r.SkillIndex];
            DrawRect(new Rect2(lp - new Vector2(3, 3), new Vector2(6, 6)), ok ? col : new Color(col, 0.35f));
            DrawRect(new Rect2(lp - new Vector2(3, 3), new Vector2(6, 6)), new Color(0, 0, 0, 0.7f), false, 1);
        }
        if (QuestTargets?.Invoke() is { Count: > 0 } targets)
            foreach (var t in targets)
            {
                var lp = ToLocal(t.X, t.Y);
                var c = new Vector2(Mathf.Clamp(lp.X, 8, Size.X - 8), Mathf.Clamp(lp.Y, 8, Size.Y - 8));
                DrawStar(c, c == lp ? 8 : 6, new Color(1f, 0.85f, 0.2f));
            }
        string localKey = LocalKey?.Invoke() ?? "";
        if (store != null)
        {
            // Người chơi co-op và boss. Boss ra ngoài khung thì ghim ở mép để vẫn biết hướng.
            var font = ThemeDB.FallbackFont;
            foreach (var a in store.All.Values)
            {
                if (a.Kind == "M" && IsMinimapBoss(a))
                {
                    DrawBossMarker(a, font);
                    continue;
                }
                if (a.Kind != "P" || a.Key == localKey) continue;
                var lp = ToLocal(a.X, a.Z);
                var p = new Vector2(Mathf.Clamp(lp.X, 6, Size.X - 6), Mathf.Clamp(lp.Y, 6, Size.Y - 6));
                bool inside = p == lp;
                DrawCircle(p, inside ? 4.5f : 3.5f, inside ? UiColors.Link : new Color(UiColors.Link, 0.7f));
                DrawArc(p, inside ? 4.5f : 3.5f, 0, Mathf.Tau, 12, new Color(0, 0, 0, 0.85f), 1.2f);
                string label = a.Name;
                const int fs = 11;
                float w = font.GetStringSize(label, HorizontalAlignment.Left, -1, fs).X;
                var tp = new Vector2(Mathf.Clamp(p.X - w / 2, 2, Mathf.Max(2, Size.X - w - 2)), p.Y - 7 < fs ? p.Y + 6 + fs : p.Y - 7);
                DrawStringOutline(font, tp, label, HorizontalAlignment.Left, -1, fs, 3, new Color(0, 0, 0, 0.9f));
                DrawString(font, tp, label, HorizontalAlignment.Left, -1, fs, new Color(0.75f, 0.9f, 1f));
            }
            var me = store.Get(localKey);
            if (me != null)
            {
                var lp = ToLocal(me.X, me.Z);
                var p = new Vector2(Mathf.Clamp(lp.X, 6, Size.X - 6), Mathf.Clamp(lp.Y, 6, Size.Y - 6));
                DrawArrow(p, _yaw);
            }
        }
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(UiColors.Jade, 0.8f), false, 2);
    }

    private void DrawBossMarker(ActorInfo boss, Font font)
    {
        var lp = ToLocal(boss.X, boss.Z);
        var p = new Vector2(Mathf.Clamp(lp.X, 8, Size.X - 8), Mathf.Clamp(lp.Y, 8, Size.Y - 8));
        bool inside = p == lp;
        var color = new Color(1f, 0.32f, 0.18f);
        DrawStar(p, inside ? 8 : 6, color);
        string label = boss.Name;
        const int fs = 11;
        float w = font.GetStringSize(label, HorizontalAlignment.Left, -1, fs).X;
        var tp = new Vector2(Mathf.Clamp(p.X - w / 2, 2, Mathf.Max(2, Size.X - w - 2)), p.Y + 10);
        DrawStringOutline(font, tp, label, HorizontalAlignment.Left, -1, fs, 3, new Color(0, 0, 0, 0.9f));
        DrawString(font, tp, label, HorizontalAlignment.Left, -1, fs, new Color(1f, 0.72f, 0.35f));
    }

    private static bool IsMinimapBoss(ActorInfo actor)
        => actor.IsBoss && actor.Hp > 0
           // Chỉ boss xuất hiện theo lịch / sự kiện mới có dấu trên minimap.
           && (actor.Key.StartsWith("M_wb_", StringComparison.Ordinal)
               || actor.Key.StartsWith("M_caothu_", StringComparison.Ordinal)
               || actor.Key.StartsWith("M_bpy_", StringComparison.Ordinal));

    private void DrawAreaLabel()
    {
        string area = UiTextFormatter.Zone(Session?.Invoke()?.ZoneId ?? "world");
        const int fs = 12;
        float width = ThemeDB.FallbackFont.GetStringSize(area, HorizontalAlignment.Left, -1, fs).X + 12;
        var rect = new Rect2((Size.X - width) / 2, 5, width, fs + 8);
        DrawStyleBox(new StyleBoxFlat { BgColor = new Color(0.02f, 0.05f, 0.06f, 0.78f), CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4 }, rect);
        DrawString(ThemeDB.FallbackFont, new Vector2(rect.Position.X + 6, rect.Position.Y + fs + 1), area,
            HorizontalAlignment.Left, -1, fs, new Color(0.85f, 0.95f, 0.92f));
    }

    /// <summary>Khoáng, gỗ, tơ, da, thảo dược.</summary>
    public static readonly Color[] GatherColors =
    {
        new(0.62f, 0.70f, 0.80f), new(0.62f, 0.42f, 0.22f), new(0.95f, 0.80f, 0.95f), new(0.85f, 0.60f, 0.35f), new(0.35f, 0.90f, 0.40f),
    };

    private void DrawStar(Vector2 c, float r, Color col)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = -Mathf.Pi / 2 + i * Mathf.Pi / 5;
            pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? r : r * 0.45f);
        }
        DrawColoredPolygon(pts, col);
        var outline = new Vector2[11];
        System.Array.Copy(pts, outline, 10);
        outline[10] = pts[0];
        DrawPolyline(outline, new Color(0.25f, 0.15f, 0f), 1.2f);
    }

    private static Color NpcColor(ContentDatabase c, string npcId)
    {
        if (!c.Npcs.TryGetValue(npcId, out var n)) return Colors.White;
        if (!string.IsNullOrEmpty(n.DungeonId)) return new Color(0.75f, 0.45f, 1f);
        if (!string.IsNullOrEmpty(n.TeleportZoneId)) return UiColors.Link;
        if (n.QuestIds.Count > 0) return UiColors.Good;
        if (n.ShopItemIds.Count > 0) return UiColors.Accent;
        return Colors.White;
    }

    private void DrawDiamond(Vector2 c, Color col, float r)
        => DrawColoredPolygon(new[] { c + new Vector2(0, -r), c + new Vector2(r, 0), c + new Vector2(0, r), c + new Vector2(-r, 0) }, col);

    private void DrawArrow(Vector2 c, float yaw)
    {
        var d = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
        var n = new Vector2(-d.Y, d.X);
        DrawColoredPolygon(new[] { c + d * 8, c - d * 5 + n * 5, c - d * 2, c - d * 5 - n * 5 }, Colors.White);
        DrawPolyline(new[] { c + d * 8, c - d * 5 + n * 5, c - d * 2, c - d * 5 - n * 5, c + d * 8 }, new Color(0, 0, 0, 0.8f), 1.2f);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed) { _pressing = true; _dragging = false; _pressPos = mb.Position; }
                else if (_pressing)
                {
                    // Bấm không kéo: camera nhìn tới đó như trước.
                    if (!_dragging) { var w = ToWorld(mb.Position); PanCamera?.Invoke(w.X, w.Y); }
                    _pressing = _dragging = false;
                }
                AcceptEvent();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.Right) { Recenter(); AcceptEvent(); }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp) { SetZoom(_zoom - 1, mb.Position); AcceptEvent(); }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown) { SetZoom(_zoom + 1, mb.Position); AcceptEvent(); }
        }
        else if (e is InputEventMouseMotion mm && _pressing)
        {
            if (!_dragging && (mm.Position - _pressPos).Length() >= DragThreshold) _dragging = true;
            if (_dragging)
            {
                // Kéo bản đồ: khung nhìn đi ngược hướng chuột, thôi bám nhân vật.
                float r = Radii[_zoom];
                _follow = false;
                _center = ClampCenter(_center - new Vector2(mm.Relative.X / Size.X * 2 * r, mm.Relative.Y / Size.Y * 2 * r));
                QueueRedraw();
            }
            AcceptEvent();
        }
    }
}
