// The page's pictures (web/src/skin/img), drawn in units of the approved mock-up: a screen 900 high, 1950 wide at most.
// Each entry gives a canvas and, where it matters, one size for a computer and one for a phone.
const W = 1950, H = 900, HOR = H - 190, CX = 350, CY = 338, R = 222;
const FOLDS = [['x', 360], ['x', 720], ['x', 1080], ['x', 1440], ['x', 1800], ['y', 450]];
const at = (dx) => FOLDS.map(([a, q]) => [a, a === 'x' ? q - dx : q]);

// The night, the churches and the ground under them; the glow is where the halo stands.
function backdrop() {
  const n = noise('sky'), n2 = noise('sm'), DK = hex('#2a0f0b');
  const [c, g] = pix(W, H, (x, y) => {
    const f = n2.f(x * .0038 + 2, y * .0068, 6), d = Math.hypot(x - CX, (y - CY) * 1.02), gl = step(620, 120, d + (n(x * .3, y * .3) - .5) * 40);
    const dot = (Math.sin((x + y) * .63) * Math.sin((x - y) * .63) + 1) / 2, fall = step(0, HOR, y);
    const v = fall * .55 + gl * .65 + (dot - .5) * .7;
    let col = v > .95 ? OCH : v > .42 ? RED : DK;
    if (f > .565 - .06 * fall) col = v > .95 ? RED : mix3(col, INK, .8);
    return col;
  });
  churches(g, W, HOR - 34, 'far2', 1.35, '#4a160f');
  churches(g, W, HOR + 34, 'near5', 1.12, '#17110d', '#b4843c');
  g.fillStyle = '#17110d'; g.fillRect(0, HOR + 36, W, H);
  age(g, W, H, { folds: FOLDS });
  return c;
}

// The heavy infantry before its halo, with the candles. Drawn 60 above the screen's top so the rays are whole.
async function hero(figure) {
  const w = 830, h = 960, [c, g] = can(w, h);
  g.translate(0, 60);
  halo(g, CX, CY, R, { ink: '#d9b765', rays: 56, long: 1.75, short: 1.38 });
  g.fillStyle = 'rgba(23,17,13,.55)'; g.beginPath(); g.arc(CX, CY, R * .92, 0, 7); g.fill();
  const ring = []; for (let t = 0; t <= 6.4; t += .1) ring.push([CX + Math.cos(t) * R * 1.2, CY + Math.sin(t) * R * 1.2]);
  wire(g, ring, { w: 3.2, barb: 15, gap: 30, sag: 0, seed: 9 });
  const wide = 775, f = await cut(figure, wide, { mid: hex('#a5793a'), lo: .5, hi: .9, dot: 7, key: 4 });
  g.drawImage(f, CX + wide * .03 - wide / 2, CY - wide * 4 / 3 * .15, wide, f.height / DPR);
  for (const [x, a, b] of [[48, 42, 88], [640, 42, 80], [690, 54, 132], [742, 38, 66]]) candle(g, x, H - 14, a * .8, b, { wax: '#ddcda6', shade: '#a5793a', flame: '#b4843c', core: '#ddcda6' });
  age(g, w, h, { folds: [...at(0).filter(([a, q]) => a === 'x' && q < w), ['y', 510]] });
  return c;
}

// The name of the game, as wide as the screen it is for leaves room.
async function title(w, fs) {
  const h = fs * .86, [c, g] = can(w, h);
  g.font = `${fs}px Pi`;
  const m = g.measureText('Trenches'), k = (w - 14) / (m.actualBoundingBoxRight + m.actualBoundingBoxLeft);
  const put = (q, col) => { g.save(); g.translate(2 + q, 4 + m.actualBoundingBoxAscent + q); g.scale(k, 1); g.fillStyle = col; g.fillText('Trenches', m.actualBoundingBoxLeft, 0); g.restore(); };
  for (let q = 1; q < 10; q++) put(q, '#17110d');
  put(0, '#ddcda6');
  age(g, w, h, {});
  return c;
}

function strand() {
  const [c, g] = can(W, 96);
  wire(g, [[-10, 38], [650, 62], [1450, 24], [W + 10, 50]], { w: 3, barb: 13, gap: 34, sag: .01, seed: 4 });
  return c;
}

// The torn paper round the poster: only its edges are used.
function frame() {
  const w = 1000, h = 700, p = paper(w + 40, h + 40, { seed: 'mg', tone: '#c4b083', grime: .45, vig: 60 }), g = p.getContext('2d');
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

// The arched window a unit's portrait stands in: a red sky, a halo, churches.
function niche() {
  const w = 150, h = 198, cx = w * .5, cy = h * .3;
  const [c, g] = pix(w, h, (x, y) => { const dot = (Math.sin((x + y) * 1.3) * Math.sin((x - y) * 1.3) + 1) / 2, v = step(h * .75, h * .1, Math.hypot(x - cx, y - cy)) + (dot - .5) * .7; return v > .5 ? RED : mix3(RED, INK, .7); });
  halo(g, cx, cy, w * .31, { ink: '#d9b765', rays: 36, long: 1.7, short: 1.36 });
  churches(g, w, h * .86, 'pp', .5, '#17110d');
  return c;
}

const BAKE = {
  'backdrop': [1.35, .8, () => backdrop()], 'hero': [1.35, .8, (f) => hero(f)],
  'title-wide': [2, 1, () => title(700, 372)], 'title-long': [1.4, 1, () => title(1040, 380)],
  'strand': [1.35, 0, strand], 'frame': [1.35, 0, frame],
  'ink': [2, 0, () => ink(320, 56, { seed: 'n2' })], 'bone': [2, 0, () => ink(320, 56, { seed: 't1', ink: '#ddcda6' })], 'red': [2, 0, () => ink(320, 56, { seed: 'n3', ink: '#94281a' })],
  'slab': [1.5, 0, () => ink(640, 520, { seed: 'side', miss: .35 })],
  'tag-one': [2, 0, () => ink(60, 24, { seed: 'A1', ink: '#2a4a75', amp: 1, miss: .4 })], 'tag-two': [2, 0, () => ink(60, 24, { seed: 'B2', ink: '#94281a', amp: 1, miss: .4 })],
  'paper': [1.5, 0, () => paper(640, 480, { seed: 'cc', tone: '#cfbc8f', torn: 'trbl', amp: 3, grime: .35, folds: [['y', .5]] })],
  'crest-one': [2, 0, () => crest('#2a4a75')], 'crest-two': [2, 0, () => crest('#94281a')], 'niche': [2, 0, niche],
};
// The backdrop is all grain: it is packed harder than the rest.
window.bake = async (name, phone, figure) => {
  DPR = BAKE[name][phone ? 1 : 0];
  const c = await BAKE[name][2](figure);
  return c.toDataURL('image/webp', name === 'backdrop' ? .5 : .78);
};
