# Đặc tả Hệ thống Chỉ số Nhân vật, Công thức Sát thương & Trang bị (VLKT v2.396)

> Trích xuất trực tiếp từ `war3map.deob.j` và xác minh bằng Sandbox (`tools/script-analysis/jass-sandbox.mjs`).
> Tài liệu này là nguồn chuẩn (Source of Truth) để hiện thực lại hệ thống Combat & Stats trong Godot.

---

## 1. Danh sách 19 Hệ phái (`B2[player]`, `S7D`, `CW`)

| ID (`B2`) | Mã hệ phái (`S7D`) | Rawcode (`CW`) | Tên hiển thị |
|---:|---|---|---|
| 1 | `ThieuLamQuyen` | `H000` | Thiếu Lâm Võ Tông |
| 2 | `ThieuLamTruong` | `H001` | Thiếu Lâm Thiền Tông |
| 3 | `DuongGiaThuong` | `H002` | Dương Môn Thương Kỵ |
| 4 | `DuongGiaCung` | `H003` | Dương Môn Cung Kỵ |
| 5 | `NgaMyKiem` | `H004` | Nga My Phật Gia |
| 6 | `NgaMyDan` | `H005` | Nga My Tục Gia |
| 7 | `VoDangKiem` | `H006` | Võ Đang Đạo Gia |
| 8 | `VoDangBut` | `H007` | Võ Đang Tục Gia |
| 9 | `DuongMonAmKhi` | `H008` | Đường Môn Ám Khí |
| 10 | `CaiBangQuyen` | `H009` | Cái Bang Tịnh Y |
| 11 | `CaiBangBong` | `H00A` | Cái Bang Ô Y |
| 12 | `HiepDoc` | `H00B` | Ngũ Độc Tà Hiệp |
| 13 | `TaDoc` | `H00C` | Ngũ Độc Cổ Sư |
| 14 | `ThieuLamDao` | `H00D` | Thiếu Lâm Tục Gia |
| 15 | `ThienSu` | `H00E` | Côn Lôn Thiên Sư |
| 16 | `VuTien` | `H00F` | Thúy Yên Vũ Tiên |
| 17 | `LinhNu` | `H00G` | Thúy Yên Linh Nữ |
| 18 | `MinhGiaoBut` | `H00H` | Minh Giáo Trận Binh |
| 19 | `MinhGiaoDao` | `H00I` | Minh Giáo Thánh Chiến |

---

## 2. Hệ thống 4 Chỉ số Cơ bản (Tiềm năng)

Nguồn: `war3map.deob.j` L40554–L40800 (`z8J`, `z8t`, `z8k`, `z8Y`, `z8Z`).

### Điểm tiềm năng tối đa (`z8J`)
```
maxPoints = level * 4 + rebirthTier * 240 + banhItBatBao * 40 + extraTier * 130
```

### Quy đổi 4 chỉ số gốc sang chỉ số chiến đấu

1. **Sức mạnh** (WC3 `AGI` — hàm `z8t`):
   - **Ngoại công (`Bi`)**: `+2 × AGI`
     - Ngoại lệ: Đường Môn Ám Khí (`9`), Cái Bang Ô Y (`11`) → `+1 × AGI`; Ngũ Độc Tà Hiệp (`12`) → `+0`.
   - **Chỉ số phụ `Bl`**: `+1 × AGI`.
   - **Nội tại chuyển hóa (`Bm`)**: Cứ `150` Sức mạnh tăng `Bm%` sát thương ngoại công (`Bc`).

2. **Gân cốt** (WC3 `STR` — hàm `z8k`):
   - **Sinh lực tối đa (`EL`)**: `+30 × STR` (riêng Nga My Phật Gia `5` → `+40 × STR`).
   - **Giảm sát thương nhận vào (`BJ`)**: `+0.01 × floor(STR / 24)` (+1% mỗi 24 Gân cốt).
   - **Phái đặc thù**:
     - Thiếu Lâm Tục Gia (`14`): `+1 × STR` Ngoại công.
     - Thúy Yên Linh Nữ (`17`): `+1 × STR` Nội công.
     - Dương Môn Thương Kỵ (`3`): `+0.01 × floor(STR / 10)` hiệu lực thuốc (`Bt`).
   - **Nội tại chuyển hóa (`BZ`)**: `+STR × BZ` Sinh lực tối đa.

3. **Nội công** (WC3 `INT` — hàm `z8Y`):
   - **Nội lực tối đa (`B1`)**: `+10 × INT` (riêng Võ Đang Đạo Gia `7` → `+20 × INT`).
   - **Công kích nội (`EF`)**: `+2 × INT` (riêng Thiếu Lâm Thiền Tông `2` → `+3 × INT`).
   - **Hồi nội / phụ (`BK`)**: `+0.3 × INT`.
   - **Nội tại chuyển hóa (`BN`)**: Cứ `150` Nội công tăng `BN%` sát thương nội công (`Bw`).

4. **Thân pháp / Linh hoạt** (Custom stat `BH` — hàm `z8Z`):
   - **Tốc độ đánh / phụ (`z8X`)**: `+floor(400 × (0.06 × BH) / (0.06 × BH + 50))`.
   - **Chính xác (`E6`)**: `+1 × BH` (riêng Dương Môn Cung Kỵ `4` → `+3 × BH`).
   - **Né tránh (`ED`)**: `+1 × BH` (riêng Võ Đang Tục Gia `8` → `+3 × BH`).
   - **Phái đặc thù**:
     - `4, 10, 16`: `+1 × BH` Ngoại công.
     - `9, 11, 12`: `+2 × BH` Ngoại công.
     - `5, 6, 15, 18`: `+1 × BH` Nội công.
     - `2, 7`: `+0.01 × floor(BH / 20)` chỉ số `Bu`.
     - `1` (Thiếu Lâm Võ Tông): `+0.01 × floor(BH / 20)` ST bạo kích (`E7`) và `+floor(BH / 20)` Bạo kích (`ES`).

### Sinh lực & Nội lực cuối cùng
```
MaxHP   = floor(baseHP   * (1 + hpPercentBonus))
MaxMana = floor(baseMana * (1 + manaPercentBonus))
```

---

## 3. Pipeline Công thức Tính Sát Thương (`bIfx8`, L105563–L106196)

Mọi đòn đánh/kỹ năng trong game đều đi qua hàm trung tâm `bIfx8` theo đúng **10 bước tuần tự** sau:

### Bước 0: Điều kiện loại trừ
- Nếu `damage == 0` → bỏ qua.
- Nếu khoảng cách `dist(attacker, target) > 4000` (`$FA0`) hoặc `attacker` đã chết → `damage = 0` (hiển thị `"Né"`).
- Nếu `damageType == D3q` (Phản đòn / True Damage) → **bỏ qua toàn bộ pipeline**, gây thẳng `damage`.

### Bước 1: Phân loại Ngoại công vs Nội công (`zqV` / `zqz`)
- **Ngoại công** (`attackType == ATTACK_TYPE_HERO`, hàm `zqV`):
  ```
  armor = target.physDefense  (Ngoại phòng - EH)
  armorReduction = (0.01 * armor) / (0.01 * armor + 1)
  damage *= (1 + attacker.physDmgBonus)             // Bc
  damage *= (1 + target.physDmgTakenBonus)          // Og
  damage *= (1 - min(target.physDmgNegate, 0.40))   // X2 (Triệt tiêu ST ngoại công, cap 40%)
  damage /= (1 + attacker.physDmgPenalty)           // rX
  // Random block: DsN (miễn mọi ST), DZx (miễn ST ngoại)
  ```
- **Nội công** (`attackType != ATTACK_TYPE_HERO`, hàm `zqz`):
  ```
  armor = target.magicDefense (Nội phòng - E2)
  armorReduction = (0.01 * armor) / (0.01 * armor + 1)
  damage *= (1 + attacker.magicDmgBonus)            // Bw
  damage *= (1 + target.magicDmgTakenBonus)         // OF
  damage *= (1 - min(target.magicDmgNegate, 0.40))  // Xi (Triệt tiêu ST nội công, cap 40%)
  damage /= (1 + attacker.magicDmgPenalty)          // TO
  // Random block: DsN (miễn mọi ST), DZ9 (miễn ST nội)
  ```
- *(Lưu ý: `damageType == ur` (Độc sát) bỏ qua Bước 1 — không bị giảm bởi Ngoại phòng/Nội phòng).*

### Bước 2: Ngũ Hành Tương Khắc & Độc Sát (`zqi`, L105630–L105759)

| Hệ Tấn công (`DhP`) | Khắc (×1.25) | Bị khắc (×0.75) | Đánh Vô hệ (`fZ`) | Đánh Âm hệ (`fY`) |
|---|---|---|---|---|
| **Kim** (`fa`) | Mộc (`fv`) | Hỏa (`f4`) | ×1.15 | `max(0.5, attacker.GN)` |
| **Mộc** (`fv`) | Thổ (`ft`) | Kim (`fa`) | ×1.15 | `max(0.5, attacker.GN)` |
| **Thủy** (`fM`) | Hỏa (`f4`) | Thổ (`ft`) | ×1.15 | `max(0.5, attacker.GN)` |
| **Hỏa** (`f4`) | Kim (`fa`) | Thủy (`fM`) | ×1.15 | `max(0.5, attacker.GN)` |
| **Thổ** (`ft`) | Thủy (`fM`) | Mộc (`fv`) | ×1.15 | `max(0.5, attacker.GN)` |
| **Vô hệ** (`fZ`) | — | — | ×1.00 | `max(0.1, attacker.GN)` (đánh Ngũ hành: ×0.80) |
| **Âm hệ** (`fY`) | — | — | — | `damage *= (1 - target.darkResist)` (`DZd`) |

Công thức hệ số ngũ hành:
```
elemMult = baseMult + attacker.elemBonusVsTargetType - target.elemResist
damage  *= (1 - target.allElemResist [DJv]) * elemMult
```

**Hệ của quái / boss** (`z8E`, `zqE`, `z8c`): lấy theo ability hệ trong object data của unit (`GAP7` Kim, `ADAf` Mộc, `CrOj` Thủy, `M94y` Hỏa, `PctP` Thổ, `ZNqk` Âm; không có thì Vô hệ). Một số boss và quái phụ bản được gắn ngẫu nhiên Kim..Thổ lúc sinh. Danh sách ở `tools/extract/src/mob-elements.mjs`, ghi vào `units[].element` / `randomElement` của `sandbox.json`. Hệ này dùng cho cả đòn đánh ra lẫn nhận vào, và hiện thành icon trước tên quái (Vô hệ không có icon).

**Riêng Độc Sát (`ur`)**:
```
damage *= (1 + attacker.poisonDmgBonus [OO])
damage /= (1 + target.poisonResist [oQ])
damage *= (1 + target.poisonTakenBonus [Dsf])
damage *= (1 - min(target.poisonReduce [DsW], 0.99))
if target has buff 'B044': damage *= 1.35
// Độc sát KHÔNG bạo kích (Dha=true) và KHÔNG thể né (Dhb=true)
```

### Bước 3: Trừ Phòng thủ (Ngoại phòng / Nội phòng)
```
damage = damage * (1 - armorReduction)
// với armorReduction = (0.01 * armor) / (0.01 * armor + 1)
```

### Bước 4: Bạo kích (`zql` & `zqF`, L105789–L105818)
```
critDiff = attacker.crit * (1 + attacker.critPct) - target.critDefense * (1 + target.critDefPct)
if target has buff 'B03U': critDiff *= 1.1

if critDiff <= 0:
    critChance = 5%
else:
    critChance = (critDiff * 0.05) / (critDiff * 0.05 + 30) * 100
    critChance = clamp(critChance, 5%, 40% + attacker.critCapBonus) // cap mặc định 40%

if random(0, 100) < critChance + skillExtraCritChance:
    critMult = clamp(attacker.critDamage [E7] - target.critDamageReduction [EV], 1.3, 4.0)
    damage *= (skillExtraCritDmg + critMult)
```

### Bước 5: Né tránh (`zqc`, L105819–L105839)
```
if random(0, 100) < target.ignoreDodgeBypass [wg]:
    dodgeChance = 0%
else:
    dodgeDiff = target.dodge * (1 + target.dodgePct) - attacker.accuracy * (1 + attacker.accPct)
    if dodgeDiff <= 0:
        dodgeChance = 5%
    else:
        dodgeChance = (dodgeDiff * 0.1) / (dodgeDiff * 0.1 + 500) * 100
        dodgeChance = clamp(dodgeChance, 5%, 40% + target.dodgeCapBonus) // cap mặc định 40%

if random(0, 100) < dodgeChance:
    damage = 0  // hiển thị "Né"
```

### Bước 6: Phá Địch (`cn`), Vô Cụ (`co`) & Khuếch đại / Miễn thương (`zqd`, L105857–L105998)
```
// 1. Phá Địch (cn) & Vô Cụ (co) — mỗi chỉ số đều cap tối đa 2.0 (200%)!
damage *= (1 + min(attacker.phaDich [cn], 2.0))
damage /= (1 + min(target.voCu [co], 2.0))

// 2. Khuếch đại ST gây ra (wn), Giảm ST nhận vào (BJ), Miễn thương % (Ab, cap 99.9%)
damage *= (1 + attacker.dmgAmplify [wn])
damage /= (1 + target.dmgReduceDiv [BJ])
damage *= (1 - min(target.dmgImmunityPct [Ab], 0.999))

// 3. PvP scaling (Hero vs Hero)
if attacker.isHero and target.isHero:
    damage *= 0.005

// 4. Giảm ST theo xác suất (DIB/DIO) & Bùng nổ ST 15% (Xl)
if random(0, 100) < target.blockChance [DIB]:
    damage *= (1 - target.blockPct [DIO])
if random(0, 100) <= 15 and attacker.burstDmg [Xl] > 0:
    damage *= (1 + attacker.burstDmg [Xl])
```

### Bước 7: Hệ số Toàn cục PvE & Chênh lệch Chuyển sinh (`cy`)
- **Khi Hero bị đánh** (`target.isHero`):
  `damage *= 0.75 * wGrvi` (mặc định `wGrvi = 1.0`), sau đó áp dụng các buff phòng thủ môn phái (Túc Mệnh Quyết, Ngự Mã Thuật, Bắc Đẩu 7 đòn miễn 1, Hộ thân bằng Mana `'B017'`, v.v.).
- **Khi Hero đánh Quái/Boss** (`attacker.isHero` & `!target.isHero`):
  ```
  damage *= eKg3 * lQpff   // mặc định 0.6 * 1.0 = 0.6
  // Phạt chênh lệch Chuyển sinh (cy):
  if target.rebirthTier > attacker.rebirthTier:
      if target.rebirthTier - attacker.rebirthTier >= 2:
          damage *= 0.01   // Giảm 99% sát thương nếu thua >= 2 chuyển!
      else:
          damage *= 0.50   // Giảm 50% sát thương nếu thua 1 chuyển!
  ```

### Bước 8: Phản đòn (`S6L`, L106139) & Hút máu (`Dhf`, L106147)
```
reflectDmg = (attacker.flatReflect [S6H] + damage * target.reflectPct [DtJ]) * (1 - attacker.reflectResist [S62])
if reflectDmg > 0:
    dealTrueDamage(target -> attacker, reflectDmg)  // D3q

if damage > 0 and lifestealPct > 0:
    heal(attacker, lifestealPct * damage)
```

---

## 4. Scaling Boss theo Chuyển sinh & Số người chơi (`z8T`, L40882–L40950)

- **Scale HP theo số người chơi trong phòng (`EO`)**:
  `MaxHP *= (1 + 0.3 * (playerCount - 1))`
- **Scale Boss theo bậc Chuyển sinh (`c3`)**:
  - `Phá Địch (cn)`: `+0.05 * tier`
  - `Vô Cụ (co)`: nếu `tier >= 4` thì `+0.06 * tier`; cộng thêm `+0.05` tại `tier 9`, `+0.05` tại `tier 10`, `+0.10` tại `tier 11`.
  - Nếu `tier >= 8`: `+120` PT Bạo kích (`E8`), `+15%` Giảm ST Bạo kích (`EV`).
- **Boss AI cơ bản trong `zqd` (L105884–L105902)**:
  - Khi bị đánh: `30%` kiểm tra leash reset (nếu xa vị trí gốc `> 4000` thì hồi 100% HP và quay về).
  - `3%` tung kỹ năng `chainlightning` vào mục tiêu.
  - Khi `HP <= 50%`: kích hoạt Cuồng Bạo (`DsP` / `'M2Ar'`).

---

## 5. Công thức Chỉ số Trang bị (`zoJ`, L84839–L84915)

Với trang bị có bậc/phẩm chất `c8` (`B7`), cấp yêu cầu `KK` (`oq`), cường hóa `+KC` (`mr`), loại `OG` (`6` = Vũ khí, `1/2/3` = Phòng cụ, `4/5` = Trang sức):
```
if KK <= 100: c2 = floor(KK / 10) + c8
else:         c2 = 10 + (KK - 100) * 3 + c8

// Vũ khí (OG == 6):
Ngoại công = Nội công = floor((100 * c8 + 50 * c2) * (1 + 0.10 * KC))
Lực chiến = 400 * c8 + 160 * c2 + 200 * KC

// Phòng cụ (OG == 1, 2, 3):
Ngoại phòng = Nội phòng = 2 * c8 + c2 + 3 + 2 * KC
Lực chiến = 200 * c8 + 80 * c2 + 100 * KC

// Trang sức (OG == 4, 5):
Lực chiến = 300 * c8 + 120 * c2
```

`zoJ` hiển thị cấp trang bị bằng `c2` khi KK ≤ 100. Khi KK > 100, cấp hiển thị là `c8 + KK - 90`, còn chỉ số và giá bán vẫn dùng `c2` ở trên. Giá bán là `1000 * c8 + 80 * c2` nhân 1 cho phòng cụ, 1,5 cho vũ khí hoặc 2 cho trang sức (Fh = 1000 theo `tools/script-analysis/verify-quest-init.mjs`).

Chạy `node tools/extract/src/extract-jass-gear.mjs` từ thư mục gốc để dựng lại `jass-gear.json` sau khi thay đổi nguồn trang bị hoặc cửa hàng. Khi nạp, game liên kết mã rơi phụ bản dạng `eq_<hex>_...` và đầu ra cửa hàng cố định với trang bị `zpa`. Mã trong bản lưu được giữ nguyên. Dùng tham số Godot `-- ui-capture gear-tooltip` để kiểm tra hành trang và xem trước nâng cấp.
