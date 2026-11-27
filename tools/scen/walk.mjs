// Walk every menu screen by keyboard and screenshot it.
export default async function (t) {
  const tag = process.env.TAG || 'w';
  await t.open('mute=1&quality=low&nocredit=1');
  await t.shot(`${tag}-01-title`);
  t.log('focus', await t.focused());
  await t.key('Enter'); await t.wait(500);
  t.check(await t.screen() === 'mode', 'mode screen after Play');
  await t.shot(`${tag}-02-mode`);
  await t.key('Escape'); t.check(await t.screen() === 'title', 'esc back to title');
  await t.key('ArrowDown'); t.log('focus after down', await t.focused());
  await t.key('Enter'); await t.wait(1200); // garage
  t.check(await t.screen() === 'garage', 'garage screen');
  await t.shot(`${tag}-03-garage`);
  await t.key('Tab'); await t.wait(600); await t.shot(`${tag}-04-garage-drivers`);
  await t.key('Escape');
  await t.key('ArrowDown'); await t.key('ArrowRight'); await t.key('Enter'); await t.wait(600);
  t.check(await t.screen() === 'settings', 'settings screen');
  await t.shot(`${tag}-05-settings`);
  await t.key('Escape');
}
