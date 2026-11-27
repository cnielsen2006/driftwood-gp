// A handful of key screens (for 4K / odd sizes).
export default async function (t) {
  const tag = process.env.TAG || 'z';
  const click = (k) => t.eval((key) => document.querySelector(`[data-key="${key}"]`)?.click(), k);
  await t.open('mute=1&quality=low&nocredit=1');
  await t.eval(() => { const d = window.__game.debug.save; d.reset(); d.grantCoins(2500); });
  await t.eval(() => window.__game.showScreen('title', undefined, true)); await t.wait(1200);
  await t.shot(`${tag}-title`);
  await t.eval(() => window.__game.showScreen('tracks', { mode: 'quick' }, true)); await t.wait(1000); await t.shot(`${tag}-quick`);
  await t.eval(() => window.__game.showScreen('garage', undefined, true)); await t.wait(1800); await t.shot(`${tag}-garage`);
  await t.eval(() => window.__game.showScreen('cups', undefined, true)); await t.wait(800); await t.shot(`${tag}-cups`);
}
