# Nội dung mở rộng

Thư mục này chỉ chứa dữ liệu tự thiết kế, không có trong map gốc (vùng mới, sự kiện, luật chơi mới). Dữ liệu port từ map gốc nằm ở `game/Content/*.json` và không được trộn vào đây.

- Chỉ nạp khi phòng bật công tắc "Mở rộng" (`SeamlessWorldSwitch.Enabled`). Tắt công tắc thì game phải chạy y như map gốc.
- Mỗi file ghi rõ nguồn là "tự thiết kế" và lý do của các con số, vì không có JASS để đối chiếu.
- Bố cục 16 vùng ngoài trời liền nhau hiện nằm trong code: `WorldLayout.Expanded` (game/Core/WorldLayout.cs).
- `kham-pha.json`: 80 điểm khám phá, 59 cặp điểm đạp và 6 linh mạch, ghi theo tọa độ map gốc. Luật ở `Exploration.cs`, `Cultivation.cs`.
- `ky-ngo.json`: 6 lần gặp người lạ dọc đường. Luật của mọi sự kiện dọc đường ở `RoadEvents.cs`, giờ và thời tiết ở `WorldClock.cs`.
