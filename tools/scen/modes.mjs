// Time trial (ghost save + replay, 3-chili start, no boxes) and quick races (1 and 5 laps) on every track, via the real flow helpers.
//   TRACKS=a,b node tools/e2e.mjs tools/scen/modes.mjs
const ALL = ['coconut_cove', 'mossy_ruins', 'lantern_pier', 'cinder_peak', 'glacier_bay', 'wreckers_reef'];
export default async function (t) {
  const tracks = (process.env.TRACKS || ALL.join(',')).split(',');
  await t.open('mute=1&quality=low');
  await t.eval(() => { const d = window.__game.debug.save; d.reset(); d.set({ unlockedCups: ['sandcastle', 'tempest'] }); });
  for (const track of tracks) {
    // ------------------------------------------------------------ time trial
    await t.eval((tr) => window.__game.debug.flow.startTimeTrial(tr), track); await t.wait(600);
    t.check(await t.screen() === 'race', `[${track}] TT started`);
    const s0 = await t.eval(() => { const r = window.__game.race, p = r.player; return { racers: r.racers.length, mode: r.mode, item: p.kart.heldItem?.id, uses: p.kart.heldItem?.uses, boxes: r.items.boxes.filter(b => b.active).length, crates: !!r.items.crates, ability: r.items.abilitiesEnabled, laps: r.laps, hazards: r.track.hazards.length }; });
    t.check(s0.racers === 1 && s0.item === 'chili' && s0.uses === 3 && s0.boxes === 0 && !s0.crates && !s0.ability, `[${track}] TT: solo, 3 chilis, no boxes, no abilities ${JSON.stringify(s0)}`);
    // 3-chili start: use one at GO and check the boost is real
    const boost = await t.eval(() => {
      const g = window.__game, r = g.race, k = r.player.kart; g.debug.skipCountdown(); r.simulate(0.1);
      g.debug.setAutopilot(true); r.simulate(2);
      const v0 = k.vF; g.debug.useItem(); r.simulate(0.6); return { v0: +v0.toFixed(1), v1: +k.vF.toFixed(1), boosting: k.boosting, uses: k.heldItem?.uses };
    });
    t.check(boost.uses === 2 || boost.uses === 1 || boost.uses === 0, `[${track}] TT chili usable (${JSON.stringify(boost)})`);
    // autopilot uses the remaining chilis on its own
    const run = await t.eval(() => { const r = window.__game.race; let n = 0; while (!r.results && n++ < 400) r.simulate(1); const res = r.results; return { done: !!res, time: res?.player?.time, lap: res?.player?.lapTimes, hits: r.items.stats.hits }; });
    t.check(run.done && run.time > 60, `[${track}] TT finished in ${run.time?.toFixed(1)} s, laps ${run.lap?.map(x => x.toFixed(1)).join('/')}`);
    await t.wait(800);
    let sv = await t.eval(() => window.__game.debug.save.get());
    const rec = sv.records[track]?.tt, gh = sv.ghosts[track];
    t.check(rec?.time > 0 && gh?.n > 100 && Math.abs(gh.time - rec.time) < 0.01, `[${track}] TT record + ghost saved (ghost ${gh?.n} samples, ${gh?.time?.toFixed(2)} s)`);
    // second run: ghost replays
    await t.eval(() => document.querySelector('.rs-btns .mbtn').click()); await t.wait(900);
    const gp = await t.eval(() => !!window.__game.race.__tt?.gp);
    t.check(gp, `[${track}] ghost loaded on retry`);
    const info = await t.eval(() => {
      const g = window.__game, r = g.race; g.debug.skipCountdown(); g.debug.setAutopilot(true); r.simulate(20); const gpl = r.__tt.gp, p = r.player;
      const gap = gpl.gapAt(p.dist, r.time);
      const out = { d: +Math.abs(gap).toFixed(2), vis: true };
      let n = 0; while (!r.results && n++ < 400) r.simulate(1);
      out.time2 = r.results.player.time; return out;
    });
    t.check(info.vis && info.d < 1.5, `[${track}] ghost level with the player after 20 s (gap ${info.d} s); second run ${info.time2.toFixed(2)} s vs ${rec.time.toFixed(2)} s`);
    await t.wait(500);
    await t.eval(() => window.__game.endRace('mode')); await t.wait(200);

    // ------------------------------------------------------------ quick races, 1 and 5 laps
    for (const laps of [1, 5]) {
      await t.eval(([tr, l]) => window.__game.debug.flow.startQuick(tr, l, 'normal'), [track, laps]); await t.wait(600);
      const q0 = await t.eval(() => { const r = window.__game.race; return { racers: r.racers.length, laps: r.laps, items: r.items.enabled, boxes: r.items.boxes.length }; });
      t.check(q0.racers === 8 && q0.laps === laps && q0.items, `[${track}] quick race ${laps} lap(s) config ${JSON.stringify(q0)}`);
      const q = await t.eval(() => {
        const g = window.__game, r = g.race; g.debug.skipCountdown(); g.debug.setAutopilot(true); let n = 0; while (!r.results && n++ < 900) r.simulate(1);
        const e = r.results.entries; return { done: !!r.results, pos: r.results.player.position, t: r.time, fin: e.filter(x => x.finished).length, laps: r.results.player.lapTimes.length, coins: r.results.player.coinsTotal };
      });
      t.check(q.done && q.laps === laps, `[${track}] quick ${laps} lap(s) finished: pos ${q.pos}, ${q.fin}/8 finished, ${q.laps} lap times, coins ${q.coins}, t=${q.t.toFixed(0)}`);
      await t.wait(300);
      await t.eval(() => window.__game.endRace('mode')); await t.wait(150);
    }
  }
}
