// Character + kart select (before a race) and the Garage (same UI + buying + upgrades); port of src/ui/menus/garage.js.
// Coin maths lives in Save (BuyKart / BuyDriver / BuyUpgrade) and is identical to the web: price per kart / driver, upgrades 400 * (level + 1)^2, 4 levels,
// each level adds +0.5 to the stat (Kart reads Save.UpgradesFor(kart) when a race starts).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public static class SelectScreen
    {
        static readonly string[] StatKeys = { "speed", "accel", "handling", "weight" };
        static string StatLabel(string k) { return k == "speed" ? "Speed" : k == "accel" ? "Accel" : k == "handling" ? "Handling" : "Weight"; }
        static float StatOf(KartDef d, string k) { return k == "speed" ? d.stats.speed : k == "accel" ? d.stats.accel : k == "handling" ? d.stats.handling : d.stats.weight; }

        sealed class St { public string tab = "karts", pk, pd; }

        public static ScreenInst Build(Game g, MenuArgs args, ScreenCtx ctx, bool garage)
        {
            var save = Save.Instance; var meta = MenuSystem.Instance.meta; var nav = MenuSystem.Instance.nav;
            string draftMode = args.next ?? meta.draft.mode;
            var st = new St { tab = args.tab ?? "karts", pk = save.selectedKart, pd = save.selectedDriver };
            Action back = () =>
            {
                if (garage) { g.ShowScreen("title"); return; }
                if (draftMode == "cup") { g.ShowScreen("difficulty"); return; }
                g.ShowScreen("tracks", new MenuArgs { mode = draftMode });
            };

            var gridHolder = MK.Div(); gridHolder.style.flexDirection = FlexDirection.Column;
            var info = MK.Panel(); info.style.flexShrink = 0f; info.style.paddingTop = 12.8f; info.style.paddingBottom = 16f; info.style.paddingLeft = 17.6f; info.style.paddingRight = 17.6f; info.Tilt(0.5f); info.Popp();
            var slot = MK.Div(); slot.style.flexGrow = 1f; slot.style.flexShrink = 1f; slot.style.minHeight = garage ? 80f : 96f;
            Button tabKarts = null, tabDrivers = null;
            var cardsByKey = new Dictionary<string, Button>(); var cardUpdaters = new List<Action>();
            Action refreshCards = null, renderInfo = null; Func<string, VisualElement> setTab = null;

            Func<string, string, bool> owned = (kind, id) => kind == "kart" ? save.OwnsKart(id) : save.OwnsDriver(id);
            Action<string, string> setPreview = (kind, id) =>
            {
                if (kind == "kart") st.pk = id; else st.pd = id;
                if (g.backdrop != null) { g.backdrop.SetKart(st.pk, st.pd); g.backdrop.SetView(null, null, null, st.tab == "drivers" ? "driver" : "kart"); }
                renderInfo();
            };
            Action<string, string> equip = (kind, id) =>
            {
                if (save.Select(kind, id)) { MK.Sfx("ui_select"); MenuSystem.Toast((kind == "kart" ? Karts.ById(id).name : Drivers.ById(id).name) + " equipped", "good"); refreshCards(); }
            };

            Func<string, string, Button> makeCard = null;
            makeCard = (kind, id) =>
            {
                var def = kind == "kart" ? (object)Karts.ById(id) : Drivers.ById(id);
                string name = kind == "kart" ? Karts.ById(id).name : Drivers.ById(id).name; int price = kind == "kart" ? Karts.ById(id).price : Drivers.ById(id).price;
                var c = MK.Card(kind + "-" + id, null, 16f, 7.2f, "item-card", "none"); c.Popp(); c.style.alignItems = Align.Stretch;
                var portrait = MK.Div(); portrait.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); portrait.Aspect(4f / 3f); portrait.Border(2.2f, MK.Ink, 11.2f); portrait.style.overflow = Overflow.Hidden;
                portrait.style.backgroundColor = Hex.Srgb(0xcdeaf5);
                var tex = kind == "kart" ? Portraits.Kart(id, save.selectedDriver) : Portraits.Driver(id, "dune_hopper");
                if (tex != null) MK2.SetImage(portrait, tex);
                else { var ph = Parts.Icon(kind == "kart" ? Icons.Kart : Icons.Person, 60f); ph.style.alignSelf = Align.Center; portrait.style.justifyContent = Justify.Center; portrait.Add(ph); }
                var lockb = Parts.Icon(Icons.Lock, 28.8f); lockb.style.position = Position.Absolute; lockb.style.top = 4f; lockb.style.right = 4f; lockb.name = "lockbadge"; portrait.Add(lockb);
                c.Add(portrait);
                var nm = MK.Txt(name, 16.8f, MK.Ink); nm.style.marginTop = 5.6f; nm.style.whiteSpace = WhiteSpace.Normal; c.Add(nm);
                var tag = MK.Row(0, Align.Center, Justify.Center); tag.style.alignSelf = Align.Center; tag.style.marginTop = 5.6f; tag.Border(1.9f, MK.Ink, 40f); tag.Pad(0.8f, 10.4f, 2f, 10.4f); tag.name = "tag";
                c.Add(tag);
                Action<bool, bool> paint = (isOwned, eq) =>
                {
                    tag.Clear();
                    if (isOwned)
                    {
                        tag.style.backgroundColor = Hex.Srgb(0xbff3d4); tag.style.visibility = eq ? Visibility.Visible : Visibility.Hidden;
                        var ic = Parts.Icon(Icons.Check, 13.6f); ic.style.marginRight = 4f; tag.Add(ic); tag.Add(MK.Txt("Equipped", 13.6f, MK.Ink));
                    }
                    else
                    {
                        tag.style.backgroundColor = Hex.Srgb(0xfff1b0); tag.style.visibility = Visibility.Visible;
                        var cd = MK.CoinDot(13.6f); cd.style.marginRight = 4f; tag.Add(cd); tag.Add(MK.Txt(Fmt.Coins(price), 13.6f, MK.Ink));
                    }
                    lockb.style.display = isOwned ? DisplayStyle.None : DisplayStyle.Flex;
                    c.style.backgroundColor = isOwned ? (eq ? MK.Paper2 : MK.Paper) : Hex.Srgb(0xe4dcc4);
                    portrait.style.unityBackgroundImageTintColor = isOwned ? Color.white : new Color(0.62f, 0.62f, 0.62f, 1f);
                    var ni = MK.Info(c); if (ni != null) ni.selected = isOwned && eq;
                };
                var sel = MK2.AddSelRing(c, 16f, 2.6f, 2.5f, MK.Leaf);
                Action refresh = () => { bool o = owned(kind, id); bool eq = (kind == "kart" ? save.selectedKart : save.selectedDriver) == id; paint(o, eq); sel(o && eq); };
                cardUpdaters.Add(refresh); refresh();
                c.MakeNav(kind + "-" + id, () =>
                {
                    setPreview(kind, id);
                    if (owned(kind, id)) { if ((kind == "kart" ? save.selectedKart : save.selectedDriver) != id) equip(kind, id); else MK.Sfx("ui_select"); }
                    else { MK.Sfx("ui_select"); var bb = info.Q<Button>("buy-btn"); if (bb != null) nav.Focus(bb, true); }
                }, "none");
                MK.Info(c).onFocus = () => setPreview(kind, id);
                c.clicked += () => MK.Info(c).Fire();
                cardsByKey[kind + "-" + id] = c; return c;
            };

            Func<Button> goBtn = () =>
            {
                string label = draftMode == "cup" ? "Continue" : "Let’s race!";
                var b = MK.Btn(label, MK.Sun, 40f, () =>
                {
                    if (draftMode == "cup") { if (meta.StartCup(meta.draft.cupId, meta.draft.difficulty) != null) g.ShowScreen("cupIntro"); else { MK.Sfx("ui_error"); MenuSystem.Toast("No tracks in this cup yet", "warn"); } }
                    else if (draftMode == "tt") meta.StartTimeTrial();
                    else meta.StartQuick();
                }, "go", null, "ui_select");
                b.Add(Parts.Icon(Icons.ArrowR, 40f)); b.Q<Label>().style.marginRight = 10f; b.Popp(); b.style.alignSelf = Align.Stretch; return b;
            };

            Action<string> buy = null; Action<string> upgrade = null;

            renderInfo = () =>
            {
                bool kart = st.tab == "karts"; string id = kart ? st.pk : st.pd;
                string focusKey = null; var cur = nav.Current(); var cn = cur != null ? cur.userData as NavInfo : null; if (cn != null) focusKey = cn.key;
                info.Clear();
                string name = kart ? Karts.ById(id).name : Drivers.ById(id).name, blurb = kart ? Karts.ById(id).blurb : Drivers.ById(id).blurb;
                bool isOwned = owned(kart ? "kart" : "driver", id); int price = kart ? Karts.ById(id).price : Drivers.ById(id).price;
                info.Add(MK.Title(name, 28.8f, MK.Coral, 0.08f, 0f, TextAnchor.MiddleLeft));
                var bl = MK.Txt(blurb, 16f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true); bl.style.marginTop = 4f; info.Add(bl);
                if (kart)
                {
                    var def = Karts.ById(id); var lv = isOwned ? save.UpgradesFor(id) : default(KartUpgrades);
                    var bars = MK.Col(0, Align.Stretch); bars.style.marginTop = 5f;
                    foreach (var k in StatKeys)
                    {
                        float bse = StatOf(def, k), bonus = k == "weight" ? 0f : Mathf.Min(10f, bse + 0.5f * lv.Get(k)) - bse;
                        var rowHolder = MK.Div(); rowHolder.style.marginTop = 5.6f;
                        if (garage && k != "weight")
                        {
                            int lvl = lv.Get(k); int? cost = isOwned ? save.NextUpgradeCost(id, k) : null;
                            var row = MK.Row(0, Align.Center); row.name = "up-row-" + k;
                            var bar = MK.StatBar(StatLabel(k), bse, bonus); bar.style.flexGrow = 1f; bar.style.flexBasis = 0f; bar.style.minWidth = 0f; row.Add(bar);
                            var pips = MK.Row(0, Align.Center); pips.style.marginLeft = 9.6f; pips.style.marginRight = 9.6f;
                            for (int i = 0; i < Karts.UpgradeMaxLevel; i++)
                            {
                                var pip = MK.Div(); pip.style.width = 11.2f; pip.style.height = 11.2f; pip.style.marginLeft = 3f; pip.style.marginRight = 3f; pip.style.backgroundColor = i < lvl ? MK.Sun : Hex.Srgb(0xd9d2bd); pip.Border(1.9f, MK.Ink, 0f); pip.style.rotate = new Rotate(Angle.Degrees(45f)); pips.Add(pip);
                            }
                            row.Add(pips);
                            var cell = MK.Row(0, Align.Center, Justify.Center); cell.style.width = 83f; cell.style.flexShrink = 0f;
                            if (!isOwned) cell.Add(MK.Txt("Buy kart first", 12f, MK.Ink2));
                            else if (!cost.HasValue) cell.Add(MK.Txt("MAX", 16f, MK.Green));
                            else
                            {
                                string kk = k; int cst = cost.Value;
                                var ub = MK.Btn(Fmt.Coins(cst), MK.Leaf, 15.2f, () => upgrade(kk), "up-" + k, MK.CoinDot(12f), "none"); ub.style.flexGrow = 1f; ub.style.paddingLeft = 8f; ub.style.paddingRight = 8f; ub.style.paddingTop = 3f; ub.style.paddingBottom = 4f;
                                if (save.coins < cst) ub.AddToClassList("poor");
                                cell.Add(ub);
                            }
                            row.Add(cell); rowHolder.Add(row);
                        }
                        else rowHolder.Add(MK.StatBar(StatLabel(k), bse, bonus));
                        bars.Add(rowHolder);
                    }
                    info.Add(bars);
                }
                else
                {
                    var d = Drivers.ById(id);
                    var ab = MK.Row(0, Align.Center); ab.style.backgroundColor = Hex.Srgb(0xfff1b0); ab.Border(2.2f, MK.Ink, 12.8f); ab.Pad(6.4f, 11f, 6.4f, 11f); ab.style.marginTop = 6f;
                    var star = Parts.Icon(Icons.Star, 38f); star.style.marginRight = 11f; ab.Add(star);
                    var col = MK.Col(0, Align.FlexStart); col.style.flexShrink = 1f; col.Add(MK.Txt(d.ability.name, 18.4f, MK.Ink, 0f, TextAnchor.MiddleLeft)); col.Add(MK.Txt(d.ability.desc, 15.2f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false)); ab.Add(col);
                    info.Add(ab);
                    var note = MK.Txt("Drivers are cosmetic and bring a once-per-race ability. They fit any kart.", 13.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); note.style.marginTop = 6f; info.Add(note);
                }
                if (!isOwned)
                {
                    bool can = save.coins >= price; string kind = kart ? "kart" : "driver";
                    var bb = MK.Btn("Buy", MK.Sun, 30.4f, () => buy(kind), "buy", null, "none"); bb.name = "buy-btn"; bb.style.alignSelf = Align.FlexStart; bb.style.marginTop = 8f;
                    var cdot = MK.CoinDot(24f); cdot.style.marginLeft = 9f; cdot.style.marginRight = 6f; bb.Add(cdot); bb.Add(MK.Txt(Fmt.Coins(price), 30.4f, MK.Ink)); if (!can) bb.AddToClassList("poor");
                    info.Add(bb);
                    if (!can) { var need = MK.Txt("Need " + Fmt.Coins(price - save.coins) + " more coins", 13.6f, MK.Red, 0f, TextAnchor.MiddleLeft, false, false); need.style.marginTop = 4f; info.Add(need); }
                }
                else if (garage)
                {
                    bool eq = (kart ? save.selectedKart : save.selectedDriver) == id;
                    if (eq) { var on = MK.Row(0, Align.Center); on.style.marginTop = 8f; var ic = Parts.Icon(Icons.Check, 19f); ic.style.marginRight = 6f; on.Add(ic); on.Add(MK.Txt("Equipped", 24f, MK.Green)); info.Add(on); }
                    else { string kind = kart ? "kart" : "driver"; var eb = MK.Btn("Equip", MK.Leaf, 24f, () => equip(kind, id), "equip", null, "ui_select"); eb.style.alignSelf = Align.FlexStart; eb.style.marginTop = 8f; info.Add(eb); }
                }
                // keep keyboard focus on the same control after a rebuild
                if (focusKey != null && (focusKey.StartsWith("up-") || focusKey == "buy" || focusKey == "equip") && info.panel != null)
                {
                    info.schedule.Execute(() =>
                    {
                        var e = nav.ByKey(focusKey); if (e != null) { nav.Focus(e, true); return; }
                        if (focusKey == "buy" || focusKey == "equip") { var ce = nav.ByKey((st.tab == "karts" ? "kart-" : "driver-") + (st.tab == "karts" ? st.pk : st.pd)); if (ce != null) nav.Focus(ce, true); }
                        else { var any = info.Q<Button>(className: "mbtn"); if (any != null) nav.Focus(any, true); }
                    });
                }
            };

            refreshCards = () => { foreach (var u in cardUpdaters) u(); renderInfo(); };

            buy = kind =>
            {
                var def = kind == "kart" ? (object)Karts.ById(st.pk) : Drivers.ById(st.pd);
                string id = kind == "kart" ? st.pk : st.pd; string name = kind == "kart" ? Karts.ById(id).name : Drivers.ById(id).name;
                var r = kind == "kart" ? save.BuyKart(id) : save.BuyDriver(id);
                if (r.ok)
                {
                    MK.Sfx("ui_buy"); MenuSystem.Toast(name + " unlocked!", "good"); save.Select(kind, id);
                    Button c; if (cardsByKey.TryGetValue(kind + "-" + id, out c)) { Anim.Bump(c, 0.6f, 0.8f); }
                    refreshCards(); if (c != null) nav.Focus(c, true);
                }
                else
                {
                    MK.Sfx("ui_error"); var bb = info.Q<Button>("buy-btn"); if (bb != null) Anim.Shake(bb);
                    MenuSystem.Toast(r.reason == "coins" ? "Not enough coins (need " + Fmt.Coins(r.cost) + ")" : "Cannot buy that", "warn");
                }
            };

            upgrade = key =>
            {
                var r = save.BuyUpgrade(st.pk, key);
                if (r.ok)
                {
                    MK.Sfx("ui_buy"); MenuSystem.Toast(StatLabel(key) + " upgraded to level " + r.level + "!", "good"); renderInfo();
                    info.schedule.Execute(() => { var row = info.Q("up-row-" + key); if (row != null) { row.style.backgroundColor = MK.Sun; Anim.Add(0.7f, k => row.style.backgroundColor = new Color(MK.Sun.r, MK.Sun.g, MK.Sun.b, 1f - k), 0f, Anim.Linear, () => row.style.backgroundColor = StyleKeyword.Null); } });
                }
                else
                {
                    MK.Sfx("ui_error"); var b = nav.ByKey("up-" + key); if (b != null) Anim.Shake(b);
                    MenuSystem.Toast(r.reason == "coins" ? "Not enough coins (need " + Fmt.Coins(r.cost) + ")" : r.reason == "max" ? "Already maxed" : "Cannot upgrade", "warn");
                }
            };

            // tabs
            var tabs = MK.Row(); tabs.style.flexShrink = 0f; tabs.Popp();
            Action renderTabs = () =>
            {
                tabs.Clear();
                tabKarts = MK.Tab("tab-karts", "Karts", Icons.Kart, st.tab == "karts", () => setTab("karts"));
                tabDrivers = MK.Tab("tab-drivers", "Drivers", Icons.Person, st.tab == "drivers", () => setTab("drivers")); tabDrivers.style.marginLeft = 9.6f;
                tabs.Add(tabKarts); tabs.Add(tabDrivers);
            };
            var scroll = MK.Scroll(14.4f); scroll.style.flexGrow = 1f; scroll.Add(gridHolder);
            setTab = tab =>
            {
                st.tab = tab; renderTabs();
                string focusId = tab == "karts" ? save.selectedKart : save.selectedDriver;
                gridHolder.Clear(); cardsByKey.Clear(); cardUpdaters.Clear();
                var cells = new List<VisualElement>();
                if (tab == "karts") foreach (var k in Karts.All) cells.Add(makeCard("kart", k.id)); else foreach (var d in Drivers.All) cells.Add(makeCard("driver", d.id));
                gridHolder.Add(MK2.Grid(cells, tab == "karts" ? 3 : 4, tab == "karts" ? 16f : 16f, 16f));
                int pi = 0; foreach (var c in cells) Anim.Pop(c, pi++);
                st.pk = save.selectedKart; st.pd = save.selectedDriver;
                if (g.backdrop != null) { g.backdrop.SetKart(st.pk, st.pd); g.backdrop.SetView(null, null, null, tab == "drivers" ? "driver" : "kart"); }
                refreshCards();
                Button sel; if (cardsByKey.TryGetValue((tab == "karts" ? "kart-" : "driver-") + focusId, out sel)) sel.Default();
                return null;
            };

            var left = MK.Col(0, Align.Stretch); left.style.flexGrow = 1.12f; left.style.flexBasis = 0f; left.style.minWidth = 0f; left.style.minHeight = 0f;
            left.Add(tabs);
            var scrollWrap = MK.Div(); scrollWrap.style.flexGrow = 1f; scrollWrap.style.minHeight = 0f; scrollWrap.style.marginTop = 3f; scrollWrap.style.flexDirection = FlexDirection.Column; scrollWrap.Add(scroll);
            scrollWrap.style.marginLeft = -14.4f; scrollWrap.style.marginRight = -4f; left.Add(scrollWrap);
            var right = MK.Col(0, Align.Stretch); right.style.flexGrow = 1f; right.style.flexBasis = 0f; right.style.minWidth = 0f; right.style.minHeight = 0f;
            right.Add(slot); info.style.marginTop = 12.8f; right.Add(info);
            Button go = null; if (!garage) { go = goBtn(); go.style.marginTop = 12.8f; right.Add(go); }
            var body = MK.Row(0, Align.Stretch); body.style.flexGrow = 1f; body.style.minHeight = 0f; body.style.paddingTop = 16f;
            body.Add(left); var gap = MK.Div(); gap.style.width = 28.8f; gap.style.flexShrink = 0f; body.Add(gap); body.Add(right);
            ctx.On("coins", d => renderInfo());
            ctx.On("save", d => { if (d.name == "reset") refreshCards(); });
            setTab(st.tab);
            var el = MK.Div();
            el.Add(Parts.Header(ctx, garage ? "Garage" : "Pick your racer", back)); el.Add(body); el.Add(Parts.Hints(ctx, "move", "select", "tab", "back"));
            // previewing reverts to the equipped items when focus leaves the cards / info panel
            el.RegisterCallback<FocusInEvent>(e =>
            {
                var t = e.target as VisualElement; if (t == null) return;
                if (t.ClassListContains("item-card")) return; for (var p = t; p != null; p = p.parent) if (p == info) return;
                if (st.pk != save.selectedKart || st.pd != save.selectedDriver) { st.pk = save.selectedKart; st.pd = save.selectedDriver; if (g.backdrop != null) g.backdrop.SetKart(st.pk, st.pd); renderInfo(); }
            });
            return new ScreenInst
            {
                el = el, onBack = back,
                backdrop = new BackdropCfg { mode = "diorama", slot = slot, kartId = st.pk, driverId = st.pd, focus = st.tab == "drivers" ? "driver" : "kart" },
                onTab = d =>
                {
                    string nt = st.tab == "karts" ? "drivers" : "karts"; bool tabFocused = nav.Current() != null && nav.Current().ClassListContains("tab");
                    setTab(nt); MK.Sfx("ui_select");
                    if (tabFocused) { var target = nt == "karts" ? tabKarts : tabDrivers; nav.Focus(target, true); }
                },
            };
        }
    }
}
