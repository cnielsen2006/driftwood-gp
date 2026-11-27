// Gamepad navigation through a fake pad (d-pad / stick + A / B).
export default async function (t) {
  await t.page.addInitScript(() => {
    window.__pad = { connected: true, id: 'fake', index: 0, axes: [0, 0, 0, 0], buttons: Array.from({ length: 17 }, () => ({ pressed: false, value: 0 })) };
    navigator.getGamepads = () => [window.__pad];
  });
  const press = async (i, hold = 140) => { await t.eval((n) => { const b = window.__pad.buttons[n]; b.pressed = true; b.value = 1; }, i); await t.wait(hold); await t.eval((n) => { const b = window.__pad.buttons[n]; b.pressed = false; b.value = 0; }, i); await t.wait(160); };
  const stick = async (x, y, hold = 140) => { await t.eval(([a, b]) => { window.__pad.axes[0] = a; window.__pad.axes[1] = b; }, [x, y]); await t.wait(hold); await t.eval(() => { window.__pad.axes[0] = 0; window.__pad.axes[1] = 0; }); await t.wait(160); };
  await t.open('mute=1&quality=low&nocredit=1');
  await t.wait(800);
  await t.wait(400);
  t.log('focus', await t.focused());
  await press(0); await t.wait(500);
  t.check(await t.screen() === 'mode', 'A selects Play -> mode');
  t.check(await t.eval(() => document.documentElement.dataset.input) === 'pad', 'input mode = pad (hints switch)');
  await t.shot('pad-mode');
  await press(15); t.log('focus after d-pad right', await t.focused());
  await stick(0.9, 0); t.log('focus after stick right', await t.focused());
  await press(14); t.log('focus after d-pad left', await t.focused());
  await press(1); await t.wait(400);
  t.check(await t.screen() === 'title', 'B goes back');
  await press(13); await press(0); await t.wait(1400);
  t.check(await t.screen() === 'garage', 'd-pad down + A -> garage');
  await press(5); await t.wait(500);
  t.check(await t.eval(() => document.querySelector('.tab.selected')?.dataset.key) === 'tab-drivers', 'RB switches tab');
  await t.shot('pad-garage');
  await press(1); await t.wait(300);
  await t.eval(() => window.__game.debug.startQuickRace({ track: 'coconut_cove', laps: 1 })); await t.wait(400);
  await t.eval(() => window.__game.debug.skipCountdown()); await t.wait(1500);
  await press(9); await t.wait(500);
  t.check(await t.eval(() => window.__game.paused), 'Start pauses');
  await press(9); await t.wait(500);
  t.check(!(await t.eval(() => window.__game.paused)), 'Start resumes from pause menu');
}
