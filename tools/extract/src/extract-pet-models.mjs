/**
 * Trích model Cương Thi / thú triệu hồi còn thiếu: đọc đường dẫn glb trong game/Core/CuongThi*.cs,
 * file nào chưa có ở data/raw/models thì chuyển từ MDX trong map. Có sẵn thì bỏ qua (--force để ghi lại).
 *
 * Chạy: node tools/extract/src/extract-pet-models.mjs
 */
import fs from 'node:fs';
import path from 'node:path';
import { AssetResolver } from './archive.mjs';
import { convertMdxToGlb, sidecarJson } from './parsers/mdx2glb.mjs';

const ROOT = path.resolve(import.meta.dirname, '../../..');
const MODEL_DIR = path.join(ROOT, 'data/raw/models');
const CORE_DIR = path.join(ROOT, 'game/Core');
const FORCE = process.argv.includes('--force');

const models = new Set(fs.readdirSync(CORE_DIR)
  .filter(f => /^CuongThi.*\.cs$/.test(f))
  .flatMap(f => [...fs.readFileSync(path.join(CORE_DIR, f), 'utf8').matchAll(/"(war3mapImported\/[^"]+)\.glb"/g)].map(m => m[1])));

const resolver = new AssetResolver();
await resolver.open();
const report = { models: models.size, existed: 0, converted: [], missing: [], failed: [] };
for (const rel of models) {
  const file = path.join(MODEL_DIR, `${rel}.glb`);
  if (!FORCE && fs.existsSync(file)) { report.existed++; continue; }
  const res = resolver.readModel(rel.replace(/\//g, '\\'));
  if (!res) { report.missing.push(rel); continue; }
  try {
    const { glbBuffer, vfxSidecar } = convertMdxToGlb(res.buffer, resolver, { modelName: path.basename(rel) });
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, glbBuffer);
    fs.writeFileSync(file.replace(/\.glb$/, '.vfx.json'), sidecarJson(vfxSidecar));
    report.converted.push(rel);
  } catch (e) { report.failed.push(`${rel}: ${e.message}`); }
}
resolver.close();
console.log(JSON.stringify(report, null, 1));
if (report.missing.length || report.failed.length) process.exitCode = 1;
