// GPU resource stability across menu <-> race cycles, and menu backdrop cost.
export default async function (t) {
  await t.open('mute=1&quality=low&nocredit=1');
  await t.wait(3000);
  const gpu = () => t.eval(() => window.__game.debug.gpu());
  t.log('title', await gpu());
  const samples = [];
  for (let i = 0; i < 4; i++) {
    const track = ['coconut_cove', 'mossy_ruins', 'lantern_pier', 'coconut_cove'][i];
    await t.eval((tr) => window.__game.debug.startQuickRace({ track: tr, laps: 1 }), track); await t.wait(500);
    await t.eval(() => window.__game.debug.simulate(3)); await t.wait(300);
    await t.eval(() => window.__game.endRace('mode')); await t.wait(800);
    await t.eval(() => window.__game.showScreen('garage', undefined, true)); await t.wait(1000);
    await t.eval(() => window.__game.showScreen('title', undefined, true)); await t.wait(800);
    const g = await gpu(); samples.push(g); t.log('cycle', i, g);
  }
  const first = samples[1], last = samples[3];
  t.check(last.geometries <= first.geometries + 2 && last.textures <= first.textures + 2, 'no GPU geometry/texture growth across cycles (cycle1 -> cycle3)');
  // backdrop draw cost
  await t.wait(500);
  t.log('backdrop render info', await t.eval(() => { const r = window.__game.renderer; return { calls: r.info.render.calls, tris: r.info.render.triangles }; }));
}
