namespace VLKT.Core.Wiki;

public static partial class WikiBuilder
{
    /// <summary>Nội dung tự thiết kế của công tắc "Mở rộng", tách hẳn khỏi các trang nói về map gốc.</summary>
    private static WikiPage ExpansionPage(WikiContext c)
        => new WikiPage("start/mo-rong", Start, "Nội dung Mở rộng") { Subtitle = "Chỉ có khi bật công tắc Mở rộng ở màn hình chọn nhân vật" }
            .Text("Phần này do nhóm làm thêm, không có trong bản đồ gốc. Tắt công tắc thì game chạy như bản gốc, nhân vật dùng chung được.")
            .Heading("Khám phá").List(
                $"Mỗi vùng có 1 vọng cảnh, 2 rương ẩn, 1 hang nhỏ và 1 cao nhân. Xem tiến độ ở mục Khám phá của Bản Đồ{c.Key("map")}.",
                $"Điểm đạp là vòng sáng ở bờ nước, vách đá: đứng trong vòng, hướng chuột sang vòng bên kia rồi dùng Khinh Công{c.Key("khinh_cong_alt")} để bay qua.",
                $"Rương ẩn cho {N(ExplorationRules.ChestSilver)} bạc và {ExplorationRules.ChestMaterials} nguyên liệu, cao nhân cho {ExplorationRules.HermitDanhVong} danh vọng, hang nhỏ cho 1 trang mật tịch để đổi mật tịch giang hồ.")
            .Heading("Ngày đêm và sự kiện").List(
                $"Một ngày trong game dài {Time(WorldClock.DaySeconds)}, mọi người trong phòng cùng giờ và cùng thời tiết.",
                $"Ban đêm Tinh Anh xuất hiện nhanh gấp {WorldClock.EliteNightRate:0} và có tối đa {WorldClock.EliteNightMax} con. Khi mưa, mỗi lần hái thuốc được thêm {WorldClock.RainHerbBonus} cây.",
                $"Đi đường sẽ gặp hộ tống xe tiêu, sơn tặc cướp xe, môn phái giao tranh hoặc người lạ, cách nhau ít nhất {Time(RoadEventRules.Gap)}. Có mặt trong {RoadEventRules.ShareMeters:0} m lúc xong thì cùng nhận thưởng.")
            .Heading("Linh mạch").Text($"Có sáu linh mạch ở nơi phải bay bằng điểm đạp mới tới. Bấm vào để tọa thiền: mỗi {SpiritVeinRules.TickSeconds:0} giây được {SpiritVeinRules.DayChanKhi} chân khí, ban đêm {SpiritVeinRules.NightChanKhi}. Đi lại hoặc ra chiêu thì dừng.")
            .Heading("Thiên kiếp").Text($"Dung nạp chân khí đủ để lên cảnh giới Đan Điền mới thì phải né sét trong {Tribulation.Seconds:0} giây ở chỗ trống trải ngoài trời. Mỗi tia mất {Pct(Tribulation.BoltDamage)} máu tối đa, đang lướt Khinh Công thì không trúng. "
                + $"Bạn cùng phòng đứng trong {Tribulation.GuardMeters:0} m chia bớt sét. Thất bại không mất chân khí, {Time(Tribulation.RetrySeconds)} sau thử lại. Cảnh giới đã có từ trước giữ nguyên.")
            .Heading("Ngự kiếm phi hành").Text($"Từ cảnh giới {KinhMachCatalog.GetRealmDef(SwordFlight.MinRealm).Name}, bấm phím{c.Key("ngu_kiem")} để bay lên, chuột phải để bay tới với tốc độ {SwordFlight.MetersPerSecond:0} m mỗi giây, bấm lần nữa để đáp. "
                + "Chỉ bay tới những vùng đã từng đặt chân, và không đánh được khi đang bay.");
}
