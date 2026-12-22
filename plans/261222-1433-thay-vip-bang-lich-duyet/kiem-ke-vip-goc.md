# Kiểm kê tính năng VIP của map gốc

Nguồn: `data/raw/war3map.named.j` và chữ trong `data/_spike/map/Units/CampaignAbilityStrings.txt` (ability `KTC_Text1..7`). "Mốc sự kiện" là các gói sự kiện 1, 2, 3 tính riêng với cấp VIP.

## Bảy cửa hàng (mở từ VIP 1)

| Cửa hàng | Nội dung | Điều kiện gốc | Godot |
|---|---|---|---|
| Kỳ Trân Các | 24 món mua bằng xu, 1 món đã bị gỡ ở bản 2.3 | VIP 1 + xu | Chưa có cửa hàng |
| Bách Thú Trai | 13 thú cưỡi, tốc độ +250 đến +600 | 9 theo VIP 3–11, 4 theo sự kiện | Mới thấy item Xích Thố; 12 thú còn lại chưa thấy |
| Đồng Hành | 18 hình dạng đồng hành | 11 theo VIP 1–11, 7 theo sự kiện | Chưa thấy |
| Phúc Lợi | 11 gói quà, thêm 1 gói tân thủ | VIP 1–11; gói tân thủ theo sự kiện | Chưa thấy |
| Ngoại Trang | 41 món, mặc cùng lúc tối đa 4 | 36 theo VIP 1–11, 4 theo sự kiện, Nón Lá không có điều kiện trong dữ liệu | Chưa thấy |
| Vòng Sáng | 13 vòng sáng | VIP 4–11 | Chưa thấy |
| Ảo Hóa Vũ Khí | 3 dáng vũ khí theo phái, 1 hiệu ứng vũ khí | VIP 4, 5, 6, 7 | Chưa thấy |

## Tiện ích

| Tính năng | VIP | Godot |
|---|---|---|
| Hoạt bát khi vào trận, hủy Dã Tẩu miễn phí | 1 | Chưa có |
| Tăng thưởng Dã Tẩu và sư môn, thêm lượt hủy sư môn | 1 | Có, đang gắn vào cấp bang hội |
| Tự dùng chiêu | 2 | Có, miễn phí |
| Tự uống thuốc | 3 | Có, miễn phí |
| Hồi thành không tốn phù, mở rương nhanh | 4 | Chưa có |
| Tự nhặt đồ | 5 | Có, miễn phí |
| Thu thập nhanh | 5 | Chưa có |
| +1 Huân Chương Anh Hùng ở mốc hoạt bát 400 / 600 / 800 / 1000 / 1200 / 1500 | 5 / 6 / 7 / 8 / 9 / 10 | Chưa có |
| Tự trồng cây Tứ Linh | 6 | Có, miễn phí |
| Đổi nhanh 5 đá thành 1 đá bậc trên, trả bằng vàng | 6 | Cần đối chiếu |
| 1 Ngọn Lửa Ngũ Sắc ngẫu nhiên ở mốc hoạt bát 600 | 8 | Chưa có |
| 8 danh hiệu, mỗi cái +10 mọi thuộc tính | 4–11 | Có |

"Chưa thấy" nghĩa là tìm theo tên trong `game/Content`, `game/Core` và `game/UI` không ra.
