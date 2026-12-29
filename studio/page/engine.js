// Mini Terraria: the training engine (../engine/fight.wasm) with a small door. Works in the page and in a worker.
self.Mini = {
  async open() {
    const get = n => fetch('data/' + n + '.json').then(r => { if (!r.ok) throw Error(n + ' did not load'); return r.json() });
    const raw = s => Uint8Array.from(atob(s), c => c.charCodeAt(0));
    const [[code], [zip]] = await Promise.all([get('engine'), get('places')]);
    const land = new Uint8Array(await new Response(new Blob([raw(zip)]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer());
    const e = (await WebAssembly.instantiate(raw(code), { env: { cosf: Math.cos, sinf: Math.sin } })).instance.exports;
    const p = e.malloc(land.length); new Uint8Array(e.memory.buffer, p, land.length).set(land);
    this.count = e.openPlaces(p, land.length); e.setCalm(1); this.e = e; return this;
  },
  // One fight. `place` is a scene of data/lab.json, `luck` decides every roll of the dice.
  fight(place, luck) {
    const e = this.e; this.f ??= e.create(1, 1); this.b ??= e.malloc(8192); const f = this.f, b = this.b; let I = new Int32Array(e.memory.buffer);
    I[b >> 2] = place; I[(b >> 2) + 1] = luck; e.place(f, 1, b, b + 4); e.map(f, b); I = new Int32Array(e.memory.buffer);
    const [at, x0, y0, w, h] = I.slice(b >> 2, (b >> 2) + 5), tiles = new Uint16Array(e.memory.buffer).slice(at >> 1, (at >> 1) + w * h);
    const plan = b + 16, act = b + 32, T = b + 48, o = b + 256;
    const set = (q, ...v) => { const J = new Int32Array(e.memory.buffer); v.forEach((x, i) => J[(q >> 2) + i] = x) };
    set(plan, 1, 1, 1); set(act, 0);
    return {
      map: { tiles, x0, y0, w, h },
      see() {
        e.scene(f, o); const F = new Float32Array(e.memory.buffer, o, 1000), s = { x: F[0], y: F[1], vx: F[2], vy: F[3], life: F[4], max: F[5], tick: F[6], dead: !!F[7], kills: F[8], taken: F[9], immune: F[10] > 0, burn: F[11] || F[12], heading: F[13], mobs: [], shots: [] };
        let k = 17; for (let i = 0; i < F[16]; i++, k += 10) s.mobs.push({ i: F[k], type: F[k + 1], x: F[k + 2], y: F[k + 3], w: F[k + 4], h: F[k + 5], life: F[k + 6], max: F[k + 7], vx: F[k + 8] });
        const n = F[k++]; for (let i = 0; i < n; i++, k += 7) s.shots.push({ type: F[k], x: F[k + 1], y: F[k + 2], w: F[k + 3], h: F[k + 4], vx: F[k + 5], vy: F[k + 6] });
        const cx = s.x / 16 - x0, cy = s.y / 16 - y0; s.out = cx < 14 || cy < 14 || cx > w - 16 || cy > h - 16; return s;
      },
      // A key is 0 left, 1 nothing, 2 right, and 3 more with a jump. It holds for three ticks, 1/20 second.
      press(key, ticks = 3) { for (let i = 0; i < ticks; i++) e.one(f, key % 3 - 1, key >= 3 ? 1 : 0) },
      think({ span = 60, dice = 1, every = 6 } = {}) { set(T, 6, 20); e.search(f, 1, act, plan, span, dice, 0.1, 2, T, every); return new Int32Array(e.memory.buffer)[act >> 2] }
    };
  },
  names: { 1: 'Slime', 16: 'Mother Slime', 59: 'Lava Slime', 60: 'Hellbat', 62: 'Demon', 24: 'Fire Imp' }
};
