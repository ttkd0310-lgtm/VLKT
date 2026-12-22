/**
 * Trích icon của bảng Kỹ Năng Sống (JASS zfm / zfB, phím O) từ VLKT v2.396 sang PNG:
 *  - nguyên liệu thu thập: war3mapImported\BTNnguyenlieu_{khoang,go,to,da,thuoc}{1..10}.blp
 *  - chế tạo nón/áo/quần: war3mapImported\TB_{non,ao,quan}_<n>.tga (cấp 1..10, mỗi cấp +3)
 *  - luyện đan: war3mapImported\vatpham_{1..10,270..279}.tga
 *  - vũ khí theo nhánh: war3mapImported\VK_<loại>_<DMb+cấp-1>.tga (oF[6][CE] + DMb của 19 nhánh)
 * Ra data/raw/icons/lifeskill/<tên gốc>.png. Chạy: node tools/extract/src/extract-life-skill-icons.mjs
 */
import fs from 'fs';
import path from 'path';
import { AssetResolver } from './archive.mjs';
import { textureToPngBuffer } from './parsers/blp.mjs';

const ROOT = process.env.VLKT_ROOT || 'E:/VoLamKyTruyen';
const OUT_DIR = path.join(ROOT, 'data/raw/icons/lifeskill');

// oF[6][1..14] trong JASS: tên loại vũ khí.
const WEAPON_TYPES = ['trienthu', 'truong', 'thuong', 'cung', 'kiem', 'dan', 'but', 'amkhi', 'bong', 'songdao', 'songtrao', 'dao', 'quat', 'tieu'];
// DMb của 19 nhánh (zxB..zw5): số icon vũ khí cấp 1. Chỉ các cặp (loại, DMb) khác nhau.
const WEAPON_SETS = [[1, 155], [2, 166], [12, 397], [3, 176], [4, 186], [5, 196], [6, 206], [7, 216], [8, 226], [9, 236], [10, 246], [11, 256], [13, 513], [14, 550]];

const names = [];
for (const kind of ['khoang', 'go', 'to', 'da', 'thuoc'])
  for (let i = 1; i <= 10; i++) names.push(`BTNnguyenlieu_${kind}${i}.blp`);
for (const [kind, first] of [['non', 61], ['ao', 62], ['quan', 63]])
  for (let i = 0; i < 10; i++) names.push(`TB_${kind}_${first + i * 3}.tga`);
for (const n of [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 270, 271, 272, 273, 274, 275, 276, 277, 278, 279]) names.push(`vatpham_${n}.tga`);
for (const [type, first] of WEAPON_SETS)
  for (let i = 0; i < 10; i++) names.push(`VK_${WEAPON_TYPES[type - 1]}_${first + i}.tga`);

const r = new AssetResolver();
await r.open();
fs.mkdirSync(OUT_DIR, { recursive: true });
const missing = [];
for (const name of names) {
  // Vài icon map gọi .tga nhưng chỉ đóng gói bản .blp cùng tên (VK_quat_513.., vatpham_*): lấy bản .blp.
  const blp = name.replace(/\.tga$/i, '.blp');
  const res = r.read(`war3mapImported\\${name}`, { trackMissing: false })
    ?? r.read(`war3mapImported\\${blp}`, { trackMissing: false })
    ?? r.read(`war3mapImported\\BTN${blp}`, { trackMissing: false });
  if (!res) { missing.push(name); continue; }
  const { pngBuffer } = textureToPngBuffer(res.buffer, path.extname(res.resolvedPath).toLowerCase());
  fs.writeFileSync(path.join(OUT_DIR, `${path.basename(name, path.extname(name))}.png`), pngBuffer);
}
console.log(`life-skill icons: ${names.length - missing.length}/${names.length} extracted to ${OUT_DIR}`);
if (missing.length) console.log('missing:', missing.join(', '));
