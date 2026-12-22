/**
 * Converts ALL authentic VLKT ground-drop item models (from VLKT v2.396.w3x
 * and WC3 CASC) into data/raw/models/*.glb + *.vfx.json, and writes
 * data/raw/item-models.json for O(1) runtime lookup by category or WC3 item 4cc.
 */
import fs from 'fs';
import path from 'path';
import { AssetResolver } from './archive.mjs';
import { convertMdxToGlb, sidecarJson } from './parsers/mdx2glb.mjs';

const RAW_DIR = (process.env.VLKT_ROOT || 'E:/VoLamKyTruyen') + '/data/raw';
const MODELS_DIR = path.join(RAW_DIR, 'models');

function sanitizePath(p) {
  return p
    .replace(/\\/g, '/')
    .replace(/^\/+/, '')
    .replace(/\.md[lx]$/i, '')
    .replace(/[^a-zA-Z0-9._/\-\[\]\(\) ]/g, '_');
}

const ITEM_MODEL_DEFS = {
  // Exact VLKT v2.396 map item drop models (from war3map.readable.j & items.json)
  equipment: { wc3Id: 'I00F', model: 'war3mapImported\\Item_trangbi.mdl', scale: 1.15 },
  vatpham:   { wc3Id: 'I00H', model: 'war3mapImported\\Item_ruongvatpham.mdl', scale: 1.05 },
  potion_hp: { wc3Id: 'I00S', model: 'war3mapImported\\Item_PotionGreen.mdl', scale: 1.15 },
  potion_mp: { wc3Id: 'I00T', model: 'war3mapImported\\Item_PotionBlue.mdl', scale: 1.15 },
  thiphu:    { wc3Id: 'I00U', model: 'war3mapImported\\Item_thiphu.mdl', scale: 1.15 },
  yeuquyet:  { wc3Id: 'I01V', model: 'war3mapImported\\Item_yeuquyet.mdl', scale: 1.15 },
  mount:     { wc3Id: 'I07C', model: 'war3mapImported\\Item_trunglinhthu.mdl', scale: 1.1 },
  chest:     { wc3Id: 'I06W', model: 'war3mapImported\\Unit_baoruong.mdl', scale: 0.75 },
  ore:       { wc3Id: 'I01W', model: 'war3mapImported\\Unit_khoangthach.mdl', scale: 0.75 },
  wood:      { wc3Id: 'I01X', model: 'war3mapImported\\Unit_go.mdl', scale: 0.75 },
  silk:      { wc3Id: 'I01Y', model: 'war3mapImported\\Unit_tolua.mdl', scale: 0.75 },
  leather:   { wc3Id: 'I01Z', model: 'war3mapImported\\Unit_thuocda.mdl', scale: 0.75 },
  herb:      { wc3Id: 'I07B', model: 'Objects\\InventoryItems\\Shimmerweed\\Shimmerweed.mdl', scale: 0.75 },
  silver:    { wc3Id: 'gold', model: 'Objects\\InventoryItems\\PotofGold\\PotofGold.mdl', scale: 1.15 },
};

async function main() {
  const t0 = Date.now();
  fs.mkdirSync(MODELS_DIR, { recursive: true });

  const resolver = new AssetResolver();
  await resolver.open();

  const itemModels = {};
  let converted = 0;
  let existed = 0;
  const failed = [];

  for (const [key, def] of Object.entries(ITEM_MODEL_DEFS)) {
    const cleanRel = sanitizePath(def.model);
    const glbRel = `${cleanRel}.glb`;
    const glbPath = path.join(MODELS_DIR, glbRel);
    const vfxPath = path.join(MODELS_DIR, `${cleanRel}.vfx.json`);

    if (!fs.existsSync(glbPath)) {
      const res = resolver.readModel(def.model);
      if (!res) {
        failed.push({ key, model: def.model, error: 'NOT FOUND in resolver' });
        continue;
      }
      try {
        const { glbBuffer, vfxSidecar } = convertMdxToGlb(res.buffer, resolver, {
          modelName: path.basename(cleanRel)
        });
        fs.mkdirSync(path.dirname(glbPath), { recursive: true });
        fs.writeFileSync(glbPath, glbBuffer);
        fs.writeFileSync(vfxPath, sidecarJson(vfxSidecar));
        converted++;
        console.log(`CONVERTED ${key} -> ${glbRel} (${glbBuffer.length}B, source=${res.source})`);
      } catch (err) {
        failed.push({ key, model: def.model, error: err.message });
        continue;
      }
    } else {
      existed++;
      console.log(`EXISTS    ${key} -> ${glbRel}`);
    }

    itemModels[key] = {
      wc3Id: def.wc3Id,
      glb: glbRel,
      scale: def.scale
    };
  }

  fs.writeFileSync(path.join(RAW_DIR, 'item-models.json'), JSON.stringify(itemModels, null, 2), 'utf8');
  resolver.close();

  console.log(`=== extract-item-models.mjs DONE in ${((Date.now() - t0) / 1000).toFixed(2)}s ===`);
  console.log({ converted, existed, totalMapped: Object.keys(itemModels).length, failedCount: failed.length });
  if (failed.length > 0) console.error('FAILED:', failed);
}

main().catch(err => {
  console.error(err);
  process.exit(1);
});
