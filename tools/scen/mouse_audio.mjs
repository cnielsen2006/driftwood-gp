// Mouse-only walk through a quick race + sfx / music hooks + slider drag.
export default async function (t) {
  await t.open('mute=1&nocredit=1');   // (no quality=low: that URL flag pins the pixel ratio to 1)
  await t.eval(async () => {
    const { audio } = await import('/src/core/audio.js');
    window.__sfx = []; window.__music = [];
    const o = audio.sfx.bind(audio); audio.sfx = (n, p) => { window.__sfx.push(n); return o(n, p); };
    const m = audio.playMusic.bind(audio); audio.playMusic = (id) => { window.__music.push(id); return m(id); };
    window.__audio = audio;
  });
  const sfx = () => t.eval(() => { const a = window.__sfx.slice(); window.__sfx.length = 0; return a; });
  const m = t.page.mouse;
  const center = async (sel) => { const b = await t.page.locator(sel).first().boundingBox(); return [b.x + b.width / 2, b.y + b.height / 2]; };
  const clickSel = async (sel) => { const [x, y] = await center(sel); await m.move(x, y, { steps: 4 }); await t.wait(120); await m.click(x, y); await t.wait(350); };

  await t.wait(400);
  await clickSel('[data-key=play]'); t.check((await t.screen()) === 'mode', 'mouse: Play');
  let s = await sfx(); t.log('sfx', s);
  t.check(s.includes('ui_select'), 'select sfx on click');
  await t.eval(() => { window.__music.length = 0; });
  await clickSel('[data-key=quick]'); await t.wait(500);
  t.check((await t.screen()) === 'tracks', 'mouse: Quick Race');
  const mossy = '[data-track=mossy_ruins]';
  const [x, y] = await center(mossy); await m.move(x, y, { steps: 3 }); await t.wait(200);
  t.check((await t.focused()) === 'track-mossy_ruins', 'hover focuses the card');
  s = await sfx(); t.check(s.includes('ui_move'), 'move sfx on hover: ' + s.join());
  await m.click(x, y); await t.wait(400);
  t.check(await t.eval(() => window.__game.meta.draft.track) === 'mossy_ruins', 'mouse: track picked');
  await clickSel('.step-b >> nth=0'); await clickSel('.step-b >> nth=0');
  t.check(await t.eval(() => window.__game.meta.draft.laps) === 1, 'mouse: laps stepper -> 1');
  await clickSel('[data-key=diff-hard]');
  t.check(await t.eval(() => window.__game.meta.draft.difficulty) === 'hard', 'mouse: difficulty hard');
  await clickSel('[data-key=next]'); await t.wait(900);
  t.check((await t.screen()) === 'select', 'mouse: Choose racer');
  await clickSel('[data-key=tab-drivers]'); await t.wait(500);
  await clickSel('[data-key=driver-marlow]'); await t.wait(300);
  t.check((await t.eval(() => window.__game.debug.save.get())).selected.driver === 'marlow', 'mouse: equip driver Marlow');
  await sfx();
  await clickSel('[data-key=driver-koa]'); await t.wait(300);
  s = await sfx(); t.check(s.includes('ui_select') && !(await t.eval(() => window.__game.debug.save.get())).owned.drivers.includes('koa'), 'locked driver click does not equip/buy');
  await clickSel('[data-key=go]'); await t.wait(1500);
  t.check((await t.screen()) === 'race', 'mouse: race started');
  const st = await t.state();
  t.check(st.race.track === 'mossy_ruins' && st.race.laps === 1 && st.race.racers.some(r => r.isPlayer && r.name === 'Marlow') && !st.race.racers.some(r => !r.isPlayer && r.name === 'Marlow'), 'race uses picked track/laps/driver; player driver not among rivals');
  const mu = await t.eval(() => window.__music.slice()); t.log('music calls', mu);
  t.check(mu.some(x => x.startsWith('race_')), 'race music requested');
  await t.eval(() => window.__game.endRace('mode')); await t.wait(300);
  t.check((await t.eval(() => window.__music.slice(-1)[0])) === 'menu', 'menu music on return');
  // slider drag
  await t.eval(() => window.__game.showScreen('settings', { from: 'title' }, true)); await t.wait(600);
  const tr = await t.page.locator('[data-key=vol-music] .slider-track').boundingBox();
  await m.move(tr.x + tr.width * 0.6, tr.y + tr.height / 2); await m.down(); await m.move(tr.x + tr.width * 0.2, tr.y + tr.height / 2, { steps: 6 }); await m.up(); await t.wait(200);
  const mv = (await t.eval(() => window.__game.debug.save.get())).settings.music;
  t.check(Math.abs(mv - 0.2) < 0.06, 'slider drag sets music volume: ' + mv);
  // keyboard on slider
  await t.eval(() => document.querySelector('[data-key=vol-sfx]').focus());
  await t.key('ArrowLeft'); await t.key('ArrowLeft');
  t.check(Math.abs((await t.eval(() => window.__game.debug.save.get())).settings.sfx - 0.8) < 1e-6, 'slider keyboard adjust');
  // shadows + resolution apply
  await t.eval(() => document.querySelector('[data-key=shadows-false]').click()); await t.wait(200);
  t.check(await t.eval(() => window.__game.renderer.shadowMap.enabled) === false, 'shadows off applies');
  await t.eval(() => document.querySelector('[data-key="res-0.5"]').click()); await t.wait(200);
  t.check(await t.eval(() => window.__game.renderer.getPixelRatio()) === 0.5, 'resolution scale applies: ' + await t.eval(() => window.__game.renderer.getPixelRatio()));
  await t.page.reload({ waitUntil: 'load' }); await t.waitFor(() => window.__game && window.__game.ready); await t.wait(400);
  t.check(await t.eval(() => window.__game.renderer.shadowMap.enabled) === false && await t.eval(() => window.__game.renderer.getPixelRatio()) === 0.5, 'settings persist across reload and apply at boot');
  // error sfx on poor purchase
  await t.eval(async () => { const { audio } = await import('/src/core/audio.js'); window.__sfx = []; const o = audio.sfx.bind(audio); audio.sfx = (n, p) => { window.__sfx.push(n); return o(n, p); }; });
  await t.eval(() => window.__game.showScreen('garage', undefined, true)); await t.wait(1200);
  await t.eval(() => document.querySelector('[data-key=kart-tide_runner]').click()); await t.wait(200);
  await t.eval(() => document.querySelector('.buy-btn').click()); await t.wait(300);
  s = await sfx(); t.check(s.includes('ui_error'), 'ui_error when too poor: ' + s.join());
  await t.eval(() => window.__game.debug.save.grantCoins(5000)); await t.wait(200);
  await t.eval(() => document.querySelector('.buy-btn').click()); await t.wait(300);
  s = await sfx(); t.check(s.includes('ui_buy'), 'ui_buy on purchase: ' + s.join());
  await t.eval(() => { window.__sfx.length = 0; });
  await t.key('Escape'); await t.wait(300);
  s = await sfx(); t.check(s.includes('ui_back'), 'ui_back on Esc');
}
