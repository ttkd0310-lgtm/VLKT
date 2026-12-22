# Giai đoạn 2: Quyền lợi theo cấp

## File

- Sửa: `game/Core/LichDuyet.cs`, `TownScroll.cs`, `GatherNodes.cs`, `ResourceChests.cs`, `RepeatableQuests.cs`; `game/Net/CoopNetworkManager.cs`, `CoopGatherNodes.cs`; `game/UI/Keybinds.cs`, `UI/Windows/TitleWindow.cs`
- Test: `LichDuyetTests.cs`, `GatherNodeTests.cs`, `RepeatableQuestTests.cs`, `HoatBatTests.cs`, `ItemAndDungeonParityTests.cs`

## Các bước

1. Đặt mọi công thức trong `LichDuyetRules`, mỗi công thức một hàm nhận cấp. Test đủ cấp 0..11, gồm cấp ngay trước ngưỡng mở.
2. **Hoạt bát vào trận:** cộng 5·r khi `EnterActivityMatch` thật sự sang trận mới. Vào lại cùng một trận không được cộng lần nữa. Tính r trước khi cộng để phần thưởng không tự nâng cấp.
3. **Hủy Dã Tẩu:** thêm bộ đếm lượt miễn phí đã dùng trong `RepeatableQuestState`, đặt lại mỗi trận trong `EnterMatch`. Còn lượt thì không trừ tích lũy và không tăng `DaTauCancels`. Hết lượt thì theo luật cũ. Thông báo số lượt còn lại.
4. **Hồi thành không tốn phù:** thêm hành động do máy chủ kiểm tra, dùng chung điều kiện với Hồi Thành Phù (không trọng thương, không đang mở rương, không đang niệm). Tách phần kiểm tra trong `ActionUseOrEquipItem` thành hàm chung. Tìm theo tên thường gặp chưa thấy code lưu vị trí hồi sinh, nên mặc định về Biện Kinh; kiểm tra lại slot "Lưu vị trí" trước khi chốt. Thêm phím tắt vào `Keybinds.cs` sau khi kiểm tra không trùng. Phù thường vẫn 8 giây.
5. **Rương Tài Nguyên:** `ResourceChests.Seconds` bằng 6 trừ mức lớn hơn giữa giảm theo kỹ năng và giảm theo Lịch Duyệt.
6. **Thu thập:** thay `ChannelSeconds` cố định bằng `GatherNodes.Seconds(p)`. Cập nhật cả thanh tiến trình và thời lượng animation trong `BeginGather`.
7. **Quà mốc hoạt bát:** khi nhận mốc 400 / 600 / 800 / 1000 / 1200 / 1500, cộng 1 `HeroMedals` nếu đạt cấp 5 / 6 / 7 / 8 / 9 / 10. Không tính vào giới hạn 20 lần đổi mỗi trận. Mốc 600 thêm 1 Ngọn Lửa ngẫu nhiên nếu cấp ≥ 8. Sửa ở `MatchReward.cs`.
8. **Đổi nhanh đá:** đối chiếu `bvagz` (142566) với chức năng nâng đá hiện có. Nếu đã có cho mọi người thì giữ miễn phí, không khóa theo cấp.
9. Cửa sổ Danh Hiệu liệt kê quyền lợi hiện có và quyền lợi của cấp kế.

## Kiểm tra

- Chạy test của các lớp đã sửa, rồi toàn bộ `dotnet test game/Core.Tests` và build Godot.
- Chơi thử với chủ phòng và một máy khách: hồi thành từ máy khách, thu thập liên tục, thoát rồi vào lại cùng trận.

## Rủi ro

- Thưởng hoạt bát lặp khi kết nối lại. Dựa vào kiểm tra `ActivityMatchId` sẵn có và có test riêng.
- Máy khách không được tự quyết thời gian niệm. Máy chủ luôn tính lại cấp từ dữ liệu của mình.
