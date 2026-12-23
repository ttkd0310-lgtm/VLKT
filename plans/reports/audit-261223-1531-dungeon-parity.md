# Rà soát phó bản so với map gốc (VLKT 2.396)

## Cập nhật: kết quả sửa (2026-12-23)

Các mục A, B, C bên dưới là hiện trạng **trước khi sửa**. Người dùng chọn làm theo gốc, nên đã sửa như sau.

| Mục | Kết quả |
|---|---|
| A1–A4 | Chỉ số quái theo z8h, boss theo z8T; giảm ST bạo không còn bị nạp thành Vô Cụ (`DungeonMobStats.cs`, `MobJassStats.cs`) |
| A5 | Bỏ Địa Ngục; ải thêm mở theo CS |
| A6, C | Thưởng từng ải theo công thức CS (`DungeonStageRewards.cs`) |
| A7 | Boss và đợt quái chờ đúng số giây; quái, boss, rương có hạn tồn tại (`DungeonStageTiming.cs`, `CoopDungeonStageFlow.cs`) |
| Tàng Kiếm | Gia Đinh hồi sinh tới khi boss ngã, rương có từ đầu ải, mê cung 5 rương; nhiệm vụ hoạt động và bang hội tính ở ải Cửu Tuyệt Kiếm Ma |
| Lương Sơn | Đồng hồ ải 3 nhảy tới 180/420 giây khi boss trước ngã (lu1l1) |
| Nhất Phẩm | Quái ra lẻ mỗi 5 giây, tối đa 16, tới hết trận; 5 Cổ Đỉnh làm chậm; rương cuối có thưởng |
| Yến Tiệc | Đợt n cần CS n+1, người thiếu bị đưa ra; 10 nguyên liệu sau đợt 1–6 |
| Yêu Tháp | 600 giây mỗi tầng, cả đội đủ CS tầng+1, nối tiếp tầng đã vượt; cả đội gục thì còn 30 giây |
| Mật Thất | Đánh đủ 10 phút, 25 vị trí gốc |
| Quỷ Môn | Khu mở, bốn đèn thắp tùy thứ tự, đủ các mốc giờ (`QuyMonZone.cs`) |
| Triệu Hồi Boss | Bỏ bản phụ bản; giữ bản dùng vật phẩm |
| Quang Minh | Huyết Sát Lệnh Vũ Khí rơi một lần khi cả hai Sứ ngã (trước đó mỗi boss một cái) |
| Luật cả đội gục | Chỉ còn ở Yêu Tháp |

Trả lời câu hỏi cũ: Vạn Cốt Đế Hoàng ra 600 giây sau khi Thi Hoàng `n0C6` bị hạ. Mục "boss gốc không tăng theo nhóm" chỉ nói về chuyển sinh; phần tăng theo số người vẫn áp dụng.

Kiểm tra: 2.530 test Core đạt; trong game đạt `dungeon-smoke`, `ritual-smoke`, `exp-smoke`, `loot-smoke` (1 chủ phòng, 2 máy khách). Chưa có người chơi thử trọn vẹn một phụ bản.

Còn khác gốc:

- Có chủ ý: mục D (trừ luật cả đội gục), không có mốc "sau phút 20" của Yêu Tháp, kinh nghiệm hạ quái theo công thức riêng, đèn Quỷ Môn tắt sau mỗi lượt để chơi lại (gốc chỉ một lượt mỗi trận).
- Chưa làm: hệ số kinh nghiệm theo nhóm `rm6o*(EO−1)` trong Vs8.
- Chưa đối chiếu: kỹ năng của từng boss phụ bản.

---


Phạm vi: 15 phó bản trong `game/Content/dungeons.json`. Đọc tĩnh JASS (`data/raw/war3map.readable.j`, ghi là J:dòng) và mã remake. Chưa chơi thử trong game. 73 test liên quan đều đạt, nhưng test không so chỉ số quái/boss phó bản với JASS.

**Kết luận: chưa chuẩn.** Kịch bản ải phần lớn đúng. Sai nhiều nhất ở chỉ số quái/boss, điều kiện mở ải theo chuyển sinh (CS) và phần thưởng.

Hằng số JASS đã biết trong mã: Fh=1.000, FZ=10.000, dF=100.000, qp=1.000.000 (`CaoThuMonPhai.cs:135`).

## A. Lỗi chung, ưu tiên cao

| # | Map gốc | Remake | Bằng chứng |
|---|---|---|---|
| A1 | Boss cộng chênh lệch bảng CS vào máu, công, giáp. Li Yên (CS1, 6 triệu máu) với nhóm CS10: 449 triệu | Giữ nguyên 6 triệu; chỉ né/chính xác/bạo tăng | J:40896 z8T; `CoopDungeonMechanics.cs:1108`. Công thức có sẵn: `CaoThuMonPhai.cs:138` TierDelta |
| A2 | Quái thường: máu, công, giáp x(1+0,1·Δ) + 10%/20%/15% chênh lệch bảng | Không cộng | J:40849 z8h; `CoopDungeonMechanics.cs:1026` |
| A3 | Boss có chính xác, né, bạo, ST bạo, phòng bạo gốc riêng (Li Yên: 640/910/235/1,25/215) | Bị ghi đè, về 0 khi CS nhóm = CS boss. `ApplyBossBase` đã viết nhưng không nơi nào gọi. Ảnh hưởng cả boss ngoài bản đồ | J:44155 zLS, 44200; `MobJassStats.cs:38,54` |
| A4 | Tham số thứ 10 của zLS là EV = giảm ST bạo | Nạp thành Vô Cụ (giảm mọi sát thương), boss trâu hơn theo cách sai: 0,37 đến hơn 1,2 | J:44155; `CoopDungeonMechanics.cs:1130`; `DamageCalculator.cs:76` |
| A5 | Không có chế độ Địa Ngục; ải thêm chỉ xét CS | Địa Ngục: máu x2,5, công x1,5/1,6, thưởng x1,5. Các ải `hellOnly` không mở khi vào qua NPC hoặc nút Thường dù đủ CS | `CoopUiActions.cs:480`, `DungeonsAndProgression.cs:701`, `CoopNetworkManager.cs:1780` |
| A6 | Thưởng từng ải theo công thức CS | EXP, tiền, chân khí, điểm trả một cục cố định ở cuối; thất bại giữa chừng mất hết phần này | `CoopNetworkManager.cs:1780`; bảng C |
| A7 | Boss ra sau 6s (Quang Minh Đỉnh), 10s (Lương Sơn Bạc), 30s (Hạo Hãn Kiếm Tôn) | `bossSpawnDelaySeconds` có trong dữ liệu, không mã nào đọc; boss ra ngay | `DungeonsAndProgression.cs:618` |

Ải bị khóa bởi A5: Tàng Kiếm 8; Thái Hư 11–15; Tử Quang Các 7; Thư Viện 6; Triệu Hồi Boss 3.

## B. Từng phó bản

| Phó bản | Khớp | Lệch |
|---|---|---|
| Tàng Kiếm | Chỉ tiêu quái, lư hương, kiếm đài, mê cung, Kiếm Hồn 90s/30s, đổi hệ 180s, 1440s | Gia Đinh ngừng hồi sinh khi đủ chỉ tiêu (gốc hồi tới hết ải). Rương ra cuối ải thay vì đầu ải |
| Thái Hư | 40 quái/ải, hệ số máu/giáp/công theo ải, 1140s | Thiếu: né +6000 (Kiếm Nô, Tà Quỷ, Thi Binh), phòng bạo +2000 (Thi Binh), chỉ số `oQ` 0,3 (Tà Quỷ), một loại phòng thủ x0,8, đòn gây tê liệt/làm chậm từ CS1 (J:97962) |
| Tử Quang Các | Cả 6 cơ chế: 12 nữ tướng/120s, giới hạn 30, khoảng cách 2 boss, nổ 30s, cơ quan 7%, chênh lệch máu | Chỉ dính A |
| Sát Thủ Đường | 18 ải, 24/10 quái, 3 boss, 1790s | Quái quá yếu: ải 1 gốc 1.000.000 máu, 5.000 công; remake 7.000 máu, 89 công. Gốc +200.000 máu/ải, công 5.000+500·ải, giáp 60+15·(ải−1) (J:95595–95606) |
| Tần Lăng | 3 tầng, 20+1 mục tiêu, 16 vệ binh, 1620s | Boss gốc không tăng theo nhóm (z8T 0); quái gốc bậc 6, remake lấy CS nhóm. Thiếu hạn tồn tại 600/720/900s |
| Yến Tiệc | 7 đợt 20+10, boss đợt 7, 1080s, bạc 200–300/quái | Gốc đòi CS 2→8 theo đợt, người thiếu bị đưa ra; remake không chặn (chữ đợt 7 cũng không ghi CS8). Quái gốc theo CS của đợt, không theo CS nhóm. Thiếu 10 vật phẩm thần bí sau mỗi đợt (J:93247–93442) |
| Thiên Môn Trận | Trận nhãn +30%, pháo đài 15%/3s, tế đàn, 4 cơ quan, 2400s | Chỉ dính A |
| Thư Viện | Vò rượu 30%, hộ tống 7 phục kích, 10 rương, Ngự Hồn Thạch 6s (mã JASS 6s, thông báo ghi 5s) | Chỉ dính A |
| Quỷ Môn | 100+100, 8 Thi Quỷ, Sát Lục 300 đạo/600s | Gốc là khu mở, đèn 1–4 thắp tùy thứ tự; remake ép tuần tự 3600s. Thiếu chờ/hạn: Thi Quỷ 1084s, La Thiên chờ 300s sống 900s, Xi Vưu chờ 300s, Huyết Liên và Vạn Cốt sống 600s. Boss gốc không tăng theo nhóm |
| Lương Sơn Bạc | Thứ tự ải, mốc CS 6/7/8/8, cọp 120s, 2600s | Lâm Xung ra ngay khi Lỗ Trí Thâm chết dù Lý Quỳ còn sống (gốc cần cả hai chết). Lý Quỳ chết sớm: gốc nhảy đồng hồ tới 180s, remake giữ mốc 420s |
| Triệu Hồi Boss | Bản triệu hồi bằng vật phẩm đã có riêng (`MapSummons.cs`) | Bản "phó bản" 3 boss liên tiếp trong 600s không có trong gốc; gốc mỗi boss một vật phẩm, 600s riêng, không đòi CS |
| Nhất Phẩm Đường | 30 quái, 3 boss cùng lúc, phản đòn 300s | Gốc ra 1 quái mỗi 5s từ 0, tối đa 16, và ra tiếp tới hết trận; remake thả 16 con ngay, dừng sau ải 1. Thiếu 5 Cổ Đỉnh. 3 rương cuối không cho gì (gốc: 10–15 Thiên Thạch, 40 vàng hoặc 40.000 chân khí) |
| Quang Minh Đỉnh | Thứ tự 12 boss, mốc CS 8/10/11, 10/20 quái, 1800s | A và thiếu chờ 6s |
| Yêu Tháp | 9 boss, thưởng tầng ở NPC | Gốc: cả nhóm phải đạt CS = tầng+1, 600s mỗi tầng, boss theo CS tầng. Remake: CS2 leo hết 9 tầng trong một lượt 5400s |
| Mật Thất | Điều kiện vào, điểm 1–5 | Gốc cho đánh Mộc Nhân đủ 10 phút; remake kết thúc sau con đầu, cộng thêm 40.000 EXP và 5 điểm không có trong gốc |

"Giảm cấp": 9 phó bản có nút này trong gốc đều xoay 0→1→2→0 bậc (J:94789, 95953, 97194, 97936, 98539, 98909, 99819, 100456, 101372); remake chỉ giảm 1 bậc.

## C. Thưởng cả lượt, mỗi người, CS tối thiểu (không tính đồ rơi)

| Phó bản | Map gốc | Remake |
|---|---|---|
| Thái Hư CS0 | 1.500.000 EXP, 10.000 chân khí | 180.000 EXP, 15.000 chân khí |
| Tử Quang Các CS1 | 6.000 điểm Tử Quang, 510 hiệp nghĩa, không EXP | 4.000 điểm, 200.000 EXP, 20.000 chân khí |
| Tần Lăng | 30 vàng, 1.200 danh vọng, không EXP | 350.000 EXP, 30.000 chân khí, 500 hiệp nghĩa |
| Yến Tiệc | 2.950.000 EXP, 30 vàng | 300.000 EXP, 30 vàng |
| Thiên Môn CS3 | 950.000 EXP, 5.500 quân công | 350.000 EXP, 500 quân công |
| Thư Viện CS4 | 1.500.000 EXP, 17.500 chân khí | 400.000 EXP, 35.000 chân khí |
| Nhất Phẩm CS6 | 1.600.000 EXP | 600.000 EXP |
| Quang Minh CS7 | 1.200.000 EXP, 65 vàng | 750.000 EXP, 0 vàng |

Các bảng đồ rơi đã soi (12 bảng) khớp tỉ lệ JASS; riêng `drop_npd_chest` rỗng.

## D. Khác gốc nhưng có vẻ cố ý, không nên tự sửa

- Máu theo số người: gốc +30%/người; remake boss +60%, quái +35%, công +10% (ghi rõ ở `CoopBalance.cs`).
- Bỏ báo danh, thời gian chờ mở lại, giới hạn lượt; bỏ trần điểm.
- Qua ải bằng Sứ Giả và biểu quyết thay vì tự chuyển sau 10s.
- Cả đội gục là thua ở mọi phó bản; trong JASS đã đọc chỉ Yêu Tháp có luật này (J:94141).

## Câu hỏi chưa giải quyết

1. Giữ Địa Ngục làm chế độ riêng của remake, hay bỏ như gốc? Dù chọn gì, ải thêm nên mở theo CS.
2. Luật "cả đội gục là thua" ở 14 phó bản còn lại: giữ hay bỏ?
3. Quỷ Môn: đưa về khu mở như gốc, hay giữ tuần tự và chỉ sửa thời gian?
4. Chưa tìm ra điều kiện gọi Vạn Cốt Đế Hoàng trong JASS.
5. Chưa đối chiếu hết mọi bảng rơi và mọi kỹ năng boss; tác dụng của Cổ Đỉnh chưa rõ.
