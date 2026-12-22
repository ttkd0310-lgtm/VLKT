# Phase 8: Cài đặt, hiệu năng, kiểm chứng trong game

## Yêu cầu
- Cài đặt (`game/UI/UiSettings.cs`, lưu ở mục `ui`):
  - `ShowBuffAuras` (đã có): hào quang + viền.
  - Mới `ShowOtherPlayersAuras`: mức hào quang của người khác (Tắt / Nhẹ / Đầy đủ), mặc định Nhẹ.
- Ngân sách theo `VfxQualityBudget`: Thấp tắt viền, giảm hạt một nửa; Cao giữ đầy đủ.
- Coop: client dùng sự kiện buff từ host, cộng `Stacks` và sự kiện kích hoạt của phase 4.

## Kiểm chứng
1. `dotnet test game/Core.Tests` toàn bộ.
2. Build `game/VLKT.csproj -v q`.
3. `castall-smoke` cho cả 10 môn phái (gồm các nhánh); đủ ảnh trước/sau của 57 chiêu trong `plans/reports/support-buff-visuals/`, đối chiếu từng mục của `docs/specs/vfx-buff-chu-dong.md`.
4. Hiệu năng: bãi quái đông + 4 buff trên người, đo FPS ở Thấp và Cao trước/sau (ghi số).
5. Coop 2 máy (hoặc host + client cục bộ): người kia thấy nhịp tung, hào quang ở mức Nhẹ và nhịp kích hoạt (sự kiện phase 4).
6. Cập nhật `docs/content-inventory.md` mục VFX nếu có trạng thái liên quan.

## Kết thúc
Ghi kết quả ngắn vào `plan.md` mục "Kết quả" theo kiểu các plan trước.
