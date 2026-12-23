# Đặc tả phụ bản Tàng Kiếm Sơn Trang

Nguồn: wiki `reference/wiki/phuban__tangkiem.txt` + script `war3map.j` đã giải mã (`data/_spike/war3map.deob.j`, dòng ~96280–97200 và bảng stat dòng ~44160). Trạng thái: **đặc tả sơ bộ từ spike 3** — còn các mục "chưa rõ" ở cuối.

## Vòng đời
- Mở báo danh mỗi **25 phút** (bộ đếm `EA[1] += 1500`). Báo danh kéo dài **540 s (9 phút)**; thông báo toàn server "đã mở báo danh trong 9 phút". Wiki ghi "khiêu chiến 9 phút 30 giây" khớp 540 s + 30 s đóng báo danh/chờ.
- Điều kiện vào: cấp ≥ **50**; không ở trạng thái PK; (script còn một thông báo "trước Chuyển Sinh 2 không thể vào" dùng cho phụ bản khác).
- Hết báo danh: thông báo "đã kết thúc báo danh, gặp Sứ Giả Tàng Kiếm bên trong để mở ải" (hoặc "không có người tham gia" nếu trống) → người báo danh được dịch vào sảnh.
- Phụ bản chạy **900 s (15 phút)** cộng số giây còn dư của báo danh (`Sgv = 0x384 + SgP`). Hết giờ: "Phụ bản đã kết thúc", mọi người bị đưa ra, bộ dọn rơi đồ chạy sau 30 s.
- Cấp khó **SLK = (cấp chuyển sinh thấp nhất trong tổ đội) + 1**; boss tạo ra với `SLK-1` (tức bậc chuyển sinh) làm tham số tăng chỉ số.
- Mỗi lần quái chết: người đánh nhận **1000 điểm công trạng** (chỉ khi sát thủ là người chơi).

## Ải (máy trạng thái `SLo`, 1→19; 20 = xong, 21 = xong ải 8)
| Ải | Vị trí | Nhiệm vụ | Boss |
|---|---|---|---|
| 1 | Sơn Môn | Diệt 20 Tàng Kiếm Gia Đinh (luôn 15 con, hồi sinh sau 5 s tới khi boss ải ngã) | Tổng Quản Ngoại Viện |
| 2 | Đại Viện | Diệt 30 Tàng Kiếm Giáo Đầu | Tổng Quản Nội Viện |
| 3 | Hậu Hoa Viên | Diệt 15 Tàng Kiếm Nữ Bộc | Đại Tiểu Thư |
| 4 | Liên Hoàn Sào | Phá 4 Lư Hương; quái Tàng Kiếm Đệ Tử canh 8 điểm | Đại Trang Chủ (xuất hiện giữa Liên Hoàn Sào) |
| 5 | Tàng Kiếm Các | Rút 5 "Ngũ Hành Kiếm" ngoài sân, mỗi lần rút ra 5 Ngũ Hành Thủ Vệ mang hệ tương ứng; hệ thống in thứ tự rút (ngẫu nhiên, không lặp). Vào trong cắm kiếm vào 5 đài (Kim/Mộc/Thuỷ/Hoả/Thổ) **đúng thứ tự**. Cắm sai: boss +30% sát thương cơ bản và +10% (chỉ số `Ab`). Cắm đủ 5 → boss hết bất tử, bắt đầu đánh | Tàng Kiếm Đại Trưởng Lão |
| 6 | Tử Trúc Lâm | Mê cung 8 phòng; tìm Tàng Kiếm Sứ Giả; 5 quái canh; dịch chuyển ngẫu nhiên giữa các phòng | — |
| 7 | Kiếm Chủng | Đánh bại boss; **sau mỗi 3 phút boss đổi ngũ hành** (thông báo gốc: "sau 3 phút sẽ thay đổi ngũ hành"; bộ đếm 90 trong `kSes` chưa khớp 3 phút, xem mục chưa rõ) | Cửu Tuyệt Kiếm Ma |
| 8 | (chuyển sinh ≥ 10) | 30 s sau khi ải 7 xong boss xuất hiện thêm, kèm 1 trong 5 kỹ năng hệ | Hạo Hãn Kiếm Tôn |

Giữa các ải: khi boss chết cả đội được dịch chuyển tới khu kế (`zXj`), thông báo "Tổ đội di chuyển tới …".

Wiki đếm "7 ải, 6 boss" (ải 6 mê cung không có boss) — khớp script. Script chia ải 6 cho Đại Trưởng Lão; ải 7 là Cửu Tuyệt Kiếm Ma (wiki gọi ải 7 cùng tên). Ải 8 chỉ có từ `SLK-1 >= 10` — wiki gọi là "Địa Ngục (Chuyển sinh 10)" nhưng map gốc không có chế độ riêng, chỉ cần đủ chuyển sinh.

Rương `n066` có mặt ngay từ đầu ải 1–5 (mỗi ải 1 rương) và 5 rương trong mê cung ải 6.

## Phần thưởng (đối chiếu wiki)
Chỉ số hiển thị là **mã vật phẩm nội bộ** (thập lục phân trong script); bảng quy đổi sang tên cần dựng ở phase 2.
| Nguồn | Rơi |
|---|---|
| Boss ải 1 | 1 món từ khoảng mã 0x10CD–0x10CF (bộ **Tàng Kiếm Sơ Cấp**); 10+10·SLK % mã 0x11FA; 10% mã 0xB7; 10% mã 0xBA; +1 điểm tích lũy |
| Boss ải 2 | 10+10·SLK % mã 0x11FB; 10% 0xB7; 10% 0xBA; 1 món 0x10CD–0x10CF |
| Boss ải 3 | 10+10·SLK % mã 0x11FD; 10% 0xB7/0xBA; 1 món 0x10D0–0x10D1 |
| Boss ải 4 | 10+10·SLK % mã 0x11F9; 10% 0xB7/0xBA; 1 món 0x10D0–0x10D1 |
| Boss ải 5 | chắc chắn mã 0x11FC; 10% 0xB7/0xBA; 1 món 0x10D2–0x10E1 |
| Cửu Tuyệt Kiếm Ma | Nếu SLK ≥ 3: 10+10·SLK % rơi **Tàng Kiếm Cao Cấp** (1/4 nhóm 0x14B8–0x14BA, 3/4 nhóm 0x14B5–0x14B7). SLK-1 ≥ 4: mã 0x84. SLK-1 ≥ 1: mã 0x81 + 30% rơi Trứng Linh Thú Trung Cấp (0xC3). 10% 0xB7, **100% 0xBA**. SLK-1 ≥ 3: 30+10·SLK % mã 0xB0. SLK-1 ≥ 6: 50% mã 0x13A. SLK-1 ≥ 8: 30% mã 0x1A7. Người hạ boss có CS0 nhận Thái Dịch Hỗn Nguyên Phổ tầng 1 |
| Hạo Hãn Kiếm Tôn | 1/4 nhóm 0x14B8–0x14BA hoặc 3/4 nhóm 0x14B5–0x14B7; 1 món 0x10D2–0x10E1; mã 0x1E9 (100%); Thái Dịch Hỗn Nguyên Phổ tầng 11 |
| Bảo Rương (SLw) | Bạc ngẫu nhiên: `random(1500,3500) + 480·SLK` |

Khớp wiki: Sơ cấp lv80 rơi mỗi boss, Trung cấp lv100 xác suất theo boss, Cao cấp (chuyển sinh 2) từ Cửu Tuyệt Kiếm Ma khi cấp trùng sinh ≥ 2 (`SLK ≥ 3`). Điều wiki **không có**: tỉ lệ cụ thể (10+10·SLK %), vật phẩm 0xB7/0xBA (Bàn Tiệc và Lợn Cắp Nách), thưởng công trạng 1000/lần diệt quái, thời gian 900 s, đổi hệ mỗi 3 phút.

## Mở rộng: nâng cấp trang bị (NPC Sứ Giả Tàng Kiếm)
- **Thiên Chi Tàng Kiếm**: Trang bị Tàng Kiếm Cao Cấp + 10 Thiên Thạch Tinh Thạch + **300 vàng** + 40.000 tích lũy Tàng Kiếm + Thất Thải Linh Lung + Tàng Kiếm Lệnh. Cần ≥ 1 ô trống. (Wiki không nêu 300 vàng.)
- **Bạch Kim Viêm Đế**: + 20 Thiên Thạch Tinh Thạch, **600 vàng**, 60.000 tích lũy (theo script, hàm `zKL`).

## Chỉ số boss
Bảng `zLS` (dòng 44161+) khai báo chỉ số theo unit id (ví dụ `n05S` Tổng Quản Ngoại Viện, `n05X` Cửu Tuyệt Kiếm Ma) và nhân theo `SLK-1`. Đây là **nguồn số liệu thật** thay vì SLK của map.

## Chưa rõ / cần xác nhận
1. Bảng mã vật phẩm nội bộ → tên (0x10CD…, 0xB7, 0xBA, 0x84, 0x81, 0xB0, 0x13A, 0x1A7, 0x1E9, 0x11F9–0x11FD, 0x14B5–0x14BA).
2. Ý nghĩa tham số bảng `zLS` (12 giá trị) và công thức nhân `SLK-1`.
3. Cơ chế đổi ngũ hành của Cửu Tuyệt Kiếm Ma (`sRyp`, `xk6p5`): chu kỳ thật sự và hiệu ứng.
4. Mê cung ải 6: bố cục 8 phòng và quy tắc dịch chuyển (`SLa[1..8]`, `sQ2d`…).
5. Điều kiện "trước CS2 không vào" có áp dụng cho Tàng Kiếm không.
