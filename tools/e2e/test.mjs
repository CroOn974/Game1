// Test de bout en bout du prototype GREFFE : navigateur headless + bot joueur.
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
const OUT = path.join(SHOTS, 'bot');
const DURATION_MS = Number(process.env.DURATION_MS || 100000);
const W = Number(process.env.VW || 1440);
const H = Number(process.env.VH || 900);
fs.mkdirSync(OUT, { recursive: true });

function serve(port) {
  return new Promise((resolve) => {
    const srv = http.createServer((req, res) => {
      let p = decodeURIComponent(req.url.split('?')[0]);
      if (p === '/') p = '/index.html';
      const f = path.join(ROOT, p);
      fs.readFile(f, (err, data) => {
        if (err) { res.writeHead(404); res.end('not found'); return; }
        const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8' };
        res.writeHead(200, { 'Content-Type': types[path.extname(f)] || 'application/octet-stream' });
        res.end(data);
      });
    });
    srv.listen(port, '127.0.0.1', () => resolve(srv));
  });
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

(async () => {
  const srv = await serve(8765);
  const browser = await puppeteer.launch({
    args: [...chromium.args, '--disable-accelerated-2d-canvas', '--disable-gpu-compositing'],
    defaultViewport: { width: W, height: H },
    executablePath: await chromium.executablePath(),
    headless: chromium.headless,
  });
  const page = await browser.newPage();
  const errors = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(`[console.error] ${m.text()}`); });
  page.on('pageerror', (e) => errors.push(`[pageerror] ${e.message}\n${e.stack || ''}`));
  await page.goto('http://127.0.0.1:8765/', { waitUntil: 'load' });
  await sleep(1200);
  await page.screenshot({ path: `${OUT}/01_intro.png` });
  await page.click('#startBtn');
  await sleep(300);

  // --- Bot joueur exécuté dans la page -------------------------------------
  await page.evaluate(() => {
    const D = window.GREFFE_DEBUG;
    const canvas = document.getElementById('gameCanvas');
    const held = new Set();
    let lmb = false;
    let ripFrames = 0;
    let ripHolding = false;
    let lastGraftCount = 0;
    let hostTime = 0;
    let lastHost = null;
    let fpsFrames = 0;
    let fpsT0 = performance.now();
    const bot = { seen: new Set(), stats: { runs: 1, deaths: [], maxWave: 0, maxKills: 0, totalGrafts: 0, organs: new Set(), fps: 0, minFps: 999, aimSeen: 0, exposedSeen: 0, hostTypes: {}, enemyTypes: {}, maxParticles: 0, maxHosts: 0 } };
    window.__bot = bot;

    const key = (type, code) => window.dispatchEvent(new KeyboardEvent(type, { code, bubbles: true }));
    const setKey = (code, on) => {
      if (on && !held.has(code)) { held.add(code); key('keydown', code); }
      else if (!on && held.has(code)) { held.delete(code); key('keyup', code); }
    };
    const mouse = (type, x, y, button = 0) => {
      const ev = new MouseEvent(type, { clientX: x, clientY: y, button, bubbles: true });
      if (type === 'mousedown') canvas.dispatchEvent(ev); else window.dispatchEvent(ev);
    };
    const near = (list, o) => {
      let best = null; let bd = Infinity;
      for (const h of list) { const d = Math.hypot(h.x - o.x, h.y - o.y); if (d < bd) { bd = d; best = h; } }
      return best ? { h: best, d: bd } : null;
    };

    function tick() {
      requestAnimationFrame(tick);
      fpsFrames++;
      const now = performance.now();
      if (now - fpsT0 > 2000) { bot.stats.fps = Math.round((fpsFrames * 1000) / (now - fpsT0)); bot.stats.minFps = Math.min(bot.stats.minFps, bot.stats.fps); fpsFrames = 0; fpsT0 = now; }
      if (D.state) { bot.stats.maxParticles = Math.max(bot.stats.maxParticles, D.state.particles.length); bot.stats.maxHosts = Math.max(bot.stats.maxHosts, D.state.hosts.length); }
      const s = D.state;
      if (!s || !D.running) return;
      bot.stats.maxWave = Math.max(bot.stats.maxWave, s.wave);
      bot.stats.maxKills = Math.max(bot.stats.maxKills, s.kills);
      for (const o of s.organs) if (o) bot.stats.organs.add(o.id);
      if (s.grafts > lastGraftCount) { bot.stats.totalGrafts += s.grafts - lastGraftCount; lastGraftCount = s.grafts; }
      if (s.over) {
        for (const c of [...held]) setKey(c, false);
        if (lmb) { mouse('mouseup', 0, 0, 0); lmb = false; }
        const go = document.getElementById('gameOver');
        if (go && !go.classList.contains('hidden') && !bot.waitingRestart) {
          bot.waitingRestart = true;
          bot.stats.deaths.push({ wave: s.wave, kills: s.kills, grafts: s.grafts, cause: s.deathCause });
          setTimeout(() => { key('keydown', 'KeyR'); key('keyup', 'KeyR'); bot.stats.runs++; lastGraftCount = 0; bot.waitingRestart = false; }, 2500);
        }
        return;
      }
      const p = s.player;
      if (p.state === 'aiming') bot.stats.aimSeen++;
      if (p.state === 'exposed') bot.stats.exposedSeen++;
      const me = p.host && !p.host.dead ? p.host : p;
      if (p.host !== lastHost) { lastHost = p.host; hostTime = 0; if (p.host) { const k = p.host.T.key + (p.host.elite ? '*' : ''); bot.stats.hostTypes[k] = (bot.stats.hostTypes[k] || 0) + 1; } }
      for (const h of s.hosts) { if (h.team === 'enemy') { const k = h.T.key + (h.elite ? '*' : ''); if (!bot.seen.has(h.id)) { bot.seen.add(h.id); bot.stats.enemyTypes[k] = (bot.stats.enemyTypes[k] || 0) + 1; } } }
      hostTime++;
      const enemies = s.hosts.filter((h) => h.team === 'enemy' && !h.dead && h.spawnT <= 0);
      const graftables = s.hosts.filter((h) => D.canGraft(h) && h !== p.host);
      const range = 380;
      const gNear = near(graftables.filter((h) => !h.T.fixture || p.state !== 'grafted'), me);
      let target = null;
      let wantRip = false;

      if (p.state === 'grafted') {
        const h = p.host;
        const e = near(enemies.filter((x) => !x.breached), me) || near(enemies, me);
        target = e ? e.h : null;
        const ripe = h.T.organ && h.sync >= 1;
        const hot = h.heat > 72;
        const weak = h.hp / h.maxHp < 0.4;
        const bored = h.T.fixture && hostTime > 240;
        if (gNear && gNear.d < range && (ripe || hot || weak || bored || Math.random() < 0.004)) wantRip = true;
        if (gNear && gNear.d < range && wantRip) target = gNear.h;
      } else if (p.state === 'exposed') {
        const anyG = near(graftables, me);
        target = anyG ? anyG.h : null;
        if (anyG && anyG.d < range) wantRip = true;
      } else if (p.state === 'aiming') {
        const anyG = near(graftables, me);
        target = anyG ? anyG.h : null;
      }

      if (target) {
        const sc = D.worldToScreen(target.x, target.y);
        mouse('mousemove', sc.x, sc.y);
      }
      // déplacement
      let mx = 0; let my = 0;
      if (target && p.state !== 'flight') {
        const dx = target.x - me.x; const dy = target.y - me.y; const d = Math.hypot(dx, dy) || 1;
        const ranged = me.T && (me.T.key === 'bow' || me.T.key === 'rail');
        const want = p.state === 'exposed' ? 0 : ranged ? 260 : 40;
        const sign = d > want + 20 ? 1 : d < want - 40 ? -1 : 0;
        mx = (dx / d) * sign; my = (dy / d) * sign;
        if (ranged && sign === 0) { mx = -dy / d; my = dx / d; }
      }
      setKey('KeyD', mx > 0.3); setKey('KeyA', mx < -0.3); setKey('KeyS', my > 0.3); setKey('KeyW', my < -0.3);
      // attaque
      const wantAttack = p.state === 'grafted' && enemies.length > 0 && !wantRip;
      if (wantAttack && !lmb) { mouse('mousedown', 0, 0, 0); lmb = true; }
      if (!wantAttack && lmb) { mouse('mouseup', 0, 0, 0); lmb = false; }
      // éjection : maintenir Espace quelques frames puis relâcher
      if (ripHolding) {
        ripFrames--;
        if (ripFrames <= 0 || p.state !== 'aiming') { setKey('Space', false); ripHolding = false; }
      } else if (wantRip && (p.state === 'grafted' || p.state === 'exposed')) {
        setKey('Space', true); ripHolding = true; ripFrames = 6;
      }
    }
    requestAnimationFrame(tick);
  });

  // --- Captures aux moments clés --------------------------------------------
  const t0 = Date.now();
  const shots = { combat: false, aim: false, exposed: false, organ: false, wave3: false, critical: false, gameover: false, flight: false };
  let lastPeriodic = 0;
  let periodicIdx = 0;
  while (Date.now() - t0 < DURATION_MS) {
    await sleep(120);
    let info;
    try {
      info = await page.evaluate(() => {
        const s = window.GREFFE_DEBUG.state;
        const p = s.player;
        return {
          st: p.state, wave: s.wave, kills: s.kills, grafts: s.grafts, organs: s.assimilated,
          heat: p.host ? p.host.heat : 0, over: s.over,
          goShown: !document.getElementById('gameOver').classList.contains('hidden'),
          enemies: s.hosts.filter((h) => h.team === 'enemy').length, parts: s.particles.length,
        };
      });
    } catch (e) { errors.push('[evaluate] ' + e.message); continue; }
    const snap = async (name) => { await page.screenshot({ path: `${OUT}/${name}.png` }); };
    if (!shots.combat && info.enemies >= 3 && info.st === 'grafted') { shots.combat = true; await snap('02_combat'); }
    if (!shots.aim && info.st === 'aiming') { shots.aim = true; await snap('03_aim_bullet_time'); }
    if (!shots.flight && info.st === 'flight') { shots.flight = true; await snap('04_flight'); }
    if (!shots.exposed && info.st === 'exposed') { shots.exposed = true; await snap('05_exposed'); }
    if (!shots.critical && info.heat >= 85) { shots.critical = true; await snap('06_critical_heat'); }
    if (!shots.organ && info.organs > 0) { shots.organ = true; await sleep(250); await snap('07_organ'); }
    if (!shots.wave3 && info.wave >= 3 && info.enemies >= 4) { shots.wave3 = true; await snap('08_wave3'); }
    if (!shots.gameover && info.goShown) { shots.gameover = true; await snap('09_game_over'); }
    if (Date.now() - lastPeriodic > (Number(process.env.PERIOD_MS) || 15000)) { lastPeriodic = Date.now(); await snap(`p${String(periodicIdx++).padStart(2, '0')}_periodic`); }
  }
  const stats = await page.evaluate(() => {
    const st = window.__bot.stats;
    return { ...st, organs: [...st.organs] };
  });
  const final = await page.evaluate(() => {
    const s = window.GREFFE_DEBUG.state;
    return { wave: s.wave, kills: s.kills, grafts: s.grafts, hosts: s.hosts.length, particles: s.particles.length, projectiles: s.projectiles.length };
  });
  console.log('STATS', JSON.stringify(stats, null, 1));
  console.log('FINAL', JSON.stringify(final));
  console.log('SHOTS', JSON.stringify(shots));
  console.log('ERRORS', errors.length);
  for (const e of errors.slice(0, 20)) console.log(e);
  await browser.close();
  srv.close();
})().catch((e) => { console.error('FATAL', e); process.exit(1); });
