# Giai đoạn 4: Bách Thú Trai và hình dạng Đồng Hành

## Thú cưỡi

| Lịch Duyệt | Thú | Tốc độ | Yêu cầu dùng |
|---|---|---|---|
| 3 | Xích Thố | +250 | cấp 30 |
| 4 | Hắc Vân | +300 | cấp 70 |
| 5 | Thiên Lý Truy Phong | +350 | chuyển sinh 1 |
| 6 | Bôn Tiêu | +400 | chuyển sinh 2 |
| 7 | Huyền Lân | +450 | chuyển sinh 3 |
| 8 | Vạn Lý Yên Vân Tráo | +500 | chuyển sinh 4 |
| 9 | Long Mã | +550 | chuyển sinh 5 |
| 10 | Dạ Vũ | +550 | chuyển sinh 5 |
| 11 | Viêm Lân | +600 | chuyển sinh 6 |

Bốn thú sự kiện đổi bằng Huân Chương Anh Hùng: Mặc Kỳ Lân +350 (chuyển sinh 1), Lưu Vân Kỳ Lân Thú +450 (chuyển sinh 3), Tuyết Vũ Lạc Thần +500 (chuyển sinh 4), Kim Mao Ngưu Bảo Bảo +400 (chuyển sinh 2). Dương Môn chỉ nhận 50% tốc độ khi cưỡi.

## Hình dạng đồng hành (chỉ đổi ngoại hình)

- Lịch Duyệt 1–11: Nại Nại, Cát Tường, Hồ Mị Mị, Hồng Ngư, Đại Bạch, Miêu Bảo Bảo, Nguyệt Hà, Linh Nhi, Nguyệt Dao, Mẫu Đơn, Băng Phượng.
- Đổi huân chương: Trà Diệp Đản (2 dạng), Lục Nhĩ Mị Hầu, Tiểu Nguyệt, Tiểu Bảo, Tiểu Hắc, Thố Nam Tước.

## Các bước

1. Đọc hệ thú cưỡi hiện có và đối chiếu item `mount_xich_tho` với Xích Thố của bản gốc.
2. Trích model từ map gốc (thú cưỡi có đường dẫn `thucuoi*` trong `data/raw/unit-types.json`) và chuyển sang GLB. Model nào hỏng thì ghi lại, không thay bằng hình tạm.
3. Lưu thú và hình dạng đã đổi bằng huân chương. Thú mở theo cấp thì tính từ cấp, không lưu.
4. Thêm tab Bách Thú Trai và Đồng Hành, có xem trước.
5. Đồng bộ hình dạng đang chọn cho mọi người trong phòng.

## Kiểm tra

Test đủ 13 dòng tốc độ và điều kiện, mức 50% của Dương Môn. Chụp ảnh từng thú khi đứng và chạy. Hai người trong phòng nhìn thấy đúng thú của nhau.
