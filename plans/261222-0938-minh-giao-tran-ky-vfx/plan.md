# Nâng cấp VFX Minh Giáo Trận Kỳ (minh_giao_tb)

Trạng thái: đã làm đủ các chiêu, chờ người dùng xem trong game · Nhánh: master · Tiền đề: hệ preset native đã làm cho Côn Lôn (`game/Presentation/Vfx/Native/`, `vfx-custom/overrides.json` kiểu `"kind": "preset"`).

## Mục tiêu

Chiêu Trận Kỳ trông như trận pháp thật phủ cả vùng sát thương, mỗi hệ có chất liệu riêng (kim loại, nước, cây, lửa, đất), chân thật hơn bản gốc mà không mất những phần bản gốc đã đẹp. Chạy ổn trên RTX 3060 khi có 5 trận cùng lúc (chiêu Z), và vẫn ổn ở mức đồ hoạ Thấp.

## Rút kinh nghiệm từ Côn Lôn (ràng buộc bắt buộc)

- Không dán vòng tròn/ấn chú phẳng xuống đất. Ranh giới vùng thể hiện bằng hiệu ứng có khối và ánh sáng thật chiếu xuống đất.
- Giữ model gốc nào đẹp và có hình cụ thể (như 3 kiếm của chiêu Z Côn Lôn). Ở đây là năm lá cờ trận `MGB_cokim`, `MGB_cothuy`, `MGB_comoc`, `MGB_cohoa`, `MGB_cotho`.
- Màu theo ngũ hành của chiêu, không theo màu môn phái.
- Va chạm vừa phải: rung camera rất nhẹ hoặc không, đèn và tia loé dịu.
- Mỗi preset được kiểm tra trong phòng thử VFX, có ảnh bản gốc và bản mới trước khi đưa người dùng xem trong game.

## Hiện trạng (đã chụp: `plans/reports/vfx-minhgiao/sheet.png`)

| Phím | Chiêu | Model gốc | Nhận xét | Đề xuất |
|---|---|---|---|---|
| Q | Kim Tỏa Trận | `MGB_trankykim` + cờ `MGB_cokim` | Vòng vàng chỉ ~1.3 m, vùng sát thương thật bán kính 7.8 m, 10 đợt × 1 s | Thay vòng bằng trận Kim; giữ cờ |
| W | Huyền Thủy Trận | `MGB_trankythuy` + cờ `MGB_cothuy` | Như trên | Thay vòng bằng trận Thủy; giữ cờ |
| E | Bàn Mộc Trận | `MGB_trankymoc` + cờ `MGB_comoc` | Như trên; bước cờ bị sót lúc port, đã bổ sung theo JASS (L55673) | Thay vòng bằng trận Mộc; giữ cờ |
| R | Nghiệp Hỏa Trận | `MGB_trankyhoa` + cờ `MGB_cohoa` | Như trên | Thay vòng bằng trận Hỏa; giữ cờ |
| T | Thổ Lao Trận | `MGB_trankytho` + cờ `MGB_cotho` | Như trên; bước cờ bị sót lúc port, đã bổ sung theo JASS (L74871) | Thay vòng bằng trận Thổ; giữ cờ |
| G | Phong Binh Lệnh | `MGB_phongbinhlenh` | Một đốm cam nhỏ; chiêu khoá võ công vùng 3.1 m | Thay bằng hiệu ứng phong ấn |
| D | Ngũ Linh Tán Nguyên | `MGB_ngulinhcast`, `MGB_ngulinhfirst`, `MGB_ngulinhmissile7` | Cột sáng ở thức 1 khá ổn; 5 quang cầu mờ, một màu | Tụ khí 5 màu, nổ thức 1, 5 quang cầu ngũ hành có đuôi |
| Z | Quang Minh Ngũ Hành Trận | `MGB_nguhanhaura2` | Gần như không thấy | Hào quang ngũ hành quanh người |
| F | Càn Khôn Nghịch Chuyển | `AIilTarget` | Không thấy gì | Vệt dịch chuyển ở hai đầu |
| X | Phụ Kỳ Lệnh | `vfx/MGB_ngulinhfirst.glb` | Dùng lại cột sáng của D | Giữ nguyên (xem câu hỏi mở) |
| S | Tấn Ảnh Lệnh | không có | Ẩn thân | Không làm |

## Thiết kế

### Một trận pháp (dùng chung cho 5 hệ)

Preset `formation_<hệ>` sống theo `hold` 10 s của bước, gốc ở tâm vùng, bán kính 7.8 m. Gồm 4 lớp:

1. **Ranh giới có khối:** chất liệu của hệ dựng thành vành đứng sát mép vùng, không vẽ vòng phẳng.
2. **Nền trong vùng:** hạt bám đất của hệ rải đều trong vùng, mật độ theo `VfxQualityBudget`.
3. **Nhịp đợt 1 s:** đúng `waveInterval` 1 s, mỗi đợt một sóng lan từ tâm ra mép, kèm đèn đất loé nhẹ.
4. **Ánh sáng thật:** 1 đèn thấp ở tâm (tính vào `MaxLights`), màu của hệ, phập phồng theo nhịp.

Chất liệu từng hệ:

| Hệ | Ranh giới | Nền trong vùng | Nhịp đợt |
|---|---|---|---|
| Kim | Mảnh kiếm vàng trắng cắm quanh mép, xoay chậm, loé cạnh | Bụi kim loại lấp lánh | Mảnh kiếm rung, tia kim quét vào tâm |
| Thủy | Màn sương thấp cuộn ở mép | Mặt nước gợn sóng, giọt nước bắn | Vòng gợn lan ra |
| Mộc | Dây leo mọc lên quanh mép | Lá bay xoáy thấp, bào tử xanh | Dây leo quất, lá bung |
| Hỏa | Lưỡi lửa liếm quanh mép | Than hồng bay lên, mặt đất cháy đỏ (decal) | Hơi nóng phụt, lửa bùng |
| Thổ | Gai đá trồi lên quanh mép | Bụi đất, sỏi nảy | Mặt đất nứt, gai trồi thêm |

### Khối dựng mới cần thêm (dùng chung, không gắn với chiêu cụ thể)

- `NativePalette` cho 5 hệ: Kim, Thủy, Mộc, Hỏa, Thổ.
- **Hạt trộn alpha:** hạt hiện tại đều phát sáng (cộng màu), không làm được khói, bụi, lá hay sương. Cần thêm `SoftParticleBatch` dùng blend mix, có depth fade với mặt đất.
- **Shader lửa:** ngọn lửa billboard dùng nhiễu cuộn lên, tự viết (dự định theo Eteru nhưng thực tế chưa đối chiếu).
- **Shader mặt nước gợn:** vòng gợn lan trên một mặt phẳng mỏng sát đất. Đây là bề mặt nước thật, có phản chiếu và gợn, chứ không phải ấn vẽ.
- **Mesh đứng dùng instance:** mảnh kiếm, gai đá, dây leo. Mesh dựng bằng code, xếp quanh mép bằng MultiMesh.
- `FormationPreset` dùng chung, nhận một spec theo hệ. Đi kèm `NativeVfxPresets`.

### Chiêu khác

- **G Phong Binh Lệnh:** xích vàng bung ra từ tâm và quấn vào mục tiêu trong vùng 3.1 m, rồi khoá lại thành một luồng sáng đè xuống. Không có ấn phẳng.
- **D Ngũ Linh Tán Nguyên:**
  - Khi gồng, năm quả cầu 5 màu xoáy vào tay.
  - Thức 1 nổ sáng tại mục tiêu; giữ cột sáng gốc nếu bản mới không đẹp hơn.
  - Thức 2 là 5 quang cầu theo đúng 5 hướng của bước `sweep`, mỗi quả một hệ, có đuôi. Dùng lại kỹ thuật cầu sét bay, chỉ đổi màu.
- **Z Quang Minh Ngũ Hành Trận:** năm quả cầu ngũ hành bay quanh người, nối với nhau bằng dải sáng mảnh. Đèn thấp chiếu xuống đất đổi màu theo quả gần nhất.
- **F Càn Khôn Nghịch Chuyển:** điểm đi và điểm đến loé sáng xoáy. Cần xác nhận bước VFX hiện có chạy ở cả hai đầu không.

## Các giai đoạn

1. **Khối dựng chung:** palette 5 hệ, hạt trộn alpha, shader lửa, shader nước, mesh instance.
   - Có test Core cho phần toán thuần (phân bố quanh mép, nhịp đợt).
   - Build không lỗi.
2. **Trận pháp:** làm `FormationPreset` với hệ Hỏa trước làm mẫu.
   - Gửi ảnh cho người dùng duyệt, rồi mới làm 4 hệ còn lại.
   - Kiểm tra bước `scale 0.6` của step có làm co preset không. Preset phải phủ đúng 7.8 m.
3. **Chiêu đơn:** G, D, Z, F.
4. **Hiệu năng:** đo FPS khi có 5 trận cùng lúc (chiêu Z) ở mức Cao và mức Thấp; đặt trần hạt mỗi trận nếu cần.
5. **Hoàn tất:** chạy toàn bộ test Core, cập nhật `vfx-custom/README.md` (kiểu `preset` và danh sách preset), báo cáo.

## Tiêu chí hoàn thành

- Vùng hiệu ứng của 5 trận khớp bán kính sát thương 7.8 m (sai lệch dưới 10%) và sống đúng 10 s.
- Nhịp sóng khớp chu kỳ 1 s của đợt sát thương.
- Không có vòng/ấn phẳng nào trên mặt đất.
- Năm lá cờ gốc vẫn hiển thị.
- 5 trận cùng lúc giữ được 60 FPS trên RTX 3060 ở mức Cao, và không tụt dưới 30 FPS ở mức Thấp trên cùng máy.
- `dotnet test game/Core.Tests` đều qua; build `game/VLKT.csproj` không lỗi.

## Rủi ro

- Năm trận × nhiều người chơi trong co-op có thể tốn GPU. Giảm bằng ngân sách theo mức đồ hoạ, mỗi trận có một trần hạt, và đèn tính chung vào `MaxLights`.
- Nhịp sóng 1 s tính từ lúc hiệu ứng sinh ra, không nối với tick sát thương thật. Nếu lệch thấy rõ, cần một sự kiện từ Core báo đợt.
- Hạt trộn alpha nhiều lớp chồng nhau dễ bị lỗi thứ tự vẽ.

## Câu hỏi mở

1. Không vẽ vòng phẳng thì người chơi vẫn cần nhìn rõ mép vùng 7.8 m để đứng trong hay ngoài. Ranh giới có khối như trên có đủ, hay bạn muốn thêm một viền rất mờ trên đất?
2. Năm lá cờ gốc: giữ nguyên, hay chỉ thêm ánh sáng và hạt quanh cờ?
3. Phụ Kỳ Lệnh (X) đổi ngũ hành theo trận gần nhất. Có muốn hiệu ứng đổi màu theo hệ đó không? Việc này cần Presentation biết hệ được chọn.

## Kết quả

- Đủ 5 trận, 5 kiểu gồng, G, D, Z, X, F, S và Quang Minh Bút Pháp (đạn bị sót lúc port, bổ sung theo JASS `zdj`/`hv86`).
- Đo 5 trận cùng lúc trong phòng thử, RTX 3060, 1920x1080:
  - `[BENCH] Q,W,E,R,T High (1919.5139, 1055) fps=263 ms=3.80 worst=29.5 process=4.89ms draws=71`
  - `[BENCH] Q,W,E,R,T Low (1919.5139, 1055) fps=463 ms=2.16 worst=16.8 process=3.17ms draws=51`
- Test Core 2246 đạt; `castall-smoke sects=minh_giao` 24/24.
- Chưa kiểm tra: co-op, máy yếu hơn 3060, trận trên địa hình dốc.
- Câu hỏi mở 3 (X đổi màu theo hệ) vẫn để ngỏ.

## Vòng nâng cấp thứ hai (cho ngang Côn Lôn)

- Kim: thép có phản chiếu, kiếm khí lưỡi liềm và loạt kiếm rơi mỗi đợt. Mộc: rào cành leo đan, rêu, rễ gai quật mỗi đợt. Thổ: đá nhiều sắc độ, khe nứt, gai lan từ tâm, bụi dày.
- Thủy: bọt và giọt nước ở mép. S: cột khói xoáy. F: hai luồng âm dương. Bút Pháp: nét mực bút lông.
- Đo lại 5 trận: 258 FPS mức Cao, 300 FPS mức Thấp (cùng điều kiện). Test Core 2246 đạt.

## Đòn vào từng nạn nhân và trận bị huỷ

- Bán kính 7,8125 m đúng bản gốc (JASS `GroupEnumUnitsInRange` 500, xét theo tâm đối tượng). Trước đây hình bị phóng 1,6667 lần (rộng 13 m) do tưởng scale 0,6 của bước gốc có tác dụng; đã bỏ, mép ngoài hàng rào nay đúng bằng bán kính, lệch thì game in cảnh báo.
- Host báo `zoneend` khi trận bị huỷ (đặt trận thứ 3, người đặt tử vong, reset); hình và cờ tắt theo, như JASS xoá hiệu ứng.
- Kim, Mộc, Hỏa, Thổ vẽ đòn tại vị trí từng nạn nhân (tối đa 12 người mỗi đợt, mức Thấp 6); Thủy vẫn toả liên tục.
- Hình nộm thử số 2 và 3 cách tâm 8,00 m khi trận nhắm hình nộm 1, nên không trúng; đã dời còn 7 m.
- Đo 5 trận, 6 nạn nhân mỗi trận (1800x1012): 299 FPS mức Cao, 508 FPS mức Thấp.

## Bổ sung từ D:\VFX

Cột lửa nhiều vỏ (Hỏa), vương miện nước (Thủy), hố đất vỡ (Thổ), kiếm khí mới (Kim) chuyển từ Eteru. Kim bỏ ba thanh kiếm đâm địch theo yêu cầu, chỉ còn kiếm khí. Mộc giữ nguyên. Đã qua 2250 test Core, castall-smoke 24/24.
