using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>Cơ chế chung. Số nào có hằng số hoặc hàm luật thì gọi thẳng; phần còn lại có test khoá trong WikiTests.</summary>
public static partial class WikiBuilder
{
    /// <summary>Mỗi điểm tiềm năng cho gì (CombatStats). WikiTests tính lại bằng công thức thật để bắt lệch.</summary>
    public const int HpPerGanCot = 30, NgoaiCongPerSucManh = 2, HpRegenPerSucManh = 1, NoiKichPerNoiCong = 2, MpPerNoiCong = 10, GanCotPerPctReduce = 24;
    public const double MpRegenPerNoiCong = 0.3, WoundedBonus = 0.30;

    private static IEnumerable<WikiPage> MechanicPages(WikiContext c)
    {
        yield return ElementPage();
        yield return PotentialPage(c);
        yield return DamagePage();
        yield return ControlPage();
        yield return ExperiencePage();
        yield return EliteAndRagePage();
        yield return DeathPage(c);
        yield return CurrencyPage(c);
    }

    private static WikiPage ElementPage()
    {
        double win = DamageCalculator.GetElementMultiplier(ElementType.Kim, ElementType.Moc), lose = DamageCalculator.GetElementMultiplier(ElementType.Moc, ElementType.Kim);
        double toNone = DamageCalculator.GetElementMultiplier(ElementType.Kim, ElementType.VoHe), fromNone = DamageCalculator.GetElementMultiplier(ElementType.VoHe, ElementType.Kim);
        double dark = DamageCalculator.GetElementMultiplier(ElementType.Kim, ElementType.AmHe), darkNone = DamageCalculator.GetElementMultiplier(ElementType.VoHe, ElementType.AmHe);
        var p = new WikiPage("mech/element", Mechanics, "Ngũ hành tương khắc") { Subtitle = "Kim, Mộc, Thổ, Thủy, Hỏa" };
        p.Text($"Đánh hệ mình khắc thì sát thương nhân {Num(win)}. Đánh hệ khắc mình thì chỉ còn {Num(lose)}.");
        p.Heading("Vòng tương khắc");
        foreach (var e in Five) p.Facts(($"Hệ {UiTextFormatter.Element(e)}", $"khắc {Counters(e)}, bị {CounteredBy(e)} khắc"));
        p.Heading("Các hệ đặc biệt").List(
            $"Vô hệ: chiêu ngũ hành đánh vào được nhân {Num(toNone)}, ngược lại vô hệ đánh ngũ hành chỉ còn {Num(fromNone)}.",
            $"Âm hệ: kháng rất mạnh. Chiêu ngũ hành chỉ còn {Num(dark)}, vô hệ chỉ còn {Num(darkNone)}. Tăng chỉ số \"{StatLabels.Name(StatKey.AmDamagePct)}\" để phá.",
            "Quang: không bị hệ nào cản, luôn gây đủ sát thương.",
            "Độc sát: không tính ngũ hành và bỏ qua phòng thủ, chỉ kháng độc mới giảm được.");
        p.Text("Hệ của bạn là hệ môn phái, trừ vài kỹ năng đổi hệ tạm thời. Hệ của mục tiêu hiện trên khung mục tiêu.");
        return p;
    }

    private static WikiPage PotentialPage(WikiContext c)
    {
        var p = new WikiPage("mech/potential", Mechanics, "Tiềm năng") { Subtitle = "Sức mạnh, Gân cốt, Nội công, Thân pháp" };
        p.Text($"Mỗi cấp được 4 điểm tiềm năng, cộng ở cửa sổ Nhân Vật{c.Key("character")}. Mỗi thuộc tính bắt đầu với {JassCombatCurves.StartingPotential} điểm và " +
               "chỉ cộng tay được tối đa một nửa tổng số điểm đã nhận. Điểm từ trang bị và hiệu ứng không tính vào giới hạn này.");
        p.Heading("Mỗi điểm cho gì").Facts(
            ("Sức mạnh", $"+{NgoaiCongPerSucManh} ngoại công, hồi thêm {HpRegenPerSucManh} sinh lực mỗi 5 giây"),
            ("Gân cốt", $"+{HpPerGanCot} sinh lực tối đa, mỗi {GanCotPerPctReduce} điểm giảm 1% sát thương phải chịu"),
            ("Nội công", $"+{NoiKichPerNoiCong} nội kích, +{MpPerNoiCong} nội lực tối đa, hồi thêm {Num(MpRegenPerNoiCong)} nội lực mỗi 5 giây"),
            ("Thân pháp", "+1 chính xác, +1 né tránh, tăng tốc đánh"));
        p.Heading("Luật riêng của từng nhánh").Text("Cộng thêm vào phần chung ở trên.");
        foreach (var s in c.Db.Sects.Values)
            foreach (var b in s.Branches.Where(b => b.PotentialRules.Count > 0))
                p.Facts((b.Name, string.Join("; ", b.PotentialRules.Select(r =>
                    $"{(r.Step > 1 ? $"{r.Step} " : "")}{StatLabels.Name(r.Potential)}: {StatText(new StatModifier("", r.Stat, r.PerPoint))}"))));
        p.Text("Cộng nhầm thì gặp Võ Sư ở Biện Kinh để tẩy tiềm năng.");
        return p;
    }

    private static WikiPage DamagePage()
    {
        var p = new WikiPage("mech/damage", Mechanics, "Cách tính sát thương") { Subtitle = "Phòng thủ, bạo kích, né tránh, phá địch" };
        p.Heading("Ba loại sát thương").List(
            "Ngoại công: dựa trên chỉ số Ngoại công, bị Ngoại phòng giảm.",
            "Nội công: dựa trên chỉ số Nội kích, bị Nội phòng giảm.",
            "Độc sát: cộng thẳng chỉ số Độc sát, bỏ qua phòng thủ, không bạo kích và không bị né.");
        p.Heading("Các bước giảm và tăng").List(
            "Phòng thủ giảm theo tỉ lệ: 100 phòng còn một nửa sát thương, 200 phòng còn một phần ba, 300 phòng còn một phần tư.",
            "Phá địch của bên đánh làm tăng, Vô cụ của bên chịu làm giảm mọi loại sát thương. Mỗi chỉ số chỉ tính tối đa 200%.",
            $"Mục tiêu bị Thọ thương chịu thêm {Pct(WoundedBonus)} sát thương.",
            "Sau cùng nhân với hệ số ngũ hành.");
        p.Heading("Bạo kích và né tránh").List(
            $"Tỉ lệ bạo kích từ {Num(JassCombatCurves.CritChancePct(0, 0))}% đến {Num(JassCombatCurves.CritChancePct(1e9, 0))}%, tính từ Bạo kích của bạn trừ Phòng thủ bạo kích của đối phương.",
            $"Tỉ lệ né từ {Num(JassCombatCurves.DodgeChancePct(0, 0))}% đến {Num(JassCombatCurves.DodgeChancePct(1e9, 0))}%, tính từ Né tránh trừ Chính xác của người đánh. Danh hiệu và mật tịch có thể nâng mức trần.",
            $"Đòn bạo kích gây từ {Num(JassCombatCurves.CritMultiplier(-1e9, 0))} đến {Num(JassCombatCurves.CritMultiplier(1e9, 0))} lần sát thương, tùy chỉ số sát thương bạo kích.");
        p.Entry("", "Ngũ hành tương khắc", "", "", "mech/element");
        return p;
    }

    private static readonly (ControlStatus Kind, string Text)[] ControlText =
    {
        (ControlStatus.Stun, "Đứng yên, không đánh và không dùng chiêu được."),
        (ControlStatus.Seal, "Vẫn đi được nhưng không dùng được kỹ năng."),
        (ControlStatus.Root, "Không di chuyển được, vẫn dùng chiêu được."),
        (ControlStatus.Slow, "Chạy chậm, đánh chậm."),
        (ControlStatus.Wounded, "Chịu thêm 30% sát thương."),
        (ControlStatus.Confuse, "Chạy lung tung, không điều khiển được."),
        (ControlStatus.Knockback, "Bị đẩy ra xa hoặc kéo lại gần."),
        (ControlStatus.Knockdown, "Ngã xuống, mất lượt trong chốc lát."),
    };

    internal static string ControlName(ControlStatus k) => k switch
    {
        ControlStatus.Stun => "Choáng", ControlStatus.Seal => "Phong bế", ControlStatus.Root => "Tê liệt", ControlStatus.Slow => "Làm chậm",
        ControlStatus.Wounded => "Thọ thương", ControlStatus.Confuse => "Hỗn loạn", ControlStatus.Knockback => "Đẩy lùi", ControlStatus.Knockdown => "Đánh ngã",
        _ => "",
    };

    private static WikiPage ControlPage()
    {
        var none = new CombatStats();
        double Min(ControlStatus k) => ControlResistRules.Duration(1e-6, k, none);
        double Max(ControlStatus k) => ControlResistRules.Duration(1e6, k, none);
        var p = new WikiPage("mech/control", Mechanics, "Trạng thái xấu") { Subtitle = "Choáng, phong bế, tê liệt, làm chậm..." };
        p.Facts(ControlText.Select(t => (ControlName(t.Kind), t.Text)).ToArray());
        p.Heading("Cách kháng").List(
            "Có hai loại chỉ số: giảm tỉ lệ bị dính và giảm thời gian chịu. Cả hai cộng từ trang bị, kinh mạch, chuyển sinh hướng Ưng.",
            "Đang dính một loại thì không bị dính thêm cùng loại cho tới khi hết, nên không bị khống chế nối nhau mãi bằng một chiêu.",
            $"Choáng, tê liệt và làm chậm kéo dài tối đa {Num(Max(ControlStatus.Stun))} giây; phong bế và thọ thương tối đa {Num(Max(ControlStatus.Seal))} giây; thấp nhất là {Num(Min(ControlStatus.Stun))} giây.",
            "Boss miễn nhiễm mọi trạng thái khống chế, chỉ còn chịu phần sát thương của chiêu.");
        return p;
    }

    private static WikiPage ExperiencePage()
    {
        var p = new WikiPage("mech/exp", Mechanics, "Kinh nghiệm và cấp") { Subtitle = "Cần bao nhiêu, lấy ở đâu" };
        p.Text("Cấp cao nhất là 100. Từ cấp L lên cấp L+1 cần 100 × L × L kinh nghiệm.");
        p.Heading("Kinh nghiệm cần để lên cấp kế").Facts(new[] { 1, 10, 30, 50, 70, 90, 99 }
            .Select(l => ($"Cấp {l}", N(ProgressionState.ExpRequiredForLevel(l)))).ToArray());
        double Ratio(KillTarget t) => KillExperience.For(t, 100, 0, 0) / (double)KillExperience.For(new KillTarget(100, 0), 100, 0, 0);
        p.Heading("Hạ quái").List(
            "Quái cấp càng cao và nhiều chuyển sinh thì cho càng nhiều kinh nghiệm.",
            $"Tinh Anh cho gấp {Num(System.Math.Round(Ratio(new KillTarget(100, 0, IsElite: true))))} lần, boss gấp {Num(KillExperience.BossMultiplier)} lần quái thường cùng cấp.",
            $"Boss và Tinh Anh chia kinh nghiệm cho mọi đồng đội trong {Num(KillExperience.ShareRadius)} m.",
            "Trước cấp 100, một lần hạ không cho quá nửa cấp để tránh kéo cấp quá nhanh.");
        p.Heading("Hệ số theo chuyển sinh của bạn").Text("Càng chuyển sinh cao, kinh nghiệm hạ quái càng giảm. Bù lại, nhiệm vụ và phụ bản cho nhiều hơn.");
        p.Facts(Enumerable.Range(0, 7).Select(cs => (cs == 6 ? "Từ chuyển sinh 6" : $"Chuyển sinh {cs}", Pct(KillExperience.RebirthFactor(cs)))).ToArray());
        p.Heading("Ở cấp 100").Text("Mỗi 100 kinh nghiệm nhận được đổi thành 1 kinh nghiệm Hóa Cảnh.").Entry("", "Hóa Cảnh", "", "", "grow/hoacanh");
        return p;
    }

    private static WikiPage EliteAndRagePage()
    {
        var p = new WikiPage("mech/elite", Mechanics, "Tinh Anh và boss Cuồng Bạo") { Subtitle = "Quái mạnh bất thường, nhận biết ra sao" };
        p.Heading("Tinh Anh").Text("Thỉnh thoảng một quái thường hồi sinh thành Tinh Anh: tên và viền màu xanh lam, to hơn hẳn.");
        p.Facts(
            ("Tấn công", $"× {Num(MobRespawnRules.EliteAttackMult)}"),
            ("Phòng thủ", $"× {Num(MobRespawnRules.EliteDefenseMult)}"),
            ("Sinh lực", $"× {Num(MobRespawnRules.EliteHpMult)}"),
            ("Hào quang", $"Quái đứng trong {Num(System.Math.Round(MobEliteRules.AuraRadius))} m chạy và đánh nhanh hơn {Pct(MobEliteRules.AuraMoveSpeedPct)}"),
            ("Tỉ lệ gặp", $"{Num(MobRespawnRules.EliteChancePct(0, false))}% mỗi lần hồi sinh; con thứ 100 bạn hạ có {Num(MobRespawnRules.EliteChancePct(0, true))}%"));
        p.Heading("Boss Cuồng Bạo").List(
            $"Boss còn từ {Pct(BossRageRules.HpThreshold)} sinh lực trở xuống thì nổi giận: chạy và đánh nhanh hơn, chiêu gây {Num(BossRageRules.SkillMult)} lần sát thương.",
            $"Boss hạ được một người chơi thì hồi {Pct(BossRageRules.KillHealPct)} sinh lực, vì vậy đừng để đồng đội ngã liên tục.");
        p.Heading("Hồi sinh").List(
            $"Quái thường hồi sinh sau {Time(MobRespawnRules.Seconds("", false, false))}.",
            $"Boss đứng cố định ngoài trời hồi sinh sau {Time(MobRespawnRules.Seconds("", true, false))}.",
            "Boss Hoàng Kim và boss thế giới xuất hiện theo giờ riêng, xem trong mục Boss.");
        return p;
    }

    private static WikiPage DeathPage(WikiContext c)
    {
        var p = new WikiPage("mech/death", Mechanics, "Trọng thương và hồi sinh") { Subtitle = "Ngã xuống không mất gì" };
        p.Text("Khi hết sinh lực bạn bị trọng thương. Không mất kinh nghiệm, không rơi đồ.");
        p.List(
            $"Sau {Time(DeathRules.RespawnCountdownSeconds)} bạn tự về thành, đầy sinh lực và nội lực.",
            c.Db.Items.GetValueOrDefault(DeathRules.ReviveItemId) is { } item ? $"Có {item.Name} trong túi thì đứng dậy ngay tại chỗ." : "",
            $"Đồng đội có chiêu hồi sinh có thể gọi bạn dậy, lời mời giữ {Time(DeathRules.ReviveOfferDuration)}.",
            "Ở Cửu Tầng Yêu Tháp, cả đội cùng ngã thì đồng hồ chỉ còn 30 giây, nên giữ ít nhất một người đứng xa boss.");
        return p;
    }

    private static WikiPage CurrencyPage(WikiContext c)
    {
        var p = new WikiPage("mech/currency", Mechanics, "Tiền và các loại điểm") { Subtitle = "Lấy ở đâu, dùng làm gì" };
        p.Facts(
            ("Bạc", "Rơi từ quái, thưởng phụ bản và nhiệm vụ. Mua thuốc, đạo cụ. Thiếu bạc thì tự lấy từ vàng, 1 vàng bằng 1.000 bạc."),
            ("Vàng", "Chuyển sinh, Phúc Lợi. Dùng cường hóa và chế tạo."),
            ("Chân khí", "Thưởng phụ bản và hoạt động. Nạp vào Đan Điền để lên cảnh giới Kinh Mạch."),
            ("Danh vọng", "Nhiệm vụ, boss. Là điều kiện nhận đồng hành và một số cửa hàng."),
            ("Hoạt bát", "Chơi gì cũng được điểm, đủ mốc mở rương."),
            ("Cống hiến sư môn", "Nhiệm vụ Sư Môn. Chế tạo trang bị và mật tịch của phái."),
            ("Hiệp nghĩa", "Phụ bản, boss Tần Lăng. Điều kiện chế tạo nhiều trang bị."),
            ("Tích lũy Tàng Kiếm", "Tàng Kiếm Sơn Trang. Mua và nâng trang bị Tàng Kiếm."),
            ("Tích lũy Tử Quang", "Tử Quang Các. Chế và nâng trang bị Tử Quang."),
            ("Công trạng, quân công", "Thiên Môn Trận và Yến Tiệc Long Môn. Lên quân hàm, mua trang bị chiến trường."),
            ("Huân Chương Anh Hùng", "Mỗi 100 hoạt bát được 1. Mua ở Kỳ Trân Các và đổi túi đá quý."),
            ("Hiệp Nghĩa Chi Chứng", $"Mỗi 100 hoạt bát được {HoatBatRules.ChiChungPer100}. Đổi ở cửa hàng Hiệp Nghĩa của Đặc Sứ Võ Lâm."),
            ("Lệnh Bài Bang Hội", "Yến Tiệc và nhiệm vụ bang hội. Đổi sách kỹ năng đồng hành và Tu Chân Yếu Quyết."));
        return p;
    }
}
