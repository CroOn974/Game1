// Manette simulée : démarrage (A), déplacement (stick G), visée (stick D), tir (RT), éjection (LT), pause (Start).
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
}).listen(8768, '127.0.0.1');
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const browser = await puppeteer.launch({
  args: [...chromium.args, '--disable-accelerated-2d-canvas', '--disable-gpu-compositing'],
  defaultViewport: { width: 1280, height: 800 },
  executablePath: await chromium.executablePath(),
  headless: chromium.headless,
});
const page = await browser.newPage();
const errors = [];
page.on('pageerror', (e) => errors.push(`[pageerror] ${e.message}\n${e.stack || ''}`));
page.on('console', (m) => { if (m.type() === 'error') errors.push(`[console.error] ${m.text()}`); });
await page.evaluateOnNewDocument(() => {
  const pad = { id: 'Manette simulée', index: 0, connected: true, mapping: 'standard', axes: [0, 0, 0, 0], buttons: [] };
  for (let i = 0; i < 17; i++) pad.buttons.push({ pressed: false, value: 0 });
  window.__pad = pad;
  window.__setPad = (o) => {
    if (o.axes) pad.axes = o.axes.slice();
    for (let i = 0; i < 17; i++) { const v = o.buttons && o.buttons.includes(i) ? 1 : 0; pad.buttons[i] = { pressed: !!v, value: v }; }
  };
  navigator.getGamepads = () => [pad, null, null, null];
});
await page.goto('http://127.0.0.1:8768/', { waitUntil: 'load' });
await sleep(700);
const set = (o) => page.evaluate((x) => window.__setPad(x), o);
const st = () => page.evaluate(() => {
  const D = window.GREFFE_DEBUG; const s = D.state; const p = s.player;
  return { running: D.running, paused: s.paused, st: p.state, host: p.host && p.host.T.key, x: Math.round(p.x), y: Math.round(p.y), heat: p.host ? Math.round(p.host.heat) : 0, proj: s.projectiles.length };
});
const out = [];
const check = (n, ok, x = '') => { out.push(ok); console.log(`${ok ? 'PASS' : 'FAIL'}  ${n} ${x}`); };

await set({ buttons: [0] }); await sleep(120); await set({});
let s = await st();
check('A démarre la partie', s.running && s.st === 'grafted', JSON.stringify(s));
const x0 = s.x;
await set({ axes: [1, 0, 0, 0] }); await sleep(700); await set({});
s = await st();
check('Stick gauche déplace le châssis', s.x > x0 + 60, `x ${x0} -> ${s.x}`);
await set({ axes: [0, 0, -1, 0], buttons: [7] }); await sleep(900);
s = await st();
check('RT attaque (la chaleur monte)', s.heat > 0, JSON.stringify(s));
await set({});
await set({ buttons: [9] }); await sleep(120); await set({}); await sleep(100);
s = await st();
check('Start met en pause', s.paused);
await set({ buttons: [9] }); await sleep(120); await set({}); await sleep(100);
s = await st();
check('Start reprend', !s.paused);
await set({ axes: [0, 0, -1, 0], buttons: [6] }); await sleep(250);
s = await st();
check('LT maintenu -> bullet-time (visée)', s.st === 'aiming', JSON.stringify(s));
await set({ axes: [0, 0, -1, 0] }); await sleep(600);
s = await st();
check('LT relâché -> éjection', s.st === 'flight' || s.st === 'exposed' || s.st === 'grafted', JSON.stringify(s));
await page.screenshot({ path: path.join(SHOTS, 'scenarios', '19_gamepad.png') });
console.log(`${out.filter(Boolean).length}/${out.length} OK — erreurs: ${errors.length}`);
for (const e of errors.slice(0, 10)) console.log(e);
await browser.close();
srv.close();
