#!/usr/bin/env node
// Tóm tắt một buổi chơi đã ghi (playtest-logs/<buổi>.summary.json + .events.jsonl) thành báo cáo đọc được.
// Dùng: node tools/playtest-report.mjs [thư mục hoặc tên buổi] [--all]
//   không tham số: buổi mới nhất trong <repo>/playtest-logs; --all: gộp phần chiêu thức của mọi buổi.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const all = args.includes('--all');
const target = args.find(a => !a.startsWith('--'));
let dir = path.join(repo, 'playtest-logs');
let wanted = null;
if (target && fs.existsSync(target) && fs.statSync(target).isDirectory()) dir = target;
else if (target) wanted = path.basename(target).replace(/\.(summary\.json|events\.jsonl)$/, '');

if (!fs.existsSync(dir)) { console.error(`Chưa có thư mục ${dir}. Hãy chơi một buổi trước.`); process.exit(1); }
const sessions = fs.readdirSync(dir).filter(f => f.endsWith('.summary.json')).map(f => f.slice(0, -'.summary.json'.length)).sort();
if (sessions.length === 0) { console.error(`Không có buổi chơi nào trong ${dir}.`); process.exit(1); }
const picked = all ? sessions : [wanted ?? sessions.at(-1)];

const skillsRaw = JSON.parse(fs.readFileSync(path.join(repo, 'game', 'Content', 'skills.json'), 'utf8'));
const skillList = Array.isArray(skillsRaw) ? skillsRaw : (skillsRaw.skills ?? Object.values(skillsRaw));
const skillById = new Map(skillList.map(s => [s.id, s]));

const readSummary = name => JSON.parse(fs.readFileSync(path.join(dir, name + '.summary.json'), 'utf8'));
const readEvents = name => {
  const file = path.join(dir, name + '.events.jsonl');
  if (!fs.existsSync(file)) return [];
  return fs.readFileSync(file, 'utf8').split('\n').filter(Boolean).map(l => { try { return JSON.parse(l); } catch { return null; } }).filter(Boolean);
};
const clock = t => `${String(Math.floor(t / 60)).padStart(2, '0')}:${String(Math.floor(t % 60)).padStart(2, '0')}`;
const avg = xs => xs.length ? xs.reduce((a, b) => a + b, 0) / xs.length : 0;
const fmt = (n, d = 0) => Number(n).toFixed(d);

const skills = new Map();
for (const name of picked) {
  for (const [key, s] of Object.entries(readSummary(name).skills ?? {})) {
    const cur = skills.get(key) ?? { Casts: 0, CastsWithStrike: 0, Strikes: 0, EmptyStrikes: 0, Hits: 0, Dodged: 0, Crits: 0, Kills: 0, Damage: 0, MaxHit: 0 };
    for (const f of Object.keys(cur)) cur[f] = f === 'MaxHit' ? Math.max(cur[f], s[f] ?? 0) : cur[f] + (s[f] ?? 0);
    skills.set(key, cur);
  }
}

const out = [];
if (!all) {
  const name = picked[0];
  const sum = readSummary(name);
  const ev = readEvents(name);
  const h = sum.header ?? {};
  out.push(`# Buổi chơi ${name}`, '',
    `Bắt đầu ${h.started ?? '?'}, dài ${clock(sum.seconds ?? 0)}, vai trò ${h.role ?? 'chưa vào trận'}, giao thức ${h.protocol}, dữ liệu ${h.contentHash}.`,
    `Máy: ${h.gpu ?? '?'}, ${h.cpu ?? '?'} (${h.cores ?? '?'} nhân), cửa sổ ${h.window ?? '?'}.`, '');

  const perf = ev.filter(e => e.type === 'perf' && e.fps != null);
  if (perf.length) {
    const ticks = perf.filter(p => p.hostTickAvgMs != null);
    const pings = perf.filter(p => p.pingMs != null);
    const snaps = perf.filter(p => p.snapAvgBytes != null);
    const received = perf.reduce((a, p) => a + (p.snapReceived ?? 0), 0), lost = perf.reduce((a, p) => a + (p.snapLost ?? 0), 0);
    out.push('## Hiệu năng', '',
      `- FPS trung bình ${fmt(avg(perf.map(p => p.fps)))}, thấp nhất trong một khoảng 10 giây ${fmt(Math.min(...perf.map(p => p.fps)))}.`,
      `- Khung chậm hơn 50 ms: ${sum.slowFrames} trên ${sum.frames} khung. Khung tệ nhất ${fmt(sum.worstFrameMs)} ms.`);
    if (ticks.length) out.push(`- Mô phỏng của host: trung bình ${fmt(avg(ticks.map(p => p.hostTickAvgMs)), 2)} ms mỗi nhịp, tệ nhất ${fmt(sum.worstHostTickMs, 1)} ms (ngưỡng 16,7 ms).`);
    if (snaps.length) out.push(`- Khung trạng thái gửi đi: trung bình ${fmt(avg(snaps.map(p => p.snapAvgBytes)))} byte, lớn nhất ${fmt(Math.max(...snaps.map(p => p.snapMaxBytes)))} byte.`);
    if (pings.length) out.push(`- Ping tới host: trung bình ${fmt(avg(pings.map(p => p.pingMs)))} ms, cao nhất ${fmt(Math.max(...pings.map(p => p.pingMs)))} ms. Mất gói cao nhất ${fmt(Math.max(...pings.map(p => p.lossPct ?? 0)), 2)}%.`);
    if (received + lost > 0) out.push(`- Khung trạng thái nhận được ${received}, mất ${lost} (${fmt(100 * lost / (received + lost), 1)}%).`);
    const last = perf.at(-1), first = perf[0];
    out.push(`- Bộ nhớ C# ${first.managedMb} MB lúc đầu, ${last.managedMb} MB lúc cuối. Số lần dọn rác lớn: ${(last.gc2 ?? 0) - (first.gc2 ?? 0)}.`, '');
  }

  const errors = Object.entries(sum.errors ?? {});
  out.push(`## Lỗi và cảnh báo (${errors.length} loại)`, '');
  for (const [text, e] of errors.slice(0, 25)) out.push(`- ${e.Count} lần, lần đầu ${clock(e.FirstAt)}: ${text}`);
  if (errors.length === 0) out.push('Không có.');
  out.push('');

  const section = (title, type, line) => {
    const rows = ev.filter(e => e.type === type);
    if (rows.length === 0) return;
    out.push(`## ${title} (${rows.length})`, '');
    for (const e of rows.slice(0, 60)) out.push(`- ${clock(e.t)} ${line(e)}`);
    if (rows.length > 60) out.push(`- ... và ${rows.length - 60} dòng nữa`);
    out.push('');
  };
  section('Nhân vật', 'player', e => `${e.player} (${e.who}) cấp ${e.level}, chuyển sinh ${e.cs}, ở ${e.zone}${e.debug ? ', nhân vật test' : ''}`);
  section('Lên cấp', 'level', e => `${e.player}: ${e.from} lên ${e.to} (chuyển sinh ${e.cs})`);
  section('Bước nhiệm vụ', 'quest_step', e => `${e.player}: chuỗi ${e.chain} từ bước ${e.from} sang ${e.to}`);
  section('Phụ bản', 'dungeon_result', e => `${e.dungeon}: ${e.success ? 'thắng' : 'thua'} sau ${clock(e.seconds)}, ${e.stages} ải${e.reason ? ', ' + e.reason : ''}`);
  section('Tử vong', 'death', e => `${e.player} (${e.who}, cấp ${e.level}) bị ${e.killer ?? '?'} [${e.killerUnit ?? '?'}] hạ bằng ${e.skill || 'đòn thường'}`);
  section('Hạ boss và Tinh Anh', 'kill', e => `${e.mob} [${e.unit}]${e.boss ? ' boss' : ''}${e.elite ? ' tinh anh' : ''} bởi ${e.killer ?? '?'}`);
} else {
  out.push(`# Gộp ${picked.length} buổi chơi (${picked[0]} đến ${picked.at(-1)})`, '');
}

const byCaster = new Map();
for (const [key, s] of skills) {
  const [caster, id] = key.split('|');
  if (!byCaster.has(caster)) byCaster.set(caster, []);
  byCaster.get(caster).push({ id, ...s });
}
const heroCasters = [...byCaster.keys()].filter(c => !c.startsWith('mob:') && c !== 'other').sort();
out.push('## Chiêu thức theo nhánh', '');
if (heroCasters.length === 0) out.push('Chưa có chiêu nào được ghi (bộ ghi chỉ thấy chiêu khi máy này là host hoặc chơi đơn).', '');
for (const caster of heroCasters) {
  const [sect, branch] = caster.split('/');
  const used = byCaster.get(caster);
  const usedIds = new Set(used.map(u => u.id));
  const expected = skillList.filter(s => s.sectId === sect && (s.branch === branch || !s.branch) && !s.isPassive);
  const never = expected.filter(s => !usedIds.has(s.id));
  out.push(`### ${caster}: đã dùng ${expected.filter(s => usedIds.has(s.id)).length} trên ${expected.length} chiêu chủ động`, '',
    '| Chiêu | Lần dùng | Không ra đòn | Đòn trượt hết | Trúng | Né | Chí mạng | Sát thương | Đòn mạnh nhất |', '| --- | --- | --- | --- | --- | --- | --- | --- | --- |');
  for (const u of used.sort((a, b) => b.Casts - a.Casts)) {
    const name = skillById.get(u.id)?.name ?? '';
    out.push(`| ${u.id} ${name} | ${u.Casts} | ${u.Casts - u.CastsWithStrike} | ${u.EmptyStrikes} | ${u.Hits} | ${u.Dodged} | ${u.Crits} | ${fmt(u.Damage)} | ${fmt(u.MaxHit)} |`);
  }
  out.push('');
  if (never.length) out.push(`Chưa dùng lần nào: ${never.map(s => `${s.id} ${s.name}`).join(', ')}.`, '');
  const suspicious = used.filter(u => u.Casts >= 3 && u.Hits === 0 && u.Dodged === 0);
  if (suspicious.length) out.push(`Cần xem: dùng từ 3 lần trở lên mà chưa trúng ai (có thể là chiêu buff, hoặc chiêu hỏng): ${suspicious.map(u => u.id).join(', ')}.`, '');
}
const mobCasters = [...byCaster.keys()].filter(c => c.startsWith('mob:')).sort();
if (mobCasters.length) {
  out.push('## Chiêu của quái và boss', '', '| Quái | Chiêu | Lần dùng | Trúng | Sát thương | Đòn mạnh nhất |', '| --- | --- | --- | --- | --- | --- |');
  for (const caster of mobCasters)
    for (const u of byCaster.get(caster).sort((a, b) => b.Casts - a.Casts))
      out.push(`| ${caster.slice(4)} | ${u.id} | ${u.Casts} | ${u.Hits} | ${fmt(u.Damage)} | ${fmt(u.MaxHit)} |`);
  out.push('');
}
console.log(out.join('\n'));
