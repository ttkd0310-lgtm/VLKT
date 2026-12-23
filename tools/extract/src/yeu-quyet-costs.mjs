// Khác map gốc (người dùng duyệt): mọi yêu cầu để có và nâng yếu quyết giảm một nửa, làm tròn lên.
// Giá nâng cấp phải khớp YeuQuyetRules.UpgradeCost trong game/Core/YeuQuyet.cs.
import assert from 'node:assert/strict';

const half=n=>Math.ceil(n/2);
const PIECE='Yếu Quyết Tàn Quyển';

function swap(text,from,to){
  assert(text.includes(from),`Không tìm thấy câu cần thay: ${from}`);
  return text.replace(from,to);
}

export function applyYeuQuyetCosts(npc){
  const slots=npc.shopSlots;
  for(const [id,cost,label] of [[365,30,'Tích lũy Mộc Nhân'],[390,100,'Tích lũy Mộc Nhân'],[584,49,'Hiệp Nghĩa Chi Chứng']]){
    const slot=slots[id];
    assert.equal(slot.pointCost,cost);
    slot.pointCost=half(cost);
    slot.tooltipBbcode=swap(slot.tooltipBbcode,`${cost} ${label}`,`${half(cost)} ${label}`);
  }
  for(let index=1;index<=12;index++){
    const slot=slots[377+index],pieces=index+1,piece=slot.reqMaterials.find(m=>m.name===PIECE);
    assert.equal(piece.qty,pieces);
    // Mô tả gốc ghi 20 × (chỉ số + 1) vàng nhưng zs3a chỉ trừ 10 × (chỉ số + 1); giảm nửa từ mức trừ thật.
    assert.equal(slot.priceGold,20*pieces);
    slot.priceGold=5*pieces;
    piece.qty=half(pieces);
    // Tên "Chuyển Sinh 1/2" từng khiến hai ô này bị gán nhầm thành lệnh chuyển sinh nhân vật.
    Object.assign(slot,{actionKind:'craft_upgrade',targetId:''});
    piece.itemId=slots[390].outputItemId;
    slot.tooltipBbcode=swap(swap(slot.tooltipBbcode,`${pieces} ${PIECE}`,`${half(pieces)} ${PIECE}`),`${20*pieces} vàng`,`${5*pieces} vàng`);
  }
  npc.menuOptions[77].description=swap(npc.menuOptions[77].description,'3 Lệnh Bài','2 Lệnh Bài');
}

/** Ô 366 cộng thẳng điểm sư môn, không đưa vật phẩm vào túi. */
export function applySuMonExchange(npc){
  const slot=npc.shopSlots[366];
  assert(slot.pointCost===5 && slot.tooltipBbcode.includes('lấy 100 điểm cống hiến sư môn'));
  Object.assign(slot,{actionKind:'point_exchange',outputItemId:'',pointOutput:'su_mon',outputQuantity:100});
}
