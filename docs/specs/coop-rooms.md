# Phòng co-op

- **Chơi đơn** dùng Godot OfflineMultiplayerPeer, không mở cổng phòng.
- **Tạo phòng co-op** mở phòng đến khi người tạo thoát. Bạn bè bật cùng mạng Radmin VPN, chọn **Vào phòng bạn bè**, chọn phòng rồi chọn nhân vật. Phòng đầy sẽ bị khóa.
- **Phòng độc lập** chạy `run-room.bat` ở thư mục gốc trên Windows có .NET SDK và Godot Mono. Giữ cửa sổ máy chủ mở, chạy game riêng và tham gia như khách. Người tạo có thể thoát game. Tắt cửa sổ máy chủ, tắt máy hoặc mất VPN sẽ làm gián đoạn phòng. Không chuyển host tự động. Hãy để người chơi rời phòng trước khi tắt máy chủ.

Host phát tên nhân vật chủ phòng (hoặc “Phòng độc lập”), số người và cổng mỗi giây trên adapter Radmin. Danh sách loại phòng sau 5 giây không nhận tin. Khi không thấy phòng, kiểm tra firewall UDP 47777 và cổng game 7777–7781. Có thể nhập IPv4 hoặc IP:cổng, trên máy chủ có thể dùng 127.0.0.1. Dùng cùng bản game và dữ liệu.

## Đồ rơi và độ khó khi chơi nhiều người

Đây là luật riêng của bản remake, map gốc không có. Chơi một mình thì mọi con số giữ nguyên theo map gốc. Các hệ số nằm trong `game/Core/CoopBalance.cs`.

- **Đồ rơi riêng từng người.** Trong phụ bản và với boss ngoài bản đồ (kể cả boss thế giới, Bộ Phi Yên, Cao Thủ Môn Phái), mỗi người có một lượt tung riêng theo cùng tỉ lệ nên có thể ra món khác nhau. Boss ngoài bản đồ xét May Mắn của từng người, còn bậc chuyển sinh lấy theo người hạ. Quái thường và Tinh Anh ngoài bản đồ thì tung một lần, mỗi người tham gia nhận một bản của đúng các món đó. Mỗi người chỉ thấy và nhặt được bản của mình. Số lượng tính như đi một mình.
- **Ai được chia.** Trong phụ bản là mọi người đang ở trong đó. Ngoài bản đồ là người hạ quái và người đứng cách quái tối đa 35 m, kể cả người vừa gục.
- **Thưởng ải và rương** cũng tung riêng cho từng người. Món mỗi lượt chỉ rơi một lần (Thái Hư) được tính riêng cho từng người. Bí kíp phụ bản vẫn xét chuyển sinh của từng người. Sách của cao thủ môn phái và phù Tuyệt Thế vẫn xét theo từng người.
- **Bạc, vàng rơi ra.** Phụ bản, boss và Tinh Anh: mỗi người nhận đủ. Trong phụ bản và với boss, số bạc cũng tung riêng từng người. Quái thường ngoài bản đồ: chia đều cho người ở gần.
- **Độ khó.** Quái thường ngoài bản đồ không đổi. Các loại khác mạnh lên theo số người:

| Số người | Máu boss, Tinh Anh | Máu quái phụ bản | Công |
|---|---|---|---|
| 1 | ×1 | ×1 | ×1 |
| 2 | ×1,6 | ×1,35 | ×1,1 |
| 3 | ×2,2 | ×1,7 | ×1,2 |
| 4 | ×2,8 | ×2,05 | ×1,3 |

Số người trong phụ bản cập nhật khi có người vào hoặc rời. Với boss ngoài bản đồ, đang đánh dở thì chỉ tăng chứ không giảm, đến khi boss hồi đầy máu mới tính lại. Máu còn lại luôn giữ nguyên tỉ lệ.

Kinh nghiệm và lượt giết cho nhiệm vụ vẫn chỉ tính cho người hạ quái.

Kiểm tra qua mạng (bản Debug): chạy một tiến trình Godot với `-- loot-smoke server` và hai tiến trình với `-- loot-smoke client`.

## Nhân vật cá nhân

Màn tạo nhân vật điền sẵn tên võ hiệp có dấu. Bấm **Đổi tên gợi ý** hoặc sửa trực tiếp. Solo và co-op dùng chung danh sách nhân vật tại `saves/_personal/<mã nhân vật>/character.json`. Bản thử cũ vẫn ở `saves/` và không được tự nhập. Test Nhanh mặc định tắt và không ghi vào save cá nhân.

Mỗi người gửi dữ liệu nhân vật cho host khi vào phòng. Host mô phỏng trận đấu và gửi cập nhật riêng cho máy sở hữu nhân vật. Hai máy có thể dùng trùng tên. Cần cùng phiên bản game, dữ liệu và giao thức mạng (bản 9).

- Game kiểm tra túi đồ, trang bị, cấp và hoàn thành nhiệm vụ mỗi 0,5 giây. Các thay đổi còn lại như kinh nghiệm, vị trí và tiền được kiểm tra mỗi 2 giây. Game ghi nền khi có thay đổi, giữ ba bản dự phòng và thử đọc bản gần nhất nếu JSON chính bị cắt hỏng.
- Có thể dùng `-save` hoặc **Lưu game**. Khi thoát qua menu hoặc đóng cửa sổ, khách chờ host gửi bản cuối tối đa 3 giây. Nếu mất kết nối đột ngột, bạn chỉ giữ được tiến trình đã ghi trên máy. Thời gian thực tế phụ thuộc mạng và tốc độ ổ đĩa.
- Chỉ chơi với người tin cậy. Dò phòng giới hạn trên Radmin nhưng cổng game vẫn có thể nhận kết nối từ các mạng khác. Chưa xác thực tài khoản hay chống sửa save. Host có thể xem và thay đổi tiến trình nhân vật tham gia phòng.
