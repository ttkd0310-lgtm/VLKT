# Rework kinh nghiệm đánh quái và boss

Trạng thái: đã làm xong ngày 22/12/2026 theo cả ba đề xuất ở mục 7. Còn thiếu: thử co-op trên hai máy. Luật hiện hành: `docs/specs/kinh-nghiem-ha-quai-boss.md`. Số liệu tính từ `game/Content/sandbox.json`, `dungeons.json` và JASS ngày 22/12/2026.

## 1. Mục tiêu

- Mọi quái và boss đều cho kinh nghiệm (EXP) với mọi người chơi, ở mọi mức Chuyển Sinh (CS).
- Quái cấp cao hơn, CS cao hơn hoặc khó hơn thì EXP gốc cao hơn.
- EXP bám theo mốc lên cấp của người chơi: đánh quái ngang tầm không quá chậm, một con boss không cho nhảy nhiều cấp.

Ngoài phạm vi: đường cong lên cấp, thưởng nhiệm vụ, thưởng hoàn thành phụ bản, vật phẩm rơi, chỉ số quái.

Vật thể không tính là quái và không cho EXP: rương, cọc gỗ, mộc nhân, tháp canh, trận môn, tế đàn, cơ quan.

## 2. Hiện trạng

EXP hạ quái tính tại `MobCatalogEntry.RecordKill` (`game/Core/MobCatalogEntry.cs:19`), gọi từ `HandleMobKilled` (`game/Net/CoopNetworkManager.cs:1426`):

`(RawLevel × 12 + 800) × (1 + thưởng EXP) × hệ số CS`, với hệ số CS 0 đến 6+ là 1 / 0,6 / 0,5 / 0,4 / 0,3 / 0,2 / 0,1.

Công thức này đúng JASS (`oHd6`), nhưng gây ra các vấn đề sau:

| Vấn đề | Bằng chứng |
|---|---|
| Boss cho 0 EXP với người chơi CS3+ | Có luật cắt khi `RawLevel ≤ 100`. Boss lưu CS ở trường riêng nên 161/165 boss dính luật này |
| Boss không hơn quái thường | Boss cấp 100, từ CS0 đến CS11, đều cho 2.000 EXP gốc, bằng quái cấp 100 |
| Độ khó phụ bản không được tính | Quái phụ bản CS2+ thường có `RawLevel` 40–100 dù máu 4–50 triệu, nên cũng cho 0 EXP với CS3+ |
| `expReward` trong dữ liệu gần như vô dụng | Đã sinh sẵn theo cấp và CS, nhưng chỉ dùng cho thưởng Tinh Anh |
| Hai loại Tinh Anh thưởng khác nhau | Loại sinh theo sự kiện (`elite_`) được thưởng ×10, loại biến dị khi hồi sinh không được gì |
| Cao Thủ Tây Hạ (`n0DJ`) cho 0 EXP | Cờ `noKillReward` của map gốc |
| Rương và trận môn cho khoảng 812 EXP | Không có cấp trong dữ liệu nên nhận mặc định cấp 1 |
| Càng lên cao càng chậm | 1→100 cần khoảng 19.800 quái; một vòng CS6 (40→100) cần khoảng 76.800 quái |
| Chỉ người ra đòn cuối có EXP | Đồng đội cùng đánh boss không nhận gì |

Đường cong lên cấp hiện tại `100 × cấp²` tổng 32,8 triệu cho 1→100, cùng cỡ với map gốc (50,6 triệu). Vì vậy giữ nguyên.

## 3. Công thức đề xuất

**Bước 1 – Bậc sức mạnh.** Một thang chung cho quái và boss, là phép ngược của cách map gốc mã hoá cấp quái (`z85`):

- CS0: `bậc = cấp`, giới hạn 1–100
- CS1+: `bậc = 100 + (CS − 1) × 30 + min(90, cấp) / 3`

Dùng `Level` và `ChuyenSinh` của thực thể lúc chạy, nên quái phụ bản tự lên theo CS của phụ bản.

**Bước 2 – EXP gốc:** `800 + 12 × bậc + 0,6 × bậc²`. Hai số hạng đầu là công thức map gốc.

**Bước 3 – Hệ số loại:** quái thường ×1, Tinh Anh (cả hai loại) ×10, boss ×25. Phụ bản độ khó Địa Ngục nhân thêm ×1,5, bằng hệ số thưởng hoàn thành đang dùng.

**Bước 4 – Người nhận:** nhân `(1 + thưởng EXP)` và hệ số CS hiện có. Bỏ luật cắt về 0 ở CS3+. Quái Thái Hư giữ +1.000 như map gốc.

**Bước 5 – Trần mỗi lần hạ, khi dưới cấp 100:** `max(EXP gốc của quái ngang bậc người chơi, 50% EXP cần để lên cấp kế)`. Trần này chặn việc kéo nhân vật cấp thấp đi ké boss CS12.

### Kết quả mô phỏng

Quái thường và boss CS0, người chơi cùng cấp:

| Cấp | EXP lên cấp | Quái cũ | Quái mới | Số quái mỗi cấp, cũ → mới | Boss mới, sau trần |
|---:|---:|---:|---:|---:|---:|
| 10 | 10.000 | 920 | 980 | 11 → 10 | 5.000 (50%) |
| 30 | 90.000 | 1.160 | 1.700 | 78 → 53 | 42.500 (47%) |
| 50 | 250.000 | 1.400 | 2.900 | 179 → 86 | 72.500 (29%) |
| 70 | 490.000 | 1.640 | 4.580 | 299 → 107 | 114.500 (23%) |
| 90 | 810.000 | 1.880 | 6.740 | 431 → 120 | 168.500 (21%) |

Người chơi CS1+ cấp 80, đánh quái và boss cùng CS (EXP thực nhận):

| CS | Quái cũ | Quái mới | Boss cấp 100 cũ | Boss cấp 100 mới | % cấp 80 |
|---:|---:|---:|---:|---:|---:|
| 1 | 1.344 | 6.528 | 1.200 | 187.500 | 29% |
| 3 | 1.184 | 8.960 | 0 | 247.400 | 39% |
| 6 | 404 | 4.778 | 0 | 128.000 | 20% |
| 9 | 512 | 8.288 | 0 | 218.450 | 34% |
| 12 | 620 | 12.770 | 0 | 320.000 (chạm trần) | 50% |

- EXP thực nhận giảm ở CS5–6 vì hệ số CS của map gốc giảm nhanh. EXP gốc của quái vẫn luôn tăng.
- Tổng số quái cần hạ, nếu chỉ đánh quái thường: 1→100 từ 19.800 còn 7.500; vòng CS6 từ 76.800 còn 6.600; vòng CS12 từ 49.900 còn 2.400.
- Một lượt phụ bản (quái, boss và thưởng hoàn thành, ở CS tối thiểu, cấp 80) cho khoảng 1,3–7,6 cấp. Cao nhất là Quỷ Môn Hồi Lang và Sát Thủ Đường. Bảng này chưa tính quái triệu hồi thêm.
- Quét mọi quái, boss với CS 0–12 và các cấp 1, 40, 70, 99, 100: không có trường hợp nào bằng 0. EXP gốc không giảm khi cấp hoặc CS tăng.

**Phần bị giảm:** Tinh Anh sự kiện ở CS cao. Ví dụ quái gốc CS6 đang thưởng khoảng 460.000, không qua hệ số CS; công thức mới còn khoảng 43.000 với người chơi CS6. Mức cũ cao gấp nhiều lần boss cùng CS.

## 4. Các bước thực hiện

### Bước A – Luật EXP trong Core
- Tạo `game/Core/KillExperience.cs`: hàm thuần cho bậc, EXP gốc, hệ số loại, hệ số CS, trần. Mọi hằng số nằm một chỗ.
- `MobCatalogEntry.RecordKill`: chỉ còn đếm `MatchKills`, phần EXP chuyển sang luật mới. `MatchKills` vẫn chỉ tính cho người hạ, không tính cọc gỗ và `n0DJ`, để mốc thưởng trận không đổi.
- Viết test trước: số chính xác cho các mốc ở bảng trên; EXP gốc không giảm theo cấp và CS; mọi quái, boss trong `sandbox.json` đều > 0 với CS 0–12; vật thể bằng 0; trần đúng ở cấp 1, 50, 99.
- Cập nhật `MobExperienceCountsEligibleKillsEvenWhenRebirthSuppressesXp` (`SandboxImportTests.cs:113`), vì test này khoá luật cắt CS3+ cũ.

### Bước B – Đánh dấu vật thể
- Thêm cờ `isObject` tại `tools/extract/src/import-sandbox-dump.mjs` cho nhóm rương, trận môn, tế đàn, cơ quan, rồi sinh lại `sandbox.json`. Không sửa tay file sinh ra.
- Đối chiếu với danh sách `isStaticProp` ở `CoopDungeonMechanics.cs:1041`. `n06R` (Tử Quang Các Cơ Quan) và `n0C3` (Thiên Môn Trận Cơ Quan) đều thuộc nhóm vật thể.
- Diff dữ liệu trước và sau: chỉ được khác ở cờ mới.

### Bước C – Nối vào trận đấu
- `HandleMobKilled`: gọi luật mới. Tách phần EXP ra `game/Net/CoopKillExperience.cs`, vì `CoopNetworkManager.cs` đã 2.666 dòng.
- `GrantEliteKillBonus`: bỏ phần cộng EXP riêng, giữ bạc và vật phẩm rơi, sửa câu thông báo.
- Boss và Tinh Anh: chia EXP cho đồng đội theo quyết định 1. Mỗi người tính theo CS, cấp và thưởng EXP của chính mình.
- Báo số EXP nhận được khi hạ boss.
- Bỏ các giá trị EXP dự phòng (120, 800, 2.500, 15.000). Quái không có trong danh mục dùng `Level` và `ChuyenSinh` của thực thể.

### Bước D – Hoá Cảnh, nếu duyệt quyết định 2
- `AddExp` ở cấp 100: đổi EXP sang EXP Hoá Cảnh theo tỉ lệ 100:1 như JASS `Vs7`. Phần lẻ dưới 100 bị bỏ, giống map gốc.
- EXP Hoá Cảnh đã có trong save giữ nguyên. Vật phẩm cộng thẳng EXP Hoá Cảnh không đổi.
- Cập nhật test tại `CoreTests.cs:168`.

### Bước E – Kiểm tra
- Chạy test liên quan, rồi toàn bộ `dotnet test game/Core.Tests` một lần, sau đó build `game/VLKT.csproj`.
- Trong game: hạ một quái thường, một Tinh Anh, một boss thế giới và một boss phụ bản với nhân vật CS0 và CS3+. So EXP với bảng.
- Co-op hai máy: người không ra đòn cuối vẫn nhận EXP boss; người ở xa thì không.
- Ghi công thức mới vào `docs/specs/`, nêu rõ đây là chỗ cố ý khác map gốc.

## 5. Tiêu chí nghiệm thu

- Không có quái hoặc boss nào cho 0 EXP; vật thể cho 0 EXP.
- Ở cùng CS người chơi, quái bậc cao hơn không bao giờ cho EXP gốc ít hơn.
- Dưới cấp 100, một con boss cho tối đa 50% cấp, trừ khi quái thường ngang bậc đã cho nhiều hơn (chỉ xảy ra ở cấp rất thấp).
- Save cũ tải bình thường, không cần chuyển đổi.
- Toàn bộ test Core qua, Godot build được.

## 6. Rủi ro

| Rủi ro | Cách xử lý |
|---|---|
| Khác map gốc, trong khi `AGENTS.md` yêu cầu không tự cân bằng lại | Đây là yêu cầu trực tiếp của người dùng; ghi vào spec để người sau không sửa ngược |
| Cày quái do boss gọi ra (`dg_add_`) trong phụ bản | Rà các cơ chế gọi quái không giới hạn; nếu có, cho quái gọi ra 0 EXP sau số lượng định sẵn |
| Lên cấp quá nhanh khi cộng cả nhiệm vụ | Chỉnh hai hằng số: 0,6 (quái) và 25 (boss) |

Hoàn tác: revert commit. Định dạng save không đổi.

## 7. Cần quyết định

1. **Chia EXP boss trong đội.** Đề xuất: mọi đồng đội còn sống trong 40 m nhận đủ phần của mình với boss và Tinh Anh; quái thường vẫn chỉ cho người hạ. Map gốc chỉ cho người ra đòn cuối.
2. **Tỉ lệ Hoá Cảnh.** Đề xuất: 100:1 như map gốc. Hiện là 1:1 và cả Hoá Cảnh chỉ cần 1,05 triệu EXP, nên với công thức mới vài con boss là đầy. Thay đổi này ảnh hưởng cả EXP nhiệm vụ nhận ở cấp 100.
3. **Tốc độ lên cấp.** Đề xuất: khoảng 100–125 quái mỗi cấp từ cấp 60 trở lên ở CS0. Muốn cày lâu hơn thì giảm hằng số 0,6.
