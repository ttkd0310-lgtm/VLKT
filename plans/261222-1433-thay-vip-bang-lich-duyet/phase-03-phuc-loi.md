# Giai đoạn 3: Phúc Lợi

Nguồn: `z_A` (86540), `z_q` (86589), điều kiện nhận ở 116040–116075.

## Luật

- 11 gói, nhận một lần, đúng thứ tự. Gói n cần Lịch Duyệt cấp n và cấp nhân vật 20 / 40 / 70 / 100, rồi chuyển sinh 1 đến 7. Cần 5 ô trống trong hành trang.
- Nội dung lấy đúng bản gốc. Ví dụ gói 1: 20 Mảnh Thiên Thạch, 20 vàng, 500 cống hiến sư môn, 1 Lệnh Bài Cống Hiến Bang, 1 Ngân Phiếu 5000, 1 Hạt Giống Tứ Linh. Gói 11: 40 Thiên Thạch Tinh Thạch, 250 vàng, 8000 cống hiến, 20000 công trạng, 4 Ngân Phiếu 2 Vạn và vật phẩm kèm theo.
- Gói tân thủ: bỏ điều kiện nạp sự kiện, chỉ cần xong nhiệm vụ tân thủ. Thưởng 20 vạn kinh nghiệm, 40 vàng, 15 Mảnh Thiên Thạch, 5 Thần Hành Tán. Kiểm tra trước xem game đã phát quà tân thủ tương tự chưa (`GrantFinalReward`) để không thưởng hai lần.

## Các bước

1. Viết dữ liệu gói quà vào file nội dung, đối chiếu chuỗi số JASS với mô tả tiếng Việt cho cả 11 gói. Lệch thì ghi vào báo cáo, không đoán.
2. Viết `PhucLoiRules` trong Core. Số gói đã nhận lưu bằng khóa trong `ClaimedRewards`, nên không cần đổi định dạng save.
3. Phát quà theo kiểu tất cả hoặc không: kiểm tra túi và tràn số trước khi cộng.
4. Tạo cửa sổ Lịch Duyệt có các tab. Tab đầu là cấp, điểm và quyền lợi; tab hai là Phúc Lợi. Máy chủ xử lý việc nhận quà.

## Kiểm tra

Test từng gói đúng số, nhận sai thứ tự, thiếu cấp, thiếu ô trống, nhận hai lần. Thử nhận từ máy khách co-op.
