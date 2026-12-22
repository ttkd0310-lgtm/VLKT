# Phase 4: Dữ liệu trình diễn và sự kiện kích hoạt

## Bối cảnh
Một số thiết kế trong `docs/specs/vfx-buff-chu-dong.md` (mục 3) cần dữ liệu mà phía hiển thị chưa có: `SeenBuff` chỉ có `Def` và `Remaining`; không có tín hiệu khi phản đòn, chặn đòn, triệt tiêu khống chế.

## Yêu cầu
- `SeenBuff` thêm `Stacks` (số tầng / số lần còn lại). Lấy từ trạng thái buff trong Core; client nhận qua `BuffEventDto` (thêm trường, giữ tương thích bản cũ: thiếu thì 0).
  - Dùng cho: Thất Bảo Thần Chiếu (ô tụ khí), Yêu Cổ (lần triệt tiêu còn lại).
- Túy Điệp dùng tỉ lệ máu hiện tại của người (đã có ở thanh máu), không cần dữ liệu mới.
- Phụ Kỳ Lệnh: ngũ hành hiện tại của người (tìm trường đang lưu trong Core khi đổi theo trận kỳ).
- Sự kiện trình diễn chung `BuffProc(entityId, buffId, kind, otherEntityId)` với `kind` thuộc: `reflect`, `negate`, `cleanse`, `attackerControlled`, `extraHit`. Phát tại chỗ Core đang xử lý các cơ chế này; không gắn id chiêu. Gộp gửi theo nhịp như sự kiện buff.
- Trước khi thêm, kiểm tra sự kiện hit/buff hiện có đã đủ suy ra chưa (ví dụ sát thương phản đòn có thể đã là một hit từ người bị đánh sang kẻ đánh).

## Tệp
- Sửa: `game/Core/CombatNetEvents.cs`, nơi khai báo `BuffEventDto`, `game/Presentation/BuffFeedback.cs` (`SeenBuff`).
- Sửa: các chỗ trong `game/Core/CombatWorld*.cs` xử lý phản đòn (`AttackedReflect*`), hoá giải (`DamageNegateChancePct`), triệt tiêu (`NegateControls`, `ControlCharges`), xoá khống chế theo nhịp (`CleanseControls`), choáng kẻ tấn công (`AttackerStunChance`), đòn thứ hai.
- Thêm test vào `game/Core.Tests` (một lớp test mới cho sự kiện).

## Bước
1. `rg -n "AttackedReflect|DamageNegateChance|NegateControls|ControlCharges|CleanseControls|AttackerStunChance" game/Core` để tìm điểm phát.
2. Viết test trước: mỗi `kind` phát đúng một lần với đúng entity khi cơ chế xảy ra; không phát khi không xảy ra.
3. Cài sự kiện và `Stacks`.
4. `dotnet test game/Core.Tests --filter "FullyQualifiedName~BuffProc|FullyQualifiedName~CombatNetEvents"`.

## Kiểm chứng
Test khẳng định số lần phát và dữ liệu. Không đổi số liệu chiến đấu (test cũ vẫn đạt).

## Rủi ro
Thêm lưu lượng coop: gộp theo nhịp 0,1 s, chỉ gửi khi có người xem trong tầm.

## Kết quả (22/12/2026)
- `BuffProcKind` (Reflect, Negate, Halve, ControlNegated, Cleanse, AttackerControlled, ExtraHit), `BuffProcRecord`, `BuffProcEventDto` trong `game/Core/BuffProcEvents.cs`. Thực thể ghi vào hàng đợi (`CombatEntity.NoteBuffProc`), `CombatWorld` phát `OnBuffProc` cuối mỗi nhịp; không đổi chữ ký các luật tĩnh.
- `BuffRecord` / `BuffEventDto` thêm `Stacks`, `Charges`, `Element` (mặc định 1 / 0 / rỗng nên bản cũ vẫn đọc được).
- Thất Bảo: số ô tụ khí chính là Nộ Khí (`NoKhi`), đã có trong đồng bộ nhân vật, không cần trường mới.
- Coop: host gửi sự kiện `buffproc`, cùng buff trên cùng người tối đa 1 lần / 0,3 s (trừ `ControlNegated` để đếm đúng số lần Yêu Cổ).
- Tạm thời `BuffFeedback.OnBuffProc` loé lại hình buff hiện có; hình kích hoạt riêng làm ở phase 5–7.
- Test: `BuffProcEventTests` (12 ca). Toàn bộ Core 2212 đạt, build Godot đạt. Chưa thử trong game.
