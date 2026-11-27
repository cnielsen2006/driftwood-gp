// Full championships through the real menu flow, scripted with autopilot + debug.simulate, items ON.
//   CUPS=sandcastle,tempest DIFF=normal TAG=cf node tools/e2e.mjs tools/scen/cupfull.mjs
// For every cup: every race finishes with sane results (8 unique positions, points table), standings add up, coins credited once,
// trophy / unlock rules hold, save persists across a reload.  Tempest is unlocked via a Sandcastle podium (or forced when the autopilot misses it).
export default async function (t) {
  const tag = process.env.TAG || 'cf';
  const diff = process.env.DIFF || 'normal';
  const cups = (process.env.CUPS || 'sandcastle,tempest').split(',');
  const shots = process.env.SHOTS !== '0';
  await t.open('mute=1&quality=low');
  await t.eval(() => window.__game.debug.save.reset());
  const POINTS = [15, 12, 10, 8, 6, 4, 2, 1];
  let expectedCoins = 0;
  for (const cupId of cups) {
    // title -> mode -> championship
    if (await t.screen() === 'title') { await t.key('Enter'); await t.wait(300); }
    if (await t.screen() === 'mode') { await t.key('Enter'); await t.wait(500); }
    t.check(await t.screen() === 'cups', `[${cupId}] cups screen`);
    const unlocked = await t.eval((id) => window.__game.debug.save.get().unlockedCups.includes(id), cupId);
    if (!unlocked) {
      // locked cup must refuse; then force-unlock like a podium would (autopilot may not have podiumed on hard)
      await t.eval((id) => document.querySelector(`[data-key=cup-${id}]`).click(), cupId); await t.wait(400);
      t.check(await t.screen() === 'cups', `[${cupId}] locked cup refuses to start`);
      await t.eval((id) => window.__game.debug.save.set({ unlockedCups: ['sandcastle', id] }), cupId);
      await t.eval(() => window.__game.showScreen('cups', null, true)); await t.wait(500);
    }
    await t.eval((id) => document.querySelector(`[data-key=cup-${id}]`).click(), cupId); await t.wait(500);
    await t.eval((d) => document.querySelector(`[data-key=diff-${d}]`).click(), diff); await t.wait(1200);
    t.check(await t.screen() === 'select', `[${cupId}] select screen`);
    await t.eval(() => document.querySelector('[data-key=go]').click()); await t.wait(800);
    t.check(await t.screen() === 'cupIntro', `[${cupId}] intro`);
    const n = await t.eval(() => window.__game.meta.cup.raceCount);
    const trackIds = await t.eval(() => window.__game.meta.cup.tracks.slice());
    t.log(cupId, diff, 'races', n, trackIds);
    t.check(n === 3, `[${cupId}] has 3 races`);
    let raceCoins = 0, totalPts = 0; const playerPos = [];
    for (let i = 0; i < n; i++) {
      if (shots) await t.shot(`${tag}-${cupId}-intro${i + 1}`);
      await t.eval(() => document.querySelector('[data-key=start]').click()); await t.wait(1200);
      t.check(await t.screen() === 'race', `[${cupId}] race ${i + 1} started (${trackIds[i]})`);
      const info = await t.eval(() => { const r = window.__game.race; return { track: r.track.id, items: r.items.enabled, boxes: r.items.boxes.length, racers: r.racers.length, diff: r.difficulty }; });
      t.check(info.track === trackIds[i] && info.items && info.racers === 8 && info.diff === diff, `[${cupId}] race ${i + 1} config ${JSON.stringify(info)}`);
      await t.eval(() => { window.__game.debug.setAutopilot(true); window.__game.debug.skipCountdown(); });
      // sprinkle a few debug item uses so items are really exercised through the whole cup flow
      for (let k = 0; k < 4; k++) { await t.eval(() => window.__game.debug.simulate(20)); await t.eval((k) => { window.__game.debug.giveItem(['coconut', 'jelly', 'storm', 'gull'][k]); window.__game.debug.useItem(); }, k); }
      await t.eval(() => window.__game.debug.simulate(500));
      await t.waitFor(() => window.__game.race && window.__game.race.results, 60000);
      await t.wait(1800);
      const r = await t.eval(() => {
        const g = window.__game, res = g.race.results;
        return { pos: res.player.position, coins: res.meta.coinsAwarded, track: res.track, pts: res.player.points, entries: res.entries.map(e => [e.position, e.points, e.finished, e.isPlayer]), credited: res.meta.credited, total: g.debug.save.get().coins };
      });
      t.log(`race ${i + 1}`, { pos: r.pos, coins: r.coins, pts: r.pts, track: r.track, total: r.total });
      t.check(r.track === trackIds[i], `[${cupId}] results are for ${trackIds[i]}`);
      t.check(r.entries.length === 8 && new Set(r.entries.map(e => e[0])).size === 8, `[${cupId}] race ${i + 1}: 8 unique positions`);
      t.check(r.entries.every((e, k) => e[0] === k + 1 && e[1] === POINTS[k]), `[${cupId}] race ${i + 1}: points table ${POINTS}`);
      t.check(r.entries.filter(e => e[3]).length === 1 && r.entries.find(e => e[3])[0] === r.pos, `[${cupId}] race ${i + 1}: one player row, position matches`);
      t.check(r.entries.find(e => e[3])[2], `[${cupId}] race ${i + 1}: player marked finished`);
      expectedCoins += r.coins; raceCoins += r.coins; totalPts += r.pts; playerPos.push(r.pos);
      if (i < n - 1) t.check(r.total === expectedCoins, `[${cupId}] race ${i + 1}: save coins ${r.total} == expected ${expectedCoins} (credited once)`);
      if (shots) await t.shot(`${tag}-${cupId}-res${i + 1}`);
      await t.eval(() => document.querySelector('.rs-btns .mbtn').click()); await t.wait(1500);
      const nextScreen = await t.screen();
      t.check(nextScreen === 'cupStandings', `[${cupId}] standings ${i + 1}`);
      await t.wait(1200);
      if (shots) await t.shot(`${tag}-${cupId}-standings${i + 1}`);
      const st = await t.eval(() => window.__game.meta.cup.standings().map(s => ({ n: s.name, p: s.points, me: s.isPlayer, r: s.rank })));
      const sumPts = st.reduce((a, s) => a + s.p, 0);
      t.check(sumPts === 58 * (i + 1), `[${cupId}] standings total ${sumPts} == ${58 * (i + 1)}`);
      t.check(st.find(s => s.me).p === totalPts, `[${cupId}] player standing points ${st.find(s => s.me).p} == sum of race points ${totalPts}`);
      t.check(st.every((s, k) => k === 0 || st[k - 1].p >= s.p), `[${cupId}] standings sorted`);
      await t.eval(() => document.querySelector('[data-key=continue]').click()); await t.wait(1200);
    }
    t.check(await t.screen() === 'cupPodium', `[${cupId}] podium`);
    await t.wait(2500);
    if (shots) await t.shot(`${tag}-${cupId}-podium`);
    const f = await t.eval(() => { const c = window.__game.meta.cup; return { place: c.final.place, trophy: c.final.trophy, bonus: c.final.bonus, unlocked: c.final.unlocked, cupCoins: c.coins }; });
    t.log('final', f);
    expectedCoins += f.bonus;
    const sv = await t.eval(() => window.__game.debug.save.get());
    t.check(sv.coins === expectedCoins, `[${cupId}] coin maths: ${sv.coins} == race coins + cup bonus ${expectedCoins}`);
    const finalRank = await t.eval(() => window.__game.meta.cup.standings().find(s => s.isPlayer).rank);
    t.check(finalRank === f.place, `[${cupId}] final place ${f.place} == standings rank ${finalRank}`);
    const trophy = f.place <= 3 ? ['gold', 'silver', 'bronze'][f.place - 1] : null;
    t.check(f.trophy === trophy, `[${cupId}] trophy ${f.trophy} for place ${f.place}`);
    t.check((sv.cups[cupId]?.[diff]?.best ?? 99) === f.place, `[${cupId}] best place saved`);
    if (cupId === 'sandcastle') t.check(f.place <= 3 ? sv.unlockedCups.includes('tempest') : !sv.unlockedCups.includes('tempest'), `[sandcastle] tempest unlock == podium (place ${f.place})`);
    await t.eval(() => document.querySelector('[data-key=done]').click()); await t.wait(1000);
    t.check(await t.screen() === 'mode', `[${cupId}] back to mode screen`);
    // save survives a reload
    await t.page.reload({ waitUntil: 'load' }); await t.waitFor(() => window.__game && window.__game.ready); await t.wait(500);
    const sv2 = await t.eval(() => window.__game.debug.save.get());
    t.check(JSON.stringify(sv2.cups) === JSON.stringify(sv.cups) && sv2.coins === sv.coins && JSON.stringify(sv2.unlockedCups) === JSON.stringify(sv.unlockedCups), `[${cupId}] save persisted across reload`);
    t.log('save', { coins: sv2.coins, cups: sv2.cups, unlocked: sv2.unlockedCups });
    await t.eval(() => window.__game.showScreen('mode', null, true)); await t.wait(400);
  }
}
