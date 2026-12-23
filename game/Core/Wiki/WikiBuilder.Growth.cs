using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>Các hệ phát triển nhân vật. Chỉ số lấy bằng cách dựng thử ProgressionState và đọc đúng các dòng nó cộng.</summary>
public static partial class WikiBuilder
{
    private static IEnumerable<WikiPage> GrowthPages(WikiContext c)
    {
        yield return RebirthPage(c);
        yield return HoaCanhPage();
        yield return KinhMachPage(c);
        yield return EnhancePage(c);
        yield return MatTichPage(c);
        yield return JianghuPage(c);
        yield return KimXaPage(c);
        yield return CompanionPage();
        yield return MountPage(c);
        yield return LifeSkillPage(c);
        yield return LichDuyetPage(c);
        yield return KyTranPage(c);
        yield return TitlePage();
    }

    private static string RebirthBonus(ChuyenSinhPath path, int cs)
    {
        var all = new ProgressionState { ChuyenSinh = cs, CsPath = path }.GetProgressionModifiers();
        return string.Join(", ", all.Where(m => m.Source == "chuyensinh")
            .Where(m => m.Stat is not (StatKey.SucManh or StatKey.GanCot or StatKey.NoiCong or StatKey.ThanPhap)).Select(StatText));
    }

    private static WikiPage RebirthPage(WikiContext c)
    {
        var p = new WikiPage("grow/rebirth", Growth, "Chuyển sinh") { Subtitle = "Tối đa 12 lần, mở phụ bản và trang bị mới" };
        p.Text("Đạt cấp 100 thì gặp Thế Ngoại Cao Nhân, chọn hướng ở lần đầu rồi chuyển sinh. Hướng đã chọn giữ cho mọi lần sau.");
        int pot(int cs) => (int)new ProgressionState { ChuyenSinh = cs, CsPath = ChuyenSinhPath.Long }.GetProgressionModifiers().First(m => m.Source == "chuyensinh" && m.Stat == StatKey.SucManh).Value;
        p.Heading("Mỗi lần chuyển sinh").List(
            "Trở về cấp 40, giữ nguyên trang bị và kỹ năng.",
            $"+{pot(1)} vào cả bốn tiềm năng (tổng {N(pot(12))} ở chuyển sinh 12).",
            $"+{KinhMachCatalog.PointsPerChuyenSinh} điểm Kinh Mạch.",
            "Nhận quà ở Quan Viên Thoái Nhiệm.");
        p.Heading("Bốn hướng");
        foreach (var (path, name, who) in new[]
        {
            (ChuyenSinhPath.Long, "Thiên Long", "Tăng thẳng sát thương, nhánh nào cũng dùng được."),
            (ChuyenSinhPath.Phung, "Phượng Hoàng", "Ra chiêu nhanh và phát động phụ nhiều, hợp nhánh dựa vào kỹ năng."),
            (ChuyenSinhPath.Ho, "Hổ Tử", "Trâu bò, hợp người đứng trước chịu đòn."),
            (ChuyenSinhPath.Quy, "Ưng Tử", "Xuyên kháng và ít bị khống chế, hợp đánh boss."),
        })
            p.Entry("", name, who, $"Chuyển sinh 1: {RebirthBonus(path, 1)}.\nChuyển sinh 12: {RebirthBonus(path, 12)}.");
        p.Heading("Quà chuyển sinh");
        foreach (var s in c.Db.NpcCatalog.ShopSlots.Values.Where(s => s.Title.StartsWith("Nhận Thưởng Chuyển Sinh ", System.StringComparison.Ordinal))
                     .OrderBy(s => int.Parse(s.Title.Split(' ')[^1])))
            p.Entry(s.IconPath, "Chuyển sinh " + s.Title.Split(' ')[^1], "", string.Join(", ", HoatBatGuide.ChestRewards(s)) + ".");
        p.Heading("Điều kiện thêm theo từng cấp").Text("Cải Lão Hoàn Đồng ở Thế Ngoại Cao Nhân cần thêm vàng, chân khí và Thái Dịch Hỗn Nguyên Phổ đúng tầng. Phổ chỉ cho người chưa đạt tầng đó, lấy ở boss cuối hoặc bảo rương của phụ bản:");
        foreach (var s in c.Db.NpcCatalog.ShopSlots.Values.Where(s => s.RebirthTier > 0).OrderBy(s => s.RebirthTier))
        {
            var boss = ManualBosses.FirstOrDefault(b => b.Tier == s.RebirthTier).Unit;
            p.Entry(s.IconPath, $"Chuyển sinh {s.RebirthTier}", $"{N(s.PriceGold)} vàng, {N(s.ChanKhiCost)} chân khí",
                boss == null ? "" : $"Thái Dịch Hỗn Nguyên Phổ tầng {s.RebirthTier}: {ManualHowTo(c, boss)}.", boss == null ? "" : ManualLink(c, boss));
        }
        return p;
    }

    /// <summary>Tầng 2 và 3 nằm trong bảo rương của phụ bản chứ không rơi từ boss.</summary>
    private static DungeonDefinition? ChestDungeon(WikiContext c, string unit) => c.Db.Dungeons.Values.FirstOrDefault(d => d.Stages.Any(s => s.ChestUnitId == unit));

    private static string ManualHowTo(WikiContext c, string unit) => ChestDungeon(c, unit) is { } d ? $"mở {c.UnitName(unit)} trong {DungeonName(d)}" : $"hạ {c.UnitName(unit)}";

    private static string ManualLink(WikiContext c, string unit) => ChestDungeon(c, unit) is { } d ? DungeonId(d.Id) : BossId(unit);

    /// <summary>Boss rơi Thái Dịch Hỗn Nguyên Phổ từng tầng, hỏi thẳng luật thưởng.</summary>
    private static readonly (int Tier, string? Unit)[] ManualBosses = BuildManualBosses();

    private static (int, string?)[] BuildManualBosses()
    {
        string[] units = { "n05X", "n096", "n090", "n075", "n07R", "n081", "n0BG", "n0BS", "n0DI", "n0DT", "n0FF", "n0F3" };
        // Tầng n chỉ rơi cho người dưới chuyển sinh n: cấp cao nhất còn nhận được + 1 chính là tầng.
        return units.Select(u => (Enumerable.Range(0, 13).TakeWhile(cs => DungeonRewards.Manual(u, cs, 12) != null).Count(), (string?)u)).ToArray();
    }

    private static WikiPage HoaCanhPage()
    {
        var p = new WikiPage("grow/hoacanh", Growth, "Hóa Cảnh") { Subtitle = "Dùng kinh nghiệm thừa ở cấp 100" };
        p.Text("Mở khi đạt cấp 100. Có 6 cấp, mỗi cấp 10 mạch. Mở đủ 10 mạch thì dùng Hồi Tiên Đơn để lên cấp, các mạch bắt đầu lại từ đầu.");
        p.Heading("Kinh nghiệm Hóa Cảnh cho mỗi mạch").Facts(Enumerable.Range(0, 6).Select(l => ($"Đang ở cấp {l}", N(5000L * (l + 1)))).ToArray());
        string Bonus(int level, int meridian)
        {
            IEnumerable<StatModifier> At(int m) => new ProgressionState { HoaCanhLevel = level, HoaCanhMeridian = m }.GetProgressionModifiers().Where(m2 => m2.Source.StartsWith("hoacanh"));
            var before = meridian > 0 ? At(meridian - 1).GroupBy(m => m.Stat).ToDictionary(g => g.Key, g => g.Sum(m => m.Value)) : new();
            return string.Join(", ", At(meridian).GroupBy(m => m.Stat).Select(g => new StatModifier("", g.Key, g.Sum(m => m.Value) - before.GetValueOrDefault(g.Key)))
                .Where(m => System.Math.Abs(m.Value) > 1e-9).Select(StatText));
        }
        p.Heading("Chỉ số nhận được").Facts(Enumerable.Range(1, 10).Select(m => ($"Mạch {m}", Bonus(0, m))).ToArray());
        p.Text($"Mỗi cấp Hóa Cảnh giữ lại toàn bộ chỉ số mạch, thêm {Pct(.05)} giảm sát thương nội và ngoại, và +130 tiềm năng.");
        return p;
    }

    private static WikiPage KinhMachPage(WikiContext c)
    {
        var p = new WikiPage("grow/kinhmach", Growth, "Kinh Mạch") { Subtitle = $"4 mạch, {KinhMachCatalog.All.Count} huyệt, mỗi huyệt {KinhMachCatalog.MaxAcupointLevel} tầng" };
        p.Text($"Mở cửa sổ Kinh Mạch{c.Key("kinhmach")}. Dùng điểm Kinh Mạch để đả thông huyệt vị, huyệt sau cần huyệt trước. Tổng điểm tối đa là {KinhMachCatalog.MaxTotalKinhMachPoints}, " +
               "không đủ mở hết nên hãy chọn theo nhánh. Tẩy điểm ở Võ Sư.");
        p.Heading("Điểm Kinh Mạch lấy ở đâu").List(
            $"Mỗi lần chuyển sinh: {KinhMachCatalog.PointsPerChuyenSinh} điểm.",
            $"Mỗi nhiệm vụ hoàng kim: {KinhMachCatalog.PointsPerGoldenQuest} điểm.",
            $"Dùng Kinh Mạch Đồng Nhân, Ngân Nhân, Kim Nhân: {KinhMachCatalog.PointsPerItem} điểm mỗi cái, đồng thời mở rộng Khí Hải.");
        p.Heading("Đan Điền").Text($"Nạp chân khí vào Đan Điền để lên cảnh giới. Khí Hải ban đầu chứa {N(KinhMachCatalog.InitialKhiHaiCap)}, tối đa {N(KinhMachCatalog.MaxKhiHaiCap)}.");
        p.Facts(KinhMachCatalog.Realms.Select(r => (r.Name, r.RequiredChanKhi == 0 ? "Khởi đầu" : $"{N(r.RequiredChanKhi)} chân khí")).ToArray());
        foreach (var g in KinhMachCatalog.All.GroupBy(a => a.BranchDisplayName))
        {
            p.Heading(g.Key);
            p.Facts(g.OrderBy(a => a.Slot).Select(a => (a.Slot == 1 ? "Huyệt gốc" : a.Name.Replace(g.Key + " - ", ""), a.Slot switch
            {
                1 => "Mở đường cho các huyệt phía sau",
                15 => "Cường hóa tuyệt kỹ, khác nhau theo từng nhánh",
                _ => Cap(KinhMachCatalog.FormatEffectLine(a, 1, null, null).TrimStart('-', ' ')) + " mỗi tầng",
            })).ToArray());
        }
        return p;
    }

    private static WikiPage EnhancePage(WikiContext c)
    {
        var p = new WikiPage("grow/enhance", Growth, "Cường hóa, khảm đá và uẩn linh") { Subtitle = "Nâng trang bị đang mặc" };
        p.Heading("Cường hóa").Text("Gặp Thợ Rèn Mãnh Nham hoặc Thợ Rèn Lưu. Luôn thành công, tối đa +15. Hạ cấp thì được trả lại đá, không trả vàng.");
        p.Facts(Enumerable.Range(0, 15).Select(l => (l, cost: EquipmentEnhanceLogic.GetEnhanceCost(l)))
            .Select(x => ($"Lên +{x.l + 1}", $"{x.cost.goldCost} vàng, {x.cost.stoneQty} {x.cost.stoneName}")).ToArray());
        p.List("Ghép 5 Mảnh Thiên Thạch và 1 vàng thành 1 Thiên Thạch.", "Ghép 5 Thiên Thạch và 4 vàng thành 1 Thiên Thạch Tinh Thạch.");
        p.Heading("Khảm đá quý").List(
            $"Có 4 loại đá: {string.Join(", ", EventNpcRules.GemTypeNames)}.",
            "Trang bị có lỗ khảm thì gặp thợ rèn để khảm. Đá quý lấy từ boss, hoặc đổi Huân Chương Anh Hùng lấy túi đá.");
        p.Heading("Uẩn linh").Text("Dùng Linh Uẩn Phù khi đang mặc nón, áo hoặc quần tương ứng để thêm thuộc tính. Phù rơi từ boss Hoàng Kim. " +
            "Muốn lên cấp phải dùng phù cao hơn đúng một cấp; dùng phù cùng cấp thì đổi sang thuộc tính khác.");
        p.Facts(Enumerable.Range(0, 6).Select(l => ($"Lên cấp {l + 1}", $"tỉ lệ thành công {95 - 15 * l}%")).ToArray());
        return p;
    }

    private static WikiPage MatTichPage(WikiContext c)
    {
        var p = new WikiPage("grow/mattich", Growth, "Mật Tịch môn phái và Yếu Quyết") { Subtitle = "Sức mạnh riêng của từng nhánh" };
        p.Text($"Mở cửa sổ Mật Tịch{c.Key("mattich")}. Mật Tịch Sơ Cấp nhận từ mốc 50 nhiệm vụ Sư Môn, tu luyện bằng Tu Chân Yếu Quyết tới cấp 100, rồi nâng lên Cao Cấp.");
        p.Heading("Mật Tịch").List(
            "Mỗi cấp cộng thêm tiềm năng theo nhánh, xem ở trang từng nhánh.",
            "Cấp 10 mở kỹ năng Mật Tịch. Cứ mỗi 10 cấp, kỹ năng này tăng một cấp.",
            "Mật Tịch Cao Cấp bật thêm các dòng \"Mật Tịch Cao Cấp\" trong mô tả kỹ năng.");
        p.Heading("Yếu Quyết").List(
            "Mỗi nhánh có 12 Yếu Quyết, mỗi cuốn đổi cách hoạt động của một kỹ năng. Nhận từ mốc 60 nhiệm vụ Sư Môn trở đi.",
            $"Khảm tối đa {YeuQuyetRules.SlotCountMax} cuốn cùng lúc. Mật Tịch Sơ Cấp mở một ô mỗi 20 cấp, Cao Cấp mở đủ {YeuQuyetRules.SlotCountMax} ô.",
            "Có Mật Tịch Cao Cấp thì nâng được Yếu Quyết lên Cao Cấp bằng bạc và Yếu Quyết Tàn Quyển, nhớ tháo ra trước khi nâng.");
        p.Entry("", "Nhiệm vụ Sư Môn", "", "", "act/sumon");
        return p;
    }

    private static WikiPage JianghuPage(WikiContext c)
    {
        var p = new WikiPage("grow/jianghu", Growth, "Mật Tịch Giang Hồ") { Subtitle = $"{JianghuTomeRules.Count} cuốn, mỗi cuốn {JianghuTomeRules.MaxLevel} cấp" };
        p.Text($"Dùng chung cho mọi môn phái. Cuốn nào học rồi cũng cộng tiềm năng; chỉ một cuốn được chọn để dùng công năng chính. " +
               $"Cuốn có chiêu chủ động thì bấm phím thi triển{c.Key("jianghu_cast")}.");
        for (int tier = 1; tier <= 4; tier++)
        {
            p.Heading($"Bậc {tier}, mỗi cấp +{tier} cả bốn tiềm năng");
            for (int i = 1; i <= JianghuTomeRules.Count; i++)
            {
                if (JianghuTomeRules.Tier(i) != tier) continue;
                string at1 = string.Join(", ", Lines(JianghuTomeRules.EquippedModifiers(i, 1))), at10 = string.Join(", ", Lines(JianghuTomeRules.EquippedModifiers(i, JianghuTomeRules.MaxLevel)));
                double cd = JianghuTomeRules.Cooldown(i);
                p.Entry("", JianghuTomeRules.Name(i), at1.Length == 0 && cd > 0 && cd < 1e6 ? $"Chủ động, hồi {Num(cd)} giây" : "",
                    at1.Length > 0 ? $"Khi dùng, cấp 1: {at1}.\nCấp {JianghuTomeRules.MaxLevel}: {at10}." : i <= 4 ? "Khi dùng: đòn đánh thường gây thêm sát thương, tăng theo cấp." : "");
            }
        }
        p.Text("Đổi cuốn sơ cấp ở Thần Du Chân Nhân, nâng cấp bằng Võ Lâm Mật Tịch đúng bậc ở Đặc Sứ Võ Lâm.");
        return p;
    }

    private static WikiPage KimXaPage(WikiContext c)
    {
        var p = new WikiPage("grow/kimxa", Growth, "Trang bị Kim Xà") { Subtitle = "Áo choàng, huy chương, giày, 9 cấp" };
        p.Text("Nâng ở Mạc Tam. Chọn một trong ba hệ Ngoại Công, Phòng Ngự, Nội Công cho từng món. Đủ ba món cùng hệ thì nhận thêm thuộc tính bộ theo cấp thấp nhất.");
        IEnumerable<StatModifier> Set(int tier) => KimXaRule.Modifiers(new KimXaPiece[] { new(), new(), new() }, tier);
        p.Heading("Thuộc tính bộ").Facts(Enumerable.Range(1, 9).Select(t => ($"Bộ cấp {t}", string.Join(", ", Lines(Set(t).Skip(Set(t - 1).Count()))))).ToArray());
        p.Heading("Từng món ở cấp 1 và cấp 9");
        foreach (var (school, name) in new[] { (1, "Ngoại Công"), (2, "Phòng Ngự"), (3, "Nội Công") })
        {
            string At(int tier) => string.Join(", ", Lines(KimXaRule.Modifiers(new KimXaPiece[] { new(tier, school), new(tier, school), new(tier, school) }, 0)));
            p.Entry("", name, "", $"Cấp 1: {At(1)}.\nCấp 9: {At(9)}.");
        }
        return p;
    }

    private static WikiPage CompanionPage()
    {
        var p = new WikiPage("grow/companion", Growth, "Đồng Hành") { Subtitle = "Bạn đồng hành cho chỉ số, 9 cấp" };
        p.Text("Vân Du Chân Nhân tặng Trứng Linh Thú khi danh vọng đạt 10.000. Ấp trứng ra Chân Nguyên rồi cho xuất chiến. Tư chất càng cao càng mạnh, tối đa 120.");
        p.Heading("Lên cấp").Text("Cần bạc, chân khí, linh lực và Tiên Linh Quả. Tiên Linh Quả đổi từ bốn loại quả của cây Tứ Linh.");
        p.Facts(Enumerable.Range(1, 8).Select(l => ($"Lên cấp {l + 1}", $"{N((l + 1L) * (l + 1) * 11000)} bạc, {N(l * l * 15000L)} chân khí, {N(l * 1000)} linh lực, {1 + l / 2} Tiên Linh Quả")).ToArray());
        p.List("Đồng Hành luôn cho +20% kinh nghiệm hạ quái.", "Từ cấp 3 được thêm +40 cả bốn tiềm năng.", "Sách kỹ năng đồng hành đổi ở Yến Tiệc Bang Hội.");
        p.Entry("", "Cây Tứ Linh", "", "", "act/tulinh");
        return p;
    }

    private static WikiPage MountPage(WikiContext c)
    {
        var p = new WikiPage("grow/mount", Growth, "Thú cưỡi và ngoại hình") { Subtitle = $"{NgoaiHinhRules.Mounts.Count} loại thú cưỡi" };
        p.Text($"Lên hoặc xuống thú{c.Key("ride")}. Thú mua ở Mã Phu hoặc mở theo cấp Lịch Duyệt trong Bách Thú Trai. Dương Môn được cưỡi thú sớm hơn 10 cấp.");
        p.Heading("Tốc chạy cộng thêm").Facts(NgoaiHinhRules.Mounts.OrderBy(m => m.Speed)
            .Select(m => (m.Name, $"+{Num(m.Speed)}, cần {(m.ReqChuyenSinh > 0 ? $"chuyển sinh {m.ReqChuyenSinh}" : $"cấp {m.ReqLevel}")}")).ToArray());
        p.Text("Ngoại trang, vòng sáng, hình đồng hành và ảo hóa vũ khí chỉ đổi hình dáng, không cộng chỉ số.");
        return p;
    }

    private static WikiPage LifeSkillPage(WikiContext c)
    {
        var p = new WikiPage("grow/life", Growth, "Kỹ năng sống") { Subtitle = "5 nghề thu thập, chế thuốc và trang bị" };
        p.Text($"Mở cửa sổ Kỹ Năng Sống{c.Key("lifeskill")}. Đến đúng vùng, bấm vào điểm thu thập và đứng yên {Num(GatherNodes.ChannelSeconds)} giây. " +
               "Mỗi cấp nghề mở một vùng mới. Nguyên liệu dùng chế thuốc, đạo cụ và trang bị.");
        foreach (var g in GatherNodes.Regions.GroupBy(r => r.SkillIndex))
        {
            p.Heading(GatherNodes.Skills[g.Key].ProfessionName);
            p.Facts(g.OrderBy(r => r.Tier).Select(r => ($"Vùng cấp {r.Tier}", c.Place(r.Center.X, r.Center.Z))).ToArray());
        }
        return p;
    }

    private static WikiPage LichDuyetPage(WikiContext c)
    {
        var p = new WikiPage("grow/lichduyet", Growth, "Lịch Duyệt và Phúc Lợi") { Subtitle = "Quà và quyền lợi theo mức độ chơi, không cần nạp" };
        p.Text($"Mở cửa sổ Lịch Duyệt{c.Key("lichduyet")}. Điểm tự cộng theo những gì bạn đã làm và không bao giờ giảm.");
        p.Heading("Nguồn điểm").Facts(LichDuyetRules.Sources(new ProgressionState())
            .Select(s => (s.Name, $"{s.HowTo[..(s.HowTo.IndexOf(" (", System.StringComparison.Ordinal) is > 0 and var i ? i : s.HowTo.Length)]}, tối đa {N(s.MaxPoints)}")).ToArray());
        for (int l = 1; l <= LichDuyetRules.MaxLevel; l++)
            p.Heading($"Cấp {l}, cần {N(LichDuyetRules.Threshold(l))} điểm").List(LichDuyetRules.PerksAt(l))
                .Text($"Gói Phúc Lợi bậc {l} (cần cấp + 30 × chuyển sinh đạt {PhucLoiRules.Gifts[l - 1].LevelPower}): {PhucLoiRules.Describe(l)}.");
        return p;
    }

    private static WikiPage KyTranPage(WikiContext c)
    {
        var p = new WikiPage("grow/kytran", Growth, "Kỳ Trân Các") { Subtitle = "Mua bằng Huân Chương Anh Hùng" };
        p.Text($"Mở khi Lịch Duyệt đạt cấp {KyTranCacRules.RequiredLevel}. Mỗi 100 điểm hoạt bát được 1 huân chương, nhận ở Hoàn Nhan Y Y.");
        foreach (var i in KyTranCacRules.Items) p.Entry("", i.Name, $"{N(i.Medals)} huân chương" + (i.MaxBuys > 0 ? $" · mua tối đa {i.MaxBuys} lần" : ""), i.Effect + ".");
        return p;
    }

    private static WikiPage TitlePage()
    {
        var p = new WikiPage("grow/titles", Growth, "Danh hiệu") { Subtitle = $"{TitleRules.Count} danh hiệu, cộng thuộc tính vĩnh viễn" };
        p.Text("Đủ điều kiện thì vào cửa sổ Danh Hiệu bấm kích hoạt một lần. Thuộc tính của mọi danh hiệu đã kích hoạt được cộng dồn, không cần đeo.");
        foreach (var t in TitleRules.All) p.Entry("", t.Name, t.Condition, t.Effect);
        return p;
    }
}
