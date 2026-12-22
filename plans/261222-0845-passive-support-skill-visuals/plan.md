# Nâng cấp visual buff chủ động (kỹ năng hỗ trợ)

Trạng thái: **Đang làm** (phase 1, 4 xong 22/12/2026) · Nhánh: `master` · Tạo: 22/12/2026
Đặc tả hình từng chiêu: [`docs/specs/vfx-buff-chu-dong.md`](../../docs/specs/vfx-buff-chu-dong.md) (mục 1.6 ghi nguồn tham khảo VFX: Riot/League VFX style guide, VFX Apprentice, 80.lv, tài liệu Godot 4.7, Godot Shaders)

## Mục tiêu
- 57 chiêu buff chủ động của 10 môn phái, mỗi chiêu một hình riêng hợp với **tên và công dụng** (Kim Chung Tráo là chuông vàng úp thân, Bắc Đẩu Thất Tinh Trận là bảy sao hình gáo, Huyễn Cổ là kén tơ...).
- **Nâng cấp cả model gốc**: dựng lại bằng preset native, giữ ý hình và nhịp của model gốc, thêm các lớp mới. Có đường lui về model gốc.
- Màu: ngũ hành môn phái cho tông nền, loại buff cho hạt và chi tiết.
- Cảm giác chân thực, không rối mắt, vẫn rõ ràng: bốn pha tụ khí → thành hình → duy trì → tàn, nhịp kích hoạt đúng lúc (phản đòn, chặn đòn, giải trừ).
- Không đổi số liệu, không đổi luật chiến đấu. Không gồm kỹ năng bị động.

## Hiện trạng (đã khảo sát)
- `SelfBuff` (11 + 11 Ngũ Độc/Thúy Yên): không có hình khi tung; trên người là hào quang chung của `BuffFeedback`.
- 27 chiêu có model gốc (29 model): model WC3 cũ, không theo màu môn phái, không có nhịp kích hoạt.
- `AuraBuff` không model (10), `HealPulse`/`MultiWaveAoE`/`TranPhaiUltimate` hỗ trợ (7): hình chung hoặc vòng procedural.
- Hào quang chung `BuffMotifPreset`: màu theo loại buff, tối đa 3 vòng chồng nhau/người, không báo sắp hết.
- Đã có cơ chế thay model gốc bằng preset native: `vfx-custom/overrides.json` (`models`, `steps`) → `CustomVfxFactory` → `NativeVfxPresets` (đang dùng cho sét Côn Lôn).

## Nguyên tắc
- Hình native ghép từ các lớp dùng chung (ấn chân, viền thân, vỏ, vật sau lưng, vệt tay, quỹ đạo, vòng phạm vi). Preset đặt tên theo hình, không theo id chiêu.
- Chọn hình theo dữ liệu (override của model/bước/chiêu), không viết `if skillId == ...` trong code.
- Quy tắc màu và sự kiện kích hoạt nằm trong Core, có test khẳng định giá trị.
- Mọi hình đi qua `VfxQualityBudget`, có giới hạn số lượng; đồng đội nhận bản nhẹ 50 %.
- Model dùng chung nhiều chiêu thì override theo `steps`, không thay toàn cục.

## Các phase
| # | Phase | Phụ thuộc | Tệp |
|---|---|---|---|
| 1 | ✅ Quy tắc màu ngũ hành × loại buff (Core) | — | [phase-01](phase-01-core-buff-color-rule.md) |
| 2 | Khung nhịp tung chiêu và cơ chế thay model gốc | 1 | [phase-02](phase-02-support-cast-flourish.md) |
| 3 | Khung hào quang trên người (lớp dùng chung, gộp, viền thân) | 1 | [phase-03](phase-03-on-body-aura-upgrade.md) |
| 4 | ✅ Dữ liệu trình diễn và sự kiện kích hoạt (Core) | — | [phase-04](phase-04-presentation-data-and-proc-events.md) |
| 5 | Từng chiêu: Thiếu Lâm, Dương Gia, Cái Bang (18) | 2, 3, 4 | [phase-05](phase-05-skill-visuals-thieu-lam-duong-gia-cai-bang.md) |
| 6 | Từng chiêu: Côn Lôn, Minh Giáo, Võ Đang (14) | 2, 3, 4 | [phase-06](phase-06-skill-visuals-con-lon-minh-giao-vo-dang.md) |
| 7 | Từng chiêu: Nga My, Thúy Yên, Ngũ Độc (25) | 2, 3, 4 | [phase-07](phase-07-skill-visuals-nga-my-thuy-yen-ngu-doc.md) |
| 8 | Cài đặt, hiệu năng, kiểm chứng toàn bộ | 5, 6, 7 | [phase-08](phase-08-settings-perf-verification.md) |

Phase 1 và 4 làm song song (Core, khác tệp). Phase 2 và 3 song song. Phase 5–7 làm lần lượt vì cùng sửa `vfx-custom/overrides.json`; nên làm phase 5 trước để chốt cách làm rồi mới nhân ra.

## Tiêu chí nghiệm thu
- Cả 57 chiêu trong đặc tả có hình tung + hình trên người (hoặc trên cương thi/kẻ địch, theo đặc tả) đúng mô tả; các nhịp kích hoạt ghi trong đặc tả đều chạy.
- 29 model gốc (của 27 chiêu) đã được thay bằng preset native qua override; xoá override thì quay về model gốc.
- Có ảnh trước/sau cho từng chiêu trong `plans/reports/support-buff-visuals/`.
- Nhân vật có 4 buff vẫn nhìn rõ mặt, vũ khí và đọc được từng buff.
- Test Core mới (màu, sự kiện kích hoạt, `Stacks`, tham số override) đạt; toàn bộ `dotnet test game/Core.Tests` đạt; build `game/VLKT.csproj` đạt.
- Bãi quái đông + nhóm 4 người có buff: FPS ở chất lượng Thấp không tụt so với hiện tại (đo trước/sau).

## Rủi ro
- Viền thân dùng `MaterialOverlay`, đụng `EliteLook` và `selection_outline.gdshader`: cần `ActorOverlayStack` (phase 3).
- Khối lượng lớn (57 chiêu): làm theo lô môn phái, mỗi lô có ảnh duyệt trước khi sang lô sau.
- Nhóm đông nhiều hào quang đồng đội (Nga My): giữ giới hạn tổng và bản nhẹ cho đồng đội.
- Sự kiện kích hoạt tăng lưu lượng coop: gộp theo nhịp 0,1 s.

## Quyết định đã chốt (22/12/2026)
- Chỉ nâng cấp buff chủ động; không làm kỹ năng bị động.
- Màu theo cả ngũ hành và loại buff; cảm giác chân thực, gọn mắt, vẫn rõ.
- Nâng cấp cả model gốc; mỗi chiêu thiết kế riêng theo tên và công dụng.

## Câu hỏi chưa giải quyết
1. Dương Gia: dữ liệu ghi ngũ hành Hỏa (đỏ cam), bảng màu cũ ghi Kim. Đặc tả đang theo dữ liệu (Hỏa).
2. Ngoại lệ màu theo tên chiêu: Ngưng Bích Hỏa dùng lửa xanh bích; Quang Minh Ngũ Hành Trận và Phụ Kỳ Lệnh dùng năm màu ngũ hành. Cần xác nhận.
