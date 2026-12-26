using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Kỹ Năng (K) dạng cây chuẩn VLKT 2.396:
/// có ảnh môn phái làm nền chìm (watermark), mỗi nhánh một cột, mũi tên nối sáng theo điều kiện tiền đề,
/// ô icon có cấp hiện tại + nút nâng cấp trực tiếp, kéo thả xuống thanh hành động. Hàng cuối là Trấn Phái.
/// </summary>
public partial class SkillsWindow : GameWindow
{
    private readonly MainController _main;
    private readonly Label _points = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
    private readonly Label _sect = ScreenKit.Text("", VlktTheme.FontBody, UiColors.JadeLight, true, HorizontalAlignment.Right);
    private SkillTreeCanvas _canvas = null!;
    private string _builtFor = "";

    public SkillsWindow(MainController main)
    {
        _main = main;
        WindowId = "skills"; WindowTitle = "Kỹ Năng Môn Phái"; HotkeyHint = "K";
        HelpText = "Bấm vào kỹ năng để nâng cấp bằng điểm kỹ năng. Kéo kỹ năng xuống thanh hành động để đổi phím. Mũi tên sáng là đã đủ tiền đề.";
        SetContentSize(new Vector2(650, 650));
    }

    protected override void Build()
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        Body.AddChild(v);

        var headBar = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 12);
        _points.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(_points);
        head.AddChild(_sect);
        headBar.AddChild(head);
        v.AddChild(headBar);

        var treeFrame = new PanelContainer { ThemeTypeVariation = "InsetPanel", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _canvas = new SkillTreeCanvas { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(_canvas);
        treeFrame.AddChild(scroll);
        v.AddChild(treeFrame);

        var legend = ScreenKit.Text(TouchMode.Active
            ? "Viền xanh: có thể học  ·  Viền vàng: tối đa  ·  Chạm vào chiêu để nâng cấp hoặc gán vào nút"
            : "Viền xanh: có thể học  ·  Viền vàng: tối đa  ·  Kéo chiêu chủ động xuống thanh phím tắt", VlktTheme.FontTiny, UiColors.TextDim, false, HorizontalAlignment.Center);
        v.AddChild(legend);
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _canvas == null) return;
        var e = s.Entity;
        _points.Text = $"Điểm kỹ năng khả dụng: {e.SkillPoints}";
        _sect.Text = $"{UiTextFormatter.Sect(_main.Content, e.SectId)} · {UiTextFormatter.Branch(_main.Content, e.SectId, e.Branch)}";
        string branchKey = $"{e.SectId}:{e.Branch}";
        if (_builtFor != branchKey)
        {
            _builtFor = branchKey;
            List<SkillDefinition> skills;
            if (_main.Content.Sects.TryGetValue(e.SectId, out var sectDef))
            {
                var br = sectDef.Branches.FirstOrDefault(b => b.Id == e.Branch) ?? sectDef.Branches.FirstOrDefault();
                skills = br != null
                    ? br.SkillIds.Where(_main.Content.Skills.ContainsKey).Select(id => _main.Content.Skills[id]).ToList()
                    : _main.Content.Skills.Values.Where(k => k.SectId == e.SectId).ToList();
            }
            else
                skills = _main.Content.Skills.Values.Where(k => k.SectId == e.SectId).ToList();
            _canvas.SetWatermark(SectArt.Portrait(e.SectId));
            _canvas.Rebuild(skills, _main.Content, id => _main.Net.DoUiAction("skill", id));
        }
        _canvas.Update(e, _main.Content);
    }
}

/// <summary>Vùng vẽ cây kỹ năng: nền tranh môn phái chìm, đặt ô theo cột nhánh và độ sâu tiền đề, vẽ mũi tên nối.</summary>
public partial class SkillTreeCanvas : Control
{
    private const float Cell = 70, GapX = 18, GapY = 34, HeaderH = 30, ColGap = 22;
    private readonly Dictionary<string, ItemSlot> _slots = new();
    private readonly Dictionary<string, Label> _badges = new();
    private readonly Dictionary<string, Label> _reqLabels = new();
    private readonly List<(SkillDefinition from, SkillDefinition to)> _links = new();
    private CombatEntity? _entity;
    private Texture2D? _watermark;

    public void SetWatermark(Texture2D? tex) { _watermark = tex; QueueRedraw(); }

    public void Rebuild(List<SkillDefinition> skills, ContentDatabase content, System.Action<string> upgrade)
    {
        foreach (var c in GetChildren()) { RemoveChild(c); c.QueueFree(); }
        _slots.Clear(); _badges.Clear(); _reqLabels.Clear(); _links.Clear();
        var byId = skills.ToDictionary(k => k.Id);
        var columns = skills.GroupBy(k => k.IsMatTich ? 4 : (k.IsTranPhai || k.BranchIndex >= 3 ? 3 : k.BranchIndex)).OrderBy(g => g.Key).ToList();
        float x = 12, maxY = 0;
        foreach (var col in columns.Where(c => c.Key < 3))
        {
            var rows = Layout(col.ToList(), byId);
            float width = rows.Max(r => r.Count) * (Cell + GapX) - GapX;
            string title = UiTextFormatter.Branch(content, col.First().SectId, col.First().Branch);
            var head = ScreenKit.Text(title, VlktTheme.FontSmall, UiColors.GoldBright, true, HorizontalAlignment.Center);
            head.Position = new Vector2(x, 4); head.Size = new Vector2(width, HeaderH);
            AddChild(head);
            for (int r = 0; r < rows.Count; r++)
                for (int i = 0; i < rows[r].Count; i++)
                {
                    float rowW = rows[r].Count * (Cell + GapX) - GapX;
                    PlaceSkill(rows[r][i], new Vector2(x + (width - rowW) / 2 + i * (Cell + GapX), HeaderH + 6 + r * (Cell + GapY)), upgrade, byId);
                }
            maxY = System.Math.Max(maxY, HeaderH + 6 + rows.Count * (Cell + GapY));
            x += width + ColGap;
        }
        float tranPhaiY = maxY + 10;
        var tp = columns.FirstOrDefault(c => c.Key == 3);
        if (tp != null)
        {
            var head = ScreenKit.Text("✦ Trấn Phái (yêu cầu Chuyển Sinh 4)", VlktTheme.FontSmall, UiColors.Warn, true, HorizontalAlignment.Left);
            head.Position = new Vector2(12, tranPhaiY); head.Size = new Vector2(Mathf.Max(x, 300), HeaderH);
            AddChild(head);
            int i = 0;
            foreach (var k in tp.OrderBy(k => k.Slot)) PlaceSkill(k, new Vector2(12 + i++ * (Cell + GapX), tranPhaiY + HeaderH), upgrade, byId);
            maxY = tranPhaiY + HeaderH + Cell + 22;
        }
        var mt = columns.FirstOrDefault(c => c.Key == 4);
        if (mt != null)
        {
            float mtY = maxY + 6;
            var head = ScreenKit.Text("✦ Mật Tịch Cao Cấp (ô 14 · mở qua Mật Tịch Y)", VlktTheme.FontSmall, UiColors.Accent, true, HorizontalAlignment.Left);
            head.Position = new Vector2(12, mtY); head.Size = new Vector2(Mathf.Max(x, 340), HeaderH);
            AddChild(head);
            int i = 0;
            foreach (var k in mt.OrderBy(k => k.Id)) PlaceSkill(k, new Vector2(12 + i++ * (Cell + GapX), mtY + HeaderH), upgrade, byId);
            maxY = mtY + HeaderH + Cell + 22;
        }
        CustomMinimumSize = new Vector2(System.Math.Max(x - ColGap + 12, 320), maxY);
        QueueRedraw();
    }

    private static List<List<SkillDefinition>> Layout(List<SkillDefinition> list, Dictionary<string, SkillDefinition> byId)
    {
        int Depth(SkillDefinition k, int guard = 0) =>
            string.IsNullOrEmpty(k.PrereqSkillId) || guard > 12 || !byId.TryGetValue(k.PrereqSkillId, out var p) || !list.Contains(p) ? 0 : 1 + Depth(p, guard + 1);
        return list.GroupBy(k => Depth(k)).OrderBy(g => g.Key).Select(g => g.OrderBy(k => k.Slot).ToList()).ToList();
    }

    private void PlaceSkill(SkillDefinition k, Vector2 pos, System.Action<string> upgrade, Dictionary<string, SkillDefinition> byId)
    {
        var slot = new ItemSlot(Cell) { Position = pos, TouchLeftLabel = "Nâng cấp" };
        slot.LeftClicked = () => upgrade(k.Id);
        AddChild(slot);

        var badge = ScreenKit.Text("", VlktTheme.FontTiny + 1, Colors.White, true, HorizontalAlignment.Right);
        badge.Position = pos + new Vector2(0, Cell - 20); badge.Size = new Vector2(Cell - 4, 20);
        badge.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(badge);

        string reqTxt = k.IsMatTich ? "MT" : k.IsTranPhai ? "TP" : k.RequiredChuyenSinh > 0 ? $"Cs{k.RequiredChuyenSinh}" : k.RequiredLevelBase > 1 ? $"{k.RequiredLevelBase}" : "1";
        var req = ScreenKit.Text(reqTxt, VlktTheme.FontTiny, UiColors.GoldBright, true, HorizontalAlignment.Center);
        req.Position = pos + new Vector2(0, Cell + 2); req.Size = new Vector2(Cell, 16);
        req.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(req);

        _slots[k.Id] = slot; _badges[k.Id] = badge; _reqLabels[k.Id] = req;
        if (!string.IsNullOrEmpty(k.PrereqSkillId) && byId.TryGetValue(k.PrereqSkillId, out var pre)) _links.Add((pre, k));
    }

    public void Update(CombatEntity e, ContentDatabase content)
    {
        _entity = e;
        foreach (var (id, slot) in _slots)
        {
            var k = content.Skills[id];
            int lv = e.SkillLevels.GetValueOrDefault(id, 0);
            bool can = e.SkillPoints >= e.SkillPointCostFor(k) && e.CanLearnSkill(k, out _);
            e.CanLearnSkill(k, out string reason);
            var icon = UiAssets.Load(k.IconPath);
            var frame = lv >= k.MaxLevel ? UiColors.GoldBright : can ? UiColors.Good : lv > 0 ? UiColors.JadeLight : UiColors.JadeDark;
            slot.SetContent(icon, k.Name[..1], frame, 0, 0, lv == 0);
            slot.SetLocked(lv == 0 && !can);
            slot.SetSelected(can);
            slot.DragData = lv > 0 && !k.IsPassive ? new SlotDragData { Source = "skill", Key = id, Icon = icon } : null;
            _badges[id].Text = can ? $"{lv}/{k.MaxLevel} ＋" : $"{lv}/{k.MaxLevel}";
            _badges[id].AddThemeColorOverride("font_color", can ? UiColors.Good : lv >= k.MaxLevel ? UiColors.GoldBright : Colors.White);
            slot.TooltipWidth = SkillTooltip.Width;
            slot.TooltipProvider = () => Tip(k, lv, can, reason, e, content);
        }
        QueueRedraw();
    }

    private static string Tip(SkillDefinition k, int lv, bool can, string reason, CombatEntity e, ContentDatabase c)
    {
        string status;
        if (lv >= k.MaxLevel) status = "[color=#ffd166]★ Đã đạt cấp tối đa.[/color]";
        else if (can) status = $"[color=#73eb85]▲ Bấm để nâng lên cấp {lv + 1} (tốn {e.SkillPointCostFor(k)} điểm kỹ năng).[/color]";
        else status = $"[color=#ff6b5c]✖ {SkillTooltip.Esc(reason)}[/color]";
        if (!k.IsPassive && lv > 0) status += "\n[color=#9fb5b0]Kéo xuống thanh phím tắt để gán phím.[/color]";
        return SkillTooltip.Build(k, lv, e, k.Hotkey, status);
    }

    public override void _Draw()
    {
        // Nền tranh môn phái chìm (watermark) như bản gốc VLKT 2.396
        if (_watermark != null)
        {
            var texSize = _watermark.GetSize();
            float scale = Mathf.Min(Size.X / Mathf.Max(1, texSize.X), Size.Y / Mathf.Max(1, texSize.Y)) * 0.85f;
            var drawSize = texSize * scale;
            var pos = (Size - drawSize) / 2f;
            DrawTextureRect(_watermark, new Rect2(pos, drawSize), false, new Color(0.60f, 0.88f, 0.85f, 0.14f));
        }

        foreach (var (from, to) in _links)
        {
            if (!_slots.TryGetValue(from.Id, out var a) || !_slots.TryGetValue(to.Id, out var b)) continue;
            bool met = _entity != null && _entity.SkillLevels.GetValueOrDefault(from.Id, 0) >= to.PrereqLevel;
            bool learned = _entity != null && _entity.SkillLevels.GetValueOrDefault(to.Id, 0) > 0;
            var col = learned ? UiColors.GoldBright : met ? UiColors.JadeLight : new Color(UiColors.Jade, 0.32f);
            var p0 = a.Position + new Vector2(Cell / 2, Cell + 16);
            var p1 = b.Position + new Vector2(Cell / 2, -2);
            var mid = (p0.Y + p1.Y) / 2;
            DrawPolyline(new[] { p0, new Vector2(p0.X, mid), new Vector2(p1.X, mid), p1 }, col, learned ? 2.8f : 2.2f, true);
            DrawColoredPolygon(new[] { p1, p1 + new Vector2(-5, -8), p1 + new Vector2(5, -8) }, col);
        }
    }
}
