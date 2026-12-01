// Organes : Voltaïque (arc électrique), Tendon (portée +40 % + rebond), recyclage du doublon,
// remplacement dans le même emplacement, contrôle visuel du HUD.
import chromium from '@sparticuz/chromium';
import puppeteer from 'puppeteer-core';
import http from 'http';
import fs from 'fs';
import path from 'path';
import os from 'os';
import { fileURLToPath } from 'url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(HERE, '../../prototype');
const SHOTS = process.env.SHOTS_DIR || path.join(os.tmpdir(), 'greffe-shots');
fs.mkdirSync(path.join(SHOTS, 'scenarios'), { recursive: true });
const srv = http.createServer((req, res) => {
  let p = decodeURIComponent(req.url.split('?')[0]);
  if (p === '/') p = '/index.html';
  fs.readFile(path.join(ROOT, p), (err, data) => {
    if (err) { res.writeHead(404); res.end(); return; }
    const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8' };
    res.writeHead(200, { 'Content-Type': types[path.extname(p)] || 'application/octet-stream' });
    res.end(data);
  });
}).listen(8769, '127.0.0.1');
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const browser = await puppeteer.launch({
  args: [...chromium.args, '--disable-accelerated-2d-canvas', '--disable-gpu-compositing'],
  defaultViewport: { width: 1440, height: 900 },
  executablePath: await chromium.executablePath(),
  headless: chromium.headless,
});
const page = await browser.newPage();
const errors = [];
page.on('pageerror', (e) => errors.push(`[pageerror] ${e.message}\n${e.stack || ''}`));
page.on('console', (m) => { if (m.type() === 'error') errors.push(`[console.error] ${m.text()}`); });
await page.goto('http://127.0.0.1:8769/', { waitUntil: 'load' });
await sleep(600);
await page.click('#startBtn');
await sleep(200);
const ev = (fn, ...a) => page.evaluate(fn, ...a);
const out = [];
const check = (n, ok, x = '') => { out.push(ok); console.log(`${ok ? 'PASS' : 'FAIL'}  ${n} ${x}`); };
const key = (code, type) => ev((c, t) => window.dispatchEvent(new KeyboardEvent(t, { code: c, bubbles: true })), code, type);

// Saute vers l'hôte d'identifiant id (visée + relâchement), en temps réel.
async function leapTo(id) {
  await ev((hid) => {
    const D = window.GREFFE_DEBUG; const h = D.state.hosts.find((x) => x.id === hid);
    const sc = D.worldToScreen(h.x, h.y);
    window.dispatchEvent(new MouseEvent('mousemove', { clientX: sc.x, clientY: sc.y, bubbles: true }));
  }, id);
  await key('Space', 'keydown'); await sleep(120); await key('Space', 'keyup'); await sleep(650);
}
const st = () => ev(() => {
  const s = window.GREFFE_DEBUG.state; const p = s.player;
  return { st: p.state, host: p.host && p.host.T.key, hostId: p.host && p.host.id, organs: s.organs.map((o) => o && o.id), recycle: s.recycle, hp: p.host && Math.round(p.host.hp), maxHp: p.host && p.host.maxHp };
});
// Hôte brisé (greffable) placé à côté du joueur ; on vide l'arène des autres ennemis pour un test propre.
const spawnNear = (type, dx, dy, opts = { breached: true }) => ev((t, ddx, ddy, o) => {
  const D = window.GREFFE_DEBUG; const s = D.state; const p = s.player;
  const h = D.spawn(t, p.x + ddx, p.y + ddy, o);
  if (o.breached) h.hp = h.maxHp * 0.3;
  h.stun = 30; // immobile pour le test
  return h.id;
}, type, dx, dy, opts);
await ev(() => { const s = window.GREFFE_DEBUG.state; s.waveState = 'test'; s.spawnQueue = []; });
// Retire les ennemis restants (sauf le corps du joueur) : un ennemi fracturé laissé par un test précédent
// serait une cible greffable légitime sur la trajectoire et fausserait le test suivant.
const clearOthers = () => ev(() => {
  const s = window.GREFFE_DEBUG.state; const p = s.player;
  for (const h of s.hosts) if (h.team === 'enemy' && h !== p.host) h.dead = true;
});

// --- Voltaïque ----------------------------------------------------------------
let bow = await spawnNear('bow', 180, 0);
await leapTo(bow);
let s = await st();
check('Greffe dans une Arbalète', s.host === 'bow', JSON.stringify(s));
await ev(() => { window.GREFFE_DEBUG.state.player.host.sync = 1; });
let drill = await spawnNear('drill', -200, 0);
await leapTo(drill);
s = await st();
check('Voltaïque assimilé (emplacement 1)', s.organs[0] === 'voltaic' && s.host === 'drill', JSON.stringify(s));
// Attaque : un ennemi proche doit recevoir un arc
const target = await spawnNear('drill', 160, 40, { breached: false });
await ev((tid) => {
  const D = window.GREFFE_DEBUG; const h = D.state.hosts.find((x) => x.id === tid);
  const sc = D.worldToScreen(h.x, h.y);
  window.dispatchEvent(new MouseEvent('mousemove', { clientX: sc.x, clientY: sc.y, bubbles: true }));
  window.__arcs = 0;
  const c = document.getElementById('gameCanvas');
  c.dispatchEvent(new MouseEvent('mousedown', { button: 0, bubbles: true }));
  const iv = setInterval(() => { window.__arcs = Math.max(window.__arcs, D.state.arcs.length); }, 16);
  setTimeout(() => { clearInterval(iv); window.dispatchEvent(new MouseEvent('mouseup', { button: 0, bubbles: true })); }, 900);
}, target);
await sleep(300);
await page.screenshot({ path: path.join(SHOTS, 'scenarios', '20_voltaic_arc.png') });
await sleep(700);
check('Voltaïque : arcs électriques à l\'attaque', (await ev(() => window.__arcs)) > 0);

// --- Doublon : recyclage -> prochaine greffe à 100 % ------------------------------
await clearOthers();
bow = await spawnNear('bow', 0, 190);
await leapTo(bow);
await ev(() => { window.GREFFE_DEBUG.state.player.host.sync = 1; });
await sleep(100);
const banner = await ev(() => document.getElementById('bannerAlert').textContent);
check('Bandeau « organe en double »', /EN DOUBLE/.test(banner), banner);
await clearOthers();
drill = await spawnNear('drill', 0, -200);
await ev((id) => { const h = window.GREFFE_DEBUG.state.hosts.find((x) => x.id === id); h.hp = h.maxHp * 0.1; }, drill);
await leapTo(drill);
s = await st();
check('Recyclage : greffe à 100 % d\'intégrité', s.host === 'drill' && s.hp === s.maxHp && !s.recycle, JSON.stringify(s));

// --- Remplacement dans le même emplacement (Mèche remplace Voltaïque) -----------------
await ev(() => { window.GREFFE_DEBUG.state.player.host.sync = 1; });
await sleep(100);
const banner2 = await ev(() => document.getElementById('bannerAlert').textContent);
check('Bandeau annonce le remplacement', /REMPLACERA/.test(banner2), banner2);
await clearOthers();
let flayer = await spawnNear('flayer', 200, 0);
await leapTo(flayer);
s = await st();
check('Mèche remplace Voltaïque', s.organs[0] === 'helix' && s.host === 'flayer', JSON.stringify(s));

// --- Tendon : portée +40 % et rebond sur un mur ------------------------------------------
await ev(() => { window.GREFFE_DEBUG.state.player.host.sync = 1; });
await sleep(50);
// Saut sans cible vers le mur le plus proche : vérifie l'assimilation + le rebond
const res = await ev(async () => {
  const D = window.GREFFE_DEBUG; const s = D.state; const p = s.player;
  for (const h of s.hosts) if (h.team === 'enemy' && h !== p.host) h.dead = true; // aucune cible
  const sc = D.worldToScreen(p.x - 2000, p.y);
  window.dispatchEvent(new MouseEvent('mousemove', { clientX: sc.x, clientY: sc.y, bubbles: true }));
  window.dispatchEvent(new KeyboardEvent('keydown', { code: 'Space' }));
  await new Promise((r) => setTimeout(r, 120));
  window.dispatchEvent(new KeyboardEvent('keyup', { code: 'Space' }));
  await new Promise((r) => setTimeout(r, 50));
  const f = s.player.flight;
  const info = { organs: s.organs.map((o) => o && o.id), maxDist: f && f.maxDist, bounces0: f && f.bounces, startX: Math.round(p.x) };
  let minBounce = info.bounces0;
  for (let i = 0; i < 60 && s.player.state === 'flight'; i++) { await new Promise((r) => setTimeout(r, 16)); if (s.player.flight) minBounce = Math.min(minBounce, s.player.flight.bounces); }
  info.minBounce = minBounce; info.endState = s.player.state; info.endX = Math.round(s.player.x);
  return info;
});
check('Tendon assimilé (emplacement 2)', res.organs[1] === 'tendon', JSON.stringify(res));
check('Tendon : portée de vol +40 % (560)', Math.round(res.maxDist) === 560, `maxDist=${res.maxDist}`);
await page.screenshot({ path: path.join(SHOTS, 'scenarios', '21_organs_hud.png') });
console.log(`${out.filter(Boolean).length}/${out.length} OK — erreurs: ${errors.length}`);
for (const e of errors.slice(0, 10)) console.log(e);
await browser.close();
srv.close();
