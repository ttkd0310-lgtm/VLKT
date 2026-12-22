# Phase 6: Visual từng chiêu — Côn Lôn, Minh Giáo, Võ Đang

## Phạm vi
Thiết kế theo `docs/specs/vfx-buff-chu-dong.md` mục 2.4, 2.5, 2.7: 3 chiêu Côn Lôn, 8 Minh Giáo, 3 Võ Đang (14 chiêu). Model gốc cần nâng cấp: `CLTS_nguphong`, `CLTS_effect1`, `CLTS_cuuthienphongloi`, `MGD_buffkimlo`, `VDK_caster3` (dùng chung → `steps`), `MGD_buff2`, `MGD_CanKhonDaiNaDi`, `MGB_nguhanhaura2`, `VDK_chanvuthattiet`.

## Cách làm
Như phase 5 (chụp trước → preset native theo hình → gắn override → nối kích hoạt → chụp sau).

## Riêng nhóm này
- Côn Lôn: xem lại `vfx-custom/overrides.json` mục `models` đang dùng `storm_aura` / `wind_aura` cho model nào; Cửu Thiên Phong Lôi dùng lại `storm_aura` với tham số cường độ theo trạng thái gồng, không tạo preset trùng.
- Tấn Ảnh Lệnh và Tàn Ảnh Quyết: giữ hiệu ứng ẩn thân hiện có, chỉ thêm hình lúc vào/ra ẩn thân và lúc vô địch.
- Quang Minh Ngũ Hành Trận và Phụ Kỳ Lệnh: ngoại lệ đa sắc (năm màu ngũ hành), theo đặc tả.
- Càn Khôn Đại Na Di: nhịp kích hoạt phản đòn dùng sự kiện `reflect` của phase 4.

## Kiểm chứng
- `castall-smoke sects=con_lon`, `minh_giao` (gồm nhánh `_tb`), `vo_dang` (gồm `_tg`).
- Hào quang đồng đội (Bắc Đẩu Thất Tinh Trận): vòng phạm vi mở đúng 7,8 m; đồng đội trong vùng có sao nhỏ trên đầu.
