// Respawns all around every lap (driving, then R / fall / stuck all go through requestRespawn) and falls into the Cinder Peak lava gap: the kart must
// land on the road, grounded, never in a gap / on a ramp / on the other level of a crossing, and be able to drive on. (Roads are solid and walled, so the
// gap is the only way to really leave the track.)
const ALL = ['coconut_cove', 'mossy_ruins', 'lantern_pier', 'cinder_peak', 'glacier_bay', 'wreckers_reef'];
export default async function (t) {
  const tracks = (process.env.TRACKS || ALL.join(',')).split(',');
  await t.open('mute=1&quality=low');
  for (const track of tracks) {
    await t.eval((tr) => { window.__game.startRace({ track: tr, laps: 3, difficulty: 'normal' }); const r = window.__game.race; r.racers.forEach(x => { if (!x.isPlayer) x.controller = null; }); window.__game.debug.skipCountdown(); r.simulate(0.2); return true; }, track);
    const res = await t.eval(() => {
      const g = window.__game, r = g.race, d = g.debug, tr = r.track, k = r.player.kart, L = tr.length, bad = [], reasons = {};
      const { events } = { events: null };
      let n = 0;
      for (let s = 10; s < L; s += 37) {
        for (const lat of [-0.5, 0.6]) {
          n++;
          d.setAutopilot(false); r.player.controller = null;
          d.placePlayer(s, lat, 22); r.simulate(1.2);
          k.requestRespawn('manual');                      // (R key / stuck / falling all end up here)
          let fell = false;
          for (let i = 0; i < 150; i++) { r.simulate(1 / 60); if (k.respawnT >= 0) fell = true; }
          const q = k.q, fr = tr.frameAt(q.s);
          const ok = fell && k.respawnT < 0 && k.grounded && !q.gap && Math.abs(q.lateral) < q.halfWidth && Math.abs(k.pos.y - q.roadHeight - q.lift) < 0.6 && q.surface !== 'ramp' && Math.abs(tr.deltaS(q.s, s)) < 70;
          if (!ok) bad.push({ s, lat, fell, respawnT: +k.respawnT.toFixed(2), grounded: k.grounded, gap: q.gap, lat2: +q.lateral.toFixed(1), dy: +(k.pos.y - q.roadHeight).toFixed(2), ds: +tr.deltaS(q.s, s).toFixed(0), surface: q.surface });
          // and it can drive on
          d.setAutopilot(true); r.simulate(2.5);
          if (k.respawnT >= 0 || k.vF < 4) bad.push({ s, lat, stuckAfter: true, v: +k.vF.toFixed(1), surface: k.q.surface });
        }
      }
      // jump the gap short: fall into it at several depths
      const gaps = tr.gaps.map(gp => {
        const out = [];
        for (const f of [0.1, 0.5, 0.9]) {
          d.setAutopilot(false); r.player.controller = null;
          const s = gp.from + (gp.to - gp.from) * f; d.placePlayer(gp.from - 3, 0, 12); r.simulate(0.2);
          const fr = tr.frameAt(s), p = tr.placement(s, 0); p.pos.y = fr.pos.y - 1; k.teleport(p.pos, p.heading); k.q.gap = true;
          k.vel.set(0, -6, 0); k.grounded = false;
          let reason = null; const off = k.events.on('respawn', (e) => { reason = e.reason; });
          for (let i = 0; i < 200; i++) r.simulate(1 / 60);
          off && off();
          const ramp = tr.ramps.find(rm => tr.deltaS(rm.s0, k.q.s) > 0 && tr.deltaS(rm.s0, k.q.s) < 120);
          out.push({ f, reason, ds: +tr.deltaS(gp.from, k.q.s).toFixed(0), gap: k.q.gap, grounded: k.grounded, rampAhead: ramp ? +tr.deltaS(ramp.s0, k.q.s).toFixed(0) : null });
        }
        return out;
      });
      return { n, bad, gaps };
    });
    t.check(res.bad.length === 0, `[${track}] ${res.n} respawns land safely and drive on` + (res.bad.length ? ' ' + JSON.stringify(res.bad.slice(0, 4)) : ''));
    for (const gp of res.gaps) t.check(gp.every(x => x.reason === 'gap' && !x.gap && x.grounded && x.ds > 30 && x.rampAhead > 30), `[${track}] falling into the gap respawns well before the ramp ${JSON.stringify(gp)}`);
    await t.eval(() => window.__game.endRace('mode'));
  }
}
