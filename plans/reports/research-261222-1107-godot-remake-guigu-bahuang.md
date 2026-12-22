# Nghiên cứu kỹ thuật — làm lại 鬼谷八荒 bằng Godot theo nền VLKT

Ngày khảo sát: 2026-12-22

## Kết luận ngắn

Có thể làm lại **cảm giác chơi và nhóm hệ thống chính** của 鬼谷八荒 trong Godot, dùng kiến trúc hiện có của Võ Lâm Kỳ Truyện làm nền. Mức khả thi cao cho một vertical slice và trung bình cho bản đầy đủ.

Không có đường chuyển đổi trực tiếp từ bản Steam sang Godot. Bản cài là game Unity IL2CPP, dữ liệu đã build thành blob và tài sản gắn với pipeline Unity. Cách an toàn và bền vững là phân tích hành vi ở mức hệ thống, sau đó viết lại bằng code/data và dùng tài sản tự tạo hoặc có giấy phép.

## Bằng chứng đã kiểm tra

### Bản cài đặt nguồn

Thư mục khảo sát là `D:\SteamLibrary\steamapps\common\鬼谷八荒`.

- Engine: Unity `2020.3.9f99`, lấy từ `MelonLoader/Latest.log`.
- Runtime: IL2CPP, thể hiện qua `GameAssembly.dll`, `il2cpp_data` và log Cpp2IL.
- Assembly không còn ở dạng C# dễ chỉnh sửa trong thư mục game. `ScriptingAssemblies.json` chỉ liệt kê assembly/module.
- Dữ liệu chính nằm trong `guigubahuang_Data`.
- Kích thước đã quan sát
  - `resources.assets` khoảng 1,76 GB
  - `resources.assets.resS` khoảng 25,5 GB
  - `resources.resource` khoảng 893 MB
  - `globalgamemanagers` khoảng 60 MB
- `StreamingAssets` có thư mục cache với tên mã hóa. Đây không phải format nội dung thuận tiện để đưa vào Godot.
- Bản cài có `MelonLoader`, `Mods/GGBH_MOD.dll` và thư mục mẫu mod. Điều này hữu ích để nghiên cứu giao diện mod và cấu trúc dữ liệu ở mức quan sát, nhưng không biến game thành nguồn Godot có thể tái sử dụng.

### Nền Godot hiện tại

Repo đã có nhiều mảnh phù hợp hơn việc bắt đầu mới.

- `game/VLKT.csproj` dùng Godot.NET `4.7.2` và .NET 8.
- Logic combat thuần C# nằm ở `game/Core`, có `CombatWorld`, entity, skill, buff, summon, trap, missile, zone và event trình diễn.
- Dữ liệu nội dung được nạp từ JSON qua `ContentDatabase`, phù hợp cho game có nhiều kỹ năng, NPC, item và bảng xác suất.
- `game/World` đã có camera, terrain chunk, pathing và world manager.
- `game/Net` đã có nền co-op. Nếu bản làm lại ban đầu là single-player, có thể tắt phần mạng cho vertical slice.
- `docs/content-inventory.md` ghi nhận 10 môn phái, 15 phụ bản, nhiều hệ thống nhân vật/trang bị/đồng hành/auto. Đây là nền dữ liệu lớn hơn mức cần thiết cho một prototype 鬼谷八荒.
- `game/Core.Tests` hiện có 185 file test, cho thấy combat data-driven có thể mở rộng mà vẫn kiểm chứng được.

## Đối chiếu hệ thống

| Nhóm của 鬼谷八荒 | Cách nên làm trong Godot | Nền hiện có trong VLKT | Độ khó |
|---|---|---|---|
| Bản đồ thế giới nhìn từ trên xuống | `Node3D` cho scene, `WorldManager`, chunk hoặc tile/procedural map, camera orthographic/perspective tùy phong cách | `game/World`, `Wc3Camera`, terrain chunk | Thấp đến vừa |
| Di chuyển, va chạm, vùng cấm | Nav/grid riêng cho logic, Godot physics cho trình diễn và raycast | `WalkableSurfaceMap`, pathing trong `CombatWorld` | Vừa |
| Nhân vật và NPC | C# model thuần, visual scene riêng, bảng JSON | `CombatEntity`, ContentDatabase, model metadata | Thấp |
| Tu luyện/cảnh giới/đột phá | State machine + bảng điều kiện + event log | Có thể đặt trong Core, gần mô hình progression hiện tại | Vừa |
| Công pháp, kỹ năng, hiệu ứng | Skill definition data-driven, effect pipeline, cooldown/resource | `SkillDefinition`, `CombatWorld`, event presentation | Thấp đến vừa |
| Đạn bay, vùng sát thương, buff/debuff, summon | Tick deterministic trong Core, visual chỉ nghe event | Đã có các loại tương ứng trong CombatWorld | Thấp |
| Quan hệ NPC, lựa chọn hội thoại | Graph/data JSON, relationship state, event consequence | Chưa thấy một hệ thống quan hệ hoàn chỉnh | Vừa đến cao |
| Sự kiện thế giới và lịch ngày | World clock, scheduler, trigger conditions, save state | Có thể tách module mới trong Core | Vừa |
| Sinh procedural map | Seeded generator, biome rules, encounter tables | Terrain hiện tại có thể tái dùng phần render/pathing | Cao nếu muốn giống đầy đủ |
| UI dày đặc, tooltip, inventory, sect/relationship panels | Godot Control scenes, view-model từ Core | UI hiện có đủ pattern để mở rộng | Vừa |
| Save/load | Versioned DTO, migration, checksum nếu cần | Đã có nhiều JSON/config loader, cần quy ước save riêng | Vừa |
| Modding | JSON schema + external data folder + stable IDs | ContentDatabase là điểm mở tốt | Vừa |
| Multiplayer | Chỉ thêm sau khi single-player ổn định | `game/Net` có nền nhưng không nên kéo vào MVP | Cao |

## Kiến trúc đề xuất

Giữ nguyên hướng tách logic và trình diễn của VLKT, chỉ thêm các module phù hợp.

```text
Godot scenes / Control UI / VFX / Audio
                |
        presentation events
                |
Core simulation, deterministic tick, save DTOs
                |
Content JSON + seed + tables + localization
```

### Các boundary cần giữ

1. **Core simulation** không gọi Godot API. Nó giữ world clock, nhân vật, quan hệ, combat, progression, event và save DTO.
2. **Content** là JSON versioned. Dùng ID ổn định cho nhân vật, công pháp, item, khu vực, event và encounter.
3. **Presentation** biến event Core thành animation, particles, camera shake, UI và audio.
4. **World adapter** quản lý scene, pathfinding, spawn/despawn và streaming khu vực.
5. **Persistence** ghi snapshot có version. Không serialize trực tiếp Node Godot.

### Module nên thêm, theo thứ tự

- `WorldClock` và lịch ngày/mùa.
- `CultivationProgression` với cảnh giới, breakthrough, tribulation.
- `NpcRelationship` với disposition, memory, affinity và tags.
- `WorldEventScheduler` với điều kiện, lựa chọn và hậu quả.
- `ProceduralRegionGenerator` dùng seed, biome, POI và encounter table.
- `SaveGame` versioned, có migration test.

Tên module là hướng phân chia, chưa cần tạo đủ file ngay. Chỉ tách khi vertical slice chứng minh cần dùng.

## Chiến lược tái tạo nội dung

### Nên tái sử dụng

- Kiến trúc `CombatWorld`, entity, skill event, buff, summon, trap.
- Bộ loader JSON và pattern test Core.
- Camera, terrain/pathing và world manager sau khi chỉnh cho quy mô bản đồ mới.
- Quy trình debug log theo tick, seed, event ID, actor ID và skill ID.

### Nên viết lại bằng dữ liệu mới

- Bộ cảnh giới, công pháp, item, NPC, quan hệ và event theo thiết kế riêng.
- Bảng sinh map, loot, encounter và hành vi AI.
- UI, icon, portrait, model, texture, animation, shader và audio có giấy phép.

### Không nên làm

- Không cố import nguyên `resources.assets` vào Godot rồi mong có scene chạy được.
- Không phụ thuộc vào tên class hoặc binary của game nguồn trong sản phẩm mới.
- Không sao chép model, texture, âm thanh, portrait, text, map hay code chưa có quyền sử dụng.
- Không thiết kế hệ thống mới bằng ID hardcode vào code khi JSON có thể biểu diễn.

## MVP thực tế

Mục tiêu đầu tiên nên là một vùng nhỏ có vòng lặp hoàn chỉnh.

1. Tạo nhân vật với 3 thuộc tính và 1 cảnh giới.
2. Một khu vực seeded có 3 loại địa hình, 5 NPC và 2 điểm tương tác.
3. Một hệ quan hệ NPC đơn giản với 3 trạng thái và 5 event.
4. Ba công pháp với hiệu ứng khác nhau, một trận đánh real-time hoặc pause-and-command tùy hướng thiết kế.
5. Một lần đột phá có điều kiện và combat thử thách.
6. Save/load, debug overlay và replay seed.
7. Test Core cho công thức, điều kiện event, seed và migration save.

Nếu vertical slice này chạy ổn, mới mở rộng sang sinh map nhiều vùng, hàng trăm NPC và chuỗi sự kiện dài.

## Ước lượng độ khó tương đối

- **Cảm giác chiến đấu và kỹ năng**: đã có nền tốt, rủi ro thấp.
- **Tu luyện và đột phá**: làm được bằng state machine, rủi ro thấp đến vừa.
- **NPC có đời sống và quan hệ**: cần thiết kế dữ liệu kỹ, rủi ro vừa.
- **Thế giới procedural giàu nội dung**: khó ở chất lượng nội dung và kiểm soát seed, rủi ro cao.
- **Tái tạo toàn bộ độ rộng của game thương mại**: khối lượng rất lớn, không nên xem là bước đầu.
- **Đồ họa tương đương bản nguồn**: phụ thuộc nhân lực art/animation, không phải vấn đề riêng của Godot.

## Rủi ro và quyết định kỹ thuật

- Dữ liệu bản Steam là Unity IL2CPP và blob lớn, nên chi phí phân tích tài sản cao hơn nhiều so với viết hệ thống mới.
- MelonLoader/mod template có thể giúp quan sát cách game mở rộng, nhưng không nên đưa runtime mod hoặc binary game nguồn vào dự án Godot.
- Godot 4.7 C# đủ cho Core và UI. Rendering hiệu ứng nhiều đối tượng cần profiling sớm, nhất là particle, shader và số lượng NPC.
- Nếu muốn giống lối chơi, ưu tiên mô hình dữ liệu, nhịp thời gian, event và lựa chọn. Nếu muốn giống hình ảnh, phải có pipeline art riêng.
- Cần chốt sớm game làm lại là single-player hay co-op. Khuyến nghị MVP single-player để tránh khóa simulation vào networking quá sớm.

## Kết luận thực dụng

Nền VLKT hiện tại làm cho việc xây một game tu luyện thế giới mở nhỏ trong Godot **dễ hơn đáng kể** so với bắt đầu từ số 0, đặc biệt ở combat, data-driven content, terrain và test. Phần khó của 鬼谷八荒 nằm ở độ rộng của thế giới, số lượng nội dung, quan hệ NPC, procedural generation và art pipeline. Vì vậy, hướng phù hợp là làm một “鬼谷八荒-inspired” có hệ thống tương tự bằng tài sản riêng, bắt đầu bằng vertical slice nói trên.

Không khuyến nghị mục tiêu “chuyển game Steam sang Godot”. Khuyến nghị mục tiêu “tái tạo vòng lặp tu luyện và thế giới sự kiện trong kiến trúc VLKT”.

## Câu hỏi còn mở

- Bản làm lại cần giống cơ chế nào nhất: tu luyện, quan hệ NPC, sinh map, hay combat?
- Muốn giữ phong cách 2D/2.5D của game nguồn hay dùng góc nhìn 3D hiện có của VLKT?
- Bản đầu tiên có bắt buộc co-op hay chỉ cần single-player?
- Có định dùng nội dung và hình ảnh hoàn toàn tự tạo để phát hành công khai không?
