using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation;

namespace VLKT.UI;

/// <summary>
/// Minimap vuông (trên-phải): ảnh bản đồ gốc quanh nhân vật, chấm người chơi có hướng, đồng đội, NPC theo chức năng,
/// quái và thủ lĩnh. Nút +/- đổi tầm nhìn, bấm vào bản đồ để kéo camera tới đó (F1 để quay lại).
/// </summary>
public partial class Minimap : Control
{
    public const float WorldHalfExtent = 480f;       // bản đồ Godot trải từ -480 đến +480 theo X và Z
    private static readonly float[] Radii = { 60f, 110f, 200f, 480f };

    public Action<float, float>? PanCamera;
    public Func<ActorInfoStore>? Actors;
    public Func<string>? LocalKey;
    public Func<ContentDatabase>? Content;
    public Func<VLKT.Net.PlayerSession?>? Session;
    public Func<System.Collections.Generic.IReadOnlyList<(string npcId, string name, Vector3 pos)>>? Npcs;
    /// <summary>Điểm cần tới của nhiệm vụ cốt truyện đang làm: vẽ ngôi sao vàng, ra ngoài khung thì ghim ở mép.</summary>
    public Func<System.Collections.Generic.IReadOnlyList<Vector2>>? QuestTargets;

    private Texture2D? _map;
    private int _zoom = 1;
    private Vector2 _center;
    private float _yaw;
    private Vector2 _lastPos;

    public Minimap(float size = 200)
    {
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public override void _Ready()
    {
        _map = UiAssets.Load("textures/minimap.png");
        TooltipService.Attach(this, "Bản đồ nhỏ — bấm để nhìn tới đó, F1 để về nhân vật.\nCuộn chuột trên bản đồ để phóng to / thu nhỏ.");
        AddZoomButton("+", new Vector2(4, 4), () => SetZoom(_zoom - 1));
        AddZoomButton("−", new Vector2(4, 32), () => SetZoom(_zoom + 1));
    }

    private void AddZoomButton(string text, Vector2 pos, Action act)
    {
        var b = new Button { Text = text, Position = pos, CustomMinimumSize = new Vector2(24, 24), FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", VlktTheme.FontBody);
        b.Pressed += act;
        AddChild(b);
    }

    private void SetZoom(int z) { _zoom = Math.Clamp(z, 0, Radii.Length - 1); QueueRedraw(); }

    public void Tick()
    {
        var me = Actors?.Invoke().Get(LocalKey?.Invoke() ?? "");
        if (me != null)
        {
            var p = new Vector2(me.X, me.Z);
            if ((p - _lastPos).LengthSquared() > 0.01f) { _yaw = Mathf.Atan2(p.Y - _lastPos.Y, p.X - _lastPos.X); _lastPos = p; }
            _center = p;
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
        var store = Actors?.Invoke();
        var content = Content?.Invoke();
        if (Npcs != null && content != null)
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
        foreach (var r in GatherNodes.Regions)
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
            foreach (var a in store.All.Values)
            {
                var p = ToLocal(a.X, a.Z);
                if (!new Rect2(-8, -8, Size.X + 16, Size.Y + 16).HasPoint(p)) continue;
                if (a.Key == localKey) continue;
                switch (a.Kind)
                {
                    case "M": if (a.IsBoss) DrawCircle(p, 6, new Color(0.95f, 0.15f, 0.55f)); else DrawCircle(p, 2.5f, UiColors.Error); break;
                    case "P": DrawCircle(p, 4, UiColors.Link); break;
                    case "C": DrawCircle(p, 3, UiColors.Good); break;
                }
            }
            var me = store.Get(localKey);
            if (me != null) DrawArrow(ToLocal(me.X, me.Z), _yaw);
        }
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(UiColors.Jade, 0.8f), false, 2);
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
        if (e is InputEventMouseButton { Pressed: true } mb)
        {
            if (mb.ButtonIndex == MouseButton.Left) { var w = ToWorld(mb.Position); PanCamera?.Invoke(w.X, w.Y); AcceptEvent(); }
            else if (mb.ButtonIndex == MouseButton.WheelUp) { SetZoom(_zoom - 1); AcceptEvent(); }
            else if (mb.ButtonIndex == MouseButton.WheelDown) { SetZoom(_zoom + 1); AcceptEvent(); }
        }
    }
}
