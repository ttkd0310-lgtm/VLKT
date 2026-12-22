# Lịch Duyệt, Phúc Lợi, Ngoại Hình và Kỳ Trân Các

Thay hệ thống VIP nạp tiền của map gốc. Mọi thứ mở bằng cách chơi; game không bán gì.

## Người chơi xem ở đâu

- Phím **N**, nút N trên thanh phím tắt đầu màn hình, hoặc nút Lịch Duyệt trong cửa sổ Nhân Vật.
- Tab **Cách tăng cấp**: điểm hiện có của từng nguồn và nút mở nơi kiếm điểm.
- Tab **Quyền lợi**: từng cấp mở gì, cấp nào đã đạt.
- Tab **Phúc Lợi**: gói quà nhận một lần theo bậc.
- Nút **Ngoại Hình** và **Kỳ Trân Các** nằm trong cùng cửa sổ.

## Cấp

Cấp 0..11 tính lại từ thành tích, không lưu trong save. Bảng điểm và mốc nằm ở `game/Core/LichDuyet.cs`. Map gốc không có nguồn cho hai bảng này vì VIP tính theo tiền nạp, nên đây là số do dự án đặt.

## Mã nguồn

| Phần | Core | Net | Giao diện, hình |
|---|---|---|---|
| Cấp và quyền lợi | `LichDuyet.cs` | `CoopLichDuyet.cs` | `LichDuyetWindow.cs` |
| Phúc Lợi | `PhucLoi.cs` | `CoopLichDuyet.cs` | `LichDuyetWindow.cs` |
| Ngoại Hình | `NgoaiHinh.cs` | `CoopNgoaiHinh.cs` | `NgoaiHinhWindow.cs`, `NgoaiHinhView.cs`, `NgoaiHinhCatalog.cs` |
| Kỳ Trân Các | `KyTranCac.cs` | `CoopNgoaiHinh.cs` | `KyTranCacWindow.cs` |

## Ngoại Hình

21 thú cưỡi, 18 hình đồng hành, 41 ngoại trang (mặc tối đa 4), 13 vòng sáng, 3 dáng vũ khí và hiệu ứng vũ khí.

- Món gốc cần VIP n mở ở Lịch Duyệt n. Món của sự kiện nạp đổi bằng Huân Chương Anh Hùng.
- **F3** (đổi được trong Cài Đặt) hoặc nút **Lên thú / Xuống thú** trên thanh kỹ năng để lên xuống. Xuống thú thì mất tốc chạy và không dùng được chiêu kỵ; con đã chọn vẫn được nhớ.
- Thú cưỡi tăng tốc chạy theo JASS và cần cấp hoặc số lần chuyển sinh. Dương Môn được bớt 10 cấp nhưng chỉ nhận 50% tốc chạy.
- Ngoại trang, vòng sáng, vũ khí và hình đồng hành chỉ để ngắm, không cộng chỉ số.
- Cỡ thú và người giữ theo `modelScale` của hai unit trong map gốc (`heroScale` trong `data/raw/cosmetics.json`).
- Snapshot gửi ngoại hình dạng `thú.vòng sáng.vũ khí.hiệu ứng.ngoại trang,...`; mỗi máy tự vẽ. Cài đặt có mục tắt đồ trang trí của người khác; thú cưỡi luôn hiện.

Model, icon và ảnh hạt lấy từ map gốc bằng `node tools/extract/src/extract-cosmetic-models.mjs`, chạy sau `extract-weapon-models.mjs`. Chưa chạy thì game vẫn vào được, chỉ không có hình.

## Kỳ Trân Các

Trả bằng Huân Chương Anh Hùng: 10 xu của map gốc = 1 huân chương, làm tròn lên.

## Chỗ JASS và mô tả không khớp

| Món | Cách làm |
|---|---|
| Vật phẩm 24 | Cho 66 đá theo JASS; mô tả gốc ghi 50 |
| Lệnh Kỳ Bang Hội | Có tỉ lệ nhận 100 cống hiến bang theo JASS. Godot chỉ có Cao Thủ Môn Phái dùng được món này |
| Cuốc Thần Nông | Cho 20% kể cả khi không dùng Thần Nông Đơn, theo JASS |
| Vật phẩm 5 | Không bán |
| Thú cũ Tuyết Ảnh, Hoàng Phiếu | Không có model gốc nên không hiện thú; tốc chạy vẫn đúng |

## Kiểm tra

- `dotnet test game/Core.Tests --filter "FullyQualifiedName~LichDuyet|FullyQualifiedName~PhucLoi|FullyQualifiedName~NgoaiHinh|FullyQualifiedName~KyTranCac"`
- Chụp trong game: `ui-capture after lichduyet`, `ui-capture after ngoaihinh [sect=<phái:nhánh>] [sheet [sheet-b]]`
- Hai người chơi: chạy `coop-ui host look` rồi `coop-ui client look`, xem các dòng `[COOP_LOOK]`
