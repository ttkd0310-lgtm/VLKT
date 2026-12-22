// Bản Godot không bán VIP và không giới hạn số lần di chuyển mỗi trận, nên bỏ các câu đó khỏi mô tả của map gốc.
import assert from 'node:assert/strict';

const limitLines=/\n- Giới hạn \[color=#[0-9a-f]{6}\]40 lần\[\/color\] di chuyển mỗi trận\n- \[color=#[0-9a-f]{6}\]VIP\[\/color\] có thể tăng thêm giới hạn số lần di chuyển *\n\[color=#[0-9a-f]{6}\]\(mỗi 250 tích lũy tăng 1\)\[\/color\]/;
const limitMaterial=/^(Giới hạn 40 lần di chuyển|VIP có thể tăng thêm)/;

export function removeVipTexts(npc){
  for(const slot of Object.values(npc.shopSlots)){
    if(!/\bVIP\b/.test(slot.tooltipBbcode))continue;
    assert.match(slot.tooltipBbcode,limitLines,`Câu VIP lạ ở slot ${slot.id}`);
    slot.tooltipBbcode=slot.tooltipBbcode.replace(limitLines,'');
    slot.reqMaterials=slot.reqMaterials.filter(m=>!limitMaterial.test(m.name));
  }
  npc.menuOptions[148].description=npc.menuOptions[148].description.replace(/ và khi sử dụng Vô Hạn Hồi Thành Phù \(VIP\)$/,'');
  assert(!/\bVIP\b/.test(JSON.stringify(npc)),'Còn sót chữ VIP');
}
