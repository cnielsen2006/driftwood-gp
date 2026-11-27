// Robustness: pause / resume / restart / quit at every race phase, resize, hidden tab, huge dt, finishing with an item / mid-air /
// last, DNF timeouts, rapid restarts with no GPU growth.   TRACKS=a,b node tools/e2e.mjs tools/scen/robust.mjs
const ALL = ['coconut_cove', 'mossy_ruins', 'lantern_pier', 'cinder_peak', 'glacier_bay', 'wreckers_reef'];
export default async function (t) {
  const tracks = (process.env.TRACKS || ALL.join(',')).split(',');
  const first = tracks[0];
  await t.open('mute=1&quality=low');
  await t.eval(() => window.__game.debug.save.reset());
  const G = () => t.eval(() => window.__game.debug.gpu());
  const start = (track, laps = 1, extra = {}) => t.eval(([track, laps, extra]) => { window.__game.startRace({ track, laps, difficulty: 'normal', ...extra }); return true; }, [track, laps, extra]);
  const st = () => t.eval(() => { const g = window.__game, r = g.race; return { paused: g.paused, screen: g.screen, phase: r?.phase, time: r?.time, cd: r?.cdRemaining, steps: r?.simSteps, results: !!r?.results }; });
  const audioState = () => t.eval(async () => (await import('/src/core/audio.js')).audio.debugState());

  // ---------------------------------------------------------------- phases
  await start(first, 2); await t.wait(500);
  let a = await st();
  t.check(a.phase === 'countdown', 'countdown phase at start');
  await t.key('Escape', 300);
  let b = await st();
  t.check(b.paused && b.screen === 'race', 'Esc pauses during countdown');
  await t.wait(700);
  let c = await st();
  t.check(c.cd === b.cd && c.steps === b.steps, 'sim frozen while paused (countdown)');
  t.check((await audioState()).contextState !== 'running', 'audio suspended while paused');
  await t.key('Escape', 300);
  t.check(!(await st()).paused, 'Esc resumes');
  await t.wait(700);
  t.check((await st()).cd < b.cd, 'countdown continues after resume');
  t.check((await audioState()).contextState === 'running', 'audio running after resume');
  // restart during countdown
  await t.eval(() => window.__game.pause()); await t.click('Restart race'); await t.wait(600);
  a = await st(); t.check(a.phase === 'countdown' && !a.paused && a.screen === 'race', 'restart from pause during countdown');
  // mid-race
  await t.eval(() => { window.__game.debug.skipCountdown(); }); await t.wait(1500);
  t.check((await st()).phase === 'racing', 'racing');
  await t.eval(() => window.__game.debug.setAutopilot(true));
  await t.wait(800);
  await t.key('KeyP', 300);
  b = await st(); t.check(b.paused, 'P pauses mid-race');
  await t.wait(600); c = await st(); t.check(c.time === b.time, 'race clock frozen while paused');
  // pressing R while paused must not queue a respawn
  await t.page.keyboard.press('KeyR'); await t.wait(100);
  await t.key('KeyP', 600);
  t.check(!(await t.eval(() => window.__game.race.player.kart.respawnT >= 0)), 'R pressed while paused does not respawn after resume');
  // roulette
  await t.eval(() => { const r = window.__game.race, k = r.player.kart; r.items.S(k).roulette = { t: 0, dur: 1.2, shown: 'chili', tick: 0, n: 0 }; });
  await t.wait(200); await t.eval(() => window.__game.pause()); await t.wait(1500);
  t.check(await t.eval(() => !!window.__game.race.items.rouletteOf(window.__game.race.player.kart)), 'roulette frozen while paused');
  await t.eval(() => window.__game.resume()); await t.wait(1800);
  t.check(await t.eval(() => !window.__game.race.items.rouletteOf(window.__game.race.player.kart) && !!window.__game.race.player.kart.heldItem), 'roulette completes after resume and gives an item');
  // stunned
  await t.eval(() => window.__game.race.player.kart.hit({ type: 'spin', duration: 1.6, force: true })); await t.wait(300);
  await t.eval(() => window.__game.pause()); await t.wait(600);
  const spin1 = await t.eval(() => window.__game.race.player.kart.spinTime);
  await t.wait(600); const spin2 = await t.eval(() => window.__game.race.player.kart.spinTime);
  t.check(spin1 === spin2 && spin1 > 0, 'spin timer frozen while paused');
  await t.eval(() => window.__game.resume()); await t.wait(1500);
  t.check(await t.eval(() => window.__game.race.player.kart.spinTime <= 0), 'spin ends after resume');
  // quit from pause (race, not cup)
  await t.eval(() => window.__game.pause()); await t.click('Quit'); await t.wait(500);
  t.check(await t.eval(() => !!document.querySelector('.modal .mbtn')), 'quit asks for confirmation');
  await t.click('Quit race'); await t.wait(800);
  b = await st(); t.check(b.screen === 'mode' && !b.paused, 'quit from pause -> mode screen');
  t.check((await audioState()).contextState === 'running', 'audio running after quitting from pause');
  t.check(await t.eval(() => !window.__game.race), 'race disposed after quit');

  // ---------------------------------------------------------------- results screen: pause ignored, buttons work
  await start(first, 1); await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); window.__game.debug.simulate(300); });
  await t.waitFor(() => window.__game.race && window.__game.race.results, 20000); await t.wait(1500);
  await t.key('Escape', 300); t.check(!(await st()).paused, 'Esc on the results screen does not open the pause menu');
  await t.click('Race again'); await t.wait(700);
  a = await st(); t.check(a.phase === 'countdown' && a.screen === 'race', 'Race again from results');
  await t.eval(() => window.__game.endRace('mode')); await t.wait(400);

  // ---------------------------------------------------------------- resize / hidden tab / huge dt
  await start(first, 1); await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); }); await t.wait(800);
  for (const [w, h] of [[800, 450], [1920, 1080], [500, 900], [1280, 720]]) {
    await t.page.setViewportSize({ width: w, height: h }); await t.wait(400);
    const sz = await t.eval(() => { const g = window.__game, c = g.canvas, r = g.race; return { cw: c.width, ch: c.height, aspect: r.camera.camera.aspect, w: innerWidth, h: innerHeight, hud: !!document.querySelector('.hud, #hud, .hud-root') }; });
    t.check(Math.abs(sz.aspect - sz.w / sz.h) < 0.01 && sz.cw > 0 && sz.ch > 0, `resize ${w}x${h}: aspect ${sz.aspect.toFixed(2)} canvas ${sz.cw}x${sz.ch}`);
  }
  await t.eval(() => { Object.defineProperty(document, 'hidden', { configurable: true, get: () => true }); document.dispatchEvent(new Event('visibilitychange')); });
  t.check((await st()).paused, 'hidden tab auto-pauses a live race');
  await t.eval(() => { Object.defineProperty(document, 'hidden', { configurable: true, get: () => false }); document.dispatchEvent(new Event('visibilitychange')); window.__game.resume(); });
  const before = await t.eval(() => window.__game.race.time);
  await t.eval(() => { const g = window.__game; g._last -= 20000; });          // pretend 20 s passed between frames
  await t.wait(400);
  const after = await t.eval(() => window.__game.race.time);
  t.check(after - before < 3, `huge frame gap does not fast-forward the race (${(after - before).toFixed(2)} s advanced)`);
  const k = await t.eval(() => { const r = window.__game.race.player.kart; return { ok: isFinite(r.pos.x) && isFinite(r.pos.y) && isFinite(r.pos.z), v: r.vF }; });
  t.check(k.ok, 'kart state finite after huge dt');
  await t.eval(() => window.__game.endRace('mode')); await t.wait(300);

  // ---------------------------------------------------------------- finishing while holding an item / mid-air / last / DNF
  for (const track of tracks) {
    await start(track, 1);
    const L = await t.eval(() => window.__game.race.track.length);
    await t.eval(() => { window.__game.debug.skipCountdown(); window.__game.debug.setAutopilot(true); window.__game.debug.simulate(20); });
    // hold an item, be in the air as the line is crossed
    const air = await t.eval((L) => {
      const g = window.__game, d = g.debug, r = g.race, k = r.player.kart;
      d.giveItem('coconut'); d.placePlayer(L - 14, 0, 26); k.launch(11);
      const res = { item: !!k.heldItem };
      d.simulate(0.2); res.air = !k.grounded;
      d.simulate(3);
      return { ...res, finished: r.player.finished, held: k.heldItem?.id ?? null, phase: r.phase };
    }, L);
    t.check(air.finished && air.phase === 'finished', `[${track}] finished mid-air while holding an item (airborne=${air.air}, held=${air.item}->${air.held})`);
    // AI DNF: results come after the timeout, DNF rows are correct
    const res = await t.eval(() => {
      const r = window.__game.race, d = window.__game.debug; let n = 0;
      while (!r.results && n++ < 200) d.simulate(0.5);
      const e = r.results.entries;
      return { built: !!r.results, t: r.time, entries: e.map(x => [x.position, x.finished, x.time == null ? null : +x.time.toFixed(1), x.points]), pos: r.results.player.position, finishTimer: r.finishTimer };
    });
    const dnf = res.entries.filter(x => !x[1]).length;
    t.check(res.built && res.entries.length === 8 && new Set(res.entries.map(x => x[0])).size === 8, `[${track}] results built (${res.entries.filter(x => x[1]).length} finished, ${dnf} DNF, player ${res.pos})`);
    t.check(res.entries.every(x => x[1] ? x[2] != null : x[2] == null), `[${track}] DNF rows have no time, finishers do`);
    t.check(res.finishTimer <= 15.1, `[${track}] results lock in at the post-finish timeout (${res.finishTimer.toFixed(1)} s)`);
    // ordering: finishers first by time, then DNFs
    const fin = res.entries.filter(x => x[1]).map(x => x[2]);
    t.check(fin.every((v, i) => i === 0 || v >= fin[i - 1]) && res.entries.slice(0, fin.length).every(x => x[1]), `[${track}] finishers ranked ahead of DNFs, by time`);
    // last place: stand still until everyone else is done, then finish last
    await start(track, 1);
    const last = await t.eval(() => {
      const g = window.__game, d = g.debug, r = g.race; d.skipCountdown();
      let n = 0; while (r.racers.filter(x => !x.isPlayer).some(x => !x.finished) && n++ < 400) d.simulate(1);
      const others = r.racers.filter(x => !x.isPlayer).every(x => x.finished), res0 = !!r.results;
      d.setAutopilot(true); n = 0; while (!r.player.finished && n++ < 400) d.simulate(1);
      d.simulate(1);
      return { others, res0, finished: r.player.finished, pos: r.results?.player.position, built: !!r.results };
    });
    t.check(last.others && !last.res0 && last.finished && last.built && last.pos === 8, `[${track}] last-place finish: results only after the player finishes (pos ${last.pos})`);
    await t.eval(() => window.__game.endRace('mode')); await t.wait(200);
  }

  // ---------------------------------------------------------------- rapid restarts: no GPU resource growth
  for (const track of tracks) {
    await start(track, 1); await t.wait(400);
    const g0 = await G();
    for (let i = 0; i < 10; i++) { await t.eval(() => window.__game.restartRace()); await t.eval(() => window.__game.debug.simulate(0.3)); await t.wait(120); }
    await t.wait(400);
    const g1 = await G();
    // quit + start again as well
    await t.eval(() => window.__game.endRace('mode')); await t.wait(200);
    await start(track, 1); await t.wait(400);
    const g2 = await G();
    t.log(track, JSON.stringify({ g0: [g0.geometries, g0.textures, g0.programs], g1: [g1.geometries, g1.textures, g1.programs], g2: [g2.geometries, g2.textures, g2.programs] }));
    t.check(g1.geometries <= g0.geometries + 2 && g1.textures <= g0.textures + 1 && g2.geometries <= g0.geometries + 2 && g2.textures <= g0.textures + 1, `[${track}] 10 rapid restarts: geometries ${g0.geometries}->${g1.geometries}->${g2.geometries}, textures ${g0.textures}->${g1.textures}->${g2.textures}`);
    t.check(g1.programs <= g0.programs + 6, `[${track}] shader programs stable (${g0.programs}->${g1.programs})`);
    await t.eval(() => window.__game.endRace('mode')); await t.wait(200);
  }
}
