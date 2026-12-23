using Godot;

namespace VLKT.Presentation;

/// <summary>Bối cảnh dùng chung để quyết định hiển thị trên đầu mọi actor trong một lượt cập nhật snapshot.</summary>
public readonly record struct OverheadContext(string LocalKey, string SelectedKey, string HoverKey, int LocalLevel, Vector3 LocalPos);

/// <summary>
/// Tên, cấp và thanh máu trên đầu actor (đã dựng sẵn trong CreateActorVisual): chỉ cập nhật chữ, màu và độ hiện.
/// Quy tắc: không in số máu trên đầu; thanh máu chỉ hiện khi bị thương, được chọn hoặc rê chuột (người chơi/đồng hành luôn hiện);
/// quái ở xa quá <see cref="FarDistance"/> ẩn tên và thanh máu; quái hơn mình 10 cấp thì tên đỏ.
/// </summary>
public static class ActorOverhead
{
    public const float FarDistance = 40f;
    public static readonly Color PlayerColor = new(0.96f, 0.96f, 0.92f);
    public static readonly Color PartyColor = new(0.45f, 0.95f, 0.50f);
    public static readonly Color CompanionColor = new(0.45f, 0.90f, 0.95f);
    public static readonly Color MobColor = new(0.96f, 0.96f, 0.96f);
    public static readonly Color DangerColor = new(1.00f, 0.38f, 0.34f);
    public static readonly Color BossColor = new(1.00f, 0.66f, 0.20f);

    /// <summary>Màu tên theo quan hệ với người chơi cục bộ.</summary>
    public static Color NameColor(string kind, string key, bool isBoss, int level, in OverheadContext ctx, bool isElite = false)
    {
        if (kind == "P") return key == ctx.LocalKey ? PlayerColor : PartyColor;
        if (kind == "C") return CompanionColor;
        if (isBoss) return BossColor;
        if (isElite) return EliteLook.NameColor; // map gốc: tên Tinh Anh xanh lam (qF)
        return level >= ctx.LocalLevel + 10 ? DangerColor : MobColor;
    }

    public static string NameText(string kind, string name, int level, int chuyenSinh)
    {
        if (kind != "M") return name;
        return chuyenSinh > 0 ? $"{name}  CS{chuyenSinh} Lv.{level}" : $"{name}  Lv.{level}";
    }

    public static void Update(Node3D node, string kind, string key, string name, int level, int chuyenSinh, float hp, float maxHp, bool isBoss, in OverheadContext ctx, VLKT.Core.ElementType? element = null)
    {
        bool alive = hp > 0.5f;
        bool selected = key == ctx.SelectedKey, hovered = key == ctx.HoverKey;
        float dist = new Vector2(node.GlobalPosition.X - ctx.LocalPos.X, node.GlobalPosition.Z - ctx.LocalPos.Z).Length();
        // Boss luôn có thông tin trên đầu để người chơi theo dõi dù đứng xa hay chưa chọn mục tiêu.
        bool near = kind != "M" || dist <= FarDistance || selected || isBoss;
        bool friendly = kind is "P" or "C";
        bool elite = kind == "M" && !isBoss && VLKT.Core.MobEliteRules.IsEliteName(name);

        var lbl = node.GetNodeOrNull<OverheadName>(Interned.Path(OverheadName.NodeName));
        if (lbl != null)
        {
            lbl.Text = NameText(kind, name, level, chuyenSinh);
            lbl.Color = NameColor(kind, key, isBoss, level, ctx, elite);
            lbl.Element = element == VLKT.Core.ElementType.VoHe ? null : element;
            lbl.Highlighted = selected || hovered;
            lbl.Visible = near && alive;
        }
        // Tinh Anh luôn hiện thanh máu (khung xanh) khi ở gần để dễ nhận ra giữa bãi quái
        bool showBar = alive && near && maxHp > 0 && (friendly || isBoss || elite || selected || hovered || hp < maxHp - 0.5f);
        var bar = node.GetNodeOrNull<OverheadHpBar>(Interned.Path(OverheadHpBar.NodeName));
        if (bar != null)
        {
            // Vừa hiện lại (trước đó ẩn) thì nhảy thẳng tới mức máu, chỉ chạy hiệu ứng khi đang nhìn thấy thanh
            bar.SetRatio(hp / Mathf.Max(1f, maxHp), snap: !bar.Visible);
            bar.Visible = showBar;
        }
        var ring = node.GetNodeOrNull<MeshInstance3D>(Interned.Path("SelectionRing"));
        if (ring != null) ring.Visible = alive && (friendly || selected || hovered);
        var aura = node.GetNodeOrNull<Node3D>(Interned.Path(EliteLook.AuraNodeName));
        if (aura != null) aura.Visible = alive;
    }
}
