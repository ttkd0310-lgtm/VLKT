# Thay hệ thống VIP bằng cấp Lịch Duyệt

Status: xong cả 7 giai đoạn (22/12/2026), chưa commit. Hành vi hiện tại và các chỗ lệch JASS: `docs/specs/lich-duyet.md`.

## Kết quả mong muốn

- Game không còn khái niệm VIP: không còn chữ VIP trong giao diện, không còn lệnh `/vip`, không còn trường `VipLevel`.
- Mọi quyền lợi có ích của VIP đều đạt được bằng cách chơi, qua cấp **Lịch Duyệt** 0..11 tự tính từ thành tích nhân vật.
- 8 danh hiệu VIP (33–39, 45) giữ tên, số thứ tự và thuộc tính. Chỉ điều kiện mở thay đổi.

## Hiện trạng đã xác minh

| Nơi | Hiện trạng |
|---|---|
| `game/Core/DanhHieu.cs` | `TitleCond.Vip`, bảng `VipReq`, `MaxVipLevel`. VIP chỉ dùng để mở danh hiệu 33–39 và 45 |
| `game/Core/DungeonsAndProgression.cs:34` | `VipLevel`, lưu trong save |
| `game/Net/CoopTitles.cs`, `CoopNetworkManager.cs:2317`, `ChatCommandHelp.cs:9` | Lệnh `/vip`, chỉ chủ phòng dùng được. Đây là cách duy nhất để có VIP |
| `npc-catalog.json`, `sandbox.json` | 10 mô tả Xa Phu ghi "VIP tăng giới hạn di chuyển", 1 mô tả ghi "Vô Hạn Hồi Thành Phù (VIP)". Hai tính năng này chưa có trong game |
| `game/Core/RepeatableQuests.cs:104` | `GuildRank` đứng ở chỗ JASS dùng `Kz`. `Kz` là cấp VIP (dòng 114796 in "VIP " + `Kz`), không phải cấp bang. Bang hội đang cho thưởng nhiệm vụ mà bản gốc dành cho VIP |
| `saves/` | Mọi `VipLevel` tìm thấy đều bằng 0. Chưa kiểm tra save của người chơi khác |

Bản gốc còn 7 cửa hàng VIP và nhiều tiện ích, phần lớn chưa có trong Godot: xem [bảng kiểm kê](kiem-ke-vip-goc.md).

Tự nhặt đồ, tự dùng chiêu, tự uống thuốc và tự trồng cây là quyền VIP trong bản gốc. Godot đã cho mọi người dùng, giữ nguyên.

## Thiết kế

Cấp Lịch Duyệt **tính lại từ số liệu đã có**, không lưu thêm trường. Các số liệu nguồn chỉ tăng nên cấp không tụt.

| Nguồn | Điểm | Trần |
|---|---|---|
| Chuyển sinh | 100 mỗi lần | 1200 |
| Nhiệm vụ hoàng kim | 50 mỗi chuỗi | 400 |
| Phụ bản đã vượt | 2 mỗi lượt | 400 |
| Hoạt bát tích lũy | 1 mỗi 100 | 400 |
| Nhiệm vụ sư môn | 1 mỗi lần | 300 |
| Mốc Dã Tẩu | 25 mỗi mốc | 300 |

| Cấp | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Điểm cần | 50 | 125 | 225 | 350 | 500 | 700 | 950 | 1250 | 1600 | 2000 | 2500 |

Điểm và mốc là **số đề xuất**, map gốc không có nguồn vì VIP tính theo tiền nạp. Tổng tối đa 3000 điểm. Cấp 11 cần ít nhất 7 lần chuyển sinh.

### Tiện ích (số lấy từ JASS, `data/raw/war3map.named.j`)

| Quyền lợi | Công thức theo cấp r | Dòng |
|---|---|---|
| Hoạt bát khi vào trận | 5·r | 54053 |
| Hủy Dã Tẩu không mất tích lũy | r ≥ 1: 2 + 2·r lần mỗi trận, dùng trước 20 lần hủy thường | 54052, 91564 |
| Hồi thành không tốn phù | r ≥ 4: niệm 8 − 0,5·r giây (cấp 4: 6 giây, cấp 11: 2,5 giây) | 114955 |
| Mở Rương Tài Nguyên nhanh | r ≥ 4: giảm 0,5·(r − 3) giây; lấy mức lớn hơn giữa số này và mức giảm theo kỹ năng sống | 96075 |
| Thu thập nhanh | r = 5..11: giảm 0,5 / 1 / 1,2 / 1,4 / 1,6 / 1,8 / 2 giây; tối thiểu còn 0,5 giây | 86890 |
| Thêm 1 Huân Chương Anh Hùng | cấp 5–10 tương ứng mốc hoạt bát 400 / 600 / 800 / 1000 / 1200 / 1500 | 90443, 135597 |
| Thêm 1 Ngọn Lửa Ngũ Sắc | r ≥ 8 ở mốc hoạt bát 600 | 90453 |
| Đổi nhanh 5 đá thành 1 đá bậc trên | r ≥ 6, trả vàng theo JASS | 142566 |

### Cửa hàng

Món gốc yêu cầu VIP n thì mở ở Lịch Duyệt n. Món thuộc sự kiện nạp tiền và Kỳ Trân Các đổi bằng Huân Chương Anh Hùng kiếm khi chơi.

## Các giai đoạn

| # | Giai đoạn | Phụ thuộc |
|---|---|---|
| 1 | [Bỏ VIP, thêm Lịch Duyệt, đổi điều kiện danh hiệu](phase-01-lich-duyet-va-danh-hieu.md) | không |
| 2 | [Tiện ích theo cấp](phase-02-quyen-loi.md) | 1 |
| 3 | [Phúc Lợi và cửa sổ Lịch Duyệt](phase-03-phuc-loi.md) | 1 |
| 4 | [Bách Thú Trai và hình dạng Đồng Hành](phase-04-thu-cuoi-dong-hanh.md) | 3 |
| 5 | [Ngoại Trang, Vòng Sáng, Ảo Hóa Vũ Khí](phase-05-ngoai-trang.md) | 3 |
| 6 | [Kỳ Trân Các không dùng tiền nạp](phase-06-ky-tran-cac.md) | 3; phần đổi món sự kiện cần thêm 4, 5 |
| 7 | [Dọn mô tả, chú thích và tài liệu](phase-07-don-noi-dung.md) | 1, 2 |

Giai đoạn 1 tự đứng được: làm xong là game hết VIP, dù chưa có quyền lợi mới.

## Ngoài phạm vi

- Xu, nạp tiền, danh sách người nạp và mọi hình thức bán VIP.
- Giới hạn 40 lần đi Xa Phu: Godot không giới hạn, giữ như vậy.
- Thưởng nhiệm vụ theo cấp bang: giữ nguyên để không giảm thưởng hiện có. Không cộng thêm theo Lịch Duyệt để tránh thưởng hai lần.

## Tiêu chí nghiệm thu

- Tìm `\bVIP\b` không phân biệt hoa thường trong `game/**/*.cs` và chữ hiển thị của `game/Content` không còn kết quả. Tên mã JASS như `bVipu` hoặc biến model `Vip` được phép còn.
- Save cũ có `VipLevel` vẫn mở được; danh hiệu đã kích hoạt vẫn còn.
- Mỗi công thức ở trên có test khẳng định đúng con số.
- Toàn bộ `dotnet test game/Core.Tests` đạt, build `game/VLKT.csproj` sạch.

## Rủi ro

- Chưa biết bao nhiêu model ngoại trang, thú cưỡi và vòng sáng trích được từ map gốc. Giai đoạn 4 và 5 phải đếm trước khi làm giao diện.
- Mốc điểm có thể quá nhanh hoặc quá chậm. Đặt tất cả hằng số trong một file để chỉnh dễ, rồi đối chiếu với vài save thật ở giai đoạn 1.
- Người đã được cấp VIP có thể thấy điều kiện danh hiệu chưa đạt. Danh hiệu đã kích hoạt nằm trong `Titles`, không bị thu hồi.

## Kết quả kiểm tra

- 2366 test Core đạt, `game/VLKT.csproj` build sạch, `sandbox.json` chỉ đổi đúng 31 giá trị chứa chữ VIP hoặc giới hạn di chuyển.
- Đã xem trong game: 21 thú, 18 đồng hành, 41 ngoại trang, 13 vòng sáng, dáng vũ khí 3 của mọi nhánh, và mọi nhánh khi cưỡi thú.
- Hai máy (chủ phòng và khách) thấy đúng ngoại hình của nhau khi lên và xuống thú.
- `npc-catalog.json` còn chữ VIP: đây là dữ liệu vào của `import-sandbox-dump.mjs`, game thay bằng `sandbox.json` khi nạp nên không hiển thị.

## Còn để ngỏ

- Bảng điểm và mốc cấp là số đề xuất, chưa cân bằng qua chơi thật.
