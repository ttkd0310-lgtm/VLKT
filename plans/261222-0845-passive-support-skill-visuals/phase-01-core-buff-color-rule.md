# Phase 1: Quy tắc màu ngũ hành × loại buff (Core)

## Bối cảnh
`BuffLooks.For(BuffDefinition)` cho ra `BuffMotif` (loại buff). Màu hiện chỉ lấy theo `BuffMotif` (`BuffMotifPreset.BaseColor`), không biết buff đến từ môn phái nào, nên Kim Chung Tráo (Kim) và một buff phòng thủ của Võ Đang (Thổ) cùng ra một màu.

## Yêu cầu
- Thêm trường `BuffLook.Element` (chuỗi ngũ hành như `Vfx.Element`, rỗng nếu không rõ). `BuffCatalog` đã biết kỹ năng sinh ra buff → điền `Element` từ `skill.Vfx.Element`.
- Bảng ngũ hành gồm cả `Phong` và `Loi` (Côn Lôn), theo `docs/specs/vfx-buff-chu-dong.md` mục 1.1.
- Hàm màu thuần dữ liệu `BuffColorRule` (Core, không Godot, trả RGB số):
  - `BaseColor(element)`: tông nền theo bảng ngũ hành (`docs/specs/vfx-rework-brief.md` mục 1).
  - `AccentColor(motif, element)`: màu loại buff pha 30–40 % về tông ngũ hành.
  - Element rỗng (dược phẩm, trang bị) → dùng màu loại buff như hiện nay.

## Tệp
- Sửa: `game/Core/BuffLook.cs` (trường `Element`).
- Thêm: `game/Core/BuffColorRule.cs`.
- Sửa: lớp `BuffCatalog` (nơi `Resolve` buff → kỹ năng) để điền `Element`.
- Thêm: `game/Core.Tests/BuffColorRuleTests.cs`.

## Bước
1. Đọc `BuffCatalog` và các chỗ dùng `BuffLook` (`BuffFeedback`, `DebuffOverheadColors`) để giữ tương thích khi thêm trường.
2. Viết test trước: Kim+Guard, Hỏa+Power, Thủy+Vital, element rỗng; và `Element` của một buff môn phái thật (ví dụ Kim Chung Tráo → Kim), lấy từ `skills.json` bằng một lệnh `node -e` ngắn.
3. Cài `Element`, `BuffColorRule`.
4. `dotnet test game/Core.Tests --filter "FullyQualifiedName~BuffColorRule|FullyQualifiedName~BuffLook"`.

## Kiểm chứng
- Test khẳng định giá trị màu cụ thể và ngũ hành của buff môn phái.
- Không đổi kết quả `BuffLooks.For` hiện có (test cũ vẫn đạt).

## Rủi ro / rollback
Thuần thêm hàm và trường; rollback bằng revert tệp.

## Kết quả (22/12/2026)
- `game/Core/BuffColorRule.cs`: `Rgb`, `ElementBase`, `ElementHighlight`, `MotifColor`, `Accent` (pha 35 %), `Base`.
- `BuffLook.Element`; `BuffCatalog.ElementOf` / `LookFor` lấy ngũ hành từ `Vfx.Element` của chiêu sinh ra buff.
- `BuffMotifPreset` lấy màu từ quy tắc này: hạt theo màu nhấn, ấn/vòng theo tông nền ngũ hành. Hào quang hiện có đổi màu theo môn phái ngay.
- Test: `BuffColorRuleTests` (16 ca). Chưa xem trong game.
