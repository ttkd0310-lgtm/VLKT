# Làm mới VFX Ngũ Độc Cổ Sư (ngu_doc_cs): chiêu đánh, buff và debuff

Trạng thái: đã làm xong, người dùng đã xem và thấy ổn, chưa commit · Nhánh: master · Tạo: 22/12/2026
Đọc trước: [cẩm nang làm mới VFX](../../docs/specs/vfx-cam-nang-lam-moi-mon-phai.md) (gu hình, quy trình, khối dựng sẵn, lỗi đã gặp).

## Mục tiêu

- 11 chiêu chủ động có hình mới, gồm 7 chiêu đánh và 4 chiêu buff.
- Mọi debuff của phái lên kẻ địch có hình riêng, nhìn là biết đang dính cổ nào và lúc nào đủ bộ để Tàm Cổ phát tác.
- Chất liệu của phái: **cổ trùng có hình thật** (cánh, càng, vỏ), sương độc, giọt độc, tơ. Không còn cảnh chiêu nào cũng là một đốm xanh lá.
- Không đổi số liệu và luật chiến đấu.

Ngoài phạm vi: nhánh Tà Hiệp (`ngu_doc_01` đến `_14`) và ba nội công bị động (01, 02, 12), xem câu hỏi mở.

## Ràng buộc

- Không vòng tròn hay ấn phẳng dưới đất, va chạm nhẹ, hình rộng đúng bằng vùng sát thương, đánh ai thì đòn hiện tại người đó.
- Giữ ý hình cụ thể của bản gốc: ba vết cào (Q), đàn bọ và mạng nhện (Z).
- Không dùng xanh neon phủ lên tất cả. Mỗi loại cổ một sắc, lấy theo hệ ghi trong mô tả chiêu:

| Cổ | Sắc chính | Dấu nhận ra |
|---|---|---|
| Độc Cổ, Phong Cổ, Vạn Cổ | xanh lục đậm, viền vàng xanh | bọ cánh cứng nhỏ, giọt độc |
| Thi Cổ (huyết hệ) | đỏ thẫm, đen | gân máu nổi, đỉa |
| Tàm Cổ | trắng ngà, xanh nhạt | tằm, sợi tơ |
| Hương Cổ (linh hệ) | vàng xanh nhạt | bướm đêm, phấn |
| Yêu Cổ (ma hệ) | vỏ đen, ánh tím rất nhẹ | rết |
| Huyễn Cổ | tơ trắng xanh | kén |
| Linh Cổ | xanh ngọc | một con cổ phát sáng |
| Vô Ảnh (Âm hệ) | xanh u tối, gần trong suốt | bọ lớn, mạng nhện |

## Hiện trạng

Ảnh gốc: `plans/reports/vfx-lab/ndcs-goc-1.jpg`, `-2.jpg` (không có mục tiêu), `-3.jpg` (có mục tiêu).

1. **Chín chiêu dùng chung một hình gồng:** `NDTH_thoithitakhi`, một đốm xanh dưới chân. Model này cũng của Tà Hiệp, nên chỉ thay theo `steps`, không thay toàn cục. `NDTH_cast` cũng vậy.
2. **R, D, F gần như không thấy gì.** D và F dùng chung một model, không phân biệt được.
3. **Debuff vẽ bằng hình chung theo loại chỉ số,** không theo cổ. Tàm Cổ đang rơi vào kiểu có ấn phẳng dưới đất, đúng thứ người dùng đã chê.
4. **Quái chỉ hiện tối đa 2 debuff** (`MaxAurasOther = 2`). Đủ bộ cổ gắn tới 5 dấu, nên khi có thêm dấu khác thì Tàm Cổ, chiêu then chốt, bị ẩn.
5. **Độc theo nhịp của W, E, Z không phải buff.** Nạn nhân mất máu mà không có dấu gì trên người.
6. Linh Cổ (X) không có model nào.
7. Mạng nhện của Z trông rộng hơn vùng trúng 6,25 m. Sẽ đo bằng cọc khi làm.

## Thiết kế từng chiêu

### Chiêu đánh

| Phím | Chiêu | Số liệu dùng cho hình | Hình mới | Lấy từ `D:\VFX` |
|---|---|---|---|---|
| Q | Cuồng Phong Trảo | r 1,875; 3 nhịp cách 0,25 s | Giữ ba vết cào, dựng thành vệt có độ dày, mỗi nhịp đổi hướng. Độc rỉ theo vết. Bỏ chùm nổ vàng và khói xanh lớn. | `claw` trong `shared/biomeShapes.js` |
| W | Phong Cổ | luồng dài 10,78 m, rộng 3,75 m, 4 m/s | Đàn bọ có cánh bay thành dòng kín bề rộng luồng, kéo theo sương mỏng. Trúng ai thì vài con tách ra bám người đó. | `swarm`, `shoal` |
| E | Vạn Cổ Thực Thiên | r 5,47; 15 đợt cách 1 s | Đàn bọ trào từ đất, bò kín vùng, sương độc thấp là là. Mỗi đợt bọ dồn lên cắn đúng từng nạn nhân. Hết giờ thì chui xuống đất. | `creep`, `swarm`; ý vệt xoáy của `combat/mistForces.js` |
| R | Độc Cổ | 15 nhịp, 15 s | Một con bọ độc bay cong từ tay tới, chui vào ngực mục tiêu. | `homingPath` trong `blocks/duel/homingRibbons.js` |
| D | Thi Cổ | 30 s | Cổ đỏ đen bò sát đất tới, leo lên người rồi lặn vào. | `creep`, `homingPath` |
| F | Tàm Cổ | 12 s; nổ r 4,69 | Tằm nhả sợi tơ nối tay với mục tiêu rồi kéo căng. Khi mất dấu: kén phồng, vỡ, tơ và giọt độc bắn đúng 4,69 m. | `cocoon`, `burst` |
| Z | Vô Ảnh Ma Cổ | r 6,25; 1,5 m/s trong 15 s | Giữ đàn bọ và mạng nhện. Bọ lớn mờ như bóng đi giữa, mạng căng trên các cọc tơ có độ cao, mép đúng 6,25 m. Mỗi giây tơ bật lên trói người trong vùng. | `web`, `snare` |

Khi gồng (1,5 s; Z 1,5 s, S 2 s), mỗi chiêu có đúng loại cổ của nó bò ra từ ống tay, thay đốm xanh chung.

### Chiêu buff

| Phím | Chiêu | Lúc tung | Khi còn hiệu lực | Khi phát huy tác dụng | Khi hết |
|---|---|---|---|---|---|
| T | Hương Cổ, 180 s | Hũ cổ mở, bướm đêm bay ra | 4 đến 5 con bướm đêm bay chậm quanh thân, phấn mỏng | Kẻ địch bị tê liệt: một con lao tới người đó | Bướm bay tản lên |
| G | Yêu Cổ, 180 s, 15 lần | Rết đen bò từ tay lên vai | Tối đa 5 đốt rết quanh ngực, mỗi đốt là 3 lần còn lại | Triệt một trạng thái: rết cắn vỡ hạt màu, hết 3 lần thì mất một đốt | Đốt cuối rụng |
| S | Huyễn Cổ, 8 s | Tơ quấn nhanh thành kén | Kén tơ bán trong suốt, vẫn thấy nhân vật; chạy nhanh thì để lại vài sợi tơ | Tơ ánh lên khi bị đánh | Kén rách từ đỉnh xuống |
| X | Linh Cổ, 30 s | Cổ xanh ngọc lớn dần trong tay, bay sang người nhận | Một con đậu trên vai, cánh rung | Giảm nửa sát thương: cánh xoè chắn một nhịp | Bay lên rồi tan |

Nguồn `D:\VFX`: cánh và gân cánh của `blocks/cinematic/butterflyFlower.js` (T, X), `coil` (G), `cocoon` (S). Buff của đồng đội vẽ bản nhẹ, bằng một nửa số vật.

### Debuff lên kẻ địch

Mỗi dấu chiếm một chỗ riêng trên thân để cùng lúc vẫn đọc được.

| Debuff | Nguồn | Tác dụng | Hình trên kẻ địch |
|---|---|---|---|
| `doc_co` | R | độc mỗi giây, 15 s | **Thân dưới:** 3 đến 4 bọ bò quanh, bọt độc phồng và vỡ đúng mỗi giây, giọt nhỏ xuống |
| `thi_co` | D | ra chiêu thì bị phản đòn, giảm chính xác, 30 s | **Ngực và cổ:** gân máu đỏ thẫm phập phồng; lúc bị phản, gân loé và máu bắn ra |
| `tam_co` | F | độc mỗi 2 s, chịu thêm độc, 12 s | **Lưng và vai:** kén tơ nhỏ lớn dần theo thời gian, căng nhất trước khi nổ |
| `tam_co_d` | F khi có Độc Cổ | chậm 25 % | Tơ quấn cổ chân |
| `tam_co_t` | F khi có Thi Cổ | đánh chậm 25 % | Tơ quấn cổ tay |
| `tam_co_dt` | F khi có cả hai | giảm 20 % sát thương gây ra | Tơ quấn cả tay chân, kén nối với bọ và gân: dấu "đủ bộ" |
| `dot_ndcs_phi_sa` | Q phát động | độc 3 s | Vết cào trên thân rỉ độc |
| `root_huong_co` | T, kẻ đánh mình | tê liệt 2 s | Bướm đêm đậu, phấn phủ, chân cứng lại |
| Độc của W, E, Z (không phải buff) | trúng đòn | 4 nhịp, 1 nhịp, 10 nhịp | Vài con bọ bám và giọt độc đúng số nhịp; Z dùng bọ mờ và sợi tơ |

Khống chế ngẫu nhiên của Thi Cổ (chỉ có khi mang mật tịch) giữ hình khống chế chung, vì mọi phái dùng chung hình đó.
`tam_co_caster` là debuff rơi lên chính người tung, chỉ giữ biểu tượng.

## Phần kỹ thuật

**Khối vẽ mới, dùng lại được cho phái khác**

- `InsectMeshes` và `InsectSwarm`: thân, cánh, chân ít đa giác; vẽ hàng loạt bằng một `MultiMesh`; cánh đập và chân bò tính trong shader. Có các kiểu bọ, bướm đêm, rết, tằm.
- `PoisonShaders`: sương thấp, bọt, giọt, vệt rỉ. Không chuyển nguyên bộ mô phỏng sương của Eteru vì nó giải lưới 8 lớp mỗi khung, quá nặng cho máy yếu.
- `SilkStrands`: sợi tơ, mạng, kén.
- `ClawMarks`: dựng từ lưới `Crescent` và shader `Slash` đã có.

**Nối vào game**

- Thêm mục `buffs` vào `vfx-custom/overrides.json`: id buff → preset, khoá theo dữ liệu, không viết `if` theo chiêu. `BuffFeedback` dùng preset đó thay hình chung và truyền thời gian còn lại, số lần còn lại.
- Preset loại này không tính vào giới hạn 2 hình trên quái nhưng vẫn tính vào tổng 48. Quá tải thì bỏ vật phụ trước, giữ dấu chính.
- E và Z cần nhịp trúng từng người và tín hiệu huỷ vùng. Hiện chỉ chiêu có `ZoneGroup` mới nhận được. Mở điều kiện theo cách chung; nếu phải đổi Core thì có test số chính xác.
- Độc của W, E, Z: dùng sự kiện trúng của host để biết ai dính. Phải kiểm tra máy khách co-op cũng nhận được sự kiện này.
- Phòng thử: thêm tham số `debuff=<id>,<id>` để gắn debuff lên mục tiêu mà không cần host.

Giữ ghi nguồn Eteru (Apache-2.0) trong chú thích code.

## Giai đoạn

| # | Việc | Xong khi |
|---|---|---|
| 1 | **Mẫu để duyệt:** E (đàn bọ, sương độc, cắn từng người) và R kèm debuff `doc_co`. Gồm `InsectSwarm`, `PoisonShaders`, mục `buffs`, tham số `debuff=`. | Người dùng xem trong game và đồng ý |
| 2 | Bộ ba cổ: D, F, vụ nổ Tàm Cổ, các debuff `thi_co`, `tam_co*` | Chụp đủ 5 dấu trên một quái nhỏ và một boss, vẫn đọc được từng dấu |
| 3 | Q, W, `dot_ndcs_phi_sa`, độc của W | Vết cào khớp ba nhịp; bề rộng đàn bọ đúng luồng |
| 4 | Buff T, G, S, X và `root_huong_co` | Đủ bốn pha: tung, giữ, phát huy, hết |
| 5 | Z và độc của Z | Mép mạng đúng 6,25 m, đi đúng 1,5 m/s |
| 6 | Kiểm tra toàn bộ, bổ sung cẩm nang | Đạt mọi tiêu chí dưới đây |

Giai đoạn 4 làm thay phần Cổ Sư của [phase 7 trong kế hoạch buff](../261222-0845-passive-support-skill-visuals/phase-07-skill-visuals-nga-my-thuy-yen-ngu-doc.md). Khi bắt đầu, ghi chú vào phase đó để không làm hai lần.

## Tiêu chí nghiệm thu

- Mỗi chiêu có ảnh trước và sau ở ít nhất ba thời điểm: lấy đà, trúng, tan.
- Bề rộng hình của Q, W, E, F (nổ) và Z khớp vùng trúng, kiểm bằng cọc đặt ngay trong và ngay ngoài mép.
- Debuff biến mất ngay khi bị giải, hết giờ hoặc mục tiêu chết. Nhịp hình khớp nhịp mất máu.
- Nhân vật mang buff vẫn nhìn rõ mặt và vũ khí.
- `castall-smoke sects=ngu_doc` không lỗi shader; build 0 lỗi; toàn bộ test Core đạt.
- FPS trên RTX 3060 đo ở mức Cao và Thấp với E, Z chạy cùng lúc và 10 quái dính đủ bộ cổ. Mục tiêu: từ 120 FPS trở lên ở cả hai mức.
- Mức Thấp (không đèn động, ít hạt) vẫn đọc được mọi dấu.

## Rủi ro

- **Côn trùng dễ thành đốm lộn xộn khi nhìn từ xa.** Làm ít con nhưng to hơn thật, có bóng và nhịp bò rõ. Đây là lý do E làm trước.
- **Nhiều quái dính nhiều debuff.** Gom mọi bọ của một người vào một lần vẽ, giảm số vật theo khoảng cách.
- **Gân máu của Thi Cổ:** không phủ vật liệu lên thân, vì sẽ đụng viền chọn và hình quái Tinh Anh. Dùng dải gân bám trước ngực.
- **Quái cỡ khác nhau:** vị trí tính theo chiều cao model, thử với quái nhỏ và boss lớn.

## Lệch giữa mô tả và dữ liệu (chỉ ghi nhận, không sửa trong kế hoạch này)

- Z: mô tả ghi trừ 10 % sinh lực mỗi giây, JASS không có. Game theo JASS, nên không vẽ hình cho phần này.
- F: mô tả ghi độc mỗi 3 giây, dữ liệu chạy mỗi 2 giây. Hình theo dữ liệu.
- F khi chỉ có Thi Cổ: mô tả nói mục tiêu xuất chiêu chậm 25 %, JASS đặt phần này lên người tung (`tam_co_caster`). Game theo JASS.
- F khi có cả hai cổ: mô tả ghi giảm 25 % sát thương, JASS cộng 20 %. Game theo JASS.

## Kết quả (22/12/2026)

- Người dùng chọn làm toàn bộ một lượt, không qua mẫu; ba nội công bị động không có hình.
- 11 chiêu, 4 buff và mọi debuff trong bảng đã có hình. Cấu hình ở `vfx-custom/overrides.json`; preset ở `GuCastPresets`, `GuZonePresets`, `GuBuffPresets`, `GuDebuffPresets`.
- Test Core 2263 đạt; build 0 lỗi. `castall-smoke sects=ngu_doc:co_su`: 11/12. Linh Cổ (X) không thử được bằng công cụ này vì cần đồng đội.
- `castall-smoke sects=ngu_doc` cả hai nhánh: 17/24. Sáu chiêu hỏng còn lại thuộc nhánh cương thi, không sửa trong đợt này và chưa có mốc cũ để so.
- FPS trên RTX 3060 (phòng thử): E + Z cùng lúc 448 mức Cao, 748 mức Thấp; thêm 10 cọc gỗ mang đủ 6 debuff: 254 và 278.
- Ảnh: `plans/reports/vfx-lab/ndcs-full.jpg`, `ndcs-low.jpg`, `nd4.jpg` đến `nd7.jpg`; ảnh trước khi sửa: `ndcs-goc-1.jpg` đến `-3.jpg`.
- Chưa thử: co-op hai máy, địa hình dốc, máy yếu hơn RTX 3060, quái cỡ nhỏ.

### Bổ sung: Z mạnh hơn

Người dùng thấy Z là chiêu mạnh mà thiếu lực. Đã thêm con Ma Cổ lớn ở tâm vùng (`ShadowWebPreset`, lưới `GuMeshes.Matron`): mỗi giây chồm lên rồi giáng đúng nhịp sát thương, sương đen dội ra mép, móng đâm lên quanh từng người trúng. Vùng, nhịp và số liệu không đổi. Ảnh: `plans/reports/vfx-lab/ndz2.jpg`, `ndz3.jpg`.

Còn yếu theo tự đánh giá, chưa làm: Q, W, R, D, sương của F và E.

## Câu hỏi đã trả lời

1. Ba nội công bị động (01, 02, 12) có cần hình không? **Người dùng chốt: không.** Đề xuất ban đầu cũng là không, vì hiện suốt trận sẽ rối. Riêng Dưỡng Cổ có thể thêm một nhịp ngắn khi Cổ Mẫu sinh sản.
