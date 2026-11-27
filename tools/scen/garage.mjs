export default async function (t) {
  const tag = process.env.TAG || 'g';
  await t.open('mute=1&quality=low&screen=garage');
  await t.eval(() => { const d = window.__game.debug.save; d.reset(); d.grantCoins(20000); });
  await t.wait(600);
  // re-enter garage so UI reflects the fresh save
  await t.eval(() => window.__game.showScreen('title')); await t.wait(200);
  await t.eval(() => window.__game.showScreen('garage')); await t.wait(1500);
  const coins0 = (await t.state()).coins;
  await t.key('ArrowRight'); await t.wait(300);
  t.log('focused', await t.focused());
  await t.key('Enter'); await t.wait(300);
  t.log('focused after enter on locked', await t.focused());
  await t.shot(`${tag}-60-buy-prompt`);
  await t.key('Enter'); await t.wait(800);
  let sv = await t.eval(() => window.__game.debug.save.get());
  t.check(sv.coins === coins0 - 1500 && sv.owned.karts.includes('tide_runner') && sv.selected.kart === 'tide_runner', `bought Tide Runner for 1500 (${coins0} -> ${sv.coins}) and equipped`);
  await t.shot(`${tag}-61-bought`);
  // upgrades: speed x2, accel x1
  t.log('focused', await t.focused());
  await t.eval(() => document.querySelector('[data-key=up-speed]').focus());
  await t.key('Enter'); await t.wait(300); await t.key('Enter'); await t.wait(300);
  await t.eval(() => document.querySelector('[data-key=up-accel]').focus());
  await t.key('Enter'); await t.wait(300);
  sv = await t.eval(() => window.__game.debug.save.get());
  t.log('upgrades', JSON.stringify(sv.upgrades), 'coins', sv.coins);
  t.check(sv.upgrades.tide_runner.speed === 2 && sv.upgrades.tide_runner.accel === 1, 'upgrade levels');
  t.check(sv.coins === coins0 - 1500 - (400 + 1600) - 400, `coin maths after upgrades: ${sv.coins}`);
  await t.shot(`${tag}-62-upgraded`);
  // not enough coins -> error, no change
  await t.eval(() => { const d = window.__game.debug.save; d.set({ coins: 100 }); });
  await t.wait(300);
  await t.eval(() => window.__game.showScreen('garage', undefined, true)); await t.wait(800);
  await t.eval(() => document.querySelector('[data-key=up-handling]').click()); await t.wait(400);
  sv = await t.eval(() => window.__game.debug.save.get());
  t.check(sv.coins === 100 && sv.upgrades.tide_runner.handling === 0, 'cannot buy upgrade without coins');
  await t.shot(`${tag}-63-poor`);
  // race with upgraded kart: stats reflect
  await t.eval(() => window.__game.debug.startQuickRace({ track: 'coconut_cove', laps: 1 })); await t.wait(800);
  const st = await t.eval(() => { const k = window.__game.race.player.kart; return { id: k.kartDef.id, maxSpeed: k.stats.maxSpeed, accel: k.stats.accel, turn: k.stats.turn }; });
  const map = (v, r) => r[0] + (r[1] - r[0]) * Math.min(1, Math.max(0, (v - 1) / 9));
  const exp = { maxSpeed: map(4 + 1.0, [24, 34]), accel: map(9 + 0.5, [11, 20]), turn: map(8, [2.1, 3.0]) };
  t.log('in-race stats', st, 'expected', exp);
  t.check(st.id === 'tide_runner' && Math.abs(st.maxSpeed - exp.maxSpeed) < 1e-6 && Math.abs(st.accel - exp.accel) < 1e-6 && Math.abs(st.turn - exp.turn) < 1e-6, 'upgrades feed race physics');
  // top speed in practice
  await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); });
  await t.eval(() => window.__game.debug.simulate(12));
  t.log('speed after 12s', (await t.state()).race.racers.find(r => r.isPlayer).speed);
}
