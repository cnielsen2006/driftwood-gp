// Save robustness, reset via UI, quit-mid-cup forfeit, locked clicks, autostart bypass.
export default async function (t) {
  const KEY = 'driftwood-gp-save-v1';
  await t.open('mute=1&quality=low');
  // ---- corrupt JSON
  await t.eval((k) => localStorage.setItem(k, '{not json'), KEY);
  await t.page.reload({ waitUntil: 'load' }); await t.waitFor(() => window.__game && window.__game.ready); await t.wait(300);
  let sv = await t.eval(() => window.__game.debug.save.get());
  t.check(sv.coins === 0 && sv.owned.karts.length === 1 && (await t.screen()) === 'title', 'corrupt JSON -> fresh profile, title shown');
  t.check(await t.eval((k) => localStorage.getItem(k + '.corrupt') === '{not json', KEY), 'corrupt save backed up');
  // ---- weird but valid JSON
  await t.eval((k) => localStorage.setItem(k, JSON.stringify({ v: 1, coins: 'lots', owned: { karts: ['tide_runner', 'bogus'], drivers: 7 }, selected: { kart: 'jet_shell', driver: 'nope' }, upgrades: { tide_runner: { speed: 99, accel: -3, handling: 2.7 }, bogus: {} }, cups: { sandcastle: { hard: { best: 2 }, easy: { best: 50 } }, nope: {} }, settings: { master: 7, resScale: 3, shadows: 'x' }, ghosts: { coconut_cove: { data: 'AAAA', time: 5, n: 1 } } })), KEY);
  await t.page.reload({ waitUntil: 'load' }); await t.waitFor(() => window.__game && window.__game.ready); await t.wait(300);
  sv = await t.eval(() => window.__game.debug.save.get());
  t.log('sanitised', JSON.stringify({ coins: sv.coins, owned: sv.owned, selected: sv.selected, upgrades: sv.upgrades, cups: sv.cups, settings: sv.settings, ghosts: Object.keys(sv.ghosts) }));
  t.check(sv.coins === 0 && sv.owned.karts.includes('tide_runner') && !sv.owned.karts.includes('bogus') && sv.selected.kart === 'dune_hopper' && sv.upgrades.tide_runner.speed === 4 && sv.upgrades.tide_runner.accel === 0 && sv.upgrades.tide_runner.handling === 2 && sv.cups.sandcastle.hard.trophy === 'silver' && sv.cups.sandcastle.easy.best === 8 && sv.settings.master === 1 && sv.settings.resScale === 1 && Object.keys(sv.ghosts).length === 0, 'invalid values sanitised');
  // ---- newer version save refused gracefully
  await t.eval((k) => localStorage.setItem(k, JSON.stringify({ v: 99, coins: 5 })), KEY);
  await t.page.reload({ waitUntil: 'load' }); await t.waitFor(() => window.__game && window.__game.ready);
  t.check((await t.eval(() => window.__game.debug.save.get())).coins === 0, 'future-version save falls back to defaults');

  // ---- reset via the settings UI
  await t.eval(() => { const d = window.__game.debug.save; d.grantCoins(777); d.set({ unlockedCups: ['sandcastle', 'tempest'] }); });
  await t.eval(() => window.__game.showScreen('settings', { from: 'title' }, true)); await t.wait(600);
  await t.eval(() => document.querySelector('[data-key=reset]').click()); await t.wait(500);
  t.check(await t.eval(() => !!document.querySelector('.modal-card')), 'confirm dialog shown');
  t.log('modal focus', await t.focused());
  await t.key('Escape'); await t.wait(400);
  t.check((await t.eval(() => window.__game.debug.save.get())).coins === 777, 'Esc cancels the reset');
  await t.eval(() => document.querySelector('[data-key=reset]').click()); await t.wait(400);
  await t.key('ArrowRight'); await t.shot('misc-reset-modal'); await t.key('Enter'); await t.wait(500);
  sv = await t.eval(() => window.__game.debug.save.get());
  t.check(sv.coins === 0 && sv.unlockedCups.length === 1, 'reset wipes the profile');

  // ---- locked clicks give feedback, change nothing
  await t.eval(() => window.__game.showScreen('cups', undefined, true)); await t.wait(500);
  await t.eval(() => document.querySelector('[data-key=cup-tempest]').click()); await t.wait(300);
  t.check((await t.screen()) === 'cups' && await t.eval(() => !!document.querySelector('.mtoast')), 'locked cup: stays + toast');
  await t.eval(() => window.__game.showScreen('tracks', { mode: 'quick' }, true)); await t.wait(600);
  await t.eval(() => document.querySelector('[data-track=glacier_bay]').click()); await t.wait(300);
  t.check(await t.eval(() => window.__game.meta.draft.track) !== 'glacier_bay', 'locked track cannot be picked');

  // ---- quit mid-cup forfeits
  await t.eval(() => { window.__game.meta.draft.cupId = 'sandcastle'; window.__game.meta.draft.difficulty = 'easy'; window.__game.meta.startCup('sandcastle', 'easy'); window.__game.meta.startNextCupRace(); }); await t.wait(800);
  await t.eval(() => { window.__game.debug.skipCountdown(); }); await t.wait(1200);
  await t.key('Escape'); await t.wait(500);
  await t.shot('misc-pause-cup');
  await t.eval(() => [...document.querySelectorAll('.pause .mbtn')].find(b => /Forfeit/.test(b.textContent)).click()); await t.wait(500);
  t.check(await t.eval(() => /championship/i.test([...document.querySelectorAll('.modal-card h2')].pop().textContent)), 'quit asks for confirmation (cup forfeit)');
  await t.key('Escape'); await t.wait(300);
  t.check((await t.screen()) === 'race' && await t.eval(() => window.__game.paused), 'cancel keeps the race (still paused)');
  await t.eval(() => [...document.querySelectorAll('.pause .mbtn')].find(b => /Forfeit/.test(b.textContent)).click()); await t.wait(400);
  await t.key('ArrowRight'); await t.key('Enter'); await t.wait(800);
  t.check((await t.screen()) === 'mode' && (await t.eval(() => window.__game.meta.cup)) === null, 'forfeit returns to mode select and drops the cup');
  t.check((await t.eval(() => window.__game.debug.save.get())).coins === 0 && (await t.eval(() => window.__game.debug.save.get())).stats.races === 0, 'nothing credited for a forfeited cup race');

  // ---- pause -> restart keeps the mode; autostart bypass
  await t.eval(() => window.__game.debug.startQuickRace({ track: 'coconut_cove', laps: 1 })); await t.wait(500);
  await t.eval(() => window.__game.debug.skipCountdown()); await t.wait(800);
  await t.key('Escape'); await t.wait(400);
  await t.eval(() => [...document.querySelectorAll('.pause .mbtn')].find(b => /Restart/.test(b.textContent)).click()); await t.wait(600);
  const s = await t.state();
  t.check(s.screen === 'race' && s.race.phase === 'countdown' && !s.paused, 'restart starts a fresh race');
  await t.open('mute=1&quality=low&autostart=1&autopilot=1&track=mossy_ruins&laps=1&difficulty=easy');
  const a = await t.state();
  t.check(a.screen === 'race' && a.race.track === 'mossy_ruins' && a.race.laps === 1 && a.race.racers.length === 8, 'autostart bypasses menus');
}
