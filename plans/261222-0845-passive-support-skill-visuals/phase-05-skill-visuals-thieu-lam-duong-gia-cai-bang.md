# Phase 5: Visual từng chiêu — Thiếu Lâm, Dương Gia, Cái Bang

## Phạm vi
Thiết kế theo `docs/specs/vfx-buff-chu-dong.md` mục 2.1–2.3: 6 chiêu Thiếu Lâm, 5 Dương Gia, 7 Cái Bang (18 chiêu). Model gốc cần nâng cấp: `TLTG_kimchungbuff4`, `TLTT_votuongbuff`, `TLTT_buffmattich`, `TLVT_thatbaothanchieu`, `TLVT_mattichbuff3`, `TLVT_longtrao`, `DGT_xaoquyetchien`, `DGT_chiendinhcast`, `DGT_tranquanbuff`.

## Cách làm mỗi chiêu
1. Chụp tham chiếu model gốc (nếu có) trong game: lúc tung và lúc giữ buff, lưu `plans/reports/support-buff-visuals/before/<skill_id>.png`.
2. Dựng preset native riêng của chiêu từ các khối chung của phase 2–3 (ấn, viền, vỏ, vật sau lưng, vệt tay, quỹ đạo, vòng phạm vi). Đặt tên preset theo hình, không theo id chiêu (ví dụ `golden_bell_shell`, `bodhi_leaf_orbit`, `dragon_claw_hands`), để chiêu khác dùng lại được.
3. Gắn:
   - Có model gốc chỉ chiêu này dùng → thêm vào `vfx-custom/overrides.json` mục `models`.
   - Model dùng chung → mục `steps`.
   - Không có model → bảng chọn preset theo dữ liệu của chiêu (trường `Vfx` mới, ví dụ `buffPreset`/`castPreset` trong overrides của chiêu qua `saveDefinition`, không sửa tay `skills.json`).
4. Nối nhịp kích hoạt với sự kiện của phase 4 (phản đòn Kim Chung Tráo, đòn thứ hai Thông Tý Quyền, xoá khống chế Nê Thu Công...).
5. Chụp sau, cùng góc: `.../after/<skill_id>.png`.

## Kiểm chứng
- `castall-smoke sects=thieu_lam`, `duong_gia`, `cai_bang` (cả các nhánh `_tt`, `_vt`, `_ty`, `_ck`).
- Mỗi chiêu: đúng bốn pha (tụ khí, thành hình, duy trì, tàn) và nhịp kích hoạt đã ghi trong đặc tả.
- Bật cùng lúc 3–4 buff của một môn phái: hình gộp vẫn đọc được từng buff, không che mặt và vũ khí.

## Lưu ý
- Chiêu có thời lượng rất dài (Kim Chung Tráo 86400 s, Thất Bảo 1e9 s) không có pha "tàn" theo giờ; chỉ tàn khi buff bị gỡ.
- Thâu Long Chuyển Phụng hiển thị theo buff học được: cần biết buff nào được thêm (sự kiện buff có sẵn).
