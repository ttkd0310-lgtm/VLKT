/**
 * Trích model ngoại trang, vòng sáng, thú cưỡi và hình dạng đồng hành từ map WC3,
 * dựng bảng data/raw/cosmetics.json cho game dùng.
 *
 * Nguồn:
 *   - sandbox-dump/outfits-decoded.json: món -> ability, kèm bản riêng theo số thứ tự phái (Kf 1..19).
 *   - Units\CampaignAbilityStrings.txt: ability -> TargetArt + Targetattach.
 *   - unit-types.json: unit thú cưỡi SVS[n] và đồng hành Ar[n] -> model.
 *
 * Icon (ability XKsV, KTC_Int1) ra data/raw/icons/cosmetics.
 *
 * Chạy: node tools/extract/src/extract-cosmetic-models.mjs [--icons]   (--icons: chỉ trích icon)
 */
import fs from 'node:fs';
import path from 'node:path';
import { AssetResolver } from './archive.mjs';
import { convertMdxToGlb, sidecarJson } from './parsers/mdx2glb.mjs';
import { textureToPngBuffer } from './parsers/blp.mjs';

const RAW_DIR = path.resolve(import.meta.dirname, '../../../data/raw');
const MODEL_DIR = path.join(RAW_DIR, 'models');
const MOUNT_TABLE = 'SVS';
const PET_TABLE = 'Ar';
const FIRST_COSMETIC_PET = 24;

const readJson = rel => JSON.parse(fs.readFileSync(path.join(RAW_DIR, rel), 'utf8'));

/** Đọc CampaignAbilityStrings.txt thành { abilityId: { key: value } }. */
function parseAbilityStrings(text) {
  const out = {};
  let cur = null;
  for (const raw of text.split(/\r?\n/)) {
    const line = raw.trim();
    if (line.startsWith('[') && line.endsWith(']')) { cur = line.slice(1, -1); out[cur] = {}; continue; }
    const eq = line.indexOf('=');
    if (cur && eq > 0) out[cur][line.slice(0, eq)] = line.slice(eq + 1);
  }
  return out;
}

const normAttach = a => (a || 'origin').replace(/,/g, ' ').trim().toLowerCase();

const resolver = new AssetResolver();
await resolver.open();
const abilities = parseAbilityStrings(resolver.read('Units\\CampaignAbilityStrings.txt').buffer.toString('utf8'));
const report = { converted: 0, textures: 0, missing: [], failed: [], noArt: [] };
const done = new Map();

const TEXTURE_DIR = path.join(RAW_DIR, 'vfx/tex');
fs.mkdirSync(TEXTURE_DIR, { recursive: true });

/** Lưu ảnh hạt và lớp hiệu ứng còn thiếu; ảnh đã có do bước trích model chiêu thức tạo thì giữ nguyên. */
function saveTextures(list) {
  for (const t of list) {
    const file = path.join(TEXTURE_DIR, `${t.name}.png`);
    if (fs.existsSync(file)) continue;
    fs.writeFileSync(file, t.png);
    report.textures++;
  }
}

/** Model nhân vật và vũ khí do script khác xuất; ở đây chỉ bổ sung ảnh hạt của chúng. */
function saveModelTextures(glbRel) {
  const rel = glbRel.replace(/\.glb$/, '').replace(/\//g, '\\');
  const res = resolver.readModel(rel);
  if (!res) { report.missing.push(glbRel); return; }
  saveTextures(convertMdxToGlb(res.buffer, resolver, { modelName: path.basename(glbRel, '.glb') }).effectTextures);
}

/** Chuyển một model sang GLB; trả về đường dẫn tương đối hoặc null. */
function convert(mdxPath) {
  const key = mdxPath.toLowerCase().replace(/\.md[lx]$/, '');
  if (done.has(key)) return done.get(key);
  const rel = mdxPath.replace(/\.md[lx]$/i, '');
  const res = resolver.readModel(rel);
  let out = null;
  if (!res) report.missing.push(mdxPath);
  else {
    try {
      const { glbBuffer, vfxSidecar, effectTextures } = convertMdxToGlb(res.buffer, resolver, { modelName: path.basename(rel.replace(/\\/g, '/')) });
      const file = path.join(MODEL_DIR, ...rel.split('\\')) + '.glb';
      fs.mkdirSync(path.dirname(file), { recursive: true });
      fs.writeFileSync(file, glbBuffer);
      fs.writeFileSync(file.replace(/\.glb$/, '.vfx.json'), sidecarJson(vfxSidecar));
      saveTextures(effectTextures);
      out = rel.replace(/\\/g, '/') + '.glb';
      report.converted++;
    } catch (e) { report.failed.push(`${mdxPath}: ${e.message}`); }
  }
  done.set(key, out);
  return out;
}

/** Ability -> các model kèm điểm gắn (TargetArt thứ i đi với Targetattach thứ i). */
function artParts(id) {
  const a = abilities[id];
  const arts = (a?.TargetArt ?? '').split(',').map(s => s.trim()).filter(Boolean);
  if (!arts.length) { report.noArt.push(`${id} ${a?.Name ?? ''}`); return []; }
  const attaches = [a.Targetattach, a.Targetattach1, a.Targetattach2, a.Targetattach3, a.Targetattach4, a.Targetattach5].filter(Boolean).map(normAttach);
  return arts.map((m, i) => ({ model: convert(m), attach: attaches[i] ?? attaches[0] ?? 'origin' })).filter(p => p.model);
}

/** Tiền tố icon của từng nhóm và khoảng số thứ tự trong map. */
const ICONS = { BTNicon_thucuoi: [1, 21], Pet_icon: [24, 41], ngoaitrang: [1, 41], vongsang_: [1, 13], vukhiv: [1, 4], kytrancac_vatpham: [1, 24] };

function extractIcons() {
  const dir = path.join(RAW_DIR, 'icons/cosmetics');
  fs.mkdirSync(dir, { recursive: true });
  let count = 0;
  for (const [prefix, [from, to]] of Object.entries(ICONS))
    for (let n = from; n <= to; n++) {
      const name = `${prefix}${n}`;
      const res = resolver.read(`war3mapImported\\${name}.blp`);
      if (!res) { report.missing.push(`${name}.blp`); continue; }
      fs.writeFileSync(path.join(dir, `${name}.png`), textureToPngBuffer(res.buffer, '.blp').pngBuffer);
      count++;
    }
  return count;
}

report.icons = extractIcons();
if (process.argv.includes('--icons')) {
  resolver.close();
  console.log(JSON.stringify(report, null, 1));
  process.exit(0);
}

const weaponSets = readJson('sect-weapons.json');
const weaponModels = Object.values(weaponSets).flatMap(s => [s.default, ...(s.tiers ?? []), s.glow]).filter(Boolean).flatMap(a => a.parts.map(p => p.model));
for (const model of new Set([...Object.keys(weaponSets), ...weaponModels])) saveModelTextures(model);

const outfits = readJson('sandbox-dump/outfits-decoded.json');
const mapParts = table => Object.fromEntries(Object.entries(table).map(([n, v]) => [n, v.code ? artParts(v.code) : []]));
const unitList = Object.values(readJson('unit-types.json'));
const units = new Map(unitList.map(u => [u.id, u]));
const jass = fs.readFileSync(path.join(RAW_DIR, 'war3map.named.j'), 'utf8');

/** set <bảng>[n]='xxxx' -> { n: { unit, name, model, scale } } */
function unitTable(name, from = 1) {
  const out = {};
  for (const m of jass.matchAll(new RegExp(`set ${name}\\[(\\d+)\\]='(\\w{4})'`, 'g'))) {
    const n = Number(m[1]);
    if (n < from) continue;
    const u = units.get(m[2]);
    if (!u?.model) { report.missing.push(`unit ${m[2]}`); continue; }
    out[n] = { unit: u.id, name: u.name, model: convert(u.model), scale: u.modelScale ?? 1 };
  }
  return out;
}

const table = {
  outfits: mapParts(outfits.defaultOutfits),
  auras: mapParts(outfits.defaultAuras),
  bySect: Object.fromEntries(Object.entries(outfits.bySect).map(([s, v]) => [s, { outfits: mapParts(v.outfits), auras: mapParts(v.auras) }])),
  heroScale: Object.fromEntries([...'0123456789ABCDEFGHI'].map((c, i) => [i + 1, units.get(`H00${c}`)?.modelScale ?? 1])),
  mounts: unitTable(MOUNT_TABLE),
  pets: unitTable(PET_TABLE, FIRST_COSMETIC_PET),
};
resolver.close();
fs.writeFileSync(path.join(RAW_DIR, 'cosmetics.json'), JSON.stringify(table, null, 1));
console.log(JSON.stringify(report, null, 1));
