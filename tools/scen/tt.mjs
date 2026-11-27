// Time trial: record + ghost saved, ghost replays on the second run.
export default async function (t) {
  const tag = process.env.TAG || 't';
  await t.open('mute=1&quality=low');
  await t.eval(() => window.__game.debug.save.reset());
  await t.eval(() => window.__game.debug.flow.startTimeTrial('coconut_cove'));
  await t.wait(800);
  t.check(await t.screen() === 'race', 'tt race started');
  let s = await t.state();
  t.log('racers', s.race.racers.length, 'items', JSON.stringify(s.race.items || null), 'racer item', s.race.racers[0].item);
  await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); });
  await t.wait(2500);
  await t.shot(`${tag}-50-tt-hud`);
  await t.eval(() => window.__game.debug.simulate(300));
  await t.waitFor(() => window.__game.race && window.__game.race.results, 60000);
  await t.wait(1500);
  await t.shot(`${tag}-51-tt-results`);
  let sv = await t.eval(() => window.__game.debug.save.get());
  const g1 = sv.ghosts.coconut_cove;
  t.log('record', JSON.stringify(sv.records.coconut_cove.tt), 'ghost n', g1?.n, 'data len', g1?.data?.length, 'time', g1?.time);
  t.check(!!g1 && g1.n > 100, 'ghost saved');
  t.check(sv.records.coconut_cove.tt.time > 0, 'record saved');
  // second run: ghost should appear
  await t.eval(() => document.querySelector('.rs-btns .mbtn').click()); await t.wait(1200);
  const gp = await t.eval(() => !!window.__game.race.__tt?.gp);
  t.check(gp, 'ghost player present on retry');
  await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); });
  await t.wait(1500);
  await t.eval(() => window.__game.debug.simulate(22));
  await t.wait(1500);
  await t.shot(`${tag}-52-ghost`);
  const info = await t.eval(() => { const r = window.__game.race, gpl = r.__tt.gp; const p = r.player; return { t: r.time, gap: gpl.gapAt(p.dist, r.time), ghostVisible: gpl.model.group.visible, gpos: gpl.model.group.position.toArray(), ppos: p.kart.pos.toArray() }; });
  t.log('ghost info', info);
  await t.eval(() => window.__game.debug.simulate(300));
  await t.waitFor(() => window.__game.race && window.__game.race.results, 60000);
  await t.wait(1500);
  sv = await t.eval(() => window.__game.debug.save.get());
  t.log('record2', JSON.stringify(sv.records.coconut_cove.tt), 'ghost time', sv.ghosts.coconut_cove?.time);
  await t.shot(`${tag}-53-tt-results2`);
}
