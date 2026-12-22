# Phase 7: Visual từng chiêu — Nga My, Thúy Yên, Ngũ Độc

## Phạm vi
Thiết kế theo `docs/specs/vfx-buff-chu-dong.md` mục 2.6, 2.8, 2.9: 9 chiêu Nga My, 8 Thúy Yên, 8 Ngũ Độc (25 chiêu). Model gốc cần nâng cấp: `NMK_buffcast11`, `NMK_aura2`, `NMK_buffcast4`, `NMK_buff7`, `NMK_buffcast2`, `NMK_buffcast8`, `NMK_cast1`, `NMK_buffcast5`, `NMK_buff2`, `NMK_buffcast10` (dùng chung hai chiêu → `steps`), `NMK_VanTuongThanCong3`.

> Bốn chiêu buff của Ngũ Độc Cổ Sư (Hương Cổ, Yêu Cổ, Huyễn Cổ, Linh Cổ) đã làm trong [kế hoạch Ngũ Độc Cổ Sư](../261222-1105-ngu-doc-co-su-vfx/plan.md), không làm lại ở đây.

## Cách làm
Như phase 5.

## Riêng nhóm này
- Nga My nhiều hào quang cho đồng đội (r 4,7 – 7,8): kiểm tra bản nhẹ trên đồng đội (mục 1.4 của đặc tả) và giới hạn hào quang tổng khi cả nhóm 4–5 người cùng có 3–4 buff.
- Phật Quang Phổ Chiếu là buff bật/tắt tiêu nội lực: tàn ngay khi tắt hoặc cạn nội lực.
- Ngũ Độc: bốn chiêu tà chú (Âm Tà Hấp Hồn Khí, Thôi Thi Tà Khí, Tà Độc Công, Thi Liệt Ma Công) vẽ trên cương thi hoặc sợi nối người–cương thi; cần tìm id thực thể cương thi của người tung.
- Yêu Cổ dùng `Stacks` (phase 4); Linh Cổ có pha gồng 1,5 s.
- Phong Hoa Thiên Diệp và Túy Mộng Ngâm là hào quang/vùng lên kẻ địch: chỉ đổi hạt của hình debuff hiện có, không thêm hào quang mới trên quái.

## Kiểm chứng
- `castall-smoke sects=nga_my`, `thuy_yen` (gồm `_ln`), `ngu_doc` (gồm `_cs`).
- Nhóm coop 2 người: người nhận buff thấy bản nhẹ trên mình và người kia.
