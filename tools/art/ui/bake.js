// The page's pictures (web/src/skin/img), drawn in units of the approved mock-up: a screen 900 high, 1950 wide at most.
// Each entry gives a canvas and, where it matters, one size for a computer and one for a phone.
const W = 1950, H = 900, HOR = H - 190, CX = 350, CY = 338, R = 222;
const FOLDS = [['x', 360], ['x', 720], ['x', 1080], ['x', 1440], ['x', 1800], ['y', 450]];
const at = (dx) => FOLDS.map(([a, q]) => [a, a === 'x' ? q - dx : q]);

// The menu's inks. The light is a few candles; the sky is dead, with what still burns along the horizon.
const GRIM = {
  sky: '#1b110d', cloud: '#0d0a09', ember: '#4e170f', fire: '#6d2c14', far: '#29110c', near: '#0b0807', window: '#5e3a16', worn: [96, 82, 60],
  ink: '#0d0a08', dark: '#3b2a17', gold: '#7f6130', old: '#7d6a48', bone: '#c2ae84', edge: '#6f5d3e', wound: '#8a2c1c', blood: '#5e1a11', dry: '#34110c',
  light: 1.25, burn: 1, title: '#c9b68c', first: '#a8956c', frame: '#5a4a34',
};
const P = Object.fromEntries(Object.entries(GRIM).map(([k, v]) => [k, typeof v === 'string' ? hex(v) : v]));
const DARK = { worn: P.worn };

// The night, the ruins, the gallows and the ground under them.
function backdrop() {
  const n = noise('sky'), n2 = noise('sm');
  const [c, g] = pix(W, H, (x, y) => {
    const f = n2.f(x * .0021 + 2, y * .0062, 6), fall = step(HOR * .22, HOR * .92, y), dot = (Math.sin((x + y) * .63) * Math.sin((x - y) * .63) + 1) / 2;
    const burn = (.42 + n2.f(x * .0042 + 40, 3, 3)) * GRIM.burn, plume = n2.f(x * .011 + y * .003 + 80, y * .0036, 5);
    const v = fall * burn + (dot - .5) * .55 - step(.5, .62, plume) * .45;
    let col = v > .86 ? P.fire : v > .36 ? P.ember : P.sky;
    if (f > .52) col = mix3(col, P.cloud, step(.52, .57, f) * (.9 - .55 * fall));
    return mix3(col, P.cloud, step(H * .3, 0, y) * .6);
  });
  churches(g, W, HOR - 34, 'far2', 1.35, GRIM.far);
  gallows(g, 92, HOR + 40, 262, .8, GRIM.near, [[1, 92, 'noose', 46]]);
  churches(g, W, HOR + 34, 'near5', 1.12, GRIM.near, GRIM.window);
  gallows(g, 786, HOR + 60, 318, 1.12, GRIM.near, [[-1, 96, 'noose', 60], [1, 104, 'cage', 34]]);
  gallows(g, 1660, HOR + 60, 300, 1.05, GRIM.near, [[1, 98, 'noose', 52], [-1, 92, 'noose', 78]]);
  g.fillStyle = GRIM.near; g.fillRect(0, HOR + 36, W, H);
  age(g, W, H, { folds: FOLDS, ...DARK });
  return c;
}

// The heavy infantry before its halo, over the candles and the bones. Drawn 60 above the screen's top so the rays are whole.
async function hero(figure) {
  const w = 830, h = 960, [c, g] = can(w, h), r = rng('ossuary');
  g.translate(0, 60);
  g.fillStyle = `rgba(${P.ink},.78)`; g.beginPath(); g.arc(CX, CY, R * 1.04, 0, 7); g.fill();
  relic(g, CX, CY, R, P);
  const ring = []; for (let t = 0; t <= 6.4; t += .1) ring.push([CX + Math.cos(t) * R * 1.24, CY + Math.sin(t) * R * 1.24]);
  wire(g, ring, { w: 3.2, barb: 15, gap: 30, sag: 0, seed: 9 });
  const wide = 775, f = await lit(figure, wide, P, GRIM);
  g.drawImage(f, CX + wide * .03 - wide / 2, CY - wide * 4 / 3 * .15, wide, f.height / DPR);
  const glow = (x, y, s, a) => { const q = g.createRadialGradient(x, y, 2, x, y, s); q.addColorStop(0, `rgba(214,120,44,${a})`); q.addColorStop(1, 'rgba(120,40,16,0)'); g.fillStyle = q; g.fillRect(x - s, y - s, s * 2, s * 2); };
  const wax = { wax: GRIM.bone, shade: GRIM.old, flame: '#b06a22', core: '#e6cf98', ink: GRIM.ink };
  for (const [x, s] of [[690, 150], [60, 130]]) glow(x, 740, s, .3 * GRIM.light);
  for (let x = 20; x < w - 40; x += 74) bone(g, x + r() * 14, H - 78 + r() * 12, 92 + r() * 16, (r() - .5) * 1.3, r() * .3 - .05, (r() - .5) * .5, P, .85);
  for (const [x, a, b] of [[36, 32, 74], [628, 32, 66], [694, 42, 118], [752, 30, 52]]) candle(g, x, H - 88, a, b, wax);
  for (let x = -6; x < w - 24; x += 88) bone(g, x + r() * 12, H - 34 + r() * 8, 112 + r() * 18, (r() - .5) * 1.5, r() * .25 - .05, (r() - .5) * .4, P, 1.25);
  const q = g.createLinearGradient(0, H - 70, 0, H); q.addColorStop(0, `rgba(${P.ink},0)`); q.addColorStop(1, `rgba(${P.ink},.8)`); g.globalCompositeOperation = 'source-atop'; g.fillStyle = q; g.fillRect(0, H - 70, w, 70);
  g.globalCompositeOperation = 'source-over';
  age(g, w, h, { folds: [...at(0).filter(([a, q]) => a === 'x' && q < w), ['y', 510]], ...DARK });
  return c;
}

// The name of the game, as wide as the screen it is for leaves room: old bone, blackened from below and cracked.
async function title(w, fs) {
  const h = fs * .86, [c, g] = can(w, h), [t, k2] = can(w, h);
  g.font = k2.font = `${fs}px Pi`;
  const m = g.measureText('Trenches'), k = (w - 14) / (m.actualBoundingBoxRight + m.actualBoundingBoxLeft);
  const put = (g, q, col) => { g.save(); g.translate(2 + q, 4 + m.actualBoundingBoxAscent + q); g.scale(k, 1); g.fillStyle = col; g.fillText('Trenches', m.actualBoundingBoxLeft, 0); g.restore(); };
  for (let q = 1; q < 10; q++) put(g, q, GRIM.ink);
  put(k2, 0, GRIM.title);
  const d = k2.getImageData(0, 0, t.width, t.height), D = d.data, n = noise('name');
  for (let i = 0; i < D.length; i += 4) if (D[i + 3]) {
    const x = (i / 4 % t.width) / DPR, y = (i / 4 / t.width | 0) / DPR, f = n.f(x * .014, y * .014, 5), s = n(x * .55, y * .55);
    const crack = Math.abs(n.f(x * .017 + 30, y * .017, 4) - .5) < .0045, soot = cl(step(h * .45, h * 1.05, y + (f - .5) * 150) * .8 + step(.52, .7, f) * .45);
    let col = mix3(P.title, soot > .5 ? P.blood : P.old, soot * .75);
    if (crack || s * .55 + f * .45 > .7) col = mix3(col, P.ink, .8);
    D[i] = col[0]; D[i + 1] = col[1]; D[i + 2] = col[2];
  }
  k2.putImageData(d, 0, 0); g.drawImage(t, 0, 0, w, h);
  return c;
}

function strand() {
  const [c, g] = can(W, 96);
  wire(g, [[-10, 38], [650, 62], [1450, 24], [W + 10, 50]], { w: 3, barb: 13, gap: 34, sag: .01, seed: 4 });
  return c;
}

// The torn paper round the poster: only its edges are used.
function frame() {
  const w = 1000, h = 700, p = paper(w + 40, h + 40, { seed: 'mg', tone: GRIM.frame, dark: GRIM.ink, grime: .8, vig: 60 }), g = p.getContext('2d');
  g.globalCompositeOperation = 'destination-out';
  g.drawImage(ink(w - 24, h - 24, { seed: 'win', amp: 3, miss: 0 }), 32, 32, w - 24, h - 24);
  const [c, k] = can(w, h); k.drawImage(p, -20, -20, w + 40, h + 40);
  return c;
}

function crest(colour) {
  const w = 92, h = 108, [m, g] = can(w, h);
  const f = (q, c) => { g.fillStyle = c; g.beginPath(); shield(g, 2 + q, 1 + q, w - 4 - 2 * q, h - 3 - q * 2.3); g.fill(); };
  f(0, '#17110d'); f(w * .05, '#ddcda6'); f(w * .085, colour);
  g.globalCompositeOperation = 'destination-out'; g.globalAlpha = .8;
  const k = noise('sh' + colour);
  for (let i = 0; i < w * h * .05; i++) g.fillRect(k(i * .7, 3) * w * 1.4 - w * .2, k(i * .7, 9) * h * 1.4 - h * .2, .8, .8);
  return m;
}

// The arched window a unit's portrait stands in: a dried-blood sky, a halo, churches.
function niche() {
  const w = 150, h = 198, cx = w * .5, cy = h * .3;
  const [c, g] = pix(w, h, (x, y) => { const dot = (Math.sin((x + y) * 1.3) * Math.sin((x - y) * 1.3) + 1) / 2, v = step(h * .75, h * .1, Math.hypot(x - cx, y - cy)) + (dot - .5) * .7; return v > .5 ? P.blood : mix3(P.blood, INK, .75); });
  halo(g, cx, cy, w * .31, { ink: '#9a783e', rays: 36, long: 1.7, short: 1.36 });
  churches(g, w, h * .86, 'pp', .5, '#17110d');
  return c;
}

const BAKE = {
  'backdrop': [1.35, .8, () => backdrop()], 'hero': [1.35, .8, (f) => hero(f)],
  'first': [2, 0, () => ink(320, 56, { seed: 't1', ink: GRIM.first })],
  'title-wide': [2, 1, () => title(700, 372)], 'title-long': [1.4, 1, () => title(1040, 380)],
  'strand': [1.35, 0, strand], 'frame': [1.35, 0, frame],
  'ink': [2, 0, () => ink(320, 56, { seed: 'n2' })], 'bone': [2, 0, () => ink(320, 56, { seed: 't1', ink: '#ddcda6' })], 'red': [2, 0, () => ink(320, 56, { seed: 'n3', ink: '#7a2015' })],
  'slab': [1.5, 0, () => ink(640, 520, { seed: 'side', miss: .35 })],
  'tag-one': [2, 0, () => ink(60, 24, { seed: 'A1', ink: '#2a4a75', amp: 1, miss: .4 })], 'tag-two': [2, 0, () => ink(60, 24, { seed: 'B2', ink: '#94281a', amp: 1, miss: .4 })],
  'paper': [1.5, 0, () => paper(640, 480, { seed: 'cc', tone: '#b8a57b', dark: '#4a3420', edge: '#a8956c', torn: 'trbl', amp: 3, grime: .6, folds: [['y', .5]] })],
  'crest-one': [2, 0, () => crest('#2a4a75')], 'crest-two': [2, 0, () => crest('#94281a')], 'niche': [2, 0, niche],
};
// The backdrop is all grain: it is packed harder than the rest.
window.bake = async (name, phone, figure) => {
  DPR = BAKE[name][phone ? 1 : 0];
  const c = await BAKE[name][2](figure);
  return c.toDataURL('image/webp', name === 'backdrop' ? .5 : .78);
};
