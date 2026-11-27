// Character + kart select (before a race) and the Garage (same UI + buying + upgrades).
import { save } from '../../core/save.js';
import { KARTS, kartById, UPGRADE_KEYS, UPGRADE_MAX_LEVEL } from '../../data/karts.js';
import { DRIVERS, driverById } from '../../data/drivers.js';
import { defineScreen, header, hints } from './screen.js';
import { portraits } from './portraits.js';
import { nav } from './nav.js';
import { h, ICON, statBar, fmtCoins, toast, sfx } from './ui.js';

const STAT_LABEL = { speed: 'Speed', accel: 'Accel', handling: 'Handling', weight: 'Weight' };

function build(g, data, ctx, mode) {
  const garage = mode === 'garage', meta = g.meta, draftMode = data?.next || meta.draft.mode;
  const st = { tab: data?.tab || 'karts', pk: save.selectedKart, pd: save.selectedDriver };
  const back = () => {
    if (garage) return g.showScreen('title');
    if (draftMode === 'cup') return g.showScreen('difficulty');
    g.showScreen('tracks', { mode: draftMode });
  };

  const grid = h('div', { class: 'item-grid' });
  const info = h('aside', { class: 'panel item-info pop' });
  const slot = h('div', { class: 'hero-slot' });
  const tabs = h('div', { class: 'tabs pop' },
    h('button', { class: 'tab nav', 'data-key': 'tab-karts', onclick: () => setTab('karts') }, h('span', { html: ICON.kart }), 'Karts'),
    h('button', { class: 'tab nav', 'data-key': 'tab-drivers', onclick: () => setTab('drivers') }, h('span', { html: ICON.person }), 'Drivers'));
  const goBtn = garage ? null : h('button', { class: 'mbtn nav sun xl pop', 'data-key': 'go', onclick: () => {
    if (draftMode === 'cup') { if (meta.startCup(meta.draft.cupId, meta.draft.difficulty)) g.showScreen('cupIntro'); else { sfx('ui_error'); toast('No tracks in this cup yet', 'warn'); } }
    else if (draftMode === 'tt') meta.startTimeTrial();
    else meta.startQuick();
  } }, draftMode === 'cup' ? 'Continue' : 'Let’s race!', h('span', { class: 'arr', html: ICON.arrowR }));

  const owned = (kind, id) => (kind === 'kart' ? save.ownsKart(id) : save.ownsDriver(id));
  const setPreview = (kind, id) => {
    if (kind === 'kart') st.pk = id; else st.pd = id;
    g.backdrop?.setKart(st.pk, st.pd); g.backdrop?.setView({ focus: st.tab === 'drivers' ? 'driver' : 'kart' });
    renderInfo();
  };
  const equip = (kind, id) => { if (save.select(kind, id)) { sfx('ui_select'); toast(`${kind === 'kart' ? kartById(id).name : driverById(id).name} equipped`, 'good'); refreshCards(); } };

  function card(kind, def) {
    const isOwned = owned(kind, def.id);
    const img = kind === 'kart' ? portraits.kart(def.id, save.selectedDriver) : portraits.driver(def.id);
    const c = h('button', { class: 'card item-card nav pop' + (isOwned ? '' : ' locked'), 'data-key': `${kind}-${def.id}`, 'data-kind': kind, 'data-id': def.id, 'data-sfx': 'none', 'aria-label': def.name },
      h('div', { class: 'portrait' }, img ? h('img', { src: img, alt: '', draggable: 'false' }) : h('span', { class: 'ph', html: kind === 'kart' ? ICON.kart : ICON.person }), isOwned ? null : h('span', { class: 'lockbadge', html: ICON.lock })),
      h('span', { class: 'item-name' }, def.name),
      isOwned ? h('span', { class: 'tag eq' }, h('span', { html: ICON.check }), 'Equipped') : h('span', { class: 'tag price' }, h('span', { class: 'coin-i' }), fmtCoins(def.price)));
    c.addEventListener('focus', () => setPreview(kind, def.id));
    c.addEventListener('click', () => {
      setPreview(kind, def.id);
      if (isOwned) { if ((kind === 'kart' ? save.selectedKart : save.selectedDriver) !== def.id) equip(kind, def.id); else sfx('ui_select'); }
      else { sfx('ui_select'); const b = info.querySelector('.buy-btn'); if (b) nav.focus(b, { silent: true }); }
    });
    return c;
  }

  function refreshCards() {
    // re-evaluate ownership + equipped marks without rebuilding the focus
    for (const c of grid.children) {
      const kind = c.dataset.kind, id = c.dataset.id, isOwned = owned(kind, id);
      const eq = (kind === 'kart' ? save.selectedKart : save.selectedDriver) === id;
      c.classList.toggle('locked', !isOwned); c.classList.toggle('selected', isOwned && eq);
      const tag = c.querySelector('.tag'), lb = c.querySelector('.lockbadge');
      if (isOwned) { if (tag && !tag.classList.contains('eq')) { tag.className = 'tag eq'; tag.replaceChildren(h('span', { html: ICON.check }), 'Equipped'); } lb?.remove(); }
      c.querySelector('.tag.eq') && (c.querySelector('.tag.eq').style.visibility = eq ? 'visible' : 'hidden');
      if (isOwned && !c.querySelector('.portrait img')) { /* portrait already there */ }
    }
    renderInfo();
  }

  function renderTabs() { tabs.querySelectorAll('.tab').forEach(t => { const on = t.dataset.key === 'tab-' + st.tab; t.classList.toggle('selected', on); t.setAttribute('aria-pressed', String(on)); }); }

  function setTab(tab, silent) {
    st.tab = tab; renderTabs();
    const focusId = tab === 'karts' ? save.selectedKart : save.selectedDriver;
    grid.className = 'item-grid ' + tab; grid.replaceChildren(...(tab === 'karts' ? KARTS : DRIVERS).map((d, i) => { const c = card(tab === 'karts' ? 'kart' : 'driver', d); c.style.setProperty('--i', i); return c; }));
    refreshCards();
    g.backdrop?.setView({ focus: tab === 'drivers' ? 'driver' : 'kart' });
    if (!silent) { sfx('ui_select'); }
    const sel = grid.querySelector(`[data-id="${focusId}"]`); if (sel) { sel.dataset.default = ''; }
    st.pk = save.selectedKart; st.pd = save.selectedDriver; g.backdrop?.setKart(st.pk, st.pd);
    renderInfo();
    return sel;
  }

  function renderInfo() {
    const kart = st.tab === 'karts';
    const def = kart ? kartById(st.pk) : driverById(st.pd);
    const isOwned = owned(kart ? 'kart' : 'driver', def.id);
    const kids = [h('h2', null, def.name), h('p', { class: 'blurb' }, def.blurb)];
    if (kart) {
      const lv = isOwned ? save.upgradesFor(def.id) : { speed: 0, accel: 0, handling: 0 };
      const bars = h('div', { class: 'stats' });
      for (const k of ['speed', 'accel', 'handling', 'weight']) {
        const base = def.stats[k], bonus = k === 'weight' ? 0 : Math.min(10, base + 0.5 * lv[k]) - base;
        if (garage && k !== 'weight') {
          const lvl = lv[k], cost = isOwned ? save.nextUpgradeCost(def.id, k) : null;
          const pips = h('span', { class: 'pips', 'aria-label': `Level ${lvl} of ${UPGRADE_MAX_LEVEL}` }, Array.from({ length: UPGRADE_MAX_LEVEL }, (_, i) => h('i', { class: i < lvl ? 'on' : '' })));
          const btn = !isOwned ? h('span', { class: 'up-lock' }, 'Buy kart first') : cost == null ? h('span', { class: 'up-max' }, 'MAX')
            : h('button', { class: 'mbtn nav sm leaf up-btn' + (save.coins < cost ? ' poor' : ''), 'data-key': 'up-' + k, 'data-sfx': 'none', 'aria-label': `Upgrade ${STAT_LABEL[k]} for ${cost} coins`, onclick: () => upgrade(k) }, h('span', { class: 'coin-i' }), fmtCoins(cost));
          bars.append(h('div', { class: 'up-row' }, statBar(STAT_LABEL[k], base, bonus), pips, btn));
        } else bars.append(statBar(STAT_LABEL[k], base, bonus));
      }
      kids.push(bars);
    } else {
      kids.push(h('div', { class: 'ability' }, h('span', { class: 'ab-ico', html: ICON.star }), h('div', null, h('b', null, def.ability.name), h('span', null, def.ability.desc))));
      kids.push(h('p', { class: 'note' }, 'Drivers are cosmetic and bring a once-per-race ability. They fit any kart.'));
    }
    if (!isOwned) {
      const can = save.coins >= def.price;
      kids.push(h('button', { class: 'mbtn nav sun lg buy-btn' + (can ? '' : ' poor'), 'data-key': 'buy', 'data-sfx': 'none', onclick: () => buy(kart ? 'kart' : 'driver', def) },
        h('span', null, 'Buy'), h('span', { class: 'coin-i' }), fmtCoins(def.price)));
      if (!can) kids.push(h('p', { class: 'need' }, `Need ${fmtCoins(def.price - save.coins)} more coins`));
    } else if (garage) {
      const eq = (kart ? save.selectedKart : save.selectedDriver) === def.id;
      kids.push(eq ? h('div', { class: 'owned-note' }, h('span', { html: ICON.check }), 'Equipped') : h('button', { class: 'mbtn nav leaf', 'data-key': 'equip', onclick: () => equip(kart ? 'kart' : 'driver', def.id) }, 'Equip'));
    }
    const prevKey = document.activeElement?.dataset?.key;
    info.replaceChildren(...kids);
    if (prevKey && info.contains(document.activeElement) === false && prevKey.startsWith('up-')) { const b = info.querySelector(`[data-key="${prevKey}"]`) || info.querySelector('.up-btn'); if (b) b.focus({ preventScroll: true }); }
    if (prevKey === 'buy' && !info.querySelector('.buy-btn')) { const sel = grid.querySelector(`[data-id="${def.id}"]`); if (sel) nav.focus(sel, { silent: true }); }
  }

  function buy(kind, def) {
    const r = kind === 'kart' ? save.buyKart(def.id) : save.buyDriver(def.id);
    if (r.ok) {
      sfx('ui_buy'); toast(`${def.name} unlocked!`, 'good');
      save.select(kind, def.id);
      const c = grid.querySelector(`[data-id="${def.id}"]`);
      if (c) { c.classList.add('bought'); const p = c.querySelector('img'); if (p && kind === 'kart') p.src = portraits.kart(def.id, save.selectedDriver); }
      refreshCards();
      if (c) nav.focus(c, { silent: true });
    } else { sfx('ui_error'); const b = info.querySelector('.buy-btn'); if (b) { b.classList.remove('shake'); void b.offsetWidth; b.classList.add('shake'); } toast(r.reason === 'coins' ? `Not enough coins (need ${fmtCoins(r.cost)})` : 'Cannot buy that', 'warn'); }
  }

  function upgrade(key) {
    const r = save.buyUpgrade(st.pk, key);
    if (r.ok) {
      sfx('ui_buy'); toast(`${STAT_LABEL[key]} upgraded to level ${r.level}!`, 'good'); renderInfo();
      const row = info.querySelector(`.up-row:nth-child(${UPGRADE_KEYS.indexOf(key) + 1})`); if (row) { row.classList.add('flash'); setTimeout(() => row.classList.remove('flash'), 700); }
      const b = info.querySelector(`[data-key="up-${key}"]`) || info.querySelector('.up-btn'); if (b) nav.focus(b, { silent: true }); else nav.focusDefault(nav.top, true);
    } else {
      sfx('ui_error'); const b = info.querySelector(`[data-key="up-${key}"]`); if (b) { b.classList.remove('shake'); void b.offsetWidth; b.classList.add('shake'); }
      toast(r.reason === 'coins' ? `Not enough coins (need ${fmtCoins(r.cost)})` : r.reason === 'max' ? 'Already maxed' : 'Cannot upgrade', 'warn');
    }
  }

  const left = h('div', { class: 'select-left' }, tabs, h('div', { class: 'item-scroll' }, grid));
  const right = h('div', { class: 'select-right' }, slot, info, goBtn);
  const el = h('div', null, header(ctx, g, { title: garage ? 'Garage' : 'Pick your racer', back }), h('div', { class: 'select-body' + (garage ? ' garage' : '') }, left, right), hints('move', 'select', 'tab', 'back'));
  ctx.on('coins', () => renderInfo());
  const first = setTab(st.tab, true); if (first) first.dataset.default = '';
  // reverting the preview to the equipped items when focus is somewhere else
  el.addEventListener('focusin', (e) => {
    const t = e.target;
    if (t.classList?.contains('item-card') || t.closest?.('.item-info')) return;
    if (st.pk !== save.selectedKart || st.pd !== save.selectedDriver) { st.pk = save.selectedKart; st.pd = save.selectedDriver; g.backdrop?.setKart(st.pk, st.pd); renderInfo(); }
  });
  return {
    el, backdrop: { mode: 'diorama', slot, kart: [st.pk, st.pd], focus: st.tab === 'drivers' ? 'driver' : 'kart' }, onBack: back,
    onTab: (d) => { const nt = st.tab === 'karts' ? 'drivers' : 'karts'; const sel = setTab(nt); const target = tabs.querySelector('.tab.selected'); if (target && document.activeElement?.classList.contains('tab')) nav.focus(target, { silent: true }); },
  };
}

export function registerGarage(game) {
  defineScreen(game, 'garage', (g, d, c) => build(g, d, c, 'garage'));
  defineScreen(game, 'select', (g, d, c) => build(g, d, c, 'select'));
}
