/**
 * Sinh game/Content/mob-attacks.json: đòn đánh thường của quái và boss theo object data của map.
 *  - Units\UnitWeapons.slk: dmgpt1 / backSw1 / RngBuff1, weapTp1 (đạn bay hay cận chiến).
 *  - Units\CampaignUnitStrings.txt (map gộp UnitFunc vào đây): Missileart, Missilespeed, Missilearc.
 *  - Units\UnitAbilities.slk + JASS hhhs (chỉ chạy khi có 'Sy1B' CREEP_NOI_CONG):
 *      'FKUs' CREEP_ATTACK_DOC     → z0B: độc 0,36 × công nội mỗi 1s, 3 nhịp, mỗi lần đánh một bộ đếm riêng.
 *      'WGkQ' CREEP_ATTACK_NOICONG → thêm 0,8 × công nội (ATTACK_TYPE_MAGIC, hệ của quái); có độc thì không có đòn này (elseif).
 *      'L4K2' → zz5(8, 1) tê liệt; 'U2dA' → zzT(8, 2) làm chậm; 'Bxcg' → zzh(8, 2) thọ thương.
 *    Thái Hư (zKK): SlV[3] = n06A thêm 'L4K2', SlV[6] = n06D thêm 'U2dA' khi Sgh − 1 ≥ 1 (bậc chuyển sinh ≥ 1).
 * Chạy: node tools/extract/src/build-mob-attacks.mjs
 */
import fs from 'node:fs';
import path from 'node:path';
import assert from 'node:assert/strict';
import { AssetResolver } from './archive.mjs';
import { parseIniTxt, parseSLK } from './parsers/objects.mjs';

const ROOT = process.env.VLKT_ROOT || 'E:/VoLamKyTruyen';
const WC3_PER_METER = 64;
const DEFAULT_SPEED = 1500;
const RANGED = new Set(['missile', 'msplash', 'mbounce', 'mline', 'artillery']);
const ROOT_CONTROL = { control: 'Root', ratePct: 8, seconds: 1 };
const SLOW_CONTROL = { control: 'Slow', ratePct: 8, seconds: 2 };
const WOUND_CONTROL = { control: 'Wounded', ratePct: 8, seconds: 2 };
const REBIRTH_CONTROLS = {
  n06A: [{ ...ROOT_CONTROL, minChuyenSinh: 1 }],
  n06D: [{ ...SLOW_CONTROL, minChuyenSinh: 1 }],
};
// Model thú / trùng: đánh bằng vuốt, răng, sừng. Chỉ để chọn hình vết đánh, không ảnh hưởng luật.
const BEAST_MODELS = new RegExp('^(' + [
  'EasterRabbit', 'TimberWolf', 'QuillBeast', 'GrizzlyBear', 'hovang', 'casau', 'casauchua', 'maonguu', 'thuongvien', 'hactinhtinh', 'damaotuong',
  'tudaho', 'bachdaudieu', 'quaden', 'cuudaukimphung2?', 'nganho2', 'manhho', 'pet_chutuoc', 'nguyetluongbaotho', 'tiethoanhthu', 'hoakylan', 'daongot',
  'bocap', 'mianhholy', 'docgiacbangthu', 'cuhungvuong', 'bachmaonguuvuong', 'bachvienvuong', 'xichluyenxavuong', 'phuonghoang', 'mangcochucap',
  'huyetlandocxa', 'nhankinhxa', 'cocdoc', 'nhendoc', 'ngocphong', 'lietnhanlilong', 'thietgiaptrung',
].join('|') + ')$', 'i');

const baseName = p => (p ? p.split('\\').pop().replace(/\.mdl$/i, '') : '');
const round = v => Number(v.toFixed(6));
const positive = (v, fallback) => (typeof v === 'number' && v > 0 ? v : fallback);

const resolver = new AssetResolver();
await resolver.open();
const read = p => {
  const buffer = resolver.read(p, { trackMissing: false })?.buffer;
  assert(buffer?.length, `Missing ${p}`);
  return buffer;
};
const weapons = new Map(parseSLK(read('Units\\UnitWeapons.slk')).map(r => [r.unitWeapID, r]));
const abilities = new Map(parseSLK(read('Units\\UnitAbilities.slk')).map(r => [r.unitAbilID, String(r.abilList ?? '').split(',')]));
const func = parseIniTxt(read('Units\\CampaignUnitStrings.txt'));
const units = JSON.parse(fs.readFileSync(path.join(ROOT, 'game/Content/sandbox.json'), 'utf8')).units;

const attacks = [];
for (const [unitId, unit] of Object.entries(units)) {
  const w = weapons.get(unitId);
  if (!w || !(w.dmgpt1 > 0)) continue;
  const has = a => (abilities.get(unitId) ?? []).includes(a);
  const row = {
    unitId, name: unit.name,
    damagePoint: w.dmgpt1, backswing: positive(w.backSw1, 0.3), rangeBuffer: round(positive(w.RngBuff1, 250) / WC3_PER_METER),
  };
  const model = baseName(unit.model).replace(/^(creep|boss|cuongthi)_/i, '').replace(/^(creep|boss|cuongthi)_/i, '');
  if (BEAST_MODELS.test(model)) row.claws = true;
  if (RANGED.has(w.weapTp1)) {
    const f = func[unitId] ?? {};
    row.missileSpeed = round(Number(String(f.Missilespeed ?? DEFAULT_SPEED).split(',')[0]) / WC3_PER_METER);
    assert(row.missileSpeed > 0, `Bad missile speed: ${unitId}`);
    if (f.Missileart) row.missile = baseName(String(f.Missileart).split(',')[0]);
    if (Number(f.Missilearc) > 0) row.missileArc = Number(f.Missilearc);
  }
  if (has('Sy1B')) {
    if (has('FKUs')) Object.assign(row, { poisonScale: 0.36, poisonTicks: 3 });
    else if (has('WGkQ')) row.internalScale = 0.8;
    const controls = [...(has('L4K2') ? [ROOT_CONTROL] : []), ...(has('U2dA') ? [SLOW_CONTROL] : []), ...(has('Bxcg') ? [WOUND_CONTROL] : []),
      ...(REBIRTH_CONTROLS[unitId] ?? [])];
    if (controls.length) row.controls = controls;
  }
  attacks.push(row);
}
const out = path.join(ROOT, 'game/Content/mob-attacks.json');
fs.writeFileSync(out, '[\n' + attacks.map(a => '  ' + JSON.stringify(a)).join(',\n') + '\n]\n', 'utf8');
const count = f => attacks.filter(f).length;
console.log(`mob-attacks.json: ${attacks.length} quái, ${count(a => a.missileSpeed)} đánh xa, ${count(a => a.poisonScale)} độc, ${count(a => a.internalScale)} nội công, ${count(a => a.controls)} khống chế, ${count(a => a.claws)} vuốt`);
process.exit(0);
