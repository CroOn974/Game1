// Profilage du prototype : coût update / render / HUD selon le mode de rendu du canvas.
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
const MODE = process.env.MODE || 'gpu'; // gpu | cpu
const srv = http.createServer((req, res) => {
  let p = decodeURIComponent(req.url.split('?')[0]);
  if (p === '/') p = '/index.html';
  fs.readFile(path.join(ROOT, p), (err, data) => {
    if (err) { res.writeHead(404); res.end(); return; }
    const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css' };
    res.writeHead(200, { 'Content-Type': types[path.extname(p)] || 'application/octet-stream' });
    res.end(data);
  });
}).listen(8766, '127.0.0.1');

const args = [...chromium.args];
if (MODE === 'cpu') args.push('--disable-accelerated-2d-canvas', '--disable-gpu-compositing');
const browser = await puppeteer.launch({ args, defaultViewport: { width: 1440, height: 900 }, executablePath: await chromium.executablePath(), headless: chromium.headless });
const page = await browser.newPage();
const errors = [];
page.on('pageerror', (e) => errors.push(e.message));
await page.goto('http://127.0.0.1:8766/', { waitUntil: 'load' });
await new Promise((r) => setTimeout(r, 800));
await page.click('#startBtn');
await new Promise((r) => setTimeout(r, 1500));
const r = await page.evaluate(async () => {
  const D = window.GREFFE_DEBUG;
  const out = {};
  out.base = D.profile(30);
  // Mesure fine du rendu : on neutralise des étapes une par une via des sondes temporaires
  const fps = await new Promise((res) => {
    let n = 0; const t0 = performance.now();
    function f() { n++; if (performance.now() - t0 < 3000) requestAnimationFrame(f); else res(n / 3); }
    requestAnimationFrame(f);
  });
  out.rafFps = +fps.toFixed(1);
  out.hosts = D.state.hosts.length;
  return out;
});
console.log(MODE, JSON.stringify(r), 'errors:', errors.length, errors.slice(0, 3));
await browser.close();
srv.close();
