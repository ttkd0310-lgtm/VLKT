# Làm mới VFX Nga My Tục Gia (nga_my:tuc_gia, mã nga_my_tg_*)

Trạng thái: đã làm xong cả 9 chiêu, buff và debuff; chờ người dùng xem trong game · Nhánh: feat/vfx-sect-rework · Tạo: 22/12/2026
Đọc trước: [cẩm nang làm mới VFX](../../docs/specs/vfx-cam-nang-lam-moi-mon-phai.md), [kế hoạch mẫu Ngũ Độc Cổ Sư](../261222-1105-ngu-doc-co-su-vfx/plan.md).

## Mục tiêu

- 9 chiêu chủ động có hình mới: 7 cầm khúc (Q W E R F T G) và 2 đòn tung một lần (D X).
- 2 buff lên bản thân và mọi debuff của phái lên kẻ địch có hình riêng.
- Đích chất lượng: ngang Côn Lôn Thiên Sư, chấm bằng ảnh đặt cạnh nhau.
- Không đổi sát thương, tầm, thời gian hay luật chiến đấu.

Ngoài phạm vi: nhánh Phật Gia, Khinh Công (dùng chung), âm thanh, 5 bị động (xem câu hỏi 1).

## Chất liệu của phái: dây đàn tơ và mặt nước

Tiếng đàn không có hình, nên cho thấy nó qua thứ nó làm rung: **dây tơ căng trong không khí** và **nước bật lên theo nhịp gảy**.

| Thành phần | Màu | Dùng cho |
|---|---|---|
| Dây tơ | trắng ngà, ánh bạc ở chỗ đang rung | mọi cầm khúc |
| Nước | lam xám trong, bọt trắng, không phát sáng xanh | Q, G, X |
| Ngọc của cây đàn | xanh ngọc nhạt như model gốc | D, G |
| Ánh trăng | bạc lạnh | W, E |
| Cánh đào, lá liễu | hồng phấn, xanh lá nhạt | R (đào, liễu), T (chỉ cánh hoa) |
| Lông quạ | đen xanh, viền bạc | F |

Bỏ tím và hồng neon của bản gốc (W, F, G). Mỗi khúc chỉ có một vật riêng để nhìn là biết đang đàn khúc nào.
**Sóng âm không vẽ thành vòng phẳng.** Nó là các đoạn dây tơ dựng đứng, cao 0,4 đến 1,2 m, đứt quãng, lệch nhịp, chạy ra tới đúng mép vùng rồi chùng xuống.

## Ràng buộc chung

- Sát thương của cầm khúc rơi lên cả vùng **ngay lúc gảy**, không lan dần. Vì vậy đòn hiện trên từng người trúng ở đúng t = 0; sóng dây chạy ra sau chỉ là dư âm và phải mờ hơn đòn.
- Lấy đà nằm **trước** nhịp: dây bị kéo cong trong khoảng 0,2 s cuối trước khi gảy. Nhịp đầu tới sau đúng một khoảng nhịp, không vẽ đòn ở t = 0 của chiêu.
- Khúc bị ngắt khi di chuyển, bị khống chế hoặc hết nội lực. Hình phải tắt ngay, dây đứt chùng xuống.
- Người đàn đứng yên cả khúc; phải luôn nhìn rõ nhân vật và cây đàn.

### Nhịp thật không cố định

Khúc Nghệ Tinh Thông (ô 3) rút khoảng nhịp 22 % + 3 % mỗi cấp; Dư Âm Nhiễu Lương (ô 7) thêm 0,5 s mỗi cấp; trang bị còn rút thêm. Bảng tính theo công thức JASS `F9`, `SN6`, `R2I(SN6/F9)`:

| Khúc | Cách nhịp gốc | Số nhịp khi chưa học ô 3 và 7 | Cả hai cấp 10 (rút 52 %, khúc 15 s) |
|---|---|---|---|
| Q | 0,7 s | 14 | 0,336 s, 44 nhịp |
| W | 1,2 s | 8 | 0,576 s, 26 nhịp |
| E, R, F | 1,5 s | 6 | 0,72 s, 20 nhịp |
| T | 1,0 s | 10 | 0,48 s, 31 nhịp |
| G | 0,6 s | 20 | không đổi: 0,6 s, 20 nhịp |

Hình phải chạy theo nhịp host báo, không theo số ghi cứng. Ở nhịp nhanh, dư âm rút ngắn để các nhịp không chồng thành một khối sáng.
Mật tịch cũng nới vùng: W, R, G thêm 0,47 m mỗi điểm (W có thể lên 7,97 m thay vì 4,69 m), D thêm 0,94 m bề rộng mỗi điểm.

## Hiện trạng

Ảnh gốc trong `plans/reports/vfx-lab/`: `nmtg-goc-1.jpg`, `nmtg-goc-2.jpg` (khi thi triển), `nmtg-goc-3.jpg`, `nmtg-goc-4.jpg` (từng model và chiêu D).

1. Hầu hết chiêu là vòng phẳng dưới đất: Q, W, D, F, T, G. G có cả ấn chú tím.
2. X loá trắng thành một đĩa lớn, che mất người và hướng sóng.
3. **Phòng thử không phát nhịp đàn.** `W`, `E`, `R`, `F`, `T`, `G` chỉ hiện model gồng; R và F trống trơn. Phải sửa công cụ trước, nếu không thì không chụp được đòn.
4. **Port sót hai bước hình:** D thiếu tia nổ cuối đường bay (`NMD_targeteffect1`, JASS `fp198`); G thiếu hình trên người trúng (`VoidWalkerMissile`, JASS `cb0p7`).
5. Debuff vẽ bằng hình chung theo loại chỉ số, không nhận ra là của phái này.

## Thiết kế từng chiêu

Số liệu ở cấp 1, chưa có mật tịch, đã đối chiếu dữ liệu game với hàm JASS ghi kèm.

### Q · Tùy Ý Khúc (`_02`, JASS `pxuc0`, `pDjyv`, `zO5`)

- **Tác dụng:** mỗi 0,7 s bắn một cầm khí 400 % nội công, lệch ngẫu nhiên tới ±45° (bậc 15°). 8 %: bắn 6 luồng ở ±10, ±30, ±50°.
- **Vùng và nhịp:** luồng dài 10,94 m, rộng 3,75 m, bay 15 m/s, xuyên mục tiêu; trúng khi luồng đi qua từng người.
- **Giữ từ bản gốc:** lưỡi kiếm khí lam trắng có đuôi rách (`nmtg_mQ`). Bỏ xoáy nước phẳng dưới chân.
- **Hình mới:** gồng: ba dây tơ ngang trước ngực, một dây bị kéo cong. Bay: lưỡi nước mỏng cong hình trăng khuyết, mép trước sắc, ba sợi tơ kéo phía sau, rộng đúng 3,75 m. Trúng: vết cắt nước trên thân, giọt văng theo hướng bay. Tàn: vệt ướt mờ 0,4 s.
- **6 luồng:** cả ba dây cùng bật, sáu lưỡi toả hình quạt.
- **Khối:** dùng lại `Slash` + `Crescent`, `Drop`, `WaterCrown` nhỏ. Mới: `StringBlade`.
- **`D:\VFX`:** `src/blocks/combat/crescentWave.js` (mép và đuôi), `src/blocks/combat/ribbonSlash.js` (dải tơ).

### W · Nguyệt Thực Khúc (`_04`, JASS `qS9ix`, `sivvt`)

- **Tác dụng:** 200 % nội công, đốt 4 % máu hiện tại (trừ Thủ Lĩnh). 8 %: sát thương ×1,5.
- **Vùng và nhịp:** tròn 4,69 m quanh người đàn, mỗi 1,2 s, 8 nhịp.
- **Giữ:** mặt trăng trên đầu và vòng lông vũ xoè (`nmtg_w`, `nmtg_mW`). Bỏ cột hồng và vòng hồng.
- **Hình mới:** gồng: vầng trăng bạc có khối, đường kính khoảng 1,2 m, treo trên đầu, bị bóng đen ăn dần sau mỗi nhịp. Bay ra: dây tơ dựng chạy tới mép. Trúng: một liềm bóng đen viền bạc khép qua ngực từng người, rút ra một sợi sáng đỏ sẫm (máu mất) bay về trăng. Tàn: bụi bạc rơi.
- **Khi phát động ×1,5:** trăng tối hẳn trong 0,3 s, liềm to hơn.
- **Khối:** dùng lại `Crescent`, `Smoke`, đường bay cong của `GuDeliverPreset`. Mới: `MoonDisc`.
- **`D:\VFX`:** `src/shared/celestia/cues.js` (`moon`, `sickle`).

### E · Tĩnh Dạ Tư (`_06`, JASS `sxxg`, `jMvv`)

- **Tác dụng:** không gây sát thương. 50 % phong bế 2 s; giảm 20 % lực đánh nội ngoại trong 7,5 s. 8 %: phong bế 4 s chắc chắn.
- **Vùng và nhịp:** tròn 7,5 m, mỗi 1,5 s, 6 nhịp.
- **Giữ:** nốt nhạc trôi khắp vùng là ý dễ nhận nhất (`nmtg_e`), nhưng nốt phương Tây lạc bối cảnh. Đề xuất đổi thành giọt sương đọng trên các sợi tơ (câu hỏi 3).
- **Hình mới:** gồng: sương đêm thấp phủ vùng, các sợi tơ căng thưa giữa những giọt sương. Lúc gảy: mọi giọt cùng rung và loé bạc. Trúng: sợi tơ khép quanh cổ tay và miệng. Tàn: sương tan từ mép vào.
- **Khối:** dùng lại `Mist`, `Strand` của `GuPreset`, `Drop`. Mới: `DewStringField`.
- **`D:\VFX`:** `src/blocks/atelier/aetherLoom.js` (sợi căng); `src/shared/biomeShapes.js` (`hanging`).

### R · Dương Quan Tam Điệp (`_09`, JASS `ysf7`, `ie76`, `zEa`)

- **Tác dụng:** không gây sát thương. Hỗn loạn 2 s (trừ Thủ Lĩnh); giảm 9 % nội ngoại phòng trong 7,5 s. 8 %: hỗn loạn 4 s.
- **Vùng và nhịp:** tròn 5,16 m, mỗi 1,5 s, 6 nhịp.
- **Giữ:** cánh đào và luồng gió xoáy (`nmtg_mR`): đẹp nhất trong các khúc.
- **Hình mới:** gồng: cành liễu rủ và cánh đào quay chậm quanh người. Lúc gảy: gió cuốn **ba lớp chồng nhau** ("tam điệp") cách nhau 0,08 s, cao dần từ gối tới đầu, ra tới mép. Trúng: cánh đào xoáy ngược quanh đầu người trúng. Tàn: cánh rơi xuống đất rồi mờ.
- **Khối:** dùng lại `Leaf`, `Vine`, dải gió của `WindAuraPreset`. Mới: `PetalGust`, lưới `Petal`.
- **`D:\VFX`:** `src/shared/biomeShapes.js` (`petals`).

### F · Ô Dạ Đề (`_11`, JASS `xU15`, `dsz6`, `zm9`)

- **Tác dụng:** không gây sát thương. Giảm 9 % tốc chạy và tốc đánh trong 7,5 s; người đàn triệt tiêu 20 % sát thương trong lúc đàn. 8 %: định thân 4 s.
- **Vùng và nhịp:** tròn 7,81 m, mỗi 1,5 s, 6 nhịp.
- **Giữ:** hai màu xanh nhạt và tím nhạt chuyển thành ánh trên lông. Bỏ vòng phẳng (`nmtg_mF`).
- **Hình mới:** gồng: 5 đến 7 con quạ đen đậu trên các sợi tơ quanh người. Lúc gảy: quạ vỗ cánh bay toả ra tới mép rồi tan thành lông. Trúng: một con sà qua đúng từng người, để lại lông bám. Tàn: lông rơi xoay.
- **Khi phát động ("Tam Nha Nhiễu Thụ"):** ba con quạ lượn quanh từng người bị định thân.
- **Khối:** dùng lại cách bay bầy của `GuStreamPreset` và shader cánh đập của `GuMeshes.Moth`. Mới: lưới `Crow`, `Feather`; `CrowFlight`.
- **`D:\VFX`:** `src/effects/classic/wings.js` (cánh và nhịp đập), `src/shared/celestia/cues.js` (`flock`).

### D · Phẫn Cầm Chử Hạc Quyết (`_10`, JASS `dDish`, `zm0`, `fp198`, `zmw`)

- **Tác dụng:** ném đàn, 1000 % nội công, đẩy lùi 3,13 m (trừ Thủ Lĩnh); sau đó 200 % mỗi giây trong 5 s. 8 %: ×2 và choáng 2 s.
- **Vùng và nhịp:** đường dài 12,5 m, rộng 5,63 m, bay 15 m/s (0,83 s); mỗi người trúng một lần khi đàn đi qua.
- **Giữ:** cây đàn ngọc xoay tròn (`nmtg_d`, `nmtg_mD2`), dùng đúng model `NMD_dancam1`. Bỏ các vòng phẳng của model này và bù tia nổ cuối đường bay bị sót.
- **Hình mới:** gồng: cây đàn hiện trong tay, dây kêu căng. Bay: đàn xoay, bảy sợi dây văng thành cánh hạc hai bên, đầu cánh đúng mép 5,63 m. Trúng: thân đàn đập, nước và mảnh gỗ ngọc bắn theo hướng ném. Cuối đường: đàn vỡ, một con hạc trắng bay lên tan thành lông. Tàn: dây đứt rơi.
- **Khi phát động:** cánh hạc hiện rõ cả thân trong lúc bay.
- **Khối:** dùng lại tia lửa, `Drop`, `Strand`. Mới: `QinThrow`, lưới `Guqin`, `CraneWing` (chung `Feather` với F).
- **`D:\VFX`:** `src/effects/classic/wings.js`, `src/combat/bladeFlight.js` (vệt sau vật bay xoay).

### T · Mê Tâm Phiêu Hương Khúc (`_12`, JASS `bglnh`, `nQdw`)

- **Tác dụng:** 500 % nội công, 20 % choáng 2 s, tối đa 15 mục tiêu. 8 %: ×2 và choáng 3 s. Người đàn bay cao 1,56 m.
- **Vùng và nhịp:** tròn 9,38 m, mỗi 1 s, 10 nhịp.
- **Giữ:** các dải lụa xanh ngọc xoắn lên (`nmtg_t`). Bỏ ấn tròn và vòng nước phẳng.
- **Hình mới:** gồng: dải lụa xoắn từ đất đỡ người đàn. Lúc gảy: làn hương thấy được, là các dải mỏng trắng hồng lượn thấp, mang cánh hoa nhỏ, trườn tới mép. Trúng: dải hương quấn ngang mặt rồi vỡ thành phấn. Tàn: hương đọng thấp 0,5 s.
- **Khác R:** R là gió mạnh, nhiều cánh, xoáy; T là khói hương mềm, ít cánh, trườn thẳng.
- **Khối:** dùng lại `Smoke`, `Mist`, `MothPowderPreset`, lưới `Petal`. Mới: `ScentRibbons`.
- **`D:\VFX`:** `src/blocks/duel/homingRibbons.js` (đường dải cong tới mục tiêu).

### G · Thiên Âm Trấn Hồn Khúc (`_13`, JASS `yLa3`, `cb0p7`, `zz3`): chiêu mạnh nhất

- **Tác dụng:** 1000 % nội công hệ Thủy, ×1,5 với quái thường, bỏ qua né, tối đa 15 mục tiêu. Người đàn miễn trạng thái xấu, triệt tiêu 30 % sát thương, bay 1,56 m. Khi khúc dứt hồi 100 % máu, kể cả khi bị ngắt mà còn sống.
- **Vùng và nhịp:** tròn 9,38 m, mỗi 0,6 s, 20 nhịp trong 12 s.
- **Giữ:** hai dải sáng vươn cao trên đầu (`nmtg_g`), thành khung của cây đàn lớn. Bỏ ấn tím và sóng tím.
- **Hình chủ đạo:** một **cây cổ cầm bằng nước cao khoảng 6 m** dựng sau lưng người đàn, thân nước trong, viền ngọc, bảy dây tơ sáng căng từ đỉnh xuống. Bán trong suốt và lệch ra sau để không che nhân vật.
- **Từng lớp:**
  - Gồng (0 đến 0,6 s): nước từ đất dâng lên thành thân đàn, dây căng lần lượt.
  - Mỗi 0,6 s: đúng một dây bật, dây khác nhau theo thứ tự lên xuống nên thấy được giai điệu.
  - Trúng, cùng lúc: một cột nước mảnh giáng xuống đúng từng người, kèm sợi tơ rung nối về đàn.
  - Dư âm: tường nước thấp, đứt quãng, lan tới mép 9,38 m.
  - Nhịp 7 và 14 rung nặng hơn một chút về hình. Nhịp 20 cả bảy dây cùng bật, đàn vỡ thành mưa.
  - Kết: mưa chảy ngược về người đàn thành nhịp hồi máu. Bị ngắt thì đàn sụp ngay, vẫn có nhịp hồi.
- **Khối:** dùng lại `Water`, `WaterCrown`, `Splash`, `Drop`, dây của Q, lưới `Guqin` của D. Mới: `WaterGuqin`.
- **`D:\VFX`:** `src/shared/celestia/cues.js` (`harp`: khung cong và 13 dây), `src/blocks/tidalCrest.js` (mặt nước, bọt), `src/blocks/elements/waterSplash.js` (cột nước trúng).

### X · Bích Hải Tuyệt Âm Công (`_14`, mật tịch, JASS `zFA`, `zFC`, `vnxf`)

- **Tác dụng:** 3 đợt sóng, mỗi đợt 1000 % nội công hệ Thủy, đẩy lùi 3,13 m (trừ Thủ Lĩnh). 8 %: ×2 và chậm 2 s. Cao cấp: mục tiêu chịu thêm sát thương nội công 5 s.
- **Vùng và nhịp:** đường dài 15,63 m, rộng 7,81 m, bay 10 m/s; ba đợt cách nhau 0,3125 s, đợt đầu ở 0,34 s.
- **Giữ:** bọt nước tung và cụm sóng bạc đầu (`nmtg_x`, `nmtg_x2`). Bỏ đĩa trắng loá.
- **Hình mới:** gồng: nước rút về chân người đàn. Bay: ba **bức sóng dựng, cuộn đầu**, cao lần lượt khoảng 1,4, 1,8 và 2,3 m, rộng đúng 7,81 m, dây tơ sáng chạy dọc đầu sóng. Trúng: sóng vỡ quanh từng người, bọt tung theo hướng đẩy. Tàn: nước rút, bọt đọng.
- **Khối:** dùng lại shader `Water`, `WaterCrown`, `Drop`. Mới: `BreakerWave` (dùng lại được cho Thúy Yên).
- **`D:\VFX`:** `src/shared/current/breakers.js` (kiểu 7: đầu sóng cuộn), `src/shared/current/spindrift.js` (bọt bay).

## Buff lên bản thân

| Buff | Nguồn | Khi còn hiệu lực | Lúc phát huy | Khi hết |
|---|---|---|---|---|
| `buff_nmd_o_da_de` | F, hết cùng khúc | Vài lông quạ quay chậm thành lớp áo mỏng quanh vai | Bị đánh: lông xoè phía bị đánh | Lông rơi |
| `buff_nmd_thien_am` | G, 12 s, hết cùng khúc | Màng nước mỏng ôm sát thân, vẫn thấy rõ người | Bị đánh: mặt nước gợn tại chỗ | Tan vào nhịp hồi máu |

Nguồn cho G: `src/blocks/barriers/waterBarrier.js`, chỉ lấy vân nước, bỏ vòm lớn. Phải kiểm tra buff giảm sát thương có gửi tín hiệu lúc phát huy hay không; nếu không thì bỏ pha này.

## Debuff lên kẻ địch

Mỗi dấu một chỗ trên thân để đọc được cùng lúc.

| Debuff | Nguồn | Tác dụng | Hình |
|---|---|---|---|
| `seal_nmd_tinh_da_tu`, `..._proc` | E | phong bế 2 s, 4 s | **Miệng, cổ tay:** tơ buộc chặt; bản 4 s có thêm sương đóng bạc |
| `debuff_nmd_tinh_da_tu` | E | giảm 20 % lực đánh, 7,5 s | **Vai, tay:** tơ kéo trĩu, giọt sương nhỏ xuống |
| `confuse_nmd_duong_quan`, `..._proc` | R | hỗn loạn 2 s, 4 s | **Quanh đầu:** cánh đào xoáy ngược; bản 4 s thêm lá liễu |
| `debuff_nmd_duong_quan` | R | giảm 9 % phòng thủ, 7,5 s | **Ngực:** cánh đào bám, thỉnh thoảng bong một cánh |
| `debuff_nmd_o_da_de` | F | giảm 9 % tốc chạy, tốc đánh, 7,5 s | **Lưng, chân:** lông quạ bám |
| `root_nmd_o_da_de_proc` | F phát động | định thân 4 s | Ba con quạ lượn, tơ ghim cổ chân |
| `stun_nmd_me_tam` | T | choáng 2 s | Dải hương quanh trán, giữ sao choáng chung |
| Choáng khi phát động (D 2 s, T 3 s) | D, T | choáng | Hình choáng chung của game, vì mọi phái dùng |
| Độc 5 nhịp của D (không phải buff) | D | 200 % mỗi giây, 5 s | **Sườn:** hai sợi dây đàn đứt cắm trên người, rung đúng mỗi nhịp |
| `slow_nmd_thien_am` | G, chỉ khi có mật tịch | chậm 1 s | Nước níu cổ chân |
| `slow_nmd_kinh_dao` | X phát động | chậm 2 s | Như trên, thêm bọt |
| `debuff_cc_nga_my_tg_14` | X cao cấp | chịu thêm sát thương nội công, 5 s | Vết nước lan trên ngực |

Dùng lại `BodyPreset.Wrap`, `SilkBindPreset`, `MothPowderPreset`. Chậm của G và X dùng chung một preset.
E, R, F chồng nhau được, nên quái có thể mang ba dấu dài cộng hai khống chế: đây là cảnh thử bắt buộc.

## Phần kỹ thuật

1. **Phòng thử phát nhịp đàn:** gọi `Pulse`, `StrikeZone` và phóng đạn Q theo nhịp thật. Thêm tham số `song-cut=<giây>`, `reduce=<%>`, `proc-song`, và cọc sát trong, sát ngoài mép.
2. **Lớp nền `SongPreset`:** một hình sống suốt khúc, nhận nhịp, nạn nhân và lệnh ngắt. Hiện `channelPoint` không được theo dõi để nhận `Strike`, còn mỗi nhịp lại sinh một hình mới.
3. **Client cần thêm dữ liệu để vẽ đúng.** Đề xuất thêm trường tuỳ chọn, giá trị mặc định giữ tương thích, không đụng công thức:
   - lúc bắt đầu khúc: khoảng nhịp và bán kính đã tính mật tịch;
   - lúc trúng: đòn này có phát động hay không.
   Có test Core cho giá trị gửi đi. Không duyệt thì hình dùng số gốc: sai mép khi có mật tịch và không có bản "phát động".
4. **Khối mới:** `StringShaders` (dây rung, làm trước vì mọi khúc dùng), `Guqin`, `Petal`, `Feather`, `Crow`, `BreakerWave`. File dự kiến: `SongPreset.cs`, `StringMeshes.cs`, `SongCastPresets.cs`, `SongZonePresets.cs`, `WaterGuqinPreset.cs`, `SongBodyPresets.cs`; giữ mỗi file dưới khoảng 400 dòng.
5. **Gắn hình:** `steps`, `adds`, `buffs` trong `vfx-custom/overrides.json`. Không dùng `models` cho `NMK_buff1` và `VoidWalkerMissile` vì nơi khác cũng có thể dùng.
6. Ghi nguồn Eteru (Apache-2.0) trong chú thích code. Chuyển công thức và nhịp, không chép nguyên file. Mới đọc kỹ phần liên quan của `cues.js`, `breakers.js`, `wings.js`, `tidalCrest.js`; các file khác mới xem phần đầu.

## Thứ tự làm

| # | Việc | Xong khi |
|---|---|---|
| 0 | Mốc trước khi sửa: `castall-smoke`, FPS Cao và Thấp, phòng thử phát nhịp, chụp lại đủ 9 chiêu có nhịp | Có số và ảnh gốc của từng chiêu |
| 1 | **Mẫu để duyệt:** Q (dây, lưỡi nước) và G (cổ cầm nước) | Bạn xem ảnh cạnh Côn Lôn và đồng ý |
| 2 | X và D | Bề rộng đúng 7,81 m và 5,63 m; cuối đường bay của D có hình |
| 3 | W và T | Đòn đúng từng người, đúng nhịp |
| 4 | E, R, F cùng debuff của chúng | Ba dấu dài và hai khống chế trên một quái vẫn đọc được |
| 5 | Buff F, G; các debuff còn lại | Mất buff là hình tắt |
| 6 | So cạnh Côn Lôn, sửa chỗ yếu, kiểm tra toàn bộ, bổ sung cẩm nang | Đạt mọi tiêu chí |

Mẫu gồm G vì đó là chiêu quyết định đạt hay không, và Q vì mọi khúc dùng lại phần dây.

## Tiêu chí nghiệm thu

- Mỗi chiêu có ảnh trước và sau ở ba thời điểm: lấy đà, trúng, tan.
- Ảnh đặt cạnh Côn Lôn Thiên Sư, cùng góc máy: G so với `thunder_nova_cloud`, X và D so với `lightning_orb_missile`, W và T so với `lightning_strike_heavy`. Chấm số lớp, khối, ánh sáng, lúc trúng; chiêu nào kém thì làm lại.
- Không còn vòng tròn hay ấn phẳng, không còn tím hoặc hồng neon.
- Mép hình khớp vùng trúng, kiểm bằng cọc ngay trong và ngay ngoài mép, ở bán kính gốc và khi có mật tịch.
- Đòn hiện trên đúng người trúng, cùng khung hình với số sát thương, ở nhịp gốc và nhịp nhanh nhất.
- Ngắt khúc giữa chừng: hình tắt trong 0,3 s, không có nhịp thừa.
- G: thấy rõ mặt nhân vật và cây đàn suốt 12 s; đếm đủ 20 lần gảy khớp 20 nhịp sát thương.

### Kiểm tra

- `dotnet build game/VLKT.csproj -v q`: 0 lỗi.
- `dotnet test game/Core.Tests`: toàn bộ đạt.
- `castall-smoke sects=nga_my:tuc_gia`: không lỗi shader, không kém mốc ở bước 0; `hits` bằng số nhịp nhân số hình nộm trong vùng, trừ đòn bị né và giới hạn 15 mục tiêu của T, G.
- FPS trên RTX 3060, chạy riêng, `bench=Q,W,E,R,F,T,G,X quality=High` rồi `Low`, thêm 10 quái mang đủ debuff. Mục tiêu: từ 120 FPS ở cả hai mức.
- Mức Thấp (không đèn động, 35 % hạt): vẫn nhận ra từng khúc và thấy đòn trên từng người.

## Rủi ro

- **Dây tơ mảnh, khó thấy trên nền sáng từ camera cao.** Dây dày hơn thật, có viền tối, chỉ sáng ở chỗ rung. Q làm trước để kiểm chứng.
- **Bốn khúc W, R, F, T dễ giống nhau** vì cùng khung "gảy rồi lan". Mỗi khúc một vật riêng (trăng, đào, quạ, hương) và cách lan khác nhau.
- **Cây đàn của G che trận đấu.** Bán trong suốt, đứng sau lưng, mờ thêm khi camera nhìn xuyên qua.
- **Nhịp nhanh chồng sáng:** Q tới 44 nhịp, gần 3 nhịp mỗi giây. Giới hạn số dư âm cùng lúc, không rung camera cho Q.
- **Nước thành băng hoặc nhựa** nếu quá đặc: lỗi đã gặp ở trận Thủy. Dùng lại thông số đã chỉnh.
- **Quạ thành đốm đen:** ít con, to hơn thật, có viền bạc.
- **Đụng phase 7 của kế hoạch buff:** phase đó làm nhánh Phật Gia, dùng chung `NMK_*`. Kế hoạch này chỉ thay theo `steps`.

## Lệch giữa mô tả, JASS và game (chỉ ghi nhận, không sửa ở đây)

| Chiêu | Lệch | Hình theo |
|---|---|---|
| E | Mô tả: giảm 20 % lực đánh. JASS `jMvv` kiểm tra dấu trên **người đàn** thay vì mục tiêu, nên debuff cộng dồn mỗi nhịp. Game không cộng dồn | Game |
| E | JASS: mật tịch cao cấp nới bán kính, mật tịch thường gây sát thương lúc khúc dứt. Danh sách `matTich` của `_06` trong `skills.json` không có hai phần này | Game |
| W | Mô tả và JASS: phát động làm mất 10 % nội lực (JASS chỉ áp lên đơn vị anh hùng). Phần phát động trong dữ liệu game chỉ có ×1,5 | Game |
| G | Mô tả: +50 % với kẻ địch không phải Thủ Lĩnh. JASS và game còn loại cả người chơi | Game |
| D | Tỉ lệ phát động theo cấp ô 8 (Phúc Thủy), không theo cấp chiêu. JASS và game giống nhau, mô tả không nói | Không ảnh hưởng hình |
| D, G | Thiếu hai bước hình đã nêu ở phần hiện trạng | Bù bằng hình mới |
| E, R, F | Debuff kéo dài 7,5 s, mô tả không ghi | JASS và game |

## Quyết định đã chốt (22/12/2026)

1. Bị động: không làm hình, áp dụng cho mọi phái.
2. Dây tơ và nước, mỗi khúc một vật riêng; E bỏ nốt nhạc; thêm trường mạng chỉ để vẽ; duyệt mẫu Q và G trước.
3. Chỗ lệch JASS của E và W: sửa luôn (đã sửa, test `NgaMyDanJassParityTests`).

## Hình đã làm (thay cho phần "Hình mới" ở trên)

Người dùng đổi hướng trong lúc làm: bỏ hẳn dây tơ, không vẽ vật thật mà vẽ hiệu ứng, mỗi chiêu dùng cách hợp với nó nhất, và bỏ cây đàn nước cùng các dòng nước rơi của G.

| Chiêu | Preset | Hình |
|---|---|---|
| Q | `water_draw`, `water_blade`, `water_cut` | Lưỡi nước cong rộng đúng luồng; phát động thì toả sáu lưỡi |
| W | `moon_song` | Trăng bị bóng đen nuốt dần, bầy trăng khuyết bay ra, hai nhát đen viền bạc, máu bay về trăng |
| E | `dew_song` | Sương đêm thấp, bọt sương, ba lớp gợn nước |
| R | `petal_song` | Bão cánh đào và ba lớp gió |
| F | `raven_song` | Khói đêm, sáu đôi cánh lông vũ bay ra, một đôi ập xuống từng người trúng |
| T | `scent_song` | Năm dải hương mở ra như chong chóng, cánh hoa rải theo |
| G | `heaven_sound` | Cầu khí xoay quanh người đàn, mỗi nhịp nổ một vòm sóng âm tới mép; hồn bật khỏi xác rồi bị trấn lại |
| D | `wing_wheel`, `jade_cut`, `jade_wound` | Bánh xe cánh hạc bằng khí ngọc |
| X | `tide_wave`, `tide_cut` | Ba đợt triều dựng |

Buff và debuff: `raven_cloak`, `water_film`, `dew_seal`, `dew_seal_frost`, `dew_weigh`, `petal_daze`, `petal_daze_long`, `petal_shed`, `raven_drag`, `raven_bind`, `scent_daze`, `tide_ankles`, `tide_mark`.

Ảnh: `plans/reports/vfx-nga-my/`.

## Kết quả kiểm tra

- Test Core 2275/2275. `castall-smoke` Tục Gia 10/10, không thiếu model.
- FPS có 15 nạn nhân mỗi nhịp, Cao / Thấp: nền trống 796 / 993, W 738 / 1015, E 658 / 863, R 742 / 987, F 706 / 943, T 678 / 905, G 645 / 843.
- G cùng 10 quái mang sáu debuff: 474 / 504.
- D, X và đạn của Q bay một lần nên lệnh đo FPS không sinh ra chúng; chưa có số.
- Mạng chỉ thêm bán kính thật (`ChannelEventDto.Radius`). Khoảng nhịp đo từ nhịp thật.
- Chưa xem trên địa hình thật và với hai người chơi.

## Phát hiện ngoài phạm vi

`YeuQuyetData.cs` còn 16 dòng của phái khác có giá trị 0 vì bước trích xuất không đọc được số dạng hex trong JASS. Hai dòng của Nga My Đàn đã sửa tay.

## Chưa kiểm chứng

- Ảnh gốc chụp trong phòng thử chưa có nhịp đàn, nên model nhịp được chụp rời.
- Số nhịp ở cấp 10 là tính theo công thức, chưa đo trong game.
