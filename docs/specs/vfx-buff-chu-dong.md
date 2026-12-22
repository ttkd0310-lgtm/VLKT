# Đặc tả visual buff chủ động (kỹ năng hỗ trợ)

> Trạng thái: **bản thiết kế, chờ duyệt** (22/12/2026). Kế hoạch thực hiện: `plans/261222-0845-passive-support-skill-visuals/plan.md`.
> Phạm vi: 57 chiêu chủ động có buff/hồi phục/giải trừ của 10 môn phái. Không gồm kỹ năng bị động.
> Số liệu (thời lượng, bán kính, tỉ lệ) lấy từ `game/Content/skills.json`; tài liệu này chỉ quyết định hình ảnh.

## 1. Quy ước chung

### 1.1 Màu
Ngũ hành của chiêu (`Vfx.Element`) cho **tông nền**: ấn dưới chân, viền sáng trên thân, cột sáng khi tung, vật thể chính (chuông, sen, mặt trời...). Loại buff (`BuffMotif`) cho **màu nhấn**: hạt và chi tiết nhỏ, pha 30–40 % về tông nền.

| Ngũ hành (`Element`) | Tông nền | Nhấn sáng | Môn phái dùng |
|---|---|---|---|
| Kim | vàng kim `#FFD15C` | trắng ngà `#FFF6D6` | Thiếu Lâm |
| Hoa (Hỏa) | cam lửa `#FF5400` | vàng rực `#FFBD00` | Cái Bang, Dương Gia, Minh Giáo, Thúy Yên (Vũ Tiên lửa) |
| Thuy (Thủy) | xanh băng `#4CC9F0` | trắng tuyết `#E0FBFC` | Nga My, Thúy Yên |
| Moc (Mộc) | xanh ngọc độc `#3CE66B` | tím độc `#9D4EDD` | Ngũ Độc |
| Tho (Thổ) | vàng đất `#E9C46A` | tím lôi `#8338EC` | Võ Đang |
| Phong | xanh ngọc gió `#7FE3C8` | trắng sương `#EFFFFA` | Côn Lôn (gió) |
| Loi | tím lôi `#8338EC` | lam điện `#7FB8FF` | Côn Lôn (sét) |

Ngoại lệ có chủ đích (ghi rõ trong từng chiêu): Quang Minh Ngũ Hành Trận và Phụ Kỳ Lệnh dùng đủ năm màu ngũ hành vì tên và công dụng là ngũ hành.
Ngoại lệ khai báo trong `vfx` của override chiêu, không gắn id trong code: `paletteBase` / `paletteHighlight` (hex, thay tông nền và màu sáng; màu nhấn pha 35 % về tông nền mới) và `fiveElements` (hạt chia năm cung quanh người theo vòng tương sinh Kim → Thủy → Mộc → Hỏa → Thổ). Ngưng Bích Hỏa: nền `1FD1BA`, sáng `B8FFF2`. Buff đang ép một ngũ hành cụ thể (Phụ Kỳ Lệnh sau khi theo trận kỳ) thì vẽ đúng hành đó thay cho năm màu; host gửi hành hiện tại trong sự kiện buff.

### 1.2 Bốn pha của một buff
1. **Tụ khí** (0–0,35 s, chỉ lúc tung): khí, vật thể hoặc hạt hút về người tung.
2. **Thành hình** (0,35–1,0 s): vật thể chính hiện rõ nhất, đèn thật (`OmniLight3D`) phập một nhịp, ấn đóng xuống chân.
3. **Duy trì** (suốt thời gian buff): chỉ giữ dạng nhẹ của vật thể chính + viền sáng, không đèn thật.
4. **Tàn** (3 s cuối): vật thể "thở" chậm, mờ dần, tan thành hạt cùng màu.

Thêm hai nhịp phụ khi công dụng có: **Kích hoạt** (proc, phản đòn, chặn đòn, giải trừ: loé 0,3–0,5 s đúng chỗ) và **Làm mới** (tung lại khi đang có buff: pha 2 ở nửa cường độ).

Nhịp và đường cong (theo mục 1.6):
- Không dùng đường tuyến tính. Pha 1 tăng nhanh (ease-in), đỉnh của pha 2 đạt trong **1/4 đầu** đời của nhịp tung, sau đó giảm mượt (ease-out).
- Pha 3 "thở" chậm hơn nhịp tim: chu kỳ **1,2–2 s** (dưới 60 nhịp/phút) để buff có cảm giác hiền, an toàn. Nhịp nhanh (trên 60 nhịp/phút) chỉ dành cho kích hoạt và cho hình đe doạ trên kẻ địch.
- Pha 3 có một vòng lặp nền đều và một vòng phụ ngẫu nhiên thưa (một tia sáng, một chiếc lá rơi) cách nhau 2–5 s, để không lặp máy móc.
- Pha 4 dùng tan theo nhiễu (dissolve / alpha erosion), không chỉ giảm alpha đều.

### 1.3 Lớp hình trên người (dùng chung)
| Lớp | Vị trí | Dùng cho |
|---|---|---|
| Ấn chân | phẳng dưới chân, bán kính ~0,32 × chiều cao | mọi buff (hình ấn đổi theo chiêu) |
| Viền thân | `MaterialOverlay` fresnel trên model | mọi buff (một lớp cho cả người) |
| Vỏ/vật thể | quanh thân, trong suốt 8–15 % | phòng thủ (chuông, kén, vỏ khí) |
| Vật thể sau lưng | sau gáy/lưng, gắn theo hướng nhân vật | Phật quang, mặt trời, đuôi hồ, chiến kỳ |
| Vệt tay/vũ khí | bám xương tay hoặc vũ khí (`HeroWeaponMounter`) | buff tấn công (móng rồng, lửa bích, mũi thương) |
| Quỹ đạo | vật nhỏ bay quanh thân | ngọc, lá, cánh sen, sao, bướm, cổ trùng |
| Vòng phạm vi | mặt đất, đúng bán kính hiệu lực | hào quang cho đồng đội (chỉ hiện lúc tung + khi người chơi tự mở) |

Nhiều buff cùng lúc: mỗi buff chỉ giữ **một** lớp đặc trưng nhất (cột "Lớp giữ khi gộp" trong bảng); ấn chân gộp thành một ấn chia cung, viền thân lấy màu buff ưu tiên cao nhất.

Thứ bậc sáng và độ đậm (theo mục 1.6):
- Mỗi buff có **một lớp chính** (vật thể chính hoặc viền thân) mang thông tin, các lớp còn lại là lớp phụ: tối hơn, mờ hơn, hình đơn giản hơn, chuyển động chậm hơn.
- Độ sáng thân hình nằm ở **dải giữa**. Đỉnh sáng (gần trắng) chỉ được dùng ở lõi của pha 2 và ở nhịp kích hoạt. Không dùng trắng tuyệt đối hay đen tuyệt đối.
- Pha 3: vỏ/vật thể trong suốt 8–15 %, viền thân cường độ phát sáng tối đa bằng 1/3 lúc thành hình, hạt tối đa ~12 hạt/buff trên người chơi chính, ~6 trên đồng đội.
- Mép trước của vật thể đang chuyển động (vệt tay, quỹ đạo) sáng và sắc nhất, phần đuôi tối dần.
- Màu nhấn giữ quy ước quen mắt của loại buff: hồi phục ngả xanh lục, phòng thủ ngả lam/vàng ấm, độc ngả lục tím. Màu bổ sung chỉ là chi tiết nhỏ, giảm độ bão hoà.
- Hình theo công dụng: phòng thủ là hình **bao kín** (chuông, kén, vỏ), tăng lực là hình **hướng lên/hướng ra** (lửa bốc, vệt tay), hào quang đồng đội là hình **bám đất** (ấn, vòng), tốc độ là hình **kéo dài theo hướng chạy**.
- Cỡ và độ đậm theo tầm vóc chiêu: chiêu tuyệt kỹ (Vạn Tướng Thần Công, Thâu Thiên Hoán Nhật, Càn Khôn Đại Na Di...) to và đậm hơn buff thường, để buff nhỏ không trông như tuyệt kỹ.

### 1.4 Đồng đội nhận buff
Đồng đội trong vùng nhận bản nhẹ: viền thân + một chi tiết nhỏ (ghi ở từng chiêu), cường độ 50 %. Không vẽ lại vật thể lớn của người tung.

### 1.5 Model gốc
Mọi model gốc (`castModel`, `buffModel`) đều được nâng cấp: dựng lại bằng preset native giữ đúng **ý hình, hướng và nhịp** của model gốc (chụp tham chiếu trước khi thay), thêm các lớp ở mục 1.3. Gắn qua `vfx-custom/overrides.json`:
- Model chỉ một chiêu dùng: khoá `models` (thay model ở mọi nơi).
- Model dùng chung nhiều chiêu (ví dụ `VDK_caster3`, `NMK_buffcast10`): khoá `steps` theo bước của chiêu, không thay toàn cục.
- Giữ được đường lui: xoá dòng override là quay về model gốc.

### 1.6 Tham khảo và kỹ thuật
Các quy ước ở mục 1.2–1.5 dựa trên các nguồn sau.

**Nguyên tắc thiết kế VFX game**
- Riot Games, bộ hướng dẫn VFX của League of Legends ([bài giới thiệu](https://riotgames.com/en/news/dev-clarity-in-league), [tóm tắt 10 nguyên tắc](https://www.vfxapprentice.com/blog/10-league-of-legends-vfx-design-tips)): mỗi hình có lớp chính và lớp phụ; độ sáng dải giữa, đỉnh sáng chỉ ở lúc va chạm; VFX được độ bão hoà cao nhất để nổi trên nền; độ đậm và cỡ theo tầm vóc chiêu; hình theo chức năng (hất tung có nét dọc, trói chân bám đất); hình kéo dài quá lâu gây rối và che bóng dáng nhân vật. → mục 1.3 "Thứ bậc sáng", 1.2.
- VFX Apprentice, [Timing in VFX](https://www.vfxapprentice.com/blog/the-soul-of-effects-what-is-timing-in-vfx): ba giai đoạn tụ – đỉnh – tàn; nhịp chậm hơn nhịp tim cho cảm giác an toàn (hồi phục dưới 60 nhịp/phút), nhanh hơn cho cảm giác tấn công; nên dựng nhịp bằng khối xám trước rồi mới làm màu. → mục 1.2.
- 80.lv, [VFX staples: shape, color and motion](https://80.lv/articles/vfx-staples-shape-color-and-motion/) (Nordeus): hình tồn tại lâu gồm năm phần (xuất hiện, vòng nền, vòng phụ ngẫu nhiên, phản ứng khi trúng đòn, kết thúc theo lệnh); hình kéo dài có ngân sách nhỏ hơn để nhiều cái cùng tồn tại; ưu tiên lưới + vân trôi thay vì nhiều hạt để giảm vẽ chồng. → mục 1.2, 1.3, phase 3 và 8.
- GDC Vault, [Attention Overload: Creating Readable VFX](https://gdcvault.com/play/1034360/Attention-Overload-Creating-Readable-VFX): game nhiều hiệu ứng cần thứ bậc chú ý rõ ràng. (Chỉ đọc phần mô tả công khai.)

**Kỹ thuật trong Godot 4**
- [Particle systems (3D), Godot 4.7](https://docs.godotengine.org/en/4.7/tutorials/3d/particles/index.html): `GPUParticles3D` cho hạt số lượng lớn; dùng cho hạt quỹ đạo và tàn.
- Viền thân: shader fresnel (tích vô hướng pháp tuyến – hướng nhìn, mũ `rim_power`) gắn qua `MaterialOverlay` ([tài liệu spatial shader](https://docs.godotengine.org/uk/4.4/_sources/tutorials/shaders/shader_reference/spatial_shader.rst.txt), [StandardMaterial3D](https://docs.godotengine.org/ko/4.x/tutorials/3d/standard_material_3d.html)). Cần `ActorOverlayStack` vì `EliteLook` cũng dùng `MaterialOverlay`.
- Hạt mềm: bật `proximity_fade` của vật liệu hoặc dùng độ sâu như [Soft Particles shader](https://godotshaders.com/shader/mesh-blend-alpha-blend-soft-particles-blend-between-water-and-ground/) để ấn chân, vỏ khí và khói không cắt cứng vào đất hay thân.
- Tan theo nhiễu cho pha 4: [Dissolve (Godot 4.x)](https://godotshaders.com/shader/dissolve-godot-4-x/), [Alpha Erosion](https://godotshaders.com/shader/alpha-erosion-visualshadernode-4-4/) (mép tan có viền sáng cùng màu tông nền).
- Pha trộn: ánh sáng, lửa, sét dùng cộng sáng (additive); khói, sương, kén tơ, mây độc dùng alpha thường, vì cộng sáng trên nền sáng sẽ bạc màu.
- Bộ native sẵn có của dự án học từ Eteru-ThreeJS-VFX (Apache-2.0): dãy ngẫu nhiên tất định theo seed, đường cong `smooth`, preset không trạng thái tính lại theo `t`. Giữ cách này cho mọi preset mới.

**Phong cách võ hiệp**: chỉ mượn nguyên tắc (vật thể mang nghĩa như chuông, sen, quẻ, sao; màu ngũ hành), không sao chép hình của game cụ thể nào.

## 2. Thiết kế từng chiêu

Mọi thiết kế dưới đây tuân theo nhịp, thứ bậc sáng, giới hạn hạt và cách pha trộn của mục 1.2, 1.3, 1.6; chỗ nào ghi "sáng", "rực" ở pha 3 nghĩa là sáng hơn các lớp phụ, không vượt trần sáng của pha 3.

Ký hiệu: **Tung** = pha 1–2. **Trên người** = pha 3. **Kích hoạt** = nhịp phụ. **Gộp** = lớp giữ khi có nhiều buff.

### 2.1 Thiếu Lâm — Kim

**Kim Chung Tráo** · `thieu_lam_04` · model gốc `TLTG_kimchungbuff4` · thủ, phản đòn cận chiến, tiêu nội lực mỗi giây
- Tung: một chuông đồng hư ảnh lớn rơi từ trên đầu, úp trùm thân; chạm đất ngân ba nhịp sóng vòng kim sắc lan ra, bụi vàng bốc nhẹ.
- Trên người: chuông vàng trong suốt (fresnel, ~10 %) với hoa văn khắc chảy chậm từ đỉnh xuống, miệng chuông là vòng ấn kim dưới chân.
- Kích hoạt: bị đánh cận chiến → mặt chuông gợn sóng đúng phía bị đánh, một tia kim bắn ngược về kẻ đánh. Nội lực cạn → chuông nứt sáng rồi vỡ thành mảnh vàng.
- Gộp: chuông. Đồng đội: không áp dụng.

**Vô Tướng Thần Công** · `thieu_lam_tt_09` · model gốc `TLTT_votuongbuff` · thủ, miễn chậm/điểm huyệt
- Tung: sau lưng hiện hư ảnh đôi tay kết ấn thiền rồi tan thành bụi vàng; vòng ấn Phạn văn mảnh đóng xuống chân.
- Trên người: vầng hào quang tròn mỏng sau gáy (đĩa sáng, không có mặt), viền thân kim nhạt. "Vô tướng" nên giữ rất tĩnh, không hạt bay.
- Kích hoạt: chặn được chậm hoặc điểm huyệt → vòng ấn ngang ngực sáng lên rồi tắt.
- Gộp: hào quang sau gáy.

**Vô Trần Bồ Đề Công** · `thieu_lam_tt_14` · model gốc `TLTT_buffmattich` · hồi máu mỗi giây, thủ, tốc chạy, miễn khống chế
- Tung: một vòng lá bồ đề vàng xoáy lên quanh thân rồi lắng lại; mọi bụi đất quanh chân bị thổi sạch ra ngoài (ý "vô trần").
- Trên người: sáu lá bồ đề kim bay quỹ đạo chậm ngang hông; mỗi giây hồi máu, một nhịp sáng ấm lan từ ngực ra viền thân.
- Kích hoạt: miễn một khống chế → các lá xếp thành vòng chắn ngang ngực trong 0,3 s.
- Gộp: lá bồ đề.

**Thất Bảo Thần Chiếu Tâm Pháp** · `thieu_lam_vt_02` · model gốc `TLVT_thatbaothanchieu` · tụ khí (tối đa 10 ô), tăng tốc đánh, hết khi cạn nội khí
- Tung: mỗi lần tung, một viên ngọc sáng bay từ tay vào quỹ đạo quanh thân.
- Trên người: bảy viên ngọc (thất bảo) quay quanh ngực, ngả kim nhưng mỗi viên một sắc nhẹ; số viên sáng theo số ô tụ khí (ô 8–10: cả vòng sáng đậm dần). Cần số tầng buff (xem mục 3).
- Kích hoạt: nội khí về 0 → ngọc rơi tắt từng viên.
- Gộp: vòng ngọc.

**Tiềm Long Túc Diệt Công** · `thieu_lam_vt_14` · model gốc `TLVT_mattichbuff3` · bạo kích, miễn khống chế khi gồng
- Tung: một rồng khí vàng mảnh trồi từ ấn dưới chân, cuộn quanh thân một vòng rồi ẩn ("tiềm long").
- Trên người: dải rồng mờ chỉ thấy vảy lấp lánh cuộn chậm quanh thân; khi đang gồng, rồng siết chặt và sáng rõ (báo đang miễn khống chế).
- Kích hoạt: mỗi đòn bạo kích → mắt rồng loé, vảy kim bắn tia.
- Gộp: dải rồng.

**Long Trảo Thủ** · `thieu_lam_vt_12` · model gốc `TLVT_longtrao` · tốc đánh, mỗi đòn thêm sát thương nội công
- Tung: khí vàng chảy từ vai xuống hai bàn tay, kết thành móng rồng hư ảnh năm vuốt.
- Trên người: hai bàn tay bọc móng rồng khí kim (bám xương tay), ánh kim chảy dọc cẳng tay.
- Kích hoạt: mỗi đòn đánh → ba vệt vuốt kim song song tại mục tiêu.
- Gộp: móng rồng.

### 2.2 Dương Gia — Hoa (Hỏa), đã chốt 22/12/2026

**Dương Gia Xảo Chiến Quyết** · `duong_gia_07` · model gốc `DGT_xaoquyetchien` · lùi né đòn, 3 s tăng 30 % công
- Tung: lùi về sau để lại một tàn ảnh đỏ và vệt bụi trượt dưới chân.
- Trên người (3 s): mũi thương rực đỏ cam, một ngọn lửa nhỏ bám đầu thương; viền thân đỏ mảnh.
- Kích hoạt: đòn kế tiếp → lửa ở mũi thương bung theo hướng đâm.
- Gộp: lửa mũi thương.

**Dương Gia Chiến Định Quyết** · `duong_gia_08` · model gốc `DGT_chiendinhcast` · thủ, giảm bị trạng thái xấu, "sừng sững như Thái Sơn"
- Tung: cắm thương xuống đất, sóng đất lan một vòng, hư ảnh dãy núi đá mờ sau lưng thoáng hiện rồi lắng.
- Trên người: ấn lục giác dày dưới chân màu đất nung pha đỏ, vài viên sỏi khí lơ lửng sát chân, rất tĩnh.
- Gộp: ấn lục giác.

**Dương Gia Anh Hùng Khí** · `duong_gia_10` · không model · hào quang đồng đội r 7,8, rút ngắn thời gian khống chế
- Tung: hư ảnh chiến kỳ đỏ cắm xuống cạnh người, cờ bung gió; vòng phạm vi mở đúng 7,8 m.
- Trên người: dải lụa đỏ như vạt chiến kỳ phấp phới sau lưng.
- Đồng đội: viền đỏ mảnh + một dải lụa ngắn trên vai.
- Kích hoạt: khi một khống chế bị rút ngắn → dải lụa giật mạnh một nhịp.
- Gộp: dải lụa.

**Trấn Quân Phi Long Thương** · `duong_gia_14` · model gốc `DGT_tranquanbuff` · 8 s tăng phòng, xoá giãn cách ba chiêu thương
- Tung: xoay thương trên đầu, một rồng lửa mảnh bay quanh rồi chui vào cán thương; ba tia sáng nhỏ bắn ra (ba chiêu được hồi).
- Trên người: giáp khí đỏ vàng phủ vai và ngực (vảy lục giác mờ), thương toả lửa dọc cán.
- Gộp: giáp vai.

**Dương Gia Huyễn Thần Quyết** · `duong_gia_ck_09` · không model · cung: né, chính xác, bạo kích
- Tung: hai bóng mờ lệch hai bên người rồi nhập vào thân ("huyễn thần"); một hồng tâm sáng thu nhỏ vào mắt.
- Trên người: khi di chuyển để lại tàn ảnh rất nhạt; mũi tên đang cầm có đầu sáng.
- Gộp: đầu mũi tên sáng.

### 2.3 Cái Bang — Hoa (Hỏa)

**Nê Thu Công** · `cai_bang_05` · không model · né tránh, mỗi 3 s có thể xoá chậm/choáng/điểm huyệt
- Tung: một lớp bóng ướt óng ánh chảy từ đầu xuống chân như da cá chạch.
- Trên người: viền thân dạng chất lỏng óng (gợn chảy chậm, ánh cam nhạt); hai con chạch khí trượt quanh chân.
- Kích hoạt: xoá khống chế → lớp bóng văng ra thành giọt.
- Gộp: viền lỏng.

**Thâu Long Chuyển Phụng** · `cai_bang_07` · không model · học trộm buff hỗ trợ của đồng đội (hoặc môn phái khác)
- Tung: một sợi khí từ đồng đội gần nhất bay về tay (không có đồng đội: từ một ấn ngẫu nhiên trên trời); rồng nhỏ và phượng nhỏ đổi chỗ cho nhau quanh người.
- Trên người: dùng hình của buff học được, thêm một vòng mảnh cam quanh ấn chân để biết là đồ "mượn".
- Gộp: theo buff học được.

**Khất Thiên Thảo Địa** · `cai_bang_08`, `cai_bang_ty_08` · không model · đứng yên hồi 11 % máu mỗi giây, miễn trạng thái
- Tung: một cột sáng mảnh từ trời rơi xuống người, đất dưới chân ửng hồng.
- Trên người: ánh sáng ấm bốc lên từ mặt đất dưới chân, cỏ khí xoáy nhẹ; mỗi giây hồi, một nhịp sáng dâng từ chân lên ngực. Di chuyển thì ánh dưới chân tắt (khớp điều kiện đứng yên).
- Gộp: ánh dưới chân.

**Thâu Thiên Hoán Nhật** · `cai_bang_12` · không model · 20 s hoá giải 72 % sát thương
- Tung: một vầng mặt trời đỏ hiện trên đầu, thu nhỏ lại và chìm vào ngực.
- Trên người: vầng nhật đỏ cam sau lưng xoay chậm (đĩa có tia), viền thân lửa đậm.
- Kích hoạt: bị đánh → tia lửa tán ra khỏi vỏ tại điểm trúng.
- Gộp: vầng nhật.

**Thông Tý Quyền** · `cai_bang_ty_05` · không model · Bá Vương Quyền đánh thêm đòn thứ hai
- Tung: một vệt lửa chạy từ vai trái qua lưng sang vai phải, nối hai cánh tay.
- Trên người: vệt lửa ấy giữ mờ trên lưng, hai nắm tay rực than hồng.
- Kích hoạt: đòn thứ hai → hư ảnh nắm đấm lửa thứ hai đánh trễ 0,1 s.
- Gộp: vệt lửa lưng.

**Túy Điệp** · `cai_bang_ty_12` · không model · mất máu càng nhiều công càng cao (tối đa 34 %)
- Tung: hơi rượu ấm bốc lên, vài con bướm lửa bay ra từ người.
- Trên người: bướm lửa bay lảo đảo quanh người; số bướm và độ sáng tăng theo % máu đã mất (2 → 7 con).
- Gộp: bướm lửa.

### 2.4 Côn Lôn — Phong / Loi

**Ngự Phong Quyết** · `con_lon_06` · model gốc `CLTS_nguphong` · tốc chạy, né tránh
- Tung: một lá bùa vàng cháy trong tay, tro hoá thành lốc gió.
- Trên người: ba dải gió xanh ngọc xoắn thấp quanh thân, một bùa giấy nhỏ bay theo; chạy thì dải gió kéo dài về sau.
- Gộp: dải gió.

**Huyền Phong Triền Ý Quyết** · `con_lon_12` · model gốc `CLTS_effect1` · giảm sát thương ngũ hành, kẻ tấn công bị choáng
- Tung: lốc gió sẫm cuộn từ chân lên kín người rồi lắng.
- Trên người: vỏ gió xanh sẫm xoáy dày quanh thân, bốn lá bùa quay chậm ngang ngực.
- Kích hoạt: kẻ địch bị choáng → một dải gió phóng ra quấn lấy kẻ đó.
- Gộp: vỏ gió.

**Cửu Thiên Phong Lôi Quyết** · `con_lon_14` · model gốc `CLTS_cuuthienphongloi` · tốc xuất chiêu +300 %, tăng nội công, miễn khống chế khi gồng (dùng tông Loi)
- Tung: bùa tế trời bốc lên, một tia sét tím đánh thẳng từ trời xuống người.
- Trên người: dùng lại `storm_aura` (ấn tổ ong, sét bò quanh thân) nhưng giảm cường độ khi không gồng; đang gồng thì sét dày hơn.
- Gộp: sét quanh thân.

### 2.5 Minh Giáo — Hoa (Hỏa)

**Kim Lô Hộ Thể** · `minh_giao_04` · model gốc `MGD_buffkimlo` · thủ, 30 % bị đánh thêm nộ khí
- Tung: miệng lò đồng hư ảnh nhô lên quanh chân, lửa thánh bùng một nhịp.
- Trên người: vòng lửa vàng đồng thấp quanh chân như miệng lò, than hồng lấp lánh bên trong.
- Kích hoạt: thêm nộ khí → một chùm than bắn lên.
- Gộp: miệng lò.

**Ngưng Bích Hỏa** · `minh_giao_06` · model gốc `VDK_caster3` (dùng chung) · có tỉ lệ hoá giải sát thương, miễn chậm
- Tung: ngọn lửa xanh bích ngưng tụ dọc lưỡi đao.
- Trên người: lửa xanh lam lục cháy lặng trên lưỡi đao và quanh cổ tay (ngoại lệ màu có chủ đích theo tên "bích hoả", vẫn giữ viền thân cam).
- Kích hoạt: hoá giải sát thương → lửa xanh dựng thành tấm khiên ngắn phía bị đánh.
- Gộp: lửa lưỡi đao. Override theo `steps` vì model dùng chung.

**Hồi Phong Trảm Nhật Công** · `minh_giao_14` · model gốc `MGD_buff2` · mỗi giây hồi nộ khí và máu
- Tung: một luồng gió lửa xoay ngược chém ngang qua vầng nhật nhỏ trên đầu.
- Trên người: vòng lửa xoay quanh thân như vòi hồi phong; mỗi giây hồi, vòng sáng lên một nhịp.
- Gộp: vòng lửa xoay.

**Càn Khôn Đại Na Di** · `minh_giao_13` · model gốc `MGD_CanKhonDaiNaDi` · trấn phái: sát thương nhận vào thành máu, phản đòn ×5
- Tung: bát quái âm dương đỏ vàng xoay lớn dưới chân, hai nửa tách rồi khép lại quanh người.
- Trên người: hai vòng càn khôn nghiêng giao nhau quanh thân (như con quay hồi chuyển), quay ngược chiều.
- Kích hoạt: bị đánh → đòn bị hút vào vòng (xoáy vào), rồi phun ngược về kẻ đánh thành tia đỏ.
- Gộp: hai vòng càn khôn.

**Tấn Ảnh Lệnh** · `minh_giao_tb_09` · không model · ẩn thân 20 s, tốc chạy, né
- Tung: lệnh bài lửa loé trong tay, người tan thành khói đen viền đỏ.
- Trên người: giữ hiệu ứng ẩn thân hiện có; không thêm hào quang (để ẩn thân đúng nghĩa).
- Kết thúc: hiện hình kèm khói đen viền đỏ tan ra.

**Càn Khôn Nghịch Chuyển** · `minh_giao_tb_12` · không model · đổi chỗ với mục tiêu / dịch chuyển
- Tung: hai bát quái nhỏ cùng lúc ở hai điểm, một sợi lửa nối, hai người đổi chỗ trong chớp sáng.

**Quang Minh Ngũ Hành Trận** · `minh_giao_tb_13` · model gốc `MGB_nguhanhaura2` (cast + buff) · trấn phái: miễn trạng thái xấu, thi triển tức thì, 5 trận kỳ
- Tung: trận đồ ngũ hành năm màu trải dưới chân, năm cột sáng mảnh đúng năm hướng (ngoại lệ đa sắc theo tên).
- Trên người: năm đốm ngũ hành quay quanh thân, ấn ngũ giác dưới chân.
- Gộp: năm đốm.

**Phụ Kỳ Lệnh** · `minh_giao_tb_14` · không model · đổi ngũ hành bản thân theo trận kỳ gần nhất
- Tung: sợi khí nối tới trận kỳ gần nhất, màu theo ngũ hành của trận kỳ đó.
- Trên người: viền thân và ấn chân đổi sang màu ngũ hành đang mang (ngoại lệ: không dùng tông Hỏa cố định). Cần biết ngũ hành hiện tại (xem mục 3).
- Gộp: viền màu ngũ hành.

### 2.6 Nga My — Thuy (Thủy)

**Phổ Tế Chúng Sinh** · `nga_my_03` · model gốc `NMK_buffcast11` · hồi máu cho bản thân và đồng đội r 4,7
- Tung: một đoá sen nước nở dưới chân, cánh sen lan tới đúng bán kính 4,7 m; giọt nước sáng bay lên.
- Đồng đội được hồi: một giọt sáng rơi xuống đầu, gợn sáng chảy xuống thân.

**Phật Quang Phổ Chiếu** · `nga_my_06` · model gốc `NMK_aura2` · hào quang bật/tắt r 7,8, tăng phòng, tiêu nội lực mỗi giây
- Tung: vầng Phật quang trắng xanh mở sau đầu, ánh sáng toả thành vòng mặt đất tới 7,8 m rồi mờ đi.
- Trên người: vầng Phật quang mảnh sau gáy; vòng mặt đất rất mờ có gợn nước (chỉ bản thân thấy rõ).
- Đồng đội trong vùng: viền xanh băng mỏng.
- Gộp: Phật quang.

**Liên Hoa Tâm Kinh** · `nga_my_07` · model gốc `NMK_buffcast4` (tung), `NMK_buff7` (buff) · tốc đánh, tốc thi triển, r 6,25
- Tung: sen xanh trắng nở trên đầu, cánh tách ra bay vòng xuống.
- Trên người: tám cánh sen nhỏ quay quanh hai cổ tay; khi di chuyển cánh sen kéo thành vệt ngắn theo hướng chạy (hình kéo dài = tốc độ, không dùng nhấp nháy nhanh).
- Đồng đội: hai cánh sen quanh cổ tay.
- Gộp: cánh sen cổ tay.

**Lưu Thủy Quyết** · `nga_my_08` · model gốc `NMK_buffcast2` (tung), `NMK_buffcast8` (buff) · tốc chạy cho bản thân và đồng đội
- Tung: dòng nước tuôn từ tay xuống đất rồi chảy vòng quanh chân.
- Trên người: dòng nước mảnh chảy quanh mắt cá như suối; khi chạy để lại vệt nước mờ tan sau 0,5 s.
- Đồng đội: vệt nước dưới chân khi chạy.
- Gộp: suối quanh chân.

**Thanh Âm Phạn Xướng** · `nga_my_09` · model gốc `NMK_cast1` · 34 % giải trạng thái xấu cho đồng đội, gây sát thương kẻ địch
- Tung: ba đợt sóng âm lan ra, mỗi đợt là một vòng chữ Phạn sáng xanh trắng, đúng nhịp đợt của chiêu.
- Đồng đội được giải: vòng sáng nhỏ quanh người vỡ tan cùng màu trạng thái vừa được giải.

**Bất Diệt Tâm Pháp** · `nga_my_10` · model gốc `NMK_buffcast5` (tung), `NMK_buff2` (buff) · tăng sinh lực tối đa 16 % cho cả nhóm
- Tung: ngọn đèn lưu ly nhỏ thắp lên trong tay, ánh sáng lan ra bán kính 4,7 m.
- Trên người: đèn lưu ly lơ lửng cạnh vai, ngọn lửa xanh trắng đứng yên không lay (ý "bất diệt").
- Đồng đội: ánh đèn nhỏ hơn trên vai.
- Gộp: đèn lưu ly.

**Phật Âm Chiến Ý** · `nga_my_11` · model gốc `NMK_buffcast10` (dùng chung) · khuếch đại sát thương cho nhóm
- Tung: một tiếng chuông mõ thành sóng vòng sáng, chữ Phạn bay lên.
- Trên người: vài chữ Phạn nhỏ bay chậm quanh vũ khí.
- Đồng đội: một chữ Phạn trên vũ khí.
- Gộp: chữ quanh vũ khí. Override theo `steps`.

**Đại Từ Đại Bi Chú** · `nga_my_12` · model gốc `NMK_buffcast10` (dùng chung) · hồi sinh đồng đội
- Tung: tại đồng đội, cột sáng sen hạ xuống, cánh sen khép lại quanh xác rồi nở ra khi hồi sinh; một bóng sáng nhập lại thân.
- Override theo `steps`.

**Vạn Tướng Thần Công** · `nga_my_13` · model gốc `NMK_VanTuongThanCong3` · trấn phái: hồi máu mỗi giây cho nhóm, triệt tiêu sát thương
- Tung: hư ảnh nghìn tay sau lưng xoè ra như quạt (nhiều cánh tay sáng mờ), trận sen lớn dưới chân.
- Trên người (7 s): các tay sáng thu dần về, sen dưới chân xoay chậm; mỗi giây hồi, sen sáng lên.
- Đồng đội: sen nhỏ dưới chân.
- Gộp: sen dưới chân.

### 2.7 Võ Đang — Tho (Thổ)

**Lục Khí Hóa Ngọc Công** · `vo_dang_tg_05` · không model · 30 % giải độc cho bản thân hoặc nhóm r 6,25
- Tung: sáu luồng khí từ sáu hướng hội tụ trước ngực thành viên ngọc vàng đất, ngọc vỡ thành bụi sáng.
- Đồng đội được giải độc: các hạt độc xanh bị hút ra khỏi người rồi tan.

**Tàn Ảnh Quyết** · `vo_dang_tg_08` · không model · ẩn thân 45 s; dùng Càn Khôn Quyết thì vô địch 6 s
- Tung: ba nét bút mực vẽ thành hình người rồi nhoè tan; người vào ẩn thân (giữ hiệu ứng ẩn thân hiện có).
- Kích hoạt: vô địch 6 s → viền mực vàng đậm quanh thân, nét bút chạy dọc viền.

**Bắc Đẩu Thất Tinh Trận** · `vo_dang_tg_11` · model gốc `VDK_chanvuthattiet` · hào quang tấn công cho nhóm r 7,8
- Tung: bảy ngôi sao rơi xuống đất thành hình gáo Bắc Đẩu, nối nhau bằng đường sáng, trận mở tới 7,8 m.
- Trên người: bảy sao nhỏ lơ lửng trên đầu theo hình gáo, xoay chậm theo hướng nhìn.
- Đồng đội: một sao nhỏ trên đầu.
- Gộp: thất tinh.

### 2.8 Thúy Yên

**Tiên Lư Hương** · `thuy_yen_ln_05` · Thuy · tăng nội công, miễn chậm
- Tung: một lư hương nhỏ hư ảnh trong tay, khói hương bốc lên.
- Trên người: khói hương xanh nhạt uốn lượn quanh thân thành nét mảnh, đầu hương đỏ nhỏ ở tay.
- Gộp: khói hương.

**Hoàn Thần Thuật** · `thuy_yen_ln_08` · Thuy · linh điêu chữa trị chủ nhân, giải độc, hồi 15 %
- Tung: linh điêu bay vòng trên đầu chủ nhân, lông vũ sáng rơi xuống; độc bị hút ra thành hạt xanh tan.

**Phong Hoa Thiên Diệp** · `thuy_yen_ln_14` · Thuy · hào quang làm chậm kẻ địch xung quanh
- Tung: nghìn cánh hoa bung ra quanh người tới hết bán kính vùng.
- Trên người: cánh hoa bay vòng rộng quanh người; kẻ địch trong vùng có vài cánh hoa bám chậm rơi (debuff dùng hình chậm hiện có, đổi hạt thành cánh hoa).
- Gộp: vòng cánh hoa.

**Cửu Vỹ Hoa Tiên Quyết** · `thuy_yen_ln_13` · Hoa · trấn phái: tăng nội công, giảm sát thương nhận, miễn trạng thái xấu
- Tung: tiếng tiêu thành sóng vòng, chín đuôi hồ ly lửa hư ảnh xoè ra sau lưng.
- Trên người: chín đuôi lửa mờ phe phẩy sau lưng, đầu đuôi sáng nhất.
- Gộp: chín đuôi.

**Thiên Hỏa Diễm Hương** · `thuy_yen_11` · Hoa · vũ đạo tăng công cho bản thân và đồng đội r 12,5
- Tung: dải lụa lửa xoay theo điệu múa, tàn hoa lửa toả tới 12,5 m.
- Trên người: hai dải lụa lửa quấn theo nhịp múa quanh người.
- Đồng đội: vài tàn lửa nhỏ bay quanh vai.
- Gộp: lụa lửa.

**Đạp Vân Xảo Bộ** · `thuy_yen_12` · Thuy · dịch chuyển chớp nhoáng, miễn sát thương và trạng thái xấu ngắn
- Tung: mây trắng nở ở điểm đi và điểm đến, vệt mây mảnh nối hai điểm.
- Trên người: lớp mây mỏng bao quanh thân trong thời gian miễn.

**Đoạn Vân Quyết** · `thuy_yen_06` · Thuy · ngưng múa, tăng tốc chạy 3 s
- Tung: mây dưới chân vỡ đôi, mảnh mây bay ra hai bên.
- Trên người (3 s): vệt gió trắng mảnh sau gót khi chạy.

**Túy Mộng Ngâm** · `thuy_yen_14` · Thuy · làm kẻ địch tê liệt, chịu thêm sát thương
- Tung: khói mộng hồng tím lan tròn tới bán kính chiêu, chậm và mềm.
- Kẻ địch: hình tê liệt hiện có, thêm một làn khói hồng mỏng trên đầu.

### 2.9 Ngũ Độc — Moc (Mộc)

**Hương Cổ** · `ngu_doc_cs_05` · tăng phòng, kẻ tấn công có thể bị tê liệt
- Tung: một hũ cổ mở, đàn cổ trùng có cánh màu vàng xanh bay ra, mùi hương thành làn khói nhạt.
- Trên người: vài cổ trùng có cánh bay chậm quanh thân, làn hương xanh nhạt.
- Kích hoạt: kẻ địch bị tê liệt → một con cổ lao tới cắn vào kẻ đó.
- Gộp: cổ trùng có cánh.

**Yêu Cổ** · `ngu_doc_cs_08` · triệt tiêu tối đa 15 lần trạng thái tiêu cực
- Tung: rết cổ đen tím bò từ tay lên vai rồi ẩn vào áo.
- Trên người: vài con cổ đen tím bò quanh ngực; số con hiện theo số lần còn lại (tối đa 5 con, mỗi con = 3 lần). Cần số lần còn lại (xem mục 3).
- Kích hoạt: triệt tiêu một trạng thái → một con cổ cắn nát hạt màu của trạng thái đó.
- Gộp: cổ bò.

**Huyễn Cổ** · `ngu_doc_cs_10` · 8 s vô địch, triệt tiêu 99 % sát thương và độc
- Tung: tơ cổ xanh tím quấn nhanh quanh người thành kén.
- Trên người: kén tơ bán trong suốt bao thân, hoa văn tơ ánh lên khi bị đánh.
- Tàn: kén rách từ đỉnh xuống, tơ rơi tan.
- Gộp: kén tơ.

**Linh Cổ** · `ngu_doc_cs_14` · gồng 1,5 s, tăng bốn tiềm năng cho bản thân hoặc một đồng đội
- Tung: khi gồng, một con cổ linh phát sáng xanh ngọc lớn dần trong tay; xong gồng nó bay tới mục tiêu và chui vào ngực.
- Trên người (mục tiêu): con cổ linh nhỏ đậu trên vai, cánh rung sáng.
- Gộp: cổ linh trên vai.

**Âm Tà Hấp Hồn Khí** · `ngu_doc_08` · hút linh khí từ cương thi thành máu mỗi giây
- Trên người: sợi hồn xanh lục mờ chảy từ cương thi về ngực người tung; mỗi giây một nhịp sáng chạy dọc sợi.

**Thôi Thi Tà Khí** · `ngu_doc_09` · tăng công cương thi 300 s
- Tung: sợi khí điều khiển xanh tím phóng từ tay tới cương thi.
- Trên cương thi: hai mắt sáng xanh lục, khí tà mỏng quanh tay.

**Tà Độc Công** · `ngu_doc_11` · cương thi mang khói độc gây độc sát xung quanh
- Trên cương thi: làn khói độc xanh tím quanh thân lan sát đất, bong bóng độc nổi lên.

**Thi Liệt Ma Công** · `ngu_doc_12` · cương thi tăng mạnh sát thương, phòng, tốc độ 30 s
- Tung: tà khí tím đỏ bùng từ tay tới cương thi.
- Trên cương thi: khí tím bùng quanh thân, mắt đỏ, vệt khí kéo dài khi chạy.

## 3. Dữ liệu trình diễn cần thêm
- Số tầng / số lần còn lại của buff (Thất Bảo Thần Chiếu, Yêu Cổ) và tỉ lệ máu (Túy Điệp): `SeenBuff` hiện chỉ có `Def` và `Remaining`.
- Ngũ hành hiện tại khi đổi theo trận kỳ (Phụ Kỳ Lệnh).
- Sự kiện kích hoạt để loé đúng lúc: phản đòn (Kim Chung Tráo, Càn Khôn Đại Na Di), hoá giải/chặn (Ngưng Bích Hỏa, Thâu Thiên Hoán Nhật), xoá/triệt tiêu khống chế (Nê Thu Công, Yêu Cổ, Vô Trần Bồ Đề Công), choáng/tê kẻ đánh (Huyền Phong Triền Ý, Hương Cổ), đòn thứ hai (Thông Tý Quyền). Dùng sự kiện có sẵn nếu có (hit, buff); thiếu thì thêm một sự kiện trình diễn chung, không gắn id chiêu.

## 4. Câu hỏi mở
1. Dương Gia: dữ liệu ghi `Element = Hoa` (đỏ cam) nhưng bảng màu cũ trong `vfx-rework-brief.md` xếp Dương Gia vào Kim. Tài liệu này theo dữ liệu (Hỏa).
2. Ngưng Bích Hỏa dùng lửa xanh bích và Phụ Kỳ Lệnh đổi màu theo trận kỳ: đây là ngoại lệ có chủ đích theo tên chiêu, cần xác nhận.
