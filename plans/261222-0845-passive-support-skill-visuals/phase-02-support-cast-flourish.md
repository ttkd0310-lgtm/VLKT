# Phase 2: Khung nhịp tung chiêu và cơ chế thay model gốc

## Bối cảnh
`SkillVfxDirector.OnCast` (khoảng dòng 140–190) đặt `castModel` nếu có rồi `switch (v.Archetype)`; không có nhánh `SelfBuff`/`AuraBuff`/`HealPulse`. Model gốc thay được bằng preset native qua `vfx-custom/overrides.json` (`models`, `steps`) → `CustomVfxFactory` → `NativeVfxPresets`. Phase này làm khung dùng chung; hình riêng từng chiêu làm ở phase 5–7.

## Yêu cầu
- Khung `SupportCastPreset` có tham số (không gắn id chiêu): bốn pha theo đặc tả mục 1.2 (tụ khí 0–0,35 s, thành hình 0,35–1,0 s với một nhịp đèn thật), ấn chân chọn theo tên, vật thể chính là một "khối hình" cắm vào (chuông, sen, mặt trời, chiến kỳ...), vòng phạm vi mở đúng bán kính của chiêu khi là hào quang đồng đội.
- Màu theo `BuffColorRule` (phase 1): tông nền theo `Vfx.Element`, nhấn theo `BuffMotif`.
- `NativeVfxPresets` nhận tham số preset từ override (thêm trường `Params` hoặc tên preset có hậu tố), để một khối hình dùng cho nhiều chiêu với màu/cỡ khác.
- `OnCast`: nếu chiêu có preset tung (từ override `steps` hoặc model gốc đã được thay) thì dùng; nếu không có gì, dùng `SupportCastPreset` mặc định theo `BuffMotif` cho `SelfBuff`/`AuraBuff`/`HealPulse` (lưới an toàn cho chiêu chưa làm tới).
- Khi nhịp tung đã chạy, `BuffFeedback` bỏ cái loé (burst) của buff cùng id trên cùng người trong 0,5 s để không loé hai lần.
- Giới hạn 1 nhịp tung/người cùng lúc; nhịp sau thay nhịp trước (auto combo).

## Tệp
- Thêm: `game/Presentation/Vfx/Native/SupportCastPreset.cs`.
- Sửa: `game/Presentation/Vfx/Native/NativeVfxPresets.cs`, `game/Core/VfxOverrides.cs` (tham số preset), `game/Presentation/Vfx/SkillVfxDirector.cs`, `game/Presentation/BuffFeedback.cs` (`SuppressBurst`).
- Test Core cho việc đọc tham số override mới.

## Bước
1. Đọc `NativePreset` (`AddSeal`, `AddWave`, `AddSparks`, `AddLight`), `AuraPresets.cs`, `vfx-custom/README.md`.
2. Thêm tham số override + test; viết `SupportCastPreset`; nối vào `OnCast`.
3. Build `game/VLKT.csproj -v q`; `castall-smoke sects=cai_bang` (nhiều `SelfBuff` chưa có hình) để thấy lưới an toàn hoạt động.

## Kiểm chứng
- Mọi chiêu `SelfBuff`/`AuraBuff`/`HealPulse` có hình khi tung.
- Không loé đôi khi buff xuất hiện.
- Xoá một dòng override → chiêu quay về model gốc.
