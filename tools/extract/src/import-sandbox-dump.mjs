import {craftGear} from './craft-gear.mjs';
import {craftPools} from './craft-pools.mjs';
import {buildTierGear,bindJewelUpgrades} from './shop-tier-gear.mjs';
import {bindKimXa} from './shop-kim-xa.mjs';
import {buildRings} from './shop-rings.mjs';
import {bindShopResources} from './shop-resources.mjs';
import {applyActivityCycleTexts} from './activity-cycle-texts.mjs';
import {removeVipTexts} from './remove-vip-texts.mjs';
import {applySuMonExchange,applyYeuQuyetCosts} from './yeu-quyet-costs.mjs';
import {mobElement} from './mob-elements.mjs';
import fs from 'node:fs';
import {createHash} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import assert from 'node:assert/strict';
import {fileURLToPath} from 'node:url';
process.chdir(fileURLToPath(new URL('../../../', import.meta.url)));
const report='plans/reports/sandbox-import';
const target='game/Content/sandbox.json';
const read=f=>JSON.parse(fs.readFileSync(f,'utf8'));
const raw=n=>read(`data/raw/sandbox-dump/${n}.json`);
const game=n=>read(`game/Content/${n}.json`);
const sha=text=>createHash('sha256').update(text).digest('hex');
function index(rows,key){
  const result=new Map();
  for(const row of rows){
    const id=row[key];
    assert(id!=null && id!=='' && !result.has(id),`Invalid/duplicate ${key}: ${id}`);
    result.set(id,row);
  }
  return result;
}
// Breakable props: chests, gates, altars, towers, devices. They are not creatures and grant no experience.
const OBJECT_UNITS=new Set(['n05Z','n060','n066','n06R','n07A','n07B','n07C','n07D','n07E','n07F','n07G','n07J','n07K','n090','n096','n0C3','n0DK','n0DL']);
function build(){
  const validation=JSON.parse(execFileSync(process.execPath,['tools/script-analysis/validate-rpg-dumps.mjs'],{encoding:'utf8'}));
  assert.deepEqual(validation.fail,[]);
  const summary=raw('summary'), triggers=raw('triggers'), dispatch=raw('executefunc-dispatch-decoded');
  assert.equal(summary.totalErrors,0);
  assert.equal(summary.executeFuncOk,summary.executeFuncTotal);
  assert.equal(summary.triggersRegistered-triggers.length,1);
  assert.equal(dispatch.callCount,dispatch.staticallyResolved+dispatch.neverHasFunctionName);
  const units=index(raw('mob-catalog-decoded').units,'unitId');
  const drops=index(game('drops'),'id');
  assert.equal(units.size,358);
  // Cổ Đỉnh (Nhất Phẩm Đường) không có trong bản dump runtime; cùng model với Lư Hương Tàng Kiếm.
  units.set('n0DL',{...units.get('n05Z'),unitId:'n0DL',name:'Cổ Đỉnh',dropTableId:'drop_npd_mob'});
  for(const id of OBJECT_UNITS)assert(units.has(id),id);
  const types=read('data/raw/unit-types.json');
  for(const u of units.values()){
    const abilities=types[u.unitId]?.abilities??[];
    u.noKillReward=abilities.includes('ED4N');
    u.thaiHuExperience=abilities.includes('Puf5');
    Object.assign(u,mobElement(u.unitId,abilities));
    u.isObject=OBJECT_UNITS.has(u.unitId);
    // Dump ghi giáp 20, cấp 60 cho mọi vật thể; số thật nằm ở UnitBalance.
    if(u.isObject){
      const {hp,armor,level}=types[u.unitId];
      Object.assign(u,{maxHp:hp,ngoaiPhong:armor,noiPhong:armor,rawLevel:level,level});
    }
    // A creature without a map level would silently become level 1.
    assert(u.isObject || u.isStaticDummy || Number.isInteger(u.rawLevel),`No level: ${u.unitId}`);
    assert(/^[a-zA-Z0-9]{4}$/.test(u.unitId) && u.name && u.maxHp>0,u.unitId);
    if(!u.isStaticDummy) assert(drops.has(u.dropTableId),u.unitId);
  }
  for(const m of game('mobs'))assert(units.has(m.rawUnitId),m.id);
  const items=index(game('items'),'id'), mapItems=index(raw('item-catalog-decoded'),'itemId');
  const clean=s=>s.replace(/\|c[0-9a-f]{8}|\|r/gi,'').trim().normalize('NFC').toLowerCase().replace(/\s+-\s+/g,' ');
  const matches=name=>[...items.values()].filter(i=>clean(i.name)===clean(name)).map(i=>i.id);
  const npc=raw('npc-catalog-decoded'), legacy=game('npc-catalog');
  const plain=s=>s.replace(/\|c[0-9a-f]{8}|\|r/gi,'').replace(/\|n/g,'\n').trim();
  const counts=new Map();
  for(const row of mapItems.values()) counts.set(clean(row.name),(counts.get(clean(row.name))??0)+1);
  const additions=[];
  const links=[...mapItems.values()].map(({itemId,name,tooltip,iconPath,baseItemCode})=>{
    const ids=matches(name);
    let runtimeId=counts.get(clean(name))===1 && ids.length===1 ? ids[0] : null;
    // The map and the old catalog spell Đơn/Đan differently. Slot 22 identifies both.
    if(itemId===6){
      assert.equal(npc.shopSlots[22].outputItemId,'map_item_6');
      assert.equal(legacy.shopSlots[22].outputItemId,'pot_mp_1');
      runtimeId='pot_mp_1';
    }
    if(!runtimeId){
      runtimeId=`map_item_${itemId}`;
      assert(!items.has(runtimeId));
      const basename=iconPath?.split('\\').at(-1)?.replace(/\.blp$/i,'.png');
      const icon=/^[\w -]+\.png$/i.test(basename) && ['shop','items'].map(dir=>`icons/${dir}/${basename}`).find(f=>fs.existsSync(`data/raw/${f}`));
      const dropModelPath = baseItemCode === 'I00S'
        ? 'war3mapImported/Item_PotionGreen.glb'
        : baseItemCode === 'I00T'
          ? 'war3mapImported/Item_PotionBlue.glb'
          : baseItemCode === 'I00U'
            ? 'war3mapImported/Item_thiphu.glb'
            : baseItemCode === 'I01V'
              ? 'war3mapImported/Item_yeuquyet.glb'
              : baseItemCode === 'I07C'
                ? 'war3mapImported/Item_trunglinhthu.glb'
                : 'war3mapImported/Item_ruongvatpham.glb';
      // Never leave an imported item without a texture. A missing source asset
      // uses the neutral item icon and is reported by the extraction audit.
      additions.push({id:runtimeId,name:plain(name),description:plain(tooltip),iconPath:icon||'icons/items/generic.png',dropModelPath,dropModelScale:baseItemCode === 'I07C' ? 0.42 : 0.85});
    }
    return {itemId,name:plain(name),runtimeId};
  });
  const byMap=index(links,'itemId');
  index(links,'runtimeId');
  for(const addition of additions)items.set(addition.id,addition);
  const recipes=index(raw('shop-recipes-decoded').recipes,'shopSlotId');
  const bind=bindShopResources(read('data/raw/abilities.json'),game('sects'),links,fs.readFileSync('data/_spike/war3map.deob.j','utf8'));
  bindKimXa(npc.shopSlots,byMap,items,raw('kim-xa-upgrades-decoded'),fs.readFileSync('data/_spike/war3map.deob.j','utf8'));
  const eightRings=()=>['Càn','Khôn','Khảm','Đoài','Cấn','Ly','Chấn','Tốn'].map((variant,i)=>{
        const {name,runtimeId}=byMap.get(153+i);
        assert.equal(name,`Vòng Thái Hư Bát Quái - ${variant}`);
        return {name,itemId:runtimeId,qty:1};
      });
  const thaiHu=[];
  const rewardSource=fs.readFileSync('data/_spike/war3map.deob.j','utf8').split('function z11 takes ')[1].split('endfunction')[0];
  assert(rewardSource.includes('call VsS(lk,4*FZ*Fg,dl)') && rewardSource.includes('call Vpm(lk,$1ED,1)'));
  const blocks=[...rewardSource.matchAll(/if Fg==(\d+) then([\s\S]*?)endif/g)];
  assert.equal(blocks.length,12);
  const unresolved=[], pendingEquipmentOutputs=[];
  for(const slot of Object.values(npc.shopSlots)){
    const old=legacy.shopSlots[slot.id];
    assert(old && old.title===slot.title,`Slot mismatch ${slot.id}`);
    slot.iconPath=old.iconPath;
    // Xa Phu: extract-npc-catalog.py đã đặt đích hiển thị và miễn phí (đích thật ở game/Core/XaPhuTeleport.cs).
    if(old.actionKind==='teleport')Object.assign(slot,{tooltipBbcode:old.tooltipBbcode,targetId:old.targetId,priceSilver:old.priceSilver});
    if(slot.kimXa)continue;
    slot.outputItemId=old.outputItemId;
    if(slot.outputItemId) assert(items.has(slot.outputItemId),slot.outputItemId);
    delete slot.outputItemIdType;
    slot.reqMaterials=old.reqMaterials;
    // fbnuc remaps the fourth grade to $B9 before adding the fragment ID ($F2).
    const tomeGrade=[392,393,394,400].indexOf(slot.id)+1;
    if(tomeGrade){
      const book=byMap.get(242+(tomeGrade===4?0xB9:tomeGrade));
      assert.equal(slot.title,`Đổi ${book.name}`);
      assert.equal(slot.reqMaterials.length,1);
      assert.equal(slot.reqMaterials[0].qty,[1,4,8,20][tomeGrade-1]);
      slot.outputItemId=book.runtimeId;
      slot.requireFreeSlot=true;
    }
    if((slot.id>=582 && slot.id<=591) || [683,755].includes(slot.id)){
      const text=slot.tooltipBbcode.replace(/\[.*?\]/g,'');
      slot.pointCost=Number(text.match(/- (\d+) Hiệp Nghĩa Chi Chứng/)[1]);
      slot.pointType='hiep_nghia';
      slot.actionKind='hiep_nghia_exchange';
      slot.reqMaterials=[];
      const mapId={583:192,584:220,585:316,586:242,683:395,755:495}[slot.id];
      slot.outputItemId=mapId?byMap.get(mapId).runtimeId:'';
      continue;
    }
    if([115,116,117,118,119,120,121,538,539].includes(slot.id)){
      const text=slot.tooltipBbcode.replace(/\[.*?\]/g,'');
      const number=re=>Number(text.match(re)[1]);
      const points=number(/Đạt (\d+) hoạt bát/);
      const rewards={};
      const [,qty,meteor]=text.match(/- (\d+) (Mảnh Thiên Thạch|Thiên Thạch Linh Thạch|Thiên Thạch)\s*$/m);
      rewards[{'Mảnh Thiên Thạch':'mat_manh_thien_thach','Thiên Thạch':'mat_thien_thach','Thiên Thạch Linh Thạch':'mat_thien_thach_tinh_thach'}[meteor]]=Number(qty);
      for(const id of [136,184,191,192,242]){
        const {name,runtimeId}=byMap.get(id);
        const line=text.split('\n').find(x=>x.endsWith(name));
        if(line)rewards[runtimeId]=Number(line.match(/^- (\d+) /)?.[1]??1);
      }
      // xih4 grants these in addition to the variable reward fields.
      rewards[byMap.get(454).runtimeId]=1;
      if(points>=400)rewards[byMap.get(452).runtimeId]=1;
      if(points>=800)rewards[byMap.get(185).runtimeId]=1;
      const guildFund=number(/- (\d+) Ngân Phiếu/)*number(/Ngân Phiếu (\d+)/)*(text.includes('Vạn Lượng')?10000:1);
      slot.matchReward={points,gold:number(/- (\d+)\s+vàng/),
        energy:number(/- (\d+) chân khí/),merit:number(/- (\d+) công trạng/),guildFund,rewards};
      slot.actionKind='activity_match';slot.outputItemId='';slot.reqMaterials=[];
      continue;
    }
    if(slot.id===122){
      assert.equal(slot.title,'Nhận Thưởng Tích Lũy Hoạt Bát');
      const body=fs.readFileSync('data/_spike/war3map.deob.j','utf8').split('function z1E takes ')[1].split('endfunction')[0];
      for(const token of ['6*Fh*','call VsS(lk,dF*','call VsL(lk,6*FZ*','call VsV(lk,Fh*','call Vbq(lk,12)','Vpm(lk,$1C4,5)','Vpm(lk,$1EE,1)'])assert(body.includes(token),token);
      slot.actionKind='activity_total';slot.outputItemId='';slot.reqMaterials=[];
      slot.activityFlower=byMap.get(452).runtimeId;slot.activityPill=byMap.get(494).runtimeId;
      slot.tooltipBbcode='Mỗi 6.000 điểm hoạt bát tích lũy nhận một mốc, tối đa 6 mốc.\n- 100 vàng, 60.000 chân khí và 1.000 danh vọng nhân số thứ tự mốc\n- 60.000 ngân quỹ bang hội và 5 Hoa Phượng Đỏ mỗi mốc\n- Mốc 36.000: thêm 1 Hồi Tiên Đơn';
      continue;
    }
    const milestone=Number(slot.title.match(/^Nhận Thưởng Chuyển Sinh (\d+)$/)?.[1]);
    if(milestone){
      const [,rank,body]=blocks[milestone-1];
      assert.equal(Number(rank),milestone);
      const [,grade,amount]=body.match(/z7w\(Xp,lk\),(\d)\)\+([\d$A-F]+)\)/);
      const meteor=['mat_manh_thien_thach','mat_thien_thach','mat_thien_thach_tinh_thach'][grade-1];
      assert(items.has(meteor));
      const rewards={[byMap.get(493).runtimeId]:1,[meteor]:Number(amount.replace('$','0x'))};
      const fruit=body.match(/Vpm\(lk,\$98,(\d+)\)/);
      if(fruit)rewards[byMap.get(152).runtimeId]=Number(fruit[1]);
      const guildFund=Number(body.match(/Vbq\(lk,(\d+)\)/)[1])*5000;
      const gold=40*milestone;
      slot.rebirthReward={tier:milestone,gold,guildFund,rewards};
      slot.outputItemId='';slot.actionKind='rebirth_reward';
      slot.tooltipBbcode=['Phần thưởng:',`- ${gold} vàng`,`- ${guildFund} ngân quỹ bang hội`,
        ...Object.entries(rewards).map(([id,n])=>`- ${n} ${items.get(id).name}`),
        ...slot.tooltipBbcode.split('\n').filter(line=>line.includes('Hãn Huyết'))].join('\n');
      continue;
    }
    if(slot.actionKind!=='craft_upgrade')continue;
    // A menu command is not an equipment definition. Never award the command itself.
    if(slot.title.startsWith('Nâng Cấp ') && slot.outputItemId?.includes('_nang_cap_') &&
       items.get(slot.outputItemId)?.name===slot.title && items.get(slot.outputItemId)?.slot==='None'){

      slot.outputItemId='';
      slot.pendingEquipmentOutput=true;
    }
    if(slot.id>=749 && slot.id<=751)continue; // resolved by the activated shop command below
    const threshold=slot.tooltipBbcode.match(/Cống hiến sư môn đạt cấp [0-9]+: ([0-9]+)/);
    if(threshold)slot.requiredSuMonPoints=Number(threshold[1]);
    const recipe=recipes.get(slot.id);
    assert(recipe && recipe.title===slot.title);
    const tier=Number(slot.title.match(/^Thái Dịch Hỗn Nguyên Công Tầng (\d+)$/)?.[1]);
    if(tier){
      const text=slot.tooltipBbcode.replace(/\[.*?\]/g,'');
      const books=links.filter(x=>x.name.replace('H. Nguyên','Hỗn Nguyên')===`Thái Dịch Hỗn Nguyên Phổ (Tầng ${tier})`);
      assert.equal(books.length,1);
      assert(text.includes(`Công Phổ (Tầng ${tier})`));
      slot.rebirthTier=tier;
      slot.requiredSuMonPoints=Number(text.match(/Điểm sư môn đạt cấp \d+: (\d+)/)[1]);
      slot.requiredDanhVong=Number(text.match(/Điểm danh vọng đạt: (\d+)/)[1]);
      slot.chanKhiCost=Number(text.match(/Tiêu hao chân khí: (\d+)/)[1]);
      assert.equal(slot.priceGold,Number(text.match(/Ngân lượng cần: (\d+) vàng/)[1]));
      slot.outputItemId='';
      slot.reqMaterials=[{name:books[0].name,itemId:books[0].runtimeId,qty:1}];
      continue;
    }
    if(slot.id>=83 && slot.id<=88){
      assert.equal(slot.reqMaterials[0].name,'Thu thập đủ 8 Vòng Thái Hư Bát Quái');
      slot.reqMaterials=eightRings();
      slot.requireFreeSlot=true;
      const description=slot.tooltipBbcode.replace(/\[.*?\]/g,'').split('Loại: ')[1];
      const stats={'Sinh lực':['MaxHpPct'],'Sức mạnh':['SucManh'],'Nội công':['NoiCong'],
        'Độc sát':['TiLeDocSatPct'],'Thân pháp':['ThanPhap'],'Gân cốt':['GanCot'],
        'Sát thương nội ngoại công':['TangStNoiPct','TangStNgoaiPct'],'Điểm may mắn':['MayMan']};
      const lines=[...description.matchAll(/^- (.+?) \+ (\d+)(%?)$/gm)];
      assert.equal(lines.length,2);
      const baseModifiers=lines.flatMap(([,label,n,pct])=>stats[label].map(stat=>({
        source:`shop:${slot.id}`,stat,value:Number(n)/(pct?100:1),isPercent:!!pct})));
      assert.match(description,/^(nhẫn|bội)\n/);
      thaiHu.push({...items.get(slot.outputItemId),name:slot.title.replace(/^Đổi /,''),description,
        slot:description.startsWith('nhẫn')?'Ring1':'Ring2',reqLevel:slot.reqLevel,baseModifiers});
      continue;
    }
    if(slot.id>=497 && slot.id<=501){
      // z02 consumes one of each counter; z0z/z0V grant one fragment on repeats.
      const tome=slot.id-496;
      assert.equal(slot.iconPath,`icons/shop/mattichgh_${tome}.png`);
      assert.equal(slot.reqMaterials.length,1);
      assert.equal(slot.reqMaterials[0].name,'Vòng Thái Hư Bát Quái');
      assert.equal(slot.reqMaterials[0].qty,8);
      slot.reqMaterials=eightRings();
      assert.equal(byMap.get(242).name,'Mảnh Mật Tịch');
      slot.tomeId=tome;
      slot.duplicateFragmentId=byMap.get(242).runtimeId;
      slot.outputItemId='';
      continue;
    }
    // zLg Fg 7 (Gt ≥ 100 Mảnh Thú Cưỡi, không trừ) / Fg 8 (SDX[2k+2] đã nhận mốc 100 Lưu Bút).
    if(slot.id===561) slot.mountFg=7;
    if(slot.id===562) slot.mountFg=8;
    if((slot.id>=545 && slot.id<=554) || (slot.id>=694 && slot.id<=698)){
      // z1k (VfZ 6..15) / z14 (VfZ 15+Fg) / Kinh Vu Lan (VfZ 20): mở khóa Mật Tịch Giang Hồ, trùng thì z0V mảnh.
      const tome=slot.id<=554 ? slot.id-539 : slot.id-678;
      assert.equal(slot.iconPath,`icons/shop/mattichgh_${tome}.png`);
      slot.tomeId=tome;
      slot.duplicateFragmentId=byMap.get(242).runtimeId;
      slot.outputItemId='';
    }
    for(const req of recipe.requirements){
      const mat=slot.reqMaterials.find(m=>m.name===req.name && m.qty===req.qty);
      if(bind(slot,req,mat))continue;
      if(req.kind==='condition')continue;
      if(req.kind==='item')assert.equal(clean(mapItems.get(req.resolvedItemId).name),clean(req.name));
      const ids=req.kind==='item'?[byMap.get(req.resolvedItemId).runtimeId]:matches(req.name);

      if(ids.length===1 && mat) mat.itemId=ids[0];
      else unresolved.push({slot:slot.id,name:req.name,ids,reason:req.itemResolution.status});
    }
  }
  assert.deepEqual(Object.values(npc.shopSlots).map(s=>s.rebirthTier).filter(Boolean),Array.from({length:12},(_,i)=>i+1));
  assert.equal(Object.values(npc.shopSlots).filter(x=>x.rebirthReward).length,12);
  // zXY (96003): SSb is a per-player counter, not an inventory item.
  const limits=raw('global-arrays').SiE.entries;
  for(const id of [30,31,32]){
    const slot=npc.shopSlots[id];
    assert(slot.tooltipBbcode.includes('800 điểm công trạng') && slot.tooltipBbcode.includes('2 Quân Công'));
    Object.assign(slot,{actionKind:'military_exchange',outputItemId:'',pointCost:0,pointType:'',exchangeLimits:limits});
  }
  const rewards=raw('drop-item-grants-decoded');
  const jass=fs.readFileSync('data/_spike/war3map.deob.j','utf8').split(/\r?\n/);
  const gemNames=read('data/raw/abilities.json').NnHR.ubertip.split(',');
  assert.equal(gemNames.length,4);
  const draws=rewards.grants.filter(x=>x.function==='xih4' && x.itemIdExpression==='GetRandomInt($1F1,$1F5)');
  assert.equal(draws.length,5);
  for(const draw of draws){
    assert.deepEqual(draw.itemResolution.candidateIds,[497,498,499,500,501]);
    const branch=jass[draw.line-2].match(/^if SFD\[lr\]==\$([A-F0-9]+) then$/);
    if(!branch){assert(jass[draw.line-2].includes('Kz['));continue;}
    const points=parseInt(branch[1],16);
    const slot=Object.values(npc.shopSlots).find(x=>x.matchReward?.points===points);
    const grade=Number(jass[draw.line].match(/VN8\(Sls\[lr\],GetRandomInt\(1,4\),(\d),1\)/)[1]);
    assert.equal(grade,points>=1200?3:2);
    Object.assign(slot.matchReward,{flameLine:draw.line,gemGrade:grade,gemNames});
    slot.tooltipBbcode=slot.tooltipBbcode.replace(/1 Túi Đá Quý cấp \d/,`1 đá quý ngẫu nhiên cấp ${grade}`)+'\n- 1 Ngọn Lửa ngẫu nhiên';
  }
  assert.equal(Object.values(npc.shopSlots).filter(x=>x.matchReward?.flameLine).length,4);
  const quests=raw('quests-decoded').map(q=>({id:q.questId,title:q.journal.title,level:q.requiredLevel,cs:q.requiredChuyenSinh,npc:q.meetingNpc,location:q.meetingLocation,line:q.source.line,steps:q.journal.steps}));
  index(quests,'id');
  const stealItems=Object.fromEntries(Object.entries(raw('hashtables').cX.data)
    .filter(([,row])=>row[8]!=null).map(([key,row])=>[key.slice(0,4),row[8]]));
  assert.equal(Object.keys(stealItems).length,64);
  for(const [unit,id] of Object.entries(stealItems))assert(units.has(unit)&&byMap.has(id),unit);
  index(rewards.grants,'line');
  const potions=[];
  for(const [i,line] of jass.entries()){
    const args=line.match(/^call Ve4\(([^)]+)\)$/);
    if(!args)continue;
    const [id,level,cs,rate]=args[1].split(',').map(v=>Number(v.replace('$','0x')));
    const item=mapItems.get(id), link=byMap.get(id);
    assert(item.itemType===2 && ['DuocPhamHP','DuocPhamMP'].includes(item.baseItemName),item.baseItemName);
    const hp=item.baseItemName==='DuocPhamHP';
    const description=plain(item.tooltip);
    assert(description.includes(`${rate*100} ${hp?'sinh lực':'nội lực'}`),description);
    potions.push({id:link.runtimeId,name:link.name,level,cs,hp,amount:rate*100,line:i+1});
  }
  assert.equal(index(potions,'id').size,20);
  const rings=buildRings(npc.shopSlots,items);
  index(rings,'id');
  // z12 selects group 49. The two weapon name tables split after entry 400 (zok).
  const abilities=read('data/raw/abilities.json');
  const names=[...abilities.Q0EK.tip.split(','),...abilities.AEds.tip.split(',')];
  assert.equal(abilities.Q0EK.tip.split(',').length,400);
  const source=fs.readFileSync('data/_spike/war3map.deob.j','utf8');
  const assassinWeapons=[];
  for(const [,row] of source.matchAll(/^call zpa\(49,([^)]*)\)/gm)){
    const [index,,variant,level,grade,damage,proc,extra,x,y,set,nameId]=row.split(',');
    assert.deepEqual([variant,level,grade,proc,x,y,set],['0','$66','3','oj','0','0','0']);
    const name=names[Number(nameId.replace('$','0x'))-1];
    const id=`map_equip_${4900+Number(index)}`;
    const stat={Bw:'TangStNoiPct',Bc:'TangStNgoaiPct'}[damage];
    const bonus={oT:'SucManh',o5:'NoiCong',BH:'ThanPhap',Ot:'DocSat'}[extra];
    assert(name && stat && bonus && Number(index)===assassinWeapons.length+1);
    // zoJ and zoY: grade 3, CS2 => effective equipment level 19.
    const mod=(stat,value)=>({source:'equip',stat,value,isPercent:stat.endsWith('Pct')});
    assassinWeapons.push({id,name,slot:'Weapon',reqChuyenSinh:2,maxSockets:2,rarity:'Purple',
      iconPath:npc.shopSlots[587].iconPath,baseModifiers:[mod('NgoaiCong',1250),mod('NoiKich',1250),
        mod(stat,.31),mod('TiLePhatDongPhuPct',.12),mod(bonus,extra==='Ot'?5000:112)]});
  }
  assert.equal(assassinWeapons.length,18);
  const strings=fs.readFileSync('data/_spike/map/Units/CampaignAbilityStrings.txt','utf8');
  // Keep potion tiers in the same order as the activated tooltips used by z_w.
  const brew=source.match(/function z_w takes [\s\S]*?endfunction/)[0];
  assert(brew.includes('call Vpm(lk,lv,20)'));
  assert.match(brew,/if XC==10 then\s+set lu=6\s+set Scj=9\s+set Sce=10\s+else\s+set lu=4\s+set Scj=XC\s+set Sce=XC\+1/);
  for(const [code,hp] of [['U9P8',true],['C9yK',false]]){
    assert(brew.includes(`BlzGetAbilityActivatedTooltip('${code}'`));
    const ids=strings.split(`[${code}]`)[1].split('\n[')[0].match(/^Untip=([\d,]+)/m)[1].split(',').map(Number);
    assert.equal(ids.length,10);
    assert.deepEqual(potions.filter(p=>p.hp===hp).map(p=>p.id),ids.map(id=>byMap.get(id).runtimeId));
  }
  bindJewelUpgrades(strings,npc.shopSlots,byMap);
  // zXk and zKw use the final field of the activated command, not the shop label.
  const commands=strings.split('[QUHf]')[1].split(/\r?\n\[/)[0].match(/^Unubertip=(.+)$/m)[1].split(',');
  // zbf multiplies the command's output count and price by the number of packs.
  const firstCommands=strings.split('[Q3cj]')[1].split(/\r?\n\[/)[0].match(/^Unubertip=(.+)$/m)[1].split(',');
  let guildSlots=0;
  const packs=[];
  for(const [offset,table] of [[1,firstCommands],[401,commands]]){
    table.forEach((command,index)=>{
      if(command.startsWith('13-')){
        assert.match(command,/^13-\d{2}-\d{6}-\d{2}-\d{3}-\d{2}$/);
        const [,kind,cost,level,id,qty]=command.split('-').map(Number);
        const slot=npc.shopSlots[offset+index];
        const boost=kind===6?'tang_kiem':kind===18?'tu_quang':'';
        const pack=id>=270 && id<=276;
        assert(cost>0 && byMap.has(id));
        Object.assign(slot,{actionKind:'guild_shop',pointType:'ngan_quy',pointCost:cost,
          priceGold:0,priceSilver:0,reqMaterials:[],requiredGuildLevel:level,guildBoost:boost,
          outputItemId:boost?'':byMap.get(id).runtimeId,outputQuantity:pack?10:Math.max(1,qty),requireFreeSlot:pack});
        guildSlots++;
        return;
      }
      if(!command.startsWith('03-'))return;
      assert.match(command,/^03-\d{3}-\d{2}-\d{3}$/);
      const [,mapId,price,count]=command.split('-').map(Number);
      const slot=npc.shopSlots[offset+index];
      assert.equal(slot.actionKind,'buy_item');
      assert.equal(slot.priceGold,price);
      assert(count>0);
      slot.outputItemId=byMap.get(mapId).runtimeId;
      slot.outputQuantity=count;
      packs.push(slot.id);
    });
  }
  assert.equal(guildSlots,18);
  assert.equal(packs.length,20);
  // z_K and zwk debit the same m5 stores populated by the military herb exchange.
  let herbRecipes=0;
  commands.forEach((command,index)=>{
    const [action,...args]=command.split('-').map(Number);
    if(action!==48 && action!==55)return;
    const slot=npc.shopSlots[index+401];
    const [id,cs,first,n,second,m,gold]=action===48?args:[args[2],0,args[0],5,args[1],5,0];
    assert.equal(slot.priceGold,gold);
    assert.equal(slot.reqChuyenSinh,cs);
    assert.equal(slot.actionKind,'craft_upgrade');
    assert(byMap.get(id)?.runtimeId);
    slot.outputItemId=byMap.get(id).runtimeId;
    slot.requireFreeSlot=action===55;
    slot.craftMinRebirth=cs;
    assert.equal(second===0,m===0);
    slot.reqMaterials=[[first,n],[second,m]].filter(([,qty])=>qty>0).map(([tier,qty])=>{
      const herb=npc.shopSlots[683+tier];
      assert.equal(herb.resourceOutput,`KjFc:${tier}`);
      assert(slot.reqMaterials.some(r=>r.name===herb.title && r.qty===qty));
      return {name:herb.title,qty,itemId:'',resourceKey:herb.resourceOutput};
    });
    herbRecipes++;
  });
  assert.equal(herbRecipes,35);
  const exchangeSlots=[];
  commands.forEach((command,index)=>{
    if(!/^(69|70)-/.test(command))return;
    const slot=npc.shopSlots[index+401];
    const [action,gold,...args]=command.split('-').map(Number);
    const item=byMap.get(args.pop());
    assert.equal(slot.title,`Đổi ${item.name}`);
    assert.equal(slot.priceGold,gold);
    if(action===69){
      assert.deepEqual(args,[slot.pointCost]);
      assert.equal(slot.pointType,'quan_cong');
    }else{
      assert.deepEqual(args,[]);
      assert.equal(slot.reqMaterials.length,1);
      assert.equal(slot.reqMaterials[0].itemId,byMap.get(158).runtimeId);
      assert.equal(slot.reqMaterials[0].qty,1);
      slot.requireFreeSlot=true;
    }
    slot.outputItemId=item.runtimeId;
    exchangeSlots.push(slot.id);
  });
  assert.deepEqual(exchangeSlots,[759,760,770,771,772]);
  const tierGear=buildTierGear(source,abilities,names,npc.shopSlots);
  // Old shops collapsed paired variants into the same ID. Keep all candidates, never guess.
  const legacyGear={};
  for(const slot of Object.values(npc.shopSlots)){
    if(!slot.outputItemId?.startsWith('map_equip_67'))continue;
    const old=legacy.shopSlots[slot.id].outputItemId;
    assert(old && items.get(old)?.name===slot.title);
    (legacyGear[old]??=[]).push(slot.outputItemId);
  }
  assert.equal(Object.values(legacyGear).flat().length,29);
  pendingEquipmentOutputs.push(...Object.values(npc.shopSlots).filter(s=>s.pendingEquipmentOutput).map(s=>s.id));
  const crafting=craftPools(source);
  const craftedGear=craftGear(source,abilities,names);
  const materialNames={};
  for(const key of ['Eitn','KW7k','Hz6S','D2NK']){
    const labels=strings.split(`[${key}]`)[1].split('\n[')[0].match(/^Untip=(.+)$/m)[1].split(',');
    assert.equal(labels.length,10);
    labels.forEach((label,i)=>{materialNames[`${key}:${i+1}`]=label.trim();});
  }
  const recovery=[];
  for(const body of source.split('endfunction')){
    const hp=body.match(/call z8m\(lA,DMi,(\.\d+)\)/);
    if(!hp)continue;
    const branch=Number(body.match(/set B2\[lk\]=(\d+)/)[1]);
    const mp=Number(body.match(/call z8m\(lA,DMg,(\.\d+)\)/)[1]);
    assert(branch>=1 && branch<=19 && !recovery[branch-1]);
    assert.equal(Number(hp[1])+mp,1);
    recovery[branch-1]={hp:Number(hp[1]),mp};
  }
  assert.equal(recovery.filter(Boolean).length,19);
  applyActivityCycleTexts(npc);
  removeVipTexts(npc);
  applyYeuQuyetCosts(npc);
  applySuMonExchange(npc);
  const packageText=JSON.stringify({version:8,recovery,materialNames,craftedGear,gearPools:crafting.pools,legacyGear,tierGear,assassinWeapons,thaiHu,rings,potions,stealItems,additions,units:Object.fromEntries(units),npc,links,quests,
    grants:rewards.grants.map(({source,...grant})=>grant),worldItems:rewards.worldItemCreationSource.sites.map(({source,...site})=>site)})+'\n';

  const manifest={recoveryBranches:recovery.length,equipmentPools:crafting.pools.length,craftableCodes:crafting.outputs,sha256:sha(packageText),staticExecuteSites:dispatch.callCount,runtimeExecutions:summary.executeFuncTotal,
    triggersCreated:summary.triggersRegistered,triggersWithEventsOrHandlers:triggers.length,
    units:units.size,slots:Object.keys(npc.shopSlots).length,recipes:recipes.size,quests:quests.length,
    thaiHu:thaiHu.length,rings:rings.length,potions:potions.length,tierGear:tierGear.length,newDefinitions:additions.length,linkedItems:links.filter(x=>x.runtimeId).length,unresolvedRequirements:unresolved.length,
    pendingEquipmentOutputs:pendingEquipmentOutputs.length, dynamicGrants:rewards.grants.filter(x=>!x.itemResolution.candidateIds.length).length,worldSites:rewards.worldItemCreationSource.sites.length};
  if(process.argv.includes('--check'))assert.equal(sha(fs.readFileSync(target)),manifest.sha256,'Stale sandbox.json');
  else {
    fs.writeFileSync(target+'.tmp',packageText);
    fs.renameSync(target+'.tmp',target);
  }
  fs.writeFileSync(report+'.json',JSON.stringify({manifest,unresolved,pendingEquipmentOutputs,crafting},null,2));
  console.log(manifest);
  fs.appendFileSync(report+'.log',`${new Date().toISOString()} ${JSON.stringify(manifest)}\n`);
}
try {build();} catch(e){fs.appendFileSync(report+'.log',`${new Date().toISOString()} ${e.stack}\n`);throw e;}



