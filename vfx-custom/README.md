# VFX thay thế (phòng thử VFX)

Thư mục này chứa VFX lấy từ file ngoài để thay model gốc của map. Game thật đọc `overrides.json` mỗi khi vào trận.

Cách dùng: chạy phòng thử `Godot --path game res://VfxLab.tscn`, chọn nhân vật, thi triển một chiêu,
bấm **Thay VFX chiêu (file ngoài)…**, chọn bước cần thay rồi **Chọn file…**. File được chép vào đây,
bấm **Lưu vào game** để ghi `overrides.json`.

- `steps`: khoá `<mã chiêu>#<bước>` (thêm `:centre`, `:end`) hoặc `<mã chiêu>#channel`, chỉ thay đúng bước đó.
- `models`: khoá là tên model gốc (không đuôi), thay ở mọi chiêu dùng model đó.
- `kind`: `glb` (chạy hoạt hoạ đầu tiên) hoặc `flipbook` (ảnh atlas `cols` × `rows`, `fps`, `frames`, `loop`,
  `size` mét, `billboard` camera | y | ground | none, `additive`, `tint`). `shader` (tuỳ chọn): file `.gdshader`
  của bộ xuất; atlas gán vào `sampler2D` đầu tiên, các uniform `h_frames/cols`, `v_frames/rows`, `fps`, `frame` được điền nếu có.
- Chung: `scale`, `offsetY` (mét), `life` (giây, 0 = theo hoạt hoạ hoặc một vòng flipbook).
- `adds`: khoá `<mã chiêu>#+<tên>`, thêm bước mới cho chiêu: `stepKind` (point | attach | hit | linger | wave), `anchor`, `at`, `hold`, `repeat`, `every`.
  - `linger`: bám lên từng người trúng đòn, trúng lại thì kéo dài. `wave`: nổ tại chỗ khi đòn trễ của chiêu phát ra.
  - `effectIndex`: bước thuộc hiệu ứng thứ mấy của chiêu. `directOnly`: chỉ hiện ở đòn trực tiếp, bỏ qua nhịp độc đi kèm. `duringChannel`: hiện trong lúc gồng.
- `buffs`: khoá là id buff hoặc debuff, giá trị như một bước preset. Hình này thay hình chung trên người mang, kể cả quái, và nhận thời gian còn lại, số lần còn lại, lúc buff phát huy tác dụng.
  Thêm `"wearer": "pet"` thì chỉ áp dụng khi buff nằm trên thú triệu hồi.
- `events`: hình cho sự kiện không thuộc bước nào của chiêu. Khoá: `<mã thú>:attack` (đòn của thú), `<mã boss>:attack` (đòn thường của boss, hình gom quanh đúng người trúng), `<mã thú>:expired` (thú biến mất), `<mã chiêu>:created | sealed | fizzle | blast` (gọi được, phong ấn được, thất bại, nổ xác), `pet_aura:hit` (khói độc quanh thú trúng người).

## Hiệu ứng dựng bằng code (`"kind": "preset"`)

`{ "kind": "preset", "preset": "<tên>", "scale": 1, "offsetY": 0, "life": 0 }`, không cần file. Tên nằm trong
`game/Presentation/Vfx/Native/NativeVfxPresets.cs`. VFX ngoài và preset luôn dựng theo mét thật: scale của bước gốc (ví dụ 0.6) KHÔNG áp dụng, nên trận pháp phải để `scale` 1 thì hình mới bằng vùng sát thương (game in cảnh báo nếu lệch).

- `formation_metal | water | wood | fire | earth`: trận pháp bán kính 7.8125 m, bám địa hình, nhịp sóng 1 s. Mỗi đợt trúng, `NativePreset.Strike` nhận vị trí nạn nhân và vẽ đòn vào từng người (trừ Thủy); host huỷ trận (`zoneend`) thì hình tắt theo. Phòng thử tự dựng cọc gỗ làm nạn nhân, `zone-end=4` thử huỷ ở giây thứ 4.
- `gather_metal | water | wood | fire | earth`: tụ khí một hệ quanh người khi gồng.
- `five_element_gather`, `five_element_merge`, `five_element_aura`, `five_element_burst`, `five_element_missile`: nhóm ngũ hành.
- `chain_seal` (xích phong bế 3.125 m), `blink_depart`, `blink_arrive`, `smoke_veil`, `brush_stroke`, `brush_hit`.

Nhóm cổ trùng (Ngũ Độc Cổ Sư): `gu_hand_*` (cổ trùng quanh tay khi gồng), `gu_deliver_*`, `gu_stream`, `gu_swarm_zone` (5,47 m), `shadow_web` (6,25 m), `silk_burst` (4,69 m), `claw_marks`; bám trên người: `gu_crawl`, `gu_cling_*`, `blood_veins`, `silk_*`, `claw_wounds`, `moth_powder`, `moth_orbit`, `centipede_guard`, `cocoon_shell`, `jade_gu`.

Nhóm Ngũ Độc Tà Hiệp: `gather_ghost | miasma | blood`, `corpse_*`, `soul_*`, `death_blade`, `death_blade_cross`, `venom_slash`, `seeping_cut`, `ghost_fire`, `creeping_miasma`, `miasma_lick`, `blood_frenzy`, `blood_veil`, `abyss_rise | appear | sink`, `reaper_cleave`, `pet_*` (đòn từng Cương Thi).

Xem buff trong phòng thử: `debuffs=id,id` (lên mục tiêu), `buffs=id,id` (lên người tung), `remain=`, `charges=`, `proc=`, `end=` (giây), `burst=` (giây nổ của đòn trễ), `quality=Low`. Đo FPS có nhiều nạn nhân: thêm `bench-mobs=10 debuffs=...`.

Đòn của đệ phải xem cả trong trận thật (phòng thử không chạy phần phản hồi trúng đòn của game): `Godot --path game -- mob-attack-smoke pets=n003,n002`, ảnh nằm ở `saves/mob-attack-smoke/pet_*.png`.

Đo tốc độ khung: `Godot --path game res://VfxLab.tscn -- hero=minh_giao:tran_binh video bench=Q,W,E,R,T quality=High` (hoặc `Low`; `bench=none` đo nền trống).

## Không có hình dự phòng

Chiêu, bẫy, đạn hay thú thiếu hình thì game không vẽ gì, chỉ hiện số sát thương và ghi `[VFX] thiếu hình: <mã>` vào nhật ký (castall-smoke in danh sách ở dòng `[CASTALL_VFX]`). `VfxCoverageTests` báo đỏ kèm tên khi một chiêu chủ động, thú hoặc boss chưa có hình riêng; bị động thì không cần hình.

Hình bù cho chiêu lẻ: `hero_spirit`, `phantom_spirit`, `blossom_wind` (9,375 m), `ink_vanish`, `ink_shadow`, `ink_cleave` (3,125 m), `ink_hit`, `golden_palm`, `dragon_claw`.

Vết trúng đòn đánh thường của nhân vật chọn theo vũ khí của nhánh (`HeroStrikes` trong Core, `HeroHitPreset`). Xem trong trận thật: `Godot --path game -- mob-attack-smoke heroes=all`, hoặc `heroes=thieu_lam:vo_tong+thieu_lam_vt_12` để tung chiêu trước rồi đánh; ảnh ở `saves/mob-attack-smoke/hero_*.png`.
