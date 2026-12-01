/*
 * GREFFE — Parasite Mécanique
 * Prototype jouable du "core loop" (Canvas 2D + JavaScript pur, aucune dépendance).
 *
 * Boucle : INCARNER & SURCADENCER -> FRACTURER -> ÉJECTION BALISTIQUE (bullet-time) -> GREFFE À CHAUD
 * But : valider le "game feel" avant / pendant la production Unity.
 *
 * Organisation du fichier :
 *   1. Constantes & données de design (châssis, organes, vagues)
 *   2. Outils
 *   3. DOM, canvas, sprites de lumière
 *   4. Audio procédural (Web Audio, aucun fichier son)
 *   5. Entrées (clavier physique ZQSD/WASD, souris, manette)
 *   6. État de partie & création des entités
 *   7. Monde : collisions & lignes de vue
 *   8. Joueur : Parasite, visée, vol balistique, greffe
 *   9. Hôtes : attaques du joueur, IA, surcharge des corps abandonnés, dégâts
 *  10. Projectiles, zones, vagues
 *  11. Effets (particules, décalques au sol)
 *  12. Rendu
 *  13. Interface (HUD DOM)
 *  14. Boucle principale
 */
(() => {
  'use strict';

  // ===========================================================================
  // 1. CONSTANTES & DONNÉES DE DESIGN
  // ===========================================================================
  const WORLD_W = 2000;
  const WORLD_H = 1250;
  const WALL = 50;
  const VIEW_W = 1450; // portion du monde visible visée (indépendante de la résolution)
  const VIEW_H = 840;
  const TAU = Math.PI * 2;

  const AIM_TIMESCALE = 0.16;  // vitesse du monde pendant la visée (bullet-time)
  const AIM_MAX_HOST = 1.0;    // durée max (temps réel) de la visée depuis un châssis
  const AIM_MAX_GROUND = 0.7;  // ... depuis le sol
  const VITAL_MAX = 4.5;       // secondes de survie du Cœur à nu
  const CORE_R = 9;
  const CRAWL_SPEED = 270;
  const FLIGHT_SPEED = 1150;
  const FLIGHT_RANGE = 400;
  const GRAFT_HP_FLOOR = 0.55; // une greffe restaure au moins 55 % d'intégrité
  const CRITICAL_HEAT = 85;
  const MAX_PARTICLES = 1400;

  const COL = {
    core: '#ff2e4c', coreLight: '#ffc2cc', cyan: '#4bf3d0', heat: '#ff7a1a', gold: '#f5c15a',
    frost: '#9be8ff', volt: '#b8a4ff', danger: '#ff3b3b', amber: '#ffb347', white: '#ffffff',
    flash: '#fff2c4', spark: '#ffd38a',
  };

  // Machines du décor
  const RAIL = { y: WALL + 36, x0: 430, x1: WORLD_W - 430 };
  const PRESS = { x: WORLD_W / 2, y: WORLD_H - WALL - 46, w: 130, h: 92 };

  const OBSTACLES = [
    { kind: 'circle', x: 560, y: 430, r: 44 },
    { kind: 'circle', x: 1440, y: 430, r: 44 },
    { kind: 'circle', x: 560, y: 860, r: 44 },
    { kind: 'circle', x: 1440, y: 860, r: 44 },
    { kind: 'rect', x: 360, y: 640, w: 86, h: 150 },
    { kind: 'rect', x: 1640, y: 640, w: 86, h: 150 },
    { kind: 'rect', x: PRESS.x, y: PRESS.y, w: PRESS.w, h: PRESS.h, press: true },
  ];
  const HATCHES = [
    { x: 150, y: 165 }, { x: 1850, y: 165 }, { x: 150, y: 1085 }, { x: 1850, y: 1085 },
    { x: 110, y: 420 }, { x: 1890, y: 420 }, { x: 110, y: 860 }, { x: 1890, y: 860 },
  ];
  const VENTS = [{ x: 800, y: 250 }, { x: 1210, y: 1010 }, { x: 260, y: 300 }, { x: 1750, y: 980 }];
  const RIVETS = [[6, 6], [71, 6], [6, 71], [71, 71]];

  /**
   * Catalogue des châssis. Même structure que les ScriptableObjects HostArchetypeSO côté Unity.
   * ai*  : comportement quand une IA pilote le corps
   * le reste : comportement quand le Parasite (joueur) est greffé dedans
   */
  const HOST_TYPES = {
    drill: {
      key: 'drill', name: 'LARVE-FOREUSE', r: 22, hp: 110, speed: 150, playerSpeed: 235, mass: 1,
      body: '#7a4f2a', trim: '#c9843a', dark: '#2e1f12',
      aiReach: 30, aiWindup: 0.3, aiCooldown: 0.85, aiDamage: 11,
      attack: 'drill', cooldown: 0.09, damage: 7, heat: 1.9, range: 62, arc: 0.8,
      overload: 'torpedo', blastR: 125, blastD: 70,
      organ: 'helix', breach: 0.4,
    },
    bow: {
      key: 'bow', name: 'SENTINELLE ARBALÈTE', r: 20, hp: 90, speed: 115, playerSpeed: 215, mass: 0.9,
      body: '#46505e', trim: '#a9bccf', dark: '#1b2028',
      aiPreferred: 330, aiWindup: 0.55, aiCooldown: 1.8, aiDamage: 14, aiBoltSpeed: 600,
      attack: 'bolt', cooldown: 0.3, damage: 24, heat: 7.5, boltSpeed: 1150,
      overload: 'nova', blastR: 80, blastD: 30, shards: 14, shardD: 24,
      organ: 'voltaic', breach: 0.4,
    },
    anvil: {
      key: 'anvil', name: "PORTEUR D'ENCLUME", r: 31, hp: 280, speed: 82, playerSpeed: 165, mass: 3,
      body: '#3b3f45', trim: '#b08d57', dark: '#16181b',
      aiReach: 70, aiWindup: 0.8, aiCooldown: 2.3, aiDamage: 30, slamRadius: 100,
      attack: 'slam', cooldown: 0.8, playerWindup: 0.18, damage: 60, heat: 20, slamRadiusPlayer: 115,
      shield: true, shieldArc: 1.05,
      overload: 'molten', blastR: 175, blastD: 90, fireR: 130, fireDps: 30, fireT: 3.5,
      organ: 'cryo', breach: 0.4,
    },
    flayer: {
      key: 'flayer', name: "ÉCORCHEUR D'HORLOGE", r: 19, hp: 120, speed: 190, playerSpeed: 265, mass: 0.8,
      body: '#5a2f2a', trim: '#e0b25a', dark: '#241210',
      aiOrbit: 190, aiWindup: 0.5, aiCooldown: 2.5, aiDamage: 22, aiDashSpeed: 1250, aiDashTime: 0.22,
      attack: 'dash', cooldown: 0.42, damage: 30, heat: 12, dashSpeed: 1350, dashTime: 0.12,
      overload: 'whirl', blastR: 95, blastD: 35, whirlR: 95, whirlD: 13, whirlT: 2.2,
      organ: 'tendon', breach: 0.4,
    },
    rail: {
      key: 'rail', name: 'TOURELLE-RAIL', r: 24, hp: 160, playerSpeed: 260, mass: 50,
      fixture: true, onRail: true,
      body: '#4a4136', trim: '#d6a24e', dark: '#1d1914',
      attack: 'gatling', cooldown: 0.085, damage: 8, heat: 3.4, spread: 0.07, bulletSpeed: 1300,
      overload: 'steam', blastR: 110, blastD: 45, offlineTime: 9,
      organ: null,
    },
    press: {
      key: 'press', name: 'PRESSE HYDRAULIQUE', r: 44, hp: 320, playerSpeed: 0, mass: 50,
      fixture: true, stationary: true, fixedAngle: true,
      body: '#3d3a33', trim: '#e0a030', dark: '#171612',
      attack: 'press', cooldown: 1.2, playerWindup: 0.22, damage: 140, heat: 26, zoneW: 190, zoneD: 165,
      overload: 'steam', blastR: 140, blastD: 60, offlineTime: 10,
      organ: null,
    },
  };

  const SLOT_NAMES = ['VENTRICULE', 'GANGLION', 'GLANDE THERMIQUE'];
  const SLOT_HINTS = [
    'Vide — synchronise une Foreuse ou une Arbalète à 100 %',
    'Vide — synchronise un Écorcheur à 100 %',
    "Vide — synchronise un Porteur d'Enclume à 100 %",
  ];
  /** Greffons portatifs : ils modifient TOUS les corps que le Parasite habite. */
  const ORGANS = {
    helix: { id: 'helix', slot: 0, name: 'MÈCHE HÉLICOÏDALE', desc: "+30 % de dégâts. Les thorax se fracturent dès 55 % d'intégrité." },
    voltaic: { id: 'voltaic', slot: 0, name: 'VENTRICULE VOLTAÏQUE', desc: "Chaque attaque lance un arc électrique sur l'ennemi le plus proche." },
    tendon: { id: 'tendon', slot: 1, name: 'TENDON ÉLASTIQUE', desc: 'Éjection +40 % de portée, rebondit sur les murs et lacère les ennemis survolés.' },
    cryo: { id: 'cryo', slot: 2, name: 'LIQUIDE CRYO-VISQUEUX', desc: 'Chaque greffe gèle les ennemis proches (1,5 s). -25 % de chaleur générée.' },
  };

  const DEATH_TEXT = {
    drill: 'Broyé par une Larve-Foreuse pendant que le Cœur était à nu.',
    bolt: 'Cloué au sol par un carreau de Sentinelle.',
    slam: "Écrasé sous l'enclume d'un Porteur.",
    dash: "Lacéré par un Écorcheur d'Horloge.",
    vital: "Fluide vital épuisé : le Cœur s'est desséché hors de tout châssis.",
  };
  const WAVE_LINES = {
    1: 'Fracture leurs thorax. Vole leurs corps.',
    2: "Surchauffe un châssis puis arrache-toi : l'ancien corps explosera.",
    3: "Porteur d'Enclume : son bouclier frontal encaisse tout. Contourne-le.",
    4: 'Écorcheurs en approche : esquive leurs traits de charge rouges.',
  };
  const FLAVOR = [
    "La Fosse s'emballe…",
    'Les Purificateurs affluent des trappes.',
    'Le Fondoir réclame sa chair.',
    'Plus vite. Plus chaud. Plus loin.',
  ];

  // ===========================================================================
  // 2. OUTILS
  // ===========================================================================
  const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
  const lerp = (a, b, t) => a + (b - a) * t;
  const rand = (a, b) => a + Math.random() * (b - a);
  const randInt = (a, b) => Math.floor(rand(a, b + 1));
  const pick = (arr) => arr[Math.floor(Math.random() * arr.length)];
  const dist = (ax, ay, bx, by) => Math.hypot(bx - ax, by - ay);
  const angleTo = (ax, ay, bx, by) => Math.atan2(by - ay, bx - ax);
  const damp = (current, target, rate, dt) => lerp(current, target, 1 - Math.exp(-rate * dt));

  function wrapAngle(a) {
    if (!isFinite(a)) return 0;
    return ((((a + Math.PI) % TAU) + TAU) % TAU) - Math.PI;
  }
  const angleDiff = (from, to) => wrapAngle(to - from);
  function rotateTowards(a, target, maxStep) {
    const d = angleDiff(a, target);
    if (Math.abs(d) <= maxStep) return wrapAngle(target);
    return wrapAngle(a + Math.sign(d) * maxStep);
  }
  function easeOutBack(t) {
    const c1 = 1.70158;
    const c3 = c1 + 1;
    return 1 + c3 * Math.pow(t - 1, 3) + c1 * Math.pow(t - 1, 2);
  }
  function mulberry32(seed) {
    return function next() {
      seed |= 0;
      seed = (seed + 0x6d2b79f5) | 0;
      let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
      t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }
  function hexToRgb(hex) {
    const n = parseInt(hex.slice(1), 16);
    return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
  }
  function rgba(hex, a) {
    const c = hexToRgb(hex);
    return `rgba(${c[0]},${c[1]},${c[2]},${a})`;
  }
  function shade(hex, amt) {
    const c = hexToRgb(hex);
    const f = (v) => clamp(Math.round(v + amt), 0, 255);
    return `rgb(${f(c[0])},${f(c[1])},${f(c[2])})`;
  }
  function rrPath(c, x, y, w, h, r) {
    const rad = Math.max(0, Math.min(r, w / 2, h / 2));
    c.beginPath();
    c.moveTo(x + rad, y);
    c.arcTo(x + w, y, x + w, y + h, rad);
    c.arcTo(x + w, y + h, x, y + h, rad);
    c.arcTo(x, y + h, x, y, rad);
    c.arcTo(x, y, x + w, y, rad);
    c.closePath();
  }
  const FONT = '"Segoe UI", system-ui, -apple-system, sans-serif';

  // ===========================================================================
  // 3. DOM, CANVAS, SPRITES DE LUMIÈRE
  // ===========================================================================
  const $ = (id) => document.getElementById(id);
  const canvas = $('gameCanvas');
  const ctx = canvas.getContext('2d');
  const ui = {
    vesselCard: $('vesselCard'), vesselName: $('vesselName'),
    hpLabel: $('hpLabel'), hpText: $('hpText'), hpBar: $('hpBar'),
    heatText: $('heatText'), heatBar: $('heatBar'), heatHint: $('heatHint'),
    syncLabel: $('syncLabel'), syncText: $('syncText'), syncBar: $('syncBar'),
    waveText: $('waveText'), scoreText: $('scoreText'), banner: $('bannerAlert'),
    organSlots: Array.from(document.querySelectorAll('.organ-slot')),
    overlay: $('overlay'), startBtn: $('startBtn'),
    gameOver: $('gameOver'), goCause: $('goCause'), goWave: $('goWave'), goKills: $('goKills'),
    goGrafts: $('goGrafts'), goOrgans: $('goOrgans'), goBest: $('goBest'), retryBtn: $('retryBtn'),
    muteBadge: $('muteBadge'), controlsBar: $('controlsBar'),
  };

  let dpr = 1;
  let screenW = 1280;
  let screenH = 720;
  let camScale = 1;

  function resize() {
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    screenW = Math.max(320, window.innerWidth || 1280);
    screenH = Math.max(240, window.innerHeight || 720);
    canvas.width = Math.floor(screenW * dpr);
    canvas.height = Math.floor(screenH * dpr);
    canvas.style.width = screenW + 'px';
    canvas.style.height = screenH + 'px';
    camScale = Math.min(screenW / VIEW_W, screenH / VIEW_H);
  }

  const glowCache = Object.create(null);
  function glowSprite(color) {
    let c = glowCache[color];
    if (c) return c;
    c = document.createElement('canvas');
    c.width = 128;
    c.height = 128;
    const g = c.getContext('2d');
    const grd = g.createRadialGradient(64, 64, 0, 64, 64, 64);
    grd.addColorStop(0, rgba(color, 1));
    grd.addColorStop(0.25, rgba(color, 0.55));
    grd.addColorStop(0.6, rgba(color, 0.14));
    grd.addColorStop(1, rgba(color, 0));
    g.fillStyle = grd;
    g.fillRect(0, 0, 128, 128);
    glowCache[color] = c;
    return c;
  }
  /** Halo lumineux additif (les couleurs doivent être en hexadécimal). */
  function drawGlow(x, y, radius, color, alpha) {
    if (!(alpha > 0.01) || !(radius > 0)) return;
    const pa = ctx.globalAlpha;
    const pc = ctx.globalCompositeOperation;
    ctx.globalCompositeOperation = 'lighter';
    ctx.globalAlpha = Math.min(1, alpha);
    ctx.drawImage(glowSprite(color), x - radius, y - radius, radius * 2, radius * 2);
    ctx.globalAlpha = pa;
    ctx.globalCompositeOperation = pc;
  }
  const vignetteCache = Object.create(null);
  function vignetteSprite(color) {
    let c = vignetteCache[color];
    if (c) return c;
    c = document.createElement('canvas');
    c.width = 256;
    c.height = 256;
    const g = c.getContext('2d');
    const grd = g.createRadialGradient(128, 128, 60, 128, 128, 182);
    grd.addColorStop(0, rgba(color, 0));
    grd.addColorStop(1, rgba(color, 1));
    g.fillStyle = grd;
    g.fillRect(0, 0, 256, 256);
    vignetteCache[color] = c;
    return c;
  }
  let scanPattern = null;
  function getScanPattern() {
    if (scanPattern) return scanPattern;
    const c = document.createElement('canvas');
    c.width = 4;
    c.height = 4;
    const g = c.getContext('2d');
    g.fillStyle = 'rgba(0,0,0,0.35)';
    g.fillRect(0, 0, 4, 1);
    scanPattern = ctx.createPattern(c, 'repeat');
    return scanPattern;
  }

  // ===========================================================================
  // 4. AUDIO PROCÉDURAL (Web Audio — aucun fichier son)
  // ===========================================================================
  const Sfx = (() => {
    let ac = null;
    let master = null;
    let noiseBuf = null;
    let muted = false;
    const last = Object.create(null);
    const GAP = {
      drill: 0.07, gatling: 0.06, hit: 0.04, zap: 0.08, explosion: 0.05, bolt: 0.05, alarm: 0.12,
      slash: 0.05, heartbeat: 0.2, breach: 0.06, spawn: 0.2, splat: 0.1, crunch: 0.05, deflect: 0.05, steam: 0.3,
    };

    function init() {
      try {
        if (!ac) {
          const AC = window.AudioContext || window.webkitAudioContext;
          if (!AC) return;
          ac = new AC();
          const comp = ac.createDynamicsCompressor();
          comp.threshold.value = -16;
          comp.ratio.value = 6;
          master = ac.createGain();
          master.gain.value = 0.5;
          master.connect(comp);
          comp.connect(ac.destination);
          noiseBuf = ac.createBuffer(1, ac.sampleRate * 2, ac.sampleRate);
          const data = noiseBuf.getChannelData(0);
          for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
        }
        if (ac.state === 'suspended') ac.resume();
      } catch (err) {
        ac = null;
      }
    }

    function env(g, t0, peak, attack, dur) {
      g.gain.setValueAtTime(0.0001, t0);
      g.gain.exponentialRampToValueAtTime(Math.max(0.0002, peak), t0 + attack);
      g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
    }
    function tone(o) {
      const t0 = ac.currentTime + (o.delay || 0);
      const osc = ac.createOscillator();
      const g = ac.createGain();
      osc.type = o.type || 'sine';
      osc.frequency.setValueAtTime(o.f, t0);
      if (o.f2) osc.frequency.exponentialRampToValueAtTime(Math.max(1, o.f2), t0 + o.dur);
      env(g, t0, o.gain, o.attack || 0.005, o.dur);
      osc.connect(g);
      g.connect(master);
      osc.start(t0);
      osc.stop(t0 + o.dur + 0.05);
    }
    function noise(o) {
      const t0 = ac.currentTime + (o.delay || 0);
      const src = ac.createBufferSource();
      src.buffer = noiseBuf;
      const filt = ac.createBiquadFilter();
      filt.type = o.filter || 'lowpass';
      filt.frequency.setValueAtTime(o.freq || 1000, t0);
      if (o.f2) filt.frequency.exponentialRampToValueAtTime(Math.max(20, o.f2), t0 + o.dur);
      filt.Q.value = o.q || 0.7;
      const g = ac.createGain();
      env(g, t0, o.gain, o.attack || 0.004, o.dur);
      src.connect(filt);
      filt.connect(g);
      g.connect(master);
      src.start(t0, Math.random() * 0.5);
      src.stop(t0 + o.dur + 0.05);
    }

    function play(name, vol = 1) {
      if (!ac || muted || ac.state !== 'running') return;
      const now = ac.currentTime;
      const gap = GAP[name] || 0.03;
      if (last[name] !== undefined && now - last[name] < gap) return;
      last[name] = now;
      const v = vol;
      try {
        switch (name) {
          case 'drill':
            noise({ dur: 0.07, freq: 2600, q: 2.5, gain: 0.07 * v, filter: 'bandpass' });
            tone({ f: 85 + Math.random() * 25, dur: 0.06, type: 'sawtooth', gain: 0.035 * v });
            break;
          case 'bolt':
            tone({ f: 760, f2: 210, dur: 0.12, type: 'triangle', gain: 0.1 * v });
            noise({ dur: 0.05, freq: 3200, gain: 0.05 * v, filter: 'highpass' });
            break;
          case 'gatling':
            noise({ dur: 0.045, freq: 1900, q: 1.2, gain: 0.08 * v, filter: 'bandpass' });
            tone({ f: 150, f2: 70, dur: 0.045, type: 'square', gain: 0.035 * v });
            break;
          case 'slam':
            tone({ f: 120, f2: 34, dur: 0.38, type: 'sine', gain: 0.42 * v });
            noise({ dur: 0.32, freq: 700, f2: 110, gain: 0.3 * v });
            break;
          case 'slash':
            noise({ dur: 0.1, freq: 5200, f2: 1400, q: 1.4, gain: 0.11 * v, filter: 'bandpass' });
            break;
          case 'hit':
            tone({ f: 340, f2: 130, dur: 0.05, type: 'square', gain: 0.04 * v });
            break;
          case 'breach':
            tone({ f: 480, f2: 1500, dur: 0.18, type: 'sine', gain: 0.1 * v });
            tone({ f: 1500, dur: 0.12, type: 'triangle', gain: 0.045 * v, delay: 0.05 });
            break;
          case 'explosion':
            noise({ dur: 0.65, freq: 1500, f2: 70, gain: 0.48 * v });
            tone({ f: 72, f2: 26, dur: 0.5, type: 'sine', gain: 0.42 * v });
            break;
          case 'crunch':
            noise({ dur: 0.22, freq: 900, f2: 200, q: 1.5, gain: 0.22 * v, filter: 'bandpass' });
            tone({ f: 140, f2: 50, dur: 0.18, type: 'square', gain: 0.06 * v });
            break;
          case 'ripout':
            noise({ dur: 0.2, freq: 800, f2: 3200, q: 2, gain: 0.17 * v, filter: 'bandpass' });
            tone({ f: 190, f2: 55, dur: 0.22, type: 'sawtooth', gain: 0.07 * v });
            break;
          case 'graft':
            tone({ f: 95, f2: 42, dur: 0.24, type: 'sine', gain: 0.38 * v });
            noise({ dur: 0.16, freq: 650, q: 4, gain: 0.2 * v, filter: 'bandpass' });
            tone({ f: 880, f2: 1760, dur: 0.1, type: 'triangle', gain: 0.055 * v, delay: 0.04 });
            break;
          case 'aim':
            tone({ f: 240, f2: 90, dur: 0.55, type: 'sine', gain: 0.09 * v });
            noise({ dur: 0.4, freq: 400, f2: 120, gain: 0.05 * v });
            break;
          case 'zap':
            noise({ dur: 0.08, freq: 6200, q: 5, gain: 0.07 * v, filter: 'bandpass' });
            tone({ f: 1300, f2: 280, dur: 0.08, type: 'square', gain: 0.03 * v });
            break;
          case 'cryo':
            noise({ dur: 0.5, freq: 8000, f2: 1800, q: 2, gain: 0.11 * v, filter: 'bandpass' });
            tone({ f: 1700, f2: 760, dur: 0.4, type: 'sine', gain: 0.045 * v });
            break;
          case 'organ':
            [523.25, 659.25, 783.99, 1046.5].forEach((f, i) => tone({ f, dur: 0.24, type: 'triangle', gain: 0.075 * v, delay: i * 0.07 }));
            break;
          case 'ready':
            tone({ f: 660, dur: 0.12, type: 'triangle', gain: 0.06 * v });
            tone({ f: 990, dur: 0.16, type: 'triangle', gain: 0.06 * v, delay: 0.09 });
            break;
          case 'death':
            tone({ f: 210, f2: 28, dur: 1.2, type: 'sawtooth', gain: 0.18 * v });
            noise({ dur: 1.1, freq: 900, f2: 50, gain: 0.32 * v });
            break;
          case 'spawn':
            tone({ f: 280, f2: 620, dur: 0.3, type: 'square', gain: 0.025 * v });
            break;
          case 'wave':
            [392, 523.25, 659.25].forEach((f, i) => tone({ f, dur: 0.28, type: 'square', gain: 0.04 * v, delay: i * 0.11 }));
            break;
          case 'heartbeat':
            tone({ f: 64, f2: 40, dur: 0.14, type: 'sine', gain: 0.3 * v });
            tone({ f: 56, f2: 36, dur: 0.12, type: 'sine', gain: 0.22 * v, delay: 0.16 });
            break;
          case 'alarm':
            tone({ f: 920, dur: 0.07, type: 'square', gain: 0.025 * v });
            break;
          case 'splat':
            noise({ dur: 0.12, freq: 500, q: 3, gain: 0.14 * v, filter: 'bandpass' });
            break;
          case 'deflect':
            tone({ f: 1800, f2: 900, dur: 0.06, type: 'triangle', gain: 0.05 * v });
            break;
          case 'steam':
            noise({ dur: 0.5, freq: 3000, q: 0.6, gain: 0.08 * v, filter: 'highpass' });
            break;
          default:
            break;
        }
      } catch (err) {
        /* un son raté ne doit jamais bloquer le jeu */
      }
    }

    return {
      init,
      play,
      toggle() { muted = !muted; return muted; },
      isMuted: () => muted,
    };
  })();

  // ===========================================================================
  // 5. ENTRÉES — e.code = touche PHYSIQUE : ZQSD en AZERTY == WASD en QWERTY
  // ===========================================================================
  const keys = Object.create(null);
  const input = {
    mx: 640, my: 360, lmb: false, rmb: false,
    usePad: false, pad: null, padAimX: 1, padAimY: 0,
    padRipPrev: false, padStartPrev: false, padAPrev: false,
  };

  function ripHeld() { return !!keys.Space || input.rmb || !!(input.pad && input.pad.rip); }
  function attackHeld() { return input.lmb || !!(input.pad && input.pad.attack); }
  function onRipPressed() { if (state && running) state.ripBuffer = 0.2; }

  function moveVector() {
    let x = 0;
    let y = 0;
    if (keys.KeyA || keys.ArrowLeft) x -= 1;
    if (keys.KeyD || keys.ArrowRight) x += 1;
    if (keys.KeyW || keys.ArrowUp) y -= 1;
    if (keys.KeyS || keys.ArrowDown) y += 1;
    if (input.pad) { x += input.pad.lx; y += input.pad.ly; }
    const m = Math.hypot(x, y);
    if (m > 1) { x /= m; y /= m; }
    return { x, y };
  }
  function mouseWorld() {
    const s = camScale * state.cam.zoom;
    return { x: (input.mx - screenW / 2) / s + state.cam.x, y: (input.my - screenH / 2) / s + state.cam.y };
  }
  function aimPoint() {
    const p = state.player;
    if (input.usePad) {
      const o = p.host && !p.host.dead ? p.host : p;
      const m = Math.hypot(input.padAimX, input.padAimY) || 1;
      return { x: o.x + (input.padAimX / m) * 260, y: o.y + (input.padAimY / m) * 260 };
    }
    return mouseWorld();
  }

  function pollGamepad() {
    let gp = null;
    try {
      const pads = navigator.getGamepads ? navigator.getGamepads() : null;
      if (pads) {
        for (let i = 0; i < pads.length; i++) {
          if (pads[i] && pads[i].connected) { gp = pads[i]; break; }
        }
      }
    } catch (err) {
      gp = null;
    }
    if (!gp) { input.pad = null; return; }
    const dz = (v) => (Math.abs(v || 0) < 0.22 ? 0 : v);
    const btn = (i) => !!(gp.buttons[i] && (gp.buttons[i].pressed || gp.buttons[i].value > 0.35));
    const pad = {
      lx: dz(gp.axes[0]), ly: dz(gp.axes[1]), rx: dz(gp.axes[2]), ry: dz(gp.axes[3]),
      attack: btn(7) || btn(5), rip: btn(6) || btn(0) || btn(4), start: btn(9), a: btn(0),
    };
    input.pad = pad;
    if (Math.hypot(pad.rx, pad.ry) > 0.35) {
      input.padAimX = pad.rx; input.padAimY = pad.ry; input.usePad = true;
    } else if (pad.lx || pad.ly) {
      input.padAimX = pad.lx; input.padAimY = pad.ly; input.usePad = true;
    } else if (pad.attack || pad.rip) {
      input.usePad = true;
    }
    const startEdge = pad.start && !input.padStartPrev;
    const aEdge = pad.a && !input.padAPrev;
    input.padStartPrev = pad.start;
    input.padAPrev = pad.a;
    if (!running) {
      if (startEdge || aEdge) startGame();
      input.padRipPrev = pad.rip;
      return;
    }
    if (state && state.over && gameOverShown) {
      if (startEdge || aEdge) startGame();
      input.padRipPrev = pad.rip;
      return;
    }
    if (startEdge) togglePause();
    if (pad.rip && !input.padRipPrev) onRipPressed();
    input.padRipPrev = pad.rip;
  }

  window.addEventListener('keydown', (e) => {
    if (['Space', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(e.code)) e.preventDefault();
    if (e.repeat) return;
    keys[e.code] = true;
    Sfx.init();
    if (e.code === 'Space') onRipPressed();
    // R relance uniquement en pause ou après la mort : en AZERTY, R est voisin de Z (déplacement).
    if (e.code === 'KeyR' && running && state && (state.over || state.paused)) startGame();
    if ((e.code === 'KeyP' || e.code === 'Escape') && running) togglePause();
    if (e.code === 'KeyM') toggleMute();
    if (e.code === 'Enter' && (!running || (state && state.over && gameOverShown))) startGame();
  });
  window.addEventListener('keyup', (e) => { keys[e.code] = false; });
  canvas.addEventListener('mousedown', (e) => {
    Sfx.init();
    input.usePad = false;
    if (state && state.paused && running && !state.over) { state.paused = false; return; }
    if (e.button === 0) input.lmb = true;
    if (e.button === 2) { input.rmb = true; onRipPressed(); }
  });
  window.addEventListener('mouseup', (e) => {
    if (e.button === 0) input.lmb = false;
    if (e.button === 2) input.rmb = false;
  });
  window.addEventListener('mousemove', (e) => {
    input.mx = e.clientX;
    input.my = e.clientY;
    input.usePad = false;
  });
  window.addEventListener('contextmenu', (e) => e.preventDefault());
  window.addEventListener('blur', () => {
    for (const k in keys) keys[k] = false;
    input.lmb = false;
    input.rmb = false;
    if (running && state && !state.over) state.paused = true;
  });
  document.addEventListener('visibilitychange', () => {
    if (document.hidden && running && state && !state.over) state.paused = true;
  });

  // ===========================================================================
  // 6. ÉTAT DE PARTIE & ENTITÉS
  // ===========================================================================
  let state = null;
  let running = false;
  let nextId = 1;
  let floorCanvas = null;
  let floorCtx = null;
  let gameOverShown = false;
  let bestRecord = loadBest();

  function loadBest() {
    try {
      const raw = window.localStorage ? localStorage.getItem('greffe_best') : null;
      const parsed = raw ? JSON.parse(raw) : null;
      if (parsed && typeof parsed.kills === 'number') return parsed;
    } catch (err) { /* stockage indisponible */ }
    return { kills: 0, wave: 0 };
  }
  function saveBest() {
    const better = state.kills > bestRecord.kills || (state.kills === bestRecord.kills && state.wave > bestRecord.wave);
    if (!better || state.kills <= 0) return false; // pas de « record » à 0 carcasse
    bestRecord = { kills: state.kills, wave: state.wave };
    try { localStorage.setItem('greffe_best', JSON.stringify(bestRecord)); } catch (err) { /* ignore */ }
    return true;
  }

  function newGame() {
    nextId = 1;
    gameOverShown = false;
    state = {
      time: 0, realTime: 0, timeScale: 1, hitstop: 0, trauma: 0,
      flash: 0, flashColor: COL.danger,
      hosts: [], projectiles: [], particles: [], rings: [], zones: [], texts: [], arcs: [], spawns: [],
      organs: [null, null, null],
      wave: 0, waveState: 'intro', waveTimer: 1.6, spawnQueue: [], spawnTimer: 0,
      kills: 0, grafts: 0, assimilated: 0,
      over: false, overTimer: 0, deathCause: '', newRecord: false,
      paused: false, ripBuffer: 0, lastZap: -10, alarmTimer: 0, recycle: false,
      announce: null, heartTimer: 0.4, heartPulse: 0,
      cam: { x: WORLD_W / 2, y: WORLD_H / 2, zoom: 1 },
      player: null,
    };
    buildFloor();
    createHost('rail', WORLD_W / 2, RAIL.y, { angle: Math.PI / 2 });
    createHost('press', PRESS.x, PRESS.y, { angle: -Math.PI / 2 });
    const start = createHost('drill', WORLD_W / 2, WORLD_H / 2 + 30, { angle: -Math.PI / 2 });
    state.player = {
      x: start.x, y: start.y, state: 'grafted', host: null, vital: VITAL_MAX,
      aimTimer: 0, aimAngle: -Math.PI / 2, aimTarget: null, flight: null,
      leapCd: 0, invuln: 0, angle: -Math.PI / 2, crawlPhase: 0, hopVx: 0, hopVy: 0, hopT: 0, dead: false,
    };
    graft(start, true);
    state.cam.x = start.x;
    state.cam.y = start.y;
    announce('SPÉCIMEN ZÉRO INJECTÉ', 'Tu pilotes une Larve-Foreuse. Clic gauche pour forer.', COL.gold, 2.2);
    updateOrganUI(-1);
  }

  function createHost(type, x, y, opts = {}) {
    const T = HOST_TYPES[type];
    const elite = !!opts.elite;
    const h = {
      id: nextId++, type, T, x, y, vx: 0, vy: 0, kx: 0, ky: 0,
      r: T.r * (elite ? 1.2 : 1), maxHp: T.hp * (elite ? 1.8 : 1), hp: 0,
      angle: opts.angle !== undefined ? opts.angle : rand(-Math.PI, Math.PI),
      heat: 0, sync: 0, possessed: false, team: T.fixture ? 'fixture' : 'enemy',
      breached: !!opts.breached, dead: false, elite, offline: 0,
      attackCd: rand(0.5, 1.3), windup: 0, windupMax: 0, dashT: 0, dashDx: 0, dashDy: 0, dashHits: null,
      flash: 0, stun: 0, frozen: 0, lastAttackT: -10, overload: null, pressAnim: 0,
      spawnT: opts.spawnT || 0, spawnMax: opts.spawnT || 0,
      ai: { mode: 'move', t: rand(0.5, 1.5), strafe: Math.random() < 0.5 ? -1 : 1, lockX: x, lockY: y, lockA: 0, hitDone: false },
      anim: Math.random() * 10, spin: 0, recoil: 0, homeX: x, homeY: y,
    };
    h.hp = h.maxHp;
    state.hosts.push(h);
    return h;
  }

  const isEnemy = (h) => !h.dead && h.team === 'enemy' && h.spawnT <= 0;
  function canGraft(h) {
    if (h.dead || h.possessed || h.overload || h.spawnT > 0) return false;
    if (h.T.fixture) return h.offline <= 0;
    return h.breached;
  }
  function hasOrgan(id) {
    const o = state.organs;
    return (o[0] && o[0].id === id) || (o[1] && o[1].id === id) || (o[2] && o[2].id === id);
  }
  const flightRange = () => FLIGHT_RANGE * (hasOrgan('tendon') ? 1.4 : 1);
  const breachThreshold = (h) => (hasOrgan('helix') ? Math.max(h.T.breach || 0.4, 0.55) : h.T.breach || 0.4);
  const playerDamageMult = (h) => (1 + (h.heat / 100) * 0.6) * (hasOrgan('helix') ? 1.3 : 1) * (h.elite ? 1.15 : 1);
  const heatMult = () => (hasOrgan('cryo') ? 0.75 : 1);
  const cadenceMult = (h) => 1 - (h.heat / 100) * 0.35;
  const overloadScale = (h) => 1 + (h.heat / 100) * 1.2;

  function nearestEnemy(x, y, maxD) {
    let best = null;
    let bd = maxD;
    for (const e of state.hosts) {
      if (!isEnemy(e)) continue;
      const d = dist(x, y, e.x, e.y);
      if (d < bd) { bd = d; best = e; }
    }
    return best;
  }
  /** Ce que visent les IA : le corps habité par le joueur, sinon le Cœur à nu. */
  function playerTarget() {
    const p = state.player;
    if (!p || p.dead) return null;
    if (p.host && !p.host.dead && (p.state === 'grafted' || p.state === 'aiming')) {
      return { x: p.host.x, y: p.host.y, r: p.host.r, host: p.host, airborne: false };
    }
    return { x: p.x, y: p.y, r: CORE_R, host: null, airborne: p.state === 'flight' };
  }

  // ===========================================================================
  // 7. MONDE : COLLISIONS & LIGNES DE VUE
  // ===========================================================================
  /** Vecteur de sortie {x, y, pen} du premier contact (murs puis obstacles), ou null. */
  function worldPush(x, y, r) {
    if (x < WALL + r) return { x: 1, y: 0, pen: WALL + r - x };
    if (x > WORLD_W - WALL - r) return { x: -1, y: 0, pen: x - (WORLD_W - WALL - r) };
    if (y < WALL + r) return { x: 0, y: 1, pen: WALL + r - y };
    if (y > WORLD_H - WALL - r) return { x: 0, y: -1, pen: y - (WORLD_H - WALL - r) };
    for (const o of OBSTACLES) {
      if (o.kind === 'circle') {
        const dx = x - o.x;
        const dy = y - o.y;
        const d = Math.hypot(dx, dy);
        const min = o.r + r;
        if (d < min) {
          if (d < 0.0001) return { x: 1, y: 0, pen: min };
          return { x: dx / d, y: dy / d, pen: min - d };
        }
      } else {
        const hw = o.w / 2;
        const hh = o.h / 2;
        const cx = clamp(x, o.x - hw, o.x + hw);
        const cy = clamp(y, o.y - hh, o.y + hh);
        const dx = x - cx;
        const dy = y - cy;
        const d2 = dx * dx + dy * dy;
        if (d2 < r * r) {
          if (d2 > 1e-6) {
            const d = Math.sqrt(d2);
            return { x: dx / d, y: dy / d, pen: r - d };
          }
          const left = x - (o.x - hw);
          const right = o.x + hw - x;
          const top = y - (o.y - hh);
          const bottom = o.y + hh - y;
          const m = Math.min(left, right, top, bottom);
          if (m === left) return { x: -1, y: 0, pen: left + r };
          if (m === right) return { x: 1, y: 0, pen: right + r };
          if (m === top) return { x: 0, y: -1, pen: top + r };
          return { x: 0, y: 1, pen: bottom + r };
        }
      }
    }
    return null;
  }
  function collideWorld(e, r) {
    let hit = false;
    for (let i = 0; i < 4; i++) {
      const n = worldPush(e.x, e.y, r);
      if (!n) break;
      e.x += n.x * (n.pen + 0.01);
      e.y += n.y * (n.pen + 0.01);
      hit = true;
    }
    return hit;
  }
  function segCircleDist(x1, y1, x2, y2, cx, cy) {
    const dx = x2 - x1;
    const dy = y2 - y1;
    const l2 = dx * dx + dy * dy || 1;
    const t = clamp(((cx - x1) * dx + (cy - y1) * dy) / l2, 0, 1);
    return Math.hypot(x1 + dx * t - cx, y1 + dy * t - cy);
  }
  function segRect(x1, y1, x2, y2, minX, minY, maxX, maxY) {
    let t0 = 0;
    let t1 = 1;
    const dx = x2 - x1;
    const dy = y2 - y1;
    const p = [-dx, dx, -dy, dy];
    const q = [x1 - minX, maxX - x1, y1 - minY, maxY - y1];
    for (let i = 0; i < 4; i++) {
      if (p[i] === 0) {
        if (q[i] < 0) return false;
      } else {
        const t = q[i] / p[i];
        if (p[i] < 0) {
          if (t > t1) return false;
          if (t > t0) t0 = t;
        } else {
          if (t < t0) return false;
          if (t < t1) t1 = t;
        }
      }
    }
    return true;
  }
  /** Un obstacle coupe-t-il le segment ? (la Presse est ignorée quand on vise le joueur qui l'habite) */
  function segmentBlocked(x1, y1, x2, y2, pad = 0, ignorePress = false) {
    for (const o of OBSTACLES) {
      if (o.press && ignorePress) continue;
      if (o.kind === 'circle') {
        if (segCircleDist(x1, y1, x2, y2, o.x, o.y) < o.r + pad) return true;
      } else if (segRect(x1, y1, x2, y2, o.x - o.w / 2 - pad, o.y - o.h / 2 - pad, o.x + o.w / 2 + pad, o.y + o.h / 2 + pad)) {
        return true;
      }
    }
    return false;
  }
  function rayEnd(x, y, a, maxLen) {
    const dx = Math.cos(a);
    const dy = Math.sin(a);
    let px = x;
    let py = y;
    for (let d = 0; d < maxLen; d += 12) {
      const nx = x + dx * d;
      const ny = y + dy * d;
      if (d > 24 && worldPush(nx, ny, 2)) break;
      px = nx;
      py = ny;
    }
    return { x: px, y: py };
  }

  // ===========================================================================
  // 8. JOUEUR : PARASITE, VISÉE, VOL BALISTIQUE, GREFFE
  // ===========================================================================
  function updatePlayer(dt, rdt) {
    const p = state.player;
    if (p.dead) return;
    p.leapCd = Math.max(0, p.leapCd - dt);
    p.invuln = Math.max(0, p.invuln - dt);
    const mv = moveVector();
    const aimPt = aimPoint();

    if (p.state === 'grafted') {
      const h = p.host;
      if (!h || h.dead) { emergencyEject(h || p); return; }
      driveHostPlayer(h, mv, aimPt, dt, false);
      if (state.ripBuffer > 0) startAim();
    } else if (p.state === 'aiming') {
      p.aimTimer -= rdt;
      if (p.host) {
        if (p.host.dead) { emergencyEject(p.host); return; }
        driveHostPlayer(p.host, mv, aimPt, dt, true);
      } else {
        p.vital -= rdt; // en temps réel : le ralenti ne prolonge pas la survie
        if (p.vital <= 0) { killPlayer('vital'); return; }
        crawl(p, mv, dt);
      }
      updateAim(p, aimPt);
      if (!ripHeld() || p.aimTimer <= 0) launch();
    } else if (p.state === 'flight') {
      updateFlight(p, dt);
    } else if (p.state === 'exposed') {
      p.vital -= dt;
      if (p.vital <= 0) { killPlayer('vital'); return; }
      crawl(p, mv, dt);
      if (state.ripBuffer > 0 && p.leapCd <= 0) startAim();
    }
  }

  function crawl(p, mv, dt) {
    if (p.hopT > 0) {
      p.hopT -= dt;
      p.x += p.hopVx * dt;
      p.y += p.hopVy * dt;
    }
    p.x += mv.x * CRAWL_SPEED * dt;
    p.y += mv.y * CRAWL_SPEED * dt;
    collideWorld(p, CORE_R);
    if (mv.x || mv.y) {
      p.angle = rotateTowards(p.angle, Math.atan2(mv.y, mv.x), 14 * dt);
      p.crawlPhase += dt * 20;
    }
    if (Math.random() < dt * 14) {
      addParticle({ x: p.x + rand(-4, 4), y: p.y + rand(-4, 4), vx: 0, vy: 0, life: 1.2, size: rand(1.5, 3), color: '#8e0f26', kind: 'drop' });
    }
  }

  function driveHostPlayer(h, mv, aimPt, dt, aiming) {
    const T = h.T;
    if (!T.fixedAngle) {
      const a = Math.atan2(aimPt.y - h.y, aimPt.x - h.x);
      const turn = T.key === 'anvil' ? 11 : 24;
      h.angle = rotateTowards(h.angle, a, turn * dt);
    }
    if (!T.stationary && h.dashT <= 0) {
      let sp = T.playerSpeed * (1 + (h.heat / 100) * 0.2);
      if (h.windup > 0) sp *= 0.35;
      h.vx = mv.x * sp;
      h.vy = T.onRail ? 0 : mv.y * sp;
    }
    if (!aiming && attackHeld() && h.attackCd <= 0 && h.windup <= 0 && h.dashT <= 0) playerAttack(h);
  }

  function startAim() {
    const p = state.player;
    state.ripBuffer = 0;
    p.state = 'aiming';
    p.aimTimer = p.host ? AIM_MAX_HOST : AIM_MAX_GROUND;
    p.aimTarget = null;
    Sfx.play('aim');
  }

  /** Aide à la visée : verrouille l'hôte greffable le plus proche de l'axe visé. */
  function updateAim(p, aimPt) {
    const origin = p.host && !p.host.dead ? p.host : p;
    const ox = origin.x;
    const oy = origin.y;
    let a = Math.atan2(aimPt.y - oy, aimPt.x - ox);
    if (!isFinite(a) || (Math.abs(aimPt.x - ox) < 1 && Math.abs(aimPt.y - oy) < 1)) a = p.host ? p.host.angle : p.angle;
    const range = flightRange();
    let best = null;
    let bestScore = Infinity;
    for (const h of state.hosts) {
      if (h === p.host || !canGraft(h)) continue;
      const d = dist(ox, oy, h.x, h.y);
      if (d > range + h.r) continue;
      const da = Math.abs(angleDiff(a, angleTo(ox, oy, h.x, h.y)));
      if (da > Math.PI / 2) continue;
      const perp = Math.sin(da) * d;
      const onCursor = dist(aimPt.x, aimPt.y, h.x, h.y) < h.r + 24;
      if (!onCursor && da > 0.35 && perp > h.r + 26) continue;
      if (segmentBlocked(ox, oy, h.x, h.y, 2, h.T.key === 'press')) continue;
      const score = onCursor ? -1 : da + (d / range) * 0.25;
      if (score < bestScore) { bestScore = score; best = h; }
    }
    p.aimTarget = best;
    p.aimAngle = best ? angleTo(ox, oy, best.x, best.y) : a;
  }

  function launch() {
    const p = state.player;
    updateAim(p, aimPoint());
    const a = p.aimAngle;
    const dx = Math.cos(a);
    const dy = Math.sin(a);
    const old = p.host && !p.host.dead ? p.host : null;
    if (old) {
      old.angle = a; // la Foreuse abandonnée fonce dans la direction du saut
      p.x = old.x + dx * old.r * 0.6;
      p.y = old.y + dy * old.r * 0.6;
      ripOut(old, dx, dy);
      ripFx(old, dx, dy);
    }
    p.host = null;
    p.state = 'flight';
    p.angle = a;
    p.flight = {
      dx, dy,
      speed: FLIGHT_SPEED * (hasOrgan('tendon') ? 1.15 : 1),
      maxDist: flightRange(), traveled: 0,
      bounces: hasOrgan('tendon') ? 1 : 0, hits: new Set(), target: p.aimTarget,
    };
    Sfx.play('ripout');
    state.trauma = Math.min(1, state.trauma + 0.18);
  }

  function updateFlight(p, dt) {
    const f = p.flight;
    if (!f) { land(); return; }
    // léger guidage vers la cible verrouillée (compense ses déplacements)
    if (f.target && canGraft(f.target)) {
      const cur = Math.atan2(f.dy, f.dx);
      const na = rotateTowards(cur, angleTo(p.x, p.y, f.target.x, f.target.y), 9 * dt);
      f.dx = Math.cos(na);
      f.dy = Math.sin(na);
    }
    let remaining = f.speed * dt;
    while (remaining > 0) {
      const step = Math.min(10, remaining);
      remaining -= step;
      p.x += f.dx * step;
      p.y += f.dy * step;
      f.traveled += step;
      for (const h of state.hosts) {
        if (!canGraft(h)) continue;
        const rr = h.r + CORE_R + 12;
        if ((h.x - p.x) * (h.x - p.x) + (h.y - p.y) * (h.y - p.y) <= rr * rr) { graft(h); return; }
      }
      if (hasOrgan('tendon')) {
        for (const e of state.hosts) {
          if (!isEnemy(e) || f.hits.has(e.id)) continue;
          if (dist(p.x, p.y, e.x, e.y) < e.r + 14) {
            f.hits.add(e.id);
            damageHost(e, 18, { ignoreShield: true });
            sparkBurst(e.x, e.y, 8, COL.core, Math.atan2(f.dy, f.dx), 0.8, 360);
          }
        }
      }
      const n = worldPush(p.x, p.y, CORE_R);
      if (n) {
        p.x += n.x * (n.pen + 0.5);
        p.y += n.y * (n.pen + 0.5);
        if (f.bounces > 0) {
          f.bounces--;
          const dot = f.dx * n.x + f.dy * n.y;
          f.dx -= 2 * dot * n.x;
          f.dy -= 2 * dot * n.y;
          f.target = null;
          sparkBurst(p.x, p.y, 8, COL.core, Math.atan2(f.dy, f.dx), 0.9, 300);
          Sfx.play('hit');
        } else {
          land();
          return;
        }
      }
      if (f.traveled >= f.maxDist) { land(); return; }
    }
    if (dt > 0) {
      addParticle({ x: p.x, y: p.y, vx: -f.dx * 40, vy: -f.dy * 40, life: 0.3, size: 7, color: '255,46,76', kind: 'ghost' });
      if (Math.random() < 0.7) addParticle({ x: p.x, y: p.y, vx: -f.dx * 200 + rand(-60, 60), vy: -f.dy * 200 + rand(-60, 60), life: 0.4, size: rand(1.5, 3), color: '#b3122e', kind: 'drop', drag: 4 });
    }
  }

  function land() {
    const p = state.player;
    p.state = 'exposed';
    p.flight = null;
    p.leapCd = 0.2;
    splatFx(p.x, p.y);
    addText('À NU !', p.x, p.y - 30, COL.danger, 14);
    Sfx.play('splat');
  }

  function graft(h, silent = false) {
    const p = state.player;
    p.state = 'grafted';
    p.host = h;
    p.flight = null;
    p.aimTarget = null;
    h.possessed = true;
    h.team = 'player';
    h.breached = true;
    h.overload = null;
    h.offline = 0;
    const regen = state.recycle && !silent;
    h.hp = Math.max(h.hp, h.maxHp * (regen ? 1 : GRAFT_HP_FLOOR));
    if (regen) state.recycle = false;
    h.sync = 0;
    h.stun = 0;
    h.frozen = 0;
    h.windup = 0;
    h.dashT = 0;
    h.attackCd = 0.12;
    h.kx = 0;
    h.ky = 0;
    h.ai.mode = 'move';
    p.vital = VITAL_MAX;
    p.x = h.x;
    p.y = h.y;
    if (silent) return;
    state.grafts++;
    state.hitstop = Math.max(state.hitstop, 0.085);
    state.trauma = Math.min(1, state.trauma + 0.35);
    graftFx(h);
    addText(regen ? 'GREFFE — CHÂSSIS RÉGÉNÉRÉ !' : 'GREFFE !', h.x, h.y - h.r - 26, COL.core, 18);
    Sfx.play('graft');
    if (hasOrgan('cryo')) cryoBurst(h);
  }

  /** Arrachage volontaire : l'ancien corps devient une bombe proportionnelle à sa chaleur. */
  function ripOut(h, dx, dy) {
    h.possessed = false;
    h.team = 'player';
    if (h.sync >= 1 && h.T.organ) assimilate(h.T.organ);
    const hs = overloadScale(h);
    switch (h.T.overload) {
      case 'torpedo':
        h.overload = { kind: 'torpedo', t: 0.85, max: 0.85, dx: Math.cos(h.angle), dy: Math.sin(h.angle), heatScale: hs };
        break;
      case 'whirl':
        h.overload = { kind: 'whirl', t: h.T.whirlT, max: h.T.whirlT, tick: 0, heatScale: hs };
        break;
      case 'molten':
        h.overload = { kind: 'fuse', t: 0.42, max: 0.42, heatScale: hs };
        break;
      case 'nova':
        h.overload = { kind: 'fuse', t: 0.3, max: 0.3, heatScale: hs };
        break;
      default:
        h.overload = { kind: 'fuse', t: 0.22, max: 0.22, heatScale: hs };
        break;
    }
    h.vx = 0;
    h.vy = 0;
    h.windup = 0;
    h.dashT = 0;
    if (!h.T.fixture) {
      h.kx -= dx * 160;
      h.ky -= dy * 160;
    }
  }

  function emergencyEject(from) {
    const p = state.player;
    if (p.dead) return;
    p.host = null;
    p.state = 'exposed';
    p.flight = null;
    p.aimTarget = null;
    p.invuln = 0.7;
    p.leapCd = 0.12;
    if (from) { p.x = from.x; p.y = from.y; }
    const a = rand(-Math.PI, Math.PI);
    p.hopVx = Math.cos(a) * 280;
    p.hopVy = Math.sin(a) * 280;
    p.hopT = 0.18;
    collideWorld(p, CORE_R);
    addText('CHÂSSIS DÉTRUIT !', p.x, p.y - 40, COL.danger, 16);
    Sfx.play('ripout');
  }

  function killPlayer(kind) {
    const p = state.player;
    if (p.dead) return;
    p.dead = true;
    p.state = 'dead';
    p.host = null;
    state.over = true;
    state.overTimer = 1.5;
    state.deathCause = DEATH_TEXT[kind] || String(kind);
    deathFx(p.x, p.y);
    Sfx.play('death');
    state.trauma = 1;
    state.flash = 0.6;
    state.flashColor = COL.danger;
  }

  function assimilate(id) {
    const O = ORGANS[id];
    if (!O) return;
    const cur = state.organs[O.slot];
    const p = state.player;
    if (cur && cur.id === id) {
      // Doublon : l'organe est « recyclé » et régénérera entièrement le prochain châssis.
      state.recycle = true;
      addText('ORGANE RECYCLÉ — PROCHAINE GREFFE À 100 %', p.x, p.y - 50, COL.volt, 14, 1.6);
      Sfx.play('ready');
      return;
    }
    state.organs[O.slot] = O;
    state.assimilated++;
    announce('ORGANE ASSIMILÉ', `${O.name} — ${O.desc}`, COL.volt, 3.4);
    addText('+ ' + O.name, p.x, p.y - 50, COL.volt, 16);
    Sfx.play('organ');
    updateOrganUI(O.slot);
  }

  function cryoBurst(h) {
    for (const e of state.hosts) {
      if (!isEnemy(e)) continue;
      if (dist(h.x, h.y, e.x, e.y) > 220 + e.r) continue;
      e.frozen = Math.max(e.frozen, 1.5);
      e.stun = Math.max(e.stun, 1.5);
      e.ai.mode = 'move';
      damageHost(e, 12, { ignoreShield: true });
    }
    frostFx(h.x, h.y, 220);
    Sfx.play('cryo');
  }

  function onPlayerAttackOrgans(h) {
    if (hasOrgan('voltaic') && state.time - state.lastZap > 0.28) {
      const e = nearestEnemy(h.x, h.y, 280);
      if (e) {
        state.lastZap = state.time;
        damageHost(e, 12 * (1 + (h.heat / 100) * 0.75), { ignoreShield: true });
        state.arcs.push({ x1: h.x, y1: h.y, x2: e.x, y2: e.y, t: 0.14, max: 0.14, color: COL.volt });
        sparkBurst(e.x, e.y, 6, COL.volt, null, Math.PI, 260);
        Sfx.play('zap');
      }
    }
  }

  // ===========================================================================
  // 9. HÔTES : ATTAQUES DU JOUEUR, IA, SURCHARGE, DÉGÂTS
  // ===========================================================================
  function addHeat(h, amount) {
    h.heat = Math.min(100, h.heat + amount * heatMult());
  }

  function playerAttack(h) {
    const T = h.T;
    const mult = playerDamageMult(h);
    const ca = Math.cos(h.angle);
    const sa = Math.sin(h.angle);
    h.lastAttackT = state.time;
    switch (T.attack) {
      case 'drill': {
        let hitAny = false;
        for (const e of state.hosts) {
          if (!isEnemy(e)) continue;
          if (dist(h.x, h.y, e.x, e.y) - e.r - h.r > T.range) continue;
          if (Math.abs(angleDiff(h.angle, angleTo(h.x, h.y, e.x, e.y))) > T.arc) continue;
          damageHost(e, T.damage * mult, { fromX: h.x, fromY: h.y });
          e.kx += (ca * 40) / e.T.mass;
          e.ky += (sa * 40) / e.T.mass;
          hitAny = true;
          if (Math.random() < 0.6) sparkBurst(e.x - ca * e.r, e.y - sa * e.r, 3, COL.spark, h.angle + Math.PI, 0.9, 320);
        }
        if (Math.random() < 0.5) sparkBurst(h.x + ca * (h.r + 30), h.y + sa * (h.r + 30), 1, COL.spark, h.angle, 0.6, 260);
        h.spin += 1;
        addHeat(h, T.heat);
        h.attackCd = T.cooldown * cadenceMult(h);
        Sfx.play('drill');
        if (hitAny) state.trauma = Math.min(1, state.trauma + 0.02);
        break;
      }
      case 'bolt':
        spawnProjectile({
          x: h.x + ca * (h.r + 8), y: h.y + sa * (h.r + 8), vx: ca * T.boltSpeed, vy: sa * T.boltSpeed,
          dmg: T.damage * mult, team: 'player', kind: 'bolt', r: 5, life: 0.9,
        });
        h.recoil = 1;
        addHeat(h, T.heat);
        h.attackCd = T.cooldown * cadenceMult(h);
        Sfx.play('bolt');
        state.trauma = Math.min(1, state.trauma + 0.03);
        break;
      case 'gatling': {
        const a = h.angle + rand(-T.spread, T.spread);
        spawnProjectile({
          x: h.x + Math.cos(a) * (h.r + 16), y: h.y + Math.sin(a) * (h.r + 16),
          vx: Math.cos(a) * T.bulletSpeed, vy: Math.sin(a) * T.bulletSpeed,
          dmg: T.damage * mult, team: 'player', kind: 'bullet', r: 3.5, life: 0.8,
        });
        h.recoil = 1;
        h.spin += 1;
        addHeat(h, T.heat);
        h.attackCd = T.cooldown * cadenceMult(h);
        Sfx.play('gatling');
        state.trauma = Math.min(1, state.trauma + 0.015);
        break;
      }
      case 'slam':
      case 'press':
        h.windup = T.playerWindup;
        h.windupMax = T.playerWindup;
        h.attackCd = T.cooldown * cadenceMult(h) + T.playerWindup;
        break;
      case 'dash':
        h.dashT = T.dashTime;
        h.dashDx = ca;
        h.dashDy = sa;
        h.dashHits = new Set();
        addHeat(h, T.heat);
        h.attackCd = T.cooldown * cadenceMult(h);
        Sfx.play('slash');
        break;
      default:
        break;
    }
    onPlayerAttackOrgans(h);
  }

  function doPlayerSlam(h) {
    const T = h.T;
    const cx = h.x + Math.cos(h.angle) * (h.r + 45);
    const cy = h.y + Math.sin(h.angle) * (h.r + 45);
    const mult = playerDamageMult(h);
    let hits = 0;
    for (const e of state.hosts) {
      if (!isEnemy(e)) continue;
      if (dist(cx, cy, e.x, e.y) > T.slamRadiusPlayer + e.r) continue;
      damageHost(e, T.damage * mult, { fromX: cx, fromY: cy });
      const a = angleTo(cx, cy, e.x, e.y);
      const kb = 380 / e.T.mass;
      e.kx += Math.cos(a) * kb;
      e.ky += Math.sin(a) * kb;
      hits++;
    }
    addHeat(h, T.heat);
    state.rings.push({ x: cx, y: cy, r0: 20, r1: T.slamRadiusPlayer, t: 0, max: 0.28, color: COL.spark, w: 5 });
    smokePuff(cx, cy, 10, '70,62,55', 16, 160, 0.7);
    sparkBurst(cx, cy, 12, COL.spark, null, Math.PI, 360);
    decalCrack(cx, cy, T.slamRadiusPlayer * 0.6);
    state.trauma = Math.min(1, state.trauma + 0.32);
    if (hits) state.hitstop = Math.max(state.hitstop, 0.05);
    Sfx.play('slam');
    onPlayerAttackOrgans(h);
  }

  function doPlayerPress(h) {
    const T = h.T;
    const x0 = PRESS.x - T.zoneW / 2;
    const x1 = PRESS.x + T.zoneW / 2;
    const y1 = PRESS.y - PRESS.h / 2;
    const y0 = y1 - T.zoneD;
    const mult = playerDamageMult(h);
    let hits = 0;
    for (const e of state.hosts) {
      if (!isEnemy(e)) continue;
      const cx = clamp(e.x, x0, x1);
      const cy = clamp(e.y, y0, y1);
      if ((e.x - cx) * (e.x - cx) + (e.y - cy) * (e.y - cy) > e.r * e.r) continue;
      damageHost(e, T.damage * mult, { ignoreShield: true });
      e.ky -= 300 / e.T.mass;
      hits++;
    }
    h.pressAnim = 1;
    addHeat(h, T.heat);
    smokePuff(PRESS.x, (y0 + y1) / 2, 16, '80,72,62', 20, 220, 0.9);
    sparkBurst(PRESS.x, y0, 20, COL.spark, -Math.PI / 2, 1.2, 460);
    decalCrack(PRESS.x, y0 + 20, 70);
    state.trauma = Math.min(1, state.trauma + 0.55);
    state.hitstop = Math.max(state.hitstop, hits ? 0.07 : 0.03);
    Sfx.play('slam', 1.3);
  }

  /** Actions différées du corps piloté par le joueur (préparation de frappe, ruée). */
  function updatePlayerHostActions(h, dt) {
    const T = h.T;
    if (h.windup > 0) {
      h.windup -= dt;
      if (h.windup <= 0) {
        h.windup = 0;
        if (T.attack === 'slam') doPlayerSlam(h);
        else if (T.attack === 'press') doPlayerPress(h);
      }
    }
    if (h.dashT > 0) {
      h.dashT -= dt;
      h.vx = h.dashDx * T.dashSpeed;
      h.vy = h.dashDy * T.dashSpeed;
      const mult = playerDamageMult(h);
      for (const e of state.hosts) {
        if (!isEnemy(e) || h.dashHits.has(e.id)) continue;
        if (dist(h.x, h.y, e.x, e.y) > h.r + e.r + 16) continue;
        h.dashHits.add(e.id);
        damageHost(e, T.damage * mult, { fromX: h.x, fromY: h.y });
        sparkBurst(e.x, e.y, 8, '#ffe0a0', Math.atan2(h.dashDy, h.dashDx), 0.6, 420);
        state.hitstop = Math.max(state.hitstop, 0.03);
      }
      if (dt > 0) addParticle({ x: h.x, y: h.y, vx: 0, vy: 0, life: 0.18, size: h.r * 0.9, color: '224,178,90', kind: 'ghost' });
      if (h.dashT <= 0) {
        h.dashT = 0;
        h.vx *= 0.25;
        h.vy *= 0.25;
      }
    }
  }

  function updateHost(h, dt) {
    if (h.dead) return;
    if (h.spawnT > 0) { h.spawnT -= dt; return; }
    const T = h.T;
    h.flash = Math.max(0, h.flash - dt);
    h.recoil = Math.max(0, h.recoil - dt * 6);
    h.attackCd -= dt;
    if (h.stun > 0) h.stun -= dt;
    if (h.frozen > 0) h.frozen -= dt;
    if (h.pressAnim > 0) h.pressAnim = Math.max(0, h.pressAnim - dt * 2.2);

    // Corps abandonné en surcharge (bombe)
    if (h.overload) {
      updateOverload(h, dt);
      if (h.dead || !h.overload) return;
      const collided = integrate(h, dt);
      if (collided && h.overload && h.overload.kind === 'torpedo') detonate(h);
      return;
    }

    // Machine du décor inoccupée
    if (T.fixture && !h.possessed) {
      h.vx = 0;
      h.vy = 0;
      if (h.offline > 0) {
        h.offline -= dt;
        if (Math.random() < dt * 8) smokePuff(h.x + rand(-10, 10), h.y + rand(-10, 10), 1, '150,150,150', 10, 30, 1.2);
        if (h.offline <= 0) {
          h.offline = 0;
          state.rings.push({ x: h.x, y: h.y, r0: h.r, r1: h.r * 2.4, t: 0, max: 0.35, color: COL.amber, w: 3 });
          addText('EN LIGNE', h.x, h.y - h.r - 20, COL.amber, 13);
        }
      }
      integrate(h, dt);
      return;
    }

    if (h.possessed) {
      const since = state.time - h.lastAttackT;
      h.heat = Math.max(0, h.heat - (since > 0.45 ? 17 : 4) * dt);
      if (h.heat >= CRITICAL_HEAT) {
        damageHost(h, h.maxHp * 0.09 * dt, { self: true });
        if (h.dead || !h.possessed) return;
        if (Math.random() < dt * 20) smokePuff(h.x + rand(-h.r, h.r), h.y + rand(-h.r, h.r), 1, '60,50,45', 10, 40, 0.9);
        if (Math.random() < dt * 10) sparkBurst(h.x, h.y, 2, COL.heat, null, Math.PI, 200);
      }
      if (T.organ && h.sync < 1) {
        h.sync = Math.min(1, h.sync + dt * (since < 0.6 ? 0.13 : 0.075));
        if (h.sync >= 1) {
          addText(hasOrgan(T.organ) ? 'DOUBLON — RECYCLABLE' : 'ORGANE MÛR', h.x, h.y - h.r - 34, COL.volt, 15);
          Sfx.play('ready');
        }
      }
      updatePlayerHostActions(h, dt);
      if (h.dead) return;
    } else if (h.team === 'enemy') {
      h.heat = Math.max(0, h.heat - 20 * dt);
      if (h.stun > 0 || h.frozen > 0) {
        const k = Math.exp(-dt * 10);
        h.vx *= k;
        h.vy *= k;
      } else {
        updateAI(h, dt);
      }
    }

    const sp = Math.hypot(h.vx, h.vy);
    h.anim += sp * dt * 0.05;
    if (T.key === 'flayer') {
      const fast = h.ai.mode === 'dash' || h.ai.mode === 'windup' || h.dashT > 0;
      h.spin += dt * (fast ? 45 : 9);
    }
    if (T.key === 'drill' && h.ai.mode === 'windup' && !h.possessed) h.spin += dt * 25;
    const collided = integrate(h, dt);
    if (collided && h.team === 'enemy') h.ai.strafe *= -1;
  }

  function integrate(h, dt) {
    const T = h.T;
    if (T.stationary) {
      h.x = h.homeX;
      h.y = h.homeY;
      h.vx = 0;
      h.vy = 0;
      return false;
    }
    h.x += (h.vx + h.kx) * dt;
    h.y += (h.vy + h.ky) * dt;
    const k = Math.exp(-dt * 7);
    h.kx *= k;
    h.ky *= k;
    if (T.onRail) {
      h.y = RAIL.y;
      h.x = clamp(h.x, RAIL.x0, RAIL.x1);
      return false;
    }
    return collideWorld(h, h.r);
  }

  function separateHosts() {
    const hs = state.hosts;
    for (let i = 0; i < hs.length; i++) {
      const a = hs[i];
      if (a.dead || a.spawnT > 0) continue;
      for (let j = i + 1; j < hs.length; j++) {
        const b = hs[j];
        if (b.dead || b.spawnT > 0) continue;
        const dx = b.x - a.x;
        const dy = b.y - a.y;
        const min = a.r + b.r;
        const d2 = dx * dx + dy * dy;
        if (d2 >= min * min) continue;
        const d = Math.sqrt(d2);
        const nx = d > 0.001 ? dx / d : 1;
        const ny = d > 0.001 ? dy / d : 0;
        const pen = min - d;
        const fa = a.T.fixture ? 0 : 1 / a.T.mass;
        const fb = b.T.fixture ? 0 : 1 / b.T.mass;
        const sum = fa + fb;
        if (sum <= 0) continue;
        a.x -= nx * pen * (fa / sum);
        a.y -= ny * pen * (fa / sum);
        b.x += nx * pen * (fb / sum);
        b.y += ny * pen * (fb / sum);
      }
    }
  }

  // ---- IA ------------------------------------------------------------------
  function updateAI(h, dt) {
    const T = h.T;
    const ai = h.ai;
    const tgt = playerTarget();
    h.vx = 0;
    h.vy = 0;
    if (!tgt) return;
    const slow = (h.breached ? 0.55 : 1) * (1 + Math.min(state.wave, 12) * 0.015);
    const dmgMul = (h.elite ? 1.25 : 1) * (1 + Math.max(0, state.wave - 3) * 0.05);
    const cdMul = h.breached ? 1.4 : 1;
    const dx = tgt.x - h.x;
    const dy = tgt.y - h.y;
    const d = Math.hypot(dx, dy) || 1;
    const ux = dx / d;
    const uy = dy / d;
    const aimAng = Math.atan2(dy, dx);
    ai.t -= dt;
    switch (T.key) {
      case 'drill': aiDrill(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt); break;
      case 'bow': aiBow(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt); break;
      case 'anvil': aiAnvil(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt); break;
      case 'flayer': aiFlayer(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt); break;
      default: break;
    }
  }

  function aiDrill(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt) {
    const reach = h.r + T.aiReach + tgt.r;
    if (ai.mode === 'windup') {
      h.angle = rotateTowards(h.angle, aimAng, 3 * dt);
      if (ai.t <= 0) {
        const inFront = Math.abs(angleDiff(h.angle, aimAng)) < 1.0;
        if (d <= reach + 10 && inFront && !tgt.airborne) hurtPlayer(T.aiDamage * dmgMul, h.x, h.y, 'drill');
        sparkBurst(h.x + Math.cos(h.angle) * (h.r + 26), h.y + Math.sin(h.angle) * (h.r + 26), 4, COL.spark, h.angle, 0.8, 300);
        ai.mode = 'move';
        h.attackCd = T.aiCooldown * cdMul;
      }
      return;
    }
    h.angle = rotateTowards(h.angle, aimAng, 9 * dt);
    if (d > reach - 6) {
      h.vx = ux * T.speed * slow;
      h.vy = uy * T.speed * slow;
    }
    if (d <= reach + 4 && h.attackCd <= 0) {
      ai.mode = 'windup';
      ai.t = T.aiWindup;
    }
  }

  function aiBow(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt) {
    const ignorePress = !!(tgt.host && tgt.host.T.key === 'press');
    if (ai.mode === 'windup') {
      h.angle = rotateTowards(h.angle, aimAng, 4 * dt);
      if (ai.t > 0.15) { ai.lockX = tgt.x; ai.lockY = tgt.y; } // la visée se fige juste avant le tir
      if (ai.t <= 0) {
        const a = angleTo(h.x, h.y, ai.lockX, ai.lockY);
        spawnProjectile({
          x: h.x + Math.cos(a) * (h.r + 6), y: h.y + Math.sin(a) * (h.r + 6),
          vx: Math.cos(a) * T.aiBoltSpeed, vy: Math.sin(a) * T.aiBoltSpeed,
          dmg: T.aiDamage * dmgMul, team: 'enemy', kind: 'bolt', r: 5, life: 1.6,
        });
        h.recoil = 1;
        Sfx.play('bolt', 0.5);
        ai.mode = 'move';
        ai.t = rand(0.8, 1.6);
        h.attackCd = T.aiCooldown * rand(0.85, 1.25) * cdMul;
      }
      return;
    }
    h.angle = rotateTowards(h.angle, aimAng, 8 * dt);
    let mx;
    let my;
    if (d < T.aiPreferred - 70) { mx = -ux; my = -uy; }
    else if (d > T.aiPreferred + 90) { mx = ux; my = uy; }
    else { mx = -uy * ai.strafe; my = ux * ai.strafe; }
    if (ai.t <= 0) {
      ai.t = rand(1.2, 2.6);
      if (Math.random() < 0.5) ai.strafe *= -1;
    }
    h.vx = mx * T.speed * slow;
    h.vy = my * T.speed * slow;
    if (h.attackCd <= 0 && d < 720 && !segmentBlocked(h.x, h.y, tgt.x, tgt.y, 0, ignorePress)) {
      ai.mode = 'windup';
      ai.t = T.aiWindup;
      ai.lockX = tgt.x;
      ai.lockY = tgt.y;
    }
  }

  function aiAnvil(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt) {
    if (ai.mode === 'windup') {
      if (ai.t <= 0) {
        const cx = h.x + Math.cos(h.angle) * (h.r + 38);
        const cy = h.y + Math.sin(h.angle) * (h.r + 38);
        state.rings.push({ x: cx, y: cy, r0: 20, r1: T.slamRadius, t: 0, max: 0.28, color: '#ff6a4a', w: 5 });
        smokePuff(cx, cy, 8, '70,62,55', 14, 140, 0.6);
        decalCrack(cx, cy, T.slamRadius * 0.5);
        const p = state.player;
        const near = dist(cx, cy, p.x, p.y) < 650;
        if (near) state.trauma = Math.min(1, state.trauma + 0.22);
        Sfx.play('slam', near ? 0.8 : 0.35);
        if (!tgt.airborne && dist(cx, cy, tgt.x, tgt.y) <= T.slamRadius + tgt.r) hurtPlayer(T.aiDamage * dmgMul, h.x, h.y, 'slam');
        ai.mode = 'recover';
        ai.t = 0.4;
        h.attackCd = T.aiCooldown * cdMul;
      }
      return;
    }
    if (ai.mode === 'recover') {
      if (ai.t <= 0) ai.mode = 'move';
      return;
    }
    h.angle = rotateTowards(h.angle, aimAng, 2.2 * dt);
    if (d > h.r + T.aiReach + tgt.r - 10) {
      h.vx = ux * T.speed * slow;
      h.vy = uy * T.speed * slow;
    }
    if (d < h.r + T.aiReach + tgt.r + 25 && h.attackCd <= 0 && Math.abs(angleDiff(h.angle, aimAng)) < 0.5) {
      ai.mode = 'windup';
      ai.t = T.aiWindup;
    }
  }

  function aiFlayer(h, T, ai, tgt, d, ux, uy, aimAng, slow, dmgMul, cdMul, dt) {
    if (ai.mode === 'windup') {
      if (ai.t > 0.18) {
        ai.lockA = aimAng;
        h.angle = rotateTowards(h.angle, aimAng, 12 * dt);
      }
      if (ai.t <= 0) {
        ai.mode = 'dash';
        ai.t = T.aiDashTime;
        ai.hitDone = false;
        Sfx.play('slash', 0.6);
      }
      return;
    }
    if (ai.mode === 'dash') {
      h.vx = Math.cos(ai.lockA) * T.aiDashSpeed;
      h.vy = Math.sin(ai.lockA) * T.aiDashSpeed;
      if (dt > 0) addParticle({ x: h.x, y: h.y, vx: 0, vy: 0, life: 0.16, size: h.r * 0.9, color: '255,70,60', kind: 'ghost' });
      if (!ai.hitDone && !tgt.airborne && d < h.r + tgt.r + 10) {
        ai.hitDone = true;
        hurtPlayer(T.aiDamage * dmgMul, h.x, h.y, 'dash');
      }
      if (ai.t <= 0) {
        ai.mode = 'move';
        ai.t = rand(1, 2);
        h.attackCd = T.aiCooldown * rand(0.85, 1.2) * cdMul;
      }
      return;
    }
    h.angle = rotateTowards(h.angle, aimAng, 12 * dt);
    const radial = clamp((d - T.aiOrbit) / 120, -1, 1);
    const mx = -uy * ai.strafe + ux * radial;
    const my = ux * ai.strafe + uy * radial;
    const m = Math.hypot(mx, my) || 1;
    h.vx = (mx / m) * T.speed * slow;
    h.vy = (my / m) * T.speed * slow;
    if (ai.t <= 0) {
      ai.t = rand(1.5, 3);
      if (Math.random() < 0.4) ai.strafe *= -1;
    }
    if (h.attackCd <= 0 && d < 430 && !segmentBlocked(h.x, h.y, tgt.x, tgt.y, h.r * 0.5, true)) {
      ai.mode = 'windup';
      ai.t = T.aiWindup;
      ai.lockA = aimAng;
    }
  }

  // ---- Surcharge des corps abandonnés ---------------------------------------
  function updateOverload(h, dt) {
    const o = h.overload;
    o.t -= dt;
    if (o.kind === 'fuse') {
      h.vx = 0;
      h.vy = 0;
      if (Math.random() < 0.5) sparkBurst(h.x, h.y, 1, COL.heat, null, Math.PI, 220);
      state.alarmTimer -= dt;
      if (o.t <= 0) detonate(h);
    } else if (o.kind === 'torpedo') {
      h.vx = o.dx * 560;
      h.vy = o.dy * 560;
      h.spin += dt * 40;
      if (dt > 0) addParticle({ x: h.x - o.dx * h.r, y: h.y - o.dy * h.r, vx: -o.dx * 120 + rand(-40, 40), vy: -o.dy * 120 + rand(-40, 40), life: 0.35, size: rand(2, 3.5), color: '#ff9a3c', kind: 'ember' });
      for (const e of state.hosts) {
        if (isEnemy(e) && dist(h.x, h.y, e.x, e.y) < e.r + h.r + 2) { detonate(h); return; }
      }
      if (o.t <= 0) detonate(h);
    } else if (o.kind === 'whirl') {
      h.spin += dt * 60;
      o.tick -= dt;
      const e = nearestEnemy(h.x, h.y, 520);
      if (e) {
        const a = angleTo(h.x, h.y, e.x, e.y);
        h.vx = Math.cos(a) * 140;
        h.vy = Math.sin(a) * 140;
      } else {
        h.vx *= 0.9;
        h.vy *= 0.9;
      }
      if (o.tick <= 0) {
        o.tick = 0.15;
        for (const t of state.hosts) {
          if (!isEnemy(t) || dist(h.x, h.y, t.x, t.y) > h.T.whirlR + t.r) continue;
          damageHost(t, h.T.whirlD * o.heatScale, { ignoreShield: true });
          sparkBurst(t.x, t.y, 3, COL.spark, null, Math.PI, 260);
        }
      }
      if (o.t <= 0) detonate(h);
    }
  }

  function detonate(h) {
    if (h.dead) return;
    const o = h.overload || { heatScale: 1 };
    const hs = o.heatScale || 1;
    const T = h.T;
    h.overload = null;
    blast(h.x, h.y, T.blastR, T.blastD * hs, { exclude: h, heat: hs });
    if (T.overload === 'nova') {
      for (let i = 0; i < T.shards; i++) {
        const a = (i / T.shards) * TAU + rand(-0.08, 0.08);
        spawnProjectile({
          x: h.x + Math.cos(a) * h.r, y: h.y + Math.sin(a) * h.r, vx: Math.cos(a) * 900, vy: Math.sin(a) * 900,
          dmg: T.shardD * hs, team: 'player', kind: 'shard', r: 4, life: 0.5, pierce: 1,
        });
      }
    }
    if (T.overload === 'molten') state.zones.push({ x: h.x, y: h.y, r: T.fireR, t: T.fireT, max: T.fireT, dps: T.fireDps * hs });
    if (T.fixture) {
      h.team = 'fixture';
      h.offline = T.offlineTime;
      h.hp = h.maxHp;
      h.heat = 0;
      h.sync = 0;
      Sfx.play('steam');
      addText('HORS LIGNE', h.x, h.y - h.r - 20, '#9aa3ad', 13);
    } else {
      h.dead = true;
      decalCarcass(h);
      debrisBurst(h.x, h.y, 12, [T.body, T.dark, T.trim], 380);
    }
  }

  /** Explosion « amie » : ne blesse que les ennemis (ignore les boucliers). */
  function blast(x, y, r, dmg, opts = {}) {
    for (const e of state.hosts) {
      if (!isEnemy(e) || e === opts.exclude) continue;
      const d = dist(x, y, e.x, e.y);
      if (d > r + e.r) continue;
      const fall = 1 - clamp((d - e.r) / r, 0, 1) * 0.5;
      damageHost(e, dmg * fall, { fromX: x, fromY: y, ignoreShield: true });
      const a = angleTo(x, y, e.x, e.y);
      const kb = (420 * fall) / e.T.mass;
      e.kx += Math.cos(a) * kb;
      e.ky += Math.sin(a) * kb;
    }
    explosionFx(x, y, r, opts.heat || 1);
    decalScorch(x, y, r * 0.7);
    state.trauma = Math.min(1, state.trauma + clamp(r / 300, 0.15, 0.6));
    state.hitstop = Math.max(state.hitstop, 0.04);
    Sfx.play('explosion');
  }

  function damageHost(h, amount, opts = {}) {
    if (h.dead || !(amount > 0) || h.spawnT > 0) return 0;
    let dmg = amount;
    if (h.T.shield && !h.possessed && !opts.ignoreShield && opts.fromX !== undefined) {
      const a = angleTo(h.x, h.y, opts.fromX, opts.fromY);
      if (Math.abs(angleDiff(h.angle, a)) < h.T.shieldArc) {
        dmg *= 0.25;
        if (Math.random() < 0.5) sparkBurst(h.x + Math.cos(a) * h.r * 1.15, h.y + Math.sin(a) * h.r * 1.15, 3, COL.gold, a, 0.7, 300);
        Sfx.play('deflect');
      }
    }
    h.hp -= dmg;
    if (!opts.self) h.flash = 0.09;
    if (h.team === 'enemy' && !h.breached && h.hp > 0 && h.hp / h.maxHp <= breachThreshold(h)) breach(h);
    if (h.hp <= 0) {
      if (h.T.fixture) knockOffline(h);
      else destroyHost(h);
    }
    return dmg;
  }

  function breach(h) {
    h.breached = true;
    h.stun = Math.max(h.stun, 0.6);
    h.ai.mode = 'move';
    state.rings.push({ x: h.x, y: h.y, r0: h.r, r1: h.r * 2.6, t: 0, max: 0.3, color: COL.cyan, w: 3 });
    sparkBurst(h.x, h.y, 12, COL.cyan, null, Math.PI, 320);
    addText('BRÈCHE !', h.x, h.y - h.r - 24, COL.cyan, 15);
    Sfx.play('breach');
  }

  function destroyHost(h) {
    if (h.dead) return;
    const wasPlayer = h.possessed;
    h.dead = true;
    h.possessed = false;
    if (h.team === 'enemy') state.kills++;
    explosionFx(h.x, h.y, h.r * 2.2, 1 + h.heat / 100);
    debrisBurst(h.x, h.y, 10, [h.T.body, h.T.dark, h.T.trim], 320);
    decalCarcass(h);
    Sfx.play('crunch');
    state.trauma = Math.min(1, state.trauma + 0.15);
    state.hitstop = Math.max(state.hitstop, 0.025);
    if (wasPlayer) {
      const hs = overloadScale(h);
      blast(h.x, h.y, h.T.blastR * 0.8, h.T.blastD * 0.6 * hs, { exclude: h, heat: hs });
      emergencyEject(h);
    }
  }

  function knockOffline(h) {
    const wasPlayer = h.possessed;
    h.possessed = false;
    h.team = 'fixture';
    h.offline = h.T.offlineTime;
    h.hp = h.maxHp;
    h.heat = 0;
    h.sync = 0;
    h.windup = 0;
    h.overload = null;
    explosionFx(h.x, h.y, h.r * 2, 1);
    Sfx.play('crunch');
    addText('HORS LIGNE', h.x, h.y - h.r - 20, '#9aa3ad', 14);
    if (wasPlayer) emergencyEject(h);
  }

  /** Une IA touche le joueur : le corps habité encaisse, le Cœur à nu meurt en un coup. */
  function hurtPlayer(amount, fromX, fromY, kind) {
    const p = state.player;
    if (!p || p.dead || state.over) return false;
    if (p.host && !p.host.dead && (p.state === 'grafted' || p.state === 'aiming')) {
      const h = p.host;
      let dmg = amount;
      if (h.T.shield) {
        const a = angleTo(h.x, h.y, fromX, fromY);
        if (Math.abs(angleDiff(h.angle, a)) < h.T.shieldArc) {
          dmg *= 0.3;
          sparkBurst(h.x + Math.cos(a) * h.r * 1.15, h.y + Math.sin(a) * h.r * 1.15, 4, COL.gold, a, 0.7, 300);
          Sfx.play('deflect');
        }
      }
      damageHost(h, dmg, { byEnemy: true });
      state.trauma = Math.min(1, state.trauma + 0.12 + dmg / 120);
      state.flash = Math.max(state.flash, 0.16);
      state.flashColor = COL.danger;
      Sfx.play('hit');
      return true;
    }
    if (p.state === 'flight' || p.invuln > 0) return false;
    killPlayer(kind);
    return true;
  }

  function repairFixtures() {
    for (const h of state.hosts) {
      if (!h.T.fixture) continue;
      h.hp = h.maxHp;
      if (!h.possessed && !h.overload) { h.offline = 0; h.heat = 0; }
    }
  }

  // ===========================================================================
  // 10. PROJECTILES, ZONES, VAGUES
  // ===========================================================================
  function spawnProjectile(o) {
    o.pierce = o.pierce || 0;
    o.hit = o.pierce ? new Set() : null;
    o.dead = false;
    state.projectiles.push(o);
  }

  function updateProjectiles(dt) {
    for (const pr of state.projectiles) {
      if (pr.dead) continue;
      const speed = Math.hypot(pr.vx, pr.vy);
      const steps = Math.max(1, Math.ceil((speed * dt) / 12));
      for (let s = 0; s < steps && !pr.dead; s++) {
        pr.x += (pr.vx * dt) / steps;
        pr.y += (pr.vy * dt) / steps;
        if (pr.team === 'player') {
          for (const e of state.hosts) {
            if (!isEnemy(e) || (pr.hit && pr.hit.has(e.id))) continue;
            const rr = e.r + pr.r;
            if ((e.x - pr.x) * (e.x - pr.x) + (e.y - pr.y) * (e.y - pr.y) > rr * rr) continue;
            damageHost(e, pr.dmg, { fromX: pr.x - pr.vx * 0.02, fromY: pr.y - pr.vy * 0.02 });
            e.kx += (pr.vx * 0.04) / e.T.mass;
            e.ky += (pr.vy * 0.04) / e.T.mass;
            sparkBurst(pr.x, pr.y, 4, COL.spark, Math.atan2(-pr.vy, -pr.vx), 0.8, 260);
            if (pr.pierce > 0) { pr.pierce--; pr.hit.add(e.id); } else pr.dead = true;
            break;
          }
        } else {
          const tgt = playerTarget();
          if (tgt && !tgt.airborne) {
            const rr = tgt.r + pr.r;
            if ((tgt.x - pr.x) * (tgt.x - pr.x) + (tgt.y - pr.y) * (tgt.y - pr.y) <= rr * rr) {
              hurtPlayer(pr.dmg, pr.x - pr.vx * 0.05, pr.y - pr.vy * 0.05, 'bolt');
              sparkBurst(pr.x, pr.y, 5, '#ff8a7a', Math.atan2(-pr.vy, -pr.vx), 0.8, 260);
              pr.dead = true;
            }
          }
        }
        if (!pr.dead && worldPush(pr.x, pr.y, pr.r)) {
          pr.dead = true;
          sparkBurst(pr.x, pr.y, 3, COL.spark, Math.atan2(-pr.vy, -pr.vx), 0.9, 200);
        }
      }
      pr.life -= dt;
      if (pr.life <= 0) pr.dead = true;
    }
    state.projectiles = state.projectiles.filter((p) => !p.dead);
  }

  function updateZones(dt) {
    for (const z of state.zones) {
      z.t -= dt;
      for (const e of state.hosts) {
        if (isEnemy(e) && dist(z.x, z.y, e.x, e.y) < z.r + e.r * 0.5) damageHost(e, z.dps * dt, { ignoreShield: true, self: true });
      }
      if (Math.random() < dt * 30) {
        const a = rand(0, TAU);
        const d = rand(0, z.r);
        addParticle({ x: z.x + Math.cos(a) * d, y: z.y + Math.sin(a) * d, vx: rand(-15, 15), vy: rand(-50, -15), life: rand(0.4, 0.9), size: rand(2, 4), color: pick(['#ff9a3c', '#ffcf6a', '#ff5a1a']), kind: 'ember' });
      }
    }
    state.zones = state.zones.filter((z) => z.t > 0);
  }

  function composeWave(n) {
    const fixed = {
      1: ['drill', 'drill', 'drill', 'bow'],
      2: ['drill', 'bow', 'drill', 'drill', 'bow', 'drill'],
      3: ['drill', 'anvil', 'drill', 'bow', 'drill', 'bow', 'drill'],
      4: ['flayer', 'drill', 'bow', 'drill', 'anvil', 'drill', 'bow', 'flayer'],
    };
    if (fixed[n]) return fixed[n].map((t) => ({ type: t, elite: n === 4 && t === 'anvil' }));
    const list = [];
    const costs = { drill: 1, bow: 1.4, anvil: 3, flayer: 2.2 };
    const weights = [['drill', 4], ['bow', 3], ['anvil', 1.3], ['flayer', 1.8]];
    const total = weights.reduce((s, w) => s + w[1], 0);
    let budget = 10 + n * 2.3;
    const eliteChance = Math.min(0.35, 0.08 + (n - 5) * 0.03);
    while (budget >= 1) {
      let roll = Math.random() * total;
      let type = 'drill';
      for (const [t, w] of weights) {
        roll -= w;
        if (roll <= 0) { type = t; break; }
      }
      if (costs[type] > budget) type = 'drill';
      list.push({ type, elite: Math.random() < eliteChance });
      budget -= costs[type];
    }
    return list;
  }

  function startWave(n) {
    state.wave = n;
    state.waveState = 'fighting';
    state.spawnQueue = composeWave(n);
    state.spawnTimer = 0.3;
    announce(`STRATE 1 — VAGUE ${n}`, WAVE_LINES[n] || pick(FLAVOR), COL.gold, 2.6);
    Sfx.play('wave');
  }

  function chooseHatch() {
    const p = state.player;
    const far = HATCHES.filter((hh) => dist(hh.x, hh.y, p.x, p.y) > 520);
    return pick(far.length ? far : HATCHES);
  }

  function updateWaves(dt) {
    if (state.over) return;
    if (state.waveState === 'intro' || state.waveState === 'cleared') {
      state.waveTimer -= dt;
      if (state.waveTimer <= 0) startWave(state.wave + 1);
      return;
    }
    state.spawnTimer -= dt;
    let alive = state.spawns.length;
    for (const h of state.hosts) if (!h.dead && h.team === 'enemy') alive++;
    const maxAlive = Math.min(5 + state.wave, 14);
    if (state.spawnQueue.length && state.spawnTimer <= 0 && alive < maxAlive) {
      const hatch = chooseHatch();
      const group = Math.min(state.spawnQueue.length, maxAlive - alive, randInt(1, 3));
      for (let i = 0; i < group; i++) {
        const s = state.spawnQueue.shift();
        const a = rand(0, TAU);
        const rr = rand(0, 36);
        state.spawns.push({ type: s.type, elite: s.elite, x: hatch.x + Math.cos(a) * rr, y: hatch.y + Math.sin(a) * rr, t: 1.1, max: 1.1 });
      }
      state.spawnTimer = rand(1.2, 2.2);
      Sfx.play('spawn');
    }
    if (!state.spawnQueue.length && alive === 0) {
      state.waveState = 'cleared';
      state.waveTimer = 3.2;
      announce(`VAGUE ${state.wave} PURGÉE`, 'Les machines du décor se réarment…', COL.cyan, 2.6);
      repairFixtures();
    }
  }

  function updateSpawns(dt) {
    for (const s of state.spawns) {
      s.t -= dt;
      if (s.t <= 0) {
        const p = state.player;
        const h = createHost(s.type, s.x, s.y, { elite: s.elite, spawnT: 0.35, angle: angleTo(s.x, s.y, p.x, p.y) });
        state.rings.push({ x: h.x, y: h.y, r0: 10, r1: h.r * 2.4, t: 0, max: 0.3, color: COL.danger, w: 3 });
        smokePuff(h.x, h.y, 8, '60,50,45', 14, 80, 0.8);
      }
    }
    state.spawns = state.spawns.filter((s) => s.t > 0);
  }

  function announce(title, sub, color, max = 2.6) {
    state.announce = { title, sub, color, t: 0, max };
  }

  // ===========================================================================
  // 11. EFFETS (PARTICULES, DÉCALQUES AU SOL)
  // ===========================================================================
  function addParticle(pt) {
    if (state.particles.length >= MAX_PARTICLES) return;
    pt.max = pt.life;
    state.particles.push(pt);
  }
  function addText(text, x, y, color, size = 16, max = 1.1) {
    // Le même message est encore lisible au même endroit : on le ravive au lieu de l'empiler.
    for (const tx of state.texts) {
      if (tx.text === text && tx.t < tx.max * 0.6 && Math.abs(tx.x - x) < 90 && Math.abs(tx.y - y) < 70) {
        tx.t = Math.min(tx.t, 0.15);
        tx.x = x;
        tx.y = y;
        return;
      }
    }
    // Messages différents au même moment : on les empile verticalement pour rester lisibles.
    for (let k = 0; k < 6; k++) {
      let clash = false;
      for (const tx of state.texts) {
        if (tx.t < 0.7 && Math.abs(tx.x - x) < 120 && Math.abs(tx.y - y) < (tx.size + size) * 0.62) {
          clash = true;
          break;
        }
      }
      if (!clash) break;
      y -= size + 6;
    }
    state.texts.push({ text, x, y, color, size, t: 0, max });
  }
  function sparkBurst(x, y, n, color, dir = null, spread = Math.PI, speed = 380) {
    for (let i = 0; i < n; i++) {
      const a = dir === null ? rand(0, TAU) : dir + rand(-spread, spread);
      const s = rand(speed * 0.35, speed);
      addParticle({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(0.15, 0.4), size: rand(1.2, 2.4), color, kind: 'spark', drag: 4 });
    }
  }
  function smokePuff(x, y, n, rgb, size, speed, life) {
    for (let i = 0; i < n; i++) {
      const a = rand(0, TAU);
      const s = rand(speed * 0.2, speed);
      addParticle({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(life * 0.6, life), size: rand(size * 0.6, size), color: rgb, kind: 'smoke', drag: 2.5 });
    }
  }
  function debrisBurst(x, y, n, colors, speed) {
    for (let i = 0; i < n; i++) {
      const a = rand(0, TAU);
      const s = rand(speed * 0.3, speed);
      addParticle({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(0.4, 0.9), size: rand(2, 5), color: pick(colors), kind: 'debris', drag: 3.5, rot: rand(0, TAU), vr: rand(-12, 12) });
    }
  }
  function explosionFx(x, y, r, heatScale) {
    addParticle({ x, y, vx: 0, vy: 0, life: 0.35, size: r * 1.5, color: COL.heat, kind: 'flare' });
    addParticle({ x, y, vx: 0, vy: 0, life: 0.18, size: r * 0.9, color: COL.flash, kind: 'flare' });
    const n = Math.min(42, 10 + r * 0.15 * (heatScale || 1));
    for (let i = 0; i < n; i++) {
      const a = rand(0, TAU);
      const s = rand(80, 520) * (r / 120);
      addParticle({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(0.25, 0.6), size: rand(1.5, 3), color: pick(['#ffd38a', '#ff9a3c', '#fff1c0']), kind: 'spark', drag: 3 });
    }
    smokePuff(x, y, Math.ceil(n * 0.4), '40,36,34', r * 0.3, 120, 1.2);
    state.rings.push({ x, y, r0: r * 0.2, r1: r, t: 0, max: 0.32, color: COL.heat, w: 5 });
  }
  function graftFx(h) {
    state.rings.push({ x: h.x, y: h.y, r0: h.r * 2.8, r1: h.r * 0.8, t: 0, max: 0.22, color: COL.core, w: 4 });
    state.rings.push({ x: h.x, y: h.y, r0: h.r, r1: h.r * 3, t: 0, max: 0.35, color: COL.cyan, w: 3 });
    sparkBurst(h.x, h.y, 18, COL.cyan, null, Math.PI, 420);
    sparkBurst(h.x, h.y, 10, COL.core, null, Math.PI, 300);
    addParticle({ x: h.x, y: h.y, vx: 0, vy: 0, life: 0.25, size: h.r * 3.5, color: COL.core, kind: 'flare' });
  }
  function ripFx(h, dx, dy) {
    const back = Math.atan2(-dy, -dx);
    for (let i = 0; i < 16; i++) {
      const a = back + rand(-0.7, 0.7);
      const s = rand(120, 420);
      addParticle({ x: h.x, y: h.y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(0.3, 0.7), size: rand(1.5, 3.5), color: Math.random() < 0.5 ? '#b3122e' : '#1a1412', kind: 'drop', drag: 5 });
    }
    sparkBurst(h.x, h.y, 10, COL.core, Math.atan2(dy, dx), 0.5, 500);
    state.rings.push({ x: h.x, y: h.y, r0: h.r * 0.8, r1: h.r * 2.4, t: 0, max: 0.25, color: COL.core, w: 3 });
  }
  function splatFx(x, y) {
    for (let i = 0; i < 12; i++) {
      const a = rand(0, TAU);
      const s = rand(60, 220);
      addParticle({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(0.3, 0.6), size: rand(1.5, 3), color: '#b3122e', kind: 'drop', drag: 6 });
    }
    decalStain(x, y, 14, 'rgba(110,8,24,0.35)');
  }
  function deathFx(x, y) {
    addParticle({ x, y, vx: 0, vy: 0, life: 0.6, size: 180, color: COL.core, kind: 'flare' });
    for (let i = 0; i < 46; i++) {
      const a = rand(0, TAU);
      const s = rand(80, 520);
      addParticle({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(0.5, 1.2), size: rand(2, 4.5), color: Math.random() < 0.7 ? '#c3112f' : '#ff6a80', kind: 'drop', drag: 3 });
    }
    state.rings.push({ x, y, r0: 10, r1: 220, t: 0, max: 0.6, color: COL.core, w: 6 });
    decalStain(x, y, 40, 'rgba(120,6,24,0.5)');
  }
  function frostFx(x, y, r) {
    state.rings.push({ x, y, r0: 20, r1: r, t: 0, max: 0.4, color: COL.frost, w: 6 });
    for (let i = 0; i < 40; i++) {
      const a = rand(0, TAU);
      const s = rand(100, 520);
      addParticle({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: rand(0.3, 0.7), size: rand(2, 4), color: Math.random() < 0.5 ? '#d8f6ff' : '#7fd8ff', kind: 'frost', drag: 4 });
    }
  }

  function updateEffects(dt) {
    const ps = state.particles;
    for (let i = ps.length - 1; i >= 0; i--) {
      const pt = ps[i];
      pt.life -= dt;
      if (pt.life <= 0) {
        ps[i] = ps[ps.length - 1];
        ps.pop();
        continue;
      }
      if (pt.drag) {
        const k = Math.exp(-pt.drag * dt);
        pt.vx *= k;
        pt.vy *= k;
      }
      pt.x += pt.vx * dt;
      pt.y += pt.vy * dt;
      if (pt.vr) pt.rot += pt.vr * dt;
    }
    for (const r of state.rings) r.t += dt;
    state.rings = state.rings.filter((r) => r.t < r.max);
    for (const t of state.texts) { t.t += dt; t.y -= 28 * dt; }
    state.texts = state.texts.filter((t) => t.t < t.max);
    for (const a of state.arcs) a.t -= dt;
    state.arcs = state.arcs.filter((a) => a.t > 0);

    // ambiance : vapeur des grilles et braises flottantes
    for (const v of VENTS) {
      if (Math.random() < dt * 5) {
        addParticle({ x: v.x + rand(-14, 14), y: v.y + rand(-8, 8), vx: rand(-12, 12), vy: rand(-36, -16), life: rand(1.2, 2.2), size: rand(8, 16), color: '150,150,150', kind: 'steam', drag: 0.6 });
      }
    }
    if (Math.random() < dt * 10) {
      const s = camScale * state.cam.zoom;
      const vw = screenW / s;
      const vh = screenH / s;
      addParticle({ x: state.cam.x + rand(-vw / 2, vw / 2), y: state.cam.y + rand(-vh / 2, vh / 2), vx: rand(-8, 8), vy: rand(-26, -10), life: rand(2, 4), size: rand(1.2, 2.4), color: pick(['#ff9a3c', '#ffcf6a']), kind: 'ember' });
    }
  }

  function updateHeartbeat(rdt) {
    const p = state.player;
    state.heartPulse = Math.max(0, state.heartPulse - rdt * 4);
    if (p.dead) return;
    let bpm = 72;
    let vol = 0.55;
    if (p.state === 'exposed') { bpm = 150 + (1 - p.vital / VITAL_MAX) * 60; vol = 1; }
    else if (p.state === 'aiming') { bpm = 48; vol = 0.9; }
    else if (p.state === 'flight') { bpm = 110; vol = 0.7; }
    else if (p.host) { bpm = 70 + p.host.heat * 0.7; vol = 0.45 + p.host.heat / 250; }
    state.heartTimer -= rdt;
    if (state.heartTimer <= 0) {
      state.heartTimer = 60 / bpm;
      state.heartPulse = 1;
      Sfx.play('heartbeat', vol);
    }
    if (p.host && p.host.heat >= CRITICAL_HEAT) {
      state.alarmTimer -= rdt;
      if (state.alarmTimer <= 0) { state.alarmTimer = 0.35; Sfx.play('alarm'); }
    }
  }

  function updateCamera(rdt) {
    const p = state.player;
    const f = p.host && !p.host.dead && (p.state === 'grafted' || p.state === 'aiming') ? p.host : p;
    const m = aimPoint();
    const look = p.state === 'aiming' ? 0.28 : 0.16;
    const tx = f.x + (m.x - f.x) * look;
    const ty = f.y + (m.y - f.y) * look;
    state.cam.x = damp(state.cam.x, tx, 6, rdt);
    state.cam.y = damp(state.cam.y, ty, 6, rdt);
    state.cam.zoom = damp(state.cam.zoom, p.state === 'aiming' ? 1.07 : 1, 8, rdt);
    const s = camScale * state.cam.zoom;
    const vw = screenW / s;
    const vh = screenH / s;
    // Marges (en pixels écran) : les bords de l'arène peuvent remonter au-dessus du HUD.
    const mx = 40 / s;
    const mTop = 70 / s;
    const mBot = 90 / s;
    state.cam.x = vw >= WORLD_W + 2 * mx ? WORLD_W / 2 : clamp(state.cam.x, vw / 2 - mx, WORLD_W - vw / 2 + mx);
    state.cam.y = vh >= WORLD_H + mTop + mBot ? WORLD_H / 2 + (mBot - mTop) / 2 : clamp(state.cam.y, vh / 2 - mTop, WORLD_H - vh / 2 + mBot);
  }

  // ---- Décalques persistants (peints directement sur le sol) ----------------
  function decalScorch(x, y, r) {
    const g = floorCtx;
    const grd = g.createRadialGradient(x, y, 0, x, y, r);
    grd.addColorStop(0, 'rgba(0,0,0,0.45)');
    grd.addColorStop(0.6, 'rgba(20,8,0,0.22)');
    grd.addColorStop(1, 'rgba(0,0,0,0)');
    g.fillStyle = grd;
    g.beginPath();
    g.arc(x, y, r, 0, TAU);
    g.fill();
  }
  function decalStain(x, y, r, color) {
    const g = floorCtx;
    g.fillStyle = color;
    g.beginPath();
    g.ellipse(x, y, r * rand(0.8, 1.2), r * rand(0.6, 1), rand(0, TAU), 0, TAU);
    g.fill();
  }
  function decalCarcass(h) {
    const g = floorCtx;
    const T = h.T;
    decalScorch(h.x, h.y, h.r * 1.8);
    decalStain(h.x + rand(-6, 6), h.y + rand(-6, 6), h.r * 0.8, 'rgba(5,5,5,0.5)');
    for (let i = 0; i < 9; i++) {
      const a = rand(0, TAU);
      const d = rand(0, h.r * 1.4);
      g.save();
      g.translate(h.x + Math.cos(a) * d, h.y + Math.sin(a) * d);
      g.rotate(rand(0, TAU));
      g.fillStyle = Math.random() < 0.5 ? T.dark : shade(T.body, -25);
      g.fillRect(-rand(3, 8), -rand(2, 5), rand(6, 16), rand(4, 9));
      g.restore();
    }
  }
  function decalCrack(x, y, r) {
    const g = floorCtx;
    g.strokeStyle = 'rgba(0,0,0,0.45)';
    g.lineWidth = 2;
    for (let i = 0; i < 7; i++) {
      let px = x;
      let py = y;
      let a = rand(0, TAU);
      g.beginPath();
      g.moveTo(px, py);
      for (let k = 0; k < 4; k++) {
        px += Math.cos(a) * (r / 4) + rand(-5, 5);
        py += Math.sin(a) * (r / 4) + rand(-5, 5);
        a += rand(-0.5, 0.5);
        g.lineTo(px, py);
      }
      g.stroke();
    }
  }

  // ===========================================================================
  // 12. RENDU
  // ===========================================================================
  function buildFloor() {
    if (!floorCanvas) {
      floorCanvas = document.createElement('canvas');
      floorCanvas.width = WORLD_W;
      floorCanvas.height = WORLD_H;
      floorCtx = floorCanvas.getContext('2d');
    }
    const g = floorCtx;
    const R = mulberry32(974);
    g.setTransform(1, 0, 0, 1, 0, 0);
    g.globalAlpha = 1;
    g.globalCompositeOperation = 'source-over';
    g.shadowBlur = 0;
    g.fillStyle = '#0f1216';
    g.fillRect(0, 0, WORLD_W, WORLD_H);

    // plaques d'acier rivetées
    const P = 80;
    for (let y = 0; y < WORLD_H; y += P) {
      for (let x = 0; x < WORLD_W; x += P) {
        const v = Math.floor(R() * 10);
        const warm = R() < 0.1 ? 5 : 0;
        g.fillStyle = `rgb(${26 + v + warm},${29 + v},${34 + v - warm})`;
        g.fillRect(x + 1.5, y + 1.5, P - 3, P - 3);
        g.fillStyle = 'rgba(255,255,255,0.035)';
        g.fillRect(x + 1.5, y + 1.5, P - 3, 2);
        g.fillStyle = 'rgba(0,0,0,0.32)';
        g.fillRect(x + 1.5, y + P - 3.5, P - 3, 2);
        for (const [rx, ry] of RIVETS) {
          g.fillStyle = 'rgba(0,0,0,0.5)';
          g.fillRect(x + rx, y + ry, 3, 3);
          g.fillStyle = 'rgba(255,255,255,0.08)';
          g.fillRect(x + rx, y + ry, 1.5, 1.5);
        }
        const roll = R();
        if (roll < 0.06) {
          g.fillStyle = 'rgba(0,0,0,0.42)';
          for (let i = 0; i < 6; i++) g.fillRect(x + 14, y + 15 + i * 9, P - 28, 4);
        } else if (roll < 0.2) {
          g.strokeStyle = 'rgba(255,255,255,0.05)';
          g.lineWidth = 1;
          g.beginPath();
          for (let i = 0; i < 3; i++) {
            const sx = x + R() * P;
            const sy = y + R() * P;
            g.moveTo(sx, sy);
            g.lineTo(sx + (R() - 0.5) * 44, sy + (R() - 0.5) * 44);
          }
          g.stroke();
        }
      }
    }
    // taches d'huile & rouille
    for (let i = 0; i < 44; i++) {
      const x = R() * WORLD_W;
      const y = R() * WORLD_H;
      const r = 20 + R() * 80;
      const rust = R() < 0.4;
      const grd = g.createRadialGradient(x, y, 0, x, y, r);
      grd.addColorStop(0, rust ? 'rgba(110,52,18,0.16)' : 'rgba(0,0,0,0.32)');
      grd.addColorStop(1, 'rgba(0,0,0,0)');
      g.fillStyle = grd;
      g.beginPath();
      g.arc(x, y, r, 0, TAU);
      g.fill();
    }
    // fissures incandescentes du Fondoir
    g.save();
    g.shadowColor = 'rgba(255,100,20,0.9)';
    g.shadowBlur = 10;
    for (let i = 0; i < 8; i++) {
      let x = WALL + R() * (WORLD_W - 2 * WALL);
      let y = WALL + R() * (WORLD_H - 2 * WALL);
      g.strokeStyle = 'rgba(255,120,40,0.28)';
      g.lineWidth = 2;
      g.beginPath();
      g.moveTo(x, y);
      for (let k = 0; k < 7; k++) {
        x += (R() - 0.5) * 70;
        y += (R() - 0.5) * 70;
        g.lineTo(x, y);
      }
      g.stroke();
    }
    g.restore();
    // emblème central
    g.save();
    g.strokeStyle = 'rgba(200,155,84,0.09)';
    g.lineWidth = 6;
    g.beginPath(); g.arc(WORLD_W / 2, WORLD_H / 2, 170, 0, TAU); g.stroke();
    g.lineWidth = 2;
    g.beginPath(); g.arc(WORLD_W / 2, WORLD_H / 2, 140, 0, TAU); g.stroke();
    for (let i = 0; i < 24; i++) {
      const a = (i / 24) * TAU;
      g.beginPath();
      g.moveTo(WORLD_W / 2 + Math.cos(a) * 148, WORLD_H / 2 + Math.sin(a) * 148);
      g.lineTo(WORLD_W / 2 + Math.cos(a) * 162, WORLD_H / 2 + Math.sin(a) * 162);
      g.stroke();
    }
    g.fillStyle = 'rgba(200,155,84,0.11)';
    g.font = `800 20px ${FONT}`;
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    g.fillText('STRATE 1 — LA FOSSE AUX REBUTS', WORLD_W / 2, WORLD_H / 2 + 205);
    g.restore();
    // grilles de vapeur
    for (const v of VENTS) {
      g.fillStyle = '#0b0d10';
      rrPath(g, v.x - 26, v.y - 18, 52, 36, 5);
      g.fill();
      g.fillStyle = 'rgba(255,255,255,0.06)';
      for (let i = 0; i < 5; i++) g.fillRect(v.x - 22, v.y - 14 + i * 7, 44, 3);
    }
    // rail de la tourelle
    g.fillStyle = '#121418';
    g.fillRect(RAIL.x0 - 50, RAIL.y - 16, RAIL.x1 - RAIL.x0 + 100, 32);
    g.fillStyle = '#2b2f36';
    for (let x = RAIL.x0 - 46; x < RAIL.x1 + 46; x += 22) g.fillRect(x, RAIL.y - 14, 8, 28);
    g.strokeStyle = '#7c8490';
    g.lineWidth = 3;
    g.beginPath();
    g.moveTo(RAIL.x0 - 50, RAIL.y - 8); g.lineTo(RAIL.x1 + 50, RAIL.y - 8);
    g.moveTo(RAIL.x0 - 50, RAIL.y + 8); g.lineTo(RAIL.x1 + 50, RAIL.y + 8);
    g.stroke();
    g.fillStyle = '#c08a2e';
    g.fillRect(RAIL.x0 - 56, RAIL.y - 18, 8, 36);
    g.fillRect(RAIL.x1 + 48, RAIL.y - 18, 8, 36);
    // zone d'écrasement de la presse
    const PT = HOST_TYPES.press;
    drawHazardRect(g, PRESS.x - PT.zoneW / 2, PRESS.y - PRESS.h / 2 - PT.zoneD, PT.zoneW, PT.zoneD);
    // trappes d'apparition
    for (const hch of HATCHES) drawHatch(g, hch.x, hch.y);
    // obstacles
    for (const o of OBSTACLES) {
      if (o.press) continue;
      if (o.kind === 'circle') drawPillar(g, o);
      else drawMachine(g, o);
    }
    drawWalls(g);
  }

  function drawHazardRect(g, x, y, w, h) {
    g.save();
    g.beginPath();
    g.rect(x, y, w, h);
    g.clip();
    g.fillStyle = 'rgba(0,0,0,0.3)';
    g.fillRect(x, y, w, h);
    g.strokeStyle = 'rgba(230,170,40,0.2)';
    g.lineWidth = 12;
    for (let i = -h; i < w + h; i += 34) {
      g.beginPath();
      g.moveTo(x + i, y + h);
      g.lineTo(x + i + h, y);
      g.stroke();
    }
    g.restore();
    g.strokeStyle = 'rgba(230,170,40,0.5)';
    g.lineWidth = 3;
    g.strokeRect(x, y, w, h);
  }
  function drawHatch(g, x, y) {
    g.save();
    g.translate(x, y);
    g.fillStyle = '#0b0d10';
    g.beginPath(); g.arc(0, 0, 44, 0, TAU); g.fill();
    for (let i = 0; i < 16; i++) {
      g.strokeStyle = i % 2 ? 'rgba(230,170,40,0.45)' : 'rgba(20,20,20,0.9)';
      g.lineWidth = 7;
      g.beginPath();
      g.arc(0, 0, 40, (i / 16) * TAU, ((i + 1) / 16) * TAU);
      g.stroke();
    }
    g.strokeStyle = 'rgba(255,255,255,0.08)';
    g.lineWidth = 2;
    for (let i = 0; i < 6; i++) {
      const a = (i / 6) * TAU;
      g.beginPath();
      g.moveTo(Math.cos(a) * 8, Math.sin(a) * 8);
      g.lineTo(Math.cos(a + 0.9) * 34, Math.sin(a + 0.9) * 34);
      g.stroke();
    }
    g.fillStyle = 'rgba(255,60,60,0.3)';
    g.beginPath(); g.arc(0, 0, 6, 0, TAU); g.fill();
    g.restore();
  }
  function drawPillar(g, o) {
    g.fillStyle = 'rgba(0,0,0,0.45)';
    g.beginPath(); g.arc(o.x + 8, o.y + 10, o.r + 4, 0, TAU); g.fill();
    const grd = g.createRadialGradient(o.x - o.r * 0.35, o.y - o.r * 0.35, o.r * 0.1, o.x, o.y, o.r);
    grd.addColorStop(0, '#5b5f66');
    grd.addColorStop(1, '#22252a');
    g.fillStyle = grd;
    g.beginPath(); g.arc(o.x, o.y, o.r, 0, TAU); g.fill();
    g.strokeStyle = '#9a7a45';
    g.lineWidth = 5;
    g.beginPath(); g.arc(o.x, o.y, o.r - 6, 0, TAU); g.stroke();
    g.strokeStyle = 'rgba(0,0,0,0.6)';
    g.lineWidth = 2;
    g.beginPath(); g.arc(o.x, o.y, o.r, 0, TAU); g.stroke();
    g.fillStyle = '#16181b';
    for (let i = 0; i < 8; i++) {
      const a = (i / 8) * TAU;
      g.beginPath();
      g.arc(o.x + Math.cos(a) * (o.r - 15), o.y + Math.sin(a) * (o.r - 15), 2.5, 0, TAU);
      g.fill();
    }
    g.fillStyle = 'rgba(255,120,40,0.35)';
    g.beginPath(); g.arc(o.x, o.y, 8, 0, TAU); g.fill();
  }
  function drawMachine(g, o) {
    const x = o.x - o.w / 2;
    const y = o.y - o.h / 2;
    g.fillStyle = 'rgba(0,0,0,0.45)';
    g.fillRect(x + 8, y + 10, o.w, o.h);
    const grd = g.createLinearGradient(x, y, x + o.w, y + o.h);
    grd.addColorStop(0, '#4a4e55');
    grd.addColorStop(1, '#202328');
    g.fillStyle = grd;
    rrPath(g, x, y, o.w, o.h, 8);
    g.fill();
    g.strokeStyle = 'rgba(0,0,0,0.7)';
    g.lineWidth = 2;
    rrPath(g, x, y, o.w, o.h, 8);
    g.stroke();
    g.strokeStyle = 'rgba(255,255,255,0.06)';
    g.lineWidth = 1;
    for (let i = 1; i < 4; i++) {
      g.beginPath();
      g.moveTo(x + 8, y + (i * o.h) / 4);
      g.lineTo(x + o.w - 8, y + (i * o.h) / 4);
      g.stroke();
    }
    g.fillStyle = '#6b5532';
    g.fillRect(x + o.w * 0.25, y - 6, 8, o.h + 12);
    g.fillRect(x + o.w * 0.65, y - 6, 8, o.h + 12);
    g.fillStyle = 'rgba(255,80,40,0.6)';
    g.beginPath(); g.arc(o.x, y + 14, 5, 0, TAU); g.fill();
  }
  function drawWalls(g) {
    g.fillStyle = '#090b0e';
    g.fillRect(0, 0, WORLD_W, WALL);
    g.fillRect(0, WORLD_H - WALL, WORLD_W, WALL);
    g.fillRect(0, 0, WALL, WORLD_H);
    g.fillRect(WORLD_W - WALL, 0, WALL, WORLD_H);
    // tuyauteries
    const pipeH = (y, w, col) => {
      g.fillStyle = col;
      g.fillRect(0, y - w / 2, WORLD_W, w);
      g.fillStyle = 'rgba(255,255,255,0.1)';
      g.fillRect(0, y - w / 2, WORLD_W, 2);
      g.fillStyle = 'rgba(0,0,0,0.5)';
      for (let x = 60; x < WORLD_W; x += 160) g.fillRect(x, y - w / 2 - 2, 10, w + 4);
    };
    const pipeV = (x, w, col) => {
      g.fillStyle = col;
      g.fillRect(x - w / 2, 0, w, WORLD_H);
      g.fillStyle = 'rgba(255,255,255,0.1)';
      g.fillRect(x - w / 2, 0, 2, WORLD_H);
      g.fillStyle = 'rgba(0,0,0,0.5)';
      for (let y = 60; y < WORLD_H; y += 160) g.fillRect(x - w / 2 - 2, y, w + 4, 10);
    };
    pipeH(16, 10, '#4a3a22');
    pipeH(32, 6, '#3a3f46');
    pipeH(WORLD_H - 16, 10, '#4a3a22');
    pipeH(WORLD_H - 32, 6, '#3a3f46');
    pipeV(16, 10, '#4a3a22');
    pipeV(WORLD_W - 16, 10, '#4a3a22');
    g.strokeStyle = '#30353d';
    g.lineWidth = 6;
    g.strokeRect(WALL - 3, WALL - 3, WORLD_W - 2 * WALL + 6, WORLD_H - 2 * WALL + 6);
    g.strokeStyle = 'rgba(200,155,84,0.3)';
    g.lineWidth = 1.5;
    g.strokeRect(WALL + 2, WALL + 2, WORLD_W - 2 * WALL - 4, WORLD_H - 2 * WALL - 4);
  }

  // ---- Rendu des hôtes --------------------------------------------------------
  function hostPalette(h) {
    const T = h.T;
    if (T.fixture && h.offline > 0 && !h.possessed) return { body: '#2c2c2c', trim: '#4a4a4a', dark: '#141414' };
    if (h.frozen > 0) return { body: '#6f9fb3', trim: '#cdefff', dark: '#24414d' };
    return { body: T.body, trim: h.elite ? COL.gold : T.trim, dark: T.dark };
  }

  function drawHost(h) {
    const T = h.T;
    const pal = hostPalette(h);
    let scale = 1;
    if (h.spawnT > 0) scale = Math.max(0.05, easeOutBack(1 - h.spawnT / (h.spawnMax || 0.35)));
    ctx.save();
    ctx.translate(h.x, h.y);
    if (!T.stationary) {
      ctx.fillStyle = 'rgba(0,0,0,0.36)';
      ctx.beginPath();
      ctx.ellipse(4, 7, h.r * 1.2 * scale, h.r * scale, 0, 0, TAU);
      ctx.fill();
    }
    const ringR = T.key === 'press' ? 84 : h.r * 1.55;
    if (h.possessed) {
      ctx.strokeStyle = 'rgba(255,46,76,0.65)';
      ctx.lineWidth = 2.5;
      ctx.setLineDash([8, 6]);
      ctx.lineDashOffset = -state.realTime * 40;
      ctx.beginPath(); ctx.arc(0, 0, ringR, 0, TAU); ctx.stroke();
      ctx.setLineDash([]);
    } else if (canGraft(h)) {
      const k = 0.5 + 0.5 * Math.sin(state.realTime * 7 + h.id);
      ctx.strokeStyle = rgba(T.fixture ? COL.amber : COL.cyan, 0.3 + 0.4 * k);
      ctx.lineWidth = 2.5;
      ctx.beginPath(); ctx.arc(0, 0, ringR * (0.95 + 0.08 * k), 0, TAU); ctx.stroke();
    }
    ctx.scale(scale, scale);
    if (T.key === 'rail') drawRailBase(h, pal);
    ctx.rotate(h.angle);
    if (h.overload && h.overload.kind === 'fuse') ctx.translate(rand(-1.5, 1.5), rand(-1.5, 1.5));
    switch (T.key) {
      case 'drill': drawDrill(h, pal); break;
      case 'bow': drawBow(h, pal); break;
      case 'anvil': drawAnvil(h, pal); break;
      case 'flayer': drawFlayer(h, pal); break;
      case 'rail': drawRailHead(h, pal); break;
      case 'press': drawPress(h, pal); break;
      default: break;
    }
    drawThorax(h);
    const overloadBlink = h.overload && Math.sin(state.time * 45) > 0.2;
    if (h.flash > 0 || overloadBlink) {
      ctx.globalCompositeOperation = 'lighter';
      ctx.fillStyle = overloadBlink ? 'rgba(255,140,60,0.45)' : `rgba(255,255,255,${Math.min(0.6, h.flash * 7)})`;
      ctx.beginPath(); ctx.arc(0, 0, h.r * 1.05, 0, TAU); ctx.fill();
      ctx.globalCompositeOperation = 'source-over';
    }
    ctx.restore();
    if (h.heat > 25) drawGlow(h.x, h.y, h.r * 2.7, COL.heat, ((h.heat - 25) / 75) * 0.6);
    if (h.frozen > 0) drawGlow(h.x, h.y, h.r * 2.2, COL.frost, 0.35);
  }

  function drawDrill(h, pal) {
    const r = h.r;
    ctx.fillStyle = pal.dark;
    rrPath(ctx, -r * 0.95, -r * 1.05, r * 1.75, r * 0.45, 4); ctx.fill();
    rrPath(ctx, -r * 0.95, r * 0.6, r * 1.75, r * 0.45, 4); ctx.fill();
    ctx.strokeStyle = 'rgba(255,255,255,0.13)';
    ctx.lineWidth = 2;
    const off = (h.anim * 9) % 7;
    ctx.beginPath();
    for (let x = -r * 0.9 + off; x < r * 0.75; x += 7) {
      ctx.moveTo(x, -r * 1.02); ctx.lineTo(x, -r * 0.63);
      ctx.moveTo(x, r * 0.63); ctx.lineTo(x, r * 1.02);
    }
    ctx.stroke();
    const len = r * 1.3;
    const bx = r * 0.55;
    const grd = ctx.createLinearGradient(bx, -r * 0.45, bx, r * 0.45);
    grd.addColorStop(0, '#c9d0d8');
    grd.addColorStop(0.5, '#8a929c');
    grd.addColorStop(1, '#4d535b');
    ctx.fillStyle = grd;
    ctx.beginPath(); ctx.moveTo(bx, -r * 0.46); ctx.lineTo(bx + len, 0); ctx.lineTo(bx, r * 0.46); ctx.closePath(); ctx.fill();
    ctx.strokeStyle = 'rgba(20,20,20,0.6)';
    ctx.lineWidth = 2;
    const sp = (h.spin * 0.35) % 1;
    ctx.beginPath();
    for (let i = 0; i < 4; i++) {
      const t = (i + sp) / 4;
      const x = bx + len * t;
      const half = r * 0.46 * (1 - t);
      ctx.moveTo(x - 3, -half); ctx.lineTo(x + 3, half);
    }
    ctx.stroke();
    ctx.fillStyle = pal.body;
    ctx.strokeStyle = pal.dark;
    ctx.lineWidth = 3;
    rrPath(ctx, -r * 0.85, -r * 0.68, r * 1.5, r * 1.36, r * 0.38); ctx.fill(); ctx.stroke();
    ctx.fillStyle = pal.trim;
    rrPath(ctx, -r * 0.78, -r * 0.55, r * 0.32, r * 1.1, 3); ctx.fill();
    ctx.fillStyle = 'rgba(255,255,255,0.08)';
    rrPath(ctx, -r * 0.3, -r * 0.6, r * 0.8, r * 0.25, 4); ctx.fill();
    ctx.fillStyle = pal.dark;
    ctx.beginPath(); ctx.arc(-r * 0.95, -r * 0.32, r * 0.14, 0, TAU); ctx.fill();
    ctx.beginPath(); ctx.arc(-r * 0.95, r * 0.32, r * 0.14, 0, TAU); ctx.fill();
  }

  function drawBow(h, pal) {
    const r = h.r;
    const legs = [2.25, -2.25, Math.PI];
    ctx.strokeStyle = pal.dark;
    ctx.lineWidth = 4;
    ctx.lineCap = 'round';
    ctx.beginPath();
    for (const a of legs) { ctx.moveTo(0, 0); ctx.lineTo(Math.cos(a) * r * 1.3, Math.sin(a) * r * 1.3); }
    ctx.stroke();
    ctx.fillStyle = pal.trim;
    for (const a of legs) { ctx.beginPath(); ctx.arc(Math.cos(a) * r * 1.3, Math.sin(a) * r * 1.3, 3, 0, TAU); ctx.fill(); }
    ctx.fillStyle = pal.body;
    ctx.strokeStyle = pal.dark;
    ctx.lineWidth = 3;
    rrPath(ctx, -r * 0.75, -r * 0.58, r * 1.4, r * 1.16, 7); ctx.fill(); ctx.stroke();
    const winding = h.team === 'enemy' && h.ai.mode === 'windup';
    let pull = 0.2;
    if (winding) pull = clamp(1 - h.ai.t / h.T.aiWindup, 0, 1);
    else if (h.possessed) pull = h.attackCd <= 0 ? 0.7 : 0;
    const cx = -r * 0.3;
    const R = r * 1.35;
    const span = 0.78;
    ctx.strokeStyle = pal.trim;
    ctx.lineWidth = 4;
    ctx.beginPath(); ctx.arc(cx, 0, R, -span, span); ctx.stroke();
    const ex = cx + Math.cos(span) * R;
    const ey = Math.sin(span) * R;
    const nock = ex - pull * r * 0.55;
    ctx.strokeStyle = '#d9d2c4';
    ctx.lineWidth = 1.5;
    ctx.beginPath(); ctx.moveTo(ex, -ey); ctx.lineTo(nock, 0); ctx.lineTo(ex, ey); ctx.stroke();
    const loaded = h.possessed ? h.attackCd <= 0.12 : h.attackCd <= 0.3 || winding;
    if (loaded) {
      ctx.strokeStyle = '#efe8da';
      ctx.lineWidth = 3;
      ctx.beginPath(); ctx.moveTo(nock, 0); ctx.lineTo(r * 1.5, 0); ctx.stroke();
      ctx.fillStyle = '#efe8da';
      ctx.beginPath(); ctx.moveTo(r * 1.7, 0); ctx.lineTo(r * 1.45, -4); ctx.lineTo(r * 1.45, 4); ctx.closePath(); ctx.fill();
    }
    ctx.fillStyle = winding ? '#ff4040' : '#6e1a1a';
    ctx.beginPath(); ctx.arc(r * 0.4, 0, r * 0.17, 0, TAU); ctx.fill();
    if (winding) drawGlow(r * 0.4, 0, 18, COL.danger, 0.8);
  }

  function drawAnvil(h, pal) {
    const r = h.r;
    const T = h.T;
    ctx.fillStyle = pal.dark;
    rrPath(ctx, -r * 0.55, -r * 1.05, r * 0.9, r * 0.3, 4); ctx.fill();
    rrPath(ctx, -r * 0.55, r * 0.75, r * 0.9, r * 0.3, 4); ctx.fill();
    ctx.fillStyle = pal.body;
    ctx.strokeStyle = pal.dark;
    ctx.lineWidth = 4;
    rrPath(ctx, -r * 0.9, -r * 0.82, r * 1.6, r * 1.64, r * 0.28); ctx.fill(); ctx.stroke();
    ctx.fillStyle = 'rgba(0,0,0,0.5)';
    for (const [x, y] of [[-0.7, -0.62], [0.5, -0.62], [-0.7, 0.62], [0.5, 0.62]]) {
      ctx.beginPath(); ctx.arc(x * r, y * r, 2.5, 0, TAU); ctx.fill();
    }
    let lift = 0;
    if (h.team === 'enemy' && h.ai.mode === 'windup') lift = clamp(1 - h.ai.t / T.aiWindup, 0, 1);
    else if (h.possessed && h.windup > 0) lift = clamp(1 - h.windup / Math.max(0.001, h.windupMax), 0, 1);
    const s = 1 + lift * 0.35;
    ctx.save();
    ctx.translate(-r * 0.2 + lift * r * 0.25, 0);
    ctx.scale(s, s);
    ctx.fillStyle = '#25282c';
    ctx.strokeStyle = '#0d0e10';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.moveTo(-r * 0.35, -r * 0.42); ctx.lineTo(r * 0.45, -r * 0.3); ctx.lineTo(r * 0.45, r * 0.3); ctx.lineTo(-r * 0.35, r * 0.42);
    ctx.closePath(); ctx.fill(); ctx.stroke();
    ctx.fillStyle = 'rgba(255,255,255,0.12)';
    ctx.fillRect(-r * 0.3, -r * 0.08, r * 0.7, r * 0.16);
    ctx.restore();
    ctx.strokeStyle = pal.trim;
    ctx.lineWidth = 8;
    ctx.lineCap = 'butt';
    ctx.beginPath(); ctx.arc(0, 0, r * 1.18, -T.shieldArc * 0.85, T.shieldArc * 0.85); ctx.stroke();
    ctx.strokeStyle = 'rgba(0,0,0,0.45)';
    ctx.lineWidth = 2;
    ctx.beginPath(); ctx.arc(0, 0, r * 1.08, -T.shieldArc * 0.85, T.shieldArc * 0.85); ctx.stroke();
  }

  function drawFlayer(h, pal) {
    const r = h.r;
    ctx.strokeStyle = pal.dark;
    ctx.lineWidth = 5;
    ctx.lineCap = 'round';
    ctx.beginPath(); ctx.moveTo(r * 0.1, -r); ctx.lineTo(r * 0.1, r); ctx.stroke();
    for (const side of [-1, 1]) {
      ctx.save();
      ctx.translate(r * 0.1, side * r);
      ctx.rotate(h.spin * side);
      ctx.fillStyle = '#c3c8cf';
      ctx.beginPath();
      const teeth = 10;
      for (let i = 0; i < teeth * 2; i++) {
        const a = (i / (teeth * 2)) * TAU;
        const rr = i % 2 ? r * 0.48 : r * 0.64;
        if (i === 0) ctx.moveTo(Math.cos(a) * rr, Math.sin(a) * rr);
        else ctx.lineTo(Math.cos(a) * rr, Math.sin(a) * rr);
      }
      ctx.closePath();
      ctx.fill();
      ctx.fillStyle = pal.dark;
      ctx.beginPath(); ctx.arc(0, 0, r * 0.18, 0, TAU); ctx.fill();
      ctx.restore();
    }
    ctx.fillStyle = pal.body;
    ctx.strokeStyle = pal.dark;
    ctx.lineWidth = 3;
    ctx.beginPath();
    ctx.moveTo(r * 1.05, 0); ctx.lineTo(0, -r * 0.58); ctx.lineTo(-r * 0.85, 0); ctx.lineTo(0, r * 0.58);
    ctx.closePath(); ctx.fill(); ctx.stroke();
    ctx.fillStyle = pal.trim;
    ctx.beginPath(); ctx.arc(r * 0.58, 0, r * 0.2, 0, TAU); ctx.fill();
  }

  function drawRailBase(h, pal) {
    const r = h.r;
    ctx.fillStyle = pal.dark;
    ctx.strokeStyle = '#0b0a08';
    ctx.lineWidth = 2;
    rrPath(ctx, -r * 1.4, -r * 0.62, r * 2.8, r * 1.24, 6); ctx.fill(); ctx.stroke();
    ctx.fillStyle = '#5c6068';
    for (const sx of [-1, 1]) {
      for (const sy of [-1, 1]) { ctx.beginPath(); ctx.arc(sx * r * 0.95, sy * r * 0.5, 4, 0, TAU); ctx.fill(); }
    }
    ctx.fillStyle = 'rgba(230,170,40,0.5)';
    ctx.fillRect(-r * 1.3, -r * 0.1, r * 2.6, r * 0.2);
  }
  function drawRailHead(h, pal) {
    const r = h.r;
    const rec = h.recoil * 5;
    ctx.fillStyle = '#2b2d31';
    ctx.fillRect(r * 0.2 - rec, -r * 0.32, r * 1.35, r * 0.2);
    ctx.fillRect(r * 0.2 - rec, r * 0.12, r * 1.35, r * 0.2);
    ctx.fillStyle = pal.body;
    ctx.strokeStyle = pal.dark;
    ctx.lineWidth = 3;
    ctx.beginPath(); ctx.arc(0, 0, r * 0.72, 0, TAU); ctx.fill(); ctx.stroke();
    ctx.fillStyle = pal.trim;
    ctx.fillRect(-r * 0.55, -r * 0.12, r * 0.4, r * 0.24);
    if (h.possessed && state.time - h.lastAttackT < 0.05) drawGlow(r * 1.6, 0, 22, COL.amber, 0.9);
  }
  function drawPress(h, pal) {
    const T = h.T;
    const fw = PRESS.h; // axe local x = vertical du monde (la presse regarde vers le haut)
    const fh = PRESS.w;
    ctx.fillStyle = pal.dark;
    ctx.strokeStyle = '#000';
    ctx.lineWidth = 2;
    rrPath(ctx, -fw / 2, -fh / 2, fw, fh, 8); ctx.fill(); ctx.stroke();
    ctx.fillStyle = pal.body;
    rrPath(ctx, -fw / 2 + 8, -fh / 2 + 8, fw - 16, fh - 16, 6); ctx.fill();
    let ext = h.pressAnim || 0;
    if (h.possessed && h.windup > 0) ext = -0.08 * clamp(1 - h.windup / Math.max(0.001, h.windupMax), 0, 1);
    const reach = Math.max(0, ext) * T.zoneD * 0.92;
    ctx.fillStyle = '#8d949c';
    ctx.fillRect(fw / 2 - 6, -fh * 0.3 - 5, reach + 6, 10);
    ctx.fillRect(fw / 2 - 6, fh * 0.3 - 5, reach + 6, 10);
    const headX = fw / 2 + reach + ext * 30;
    const hw = (T.zoneW / 2) * 0.92;
    ctx.fillStyle = pal.trim;
    ctx.strokeStyle = '#1a1206';
    ctx.lineWidth = 3;
    rrPath(ctx, headX - 4, -hw, 22, hw * 2, 4); ctx.fill(); ctx.stroke();
    ctx.fillStyle = 'rgba(20,20,20,0.6)';
    for (let y = -hw + 6; y < hw - 10; y += 22) ctx.fillRect(headX, y, 14, 10);
    ctx.fillStyle = h.offline > 0 ? '#552222' : h.possessed ? COL.core : COL.amber;
    ctx.beginPath(); ctx.arc(-fw / 2 + 18, 0, 6, 0, TAU); ctx.fill();
  }

  function drawThorax(h) {
    const r = h.r;
    const tx = h.T.key === 'press' ? -PRESS.h * 0.12 : 0;
    if (h.possessed) {
      const pulse = state.heartPulse;
      ctx.strokeStyle = `rgba(255,46,76,${0.4 + pulse * 0.45})`;
      ctx.lineWidth = 1.6;
      ctx.lineCap = 'round';
      ctx.beginPath();
      for (let i = 0; i < 6; i++) {
        const a = (i / 6) * TAU + 0.3;
        const len = r * (0.78 + 0.1 * Math.sin(state.realTime * 3 + i));
        ctx.moveTo(tx, 0);
        ctx.quadraticCurveTo(tx + Math.cos(a + 0.45) * len * 0.55, Math.sin(a + 0.45) * len * 0.55, tx + Math.cos(a) * len, Math.sin(a) * len);
      }
      ctx.stroke();
      const hr = r * 0.3 * (1 + pulse * 0.28);
      drawGlow(tx, 0, r * 1.5, COL.core, 0.55 + pulse * 0.35);
      ctx.fillStyle = COL.core;
      ctx.beginPath(); ctx.arc(tx, 0, hr, 0, TAU); ctx.fill();
      ctx.fillStyle = COL.coreLight;
      ctx.beginPath(); ctx.arc(tx - hr * 0.3, -hr * 0.3, hr * 0.35, 0, TAU); ctx.fill();
    } else if (canGraft(h)) {
      const pul = 0.6 + 0.4 * Math.sin(state.realTime * 8 + h.id);
      const color = h.T.fixture ? COL.amber : COL.cyan;
      drawGlow(tx, 0, r * 1.6, color, 0.45 + pul * 0.35);
      ctx.fillStyle = color;
      ctx.beginPath(); ctx.arc(tx, 0, r * 0.3, 0, TAU); ctx.fill();
      ctx.strokeStyle = 'rgba(0,0,0,0.55)';
      ctx.lineWidth = 1.5;
      ctx.beginPath();
      ctx.moveTo(tx - r * 0.25, -r * 0.1); ctx.lineTo(tx + r * 0.05, r * 0.05); ctx.lineTo(tx + r * 0.2, -r * 0.2);
      ctx.stroke();
    } else {
      ctx.fillStyle = '#1b1712';
      ctx.beginPath(); ctx.arc(tx, 0, r * 0.28, 0, TAU); ctx.fill();
      ctx.strokeStyle = 'rgba(200,155,84,0.55)';
      ctx.lineWidth = 1.5;
      ctx.beginPath();
      ctx.arc(tx, 0, r * 0.28, 0, TAU);
      ctx.moveTo(tx - r * 0.2, -r * 0.08); ctx.lineTo(tx + r * 0.2, -r * 0.08);
      ctx.moveTo(tx - r * 0.2, r * 0.08); ctx.lineTo(tx + r * 0.2, r * 0.08);
      ctx.stroke();
    }
  }

  function drawHostOverlay(h) {
    if (h.dead || h.spawnT > 0) return;
    const T = h.T;
    const p = state.player;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    if (h.team === 'enemy' && h.hp < h.maxHp - 0.5) {
      const w = Math.max(30, h.r * 2);
      const x = h.x - w / 2;
      const y = h.y - h.r - 16;
      ctx.fillStyle = 'rgba(0,0,0,0.65)';
      ctx.fillRect(x - 1, y - 1, w + 2, 6);
      ctx.fillStyle = h.breached ? COL.cyan : h.elite ? COL.gold : '#e8564a';
      ctx.fillRect(x, y, w * clamp(h.hp / h.maxHp, 0, 1), 4);
      if (!h.breached) {
        ctx.fillStyle = 'rgba(255,255,255,0.85)';
        ctx.fillRect(x + w * breachThreshold(h) - 0.75, y - 2, 1.5, 8);
      }
    }
    if (h.team === 'enemy' && canGraft(h)) {
      const bob = Math.sin(state.realTime * 6 + h.id) * 3;
      const y = h.y - h.r - (h.hp < h.maxHp ? 32 : 24) + bob;
      ctx.save();
      ctx.translate(h.x, y);
      ctx.rotate(Math.PI / 4);
      ctx.fillStyle = rgba(COL.cyan, 0.35);
      ctx.fillRect(-6, -6, 12, 12);
      ctx.strokeStyle = COL.cyan;
      ctx.lineWidth = 2.5;
      ctx.strokeRect(-6, -6, 12, 12);
      ctx.restore();
    }
    if (h.elite && h.team === 'enemy') {
      ctx.font = `800 10px ${FONT}`;
      ctx.fillStyle = COL.gold;
      ctx.fillText('★ ÉLITE', h.x, h.y + h.r + 14);
    }
    if (T.fixture && !h.possessed && !h.overload) {
      const d = dist(p.x, p.y, h.x, h.y);
      if (d < 480 || h.offline > 0 || p.state === 'exposed') {
        const ly = T.key === 'press' ? PRESS.y - PRESS.h / 2 - T.zoneD - 14 : h.y + h.r + 22;
        const txt = h.offline > 0 ? `${T.name} — HORS LIGNE ${Math.ceil(h.offline)} s` : `${T.name} — GREFFABLE`;
        ctx.font = `800 12px ${FONT}`;
        ctx.lineWidth = 3;
        ctx.strokeStyle = 'rgba(0,0,0,0.8)';
        ctx.strokeText(txt, h.x, ly);
        ctx.fillStyle = h.offline > 0 ? '#8d949c' : COL.amber;
        ctx.fillText(txt, h.x, ly);
      }
    }
    if (h.overload && h.overload.kind === 'fuse') {
      const k = clamp(1 - h.overload.t / h.overload.max, 0, 1);
      ctx.strokeStyle = rgba(COL.heat, 0.35 + 0.5 * k);
      ctx.lineWidth = 2 + 2 * k;
      ctx.beginPath(); ctx.arc(h.x, h.y, T.blastR, 0, TAU); ctx.stroke();
      ctx.fillStyle = rgba(COL.heat, 0.05 + 0.12 * k);
      ctx.fill();
    }
    if (h.possessed && T.organ && h.sync >= 1) {
      const y = h.y - h.r - 26 + Math.sin(state.realTime * 5) * 2;
      drawGlow(h.x, y, 22, COL.volt, 0.7);
      ctx.fillStyle = COL.volt;
      ctx.beginPath(); ctx.arc(h.x, y, 5, 0, TAU); ctx.fill();
    }
  }

  function drawZones() {
    for (const z of state.zones) {
      const k = z.t / z.max;
      drawGlow(z.x, z.y, z.r * 1.35, COL.heat, 0.35 * k + 0.08 * Math.sin(state.time * 20 + z.x));
      ctx.fillStyle = `rgba(255,90,20,${0.14 * k})`;
      ctx.beginPath(); ctx.arc(z.x, z.y, z.r, 0, TAU); ctx.fill();
      ctx.strokeStyle = `rgba(255,140,60,${0.4 * k})`;
      ctx.lineWidth = 2;
      ctx.stroke();
    }
  }
  function drawSpawnTelegraphs() {
    for (const s of state.spawns) {
      const k = clamp(1 - s.t / s.max, 0, 1);
      ctx.strokeStyle = `rgba(255,59,59,${0.45 + 0.4 * Math.sin(state.realTime * 20)})`;
      ctx.lineWidth = 3;
      ctx.beginPath(); ctx.arc(s.x, s.y, 30 + (1 - k) * 22, 0, TAU); ctx.stroke();
      ctx.fillStyle = `rgba(255,59,59,${0.12 + 0.15 * k})`;
      ctx.beginPath(); ctx.arc(s.x, s.y, 28 * k, 0, TAU); ctx.fill();
    }
  }
  function drawTelegraphs() {
    for (const h of state.hosts) {
      if (h.dead || h.team !== 'enemy' || h.spawnT > 0 || h.ai.mode !== 'windup') continue;
      const T = h.T;
      const prog = clamp(1 - h.ai.t / T.aiWindup, 0, 1);
      if (T.key === 'drill') {
        const R = h.r + T.aiReach + 14;
        ctx.fillStyle = `rgba(255,50,50,${0.1 + 0.25 * prog})`;
        ctx.beginPath(); ctx.moveTo(h.x, h.y); ctx.arc(h.x, h.y, R, h.angle - 0.6, h.angle + 0.6); ctx.closePath(); ctx.fill();
      } else if (T.key === 'bow') {
        const a = angleTo(h.x, h.y, h.ai.lockX, h.ai.lockY);
        const end = rayEnd(h.x, h.y, a, 760);
        ctx.strokeStyle = `rgba(255,40,40,${0.2 + 0.6 * prog})`;
        ctx.lineWidth = 1 + prog * 2;
        ctx.beginPath(); ctx.moveTo(h.x, h.y); ctx.lineTo(end.x, end.y); ctx.stroke();
      } else if (T.key === 'anvil') {
        const cx = h.x + Math.cos(h.angle) * (h.r + 38);
        const cy = h.y + Math.sin(h.angle) * (h.r + 38);
        ctx.fillStyle = `rgba(255,40,40,${0.08 + 0.2 * prog})`;
        ctx.beginPath(); ctx.arc(cx, cy, T.slamRadius, 0, TAU); ctx.fill();
        ctx.strokeStyle = `rgba(255,60,60,${0.5 + 0.4 * prog})`;
        ctx.lineWidth = 2;
        ctx.beginPath(); ctx.arc(cx, cy, T.slamRadius, 0, TAU); ctx.stroke();
        ctx.beginPath(); ctx.arc(cx, cy, T.slamRadius * prog, 0, TAU); ctx.stroke();
      } else if (T.key === 'flayer') {
        const len = T.aiDashSpeed * T.aiDashTime;
        ctx.save();
        ctx.translate(h.x, h.y);
        ctx.rotate(h.ai.lockA);
        ctx.fillStyle = `rgba(255,40,40,${0.08 + 0.22 * prog})`;
        ctx.fillRect(0, -h.r, len, h.r * 2);
        ctx.strokeStyle = `rgba(255,60,60,${0.4 + 0.5 * prog})`;
        ctx.lineWidth = 1.5;
        ctx.strokeRect(0, -h.r, len, h.r * 2);
        ctx.restore();
      }
    }
    const p = state.player;
    const ph = p.host;
    if (ph && !ph.dead && (p.state === 'grafted' || p.state === 'aiming')) {
      if (ph.T.key === 'press') {
        const T = ph.T;
        ctx.fillStyle = rgba(COL.core, ph.windup > 0 ? 0.3 : 0.1);
        ctx.fillRect(PRESS.x - T.zoneW / 2, PRESS.y - PRESS.h / 2 - T.zoneD, T.zoneW, T.zoneD);
      } else if (ph.T.key === 'anvil' && ph.windup > 0) {
        const cx = ph.x + Math.cos(ph.angle) * (ph.r + 45);
        const cy = ph.y + Math.sin(ph.angle) * (ph.r + 45);
        ctx.fillStyle = rgba(COL.heat, 0.18);
        ctx.beginPath(); ctx.arc(cx, cy, ph.T.slamRadiusPlayer, 0, TAU); ctx.fill();
      }
    }
  }

  function drawProjectiles() {
    ctx.lineCap = 'round';
    for (const pr of state.projectiles) {
      const a = Math.atan2(pr.vy, pr.vx);
      if (pr.kind === 'bolt') {
        const col = pr.team === 'player' ? '#ffe2a8' : '#ff6b5a';
        ctx.save();
        ctx.translate(pr.x, pr.y);
        ctx.rotate(a);
        ctx.strokeStyle = col;
        ctx.lineWidth = 3;
        ctx.beginPath(); ctx.moveTo(-16, 0); ctx.lineTo(6, 0); ctx.stroke();
        ctx.fillStyle = col;
        ctx.beginPath(); ctx.moveTo(10, 0); ctx.lineTo(3, -4); ctx.lineTo(3, 4); ctx.closePath(); ctx.fill();
        ctx.restore();
        drawGlow(pr.x, pr.y, 18, pr.team === 'player' ? COL.gold : COL.danger, 0.55);
      } else {
        const col = pr.kind === 'shard' ? '#ffb070' : '#ffd38a';
        ctx.strokeStyle = col;
        ctx.lineWidth = pr.kind === 'shard' ? 3 : 2.5;
        ctx.beginPath(); ctx.moveTo(pr.x - pr.vx * 0.014, pr.y - pr.vy * 0.014); ctx.lineTo(pr.x, pr.y); ctx.stroke();
        drawGlow(pr.x, pr.y, 12, pr.kind === 'shard' ? COL.heat : COL.amber, 0.5);
      }
    }
  }

  function drawPlayerCore() {
    const p = state.player;
    if (p.dead) return;
    const visible = p.state === 'exposed' || p.state === 'flight' || (p.state === 'aiming' && !p.host);
    if (!visible) return;
    const pulse = state.heartPulse;
    const r = CORE_R * (1 + pulse * 0.3);
    drawGlow(p.x, p.y, 46 + pulse * 20, COL.core, 0.85);
    ctx.save();
    ctx.translate(p.x, p.y);
    if (p.state === 'flight' && p.flight) {
      ctx.rotate(Math.atan2(p.flight.dy, p.flight.dx));
      ctx.scale(1.6, 0.75);
    } else {
      ctx.rotate(p.angle);
      ctx.strokeStyle = '#b3122e';
      ctx.lineWidth = 2;
      ctx.lineCap = 'round';
      for (let i = 0; i < 6; i++) {
        const side = i < 3 ? -1 : 1;
        const k = i % 3;
        const baseA = side * (0.9 + k * 0.6);
        const a1 = baseA + Math.sin(p.crawlPhase + i * 1.7) * 0.35;
        ctx.beginPath();
        ctx.moveTo(0, 0);
        ctx.quadraticCurveTo(Math.cos(baseA) * r * 1.2, Math.sin(baseA) * r * 1.2, Math.cos(a1) * r * 1.9, Math.sin(a1) * r * 1.9);
        ctx.stroke();
      }
    }
    ctx.fillStyle = COL.core;
    ctx.beginPath(); ctx.arc(0, 0, r, 0, TAU); ctx.fill();
    ctx.fillStyle = COL.coreLight;
    ctx.beginPath(); ctx.arc(-r * 0.3, -r * 0.3, r * 0.38, 0, TAU); ctx.fill();
    ctx.strokeStyle = '#5a0614';
    ctx.lineWidth = 1.5;
    ctx.beginPath(); ctx.arc(0, 0, r, 0, TAU); ctx.stroke();
    ctx.restore();
    if (p.invuln > 0 && Math.sin(state.realTime * 40) > 0) {
      ctx.strokeStyle = 'rgba(255,255,255,0.7)';
      ctx.lineWidth = 2;
      ctx.beginPath(); ctx.arc(p.x, p.y, 18, 0, TAU); ctx.stroke();
    }
  }

  function drawParticles() {
    const ps = state.particles;
    for (let i = 0; i < ps.length; i++) {
      const pt = ps[i];
      const k = pt.life / pt.max;
      if (pt.kind === 'smoke' || pt.kind === 'steam' || pt.kind === 'ghost') {
        const a = pt.kind === 'steam' ? 0.16 * k : pt.kind === 'ghost' ? 0.28 * k : 0.42 * k;
        ctx.fillStyle = `rgba(${pt.color},${a})`;
        ctx.beginPath();
        ctx.arc(pt.x, pt.y, pt.size * (pt.kind === 'ghost' ? 1 : 1.7 - k * 0.7), 0, TAU);
        ctx.fill();
      } else if (pt.kind === 'debris') {
        ctx.save();
        ctx.translate(pt.x, pt.y);
        ctx.rotate(pt.rot || 0);
        ctx.globalAlpha = Math.min(1, k * 2.5);
        ctx.fillStyle = pt.color;
        ctx.fillRect(-pt.size, -pt.size * 0.6, pt.size * 2, pt.size * 1.2);
        ctx.restore();
      } else if (pt.kind === 'drop') {
        ctx.globalAlpha = Math.min(1, k * 2);
        ctx.fillStyle = pt.color;
        ctx.beginPath(); ctx.arc(pt.x, pt.y, pt.size, 0, TAU); ctx.fill();
        ctx.globalAlpha = 1;
      }
    }
    ctx.globalCompositeOperation = 'lighter';
    ctx.lineCap = 'round';
    for (let i = 0; i < ps.length; i++) {
      const pt = ps[i];
      const k = pt.life / pt.max;
      if (pt.kind === 'spark') {
        ctx.globalAlpha = Math.min(1, k * 1.6);
        ctx.strokeStyle = pt.color;
        ctx.lineWidth = pt.size;
        ctx.beginPath(); ctx.moveTo(pt.x, pt.y); ctx.lineTo(pt.x - pt.vx * 0.03, pt.y - pt.vy * 0.03); ctx.stroke();
      } else if (pt.kind === 'ember' || pt.kind === 'frost') {
        ctx.globalAlpha = Math.min(1, k * 1.5);
        ctx.fillStyle = pt.color;
        ctx.fillRect(pt.x - pt.size / 2, pt.y - pt.size / 2, pt.size, pt.size);
      } else if (pt.kind === 'flare') {
        ctx.globalAlpha = Math.min(1, k * 1.2);
        const r = pt.size * (0.55 + 0.45 * k);
        ctx.drawImage(glowSprite(pt.color), pt.x - r, pt.y - r, r * 2, r * 2);
      }
    }
    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = 'source-over';
  }
  function drawRings() {
    for (const r of state.rings) {
      const k = clamp(r.t / r.max, 0, 1);
      ctx.strokeStyle = rgba(r.color, 1 - k);
      ctx.lineWidth = r.w * (1 - k * 0.6);
      ctx.beginPath(); ctx.arc(r.x, r.y, Math.max(0.1, lerp(r.r0, r.r1, 1 - Math.pow(1 - k, 3))), 0, TAU); ctx.stroke();
    }
  }
  function drawArcs() {
    ctx.globalCompositeOperation = 'lighter';
    for (const a of state.arcs) {
      ctx.strokeStyle = rgba(a.color, clamp(a.t / a.max, 0, 1));
      ctx.lineWidth = 2.5;
      ctx.beginPath();
      const n = 7;
      const nx = -(a.y2 - a.y1);
      const ny = a.x2 - a.x1;
      const l = Math.hypot(nx, ny) || 1;
      for (let i = 0; i <= n; i++) {
        const t = i / n;
        const j = i === 0 || i === n ? 0 : rand(-14, 14);
        const x = lerp(a.x1, a.x2, t) + (nx / l) * j;
        const y = lerp(a.y1, a.y2, t) + (ny / l) * j;
        if (i === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
      }
      ctx.stroke();
    }
    ctx.globalCompositeOperation = 'source-over';
  }
  function drawTexts() {
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    for (const tx of state.texts) {
      const k = tx.t / tx.max;
      const alpha = k < 0.15 ? k / 0.15 : 1 - Math.max(0, (k - 0.6) / 0.4);
      ctx.globalAlpha = clamp(alpha, 0, 1);
      const sc = 1 + Math.max(0, 0.15 - tx.t) * 3;
      ctx.font = `800 ${Math.round(tx.size * sc)}px ${FONT}`;
      ctx.lineWidth = 4;
      ctx.strokeStyle = 'rgba(0,0,0,0.75)';
      ctx.strokeText(tx.text, tx.x, tx.y);
      ctx.fillStyle = tx.color;
      ctx.fillText(tx.text, tx.x, tx.y);
    }
    ctx.globalAlpha = 1;
  }

  function drawAimUI() {
    const p = state.player;
    if (p.dead || p.state !== 'aiming') return;
    const host = p.host && !p.host.dead ? p.host : null;
    const ox = host ? host.x : p.x;
    const oy = host ? host.y : p.y;
    const range = flightRange();
    const t = state.realTime;
    ctx.save();
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.setLineDash([6, 10]);
    ctx.lineDashOffset = -t * 30;
    ctx.strokeStyle = 'rgba(255,46,76,0.35)';
    ctx.lineWidth = 2;
    ctx.beginPath(); ctx.arc(ox, oy, range, 0, TAU); ctx.stroke();
    if (host) {
      const T = host.T;
      const hs = overloadScale(host);
      ctx.setLineDash([4, 6]);
      ctx.strokeStyle = rgba(COL.heat, 0.7);
      ctx.beginPath(); ctx.arc(ox, oy, T.blastR, 0, TAU); ctx.stroke();
      ctx.fillStyle = rgba(COL.heat, 0.05 + 0.08 * (hs - 1));
      ctx.fill();
      ctx.setLineDash([]);
      ctx.font = `800 12px ${FONT}`;
      ctx.fillStyle = COL.amber;
      ctx.fillText(`BOMBE x${hs.toFixed(2)}`, ox, oy - T.blastR - 10);
      if (host.sync >= 1 && T.organ) {
        ctx.fillStyle = COL.volt;
        ctx.fillText(hasOrgan(T.organ) ? 'RECYCLAGE : PROCHAINE GREFFE À 100 %' : `+ ${ORGANS[T.organ].name}`, ox, oy - T.blastR - 26);
      }
    }
    const a = p.aimAngle;
    const tgt = p.aimTarget;
    const len = tgt ? dist(ox, oy, tgt.x, tgt.y) : range;
    ctx.setLineDash([12, 8]);
    ctx.lineDashOffset = -t * 90;
    ctx.strokeStyle = tgt ? rgba(COL.cyan, 0.95) : 'rgba(255,90,110,0.85)';
    ctx.lineWidth = 3;
    ctx.beginPath(); ctx.moveTo(ox, oy); ctx.lineTo(ox + Math.cos(a) * len, oy + Math.sin(a) * len); ctx.stroke();
    ctx.setLineDash([]);
    if (tgt) {
      const s = tgt.r + 14 + Math.sin(t * 10) * 3;
      ctx.save();
      ctx.translate(tgt.x, tgt.y);
      ctx.rotate(t * 2);
      ctx.strokeStyle = COL.cyan;
      ctx.lineWidth = 3;
      for (let i = 0; i < 4; i++) {
        ctx.rotate(Math.PI / 2);
        ctx.beginPath(); ctx.moveTo(s, -8); ctx.lineTo(s + 8, 0); ctx.lineTo(s, 8); ctx.stroke();
      }
      ctx.restore();
      ctx.font = `800 13px ${FONT}`;
      ctx.lineWidth = 4;
      ctx.strokeStyle = 'rgba(0,0,0,0.8)';
      const label = tgt.T.fixture ? 'GREFFE : ' + tgt.T.name : 'GREFFE : ' + tgt.T.name;
      ctx.strokeText(label, tgt.x, tgt.y - tgt.r - 30);
      ctx.fillStyle = COL.cyan;
      ctx.fillText(label, tgt.x, tgt.y - tgt.r - 30);
    } else {
      const ex = ox + Math.cos(a) * len;
      const ey = oy + Math.sin(a) * len;
      ctx.strokeStyle = 'rgba(255,90,110,0.9)';
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.moveTo(ex - 8, ey - 8); ctx.lineTo(ex + 8, ey + 8);
      ctx.moveTo(ex + 8, ey - 8); ctx.lineTo(ex - 8, ey + 8);
      ctx.stroke();
      ctx.font = `800 12px ${FONT}`;
      ctx.fillStyle = 'rgba(255,120,135,0.95)';
      ctx.fillText('CHUTE À NU', ex, ey - 16);
    }
    const maxT = host ? AIM_MAX_HOST : AIM_MAX_GROUND;
    const k = clamp(p.aimTimer / maxT, 0, 1);
    ctx.strokeStyle = 'rgba(255,255,255,0.85)';
    ctx.lineWidth = 3;
    ctx.beginPath(); ctx.arc(ox, oy, (host ? host.r : CORE_R) + 12, -Math.PI / 2, -Math.PI / 2 + TAU * k); ctx.stroke();
    ctx.restore();
  }

  function drawOffscreenIndicators() {
    const s = camScale * state.cam.zoom;
    const p = state.player;
    const exposed = p.state === 'exposed' || p.state === 'aiming';
    const m = 30;
    for (const h of state.hosts) {
      if (!canGraft(h)) continue;
      if (h.T.fixture && !exposed) continue;
      const sx = (h.x - state.cam.x) * s + screenW / 2;
      const sy = (h.y - state.cam.y) * s + screenH / 2;
      if (sx >= 0 && sx <= screenW && sy >= 0 && sy <= screenH) continue;
      const cx = clamp(sx, m, screenW - m);
      const cy = clamp(sy, m + 20, screenH - m - 40);
      const a = Math.atan2(sy - screenH / 2, sx - screenW / 2);
      ctx.save();
      ctx.translate(cx, cy);
      ctx.rotate(a);
      ctx.globalAlpha = 0.6 + 0.4 * Math.sin(state.realTime * 8);
      ctx.fillStyle = h.T.fixture ? COL.amber : COL.cyan;
      ctx.beginPath(); ctx.moveTo(13, 0); ctx.lineTo(-7, -9); ctx.lineTo(-2, 0); ctx.lineTo(-7, 9); ctx.closePath(); ctx.fill();
      ctx.restore();
    }
    ctx.globalAlpha = 1;
  }

  function drawAnnouncement() {
    const a = state.announce;
    if (!a) return;
    const alpha = clamp(Math.min(a.t / 0.25, (a.max - a.t) / 0.5), 0, 1);
    const y = Math.max(150, screenH * 0.22);
    const sc = 1 + Math.max(0, 0.25 - a.t) * 0.8;
    ctx.save();
    ctx.globalAlpha = alpha;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.font = `800 ${Math.round(34 * sc)}px ${FONT}`;
    ctx.lineWidth = 6;
    ctx.strokeStyle = 'rgba(0,0,0,0.75)';
    ctx.strokeText(a.title, screenW / 2, y);
    ctx.fillStyle = a.color;
    ctx.fillText(a.title, screenW / 2, y);
    if (a.sub) {
      ctx.font = `600 15px ${FONT}`;
      ctx.lineWidth = 4;
      ctx.strokeText(a.sub, screenW / 2, y + 32);
      ctx.fillStyle = '#e8e2d5';
      ctx.fillText(a.sub, screenW / 2, y + 32);
    }
    ctx.restore();
  }

  function drawScreenOverlays() {
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    const p = state.player;
    ctx.globalAlpha = 0.6;
    ctx.drawImage(vignetteSprite('#000000'), 0, 0, screenW, screenH);
    ctx.globalAlpha = 1;
    const bt = clamp((1 - state.timeScale) / (1 - AIM_TIMESCALE), 0, 1);
    if (bt > 0.01 && !state.over) {
      ctx.fillStyle = `rgba(8,40,48,${0.26 * bt})`;
      ctx.fillRect(0, 0, screenW, screenH);
      ctx.globalAlpha = 0.55 * bt;
      ctx.drawImage(vignetteSprite('#0b3a44'), 0, 0, screenW, screenH);
      ctx.globalAlpha = 0.5 * bt;
      ctx.fillStyle = getScanPattern();
      ctx.fillRect(0, 0, screenW, screenH);
      ctx.globalAlpha = bt;
      ctx.font = `800 13px ${FONT}`;
      ctx.textAlign = 'center';
      ctx.fillStyle = rgba(COL.cyan, 0.9);
      ctx.fillText('— BULLET-TIME : RELÂCHE POUR T\'ARRACHER —', screenW / 2, screenH - 112);
      ctx.globalAlpha = 1;
    }
    if (!p.dead && (p.state === 'exposed' || (p.state === 'aiming' && !p.host))) {
      const k = 0.3 + state.heartPulse * 0.35 + (1 - p.vital / VITAL_MAX) * 0.35;
      ctx.globalAlpha = clamp(k, 0, 1);
      ctx.drawImage(vignetteSprite('#ff1030'), 0, 0, screenW, screenH);
      ctx.globalAlpha = 1;
    }
    if (p.host && !p.host.dead && p.host.heat >= CRITICAL_HEAT) {
      ctx.globalAlpha = 0.28 + 0.18 * Math.sin(state.realTime * 12);
      ctx.drawImage(vignetteSprite('#ff6a00'), 0, 0, screenW, screenH);
      ctx.globalAlpha = 1;
    }
    if (state.flash > 0) {
      ctx.globalAlpha = Math.min(1, state.flash * 2.2);
      ctx.drawImage(vignetteSprite(state.flashColor), 0, 0, screenW, screenH);
      ctx.globalAlpha = 1;
    }
    drawOffscreenIndicators();
    drawAnnouncement();
    if (state.paused) {
      ctx.fillStyle = 'rgba(5,6,9,0.62)';
      ctx.fillRect(0, 0, screenW, screenH);
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.font = `800 42px ${FONT}`;
      ctx.fillStyle = COL.gold;
      ctx.fillText('PAUSE', screenW / 2, screenH / 2 - 14);
      ctx.font = `600 15px ${FONT}`;
      ctx.fillStyle = '#e8e2d5';
      ctx.fillText('P / Échap ou clic pour reprendre — R pour relancer une partie', screenW / 2, screenH / 2 + 26);
    }
  }

  function render() {
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = 'source-over';
    ctx.fillStyle = '#06070a';
    ctx.fillRect(0, 0, screenW, screenH);
    if (!state) return;
    const s = camScale * state.cam.zoom;
    const tr = state.trauma * state.trauma;
    const t = state.realTime;
    const shx = tr * 18 * (Math.sin(t * 53.1) * 0.6 + Math.sin(t * 97.3) * 0.4);
    const shy = tr * 18 * (Math.sin(t * 61.7 + 1.3) * 0.6 + Math.sin(t * 89.9 + 0.7) * 0.4);
    ctx.setTransform(dpr * s, 0, 0, dpr * s, dpr * (screenW / 2 - state.cam.x * s + shx), dpr * (screenH / 2 - state.cam.y * s + shy));
    ctx.drawImage(floorCanvas, 0, 0);
    drawZones();
    drawSpawnTelegraphs();
    drawTelegraphs();
    const sorted = state.hosts.slice().sort((a, b) => a.y - b.y);
    for (const h of sorted) drawHost(h);
    drawProjectiles();
    drawPlayerCore();
    drawParticles();
    drawRings();
    drawArcs();
    for (const h of sorted) drawHostOverlay(h);
    drawTexts();
    drawAimUI();
    drawScreenOverlays();
  }

  // ===========================================================================
  // 13. INTERFACE (HUD DOM)
  // ===========================================================================
  const uiCache = new Map();
  function setText(el, txt) {
    if (!el) return;
    if (uiCache.get(el) !== txt) { uiCache.set(el, txt); el.textContent = txt; }
  }
  function setWidth(el, pct) {
    if (!el) return;
    const v = clamp(pct, 0, 100).toFixed(1) + '%';
    if (el.dataset.w !== v) { el.dataset.w = v; el.style.width = v; }
  }
  function setClass(el, cls, on) {
    if (el && el.classList.contains(cls) !== on) el.classList.toggle(cls, on);
  }
  const BANNER_TYPES = ['info', 'ok', 'warn', 'danger', 'organ'];
  function setBannerType(type) {
    for (const t of BANNER_TYPES) setClass(ui.banner, t, t === type);
  }

  function computeBanner() {
    const p = state.player;
    if (state.over || p.dead) return null;
    const h = p.host && !p.host.dead ? p.host : null;
    if (p.state === 'exposed') return { type: 'danger', text: `CŒUR À NU ! BONDIS [ESPACE / CLIC DROIT] VERS UN HÔTE — ${Math.max(0, p.vital).toFixed(1)} s` };
    if (p.state === 'aiming') {
      return p.aimTarget
        ? { type: 'ok', text: "CIBLE VERROUILLÉE — RELÂCHE POUR T'ARRACHER ET TE GREFFER !" }
        : { type: 'warn', text: 'AUCUNE CIBLE DANS LA MIRE — TU RETOMBERAS À NU…' };
    }
    if (p.state === 'flight') return null;
    if (h && h.heat >= CRITICAL_HEAT) return { type: 'warn', text: 'SURCHAUFFE CRITIQUE — LE CHÂSSIS SE CONSUME : ARRACHE-TOI POUR LE FAIRE EXPLOSER !' };
    if (h && h.T.organ && h.sync >= 1) {
      const O = ORGANS[h.T.organ];
      const cur = state.organs[O.slot];
      if (!hasOrgan(h.T.organ)) {
        return { type: 'organ', text: `ORGANE MÛR : ${O.name} — ARRACHE-TOI POUR L'ASSIMILER` + (cur ? ` (REMPLACERA ${cur.name})` : '') };
      }
      if (!state.recycle) return { type: 'organ', text: 'ORGANE EN DOUBLE — ARRACHE-TOI POUR LE RECYCLER : TA PROCHAINE GREFFE SERA À 100 %' };
    }
    if (h && h.hp / h.maxHp < 0.3) return { type: 'warn', text: 'CHÂSSIS EN RUINE — CHANGE DE CORPS !' };
    if (state.grafts < 3 && state.hosts.some((e) => e.team === 'enemy' && canGraft(e))) {
      return { type: 'ok', text: 'THORAX FRACTURÉ — MAINTIENS [ESPACE / CLIC DROIT] POUR VISER, RELÂCHE POUR TE GREFFER' };
    }
    if (state.grafts === 0) return { type: 'info', text: "CLIC GAUCHE : ATTAQUE — FRACTURE LE THORAX D'UN AUTOMATE (LUEUR CYAN)" };
    return null;
  }

  function updateHUD() {
    if (!state) return;
    const p = state.player;
    const h = p.host && !p.host.dead && (p.state === 'grafted' || p.state === 'aiming') ? p.host : null;
    if (p.dead) {
      setText(ui.vesselName, 'SPÉCIMEN DÉTRUIT');
      setText(ui.hpLabel, 'FLUIDE VITAL DU CŒUR');
      setText(ui.hpText, '0 s');
      setWidth(ui.hpBar, 0);
    } else if (h) {
      setText(ui.vesselName, h.T.name + (h.elite ? ' ★' : ''));
      setText(ui.hpLabel, 'INTÉGRITÉ CHÂSSIS');
      setText(ui.hpText, `${Math.ceil(Math.max(0, h.hp))} / ${Math.round(h.maxHp)}`);
      setWidth(ui.hpBar, (h.hp / h.maxHp) * 100);
    } else {
      setText(ui.vesselName, p.state === 'flight' ? 'EN VOL — GREFFE BALISTIQUE' : 'CŒUR À NU (VULNÉRABLE !)');
      setText(ui.hpLabel, 'FLUIDE VITAL DU CŒUR');
      setText(ui.hpText, `${Math.max(0, p.vital).toFixed(1)} s`);
      setWidth(ui.hpBar, (p.vital / VITAL_MAX) * 100);
    }
    const heat = h ? h.heat : 0;
    setText(ui.heatText, `${Math.round(heat)}%`);
    setWidth(ui.heatBar, heat);
    let hint = '(+Dégâts / Explosion)';
    if (heat >= CRITICAL_HEAT) hint = '(CRITIQUE : ARRACHE-TOI !)';
    else if (heat > 0.5) hint = `(Dégâts x${(1 + (heat / 100) * 0.6).toFixed(2)} · Bombe x${(1 + (heat / 100) * 1.2).toFixed(2)})`;
    setText(ui.heatHint, hint);
    if (h && h.T.organ) {
      const owned = hasOrgan(h.T.organ);
      setText(ui.syncLabel, 'SYNCHRO : ' + ORGANS[h.T.organ].name + (owned ? ' (ACQUIS)' : ''));
      setText(ui.syncText, h.sync >= 1 ? (owned ? 'RECYCLABLE' : 'MÛR !') : `${Math.floor(h.sync * 100)}%`);
      setWidth(ui.syncBar, h.sync * 100);
    } else {
      setText(ui.syncLabel, "SYNCHRONISATION D'ORGANE");
      setText(ui.syncText, h ? 'AUCUN ORGANE' : '—');
      setWidth(ui.syncBar, 0);
    }
    setClass(ui.vesselCard, 'exposed', !h && !p.dead && p.state !== 'flight');
    setClass(ui.vesselCard, 'critical', heat >= CRITICAL_HEAT);
    setClass(ui.vesselCard, 'ripe', !!(h && h.T.organ && h.sync >= 1));
    // Rappel des commandes : s'efface après 25 s de jeu, revient en pause et à la mort.
    setClass(ui.controlsBar, 'faded', running && !state.paused && !state.over && state.realTime > 25);
    setText(ui.waveText, state.wave > 0 ? `STRATE 1 — VAGUE ${state.wave}` : 'STRATE 1 — LA FOSSE AUX REBUTS');
    setText(ui.scoreText, `CARCASSES : ${state.kills}`);
    const b = running ? computeBanner() : null;
    if (b) {
      setText(ui.banner, b.text);
      setBannerType(b.type);
      setClass(ui.banner, 'hidden', false);
    } else {
      setClass(ui.banner, 'hidden', true);
    }
  }

  function updateOrganUI(flashSlot) {
    ui.organSlots.forEach((el, i) => {
      const o = state.organs[i];
      const strong = el.querySelector('strong');
      const span = el.querySelector('span');
      setClass(el, 'active', !!o);
      setClass(el, 'empty', !o);
      // « VENTRICULE — VENTRICULE VOLTAÏQUE » serait redondant : on n'affiche alors que le nom de l'organe.
      const title = o ? (o.name.startsWith(SLOT_NAMES[i]) ? o.name : `${SLOT_NAMES[i]} — ${o.name}`) : SLOT_NAMES[i];
      if (strong) strong.textContent = `${i + 1}. ${title}`;
      if (span) span.textContent = o ? o.desc : SLOT_HINTS[i];
      if (i === flashSlot) {
        el.classList.remove('flash');
        void el.offsetWidth; // relance l'animation CSS
        el.classList.add('flash');
        setTimeout(() => el.classList.remove('flash'), 1300);
      }
    });
  }

  function showGameOver() {
    gameOverShown = true;
    state.newRecord = saveBest();
    setText(ui.goCause, state.deathCause);
    setText(ui.goWave, String(state.wave));
    setText(ui.goKills, String(state.kills));
    setText(ui.goGrafts, String(state.grafts));
    setText(ui.goOrgans, String(state.assimilated));
    let bestTxt = `Record : ${bestRecord.kills} carcasses (vague ${bestRecord.wave})`;
    if (state.newRecord) bestTxt = '★ NOUVEAU RECORD ! ★';
    else if (bestRecord.kills <= 0) bestTxt = 'Pas encore de record : détruis au moins un automate.';
    setText(ui.goBest, bestTxt);
    if (ui.gameOver) ui.gameOver.classList.remove('hidden');
  }

  function startGame() {
    Sfx.init();
    if (ui.overlay) ui.overlay.classList.add('hidden');
    if (ui.gameOver) ui.gameOver.classList.add('hidden');
    if (document.activeElement && document.activeElement.blur) document.activeElement.blur();
    newGame();
    running = true;
    updateHUD();
  }
  function togglePause() {
    if (!state || state.over) return;
    state.paused = !state.paused;
  }
  function toggleMute() {
    const m = Sfx.toggle();
    setText(ui.muteBadge, m ? 'Son : OFF' : 'Son : ON');
  }

  // ===========================================================================
  // 14. BOUCLE PRINCIPALE
  // ===========================================================================
  function update(rdt) {
    pollGamepad();
    if (!state || state.paused) return;
    const p = state.player;
    state.realTime += rdt;
    state.ripBuffer = Math.max(0, state.ripBuffer - rdt);
    let target = 1;
    if (state.over) target = 0.3;
    else if (p.state === 'aiming') target = AIM_TIMESCALE;
    state.timeScale = damp(state.timeScale, target, p.state === 'aiming' ? 22 : 12, rdt);
    if (Math.abs(state.timeScale - target) < 0.002) state.timeScale = target;
    let dt = rdt * state.timeScale;
    if (state.hitstop > 0) {
      state.hitstop -= rdt;
      dt = 0;
    }
    state.time += dt;

    updatePlayer(dt, rdt);
    for (let i = 0; i < state.hosts.length; i++) updateHost(state.hosts[i], dt);
    separateHosts();
    if (p.host && !p.host.dead) { p.x = p.host.x; p.y = p.host.y; }
    updateProjectiles(dt);
    updateSpawns(dt);
    updateZones(dt);
    updateEffects(dt);
    updateWaves(dt);
    updateHeartbeat(rdt);
    updateCamera(rdt);
    state.trauma = Math.max(0, state.trauma - rdt * 1.6);
    state.flash = Math.max(0, state.flash - rdt * 1.8);
    if (state.announce) {
      state.announce.t += rdt;
      if (state.announce.t > state.announce.max) state.announce = null;
    }
    state.hosts = state.hosts.filter((h) => !h.dead);
    if (state.over) {
      state.overTimer -= rdt;
      if (state.overTimer <= 0 && !gameOverShown) showGameOver();
    }
  }

  let lastFrame = 0;
  let debugFreeze = false; // gel de la simulation (tests automatisés uniquement)
  function frame(now) {
    requestAnimationFrame(frame);
    let rdt = (now - lastFrame) / 1000;
    lastFrame = now;
    if (!(rdt > 0)) rdt = 0;
    rdt = Math.min(rdt, 1 / 20);
    if (running && !debugFreeze) update(rdt);
    else pollGamepad();
    render();
    if (running) updateHUD();
  }

  // Accès de débogage (console du navigateur / tests automatisés)
  window.GREFFE_DEBUG = {
    get state() { return state; },
    get running() { return running; },
    start: startGame,
    step(rdt) { if (running) update(rdt); render(); updateHUD(); },
    worldToScreen(x, y) {
      const s = camScale * state.cam.zoom;
      return { x: (x - state.cam.x) * s + screenW / 2, y: (y - state.cam.y) * s + screenH / 2 };
    },
    canGraft,
    HOST_TYPES,
    ORGANS,
    freeze(on) { debugFreeze = !!on; },
    /** Fait apparaître un hôte (tests) : spawn('bow', x, y, { breached: true }). */
    spawn(type, x, y, opts = {}) { return createHost(type, x, y, opts); },
    /** Mesure le coût moyen (ms) de la simulation, du rendu et du HUD sur n images. */
    profile(n = 60) {
      const t = { update: 0, render: 0, hud: 0 };
      for (let i = 0; i < n; i++) {
        let a = performance.now();
        if (running) update(1 / 60);
        t.update += performance.now() - a;
        a = performance.now();
        render();
        t.render += performance.now() - a;
        a = performance.now();
        updateHUD();
        t.hud += performance.now() - a;
      }
      for (const k in t) t[k] = +(t[k] / n).toFixed(2);
      return t;
    },
  };

  function init() {
    resize();
    window.addEventListener('resize', resize);
    newGame(); // l'arène est visible derrière l'écran d'accueil
    updateHUD();
    if (ui.startBtn) ui.startBtn.addEventListener('click', startGame);
    if (ui.retryBtn) ui.retryBtn.addEventListener('click', startGame);
    requestAnimationFrame((t) => {
      lastFrame = t;
      frame(t);
    });
  }
  init();
})();
