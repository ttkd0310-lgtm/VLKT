using System.Collections.Generic;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>Tiến Cấp (U): Chuyển Sinh, Hoá Cảnh, Kinh Mạch và Kim Xà, mỗi mục một tab có điều kiện và nút hành động rõ ràng.</summary>
public partial class ProgressionWindow : GameWindow
{
    private static readonly (string code, string name, string desc)[] Paths =
    {
        ("Long", "Thiên Long", "Cân bằng, thiên về ngoại công."),
        ("Phung", "Phượng Hoàng", "Nội công và tốc độ xuất chiêu."),
        ("Ho", "Bạch Hổ", "Bạo kích và phá địch."),
        ("Quy", "Huyền Vũ", "Phòng thủ, vô cụ và sinh lực."),
    };

    private readonly MainController _main;
    private readonly TabContainer _tabs = new();
    private readonly VBoxContainer _cs = new(), _hc = new(), _km = new(), _kx = new(), _brew = new(), _forge = new();

    public ProgressionWindow(MainController main)
    {
        _main = main;
        WindowId = "progression"; WindowTitle = "Tiến Cấp"; HotkeyHint = "U";
        HelpText = "Chuyển Sinh: về cấp 40 nhưng mạnh hơn vĩnh viễn. Hoá Cảnh: ở cấp 100, mỗi 100 kinh nghiệm nhận được thành 1 kinh nghiệm Hoá Cảnh. Kinh Mạch: dùng điểm nhận khi Chuyển Sinh.";
        SetContentSize(new Vector2(600, 560));
    }

    protected override void Build()
    {
        foreach (var (box, name) in new[] { (_cs, "Chuyển Sinh"), (_hc, "Hoá Cảnh"), (_km, "Kinh Mạch"), (_kx, "Kim Xà"), (_brew, "Chế thuốc"), (_forge, "Rèn") })
        {
            var sc = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            box.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            box.AddThemeConstantOverride("separation", 8);
            sc.AddChild(box);
            _tabs.AddChild(sc);
        }
        Body.AddChild(_tabs);
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _cs == null) return;
        foreach (var b in new[] { _cs, _hc, _km, _kx, _brew, _forge })
            foreach (var c in b.GetChildren()) { b.RemoveChild(c); c.QueueFree(); }
        var p = s.Progression;
        BuildChuyenSinh(s, p); BuildHoaCanh(s, p); BuildKinhMach(p); BuildKimXa(p); BuildBrewing(p); BuildForge(p);
    }

    private static Label Line(string t, Color? c = null) => ScreenKit.Text(t, VlktTheme.FontBody, c ?? UiColors.Text, false);

    private void BuildChuyenSinh(PlayerSession s, ProgressionState p)
    {
        _cs.AddChild(Line($"Chuyển Sinh hiện tại: {p.ChuyenSinh}/12", UiColors.Accent));
        _cs.AddChild(Line(p.CsPath == ChuyenSinhPath.None ? "Chưa chọn nhánh." : $"Nhánh: {PathName(p.CsPath)}"));
        bool can = s.Entity.Level >= 100 && p.ChuyenSinh < 12;
        _cs.AddChild(Line(s.Entity.Level >= 100 ? "Bạn đủ điều kiện (cấp 100)." : $"Cần đạt cấp 100 (hiện {s.Entity.Level}).", s.Entity.Level >= 100 ? UiColors.Good : UiColors.Error));
        if (p.CsPath == ChuyenSinhPath.None)
        {
            _cs.AddChild(Line("Chọn nhánh Chuyển Sinh (chỉ chọn một lần, ghi nhớ cho các lần sau):"));
            foreach (var (code, name, desc) in Paths) _cs.AddChild(PathButton(code, name, desc, can));
        }
        else _cs.AddChild(PathButton(p.CsPath.ToString(), $"Chuyển Sinh lên {p.ChuyenSinh + 1}", "Về cấp 40, nhận thêm 8 điểm Kinh Mạch và chỉ số vĩnh viễn.", can));
    }

    private Control PathButton(string code, string name, string desc, bool can)
    {
        var b = new Button { Text = $"{name} — {desc}", Disabled = !can, FocusMode = Control.FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
        b.Pressed += () => ConfirmDialog.Ask("Chuyển Sinh sẽ đưa bạn về cấp 40 (giữ lại sức mạnh vĩnh viễn). Tiếp tục?", () => CallDeferred(nameof(DoChuyenSinhDeferred), code), "Chuyển Sinh");
        return b;
    }

    private void DoChuyenSinhDeferred(string code) => _main.Net.DoUiAction("chuyensinh", code);

    private static string PathName(ChuyenSinhPath p) => p switch
    {
        ChuyenSinhPath.Long => "Long Tử", ChuyenSinhPath.Phung => "Phụng Tử", ChuyenSinhPath.Ho => "Hổ Tử", ChuyenSinhPath.Quy => "Ưng Tử", _ => "Chưa chọn",
    };

    private void BuildHoaCanh(PlayerSession s, ProgressionState p)
    {
        _hc.AddChild(Line($"Hoá Cảnh cấp {p.HoaCanhLevel}/6 — mạch {p.HoaCanhMeridian}/10", UiColors.Accent));
        long need = 5000L * (p.HoaCanhLevel + 1);
        var bar = new HudBar(20) { Fill = UiColors.Exp, Animate = false };
        bar.Set(System.Math.Min(p.HoaCanhExp, need), need, $"{UiTextFormatter.Number(p.HoaCanhExp)} / {UiTextFormatter.Number(need)}");
        _hc.AddChild(bar);
        _hc.AddChild(Line("Kinh nghiệm vượt cấp 100 được cộng vào đây.", UiColors.TextDim));
        bool maxed = p.HoaCanhLevel >= 6;
        bool needsPill = p.HoaCanhMeridian >= 10;
        var b = new Button { Text = maxed ? "Đã đạt tối đa" : needsPill ? "Dùng Hồi Tiên Đơn trong túi" : "Đột phá", Disabled = maxed || needsPill || p.HoaCanhExp < need || s.Entity.Level < 100, FocusMode = Control.FocusModeEnum.None };
        b.Pressed += () => _main.Net.DoUiAction("hoacanh");
        _hc.AddChild(b);
    }

    private void BuildKinhMach(ProgressionState p)
    {
        p.NormalizeKinhMachState();
        var realm = KinhMachCatalog.GetRealmDef(p.DanDienRealm);
        _km.AddChild(Line($"Cảnh giới Đan Điền: {realm.Name} ({p.DanDienRealm}/6)", UiColors.Accent));
        _km.AddChild(Line($"Điểm Kinh Mạch còn: {p.KinhMachPoints} (đã nhận {p.TotalKinhMachPointsEarned}/{KinhMachCatalog.MaxTotalKinhMachPoints})"));
        _km.AddChild(Line($"Chân khí hiện có: {UiTextFormatter.Number(p.ChanKhi)}   ·   Đan Điền: {UiTextFormatter.Number(p.DanDienChanKhi)} / {UiTextFormatter.Number(p.KhiHaiCap)}", UiColors.Text));

        if (p.DanDienRealm < KinhMachCatalog.MaxAcupointLevel)
        {
            var next = KinhMachCatalog.GetRealmDef(p.DanDienRealm + 1);
            var bar = new HudBar(20) { Fill = UiColors.Exp, Animate = false };
            bar.Set(System.Math.Min(p.DanDienChanKhi, next.RequiredChanKhi), next.RequiredChanKhi,
                $"{UiTextFormatter.Number(p.DanDienChanKhi)} / {UiTextFormatter.Number(next.RequiredChanKhi)} ({next.Name})");
            _km.AddChild(bar);
        }

        int totalSpent = 0;
        foreach (var branch in new[] { KinhMachBranch.Nham, KinhMachBranch.Doc, KinhMachBranch.Doi, KinhMachBranch.Xung })
        {
            int branchPts = 0;
            int opened = 0;
            foreach (var def in KinhMachCatalog.All)
            {
                if (def.Branch != branch) continue;
                int lv = p.Acupoints.GetValueOrDefault(def.Id, 0);
                branchPts += lv;
                if (lv > 0) opened++;
            }
            totalSpent += branchPts;
            string bName = branch switch
            {
                KinhMachBranch.Nham => "Nhâm Mạch",
                KinhMachBranch.Doc => "Đốc Mạch",
                KinhMachBranch.Doi => "Đới Mạch",
                _ => "Xung Mạch"
            };
            _km.AddChild(Line($"• {bName}: {opened}/15 huyệt đã thông ({branchPts} điểm)", UiColors.TextDim));
        }
        _km.AddChild(Line($"Tổng điểm đã đả thông: {totalSpent}", UiColors.Text));

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 8);

        var openBtn = new Button
        {
            Text = "Mở bảng Kinh Mạch đầy đủ (L)",
            FocusMode = Control.FocusModeEnum.None,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        openBtn.Pressed += () => _main.Ui.Windows.Open("kinhmach");
        actions.AddChild(openBtn);

        var absorbBtn = new Button
        {
            Text = $"Dung nạp {UiTextFormatter.Number(KinhMachCatalog.AbsorbStepNormal)} Chân khí",
            Disabled = p.DanDienChanKhi >= p.KhiHaiCap || p.ChanKhi < System.Math.Min(KinhMachCatalog.AbsorbStepNormal, p.KhiHaiCap - p.DanDienChanKhi),
            FocusMode = Control.FocusModeEnum.None
        };
        absorbBtn.Pressed += () => _main.Net.DoUiAction("dandien_absorb", "normal");
        actions.AddChild(absorbBtn);

        _km.AddChild(actions);
    }

    private void BuildKimXa(ProgressionState p)
    {
        _kx.AddChild(Line($"Kim Xà cấp {p.KimXaTier}/9", UiColors.Accent));
        string[] labels = { "Áo choàng", "Huy chương", "Giày" };
        for (int i = 0; i < 3; i++)
        {
            var piece = p.KimXa[i];
            _kx.AddChild(Line($"{labels[i]}: {piece.Label} · Cấp {piece.Tier}/9 · +{piece.Enhance}/15", UiColors.Text));
        }
        _kx.AddChild(Line("Gặp Mạc Tam ở Đại Lý. Ba món cùng hệ kích hoạt thưởng theo cấp thấp nhất.", UiColors.TextDim));
    }
}
