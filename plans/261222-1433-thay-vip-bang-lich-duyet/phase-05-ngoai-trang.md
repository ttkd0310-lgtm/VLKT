# Giai đoạn 5: Ngoại Trang, Vòng Sáng, Ảo Hóa Vũ Khí

Chỉ đổi ngoại hình, không cộng thuộc tính. Đây là giai đoạn nặng nhất vì phụ thuộc model.

## Luật

- 41 ngoại trang, mặc cùng lúc tối đa 4 (`SSM` 1..4), bấm lại để tháo, có nút tháo hết. Mô tả ngoài cửa hàng ghi 3, nhưng JASS và mô tả từng món ghi 4: dùng 4.
- Cấp mở theo thứ tự món 1–25: 1,2,3,4,4,5,5,6,6,7,7,8,8,1,2,3,4,5,6,7,7,8,9,9,9. Món 26–28 (Tai Hồ Ly, Đuôi Hồ Ly, Chiến Kỳ) thuộc sự kiện. Món 29–34: 10,10,10,9,8,10. Món 35–39: cấp 11. Món 40 (Mũ Rơm) thuộc sự kiện. Món 41 (Nón Lá) không có điều kiện trong dữ liệu, đề xuất mở cùng Mũ Rơm.
- 13 vòng sáng, bật một cái một lúc: cấp 4,5,6,7,8,9,7,8,9,10,10,11,11.
- Ảo hóa vũ khí: dáng 1, 2, 3 ở cấp 4, 5, 6; hiệu ứng vũ khí ở cấp 7. Model khác nhau theo phái.

## Các bước

1. Lập bảng món → model → điểm gắn từ `data/raw/sandbox-dump/outfits-decoded.json` (`defaultOutfits`, `defaultAuras`, `bySect`). Đếm số model trích được trước khi viết giao diện.
2. Làm mẫu 1 ngoại trang, 1 vòng sáng và 1 vũ khí trên 2 phái, chụp ảnh cho người dùng duyệt rồi mới làm hàng loạt.
3. Vòng sáng theo `docs/specs/vfx-cam-nang-lam-moi-mon-phai.md`, xem thư viện `D:\VFX` trước.
4. Lưu lựa chọn trong save, đồng bộ cho cả phòng, kiểm tra lại điều kiện ở máy chủ.
5. Thêm tùy chọn ẩn ngoại trang và vòng sáng của người khác để đỡ rối khi đánh nhóm.

## Kiểm tra

Test cấp mở của mọi món, giới hạn 4 món, bật một vòng sáng. Chụp ảnh từng món trên một phái và các món riêng theo phái. Đo tốc độ khung hình khi cả phòng mặc đủ đồ.
