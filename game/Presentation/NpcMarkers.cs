using Godot;
using VLKT.Core;
using VLKT.UI;

namespace VLKT.Presentation;

/// <summary>Gắn dấu '!' (nhiệm vụ mới, vàng) và '?' (chờ trả, xanh) lên đầu NPC; cập nhật 2 lần mỗi giây.</summary>
public partial class NpcMarkers : Node
{
    private readonly MainController _main;
    private double _t;
    public NpcMarkers(MainController main) { _main = main; }

    public override void _Process(double delta)
    {
        _t -= delta;
        if (_t > 0) return;
        _t = 0.5;
        var session = _main.Net?.LocalSession;
        foreach (var n in _main.World.InteractiveNpcs)
            Apply(n.node, NpcQuestMarker.For(n.npcId, session, _main.Content));
        // NPC bản đồ gốc: '!' trên NPC cần gặp ở bước Tân Thủ hiện tại / NPC giao chuỗi cốt truyện nhận được ngay,
        // '?' trên NPC cần gặp ở bước cốt truyện đang làm.
        string? tanThuNpc = session == null ? null : TanThuRules.MarkerNpc(session.Progression.Repeatable);
        // Chưởng Môn phái mình: '?' chờ trả, '!' có thể nhận nhiệm vụ Sư Môn.
        string? master = session == null ? null : SuMonTravel.MasterOf(session.Entity.SectId);
        char masterMark = session == null ? '\0' : SuMonRules.Marker(session.Progression.Repeatable);
        var story = _main.Content.Story;
        foreach (var (rawUnitId, node) in _main.World.ChunkNpcNodes)
        {
            char c = rawUnitId.Length == 0 ? '\0'
                : rawUnitId == tanThuNpc ? '!'
                : session != null && story != null ? StoryObjectives.Marker(story, rawUnitId, session.Progression, session.Entity.Level, session.Entity.ChuyenSinh)
                : '\0';
            if (rawUnitId == master && (c == '\0' || masterMark == '?')) c = masterMark;
            Apply(node, c);
        }
    }

    private static void Apply(Node3D node, char c)
    {
        if (!GodotObject.IsInstanceValid(node)) return;
        var lbl = node.GetNodeOrNull<Label3D>(Interned.Path("QuestMark"));
        if (c == '\0') { if (lbl != null) lbl.Visible = false; return; }
        if (lbl == null)
        {
            lbl = new Label3D { Name = "QuestMark", Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 76, OutlineSize = 14, NoDepthTest = true, Shaded = false, Position = new Vector3(0, 2.85f, 0) };
            node.AddChild(lbl);
        }
        lbl.Visible = true;
        lbl.Text = c.ToString();
        lbl.Modulate = c == '!' ? new Color(1f, 0.85f, 0.2f) : new Color(0.45f, 0.9f, 1f);
    }
}
