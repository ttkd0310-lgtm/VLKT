# Phase 3: Khung hào quang trên người (lớp dùng chung)

## Bối cảnh
`BuffFeedback.RefreshAuras` dựng tối đa 3 `BuffMotifPreset` (aura) riêng lẻ trên nhân vật mình, 2 trên người khác. Mỗi preset là ấn chân + hạt; nhiều buff thì nhiều vòng chồng nhau. Không bám vào thân model, không báo sắp hết. `EliteLook` đã dùng `MeshInstance3D.MaterialOverlay` cho quái tinh anh.

## Yêu cầu
Phase này làm các lớp dùng chung theo `docs/specs/vfx-buff-chu-dong.md` mục 1.3 (ấn chân, viền thân, vỏ/vật thể, vật sau lưng, vệt tay/vũ khí, quỹ đạo, vòng phạm vi) và cơ chế gộp. Hình riêng từng chiêu ghép từ các lớp này ở phase 5–7. Buff chưa có thiết kế riêng vẫn dùng chữ ký chuyển động theo `BuffMotif` như bên dưới.

1. **Viền sáng trên thân** (`BuffRimOverlay`): shader fresnel rim + dải sáng chạy dọc từ chân lên đầu chậm, màu theo buff ưu tiên cao nhất (ngũ hành nếu có `Element`). Gắn qua `MaterialOverlay`; độ đậm thấp (alpha ~0,25–0,35) để không che áo giáp. Chỉ một lớp phủ mỗi người.
2. **Hào quang gộp** (`CompositeAuraPreset`): thay vì N preset, một preset nhận danh sách tối đa 4 buff; mỗi buff chỉ góp "lớp giữ khi gộp" ghi trong đặc tả:
   - Ấn chân chia cung theo số buff, mỗi cung một màu; ấn quay chậm.
   - Hạt: mỗi buff một "chữ ký chuyển động" lấy từ `BuffMotifPreset` hiện có (lửa bốc, vệt gió, đốm xanh, xoắn lam...) nhưng chia ngân sách hạt cho cả nhóm.
   - Debuff khống chế (Stun, Seal, Root...) vẫn tách riêng như hiện nay vì cần đọc ngay.
   - Màu theo `BuffColorRule` (phase 1): ấn và viền lấy tông ngũ hành, hạt lấy màu nhấn của loại buff. Hình dạng hạt theo bảng ở mục Ngôn ngữ hình ảnh trong `plan.md`.
   - Chân thực: hạt additive nhỏ và mềm, có quán tính; không dùng đèn thật cho hào quang kéo dài; độ sáng nhân hệ số theo `RegionAtmosphereProfile` (đêm sáng hơn, ngày dịu hơn).
   - Gọn mắt: phần đậm ở chân và viền ngoài; ngực và đầu chỉ hạt nhỏ; người khác cường độ ~50 %.
3. **Sắp hết**: còn ≤ 3 s thì ấn và viền "thở" chậm dần và mờ đi, còn ≤ 0,3 s thì tan thành hạt. Không nhấp nháy gắt.
4. **Làm mới buff**: loé nhỏ (nửa cỡ burst), không dựng lại hào quang.
5. Giữ `MaxAurasTotal`; mỗi người tính là 1 hào quang gộp. Ngân sách hạt theo `VfxQualityBudget` (Thấp: không viền, ít hạt).

## Tệp
- Thêm: `game/Presentation/Vfx/Native/CompositeAuraPreset.cs`, `game/Presentation/Vfx/Native/BuffRimOverlay.cs` (shader mã nguồn như `NativeVfxShaders.cs`).
- Thêm: `game/Presentation/ActorOverlayStack.cs` — một chỗ duy nhất gán/gỡ `MaterialOverlay` cho actor, xếp ưu tiên giữa Tinh Anh, buff, viền chọn. Sửa `EliteLook.cs` dùng nó.
- Sửa: `game/Presentation/BuffFeedback.cs` (chuyển từ "một Track một Aura" sang "một Person một CompositeAura"). Nếu tệp vượt ~300 dòng, tách phần dựng hình ra `BuffFeedbackVisuals.cs`.
- `BuffMotifPreset.cs` (413 dòng): tách phần chuyển động hạt theo kiểu hình thành hàm tĩnh dùng chung cho cả preset cũ (burst) và preset gộp.

## Bước
1. Đọc `EliteLook.cs` quanh dòng 91 và `selection_outline.gdshader` để biết ai đang dùng overlay/next_pass.
2. Làm `ActorOverlayStack`, chuyển `EliteLook` sang dùng, kiểm tra quái tinh anh vẫn đúng.
3. Làm `BuffRimOverlay`, rồi `CompositeAuraPreset`, rồi nối vào `BuffFeedback`.
4. Build, chạy game: tự buff 3–4 chiêu cùng lúc (Nga My có nhiều buff), so ảnh trước/sau; đứng gần quái tinh anh có debuff.

## Kiểm chứng
- Nhân vật có 4 buff: một ấn chia cung, một lớp viền, không chồng vòng.
- Quái tinh anh vẫn giữ hình Tinh Anh; debuff khống chế vẫn rõ.
- Tắt `ShowBuffAuras` thì không còn viền và hào quang, vẫn loé + tên lúc nhận.

## Rủi ro / rollback
Thay đổi luồng chính của `BuffFeedback`. Giữ preset cũ đến khi preset gộp ổn, đổi qua một cờ trong code để so sánh và rollback nhanh.

## Gắn theo xương
Vệt tay/vũ khí và vật sau lưng cần điểm gắn: dùng `HeroWeaponMounter` (đã tìm xương tay/vũ khí) và hướng nhân vật. Model không có xương phù hợp thì đặt theo chiều cao (`HeightOf`).

## Kỹ thuật theo tham khảo (đặc tả mục 1.6)
- Pha 3 thở chu kỳ 1,2–2 s; pha 4 tan theo nhiễu (dissolve / alpha erosion) với mép sáng cùng tông nền.
- Vỏ khí, ấn chân, khói dùng hạt mềm (`proximity_fade` hoặc độ sâu) để không cắt cứng vào đất và thân.
- Vỏ/vật thể duy trì: ưu tiên một lưới + vân trôi trong shader thay vì nhiều hạt (giảm vẽ chồng).
- Trần pha 3: vỏ 8–15 % alpha, viền thân ≤ 1/3 cường độ lúc thành hình, ≤ 12 hạt/buff (người chơi), ≤ 6 (đồng đội).
- Ánh sáng/lửa/sét cộng sáng; khói/sương/tơ/mây độc alpha thường.
- Dựng nhịp bằng khối xám trước (đúng thời điểm từng pha), duyệt nhịp rồi mới làm màu và vân.
