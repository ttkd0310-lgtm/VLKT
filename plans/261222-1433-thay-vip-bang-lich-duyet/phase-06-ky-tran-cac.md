# Giai đoạn 6: Kỳ Trân Các không dùng tiền nạp

Bỏ xu. Mua bằng **Huân Chương Anh Hùng**, thứ người chơi kiếm từ hoạt bát (tối đa 20 mỗi trận qua đổi thường). Đề xuất 10 xu = 1 huân chương, làm tròn lên. Tỉ lệ này chưa có nguồn, cần duyệt.

| Món | Giá gốc (xu) | Đề xuất (huân chương) |
|---|---|---|
| Bàn Long Bích (10 vàng) | 20 | 2 |
| Bồi Nguyên Đơn (29000 chân khí) | 100 | 10 |
| Thần Nông Đơn / Cường Hiệu Thần Nông Đơn (20% / 30% thêm 1 nguyên liệu, trong trận) | 120 / 220 | 12 / 22 |
| Cuốc Thần Nông (thêm 20%, thu thập nhanh hơn 0,5 giây, trong trận) | 150 | 15 |
| Sư Môn Lệnh Thư (20% x2 cống hiến) | 50 | 5 |
| Bao Mảnh Thiên Thạch / Bao Thiên Thạch / Bao Thiên Thạch Tinh Thạch (33 viên, mỗi loại mua 1 lần) | 490 / 990 / 1990 | 49 / 99 / 199 |
| Rương Thiên Thạch Tinh Thạch (mua 2 lần) | 4990 | 499 |
| Tu Luyện Đơn (15 phút +30% kinh nghiệm, cộng dồn) | 15 | 2 |
| Lệnh Kỳ Bang Hội (thêm 5 điểm % rơi Lệnh Bài, trong trận) | 120 | 12 |
| Thiên Đao Tửu (Yến Tiệc +30%) | 50 | 5 |
| Hoàng Kim Đại Ngân Phiếu (1000 vàng) | 1800 | 180 |
| Đồng Hành Tẩy Tủy Đơn (4 loại) | 250 | 25 |
| Phiếu Ưu Đãi Bang Hội 10% / 15% / 20% | 120 / 300 / 520 | 12 / 30 / 52 |
| Tàng Kiếm Mật Tín / Tử Quang Mật Tín (30 phút x2 tích lũy) | 250 / 350 | 25 / 35 |

Dịch Cân Tẩy Tủy Đan đã bị bản gốc gỡ: không đưa vào.

**Lệch cần quyết:** Rương Thiên Thạch Tinh Thạch ghi 50 viên trong mô tả, JASS cộng 66 (món 24 trong `pcuc`). Các vật phẩm tặng x2 và Phiếu Ưu Đãi đã có một phần trong `GuildShop.cs` và `EventNpcRules.cs`: dùng lại, không viết mới.

## Các bước

1. Đối chiếu từng món với hiệu ứng đã có, chỉ viết phần còn thiếu.
2. Thêm dữ liệu cửa hàng, số lần mua, bộ đếm trong trận và đồng hồ Tu Luyện Đơn.
3. Máy chủ trừ huân chương và phát hàng trong cùng một bước.
4. Thêm tab Kỳ Trân Các và phần đổi các món sự kiện của giai đoạn 4, 5. Giá đề xuất: mốc sự kiện chia 10 (200 → 20, 1000 → 100).

## Kiểm tra

Test giá, giới hạn mua, thiếu huân chương, túi đầy, hiệu lực hết khi sang trận mới, cộng dồn 15 phút.
