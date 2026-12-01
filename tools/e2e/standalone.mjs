// Vérifie que la version autonome (un seul fichier HTML) fonctionne ouverte directement depuis le disque (file://).
import chromium from '@sparticuz/chromium';
import puppeteer from 'puppeteer-core';
import path from 'path';
import { fileURLToPath, pathToFileURL } from 'url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const FILE = path.resolve(HERE, '../../prototype/greffe-autonome.html');
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const browser = await puppeteer.launch({
  args: [...chromium.args, '--disable-accelerated-2d-canvas', '--disable-gpu-compositing', '--allow-file-access-from-files'],
  executablePath: await chromium.executablePath(),
  headless: chromium.headless,
  defaultViewport: { width: 1280, height: 720 },
});
const page = await browser.newPage();
const errors = [];
page.on('pageerror', (e) => errors.push(String(e)));
page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
page.on('requestfailed', (r) => errors.push('requête échouée : ' + r.url()));

await page.goto(pathToFileURL(FILE).href, { waitUntil: 'load' });
await sleep(500);
const results = [];
const check = (name, ok, extra = '') => { results.push(ok); console.log(`${ok ? 'PASS' : 'FAIL'}  ${name} ${extra}`); };

check('API de débogage présente', await page.evaluate(() => !!window.GREFFE_DEBUG));
await page.keyboard.press('Enter');
await sleep(2500);
const st = await page.evaluate(() => {
  const d = window.GREFFE_DEBUG; const s = d.state;
  return { running: d.running, st: s.player.state, hosts: s.hosts.length, wave: s.wave };
});
check('La partie démarre (Entrée)', st.running && st.st === 'grafted', JSON.stringify(st));
check('Machines du décor + corps de départ présents', st.hosts >= 3);
await sleep(2500);
const wave = await page.evaluate(() => window.GREFFE_DEBUG.state.wave);
check('La première vague arrive', wave >= 1, 'vague ' + wave);
check('Aucune erreur JavaScript / ressource manquante', errors.length === 0, errors.slice(0, 3).join(' | '));

await browser.close();
const ok = results.filter(Boolean).length;
console.log(`\n${ok}/${results.length} tests OK`);
process.exit(ok === results.length ? 0 : 1);
