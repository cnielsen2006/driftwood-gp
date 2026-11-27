export default async function (t) {
  const tag = process.env.TAG || 'q';
  await t.open('mute=1&quality=low');
  await t.eval(() => window.__game.debug.save.reset());
  // title -> mode -> quick -> track (coconut default) -> next -> select -> go
  await t.key('Enter'); await t.key('ArrowRight'); await t.key('Enter'); await t.wait(500);
  // set laps to 1 using the stepper: focus laps then left twice
  await t.eval(() => document.querySelector('[data-key=laps]').focus());
  await t.key('ArrowLeft'); await t.key('ArrowLeft');
  await t.eval(() => document.querySelector('[data-key=next]').focus());
  await t.key('Enter'); await t.wait(1200);
  t.check(await t.screen() === 'select', 'select after next');
  await t.eval(() => document.querySelector('[data-key=go]').click()); await t.wait(1500);
  t.check(await t.screen() === 'race', 'race started');
  let s = await t.state();
  t.log('racers', s.race.racers.map(r => r.name).join(','), 'laps', s.race.laps);
  await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); });
  await t.wait(2000);
  await t.shot(`${tag}-30-race`);
  await t.eval(() => window.__game.debug.simulate(80));
  await t.waitFor(() => window.__game.race && window.__game.race.results, 60000);
  await t.wait(1800);
  s = await t.state();
  t.log('coins after', s.coins);
  await t.shot(`${tag}-31-results`);
  t.log('save', await t.eval(() => { const g = window.__game.debug.save.get(); return { coins: g.coins, stats: g.stats, rec: g.records }; }));
}
