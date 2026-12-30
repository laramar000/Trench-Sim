// The dead and what stands over them: bones, gallows and a tarnished halo, all drawn in code.
// A skull (no jaw, as an ossuary keeps them) as a solid, seen from a turn and a nod, lit from low on the left.
// Gives its tones, 0 to 1, and -1 where there is nothing.
function skull(N, yaw, nod) {
  const n = noise('bone'), el = (x, y, z, a, b, c) => { const k = Math.hypot(x / a, y / b, z / c); return (k - 1) * Math.min(a, b, c); };
  const join = (a, b, k) => { const h = cl(.5 + .5 * (b - a) / k); return mix(b, a, h) - k * h * (1 - h); }, less = (a, b, k) => -join(-a, b, k);
  const at = (X, y, z) => {
    const x = Math.abs(X);
    let d = el(x, y - .26, z + .16, .7, .66, .86);
    d = join(d, el(x, y + .24, z - .24, .42, .56, .42), .16);
    d = join(d, el(x - .24, y - .13, z - .6, .23, .075, .12), .07);
    d = join(d, el(x - .43, y + .16, z - .36, .17, .085, .27), .07);
    d = join(d, el(x, y + .56, z - .42, .27, .17, .27), .09);
    d = less(d, el(x - .72, y + .02, z - .28, .17, .3, .3), .09);
    d = less(d, el(x - .235, y + .045, z - .72, .165, .145, .3), .035);
    d = less(d, el(x - .045, y + .3 - x * .5, z - .74, .062, .125, .22), .02);
    d = less(d, el(x - .36, y + .42, z - .62, .11, .1, .1), .06);
    for (let i = 0; i < 5; i++) { const a = .1 + i * .235; d = join(d, el(x - Math.sin(a) * .25, y + .735, z - .4 - Math.cos(a) * .26, .036, .09, .04), .012); }
    return d;
  };
  const [cy, sy, cp, sp] = [Math.cos(yaw), Math.sin(yaw), Math.cos(nod), Math.sin(nod)];
  const turn = (x, y, z) => { const Y = y * cp - z * sp, Z = y * sp + z * cp; return [x * cy - Z * sy, Y, x * sy + Z * cy]; };
  const L = turn(-.62, -.62, .48), out = new Float32Array(N * N).fill(-1);
  for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) {
    const u = (i + .5) / N * 2.2 - 1.1, v = 1.02 - (j + .5) / N * 2.2 + .06, o = turn(u, v, 1.6), f = turn(0, 0, -1);
    let t = 0, d = 1;
    for (let k = 0; k < 60 && t < 3.2; k++) { d = at(o[0] + f[0] * t, o[1] + f[1] * t, o[2] + f[2] * t); if (d < .004) break; t += d * .8; }
    if (d > .02) continue;
    const p = [0, 1, 2].map((q) => o[q] + f[q] * t), e = .012, g = [at(p[0] + e, p[1], p[2]) - at(p[0] - e, p[1], p[2]), at(p[0], p[1] + e, p[2]) - at(p[0], p[1] - e, p[2]), at(p[0], p[1], p[2] + e) - at(p[0], p[1], p[2] - e)], l = Math.hypot(...g) || 1;
    let shade = 1; for (let s = .05; s < .7; s += .06) shade = Math.min(shade, cl(.5 + 9 * at(p[0] + L[0] * s, p[1] + L[1] * s, p[2] + L[2] * s) / s));
    const open = cl(at(p[0] + g[0] / l * .16, p[1] + g[1] / l * .16, p[2] + g[2] / l * .16) / .16);
    const lit = Math.max(0, (g[0] * L[0] + g[1] * L[1] + g[2] * L[2]) / l) * shade, crack = Math.abs(n.f(p[0] * 3 + 9, p[1] * 3 + p[2] * 2, 3) - .5) < .012 ? .5 : 1;
    out[j * N + i] = (lit * .92 + .1) * (.35 + .65 * open) * crack * (.82 + .3 * n.f(p[0] * 5, p[1] * 5, 3));
  }
  return out;
}
const heads = new Map();
// Prints a skull `size` across, in flat inks; turned on the page by `lean`.
function bone(g, x, y, size, yaw, nod, lean, p, dim = 1) {
  const N = Math.round(size * DPR), key = [N, yaw, nod, dim].join();
  let c = heads.get(key);
  if (!c) {
    const T = skull(N, yaw, nod), solid = (i, j) => i >= 0 && j >= 0 && i < N && j < N && T[j * N + i] >= 0;
    c = document.createElement('canvas'); c.width = c.height = N;
    const k = c.getContext('2d'), d = k.createImageData(N, N), dot = 2.1 * DPR;
    for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) {
      if (!solid(i, j)) continue;
      const h = (Math.sin((i + j) / dot * 2.2) * Math.sin((i - j) / dot * 2.2) + 1) / 2, t = T[j * N + i] * dim + (h - .5) * .26;
      d.data.set([...(t > .62 ? p.bone : t > .4 ? p.old : t > .2 ? p.dark : p.ink), 255], (j * N + i) * 4);
    }
    k.putImageData(d, 0, 0); heads.set(key, c);
  }
  g.save(); g.translate(x, y); g.rotate(lean); g.drawImage(c, -size / 2, -size / 2, size, size); g.restore();
}

// A figure's hard-lit render in the same inks: what the light misses is lost in the dark but for a thin edge.
async function lit(src, w, p, o) {
  const im = await load(src), c = document.createElement('canvas'), W = c.width = Math.round(w * DPR), H = c.height = Math.round(W * im.height / im.width);
  const g = c.getContext('2d', { willReadFrequently: true }); g.drawImage(im, 0, 0, W, H);
  const d = g.getImageData(0, 0, W, H), D = d.data, A = new Uint8Array(W * H), n = noise('rust'), dot = 5.2 * DPR / 2, ring = [];
  for (let i = 0; i < W * H; i++) A[i] = D[i * 4 + 3] > 110 ? 1 : 0;
  for (let t = 0; t < 6.28; t += .4) ring.push([Math.round(Math.cos(t) * 2.4 * DPR), Math.round(Math.sin(t) * 2.4 * DPR)]);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const i = y * W + x, q = i * 4; let col = null;
    if (A[i]) {
      const X = x / DPR, Y = y / DPR, red = D[q] > D[q + 1] * 1.7 && D[q] > 26, h = (Math.sin((x + y) * 2.2 / dot) * Math.sin((x - y) * 2.2 / dot) + 1) / 2;
      const l = (D[q] * .35 + D[q + 1] * .5 + D[q + 2] * .15) / 255 * (red ? 1.7 : 1), soot = n.f(X * .012, Y * .02, 4), t = l * o.light * (1.35 - soot * .75) + (h - .5) * .2;
      col = t > .66 ? (red ? p.wound : p.bone) : t > .4 ? (red ? p.blood : p.gold) : t > .23 ? (red ? p.dry : p.dark) : p.ink;
    } else if (ring.some(([a, b]) => x + a >= 0 && y + b >= 0 && x + a < W && y + b < H && A[(y + b) * W + x + a])) col = p.edge;
    if (col) { D[q] = col[0]; D[q + 1] = col[1]; D[q + 2] = col[2]; D[q + 3] = 255; } else D[q + 3] = 0;
  }
  g.putImageData(d, 0, 0); return c;
}

function rope(g, x, y, len, s) { g.lineWidth = 2.6 * s; g.beginPath(); g.moveTo(x, y); g.lineTo(x, y + len); g.stroke(); }
function noose(g, x, y, len, s) { rope(g, x, y, len, s); g.fillRect(x - 3.4 * s, y + len - 2 * s, 6.8 * s, 15 * s); g.lineWidth = 2.8 * s; g.beginPath(); g.ellipse(x, y + len + 26 * s, 9.5 * s, 14 * s, 0, 0, 7); g.stroke(); }
// An iron cage for the dead, with one in it.
function gibbet(g, x, y, len, s) {
  rope(g, x, y, len, s); const t = y + len, h = 92 * s, w = 21 * s;
  g.lineWidth = 2 * s; for (const k of [-1, -.5, 0, .5, 1]) { g.beginPath(); g.moveTo(x, t); g.bezierCurveTo(x + k * w * 1.25, t + h * .12, x + k * w * 1.25, t + h * .8, x + k * w * .45, t + h); g.stroke(); }
  for (const q of [.24, .55, .84]) { g.beginPath(); g.ellipse(x, t + h * q, w * (q > .8 ? .86 : 1), 3.4 * s, 0, 0, 7); g.stroke(); }
  g.beginPath(); g.ellipse(x + 4 * s, t + h * .3, 7.5 * s, 9 * s, .5, 0, 7); g.fill();
  g.beginPath(); g.moveTo(x - 10 * s, t + h * .44); g.quadraticCurveTo(x, t + h * .34, x + 11 * s, t + h * .44); g.lineTo(x + 7 * s, t + h * .72); g.lineTo(x + 8 * s, t + h * .98); g.lineTo(x - 7 * s, t + h * .98); g.lineTo(x - 6 * s, t + h * .72); g.fill();
}
function crow(g, x, y, s, q) { g.save(); g.translate(x, y); g.scale(q * s, s); g.beginPath(); g.moveTo(-17, 5); g.lineTo(-5, -7); g.quadraticCurveTo(1, -14, 5, -15); g.quadraticCurveTo(11, -17, 12, -12); g.lineTo(18, -10); g.lineTo(11, -8.5); g.quadraticCurveTo(10, 0, 1, 1); g.lineTo(-2, 4); g.lineTo(-8, 1.5); g.fill(); g.restore(); }
// Gallows standing on (x, y): a post, an arm each way asked for, what hangs from them.
function gallows(g, x, y, h, s, col, arms) {
  g.save(); g.fillStyle = g.strokeStyle = col; const top = y - h;
  g.save(); g.translate(x, y); g.rotate(-.018); g.fillRect(-6 * s, -h - 14 * s, 12 * s, h + 40); g.restore();
  for (const [dir, long, kind, len] of arms) {
    const a = x + dir * long;
    g.beginPath(); g.moveTo(x - dir * 24 * s, top - 6 * s); g.lineTo(a, top - 10 * s); g.lineTo(a, top + 1 * s); g.lineTo(x - dir * 24 * s, top + 5 * s); g.fill();
    g.lineWidth = 7 * s; g.beginPath(); g.moveTo(x, top + 58 * s); g.lineTo(x + dir * 56 * s, top); g.stroke();
    (kind === 'cage' ? gibbet : noose)(g, a - dir * 14 * s, top - 4 * s, len, s);
    crow(g, x + dir * long * .55, top - 13 * s, s * .95, dir);
  }
  g.restore();
}

// The halo as an old reliquary keeps it: rays snapped or gone, the metal eaten, a crown of skulls set in the ring.
function relic(g, x, y, r, p) {
  const [c, k] = can(r * 4, r * 4), rnd = rng('relic'), M = r * 2, n = noise('patina');
  k.translate(M, M); k.fillStyle = k.strokeStyle = '#fff';
  for (let i = 0; i < 56; i++) {
    const long = i % 2 ? 1.38 : 1.75, b = r * (i % 2 ? .02 : .042), fate = rnd(); if (fate < .1) continue;
    k.save(); k.rotate(i / 56 * Math.PI * 2); k.beginPath();
    if (fate < .3) { const q = 1.12 + (long - 1.12) * (.25 + rnd() * .4), z = b * (long - q) / (long - 1.09); k.moveTo(-b, -r * 1.09); k.lineTo(-z, -r * q); k.lineTo(z * .3, -r * (q - .05)); k.lineTo(z, -r * (q + .03)); k.lineTo(b, -r * 1.09); }
    else { k.moveTo(-b, -r * 1.09); k.lineTo(0, -r * long); k.lineTo(b, -r * 1.09); }
    k.fill(); k.restore();
  }
  k.lineWidth = r * .055; k.beginPath(); k.arc(0, 0, r * 1.07, 0, 7); k.stroke();
  k.lineWidth = r * .03; k.beginPath(); k.arc(0, 0, r * .8, 0, 7); k.stroke();
  const d = k.getImageData(0, 0, c.width, c.height), D = d.data;
  for (let i = 0; i < D.length; i += 4) if (D[i + 3]) {
    const X = (i / 4 % c.width) / DPR, Y = (i / 4 / c.width | 0) / DPR, f = n.f(X * .028, Y * .028, 5), s = n(X * .7, Y * .7);
    const col = f > .6 ? p.ink : f > .5 || s > .82 ? p.dark : f < .33 && s < .5 ? p.old : p.gold;
    D[i] = col[0]; D[i + 1] = col[1]; D[i + 2] = col[2]; if (f * .6 + s * .4 > .7) D[i + 3] = 0;
  }
  k.putImageData(d, 0, 0); g.drawImage(c, x - M, y - M, M * 2, M * 2);
  for (let i = 0; i < 18; i++) { const a = i / 18 * Math.PI * 2; bone(g, x + Math.sin(a) * r * .94, y - Math.cos(a) * r * .94, r * .235, 0, .05, a, p, .82); }
}
