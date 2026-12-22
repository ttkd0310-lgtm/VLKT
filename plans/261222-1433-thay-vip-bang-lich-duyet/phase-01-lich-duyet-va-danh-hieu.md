# Giai đoạn 1: Bỏ VIP, thêm Lịch Duyệt, đổi điều kiện danh hiệu

## File

- Tạo: `game/Core/LichDuyet.cs`, `game/Core.Tests/LichDuyetTests.cs`
- Sửa: `game/Core/DanhHieu.cs`, `game/Core/DungeonsAndProgression.cs`, `game/Core/ChatCommandHelp.cs`, `game/Net/CoopTitles.cs`, `game/Net/CoopNetworkManager.cs`, `game/UI/Windows/TitleWindow.cs`, `game/Core.Tests/HiepKhachHanhTests.cs`, `game/Core.Tests/TitleRulesTests.cs`

## Các bước

1. Viết test trước cho `LichDuyetRules`: từng nguồn điểm và trần của nó, điểm ngay dưới và đúng mốc của cả 11 cấp, nhân vật mới bằng 0, giá trị rất lớn không tràn số.
2. Viết `LichDuyetRules` (hàm thuần): `Breakdown(p)`, `Score(p)`, `Level(p)`, `NextThreshold(p)`. Dùng `StoryQuestRules.HoangKimDone`, `Repeatable.SuMonPoints`, `Repeatable.DaTauMilestone`, `Max(TotalHoatBat, HoatBat)`.
3. Trong `DanhHieu.cs`, đổi `TitleCond.Vip` thành `LichDuyet`, `VipReq` thành `LichDuyetReq`, `VipCharacterReq` thành `LichDuyetCharacterReq`; bỏ `MaxVipLevel`. `Progress` gọi `LichDuyetRules.Level(p)`. Giữ cấp 4..10 và 11, điều kiện cấp độ/chuyển sinh, thuộc tính +10. Mô tả mới: "Lịch Duyệt đạt cấp N và nhân vật đạt …".
4. Xóa `VipLevel`, `ActionSetVip`, nhánh `/vip` trong `HandleChatOrCommand` và dòng `/vip` trong `ChatCommandHelp`.
5. Không tăng `SaveVersion`: `System.Text.Json` bỏ qua trường lạ. Thêm test mở save có `"VipLevel": 6` và danh hiệu 35 đã kích hoạt.
6. Đầu cửa sổ Danh Hiệu hiện cấp Lịch Duyệt, điểm hiện có trên điểm cần, và điểm từng nguồn.
7. Viết lại `VipTitleTests` theo Lịch Duyệt, giữ các ca kiểm tra cấp 59/60 và chuyển sinh 2. Sửa chú thích "VIP chưa có" trong `TitleRulesTests`.
8. Tính cấp cho vài save thật để xem mốc có hợp lý không, ghi kết quả vào báo cáo. Chỉ đọc save, không ghi.

## Kiểm tra

- `dotnet test game/Core.Tests --filter "FullyQualifiedName~LichDuyet|FullyQualifiedName~Title|FullyQualifiedName~HiepKhachHanh"`
- Build `game/VLKT.csproj`, mở cửa sổ Danh Hiệu ở 1280×720 và 1920×1080.

## Hoàn tác

Hoàn tác commit. Save không đổi định dạng; `VipLevel` cũ sẽ mất khi save được ghi lại, chấp nhận được vì trường này bị bỏ.
