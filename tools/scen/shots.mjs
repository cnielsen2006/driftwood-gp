// Screenshot every screen at the current viewport (use TAG env to name, e.g. TAG=d720 / m450 / p390). Uses the UI path (keyboard + eval clicks).
export default async function (t) {
  const tag = process.env.TAG || 's';
  const click = (k) => t.eval((key) => document.querySelector(`[data-key="${key}"]`)?.click(), k);
  await t.open('mute=1&quality=low&nocredit=1' + (process.env.EXTRA || ''));
  await t.eval(() => { const d = window.__game.debug.save; d.reset(); d.grantCoins(2500); });
  await t.eval(() => window.__game.showScreen('title', undefined, true)); await t.wait(900);
  await t.shot(`${tag}-title`);
  await click('play'); await t.wait(700); await t.shot(`${tag}-mode`);
  await click('quick'); await t.wait(900); await t.shot(`${tag}-quick`);
  await t.eval(() => window.__game.showScreen('tracks', { mode: 'tt' }, true)); await t.wait(700); await t.shot(`${tag}-tt`);
  await t.eval(() => window.__game.showScreen('cups', undefined, true)); await t.wait(700); await t.shot(`${tag}-cups`);
  await click('cup-sandcastle'); await t.wait(700); await t.shot(`${tag}-diff`);
  await click('diff-normal'); await t.wait(1500); await t.shot(`${tag}-select`);
  await t.eval(() => document.querySelector('[data-key=tab-drivers]').click()); await t.wait(1200); await t.shot(`${tag}-select-drivers`);
  await click('go'); await t.wait(1000); await t.shot(`${tag}-intro`);
  await t.eval(() => { window.__game.meta.quitCup(); window.__game.showScreen('garage', undefined, true); }); await t.wait(1500); await t.shot(`${tag}-garage`);
  await t.eval(() => document.querySelector('[data-key=kart-tide_runner]').focus()); await t.wait(700); await t.shot(`${tag}-garage-locked`);
  await t.eval(() => window.__game.showScreen('settings', { from: 'title' }, true)); await t.wait(800); await t.shot(`${tag}-settings`);
  await click('ctl-Gamepad'); await t.wait(400); await t.shot(`${tag}-settings-pad`);
  await click('reset'); await t.wait(500); await t.shot(`${tag}-reset-confirm`); await t.key('Escape');
  // race: hud, pause, results
  await t.eval(() => window.__game.debug.startQuickRace({ track: 'coconut_cove', laps: 1, autopilot: true })); await t.wait(500);
  await t.eval(() => window.__game.debug.skipCountdown()); await t.wait(2500); await t.shot(`${tag}-race`);
  await t.key('Escape'); await t.wait(600); await t.shot(`${tag}-pause`);
  await t.eval(() => [...document.querySelectorAll('.pause .mbtn')].find(b => /Settings/.test(b.textContent))?.click()); await t.wait(500); await t.shot(`${tag}-pause-settings`);
  await t.key('Escape'); await t.wait(400);
  await t.eval(() => window.__game.debug.simulate(120)); await t.waitFor(() => window.__game.race?.results, 60000); await t.wait(1800); await t.shot(`${tag}-results`);
  await t.eval(() => window.__game.endRace('title')); await t.wait(300);
  // time trial results
  await t.eval(() => window.__game.debug.flow.startTimeTrial('coconut_cove')); await t.wait(500);
  await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); window.__game.debug.simulate(200); });
  await t.waitFor(() => window.__game.race?.results, 60000); await t.wait(1800); await t.shot(`${tag}-tt-results`);
}
