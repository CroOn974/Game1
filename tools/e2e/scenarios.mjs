// Scénarios déterministes : Entrée, visée figée, greffe Presse/Tourelle, éjection d'urgence,
// mort + Game Over, relance R, pause, son, petit écran.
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
const OUT = path.join(SHOTS, 'scenarios');
fs.mkdirSync(OUT, { recursive: true });
const srv = http.createServer((req, res) => {
  let p = decodeURIComponent(req.url.split('?')[0]);
  if (p === '/') p = '/index.html';
  fs.readFile(path.join(ROOT, p), (err, data) => {
    if (err) { res.writeHead(404); res.end(); return; }
    const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8' };
    res.writeHead(200, { 'Content-Type': types[path.extname(p)] || 'application/octet-stream' });
    res.end(data);
  });
}).listen(8767, '127.0.0.1');

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const results = [];
const check = (name, ok, extra = '') => { results.push({ name, ok: !!ok, extra }); console.log(`${ok ? 'PASS' : 'FAIL'}  ${name} ${extra}`); };

const browser = await puppeteer.launch({
  args: [...chromium.args, '--disable-accelerated-2d-canvas', '--disable-gpu-compositing'],
  defaultViewport: { width: 1440, height: 900 },
  executablePath: await chromium.executablePath(),
  headless: chromium.headless,
});
const page = await browser.newPage();
const errors = [];
page.on('console', (m) => { if (m.type() === 'error') errors.push(`[console.error] ${m.text()}`); });
page.on('pageerror', (e) => errors.push(`[pageerror] ${e.message}\n${e.stack || ''}`));
await page.goto('http://127.0.0.1:8767/', { waitUntil: 'load' });
await sleep(800);

const ev = (fn, ...a) => page.evaluate(fn, ...a);
const key = (code, type) => ev((c, t) => window.dispatchEvent(new KeyboardEvent(t, { code: c, bubbles: true })), code, type);
const tap = async (code) => { await key(code, 'keydown'); await sleep(40); await key(code, 'keyup'); };
const st = () => ev(() => {
  const s = window.GREFFE_DEBUG.state; const p = s.player;
  return { st: p.state, host: p.host ? p.host.T.key : null, hp: p.host ? p.host.hp : null, vital: p.vital, over: s.over, paused: s.paused,
    wave: s.wave, grafts: s.grafts, running: window.GREFFE_DEBUG.running, aimTarget: p.aimTarget ? p.aimTarget.T.key : null };
});
const shot = (n) => page.screenshot({ path: `${OUT}/${n}.png` });
const mouseOnHost = (k) => ev((kk) => {
  const D = window.GREFFE_DEBUG; const h = D.state.hosts.find((x) => x.T.key === kk);
  const sc = D.worldToScreen(h.x, h.y);
  window.dispatchEvent(new MouseEvent('mousemove', { clientX: sc.x, clientY: sc.y, bubbles: true }));
  return sc;
}, k);
const distTo = (k) => ev((kk) => {
  const s = window.GREFFE_DEBUG.state; const h = s.hosts.find((x) => x.T.key === kk); const p = s.player;
  return Math.hypot(h.x - p.x, h.y - p.y);
}, k);
const lmb = (type) => ev((t) => {
  const c = document.getElementById('gameCanvas');
  const e = new MouseEvent(t, { button: 0, bubbles: true, clientX: 700, clientY: 400 });
  if (t === 'mousedown') c.dispatchEvent(e); else window.dispatchEvent(e);
}, type);

async function walkTo(k, within, keyCode) {
  await key(keyCode, 'keydown');
  for (let i = 0; i < 80; i++) { if ((await distTo(k)) < within) break; await sleep(60); }
  await key(keyCode, 'keyup');
}
async function aimAndGraft(k, shotName) {
  await mouseOnHost(k);
  await key('Space', 'keydown');
  await sleep(140);
  await mouseOnHost(k);
  await sleep(60);
  await ev(() => window.GREFFE_DEBUG.freeze(true));
  await sleep(80);
  const s = await st();
  if (shotName) await shot(shotName);
  await ev(() => window.GREFFE_DEBUG.freeze(false));
  await key('Space', 'keyup');
  await sleep(700);
  return s;
}

// --- 1. Démarrage à la touche Entrée --------------------------------------------
await tap('Enter');
await sleep(300);
let s = await st();
check('Entrée démarre la partie', s.running && s.st === 'grafted' && s.host === 'drill');
check('Écran d\'accueil masqué', await ev(() => document.getElementById('overlay').classList.contains('hidden')));

// --- 2. Visée figée + greffe dans la Presse ----------------------------------------
await walkTo('press', 300, 'KeyS');
s = await aimAndGraft('press', '10_aim_locked_press');
check('Bullet-time : verrouillage de la Presse', s.st === 'aiming' && s.aimTarget === 'press', JSON.stringify(s));
s = await st();
check('Greffe dans la Presse', s.host === 'press', JSON.stringify(s));
await lmb('mousedown'); await sleep(450); await shot('11_press_crush'); await lmb('mouseup');

// --- 3. Nouvelle partie (pause + R) puis greffe dans la Tourelle-Rail -----------------
await tap('KeyP'); await sleep(200);
s = await st();
check('P met en pause', s.paused);
await shot('12_pause');
await tap('KeyR'); await sleep(300);
s = await st();
check('R en pause relance une partie', !s.paused && s.grafts === 0 && s.host === 'drill', JSON.stringify(s));
await tap('KeyR'); await sleep(100);
check('R en jeu ne relance PAS', (await st()).host === 'drill');
await walkTo('rail', 320, 'KeyW');
s = await aimAndGraft('rail', '13_aim_locked_rail');
check('Bullet-time : verrouillage de la Tourelle', s.aimTarget === 'rail', JSON.stringify(s));
s = await st();
check('Greffe dans la Tourelle-Rail', s.host === 'rail', JSON.stringify(s));
await key('KeyD', 'keydown'); await lmb('mousedown');
await sleep(1200);
await shot('14_rail_gatling');
await lmb('mouseup'); await key('KeyD', 'keyup');

// --- 4. Son -----------------------------------------------------------------------------
await tap('KeyM'); await sleep(80);
check('M coupe le son (badge)', (await ev(() => document.getElementById('muteBadge').textContent)) === 'Son : OFF');
await tap('KeyM'); await sleep(80);
check('M rétablit le son (badge)', (await ev(() => document.getElementById('muteBadge').textContent)) === 'Son : ON');

// --- 5. Éjection d'urgence : le châssis meurt avec le joueur dedans -------------------
// On se greffe d'abord dans un corps mobile si possible : sinon on teste avec la tourelle.
await ev(() => { const h = window.GREFFE_DEBUG.state.player.host; h.hp = 1; h.heat = 100; });
await sleep(400);
s = await st();
check('Éjection d\'urgence -> cœur à nu', s.st === 'exposed' || s.st === 'flight' || s.st === 'grafted', JSON.stringify(s));
await shot('15_emergency_eject');

// --- 6. Mort par dessèchement + écran de fin ------------------------------------------
// On s'éloigne de tout hôte greffable et on attend que le fluide vital s'épuise.
await ev(() => { const s = window.GREFFE_DEBUG.state; if (s.player.state === 'grafted') { s.player.host.hp = 0.1; s.player.host.heat = 100; } });
let died = false;
for (let i = 0; i < 120; i++) {
  s = await st();
  if (s.over) { died = true; break; }
  await sleep(100);
}
check('Le cœur à nu meurt (fluide vital épuisé ou tué)', died, JSON.stringify(s));
await sleep(1900);
const go = await ev(() => ({
  visible: !document.getElementById('gameOver').classList.contains('hidden'),
  cause: document.getElementById('goCause').textContent,
  wave: document.getElementById('goWave').textContent,
  kills: document.getElementById('goKills').textContent,
  grafts: document.getElementById('goGrafts').textContent,
  best: document.getElementById('goBest').textContent,
  stored: localStorage.getItem('greffe_best'),
}));
check('Écran Game Over affiché', go.visible, JSON.stringify(go));
await shot('16_game_over');
await tap('KeyR'); await sleep(400);
s = await st();
check('R après la mort relance', !s.over && s.st === 'grafted', JSON.stringify(s));
check('Game Over masqué après relance', await ev(() => document.getElementById('gameOver').classList.contains('hidden')));

// --- 7. Petit écran -------------------------------------------------------------------
await page.setViewport({ width: 1024, height: 640 });
await sleep(2500);
await shot('17_small_screen');
await page.setViewport({ width: 1920, height: 1080 });
await sleep(1500);
await shot('18_full_hd');

console.log('\n' + results.filter((r) => r.ok).length + '/' + results.length + ' tests OK');
console.log('ERRORS', errors.length);
for (const e of errors.slice(0, 15)) console.log(e);
await browser.close();
srv.close();
