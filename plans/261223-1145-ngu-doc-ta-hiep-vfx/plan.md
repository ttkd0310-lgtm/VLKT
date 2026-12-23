# Làm mới VFX Ngũ Độc Tà Hiệp (ngu_doc:ta_hiep, mã ngu_doc_02 đến _14)

Trạng thái: đã làm xong các giai đoạn, chờ người dùng xem trong game, chưa commit · Tạo: 23/12/2026
Đọc trước: [cẩm nang làm mới VFX](../../docs/specs/vfx-cam-nang-lam-moi-mon-phai.md). Kế hoạch này thay phần Tà Hiệp trong [vfx-buff-chu-dong.md](../../docs/specs/vfx-buff-chu-dong.md) (bản đó còn dùng khí tím).

## Kết quả

- Ảnh: `plans/reports/vfx-ta-hiep/moi-*.jpg`. Trong game: 12/12 chiêu đạt (11 chủ động và Khinh Công). Test Core: 2485 đạt.
- Hai Godot trên cùng một máy: máy khách thấy hình trên Cương Thi, vết thương trên quái, đòn Quỷ Vương, phong ấn.
- FPS 1080p: Cương Thi mang D, S, F đánh 8 mục tiêu 453 đến 482 (Cao), 508 đến 512 (Thấp); ba đám E và 10 quái mang debuff 395 (Cao), 614 (Thấp). Chưa đo gộp Z với E, S trong một cảnh.
- Còn ngỏ: lần đầu gọi Z trong phòng thử có một khung hình 148 ms, chưa rõ nguyên nhân. Không làm rung màn hình cho Z vì game chưa có chức năng này.
- Chưa làm: mỗi Cương Thi mới xem ảnh đòn, chưa chụp riêng ảnh dáng cho đủ 19 con; chưa đối chiếu ảnh ban đêm.

## Kết luận chính

Phái này không chỉ thiếu hình đẹp. **Phần lớn chiêu tác động lên Cương Thi, mà game chưa vẽ gì lên Cương Thi.** Phải nối ba đường dữ liệu và trích một model trước, rồi mới làm hình.

| # | Lỗ hổng | Bằng chứng | Chiêu bị ảnh hưởng |
|---|---|---|---|
| 1 | Client bỏ qua mọi buff trên thú triệu hồi | `MainController.cs:1204` chỉ nhận `M_` và `P_`, thú là `C_` | D, S, F |
| 2 | Đòn của thú và khói độc quanh thú không có hình | Host gửi mã `pet_attack`, `pet_aura`; `SkillVfxDirector.OnHit` không tìm thấy chiêu nên thoát. Sự kiện cũng không ghi thú nào đánh | T, G, Z, S |
| 3 | Quỷ Vương của Z không có model | `CuongThi.cs:26` trỏ tới `NDTH_quyvuongnew.glb`, file này không có trên đĩa; game vẽ một viên nhộng màu vàng. **File gốc có trong map (343 KB)**, chỉ chưa được trích | Z |
| 4 | Port gán sai hoặc sót hình | Đối chiếu JASS, xem bảng dưới | E, R, D, S, F, G, Z |

## Hợp đồng

**Kết quả cần đạt**

- 11 chiêu chủ động (Q W E R T D S F G Z X) có hình riêng, đúng chất tà phái luyện thi, khác hẳn Cổ Sư.
- Độ chi tiết và lực ngang Côn Lôn Thiên Sư và Minh Giáo Trận Kỳ, theo thước đo ở mục "Chuẩn chất lượng". Không so độ sáng: phái này tối và lạnh.
- Nhìn Cương Thi là biết nó đang mang D, S hay F; nhìn kẻ địch là biết ai bị Q chỉ định.
- Đòn của Oán Hồn (G) và Quỷ Vương (Z) hiện trên đúng từng người trúng.

**Ràng buộc**

- Không đổi sát thương, tầm, thời gian hay luật. Chỉ thêm trường mạng tuỳ chọn để vẽ.
- Không vòng tròn hay ấn phẳng dưới đất, không tím neon, va chạm nhẹ, hình rộng bằng vùng sát thương.
- Không vẽ sợi dây mảnh; vẽ hiệu ứng, không vẽ đạo cụ. Mỗi chiêu một cách riêng.
- `NDTH_thoithitakhi` và `NDTH_cast` dùng chung với Cổ Sư, nên chỉ thay theo `steps`, không thay theo `models`.

**Ngoài phạm vi:** bị động 01, 03, 06 (quy tắc cố định), Khinh Công, âm thanh, cân bằng.

## Hiện trạng

Ảnh trong `plans/reports/vfx-ta-hiep/`: `ndth-hien-tai-1.jpg`, `ndth-hien-tai-2.jpg` (game hiện nay), `ndth-co-muc-tieu.jpg` (W, E có mục tiêu), `ndth-goc-model.jpg`, `ndth-goc-model-2.jpg` (model gốc), `ndth-thu-trieu-hoi.jpg` (bốn thú tiêu biểu).

| Phím | JASS vẽ gì | Game đang vẽ gì | Giữ ý nào của bản gốc |
|---|---|---|---|
| T | Bùa vàng và mây trắng khi thi thể đứng dậy | Đốm xanh dưới chân **người tung** | Lá bùa. Bỏ vòng xanh trắng và mây loá |
| Q | Dấu trên đầu mục tiêu | Đốm xanh dưới chân người tung | Dấu bám trên mục tiêu |
| E | Một đám khói `khoidoc3` sống 10 s; nổ xác dùng `burst` | Cột đen của **chiêu Z**, lặp 10 lần | Khói cuộn thấp. Bỏ vàng chanh neon |
| W | 6 lưỡi đao khí, trúng có tia | Đúng như gốc | Lưỡi cong đen có đuôi độc. Bỏ xanh neon và vệt đỏ dưới đất |
| R | Khí trên ngực người tung; mỗi giây một nhịp trên đầu Cương Thi | Một đốm xanh dưới chân người tung | Nhịp hút mỗi giây |
| D | Hào quang buff trên Cương Thi | Đốm xanh dưới chân người tung | Không có |
| S | Khói độc quanh Cương Thi, `tadoccong` trên người bị độc | Đốm xanh dưới chân người tung | Khói đi theo Cương Thi |
| F | Hào quang buff trên Cương Thi | Đốm xanh dưới chân người tung | Hai tay rực khí |
| G | Bùa và mây trắng tại chỗ Oán Hồn hiện | Cùng hình đó, nhưng dưới chân người tung | Lá bùa |
| Z | Cột đen một lần khi gồng, một lần lúc hiện; `vothienbuff3` lúc biến mất; đỏ nổ trên từng người trúng | Cột đen lặp 15 lần tại một chỗ | Cột âm khí đen, đầu lâu, ánh đỏ: bản gốc đẹp nhất phái. Bỏ ấn tròn |
| X | Đốm xanh trên thi thể | Gần đúng | Không có |

Tên hai model hào quang của D và F chưa tra ra (nằm trong dữ liệu ability); tra ở giai đoạn 0.

## Ba hướng đã cân nhắc

| Hướng | Dựa vào giả định | Hỏng trước tiên khi | Đánh giá |
|---|---|---|---|
| A. Gắn lại đúng model gốc bị sót | Model gốc đủ đẹp | T, G loá trắng cả màn hình; E và W neon; Z có ấn tròn phẳng: đúng những thứ đã bị chê | Rẻ nhất, không đạt gu |
| B. Chỉ làm hình lúc tung, quanh người chơi | Người chơi nhìn nhân vật mình | Buff kéo dài 30 đến 300 s trên Cương Thi vẫn vô hình | Bỏ sót nửa phái |
| **C. Lấy Cương Thi làm trung tâm** | Nối được ba đường dữ liệu | Sự kiện mạng thiếu mã thú: đã biết, xử lý ở giai đoạn 0 | **Chọn** |

Hướng tốt hơn yêu cầu ban đầu: C rộng hơn "đổi hình kỹ năng" vì có thêm phần nối dữ liệu. Không có phần đó thì D, S, F, G và Z không thể có hình đúng.

## Chất liệu của phái: thi khí, âm hỏa, đất mộ, linh phù

Cổ Sư là sinh vật sống nhỏ (bọ, tơ, kén). Tà Hiệp là **thứ đã chết bị đánh thức**: nặng, lạnh, bò sát đất.

| Thành phần | Màu | Nghĩa | Dùng ở |
|---|---|---|---|
| Thi khí | xám xanh rêu, đục, nặng | xác và độc | E, S, X |
| Âm hỏa (lửa ma) | lõi trắng nhạt, viền lam lục nhạt | hồn bị điều khiển | T, Q, D, R |
| Huyết sát | đỏ thẫm gần đen | cuồng bạo | F, Z |
| Âm khí | đen mực, mép xám | địa ngục | W, G, Z |
| Linh phù | giấy vàng úa, chữ son, cháy từ mép | lệnh của người luyện thi | chỉ T, G, X, tồn tại dưới 1 s |
| Vật có khối | đất mộ nâu đen ẩm, đá đen cạnh sắc, dịch độc sánh có phản chiếu | mồ mả, lòng đất | E, T, W, Z |

Khói không được là lớp duy nhất của chiêu nào trong nhóm chủ lực (Z, E, W, T): Trận Kỳ đẹp nhờ vật có khối, Côn Lôn nhờ nguồn sáng rõ. Khói xám đen đứng một mình sẽ thành vệt bẩn.

Độ sáng thấp hơn Côn Lôn và Nga My: tà khí hút sáng. Chỉ mắt thú và lõi âm hỏa được rực.

## Chuẩn chất lượng

Mỗi chiêu phải đạt đủ năm điểm trước khi đưa người dùng xem:

1. **Đủ lớp.** Nhóm chủ lực (Z, E, W, T) có ít nhất ba lớp: vật có khối bắt sáng, khí, ánh sáng thật. Nhóm hỗ trợ (Q, R, D, S, F, G, X) có ít nhất hai lớp, gọn hơn.
2. **Một chi tiết riêng** mà không chiêu nào khác trong game có (bảng dưới).
3. **Đủ ba nhịp:** lấy đà, trúng hoặc phát huy, tan. Không hiện ra hay biến mất đột ngột.
4. **Đúng người, đúng vùng:** đòn hiện trên người trúng, mép hình khớp vùng sát thương.
5. **Đứng cạnh phái chuẩn không kém:** ghép một ảnh cùng góc máy, cùng ánh sáng, với chiêu cùng loại của Côn Lôn hoặc Trận Kỳ. Kém ở điểm nào thì ghi rõ và sửa, rồi mới sang chiêu sau.

| Phím | Chi tiết riêng | So với |
|---|---|---|
| E | Dịch độc sánh dâng trong khe đất; xác phồng rồi vỡ | Trận Thổ và Thủy của Trận Kỳ |
| W | Lưỡi đao đen có thân, cạnh phản chiếu, nhát cuối chữ X | Kiếm khí trận Kim |
| T | Đất mộ vỡ tảng, xác bật dậy | Trận Thổ |
| Z | Vuốt đá đen quanh khe nứt, đỏ hắt từ dưới lên Quỷ Vương | Chiêu trấn phái của Côn Lôn |
| G | Bầy hồn xuyên qua người | Loạt sét liên tiếp của Côn Lôn |
| X | Thi khí nén vào lá bùa, vết cháy liền lại | Chiêu gồng của Côn Lôn |
| Q R D S F | Lửa ma trên đầu; hồn bay về; mắt và tay; chân; lưng và vai | Chiêu buff của Côn Lôn và Trận Kỳ |

## Thiết kế từng chiêu

Bán kính tính bằng mét, đã đổi từ dữ liệu game, chưa cộng mật tịch.

### Chiêu đánh

**W · Vạn Độc Đoạt Mệnh Đao** — 5 lưỡi cách 0,2 s, rồi lưỡi thứ 6 ở 1,4 s mạnh gấp đôi. Bay 18 m/s, dài 10,94, rộng 3,125.
- Lưỡi đao khí **đen có thân dày**, cạnh vát bắt sáng như thép tôi, mép mỏng ánh lục xám, đuôi là khói xé rách. Năm lưỡi đầu nghiêng luân phiên trái phải, lệch cao thấp như song đao múa.
- Lưỡi 6: hai lưỡi bắt chéo chữ X, cùng bề rộng nhưng dày và cao hơn. Khoảng nghỉ trước đó khói rút về tay.
- Trúng: vết chém đen trên thân, giọt độc văng theo hướng bay. Âm Phong Bát Diện (`dot_ndth_am_phong`, 3 s): khói đen rỉ từ vết chém đúng ba nhịp.
- Khối: `Slash` + `Crescent`, `Smoke`, `Drop`. `D:\VFX`: `blocks/combat/crescentWave.js`, `blocks/combat/ribbonSlash.js`.

**E · Thi Độc Thuật** — r 2,34, 10 đợt cách 1 s. Hồi chiêu 4 s nên thường có 3 đám cùng lúc.
- Đất trong vùng nứt thành khe có vách sâu, **dịch độc sánh, có phản chiếu, dâng lên trong khe**. Đất rìa khe ẩm và sẫm lại. Khe thưa và lệch cỡ, không ghép thành vòng tròn.
- Khói trào lên từ các khe đó, cuộn chậm, nặng, cao tới gối, mép khói đúng 2,34. Bọt độc nổi rồi vỡ.
- Mỗi giây khói **dâng lên bám ngực từng người trong vùng** rồi tụt xuống.
- **Thi Bộc Thuật** (nổ Cương Thi máu từ 20 % trở xuống, r 3,91): xác phồng 0,15 s, vỡ thành thi khí và mảnh đất, khói phụt sát đất tới mép 3,91, rồi để lại đám khói đậm gấp đôi. Không loé trắng, không vẽ máu thịt.
- Khối: `Crater`, `Water` (đổi màu dịch độc), `Rock`, `Smoke`, `Ground`, `Bubbles` và `Mist` của `GuPreset`. `D:\VFX`: `combat/mist.js`, `combat/mistForces.js` (chỉ lấy vệt cuộn, không lấy bộ mô phỏng vì quá nặng).

**Z · Vô Thiên Ma Công** — trấn phái. Gồng 3 s, Quỷ Vương hiện trước mặt 2,34 m, sống 15 s, đánh mỗi 0,5 s, r 2,34 quanh mục tiêu, không thể bị đánh.
- **Gồng:** trời quanh người tối dần, âm khí đen rút từ đất lên thành các dải dọc như bản gốc. Đất nứt, khe hắt đỏ thẫm, bề rộng khoảng 3 m, không có ấn tròn.
- **Vuốt đá đen** cạnh sắc trồi quanh khe nứt, lệch cỡ, nghiêng vào trong như bàn tay khổng lồ; ánh đỏ từ khe hắt lên mặt trong của vuốt và lên Quỷ Vương. Vuốt chỉ đứng ở chỗ hiện hình và rút xuống sau khoảng 2 s, để không bị hiểu là vùng sát thương.
- **Hiện hình:** cột đen vỡ từ trên xuống, để lộ Quỷ Vương. Một nhịp rung rất nhẹ, một lần.
- **Khi tồn tại:** chân tan vào khói đen, mắt đỏ, vệt âm khí kéo theo khi lao tới mục tiêu mới.
- **Cửu U Sách Mệnh Đao, mỗi 0,5 s:** một nhát đao đen viền đỏ quét đúng vùng 2,34, góc chém đổi theo nhịp; mỗi người trúng có một vết nứt đen đỏ trên thân. Dư âm dưới 0,35 s để 30 nhát không chồng thành khối đặc.
- **Hết:** tay khói từ khe đất kéo Quỷ Vương xuống, đất khép lại. Chủ chết thì chạy đoạn này ngay.
- Khối: `Spike` và `Rock` với `SolidLook`, `Soul`, `Slash`, `Ground`, `Smoke`, đèn đỏ. Mới: `AbyssRise`, `ReaperCleave`. `D:\VFX`: `blocks/atmosphere/vortexSingularity.js` (lõi tối hút sáng), `blocks/ground/groundCrack.js`.

### Chiêu triệu hồi và điều khiển

**T · Ngự Thi Thuật** — gồng 1,5 s, tìm thi thể trong r 3,125, biến thành Cương Thi.
- Gồng: âm hỏa le lói trên **thi thể**, thi khí bò về phía nó.
- Xong: lá bùa cháy rơi vào ngực xác, âm hỏa chạy dọc thân. **Đất mộ quanh xác vỡ thành tảng, bật lên rồi rơi lại**, xác bật dậy giữa bụi đất, mắt loé một nhịp.
- Không có thi thể hoặc thiếu Tà Linh: khói xì tắt, không vẽ như thành công.

**Q · Dẫn Hồn Tà Chú** — chỉ định mục tiêu cho Cương Thi; ra đất trống trong 12,5 m thì gọi thú tới điểm đó.
- Trỏ kẻ địch: một đốm âm hỏa bay từ tay tới, thành **ngọn lửa ma lơ lửng trên đầu mục tiêu**, nhỏ, cháy chậm, tồn tại tới khi bỏ chỉ định. Mỗi lần Cương Thi đánh trúng, lửa bùng một nhịp.
- Trỏ đất trống: âm hỏa rơi xuống điểm đến, cháy 0,8 s rồi tắt.

**G · Tà Linh Đại Pháp** — gọi Oán Hồn trước mặt 3,125 m.
- Oán Hồn đã có áo choàng và tóc trắng đẹp, nên chỉ thêm lớp quanh. Gồng: các bóng hồn xám trồi từ đất, bị hút vào một điểm. Hiện: bùa cháy, hồn chập lại thành thân.
- **Đòn đánh** (2 đợt, ở 0,6 s và 1,2 s, r 3,91 quanh mục tiêu): bầy bóng hồn lao xuyên qua từng người trúng, đợt sau ngược hướng đợt trước. Khác Quỷ Vương là chém.
- Khi tồn tại: vạt áo rỉ khói mờ, rất ít.

**X · U Minh Phong Ma Quyết** — gồng 1,5 s, phong ấn thi thể trong r 3,125 thành Thi Phù.
- Ngược với T: thi khí từ xác bị rút lên, cuộn chặt dần rồi **nén vào lá bùa**. Bùa đang cháy thì liền lại và bay về tay.
- Thất bại (không đủ bậc, đầy hành trang): bùa cháy rụi, khói tan.

### Chiêu lên Cương Thi

Mỗi buff một chỗ trên thân, để cả ba cùng lúc vẫn đọc được.

| Phím | Buff | Lúc tung (gồng 2 s) | Trên Cương Thi | Khi hết |
|---|---|---|---|---|
| D | Thôi Thi Tà Khí, 300 s, tăng lực đánh | Âm hỏa tụ hai tay người tung, bắn sang thú | **Mắt và tay trước:** mắt sáng, âm hỏa mỏng quanh hai tay; bùng khi thú ra đòn. Có Tam Âm Nghịch Nguyên thì ba đốm lửa | Lửa lụi từ tay lên mắt |
| S | Tà Độc Công, 180 s, độc mỗi giây r 7,81, tối đa 10 người | Thi khí từ tay trườn sát đất tới thú | **Chân:** khói đặc quanh chân, tua khói mỏng bò ra tới 7,81. Mỗi giây khói liếm lên từng người trúng | Khói lắng xuống đất |
| F | Thi Liệt Ma Công, 30 s, cuồng bạo | Người tung vỗ hai tay, huyết sát phóng thẳng vào ngực thú | **Thân:** hơi đỏ đen bốc từ lưng và vai, vệt khí khi chạy. Có Ngũ Thể Bất Tề thì hơi dày hơn | Hơi đỏ nguội thành xám |

- S rộng 7,81 m và luôn bật nên phải rất thưa: 7 đến 9 tua khói lệch cỡ, không phủ kín, không vẽ mép tròn.
- Hào quang tốc đánh, tốc chạy 14 m của D và F không có hình vùng, vì dễ bị hiểu là vùng sát thương.

**R · Âm Tà Hấp Hồn Khí** — vận công 10 s, mỗi giây rút máu tối đa của Cương Thi để hồi cho chủ.
- Mỗi giây một **bóng hồn nhỏ** thoát khỏi đầu Cương Thi, lượn cong về ngực người tung rồi tan thành nhịp sáng nhạt. Là khói có thân, không phải sợi dây.
- Thú không đủ máu để rút: không có hồn nào bay. Ngắt vận công thì hồn đang bay tan tại chỗ.
- Tự thiền (không có Cương Thi): chỉ còn thi khí mỏng quanh người.
- `D:\VFX`: kiểu `drain` trong `shared/spirit/gestures.js`, `blocks/duel/homingRibbons.js` (đường cong).

### Bản thân Cương Thi

Ảnh dáng: `ndth-cuong-thi-1.jpg`, `ndth-cuong-thi-2.jpg`, `ndth-thu-trieu-hoi.jpg` (số trong ảnh là bậc). Model đẹp và cụ thể nên giữ nguyên. Vấn đề: **trông chúng như quái còn sống**, giống hệt con boss gốc, không có dấu hiệu nào là xác bị điều khiển.

**Dáng xác sống, chung cho 19 loại, luôn có:**
- Màu da và áo nhạt, ngả xám lạnh khoảng 25 %, vẫn nhận ra màu gốc (Hỏa Kỳ Lân vẫn đỏ, Băng Thú vẫn xanh).
- Hai đốm âm hỏa rất nhỏ ở mắt, mờ. Buff D làm chính hai đốm này bùng sáng, nên không tranh chỗ.
- Bước đi rơi bụi đất mộ và để lại chút thi khí ở chân, tan trong 0,5 s. Đứng yên thì gần như không có gì.
- Không vẽ vòng dưới chân, không khói phủ thân, không dây nối với chủ.

**Vòng đời:**

| Lúc | Hình |
|---|---|
| Đứng dậy (T) | Đất mộ vỡ, âm hỏa chạy từ ngực ra tứ chi, màu sống rút khỏi da |
| Máu từ 20 % trở xuống (nổ được bằng E) | Thi khí rỉ đặc từ vết nứt trên thân, báo là dùng được Thi Bộc Thuật |
| Chết | Âm hỏa ở mắt tắt trước, thân đổ xuống và **xác nằm lại 90 s**, T gọi dậy được, X phong ấn được |
| Xác đang nằm | Hiện rõ dáng con thú, đất quanh xác hơi trũng và sẫm. Riêng chủ thấy một đốm âm hỏa nhỏ chập chờn trên ngực: xác này gọi dậy được |
| Xác còn 10 s | Đốm lửa yếu dần, thân bắt đầu mục và lún |
| Xác hết 90 s | Chìm hẳn vào đất, không để lại gì |
| Gọi dậy lại (T) | Cùng hình đứng dậy, nhưng nhanh hơn vì đất đã vỡ sẵn. Thú dậy đầy máu, không còn buff D, S, F cũ |
| Nổ xác bằng E | Vỡ tan, **không để lại xác** (luật game), nên phải nhìn khác hẳn cái chết thường |

Luật đã có sẵn trong game (`TickSummons`, `CuongThiRules.CorpseSeconds = 90`, `RemovePet`), không cần sửa Core. Oán Hồn và Quỷ Vương không để lại xác. Gọi con mới khi con cũ còn sống thì game từ chối, nên không có hình thay con.

### Xác boss để làm Thi Phù

| | Bản gốc | Game trước khi sửa |
|---|---|---|
| Boss phong ấn được | 18 boss thế giới mang ability `T6aG` (Tạo Thi Phù) | Đúng 18 boss đó (`CuongThiData.SealTiers`) |
| Xác tồn tại | Khoảng 90 s: phân loại `tauren` (boss) nên không bị trigger dọn xác xoá (`zzm82`); `DecayTime` 2 s + `BoneDecayTime` 88 s | **1,6 s** (`HandleMobKilled`), rồi `CoopWorldBosses` xoá hẳn boss |
| Ai phong ấn được | Bất kỳ Tà Hiệp nào đủ cấp, không cần là người hạ boss | Như gốc |
| Sau khi phong ấn | Xác biến mất, mỗi xác một Thi Phù | Chỉ đánh dấu `CorpseSealed`, chưa ẩn xác |
| Không đủ cấp | Xác còn nguyên | Như gốc |

X gồng 1,5 s nên với 1,6 s người chơi gần như không thể phong ấn boss. **Lỗi luật này đã sửa ngày 23/12/2026** (mục 11 phần kỹ thuật).

Hình: xác boss nằm nguyên dáng, giữ màu, có thi khí mỏng rỉ ra. Chỉ Tà Hiệp thấy dấu lá bùa mờ trên ngực, báo là phong ấn được. Phong ấn xong thì xác bị rút hết khí, xẹp xuống rồi biến mất. Hết giờ thì mục và chìm vào đất. T không gọi dậy trực tiếp xác boss: phải phong ấn thành Thi Phù, dùng Thi Phù đặt xác ra, rồi mới dùng T.

### Đòn của 19 loại Cương Thi

T gọi ra chúng nên người chơi nhìn đòn này nhiều nhất, mà hiện chỉ có số sát thương. Mỗi con có **một hình đòn riêng hợp với dáng và chiêu gốc của nó**, ghép từ sáu kiểu dựng chung để không phải viết 19 bộ code. Bán kính và số đợt lấy từ `CuongThiAttacks.ByUnit`.

| Bậc | Cương Thi | Hệ, vùng, số đợt | Hình đòn | Kiểu |
|---|---|---|---|---|
| 1 | Độc Vĩ Hạt | vô hệ, một mục tiêu | Đuôi chích xuống, giọt độc văng | vết trúng |
| 2 | Cá Sấu Chúa | vô hệ, r 1,56 | Hàm ngoạm, hai vết răng khép lại, bụi hắt | vết trúng |
| 3 | Hoàng Hổ Vương | vô hệ, r 1,56, 2 đợt | Hai cú vả, mỗi cú ba vệt vuốt, đợt sau ngược chiều | vết trúng |
| 4 | Thực Nhân Thảo | độc, r 1,56, 3 s | Phun dịch độc sánh, bắn toé, bọt sủi trên người trúng | nổ tại đích |
| 5 | Mị Ảnh Hồ Ly | Kim, r 2,34, 2 đợt | Mảnh sáng vàng nhạt quét như chùm đuôi cáo | nổ tại đích |
| 6 | Độc Giác Băng Thú | Thủy, r 3,13 | Húc sừng, gai băng trồi từ tâm ra mép | trồi từ đất |
| 7 | Như Hoa | vô hệ, r 3,91 quanh thú, 2 đợt | Dậm chân, đất rung thành hai đợt bụi thấp | sóng quanh thú |
| 8 | Lam Ngọc Châu | Thổ, 3 tia ±15° | Ba vệt đá nhọn chạy trên mặt đất | tia thẳng |
| 9 | Kiếm Vương | Kim, một mục tiêu, 3 lần | Ba nhát kiếm nhanh, ba góc khác nhau | chém |
| 10 | Bắc Lục Lâm Minh Chủ | Thổ, r 4,69 quanh thú, 2 đợt | Nện chùy, đất nứt, đá tảng bật lên | sóng quanh thú |
| 11 | Hỏa Kỳ Lân | Hỏa, r 3,91, 3 đợt | Phun lửa có thân, ba cột lửa bùng nối nhau | trồi từ đất |
| 12 | Ngô Việt Lão Tổ | Thủy, 3 tia ±15°, hút nội lực | Ba kiếm khí nước; giọt lam rời khỏi người trúng | tia thẳng |
| 13 | Lãnh Hương Lăng | Âm, r 3,91, 3 đợt | Dải lụa đỏ sẫm bản rộng quét xoáy, sương lạnh | chém |
| 14 | Huyền Giác | Mộc, r 3,91, 3 đợt, thú hồi máu | Rễ già trồi quấn chân; đốm xanh bay về thú | trồi từ đất |
| 15 | Thương Thần Doanh Thiên | Hỏa, một mục tiêu, 4 lần trong 0,48 s | Bốn mũi thương đâm dồn, lửa ở mũi | chém |
| 16 | Địa Sát Cuồng Thi | Âm, r 6,25 quanh thú, thú hồi máu | Nện cột gỗ, sóng âm khí đen; hồn nhỏ từ người trúng bay về thú | sóng quanh thú |
| 17 | Phi Thường Đạo Nhân | Âm, r 3,91, 3 đợt trong 0,6 s | Nét mực đen vung từ bút lớn trên tay | chém |
| 18 | Tiêu Thiên Hựu | Kim, r 4,69 quanh thú, 3 đợt trong 0,6 s | Quét thương trọn vòng ba lần, lưỡi thép sáng | chém |
| 19 | Thi Hoàng | Mộc và độc, r 3,13, độc 4 s | Tay thi độc trồi từ đất chụp lấy từng người, để lại vết độc | trồi từ đất |

- **Bậc cao thì hoành tráng hơn:** bậc 1 đến 7 gọn, một lớp chính; bậc 8 đến 14 thêm vật có khối; bậc 15 đến 19 đủ ba lớp. Bậc 19 (Thi Hoàng) là đỉnh, nhưng vẫn dưới Quỷ Vương của Z.
- **Nhịp nhanh nên hình phải ngắn:** thú đánh mỗi 0,8 đến 1,8 s. Dư âm dưới 0,5 s, không rung camera.
- **Khống chế** (choáng, phong bế, chậm, tê liệt) dùng hình có sẵn của game, không vẽ lại.
- **Hệ giữ màu thật** của lửa, nước, đá. Chất Tà Hiệp nằm ở dáng xác sống, không phải phủ màu lên đòn.

## Phần kỹ thuật

1. **Trích model:** `NDTH_quyvuongnew` bằng `AssetResolver` và `convertMdxToGlb` có sẵn, thêm vào script trích để lần sau không sót. `data/` không vào git, nên phải kiểm tra gói dữ liệu phát hành có file này.
2. **Cỡ thú:** mọi thú đang bị ép về cùng chiều cao 1,68 m, nên bọ cạp cao bằng người còn Địa Sát Cuồng Thi bị thu nhỏ, và vũ khí giơ cao cũng bị tính vào chiều cao. Đổi sang chiều cao riêng cho từng loại, dựa trên tỉ lệ model gốc và chặn trên dưới. Quỷ Vương theo tỉ lệ gốc × 1,2. Chỉ đổi hình, không đổi va chạm.
3. **Buff trên thú:** nhận thêm `C_` trong `UpdateBuffFeedback`. Khoá thú phải đổi đúng sang mã thực thể, và máy khách co-op phải nhận được.
4. **Dấu của Q:** `SetDanHonMark` gọi thẳng `Buffs.Apply`, có vẻ không phát sự kiện buff, nên máy khách sẽ không thấy dấu. Kiểm chứng rồi phát sự kiện.
5. **Đòn của thú:** thêm trường tuỳ chọn mã thú và loại thú vào `StrikeRecord` và `HitEventDto`. `SkillVfxDirector` có nhánh riêng cho `pet_attack`, `pet_aura`, tra preset trong mục mới `pets` của `overrides.json` (khoá theo mã đơn vị). Không viết `if` theo chiêu. Hai loại bắn tia (`n00A`, `n00E`) cần thêm hướng, vì sự kiện hiện chỉ có tâm.
6. **Nhịp rút của R:** thêm loại `BuffProcKind` cho lần rút thành công, kèm mã thú. Có test: đúng một sự kiện mỗi giây, không có khi thú thiếu máu.
7. **Nổ xác của E:** đòn nổ và nhịp độc đầu cùng mã chiêu, cùng `EffectIndex` 0. Cần cờ phân biệt để vẽ vụ nổ.
8. **Kết quả T và X:** T dùng sự kiện triệu hồi có sẵn. X hiện chỉ báo bằng chữ, cần thêm tín hiệu thành công.
9. **`OnSummon`** đang vẽ cột sáng chung cho mọi lần triệu hồi; bỏ qua khi đã có preset.
10. **Chuyển từ thú sang xác:** thú biến mất (`C_`) và xác là một diễn viên mới (`M_`), luôn quay hướng 270° và tính cỡ theo công thức khác. Vì vậy xác có thể xoay hướng, đổi cỡ và ngã lại lần nữa. Giữ hướng và cỡ của con thú, chỉ chạy hoạt hoạ ngã một lần; xác gọi từ Thi Phù thì nằm sẵn. Gửi thêm chủ xác và thời gian còn lại cho máy khách để vẽ đốm lửa và lúc mục.
11. **Giữ xác boss 90 s: đã xong** (23/12/2026). `CuongThiRules.CorpseSecondsAfterDeath`, kiểm bằng test Core và `boss-corpse-smoke`. Còn lại phần hình của xác.
12. **Phòng thử:** thêm `pet=<mã>`, `pet-buffs=`, `pet-strike=<giây>`, `corpse`, và chọn thú không phải boss.
13. **`castall-smoke`:** đợt trước phái đạt 17/24, sáu chiêu hỏng thuộc nhánh này. Đúng sáu chiêu cần thú hoặc thi thể (T R D S F X) và công cụ không tạo sẵn cái nào, nên nhiều khả năng là lỗi công cụ. Thêm bước dựng thi thể và Cương Thi.

File dự kiến trong `game/Presentation/Vfx/Native/`: `CorpseShaders.cs` (thi khí, âm hỏa, bùa cháy), `CorpseCastPresets.cs`, `CorpseZonePresets.cs`, `CorpseBodyPresets.cs`, `AbyssKingPreset.cs`, `PetStrikePresets.cs` (sáu kiểu dựng), `PetLookPreset.cs` (dáng xác sống). Mỗi file dưới khoảng 400 dòng. Giữ ghi nguồn Eteru (Apache-2.0).

## Giai đoạn

Cuối mỗi giai đoạn từ 1 đến 6 đều chấm năm điểm chuẩn chất lượng và ghép ảnh so với phái chuẩn. Vòng đầu của ba trận Kim, Mộc, Thổ từng chưa ngang Côn Lôn và phải làm lại, nên không để việc này tới cuối.

| # | Việc | Xong khi |
|---|---|---|
| 0 | Nối dữ liệu: mục 1 đến 13 ở trên, test Core cho trường mới | Quỷ Vương hiện đúng model; buff thử hiện trên Cương Thi ở cả host và máy khách; smoke dựng được thú |
| 1 | **Mẫu để duyệt: E (kèm nổ xác), F, và một Cương Thi hoàn chỉnh** (Bắc Lục Lâm: dáng xác sống và đòn nện chùy) | Ảnh ghép cạnh Côn Lôn và Trận Kỳ, người dùng đồng ý. **Chưa đồng ý thì sửa tiếp ở đây, không sang giai đoạn 2.** E chốt chất liệu chủ lực, F chốt cách vẽ trên thú |
| 2 | Z: gồng, hiện hình, chém, biến mất | 30 nhát không thành khối đặc; Quỷ Vương nhìn rõ suốt 15 s |
| 3 | W và `dot_ndth_am_phong` | Lưỡi rộng đúng 3,125; lưỡi 6 khác hẳn năm lưỡi đầu |
| 4 | T, X, Q, G và đòn Oán Hồn | Có cả trường hợp thất bại của T và X |
| 5 | D, S, R | D, S, F cùng trên một thú vẫn đọc được từng cái |
| 6 | Dáng xác sống, vòng đời và đòn của 18 loại còn lại, chia ba đợt: bậc 1–7, 8–14, 15–19 | Mỗi con một ảnh dáng và một ảnh đòn; tâm, bán kính, số đợt đúng dữ liệu |
| 7 | Xem cả phái liền một lượt cạnh Côn Lôn, Trận Kỳ và Cổ Sư, sửa chỗ lệch, kiểm tra toàn bộ, bổ sung cẩm nang | Đạt mọi tiêu chí |

## Tiêu chí nghiệm thu

- Mỗi chiêu đạt đủ năm điểm chuẩn chất lượng, có ảnh ghép với phái chuẩn.
- Ảnh trước và sau của từng chiêu ở ba thời điểm: lấy đà, trúng, tan.
- Mép hình của W, E, nổ xác, G, Z khớp vùng trúng, kiểm bằng cọc ngay trong và ngay ngoài mép.
- Đòn hiện trên đúng người trúng, cùng nhịp với số sát thương.
- D, S, F thử trên ba dáng thú: người (Bắc Lục Lâm), thú bốn chân (Hoàng Hổ), bay (Oán Hồn).
- Hạ boss thế giới rồi mới dùng X vẫn lấy được Thi Phù trong 90 s, thử trong game thật.
- Thú chết: xác nằm đúng chỗ, đúng hướng, đúng cỡ, không giật; T gọi dậy được trong 90 s; nổ bằng E thì không còn xác.
- Buff hết, thú chết, chủ chết, đổi màn: hình tắt trong 0,6 s, trừ đoạn kết của Z.
- Build 0 lỗi, toàn bộ test Core đạt, smoke đủ 11 chiêu chủ động của nhánh.
- FPS trên RTX 3060, mức Cao và Thấp, từ 120 trở lên với Z, ba đám E, S và 10 quái cùng lúc.
- Mức Thấp (không đèn động, 35 % hạt) vẫn đọc được mọi chiêu.
- Chạy thử hai máy: máy khách thấy buff trên thú, dấu Q và đòn của Quỷ Vương.

## Rủi ro

- **Khói đen và xám dễ thành vệt bẩn trên nền tối.** Mép có ánh nhạt, lõi có chuyển động; chụp trên cả nền sáng và ban đêm.
- **Khói chồng nhau tốn fill-rate** (E × 3, S, Z). Giới hạn số tấm khói mỗi hiệu ứng, đo FPS ngay ở giai đoạn 1. Vật có khối của ba đám E gộp bằng multimesh.
- **Thú không có xương đầu hoặc tay chuẩn** (mới kiểm Thực Nhân Thảo, có đủ). Kiểm 18 con còn lại, có vị trí dự phòng theo khung bao.
- **S bật 180 s làm rối trận.** Giảm độ đục theo thời gian đứng yên; người dùng quyết định khi xem mẫu.
- **Model Quỷ Vương chưa từng được chuyển đổi,** có thể lỗi hoạt hoạ hoặc hạt. Kiểm ở giai đoạn 0, trước khi thiết kế Z.

## Lệch giữa mô tả, JASS và game (chỉ ghi nhận)

- E: mô tả ghi nổ khi máu Cương Thi dưới 15 %, JASS và game dùng từ 20 % trở xuống. Hình theo game.
- S: mô tả ghi giãn cách 30 s, dữ liệu là 15 s. Không ảnh hưởng hình.
- X: mô tả ghi "triệu hồi Cương Thi hộ vệ 30 giây", JASS và game chỉ tạo Thi Phù. Hình vẽ phong ấn.
- Z: mô tả gọi Địa Ngục Quỷ Vương, dữ liệu đơn vị là Địa Ngục Thi Vương.

## Chưa kiểm chứng

- Chưa chạy game thật; ảnh lấy từ phòng thử, nơi E không hiện gì kể cả khi có mục tiêu. Cần tìm nguyên nhân ở giai đoạn 0.
- Các mục "có vẻ" và "nhiều khả năng" ở phần kỹ thuật là suy luận từ code, chưa chạy thử.
- Các file `D:\VFX` mới xem phần đầu hoặc đoạn liên quan, chưa đọc hết.

## Câu hỏi mở

1. Có đổi cỡ từng Cương Thi theo tỉ lệ model gốc không (con to ra, con nhỏ lại)? Đề xuất: có, vì hiện bọ cạp cao bằng người.
2. Cương Thi ngả xám lạnh khoảng 25 % có vừa ý không? Chốt khi xem mẫu ở giai đoạn 1.
