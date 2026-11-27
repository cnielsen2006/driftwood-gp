// Minimap: static track outline (pre-rendered) + live racer dots on a 2D canvas.
//   const mm = new Minimap(track, 168);  container.appendChild(mm.canvas);  mm.draw(race)
const DOT_COLORS = ['#ff7a1a', '#16b8d9', '#e63946', '#7cb518', '#9b5de5', '#ffd60a', '#f15bb5', '#2a9d8f'];

export class Minimap {
  constructor(track, size = 168) {
    this.track = track; this.size = size;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.canvas = document.createElement('canvas');
    this.canvas.width = this.canvas.height = Math.round(size * dpr);
    this.canvas.style.width = this.canvas.style.height = size + 'px';
    this.canvas.className = 'minimap';
    this.ctx = this.canvas.getContext('2d');
    this.dpr = dpr;
    const b = track.bounds, pad = 16;
    const w = b.maxX - b.minX, h = b.maxZ - b.minZ;
    this.scale = (size - pad * 2) / Math.max(w, h);
    this.ox = pad + ((size - pad * 2) - w * this.scale) / 2 - b.minX * this.scale;
    this.oy = pad + ((size - pad * 2) - h * this.scale) / 2 - b.minZ * this.scale;
    this.base = document.createElement('canvas');
    this.base.width = this.canvas.width; this.base.height = this.canvas.height;
    this._drawBase();
  }
  _p(x, z) { return [(x * this.scale + this.ox) * this.dpr, (z * this.scale + this.oy) * this.dpr]; }
  _drawBase() {
    const c = this.base.getContext('2d'), t = this.track, d = this.dpr;
    c.clearRect(0, 0, this.base.width, this.base.height);
    const path = () => {
      c.beginPath();
      for (let i = 0; i <= t.N; i += 2) { const k = i % t.N; const [x, y] = this._p(t.px[k], t.pz[k]); i === 0 ? c.moveTo(x, y) : c.lineTo(x, y); }
      c.closePath();
    };
    c.lineJoin = 'round'; c.lineCap = 'round';
    path(); c.strokeStyle = '#10243a'; c.lineWidth = 9 * d; c.stroke();
    path(); c.strokeStyle = '#f4f1e6'; c.lineWidth = 5.5 * d; c.stroke();
    path(); c.strokeStyle = '#5b6277'; c.lineWidth = 3 * d; c.stroke();
    // start line
    const [sx, sy] = this._p(t.px[0], t.pz[0]);
    c.fillStyle = '#ffffff'; c.strokeStyle = '#10243a'; c.lineWidth = 2 * d;
    c.beginPath(); c.arc(sx, sy, 4 * d, 0, 6.3); c.stroke(); c.fill();
  }
  draw(race) {
    const c = this.ctx, d = this.dpr;
    c.clearRect(0, 0, this.canvas.width, this.canvas.height);
    c.drawImage(this.base, 0, 0);
    const list = [...race.racers].sort((a, b) => (a.isPlayer ? 1 : 0) - (b.isPlayer ? 1 : 0));
    for (const r of list) {
      const [x, y] = this._p(r.kart.pos.x, r.kart.pos.z);
      const rad = (r.isPlayer ? 6.5 : 4.4) * d;
      c.beginPath(); c.arc(x, y, rad, 0, 6.3);
      c.fillStyle = r.isPlayer ? '#ffd60a' : DOT_COLORS[r.index % DOT_COLORS.length];
      c.fill(); c.lineWidth = (r.isPlayer ? 2.5 : 1.6) * d; c.strokeStyle = '#10243a'; c.stroke();
      if (r.isPlayer) {
        // heading tick
        const h = r.kart.heading;
        c.beginPath(); c.moveTo(x, y); c.lineTo(x + Math.sin(h) * 11 * d, y + Math.cos(h) * 11 * d);
        c.strokeStyle = '#10243a'; c.lineWidth = 2.5 * d; c.stroke();
      }
    }
  }
}
