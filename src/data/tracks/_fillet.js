// Track-authoring helper: turns a polygon of corners with fillet radii into dense control points for a track def.
//   roundedPath([{ x, z, r, y, w, bank }, ...])  ->  [[x, y, z, width, bankDeg], ...]
// r   = fillet radius in metres (0 = pass-through point / sharp vertex)
// y   = height at the corner apex, w = road width there (both linearly interpolated along the path), bank = peak banking in
//       degrees INTO the turn (sign is chosen automatically: + leans right, matching the Track schema).
// The first corner should usually be a pass-through point (r = 0) on a straight so that s = 0 sits on the start line.
export function roundedPath(corners, { straightStep = 14, arcStep = 0.22 } = {}) {
  const n = corners.length;
  const C = corners.map(c => ({ r: 0, y: 0, w: 14, bank: 0, ...c }));
  const pts = [];   // { x, z, u (apex-index param), bankK }
  const norm = (x, z) => { const l = Math.hypot(x, z) || 1; return [x / l, z / l]; };
  const pieces = [];   // per corner: { A, B, arc:[...] }
  for (let i = 0; i < n; i++) {
    const c = C[i], p = C[(i + n - 1) % n], q = C[(i + 1) % n];
    const [d1x, d1z] = norm(c.x - p.x, c.z - p.z), [d2x, d2z] = norm(q.x - c.x, q.z - c.z);
    const cross = d1x * d2z - d1z * d2x, dot = d1x * d2x + d1z * d2z;
    const turn = Math.atan2(cross, dot);                     // signed; + = right turn (z down)
    const out = { i, A: { x: c.x, z: c.z }, B: { x: c.x, z: c.z }, arc: [], turn };
    if (c.r > 0 && Math.abs(turn) > 0.02) {
      let t = c.r * Math.tan(Math.abs(turn) / 2);
      const lim = 0.5 * Math.min(Math.hypot(c.x - p.x, c.z - p.z), Math.hypot(q.x - c.x, q.z - c.z)) - 0.5;
      let r = c.r; if (t > lim) { t = lim; r = t / Math.tan(Math.abs(turn) / 2); }
      out.A = { x: c.x - d1x * t, z: c.z - d1z * t }; out.B = { x: c.x + d2x * t, z: c.z + d2z * t };
      // arc centre lies to the right of the heading when turning right
      const sgn = Math.sign(turn);
      const nx = -d1z * sgn, nz = d1x * sgn;                // unit normal pointing toward the centre
      const cx = out.A.x + nx * r, cz = out.A.z + nz * r;
      const a0 = Math.atan2(out.A.z - cz, out.A.x - cx);
      const steps = Math.max(2, Math.ceil(Math.abs(turn) / arcStep));
      for (let k = 1; k < steps; k++) {
        const a = a0 + sgn * Math.abs(turn) * (k / steps);   // right turn on a z-down map = increasing angle
        out.arc.push({ x: cx + Math.cos(a) * r, z: cz + Math.sin(a) * r, bankK: Math.sin(Math.PI * k / steps) });
      }
      out.r = r;
    }
    pieces.push(out);
  }
  // assemble: for each corner A, arc..., B, then straight filler to next A
  for (let i = 0; i < n; i++) {
    const pc = pieces[i], nx = pieces[(i + 1) % n];
    if (pc.arc.length) { pts.push({ x: pc.A.x, z: pc.A.z, apex: i, bankK: 0 }); for (const a of pc.arc) pts.push({ ...a, apex: i }); pts.push({ x: pc.B.x, z: pc.B.z, apex: i, bankK: 0 }); }
    else pts.push({ x: pc.A.x, z: pc.A.z, apex: i, bankK: 0 });
    const ax = pc.B.x, az = pc.B.z, bx = nx.A.x, bz = nx.A.z, L = Math.hypot(bx - ax, bz - az);
    const m = Math.floor(L / straightStep);
    // denser right next to the arcs (keeps the spline straight), then regular spacing
    const ts = []; for (let k = 1; k <= m; k++) ts.push(k * L / (m + 1));
    if (L > 14 && pc.arc.length) ts.unshift(5); if (L > 14 && nx.arc.length) ts.push(L - 5);
    const uniq = [...new Set(ts.map(v => +v.toFixed(2)))].sort((a, b) => a - b).filter(v => v > 3 && v < L - 3);
    for (const d of uniq) pts.push({ x: ax + (bx - ax) * d / L, z: az + (bz - az) * d / L, apex: i + 0.5, bankK: 0 });
  }
  // interpolate y / width by cumulative length between apex anchors
  const cum = [0];
  for (let k = 1; k <= pts.length; k++) { const a = pts[k - 1], b = pts[k % pts.length]; cum.push(cum[k - 1] + Math.hypot(b.x - a.x, b.z - a.z)); }
  const total = cum[pts.length];
  const anchorS = C.map((c, i) => {   // path distance of each corner's apex (mid of its arc, or the point itself)
    const idx = pts.map((p, k) => [p, k]).filter(([p]) => p.apex === i && (pieces[i].arc.length ? p.bankK > 0.99 || true : true));
    const mid = idx[Math.floor(idx.length / 2)];
    return cum[mid[1]];
  });
  const at = (s, key) => {   // periodic linear interpolation of an anchor value
    for (let i = 0; i < n; i++) {
      const s0 = anchorS[i], s1 = anchorS[(i + 1) % n] + (i + 1 === n ? total : 0);
      let ss = s; if (ss < anchorS[0] && i + 1 === n) ss += total;
      if (ss >= s0 && ss <= s1) { const t = (ss - s0) / (s1 - s0 || 1); const sm = t * t * (3 - 2 * t); return C[i][key] + (C[(i + 1) % n][key] - C[i][key]) * (0.5 * t + 0.5 * sm); }
    }
    return C[0][key];
  };
  return pts.map((p, k) => {
    const piece = pieces[Math.floor(p.apex)];
    const bank = p.bankK ? Math.sign(piece.turn) * C[Math.floor(p.apex)].bank * p.bankK : 0;
    return [+p.x.toFixed(2), +at(cum[k], 'y').toFixed(2), +p.z.toFixed(2), +at(cum[k], 'w').toFixed(2), +bank.toFixed(2)];
  });
}
