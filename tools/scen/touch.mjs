// Touch controls in a race (run with --touch --width 844 --height 390).
export default async function (t) {
  await t.open('mute=1&quality=low&nocredit=1&autostart=1&touch=1&track=coconut_cove&laps=1');
  await t.wait(500);
  await t.eval(() => window.__game.debug.skipCountdown()); await t.wait(1500);
  t.check(await t.eval(() => !!document.querySelector('.touch') && getComputedStyle(document.querySelector('.touch')).display !== 'none'), 'touch controls visible');
  await t.shot('touch-race');
  t.check(await t.eval(() => window.__game.input.control.throttle === 1), 'auto-accelerate: throttle is 1 with no input');
  const fire = (sel, type, id) => t.eval(([s, ty, i]) => document.querySelector(s).dispatchEvent(new PointerEvent(ty, { pointerId: i, bubbles: true })), [sel, type, id]);
  await fire('.t-right', 'pointerdown', 5); await t.wait(300);
  const steer = await t.eval(() => window.__game.input.control.steer);
  t.log('steer with right held', steer);
  t.check(steer > 0.2, 'right button steers right');
  await fire('.t-right', 'pointerup', 5);
  await fire('.t-drift', 'pointerdown', 6); await t.wait(200);
  t.check(await t.eval(() => window.__game.input.control.drift), 'drift button sets drift');
  await fire('.t-drift', 'pointerup', 6);
  await fire('.t-brake', 'pointerdown', 7); await t.wait(200);
  t.check(await t.eval(() => window.__game.input.control.brake > 0 && window.__game.input.control.throttle === 0), 'brake button brakes (no auto throttle)');
  await fire('.t-brake', 'pointerup', 7);
  await fire('.t-pause', 'pointerdown', 8); await t.wait(600);
  t.check(await t.eval(() => window.__game.paused), 'touch pause button pauses');
  await t.shot('touch-pause');
}
