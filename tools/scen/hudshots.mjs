// Player-view HUD screenshots: every track (countdown + racing with an item) and the overlay states on one track.
//   TRACKS=a,b ONLY=tracks|overlays node tools/e2e.mjs tools/scen/hudshots.mjs --width 1280 --height 720
const ALL = ['coconut_cove', 'mossy_ruins', 'lantern_pier', 'cinder_peak', 'glacier_bay', 'wreckers_reef'];
export default async function (t) {
  const tag = process.env.TAG || 'h';
  const tracks = (process.env.TRACKS || ALL.join(',')).split(',');
  const only = process.env.ONLY || '';
  await t.open('mute=1&nocredit=1');
  const raf = () => t.eval(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))));
  if (only !== 'overlays') for (const track of tracks) {
    await t.eval((tr) => { window.__game.startRace({ track: tr, laps: 2, difficulty: 'normal' }); }, track);
    await t.wait(1600);
    await t.eval(() => { const r = window.__game.race; r.cdRemaining = 2.4; }); await t.wait(900);
    await t.shot(`${tag}-${track}-countdown`);
    await t.eval(() => { window.__game.debug.skipCountdown(); window.__game.debug.setAutopilot(true); });
    await t.eval(() => window.__game.debug.simulate(14)); await t.eval(() => { window.__game.debug.giveItem('triple'); });
    await t.wait(900);
    await t.shot(`${tag}-${track}-race`);
    await t.eval(() => window.__game.endRace('mode')); await t.wait(200);
  }
  if (only === 'tracks') return;
  // overlays on a chosen track (default coconut_cove; THEME override via OTRACK)
  const ot = process.env.OTRACK || 'coconut_cove';
  await t.eval((tr) => { window.__game.startRace({ track: tr, laps: 2, difficulty: 'normal' }); }, ot); await t.wait(1200);
  await t.eval(() => { window.__game.debug.skipCountdown(); window.__game.debug.setAutopilot(true); window.__game.debug.simulate(6); }); await t.wait(500);
  // sandstorm
  await t.eval(() => { const r = window.__game.race; r.items.S(r.player.kart).blind = 3.5; }); await t.wait(1100); await t.shot(`${tag}-${ot}-sandstorm`);
  // ink
  await t.eval(() => { const r = window.__game.race; r.items.S(r.player.kart).blind = 0; r.items.S(r.player.kart).ink = 4; }); await t.wait(1100); await t.shot(`${tag}-${ot}-ink`);
  await t.eval(() => { const r = window.__game.race; r.items.S(r.player.kart).ink = 0; }); await t.wait(1500);
  // anchor warning: player leads, an AI drops the anchor
  await t.eval(() => { const d = window.__game.debug, r = window.__game.race; d.placePlayer(r.track.length * 0.2, 0, 26); r.player.dist += 400; d.simulate(0.2); d.giveItem('anchor', 3); d.useItem(3); d.simulate(0.9); });
  await t.wait(700); await t.shot(`${tag}-${ot}-anchor`);
  await t.eval(() => window.__game.debug.simulate(3));
  // gull inbound
  await t.eval(() => { const d = window.__game.debug; d.giveItem('gull', 3); d.useItem(3); d.simulate(0.4); });
  await t.wait(500); await t.shot(`${tag}-${ot}-gull`);
  await t.eval(() => window.__game.debug.simulate(3));
  // hit message + flash
  await t.eval(() => { const r = window.__game.race, d = window.__game.debug; d.giveItem('coconut', 3); r.items.hit(r.player.kart, { type: 'spin', duration: 1.4 }, r.racers[3].kart, 'coconut'); }); await t.wait(250); await t.shot(`${tag}-${ot}-hit`);
  await t.eval(() => window.__game.debug.simulate(3));
  // wrong way
  await t.eval(() => { const r = window.__game.race, k = r.player.kart; const p = r.track.placement(r.track.frameAt(r.player.kart.q.s).s + 20, 0); r.player.controller = null; r.player.autoCtl = false; k.teleport(p.pos, p.heading + Math.PI); k.vel.set(-Math.sin(p.heading) * 15, 0, -Math.cos(p.heading) * 15); k.vF = 15; r.cameraTarget = k; r.camera.snap(k); });
  await t.eval(() => { const r = window.__game.race, k = r.player.kart; for (let i = 0; i < 6; i++) { r.simulate(0.3); k.vel.set(-Math.sin(k.heading + Math.PI) * 12, 0, -Math.cos(k.heading + Math.PI) * 12); } });
  await t.wait(600); await t.shot(`${tag}-${ot}-wrongway`);
  // final lap toast + lap
  await t.eval(() => { const r = window.__game.race, d = window.__game.debug; d.setAutopilot(true); d.placePlayer(r.track.length - 25, 0, 28); d.simulate(1.5); }); await t.wait(500); await t.shot(`${tag}-${ot}-finallap`);
  // results
  await t.eval(() => { const d = window.__game.debug; d.simulate(300); }); await t.waitFor(() => window.__game.race?.results, 30000); await t.wait(2200);
  await t.shot(`${tag}-${ot}-results`);
}
