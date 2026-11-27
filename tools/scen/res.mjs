export default async function (t) {
  await t.open('mute=1&nocredit=1');
  await t.eval(() => window.__game.debug.save.reset());
  await t.eval(() => window.__game.showScreen('settings', { from: 'title' }, true)); await t.wait(600);
  const before = await t.eval(() => window.__game.renderer.getPixelRatio());
  await t.eval(() => document.querySelector('[data-key="res-0.5"]').click()); await t.wait(300);
  t.check(await t.eval(() => window.__game.renderer.getPixelRatio()) === 0.5, `resolution scale applies (${before} -> 0.5)`);
  await t.eval(() => document.querySelector('[data-key=shadows-false]').click()); await t.wait(200);
  await t.page.reload({ waitUntil: 'load' }); await t.waitFor(() => window.__game && window.__game.ready); await t.wait(400);
  t.check(await t.eval(() => window.__game.renderer.shadowMap.enabled) === false && await t.eval(() => window.__game.renderer.getPixelRatio()) === 0.5, 'settings persist and apply at boot');
  // shadows really off in a race: quality.shadows follows renderer flag
  await t.eval(() => window.__game.debug.startQuickRace({ track: 'coconut_cove', laps: 1 })); await t.wait(600);
  t.check(await t.eval(() => window.__game.race.quality.shadows) === false, 'race starts with shadows off');
  await t.eval(() => window.__game.debug.save.reset()); await t.wait(200);
  t.check(await t.eval(() => window.__game.renderer.shadowMap.enabled) === true, 'reset restores default shadows');
}
