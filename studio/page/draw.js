// Draws a fight: ground, player, monsters and shots, all drawn here with plain shapes.
{
const P = 8; // pixels a tile in the ground picture
const noise = (x, y) => { let n = Math.imul(x, 374761393) + Math.imul(y, 668265263); n = Math.imul(n ^ n >>> 13, 1274126177); return ((n ^ n >>> 16) >>> 0) / 4294967296 };
self.Ground = m => {
  const c = document.createElement('canvas'); c.width = m.w * P; c.height = m.h * P; const g = c.getContext('2d'); let hell = 0;
  for (const t of m.tiles) if (t & 64) hell++; const deep = m.y0 > 900 || hell > 20;
  for (let y = 0; y < m.h; y++) for (let x = 0; x < m.w; x++) {
    const t = m.tiles[y * m.w + x], s = t & 15, wet = t >> 8, X = x * P, Y = y * P, n = noise(x + m.x0, y + m.y0);
    if (wet && s !== 1) { const h = Math.max(1, wet / 255 * P); g.fillStyle = t & 32 ? (n > .5 ? '#ff7b2b' : '#ff9238') : '#2f6fc9b0'; g.fillRect(X, Y + P - h, P, h); const up = y && m.tiles[(y - 1) * m.w + x]; if (!(up >> 8) && (up & 15) !== 1) { g.fillStyle = t & 32 ? '#ffe08a' : '#a8d4ff'; g.fillRect(X, Y + P - h, P, 1.5) } }
    if (!s) continue;
    g.fillStyle = t & 64 ? (n > .5 ? '#c8472a' : '#a93a25') : deep ? (n > .6 ? '#6b4438' : n > .25 ? '#5f3c32' : '#54342c') : (n > .6 ? '#77716f' : n > .25 ? '#6b6564' : '#605a5a');
    if (s === 1) { g.fillRect(X, Y, P, P); const up = y ? m.tiles[(y - 1) * m.w + x] & 15 : 1; if (up !== 1) { g.fillStyle = t & 64 ? '#ffb15c' : deep ? '#a87359' : '#a9a29d'; g.fillRect(X, Y, P, 2) } else if (n > .82) { g.fillStyle = '#0003'; g.fillRect(X + 2, Y + 3, 3, 2) } }
    else if (s === 2) g.fillRect(X, Y + P / 2, P, P / 2);
    else if (s < 7) { g.beginPath(); const q = [[0, 0, 0, P, P, P], [P, 0, 0, P, P, P], [0, 0, P, 0, 0, P], [0, 0, P, 0, P, P]][s - 3]; g.moveTo(X + q[0], Y + q[1]); g.lineTo(X + q[2], Y + q[3]); g.lineTo(X + q[4], Y + q[5]); g.fill() }
    else { g.fillStyle = '#b98a52'; g.fillRect(X, Y, P, 2.5) }
  }
  return { c, m, deep };
};
const eye = (g, x, y, r = 1.6) => { g.fillStyle = '#fff'; g.beginPath(); g.arc(x, y, r * 1.7, 0, 7); g.fill(); g.fillStyle = '#1a0e0a'; g.beginPath(); g.arc(x, y, r, 0, 7); g.fill() };
function mob(g, q, t, ghost) {
  const w = q.w || ({ 62: 28, 60: 26, 24: 18, 16: 36, 59: 24 }[q.type] ?? 24), h = q.h || ({ 62: 48, 60: 20, 24: 40, 16: 24, 59: 18 }[q.type] ?? 18), x = q.x + w / 2, y = q.y + h / 2;
  if (ghost) { g.setLineDash([5, 4]); g.strokeStyle = '#7cc4ff'; g.lineWidth = 2; g.strokeRect(q.x, q.y, w, h); g.setLineDash([]); return }
  const flap = Math.sin(t / 5 + q.i) * .5;
  if (q.type === 62 || q.type === 60 || q.type === 24) {
    const bat = q.type === 60, col = bat ? '#e8623a' : q.type === 24 ? '#d8432f' : '#8b3fb0', W = bat ? 17 : 26;
    if (q.type !== 24) { g.fillStyle = bat ? '#a83c22' : '#54246e'; for (const d of [-1, 1]) { g.beginPath(); g.moveTo(x, y - 2); g.lineTo(x + d * W, y - 12 - flap * 14); g.lineTo(x + d * W * .8, y + 6); g.lineTo(x + d * W * .4, y + 2); g.fill() } }
    g.fillStyle = col; g.beginPath(); g.ellipse(x, y, w * .36, h * .42, 0, 0, 7); g.fill(); if (!bat) { g.fillStyle = '#f0d9a8'; for (const d of [-1, 1]) { g.beginPath(); g.moveTo(x + d * 4, y - h * .36); g.lineTo(x + d * 10, y - h * .58); g.lineTo(x + d * 8, y - h * .28); g.fill() } }
    eye(g, x - 3.5, y - h * .14, 1.4); eye(g, x + 3.5, y - h * .14, 1.4);
  } else {
    const col = q.type === 59 ? '#ff8d3a' : q.type === 16 ? '#6b6f86' : ['#4f9df0', '#a067e0', '#d0524e', '#7ccf6a'][q.i % 4]; g.fillStyle = col; g.globalAlpha *= .92; g.beginPath(); g.moveTo(q.x, q.y + h); g.bezierCurveTo(q.x - 2, q.y - h * .25, q.x + w + 2, q.y - h * .25, q.x + w, q.y + h); g.fill(); g.fillStyle = '#ffffff55'; g.beginPath(); g.ellipse(q.x + w * .33, q.y + h * .36, w * .1, h * .13, -.5, 0, 7); g.fill(); eye(g, x - 3, y + 2, 1.3); eye(g, x + 4, y + 2, 1.3); g.globalAlpha = 1;
  }
}
function man(g, s, t, ghost) {
  const x = s.x + 10, y = s.y; if (ghost) { g.setLineDash([5, 4]); g.strokeStyle = '#7cc4ff'; g.lineWidth = 2.5; g.strokeRect(s.x, y, 20, 42); g.setLineDash([]); return }
  if (s.immune && t % 8 < 4) g.globalAlpha = .45; const step = Math.abs(s.vx || 0) > .5 ? Math.sin(t / 4) * 4 : 0, d = (s.vx || 0) < -.1 ? -1 : 1;
  g.fillStyle = '#3c5a8c'; g.fillRect(x - 6 + step, y + 29, 5, 13); g.fillRect(x + 1 - step, y + 29, 5, 13); g.fillStyle = '#c9a53f'; g.fillRect(x - 7, y + 15, 14, 15); g.fillStyle = '#f2c79b'; g.fillRect(x - 6, y + 3, 12, 12); g.fillStyle = '#5a3620'; g.fillRect(x - 7, y, 14, 5); g.fillRect(x - 7 * d - (d < 0 ? 3 : 0), y + 3, 3, 8); g.fillStyle = '#1a0e0a'; g.fillRect(x + 2 * d - 1, y + 7, 2, 3);
  g.strokeStyle = '#d9dde6'; g.lineWidth = 2; g.beginPath(); g.arc(x + 7 * d, y + 21, 9, d > 0 ? -1.2 : 1.95, d > 0 ? 1.2 : 4.35); g.stroke(); g.globalAlpha = 1; if (s.burn) { g.fillStyle = '#ff8a3cb0'; for (let i = 0; i < 4; i++) g.fillRect(x - 9 + i * 5, y + 4 + (t * 3 + i * 17) % 34, 4, 5) }
}
// ghost: a second scene drawn as blue outlines. tall: how many tiles fit from top to bottom.
self.Paint = (cv, ground, s, ghost, tall = 38) => {
  const r = devicePixelRatio || 1, W = cv.clientWidth, H = cv.clientHeight; if (!W) return; if (cv.width !== W * r || cv.height !== H * r) { cv.width = W * r; cv.height = H * r }
  const g = cv.getContext('2d'), z = Math.max(H / (tall * 16), W / (ground.m.w * 16 - 380)), t = s.tick || 0, m = ground.m; let cx = s.x + 10 - W / z / 2, cy = s.y + 21 - H / z * .55;
  cx = Math.max(m.x0 * 16, Math.min((m.x0 + m.w) * 16 - W / z, cx)); cy = Math.max(m.y0 * 16, Math.min((m.y0 + m.h) * 16 - H / z, cy));
  g.setTransform(r, 0, 0, r, 0, 0); const sky = g.createLinearGradient(0, 0, 0, H); sky.addColorStop(0, ground.deep ? '#2b0f12' : '#171316'); sky.addColorStop(1, ground.deep ? '#5c1c12' : '#2a2224'); g.fillStyle = sky; g.fillRect(0, 0, W, H);
  g.setTransform(r * z, 0, 0, r * z, -cx * z * r, -cy * z * r); g.imageSmoothingEnabled = false; g.drawImage(ground.c, m.x0 * 16, m.y0 * 16, m.w * 16, m.h * 16);
  for (const q of s.shots || []) { const X = q.x + (q.w || 10) / 2, Y = q.y + (q.h || 10) / 2; if (q.type === 1) { const a = Math.atan2(q.vy, q.vx); g.strokeStyle = '#ffe9b8'; g.lineWidth = 3; g.beginPath(); g.moveTo(X - Math.cos(a) * 16, Y - Math.sin(a) * 16); g.lineTo(X + Math.cos(a) * 8, Y + Math.sin(a) * 8); g.stroke() } else if (q.type === 44) { g.strokeStyle = '#c77dff'; g.lineWidth = 5; g.beginPath(); g.arc(X, Y, 15, t / 3, t / 3 + 4); g.stroke() } else { g.fillStyle = '#ff7a2f'; g.beginPath(); g.arc(X, Y, 8, 0, 7); g.fill(); g.fillStyle = '#ffe08a'; g.beginPath(); g.arc(X, Y, 4, 0, 7); g.fill() } }
  for (const q of s.mobs) mob(g, q, t); if (!s.dead) man(g, s, t); else { g.fillStyle = '#e9e2d6'; g.fillRect(s.x, s.y + 16, 20, 26); g.fillStyle = '#6b6564'; g.fillRect(s.x + 5, s.y + 22, 10, 3) }
  if (ghost) { for (const q of ghost.mobs) mob(g, q, t, true); man(g, ghost, t, true) }
  g.font = '600 13px "Nunito Sans",sans-serif'; g.textAlign = 'center';
  for (const q of s.mobs) { const w = q.w || 24, X = q.x + w / 2; if (q.max && q.life < q.max) { g.fillStyle = '#0009'; g.fillRect(X - 17, q.y - 12, 34, 5); g.fillStyle = '#7fe07a'; g.fillRect(X - 16, q.y - 11, 32 * q.life / q.max, 3) } g.lineWidth = 3; g.strokeStyle = '#1a0d0ad0'; g.strokeText(Mini.names[q.type] || 'Slime', X, q.y - 17); g.fillStyle = '#ffeedd'; g.fillText(Mini.names[q.type] || 'Slime', X, q.y - 17) }
};
}
