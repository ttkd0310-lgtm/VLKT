// Mô tả của Hoạt Bát và Dã Tẩu theo luật bản Godot (điểm giữ qua các lần chơi, không giới hạn),
// thay cho câu "trong trận" và "tối đa" của map gốc. Luật nằm ở game/Core/HoatBat.cs và RepeatableQuests.cs.
import assert from 'node:assert/strict';

const chests=[115,116,117,118,119,120,121,538,539];

function swap(text,from,to,label){
  const next=text.replace(from,to);
  assert.notEqual(next,text,`Không tìm thấy câu cần thay: ${label}`);
  return next;
}

export function applyActivityCycleTexts(npc){
  const slots=npc.shopSlots,menus=npc.menuOptions;
  for(const id of chests){
    const slot=slots[id],points=slot.matchReward.points;
    if(points<=400)slot.tooltipBbcode=swap(slot.tooltipBbcode,/\n- Hoặc tiêu diệt \d+ quái vật trong trận/,'',`rương ${points}`);
    if(points>=1200)slot.tooltipBbcode=swap(slot.tooltipBbcode,'\n[color=#9370db]- Tích lũy hoạt bát đạt 10000[/color]','',`rương ${points}`);
    slot.tooltipBbcode=swap(slot.tooltipBbcode,`Đạt ${points} hoạt bát`,`Đạt ${points} hoạt bát trong vòng`,`rương ${points}`);
    if(points===1500)slot.tooltipBbcode+='\n\n[color=#9370db]Nhận xong sẽ sang vòng mới, điểm dư được chuyển tiếp[/color]';
  }
  slots[36].tooltipBbcode=swap(swap(slots[36].tooltipBbcode,
    'Mỗi trận có thể hoàn thành tối đa 30 lần nhiệm vụ','Mỗi lượt có 30 nhiệm vụ, xong thì tự sang lượt mới','Dã Tẩu'),
    'thứ 21 trong trận trở đi','thứ 21 của lượt trở đi','Dã Tẩu mốc 21');
  slots[37].tooltipBbcode=swap(slots[37].tooltipBbcode,/\n\nMỗi trận chỉ có thể hủy tối đa 20 lần Dã Tẩu/,'','hủy Dã Tẩu');
  menus[114].description=swap(menus[114].description,'hoạt bát trong trận','hoạt bát','Hiệp Nghĩa');
  menus[134].description='Mỗi 100 điểm hoạt bát được 1 Huân Chương Anh Hùng, chưa nhận thì được để dành';
}
