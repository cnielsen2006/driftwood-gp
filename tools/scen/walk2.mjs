export default async function (t) {
  const tag = process.env.TAG || 'x';
  await t.open('mute=1&quality=low&nocredit=1');
  await t.key('Enter'); await t.wait(300);            // title -> mode
  await t.key('ArrowRight'); await t.key('Enter'); await t.wait(800);   // quick race
  t.check(await t.screen() === 'tracks', 'tracks screen');
  await t.shot(`${tag}-10-quick`);
  await t.key('Escape'); await t.key('ArrowRight'); await t.key('ArrowRight'); await t.key('Enter'); await t.wait(800);
  await t.shot(`${tag}-11-tt`);
  await t.key('Escape'); await t.key('ArrowLeft'); await t.key('ArrowLeft'); await t.key('Enter'); await t.wait(800);
  t.check(await t.screen() === 'cups', 'cups screen');
  await t.shot(`${tag}-12-cups`);
  await t.key('Enter'); await t.wait(600);
  t.check(await t.screen() === 'difficulty', 'difficulty');
  await t.shot(`${tag}-13-diff`);
  await t.key('Enter'); await t.wait(1500);
  t.check(await t.screen() === 'select', 'select');
  await t.shot(`${tag}-14-select`);
  await t.key('Escape'); await t.wait(300); await t.key('Escape'); await t.key('Enter'); await t.key('Enter'); await t.wait(1200);
  // go -> intro
  await t.key('ArrowDown'); await t.wait(200);
  t.log('focus', await t.focused());
  await t.eval(() => document.querySelector('[data-key=go]').click()); await t.wait(1000);
  t.check(await t.screen() === 'cupIntro', 'cup intro');
  await t.shot(`${tag}-15-intro`);
}
