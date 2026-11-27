// Quality settings really scale cost + the automatic fallback.
export default async function (t) {
  await t.open('mute=1');
  await t.eval(() => window.__game.debug.save.reset());
  const Q = () => t.eval(() => window.__game.debug.quality.state());
  let q = await Q();
  t.check(q.setting === 'auto' && q.level === 'high', `default is Auto at High (${JSON.stringify({ s: q.setting, l: q.level })})`);
  await t.eval(() => window.__game.startRace({ track: 'coconut_cove', laps: 1 })); await t.wait(800);
  const cost = async (label) => { await t.wait(300); const gp = await t.eval(() => { const g = window.__game; return { ...g.debug.gpu(), dpr: g.renderer.getPixelRatio(), shadows: g.renderer.shadowMap.enabled, fx: g.race.fx.density }; }); t.log(label, JSON.stringify(gp)); return gp; };
  await t.eval(() => window.__game.debug.skipCountdown());
  await t.eval(() => window.__game.debug.simulate(3)); // some particles
  const hi = await cost('high');
  t.check(hi.shadows && hi.dpr >= 1 && hi.fx === 1, 'high: shadows on, full resolution, full particles');
  await t.eval(() => window.__game.debug.quality.set('medium'));
  const med = await cost('medium');
  t.check(med.shadows && med.dpr < hi.dpr + 1e-6 && med.fx === 0.6, 'medium: shadows on (1024), 75% resolution, 60% particles');
  await t.eval(() => window.__game.debug.quality.set('low'));
  const lo = await cost('low');
  t.check(!lo.shadows && lo.dpr <= med.dpr && lo.fx === 0.3, 'low: shadows off, lower resolution, 30% particles');
  t.check(lo.triangles < hi.triangles * 0.75, `low renders far fewer triangles with no shadow pass (${hi.triangles} -> ${lo.triangles})`);
  // particle emission really thins out
  const em = await t.eval(() => { const fx = window.__game.race.fx; fx.clear(); for (let i = 0; i < 1000; i++) fx.emit({ layer: 'add', x: 0, y: 0, z: 0, life: 5 }); fx.update(0.01); return fx.count; });
  t.check(em > 200 && em < 420, `low density emits ~30% of particles (${em}/1000)`);
  // back to high re-enables shadows live
  await t.eval(() => window.__game.debug.quality.set('high'));
  const back = await cost('high again'); t.check(back.shadows && back.triangles > lo.triangles, 'switching back to High restores shadows');
  // auto fallback: 60 fps never drops, 30 fps for several seconds drops one level at a time
  await t.eval(() => window.__game.debug.quality.set('auto'));
  let r = await t.eval(() => window.__game.debug.quality.feed(30, 60)); t.check(r.drops === 0 && r.state.autoLevel === 'high', 'steady 60 fps: no drop');
  r = await t.eval(() => window.__game.debug.quality.feed(3.2, 20)); t.check(r.drops === 0, 'a few seconds of low fps inside the grace/short window: no drop yet');
  r = await t.eval(() => window.__game.debug.quality.feed(12, 25)); t.check(r.drops >= 1 && r.state.autoLevel === 'medium' && r.state.setting === 'auto', `sustained 25 fps -> auto drops to Medium (drops ${r.drops}, setting ${r.state.setting})`);
  const med2 = await cost('auto->medium'); t.check(med2.fx === 0.6, 'race picked up the new level live');
  r = await t.eval(() => window.__game.debug.quality.feed(40, 25)); t.check(r.state.autoLevel === 'low' && r.state.shadowMap === false, `still slow -> Low, shadows off (${r.state.autoLevel})`);
  r = await t.eval(() => window.__game.debug.quality.feed(60, 10)); t.check(r.state.autoLevel === 'low', 'never goes below Low');
  // hitches / big dt never count
  await t.eval(() => window.__game.debug.save.reset()); await t.eval(() => window.__game.applySettings());
  r = await t.eval(() => { let d = 0; for (let i = 0; i < 100; i++) if (window.__game.auq.feed(0.9)) d++; return d; }); t.check(r === 0, 'frames over 0.5 s (hitches, tab switches) never trigger a drop');
  // the settings screen shows Auto
  await t.eval(() => window.__game.endRace('mode')); await t.eval(() => window.__game.showScreen('settings', { from: 'title' }, true)); await t.wait(700);
  const pills = await t.eval(() => [...document.querySelectorAll('[data-key^=quality-]')].map(b => b.textContent + (b.classList.contains('selected') ? '*' : '')).join(','));
  t.log('settings pills', pills); t.check(/Auto\*/.test(pills), 'settings show Quality: Auto selected');
  await t.shot('quality-settings');
  // persistence + boot
  await t.eval(() => window.__game.debug.quality.set('low')); await t.page.reload({ waitUntil: 'load' }); await t.waitFor(() => window.__game && window.__game.ready); await t.wait(400);
  q = await Q(); t.check(q.setting === 'low' && q.level === 'low', 'quality persists across reload and applies at boot');
}
