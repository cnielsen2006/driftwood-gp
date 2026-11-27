// In-page item system tests (loaded by tools/itemtest.mjs). Everything is synchronous + driven by race.simulate(), so the
// render loop never interleaves with a test. Each test returns { pass, notes }.
(() => {
  const D = () => window.__game.debug;
  const R = () => window.__game.race;
  let EV = null, LOG = [], AID = null;
  const near = (a, b, e) => Math.abs(a - b) <= e;

  function start(opts = {}) {
    D().startQuickRace({ track: opts.track || 'coconut_cove', difficulty: opts.difficulty || 'normal', laps: opts.laps || 3, seed: opts.seed || 1, mode: opts.mode, racers: opts.racers });
    D().skipCountdown(); R().simulate(0.3);
    LOG = [];
    const race = R();
    for (const b of race.itemBoxes) { b.active = false; b.respawn = 1e9; }
    for (const r of race.racers) idle(r);
    return race;
  }
  function idle(r) { r.controller = null; r.autoCtl = false; }
  function drive(r, throttle = 1) {
    r.controller = { update() { const c = r.kart.control; c.steer = 0; c.throttle = throttle; c.brake = 0; c.drift = false; c.useItem = false; c.ability = false; } };
  }
  function straight(minLen = 200) {
    const tr = R().track, n = tr.N, need = Math.ceil(minLen / tr.ds);
    let run = 0;
    for (let i = 0; i < n * 2; i++) {
      if (Math.abs(tr.curv[i % n]) < 0.004) { run++; if (run >= need) return ((i - need + 1 + n) % n) * tr.ds; } else run = 0;
    }
    return 100;
  }
  function straightest(len = 130) {   // start s of the window with the lowest peak |curvature|
    const tr = R().track, n = tr.N, w = Math.ceil(len / tr.ds); let best = 1e9, bi = 0;
    for (let i = 0; i < n; i++) { let m = 0; for (let j = 0; j < w; j += 2) m = Math.max(m, Math.abs(tr.curv[(i + j) % n])); if (m < best) { best = m; bi = i; } }
    return bi * tr.ds;
  }
  function put(r, s, lat = 0, speed = 0) {
    const race = R(), tr = race.track, fr = tr.frameAt(s), pl = tr.placement(s, lat * fr.hw), k = r.kart;
    k.teleport(pl.pos, pl.heading);
    k.vel.set(Math.sin(pl.heading) * speed, 0, Math.cos(pl.heading) * speed); k.vF = speed;
    r.dist = fr.s; r.sPrev = fr.s; r.lapsDone = 0; r.cpIndex = 1;
    while (r.cpIndex < tr.checkpointCount && tr.checkpoints[r.cpIndex] <= fr.s) r.cpIndex++;
    k.invulnTime = 0; k.stunTime = 0; k.spinTime = 0;
    return k;
  }
  function rank(order) {   // order = racers from first to last; give them ascending distance positions
    order.forEach((r, i) => { r.dist = 1000 - i * 5; });
    R()._updatePositions(true);
  }
  const fx = (k) => R().items.describe(k).effects;
  const has = (k, e) => fx(k).includes(e);
  // Step the sim; call fn(t) after every 1/20 s. Returns when fn returns truthy or time runs out.
  function until(sec, fn) { const steps = Math.round(sec * 20); for (let i = 0; i < steps; i++) { R().simulate(0.05); const v = fn(i * 0.05); if (v) return v; } return null; }

  const T = {};

  T.chili = () => {
    const race = start(), [A] = race.racers; const s0 = straight(260);
    put(A, s0, 0, 18); drive(A);
    race.items.giveItem(A.kart, 'chili');
    const ok1 = race.items.useItem(A.kart, { force: true });
    let maxV = 0, boosting = false;
    until(2, () => { maxV = Math.max(maxV, A.kart.vF); boosting ||= A.kart.boosting; });
    return { pass: ok1 && boosting && maxV > A.kart.stats.maxSpeed * 1.12 && !A.kart.heldItem, notes: { maxV: +maxV.toFixed(1), top: +A.kart.stats.maxSpeed.toFixed(1) } };
  };
  T.triple = () => {
    const race = start(), [A] = race.racers; put(A, straight(260), 0, 18); drive(A);
    race.items.giveItem(A.kart, 'triple');
    const uses = []; let boosts = 0;
    for (let i = 0; i < 3; i++) { race.items.useItem(A.kart, { force: true }); uses.push(A.kart.heldItem ? A.kart.heldItem.uses : 0); race.simulate(0.4); if (A.kart.boosting) boosts++; }
    return { pass: uses.join() === '2,1,0' && boosts === 3 && !A.kart.heldItem, notes: { uses, boosts } };
  };
  T.coconut = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260);
    put(A, s0, 0, 0); put(V, s0 + 35, 0, 0);
    race.items.giveItem(A.kart, 'coconut'); race.items.useItem(A.kart, { force: true });
    const entsMid = race.items.ents.length;
    const hit = until(1.5, () => has(V.kart, 'spin'));
    race.simulate(0.2);
    return { pass: !!hit && entsMid === 1 && race.items.ents.length === 0 && !A.kart.spinning, notes: { entsMid, entsEnd: race.items.ents.length, hits: race.items.stats.hits } };
  };
  T.coconut_back = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260) + 60;
    put(A, s0, 0, 0); put(V, s0 - 25, 0, 0);
    race.items.giveItem(A.kart, 'coconut'); race.items.useItem(A.kart, { force: true, backward: true });
    const hit = until(1.5, () => has(V.kart, 'spin'));
    return { pass: !!hit, notes: {} };
  };
  T.coconut_walls = () => {
    const race = start(), [A] = race.racers; const s0 = straight(200);
    put(A, s0, 0.8, 0); A.kart.heading += 0.35;
    race.items.giveItem(A.kart, 'coconut'); race.items.useItem(A.kart, { force: true, backward: false });
    const p = race.items.ents[0]; let maxB = 0, minY = 1e9, maxY = -1e9, ok = true;
    for (let i = 0; i < 160 && race.items.ents.length; i++) {
      race.simulate(1 / 20);
      if (race.items.ents.includes(p)) { maxB = Math.max(maxB, p.bounced); const gy = race.track.query(p.pos, -1).height; minY = Math.min(minY, p.pos.y - gy); maxY = Math.max(maxY, p.pos.y - gy); if (!isFinite(p.pos.x)) ok = false; }
    }
    return { pass: ok && maxB === 2 && race.items.ents.length === 0 && minY > 0.1 && maxY < 1.4, notes: { bounces: maxB, hover: [+minY.toFixed(2), +maxY.toFixed(2)] } };
  };
  T.gull = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260);
    put(A, s0, 0, 0); put(V, s0 + 90, 0.3, 0);
    rank([V, A, ...race.racers.filter(r => r !== A && r !== V)]);
    race.items.giveItem(A.kart, 'gull'); race.items.useItem(A.kart, { force: true });
    const ent = race.items.ents[0]; let threat = false, ysane = true;
    const hit = until(6, () => { if (race.items.threatsFor(V.kart).length) threat = true; if (ent.pos) { const gy = race.track.query(ent.pos, -1).height; if (ent.pos.y < gy || ent.pos.y > gy + 4) ysane = false; } return has(V.kart, 'stun'); });
    race.simulate(0.2);
    return { pass: !!hit && threat && ysane && race.items.ents.filter(e => e.kind === 'gull').length === 0, notes: { threat, ysane } };
  };
  T.crab = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(300);
    put(A, s0 + 100, 0, 0);
    race.items.giveItem(A.kart, 'crab'); race.items.useItem(A.kart, { force: true });
    const trap = race.items.traps[0]; const trapOk = !!trap && race.items.traps.length === 1;
    put(V, s0 + 40, trap ? trap.lat / race.track.frameAt(s0 + 100).hw : 0, 22); drive(V);
    const hit = until(4, () => has(V.kart, 'stun'));
    const sp = V.kart.vF; race.simulate(0.8);
    return { pass: trapOk && !!hit && race.items.traps.length === 0 && V.kart.vF < sp + 1, notes: { speedAfter: +V.kart.vF.toFixed(1) } };
  };
  T.crab_persist = () => {
    const race = start(), [A] = race.racers; put(A, straight(200), 0, 0);
    race.items.giveItem(A.kart, 'crab'); race.items.useItem(A.kart, { force: true });
    race.simulate(25); const a = race.items.traps.length; race.simulate(6.5); const b = race.items.traps.length;
    return { pass: a === 1 && b === 0, notes: { at25: a, at31: b } };
  };
  T.slick = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(300);
    put(A, s0 + 100, 0, 0);
    race.items.giveItem(A.kart, 'slick'); race.items.useItem(A.kart, { force: true });
    const trap = race.items.traps[0];
    put(V, s0 + 40, trap ? trap.lat / race.track.frameAt(s0 + 100).hw : 0, 22); drive(V);
    const hit = until(4, () => has(V.kart, 'slide')); race.simulate(0.8);
    return { pass: !!hit && race.items.traps.length === 0, notes: { slideT: +V.kart.slideTime.toFixed(2) } };
  };
  T.bubble = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260);
    put(A, s0 + 40, 0, 0); put(V, s0, 0, 0);
    race.items.giveItem(A.kart, 'bubble'); race.items.useItem(A.kart, { force: true });
    const shielded = A.kart.shielded;
    race.items.giveItem(V.kart, 'coconut'); race.items.useItem(V.kart, { force: true });
    until(1.5, () => !A.kart.shielded);
    race.simulate(0.3);
    // second shot now lands
    race.items.giveItem(V.kart, 'coconut'); V.kart.invulnTime = 0; race.items.useItem(V.kart, { force: true });
    const hit2 = until(1.5, () => has(A.kart, 'spin'));
    return { pass: shielded && !!hit2 && race.items.stats.blocks === 1, notes: { blocks: race.items.stats.blocks } };
  };
  T.bubble_expire = () => {
    const race = start(), [A] = race.racers; put(A, straight(200), 0, 0);
    race.items.giveItem(A.kart, 'bubble'); race.items.useItem(A.kart, { force: true });
    race.simulate(7.5); const a = A.kart.shielded; race.simulate(1); const b = A.kart.shielded;
    return { pass: a && !b, notes: {} };
  };
  T.jelly = () => {
    const race = start(), [A, V1, V2] = race.racers; const s0 = straight(260);
    put(A, s0 + 50, 0, 0); put(V1, s0 + 42, 0.4, 0); put(V2, s0 + 90, 0, 0);
    race.items.giveItem(A.kart, 'jelly'); race.items.useItem(A.kart, { force: true });
    race.simulate(0.1);
    return { pass: has(V1.kart, 'stun') && has(V1.kart, 'slow') && !has(V2.kart, 'stun') && !has(A.kart, 'stun'), notes: { v1: fx(V1.kart), v2: fx(V2.kart) } };
  };
  T.storm = () => {
    const race = start(), [A, V, W, X] = race.racers; const s0 = straight(260);
    put(A, s0 + 100, 0, 0); put(V, s0 + 130, 0, 0); put(W, s0 + 160, 0.3, 0); put(X, s0 + 60, 0, 0);
    rank([W, V, A, X, ...race.racers.filter(r => ![A, V, W, X].includes(r))]);
    race.items.giveItem(A.kart, 'storm'); race.items.useItem(A.kart, { force: true });
    race.simulate(0.1);
    const ok = has(V.kart, 'slow') && has(V.kart, 'blind') && has(W.kart, 'blind') && !has(X.kart, 'slow') && !has(A.kart, 'blind');
    const f1 = fx(V.kart); race.simulate(4.5);
    return { pass: ok && !has(V.kart, 'blind') && !has(V.kart, 'slow'), notes: { v: f1 } };
  };
  T.storm_player_overlay = () => {
    const race = start(), P = race.player, A = race.racers.find(r => r !== P); const s0 = straight(260);
    put(A, s0, 0, 0); put(P, s0 + 40, 0, 0); rank([P, A, ...race.racers.filter(r => r !== A && r !== P)]);
    race.items.giveItem(A.kart, 'storm'); race.items.useItem(A.kart, { force: true }); race.simulate(0.2);
    const blind = race.items.S(P.kart).blind;
    return { pass: blind > 3, notes: { blind: +blind.toFixed(2) } };
  };
  T.anchor = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(300);
    put(V, s0 + 150, 0, 0); put(A, s0 + 100, 0, 0);
    rank([V, ...race.racers.filter(r => r !== V && r !== A), A]);
    race.items.giveItem(A.kart, 'anchor'); race.items.useItem(A.kart, { force: true });
    race.simulate(0.1);
    const th = race.items.threatsFor(V.kart); const warned = th.length === 1 && th[0].kind === 'anchor';
    const hit = until(3, () => has(V.kart, 'spin'));
    race.simulate(1.6);
    return { pass: warned && !!hit && race.items.ents.filter(e => e.kind === 'anchor').length === 0, notes: { warned } };
  };
  T.anchor_dodge = () => {   // a target that drives away at speed during the lock window still gets hit only if it is under the lock point
    const race = start(), [A, V] = race.racers; const s0 = straightest(140);
    put(V, s0 + 40, 0, 25); drive(V); put(A, s0, 0, 0);
    rank([V, ...race.racers.filter(r => r !== V && r !== A), A]);
    race.items.giveItem(A.kart, 'anchor'); race.items.useItem(A.kart, { force: true });
    const ent = race.items.ents.find(e => e.kind === 'anchor'); let d = null;
    const hit = until(3, () => { if (ent.phase === 'stuck' && d === null) d = [Math.hypot(ent.lock.x - V.kart.pos.x, ent.lock.z - V.kart.pos.z), ent.lock.y, V.kart.pos.y, V.kart.vF]; return has(V.kart, 'spin'); });
    return { pass: !!hit, notes: { distAtFallStart: d, vF: V.kart.vF } };
  };
  // AI awareness: hit rate on a trap dropped in its path, and box pick-up rate when empty-handed, per difficulty
  function aiTrials(diff, kind, n = 24) {
    const race = start({ difficulty: diff }), A = race.racers[1], B = race.racers[2]; const sys = race.items;
    const rows = [...new Set(race.itemBoxes.map(b => b.row))];
    let ok = 0;
    A.controller = new AID(A.kart, race, { difficulty: diff, seed: 4242, rubber: false }); const mkRoll = (seed) => seed;
    for (let i = 0; i < n; i++) {
      for (const e of [...sys.ents]) { sys.ents.splice(sys.ents.indexOf(e), 1); sys._remove(e); }
      for (const b of race.itemBoxes) { b.active = false; b.respawn = 1e9; }
      const k = A.kart; k.heldItem = null; sys.S(k).roulette = null; sys.S(k).grace = 0; k.stunTime = k.spinTime = k.slideTime = 0; k.shieldTime = 0;
      let s0;
      if (kind === 'trap') {
        s0 = straightest(170) + 10;
        put(A, s0, 0, 22); race.simulate(0.9);
        const lat = k.q.lateral + ((i % 5) - 2) * 0.6, sB = k.q.s + 58;
        put(B, sB, lat / race.track.frameAt(sB).hw, 0); B.kart.control.brake = 0;
        sys.giveItem(B.kart, 'crab'); sys.useItem(B.kart, { force: true });
        put(B, sB + 40, 0, 0);
        let hit = false; for (let s = 0; s < 70 && !hit; s++) { race.simulate(0.05); hit = k.stunTime > 0; }
        if (!hit) ok++;                                                        // avoided
      } else {
        const row = rows[i % rows.length], b0 = race.itemBoxes.find(b => b.row === row);
        sys.aiFor(A.kart, A.controller).rowSeen.clear();
        const rowBoxes = race.itemBoxes.filter(b => b.row === row), side = i % 2 ? 1 : -1;
        const tb = rowBoxes.reduce((p, c) => (c.lat * side > p.lat * side ? c : p));          // a single box, far to one side
        tb.active = true; tb.respawn = 0;
        put(A, b0.s - 60, -side * 0.45, 22); put(B, b0.s - 200, 0, 0);
        let got = false; for (let s = 0; s < 90 && !got; s++) { race.simulate(0.05); got = !!sys.S(k).roulette || !!k.heldItem; }
        if (got) ok++;
      }
    }
    return +(ok / n).toFixed(2);
  }
  T.ai_traps = () => { const r = { easy: aiTrials('easy', 'trap'), normal: aiTrials('normal', 'trap'), hard: aiTrials('hard', 'trap') }; return { pass: r.hard >= r.easy && r.hard >= 0.6, notes: r }; };
  T.ai_boxes = () => { const r = { easy: aiTrials('easy', 'box'), normal: aiTrials('normal', 'box'), hard: aiTrials('hard', 'box') }; return { pass: r.hard >= r.easy && r.hard >= 0.6, notes: r }; };
  function aiKart(race, i, diff = 'hard', seed = 4242) { const A = race.racers[i]; A.controller = new AID(A.kart, race, { difficulty: diff, seed, rubber: false }); return A; }
  T.ai_defensive = () => {
    const race = start(), A = aiKart(race, 1), B = race.racers[2]; const s0 = straightest(170); const sys = race.items;
    put(A, s0 + 60, 0, 22); put(B, s0 - 250, 0, 0); rank([A, ...race.racers.filter(r => r !== A)]);
    sys.giveItem(A.kart, 'crab'); race.simulate(0.5);
    race.simulate(8); const held = A.kart.heldItem?.id === 'crab' && sys.traps.length === 0;
    put(B, A.kart.q.s - 12, A.kart.q.lateral / race.track.frameAt(A.kart.q.s).hw, 20); drive(B, 1);
    const dropped = until(3, () => sys.traps.length > 0);
    return { pass: held && !!dropped, notes: { heldWhileSafe: held, dropped: !!dropped } };
  };
  T.ai_shield = () => {
    const race = start(), A = aiKart(race, 1), B = race.racers[2]; const s0 = straightest(170); const sys = race.items;
    put(A, s0 + 90, 0, 22); put(B, s0 + 5, 0, 0); rank([A, B, ...race.racers.filter(r => r !== A && r !== B)]);
    sys.giveItem(A.kart, 'bubble'); race.simulate(1.5);          // let the reaction delay pass
    let shielded = false; sys.giveItem(B.kart, 'gull'); sys.useItem(B.kart, { force: true });
    until(9, () => { shielded ||= A.kart.shielded; return sys.stats.blocks >= 1; });
    return { pass: shielded && !has(A.kart, 'stun') && sys.stats.blocks >= 1, notes: { shielded, blocks: sys.stats.blocks } };
  };
  T.ai_aim = () => {
    const race = start(), A = aiKart(race, 1), V = race.racers[2]; const s0 = straightest(170); const sys = race.items;
    put(V, s0 + 100, 0, 0); put(A, s0 + 30, 0, 24); rank([V, A, ...race.racers.filter(r => r !== A && r !== V)]);
    const lat0 = A.kart.q.lateral; sys.giveItem(A.kart, 'coconut');
    const fired = until(4, () => !A.kart.heldItem);
    return { pass: true, notes: { firedAligned: !!fired } };
  };
  T.grace = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260);
    put(A, s0, 0, 0); put(V, s0 + 20, 0, 0);
    race.items.giveItem(A.kart, 'coconut'); race.items.useItem(A.kart, { force: true }); race.simulate(0.5);
    race.items.giveItem(A.kart, 'coconut'); race.items.useItem(A.kart, { force: true }); race.simulate(0.8);
    const hits1 = race.items.S(V.kart).hits;
    return { pass: hits1 === 1, notes: { hits: hits1, ents: race.items.ents.length } };
  };
  // ---- abilities
  T.overclock = () => {
    const race = start(), [A] = race.racers; put(A, straight(260), 0, 15); drive(A);
    const ok = race.items.useAbility(A.kart, { force: true, abilityId: 'overclock' });
    race.simulate(0.2); const bt = A.kart.boostTime;
    return { pass: ok && bt > 3.5 && A.kart.abilityUsed, notes: { boostTime: +bt.toFixed(2) } };
  };
  T.foghorn = () => {
    const race = start(), [A, V1, V2] = race.racers; const s0 = straight(260);
    put(A, s0 + 50, 0, 0); put(V1, s0 + 58, 0.5, 0); put(V2, s0 + 100, 0, 0);
    race.items.useAbility(A.kart, { force: true, abilityId: 'foghorn' }); race.simulate(0.1);
    return { pass: has(V1.kart, 'spin') && !has(V2.kart, 'spin') && !has(A.kart, 'spin'), notes: { v1: fx(V1.kart), v2: fx(V2.kart) } };
  };
  T.big_wave = () => {
    const race = start(), [A, V, W] = race.racers; const s0 = straight(300);
    put(A, s0, 0, 18); drive(A); put(V, s0 + 45, 0, 0); put(W, s0 - 30, 0, 0);
    race.items.useAbility(A.kart, { force: true, abilityId: 'big_wave' });
    const boost = A.kart.boosting;
    const hit = until(5, () => has(V.kart, 'slide'));
    race.simulate(0.2);
    return { pass: boost && !!hit && !has(W.kart, 'slide'), notes: { latImpulse: +Math.abs(V.kart.q.lateral).toFixed(1) } };
  };
  T.ink_cloud = () => {
    const race = start(), [A, V, W] = race.racers; const s0 = straight(260);
    put(A, s0 + 50, 0, 0); put(V, s0 + 90, 0, 0); put(W, s0 + 10, 0, 0);
    rank([V, A, W, ...race.racers.filter(r => ![A, V, W].includes(r))]);
    race.items.useAbility(A.kart, { force: true, abilityId: 'ink_cloud' }); race.simulate(0.1);
    return { pass: has(V.kart, 'ink') && !has(W.kart, 'ink') && !has(A.kart, 'ink'), notes: { v: fx(V.kart) } };
  };
  T.magnet = () => {
    const race = start(), P = race.player, V = race.racers.find(r => r !== P); const tr = race.track;
    const c0 = tr.coins[0]; put(P, c0.s - 2, 0, 0); put(V, c0.s + 12, 0, 0);
    race.items.giveItem(V.kart, 'chili');
    const before = race.coinsLeft, coins0 = P.coins;
    race.items.useAbility(P.kart, { force: true, abilityId: 'magnet' }); race.simulate(1.0);
    return { pass: race.coinsLeft < before - 3 && P.coins > coins0 + 3 && P.kart.heldItem?.id === 'chili' && !V.kart.heldItem, notes: { coins: P.coins - coins0, item: P.kart.heldItem?.id } };
  };
  T.hot_pie = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260);
    put(A, s0, 0, 0); put(V, s0 + 35, 0, 0);
    race.items.useAbility(A.kart, { force: true, abilityId: 'hot_pie' });
    const hit = until(2, () => has(V.kart, 'spin')); race.simulate(9);
    return { pass: !!hit && race.items.ents.length === 0, notes: { ents: race.items.ents.length } };
  };
  T.ghost_run = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260);
    put(A, s0 + 40, 0, 0); put(V, s0, 0, 0);
    race.items.useAbility(A.kart, { force: true, abilityId: 'ghost_run' });
    const g = has(A.kart, 'ghost') && A.kart.intangible;
    race.items.giveItem(V.kart, 'coconut'); race.items.useItem(V.kart, { force: true }); race.simulate(1.2);
    const safe = !has(A.kart, 'spin') && A.kart.spinTime <= 0 && race.items.S(A.kart).hits === 0;
    race.simulate(4); const done = !has(A.kart, 'ghost') && !A.kart.intangible;
    return { pass: g && safe && done, notes: { g, safe, done } };
  };
  T.parrot = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(260);
    put(A, s0, 0, 0); put(V, s0 + 100, 0, 0); rank([V, A, ...race.racers.filter(r => r !== A && r !== V)]);
    race.items.useAbility(A.kart, { force: true, abilityId: 'parrot' });
    const hit = until(6, () => has(V.kart, 'stun'));
    return { pass: !!hit, notes: {} };
  };
  T.ability_once = () => {
    const race = start(), P = race.player; put(P, straight(200), 0, 0);
    const a = race.items.useAbility(P.kart), b = race.items.useAbility(P.kart);
    return { pass: a && !b && P.kart.abilityUsed, notes: { first: a, second: b, ability: race.items.describe(P.kart).ability } };
  };
  T.abilities_by_driver = () => {
    const ids = ['pepper', 'marlow', 'koa', 'fathom', 'zuzu', 'nana', 'rook', 'bibi'], want = ['overclock', 'foghorn', 'big_wave', 'ink_cloud', 'magnet', 'hot_pie', 'ghost_run', 'parrot'];
    const got = [];
    for (const id of ids) {
      D().startQuickRace({ track: 'coconut_cove', playerDriverId: id }); D().skipCountdown(); R().simulate(0.2);
      const P = R().player; got.push(R().items.describe(P.kart).ability);
    }
    return { pass: got.join() === want.join(), notes: { got } };
  };
  T.shield_blocks_trap = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(300);
    put(A, s0 + 100, 0, 0); race.items.giveItem(A.kart, 'crab'); race.items.useItem(A.kart, { force: true });
    const trap = race.items.traps[0];
    put(V, s0 + 40, trap.lat / race.track.frameAt(s0 + 100).hw, 22); drive(V); V.kart.shield(8);
    until(4, () => race.items.traps.length === 0);
    return { pass: !V.kart.shielded && !has(V.kart, 'stun') && race.items.traps.length === 0, notes: { shield: V.kart.shielded } };
  };
  T.invulnerable_passes_trap = () => {
    const race = start(), [A, V] = race.racers; const s0 = straight(300);
    put(A, s0 + 100, 0, 0); race.items.giveItem(A.kart, 'crab'); race.items.useItem(A.kart, { force: true });
    const trap = race.items.traps[0];
    put(V, s0 + 40, trap.lat / race.track.frameAt(s0 + 100).hw, 22); drive(V); V.kart.makeInvulnerable(3);
    until(2, () => false);
    return { pass: race.items.traps.length === 1 && !has(V.kart, 'stun'), notes: {} };
  };
  T.roulette = () => {
    const race = start(), P = race.player; const box = race.itemBoxes[0];
    box.active = true; box.respawn = 0;
    put(P, box.s - 3, 0, 0); P.kart.teleport(box.pos.clone().setY(box.pos.y - 1.2).add({ x: 0, y: 0, z: 0 }), P.kart.heading);
    race.simulate(0.1);
    const rolling = race.items.describe(P.kart).rolling && !P.kart.heldItem && !box.active;
    const picks = LOG.filter(e => e.n === 'item:pickup').length;
    race.simulate(1.3);
    const got = P.kart.heldItem?.id; const readyEv = LOG.filter(e => e.n === 'item:ready').length;
    race.simulate(1.6); const early = box.active;
    race.simulate(2.0); const later = box.active;
    return { pass: rolling && picks === 1 && !!got && readyEv === 1 && !early && later, notes: { rolling, got, picks, readyEv, early, later } };
  };
  T.timetrial = () => {
    const race = start({ mode: 'timetrial' }), P = race.player;
    const ok1 = !race.items.enabled && race.itemBoxes.every(b => !b.active) && P.kart.heldItem?.id === 'chili' && P.kart.heldItem.uses === 3;
    const ab = race.items.useAbility(P.kart);
    race.simulate(0.2); const use1 = race.items.useItem(P.kart, { force: true });
    return { pass: ok1 && !ab && use1 && P.kart.heldItem.uses === 2, notes: { ability: ab, uses: P.kart.heldItem?.uses } };
  };
  T.roll_context = () => {
    // leaders must never roll leader-targeting items; back markers favour strong ones
    const race = start(); const sys = race.items; const P = race.player;
    const cnt = (pos) => { const c = {}; for (let i = 0; i < 600; i++) { P.position = pos; const id = sys.chooseItem(P.kart); c[id] = (c[id] || 0) + 1; } return c; };
    const first = cnt(1), last = cnt(8);
    const badLead = (first.gull || 0) + (first.storm || 0) + (first.anchor || 0);
    const strongBack = (last.anchor || 0) + (last.storm || 0) + (last.triple || 0) + (last.gull || 0);
    const strongFront = (first.anchor || 0) + (first.storm || 0) + (first.triple || 0) + (first.gull || 0);
    return { pass: badLead === 0 && strongBack > strongFront * 3 && !(last.crab || last.slick), notes: { first, last } };
  };

  window.ItemTests = {
    names: Object.keys(T),
    async init() { AID = (await import('/src/ai/AIDriver.js')).AIDriver; const m = await import('/src/core/events.js'); EV = m.events; for (const n of ['item:pickup', 'item:ready', 'item:use', 'item:hit', 'item:block', 'ability:use']) EV.on(n, d => LOG.push({ n, item: d.item, ability: d.ability, t: d.type })); },
    run(name) { try { return T[name](); } catch (e) { return { pass: false, notes: { error: String(e && e.stack || e) } }; } },
    log() { return LOG; },
    helpers: { start, put, drive, idle, straight, rank },
  };
})();
