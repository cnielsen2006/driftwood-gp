// Items x track features: gap flight, traps over gaps, bridge crossing (levels), tunnel anchors, tunnels.
export default async function (t) {
  await t.open('mute=1&quality=low');
  const setup = (track) => t.eval((tr) => {
    const g = window.__game; g.startRace({ track: tr, laps: 3, difficulty: 'normal' });
    const r = g.race; for (const x of r.racers) { x.controller = null; } r.player.autoCtl = false; g.debug.skipCountdown(); r.simulate(0.2);
    return true;
  }, track);
  // ---- Cinder Peak: coconut and trap over the lava gap
  await setup('cinder_peak');
  const gap = await t.eval(() => { const r = window.__game.race; const g = r.track.gaps[0]; return g; });
  const res1 = await t.eval((gap) => {
    const g = window.__game, r = g.race, d = g.debug, k = r.player.kart, tr = r.track;
    d.placePlayer(gap.from - 20, 0, 0); r.simulate(0.1);
    d.giveItem('coconut'); d.useItem();
    let minRel = 1e9, maxRel = -1e9, seen = 0, hitKart = false;
    for (let i = 0; i < 90; i++) {
      r.simulate(1 / 60);
      for (const e of r.items.ents) if (e.kind === 'coconut') { seen++; const fr = tr.frameAt(e.q.s); const rel = e.pos.y - fr.pos.y; minRel = Math.min(minRel, rel); maxRel = Math.max(maxRel, rel); }
    }
    // trap dropped by a kart flying over the gap
    d.placePlayer((gap.from + gap.to) / 2, 0, 10); k.launch(8); r.simulate(0.05);
    const before = r.items.traps.length; d.giveItem('crab'); d.useItem(); r.simulate(0.05);
    const trap = r.items.traps[r.items.traps.length - 1];
    const fr = tr.frameAt(trap ? trap.q.s : 0);
    return { seen, minRel: +minRel.toFixed(2), maxRel: +maxRel.toFixed(2), trapMade: r.items.traps.length > before, trapRelY: trap ? +(trap.pos.y - fr.pos.y).toFixed(2) : null, trapInGap: trap ? tr.isGap(trap.q.s) : null };
  }, gap);
  t.log('cinder', res1);
  t.check(res1.seen > 5 && res1.minRel > -3, `coconut glides across the lava gap (min height rel. road ${res1.minRel})`);
  t.check(res1.trapMade && !res1.trapInGap && Math.abs(res1.trapRelY) < 4, `trap dropped over the gap lands on the road (${res1.trapRelY} m, inGap=${res1.trapInGap})`);

  // ---- Mossy Ruins: nothing hits a kart on the other level of the bridge crossing
  await setup('mossy_ruins');
  const res2 = await t.eval(async () => {
    const { AnchorDrop } = await import('/src/items/anchor.js');
    const g = window.__game, r = g.race, d = g.debug, tr = r.track, A = r.racers[1].kart, B = r.player.kart;
    const hits = []; const off = [];
    const lowS = 60, upS = 675;      // lower road approaching the crossing at ~90, bridge over it at ~675
    const place = (k, s, v) => { const pl = tr.placement(s, 0); k.teleport(pl.pos, pl.heading); k.vel.set(Math.sin(pl.heading) * v, 0, Math.cos(pl.heading) * v); k.vF = v; };
    const racerA = r.racers[1], racerB = r.player;
    const sync = (rc, s) => { rc.dist = Math.floor(rc.dist / tr.length) * tr.length + s; rc.sPrev = s; rc.cpIndex = 1; };
    const out = {};
    const run = (name, setupFn, frames, filter) => {
      for (const x of r.racers) { x.kart.hit; }
      const before = r.items.stats.hits;
      for (const e of [...r.items.ents]) { r.items._remove(e); } r.items.ents.length = 0; r.items.traps.length = 0;
      setupFn();
      for (let i = 0; i < frames; i++) r.simulate(1 / 60);
      out[name] = { hits: r.items.stats.hits - before, bSpin: B.spinTime, aSpin: A.spinTime };
      B.spinTime = 0; B.stunTime = 0; A.spinTime = 0; A.stunTime = 0; r.items.S(B).grace = 0; r.items.S(A).grace = 0;
    };
    const stand = (k, s) => { place(k, s, 0); };
    // B waits on the bridge deck exactly over the crossing; A fires along the lower road under it
    run('coconut', () => { stand(B, upS); stand(A, 70); sync(racerA, 70); sync(racerB, upS); d.giveItem('coconut', 1); d.useItem(1); }, 150);
    const drop = (target, owner) => r.items.add(new AnchorDrop(r.items, owner, target));
    run('anchor_on_bridge', () => { stand(B, upS); stand(A, 90); sync(racerA, 90); sync(racerB, upS); drop(B, r.racers[3].kart); }, 200);
    run('anchor_under_bridge', () => { stand(B, upS); stand(A, 90); sync(racerA, 90); sync(racerB, upS); drop(A, r.racers[3].kart); }, 200);
    run('jelly', () => { stand(B, upS); stand(A, 90); sync(racerA, 90); sync(racerB, upS); d.giveItem('jelly', 1); d.useItem(1); }, 60);
    run('foghorn', () => { stand(B, upS); stand(A, 90); sync(racerA, 90); sync(racerB, upS); d.useAbility(1, 'foghorn'); }, 60);
    return out;
  });
  t.log('mossy', res2);
  t.check(res2.coconut.bSpin <= 0 && res2.coconut.hits === 0, 'coconut under the bridge does not hit the kart on the deck');
  t.check(res2.jelly.hits === 0 && res2.jelly.bSpin <= 0 && res2.foghorn.hits === 0, 'jelly / foghorn under the bridge do not touch the kart on the deck');
  t.check(res2.anchor_on_bridge.bSpin > 0 && res2.anchor_on_bridge.aSpin <= 0, `anchor aimed at the bridge deck crushes the kart on it, not the one below (${JSON.stringify(res2.anchor_on_bridge)})`);
  t.check(res2.anchor_under_bridge.aSpin > 0 && res2.anchor_under_bridge.bSpin <= 0, `anchor aimed at the lower road crushes that kart, not the one on the deck (${JSON.stringify(res2.anchor_under_bridge)})`);

  // ---- Glacier cave: anchor falls from under the roof
  await setup('glacier_bay');
  const res3 = await t.eval(() => {
    const g = window.__game, r = g.race, d = g.debug, tr = r.track, c = tr.def.cave;
    const mid = (c.from + c.to) / 2; d.placePlayer(mid, 0, 0); r.simulate(0.1);
    r.racers.forEach(x => { if (!x.isPlayer) x.dist = -1e4; });
    d.giveItem('anchor', 2); d.useItem(2);
    let maxY = -1e9, base = tr.frameAt(mid).pos.y;
    for (let i = 0; i < 200; i++) { r.simulate(1 / 60); for (const e of r.items.ents) if (e.kind === 'anchor' && e.anchor.visible) maxY = Math.max(maxY, e.anchor.position.y - base); }
    return { maxY: +maxY.toFixed(2) };
  });
  t.log('glacier anchor', res3);
  t.check(res3.maxY < 8, `anchor starts under the cave roof (${res3.maxY} m above road)`);
}
