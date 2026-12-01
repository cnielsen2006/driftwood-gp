// ItemSystemView: the render half of the ItemSystem (created by ItemSystem.Attach when a RaceView exists; a headless race never builds it).
// It owns: the item boxes (spinning rainbow crates + halos), one visual per live item entity (projectiles, traps, birds, anchor, wave, rings,
// domes, ...), the held-item model floating behind each kart, the per-kart bubble shield / ghost aura / anchor squash, particle sparkles, and the
// bridge from the sim's IItemFx sink to ParticleFx. It also installs the item HUD module on the game's HudView the first time it sees one.
// Ports of ItemSystem.js (_updateBoxVisual, _heldVisual, _statusVisual) and the visual() methods of the entity classes.
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.UI;

namespace DriftwoodGP
{
    sealed class ItemFxBridge : IItemFx
    {
        readonly ParticleFx fx; public ItemFxBridge(ParticleFx fx) { this.fx = fx; }
        public void Emit(bool add, Vector3 p, Vector3 v, float life, float size0, float size1, int c0, int c1, float a0, float a1, float gravity, float drag) { fx.Emit(add, p, v, life, size0, size1, c0, c1, a0, a1, gravity, drag); }
    }

    /// <summary>A scene visual for one entity; Tick runs every rendered frame.</summary>
    abstract class EntityVisual
    {
        public abstract void Tick(float alpha, float dt);
        public abstract void Dispose();
    }

    public sealed class ItemSystemView
    {
        readonly ItemSystem sys; readonly RaceView rv; readonly GameObject root; readonly Transform tr;
        readonly Dictionary<ItemEntity, EntityVisual> visuals = new Dictionary<ItemEntity, EntityVisual>();
        readonly List<EntityVisual> list = new List<EntityVisual>();
        readonly List<KartExtras> extras = new List<KartExtras>();
        BoxVisual[] boxes; float vt; HudView hudSeen; bool disposed, scenarioChecked;

        public ItemSystemView(ItemSystem sys, RaceView rv)
        {
            this.sys = sys; this.rv = rv;
            root = new GameObject("items"); tr = root.transform; tr.SetParent(rv.root, false);
            sys.fx = new ItemFxBridge(rv.particles);
            sys.cameraShake = a => { if (rv.chase != null) rv.chase.Shake(a); };
            BuildBoxes();
            foreach (var kv in rv.kartViews) extras.Add(new KartExtras(sys, kv, tr));
            for (int i = 0; i < sys.ents.Count; i++) OnAdded(sys.ents[i]);
            sys.EntityAdded += OnAdded; sys.EntityRemoved += OnRemoved;
        }

        // ------------------------------------------------------------------ entities
        void OnAdded(ItemEntity e)
        {
            if (disposed) return;
            EntityVisual v = null;
            var p = e as ProjectileEntity; if (p != null) v = new ProjectileVisual(p, tr);
            else { var t = e as TrapEntity; if (t != null) v = new TrapVisual(sys, t, tr);
            else { var h = e as HomerEntity; if (h != null) v = new HomerVisual(h, tr);
            else { var a = e as AnchorEntity; if (a != null) v = new AnchorVisual(a, tr);
            else { var w = e as WaveEntity; if (w != null) v = new WaveVisual(w, tr);
            else { var r = e as RingEntity; if (r != null) v = new RingVisual(r, tr);
            else { var d = e as DomeEntity; if (d != null) v = new DomeVisual(d, tr);
            else { var j = e as JellyPopEntity; if (j != null) v = new JellyVisual(j, tr);
            else { var g = e as GhostAuraEntity; if (g != null) v = new AuraVisual(sys, g, GroupOf(g.kart)); } } } } } } } }
            if (v != null) { visuals[e] = v; list.Add(v); }
        }
        Transform GroupOf(Kart k) { foreach (var x in extras) if (x.Kart == k) return x.Group; return null; }
        void OnRemoved(ItemEntity e)
        {
            EntityVisual v; if (!visuals.TryGetValue(e, out v)) return;
            visuals.Remove(e); list.Remove(v); v.Dispose();
        }

        // ------------------------------------------------------------------ boxes
        sealed class BoxVisual
        {
            public Transform crate, halo; public TintOpacity crateTint, haloTint; public float scale = 1f, pop = 0f, phase;
            // visible-items mode: `crate` is the root of a clear bubble with the item's model turning inside it
            public ItemModel bubble, item; public Transform spin; public string shownId; public Color tint = Color.white;
            public void Dispose() { if (bubble != null) bubble.Destroy(); if (item != null) item.Destroy(); bubble = item = null; }
        }

        static Mesh crateMesh;
        static Mesh CrateMesh()
        {
            if (crateMesh != null) return crateMesh;
            const float size = 1.85f, rad = 0.25f; const int segs = 6; float half = size / 2f - rad;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var idx = new List<int>();
            Vector3[] ns = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = ns[f], v = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up, u = Vector3.Cross(n, v); int b0 = verts.Count;
                for (int j = 0; j <= segs; j++) for (int i = 0; i <= segs; i++)
                    {
                        float a = (float)i / segs * 2f - 1f, b = (float)j / segs * 2f - 1f;
                        Vector3 p0 = n * size / 2f + u * a * size / 2f + v * b * size / 2f;
                        Vector3 c = new Vector3(Mathf.Clamp(p0.x, -half, half), Mathf.Clamp(p0.y, -half, half), Mathf.Clamp(p0.z, -half, half));
                        Vector3 p = c + (p0 - c).normalized * rad;
                        verts.Add(p); uvs.Add(new Vector2((float)i / segs, (float)j / segs)); cols.Add(Color.white);
                    }
                for (int j = 0; j < segs; j++) for (int i = 0; i < segs; i++)
                    {
                        int a = b0 + j * (segs + 1) + i, b = a + 1, c = a + segs + 1, d = c + 1;
                        AddTri(idx, verts, a, b, d); AddTri(idx, verts, a, d, c);
                    }
            }
            var m = new Mesh { name = "item_crate" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(idx, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return crateMesh = m;
        }
        static void AddTri(List<int> idx, List<Vector3> v, int a, int b, int c)
        {
            var cr = Vector3.Cross(v[b] - v[a], v[c] - v[a]); var ctr = (v[a] + v[b] + v[c]) / 3f;
            if (Vector3.Dot(cr, ctr) >= 0f) { idx.Add(a); idx.Add(b); idx.Add(c); } else { idx.Add(a); idx.Add(c); idx.Add(b); }
        }

        void BuildBoxes()
        {
            if (!sys.enabled || sys.boxes.Count == 0) { boxes = new BoxVisual[0]; return; }
            var crateMat = ItemMats.Opaque("crate", ItemTextures.Crate());
            var haloMat = ItemMats.Add("halo", true, -3f, 3004, ItemTextures.Halo());
            boxes = new BoxVisual[sys.boxes.Count];
            var parent = new GameObject("boxes").transform; parent.SetParent(tr, false);
            for (int i = 0; i < boxes.Length; i++)
            {
                var b = new BoxVisual { phase = i * 0.9f, pop = sys.boxes[i].active ? 1f : 0f, scale = sys.boxes[i].active ? 1f : 0f };
                if (sys.visibleItems)
                {
                    b.crate = new GameObject("itembubble").transform; b.crate.SetParent(parent, false);
                    b.spin = new GameObject("spin").transform; b.spin.SetParent(b.crate, false);
                    b.bubble = ItemModels.BubbleShield(b.crate, BubbleRadius); b.bubble.root.transform.localPosition = Vector3.zero;
                    var bc = Hex.Linear(0xc8f3ff); b.bubble.instMat.SetVector("_Color", new Vector4(bc.r, bc.g, bc.b, 0.05f));        // clear: the item inside is the point
                    var rim = b.bubble.root.transform.Find("rim"); var rimTint = rim != null ? rim.GetComponent<TintOpacity>() : null; if (rimTint != null) rimTint.Set(Hex.Linear(0xaef0ff), 0.1f);   // (the kart shield's rim is much milkier)
                }
                else { var c = MeshUtil.Make("crate", parent, CrateMesh(), crateMat, false, false); b.crate = c.transform; b.crateTint = c.AddComponent<TintOpacity>(); }
                var h = MeshUtil.Make("halo", parent, ItemModels.PlaneMesh(), haloMat, false, false); b.halo = h.transform; b.haloTint = h.AddComponent<TintOpacity>();
                boxes[i] = b;
            }
            UpdateBoxes(0f);
        }
        public void BoxRespawned(int i) { if (i >= 0 && i < boxes.Length) boxes[i].pop = 0f; }

        const float BubbleRadius = 1.1f, BubbleItemScale = 2.0f;
        /// <summary>Visible-items mode: (re)build the model inside box bubble `a` when the item the box holds changes.</summary>
        static void ShowBoxItem(BoxVisual a, string id)
        {
            if (a.shownId == id) return;
            a.shownId = id; if (a.item != null) { a.item.Destroy(); a.item = null; }
            var def = ItemData.ById(id); a.tint = def != null ? Color.Lerp(Hex.Linear(def.color), Color.white, 0.25f) : Color.white;
            float sc, yo; var m = KartExtras.BuildHeld(id, out sc, out yo); if (m == null) return;
            a.item = m; m.root.transform.SetParent(a.spin, false); m.root.transform.localScale = Vector3.one * sc * BubbleItemScale; m.root.transform.localPosition = new Vector3(0f, yo * BubbleItemScale * 0.5f, 0f);
        }

        static Color Hsl(float h, float s, float l)
        {
            float c = (1f - Mathf.Abs(2f * l - 1f)) * s, hp = h * 6f, x = c * (1f - Mathf.Abs(hp % 2f - 1f)), m = l - c / 2f; float r = 0, g = 0, b = 0;
            if (hp < 1) { r = c; g = x; } else if (hp < 2) { r = x; g = c; } else if (hp < 3) { g = c; b = x; } else if (hp < 4) { g = x; b = c; } else if (hp < 5) { r = x; b = c; } else { r = c; b = x; }
            return new Color(r + m, g + m, b + m, 1f);
        }

        void UpdateBoxes(float dt)
        {
            for (int i = 0; i < boxes.Length; i++)
            {
                var b = sys.boxes[i]; var a = boxes[i];
                if (b.active) { a.pop = Mathf.Min(1f, a.pop + dt / 0.55f); float k = a.pop, back = 1f + 2.4f * Mathf.Pow(k - 1f, 3f) + 1.4f * Mathf.Pow(k - 1f, 2f); a.scale = Mathf.Max(0f, k >= 1f ? 1f : back * k); }
                else { a.pop = 0f; a.scale = MathX.Damp(a.scale, 0f, 24f, dt); if (a.scale < 0.02f) a.scale = 0f; }
                float bob = Mathf.Sin(vt * 2.4f + a.phase) * 0.14f, sc = a.scale;
                bool vis = sc > 0f; if (a.crate.gameObject.activeSelf != vis) { a.crate.gameObject.SetActive(vis); a.halo.gameObject.SetActive(vis); }
                if (!vis) continue;
                Color col;
                if (a.bubble != null)
                {
                    ShowBoxItem(a, b.item);
                    a.crate.SetPositionAndRotation(new Vector3(b.pos.x, b.pos.y + bob, b.pos.z), Quaternion.identity);
                    a.spin.localRotation = Quaternion.Euler(0f, -(vt * 1.4f + a.phase) * Mathf.Rad2Deg, 0f);
                    col = a.tint;
                }
                else
                {
                    a.crate.SetPositionAndRotation(new Vector3(b.pos.x, b.pos.y + bob, b.pos.z), Quaternion.Euler((0.35f + Mathf.Sin(vt * 1.3f + a.phase) * 0.12f) * Mathf.Rad2Deg, -(vt * 1.7f + a.phase) * Mathf.Rad2Deg, -0.25f * Mathf.Rad2Deg));
                    col = Hsl((vt * 0.12f + i * 0.083f) % 1f, 1f, 0.56f);
                    a.crateTint.Set(col, 1f);
                }
                a.crate.localScale = new Vector3(sc, sc, sc);
                a.haloTint.Set(col, 1f);
                float hs = sc * (1f + 0.08f * Mathf.Sin(vt * 3f + a.phase)) * 2.2f;
                a.halo.SetPositionAndRotation(new Vector3(b.pos.x, b.pos.y - 1.12f, b.pos.z), Quaternion.identity); a.halo.localScale = new Vector3(hs, 1f, hs);
            }
        }

        // ------------------------------------------------------------------ per frame
        public void Tick(float alpha, float dt)
        {
            if (disposed) return;
            vt += dt;
            if (!scenarioChecked) { scenarioChecked = true; ItemScenarios.AttachIfRequested(rv.race, sys); }
            UpdateBoxes(dt);
            // sparkles around boxes near the camera
            var ct = rv.race.cameraTarget;
            if (boxes.Length > 0 && ct != null && Fx.Rand() < 0.5f)
            {
                var b = sys.boxes[(int)(Fx.Rand() * boxes.Length) % boxes.Length]; var cp = ct.visPos;
                if (b.active && (b.pos.x - cp.x) * (b.pos.x - cp.x) + (b.pos.z - cp.z) * (b.pos.z - cp.z) < 70f * 70f)
                {
                    float a = Fx.Rand() * 6.28f, r = 0.9f + Fx.Rand() * 0.5f;
                    sys.Emit(true, b.pos.x + Mathf.Cos(a) * r, b.pos.y + (Fx.Rand() - 0.3f) * 1.2f, b.pos.z + Mathf.Sin(a) * r, 0f, 0.8f, 0f, 0.7f, 0.28f, 0.02f, 0xffffff, 0xfff2a0, 1f, 0f);
                }
            }
            for (int i = 0; i < list.Count; i++) list[i].Tick(alpha, dt);
            for (int i = 0; i < extras.Count; i++) extras[i].Tick(dt);
            // the item HUD joins the game's HudView the first time we see it
            var g = Game.Instance;
            if (g != null && g.hud != null && g.hud != hudSeen && g.race == sys.race) { hudSeen = g.hud; ItemHudModule.Install(g.hud); }
        }

        public void Dispose()
        {
            if (disposed) return; disposed = true;
            sys.EntityAdded -= OnAdded; sys.EntityRemoved -= OnRemoved;
            foreach (var v in list) v.Dispose(); list.Clear(); visuals.Clear();
            foreach (var x in extras) x.Dispose(); extras.Clear();
            if (boxes != null) foreach (var b in boxes) b.Dispose();
            if (root != null) Object.Destroy(root);
        }

        // ================================================================== per-kart extras
        /// <summary>Held-item model, bubble shield, ghost aura anchor and the anchor squash for one kart.</summary>
        public sealed class KartExtras
        {
            readonly ItemSystem sys; readonly KartView kv; readonly Kart kart; ItemModel held, bubble; string heldId; Transform heldRoot; bool kvShieldHidden;
            public ItemModel aura; Material auraMat;
            public KartExtras(ItemSystem sys, KartView kv, Transform parent) { this.sys = sys; this.kv = kv; kart = kv.kart; }
            public Transform Group { get { return kv.model.group; } }
            public Kart Kart { get { return kart; } }

            internal static ItemModel BuildHeld(string id, out float scale, out float yOff)
            {
                scale = 0.42f; yOff = 0f;
                switch (id)
                {
                    case "chili": return ItemModels.Chili();
                    case "triple": return ItemModels.TripleChili();
                    case "coconut": return ItemModels.Coconut();
                    case "gull": return ItemModels.Gull();
                    case "crab": scale = 0.42f * 0.5f; return ItemModels.CrabTrap();
                    case "slick": scale = 0.42f * 0.3f; yOff = -0.2f; return ItemModels.Slick();
                    case "bubble": return ItemModels.HeldBubble();
                    case "jelly": scale = 0.42f * 0.8f; yOff = 0.2f; return ItemModels.Jelly();
                    case "storm": return ItemModels.Tornado();
                    case "anchor": scale = 0.42f * 0.4f; yOff = -0.6f; return ItemModels.Anchor();
                }
                return null;
            }

            public void Tick(float dt)
            {
                var S = sys.S(kart); var grp = kv.model.group; if (grp == null) return;
                // ---- held item
                string id = kart.heldItem != null ? kart.heldItem.id : null;
                if (id != heldId)
                {
                    if (held != null) { held.Destroy(); held = null; heldRoot = null; }
                    heldId = id;
                    if (id != null)
                    {
                        float sc, yo; var m = BuildHeld(id, out sc, out yo);
                        if (m != null) { held = m; heldRoot = new GameObject("held").transform; heldRoot.SetParent(grp, false); m.root.transform.SetParent(heldRoot, false); m.root.transform.localScale = Vector3.one * sc; m.root.transform.localPosition = new Vector3(0f, yo, 0f); }
                    }
                }
                if (heldRoot != null)
                {
                    S.heldT += dt;
                    heldRoot.localPosition = new Vector3(0f, 1.0f + Mathf.Sin(S.heldT * 4f) * 0.05f, -1.7f);
                    heldRoot.localRotation = Quaternion.Euler(0f, -S.heldT * 1.8f * Mathf.Rad2Deg, 0f);
                }
                // ---- bubble shield
                bool shield = kart.shieldTime > 0f;
                if (shield && bubble == null)
                {
                    bubble = ItemModels.BubbleShield(grp, 1.75f);
                    var old = grp.Find("shield"); if (old != null && !kvShieldHidden) { var mr = old.GetComponent<MeshRenderer>(); if (mr != null) mr.enabled = false; kvShieldHidden = true; }
                }
                if (bubble != null)
                {
                    if (bubble.root.activeSelf != shield) bubble.root.SetActive(shield);
                    if (shield)
                    {
                        float pulse = 1f + Mathf.Sin(kart.time * 6f) * 0.05f; bubble.root.transform.localScale = Vector3.one * pulse;
                        float a = kart.shieldTime < 2f ? 0.12f + 0.16f * (Mathf.Floor(kart.time * 8f) % 2f) : 0.28f;
                        var c = Hex.Linear(0x9be9ff); bubble.instMat.SetVector("_Color", new Vector4(c.r, c.g, c.b, a));
                        if (sys.fx != null && Fx.Rand() < 0.55f)
                        {
                            float an = Fx.Rand() * 6.28f, u = Fx.Rand() * 1.6f - 0.4f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)) * 1.75f; var p = kart.visPos;
                            sys.Emit(true, p.x + Mathf.Cos(an) * r, p.y + 0.8f + u * 1.75f, p.z + Mathf.Sin(an) * r, 0f, 0f, 0f, 0.45f, 0.32f, 0.02f, 0xffffff, 0x9be9ff, 1f, 0f);
                        }
                    }
                }
                // ---- anchor squash
                var body = kv.model.body;
                if (body != null)
                {
                    if (S.squash > 0f) { float k = Mathf.Max(0f, S.squash / 1.3f); var s = body.localScale; s.y = 1f - 0.55f * Mathf.Min(1f, Mathf.Min(k * 3f, (1f - k) * 8f)); body.localScale = s; }
                    else if (body.localScale.y != 1f) { var s = body.localScale; s.y = 1f; body.localScale = s; }
                }
            }

            public void Dispose()
            {
                if (held != null) held.Destroy(); if (bubble != null) bubble.Destroy(); if (aura != null) aura.Destroy(); if (heldRoot != null) Object.Destroy(heldRoot.gameObject);
                if (kv != null && kv.model != null && kv.model.body != null) { var s = kv.model.body.localScale; s.y = 1f; kv.model.body.localScale = s; }
            }
        }

        // ================================================================== entity visuals
        sealed class ProjectileVisual : EntityVisual
        {
            readonly ProjectileEntity e; readonly GameObject go; readonly ItemModel model; float rx, rz;
            public ProjectileVisual(ProjectileEntity e, Transform parent)
            {
                this.e = e; go = new GameObject(e.kind); go.transform.SetParent(parent, false);
                model = e.pie ? ItemModels.Pie(go.transform) : ItemModels.Coconut(go.transform); model.root.transform.localScale = Vector3.one * e.visualScale;
                go.transform.position = e.pos;
            }
            public override void Tick(float alpha, float dt)
            {
                go.transform.position = Vector3.Lerp(e.prev, e.pos, alpha);
                rx += 0.35f * 60f * dt; rz -= 0.12f * 60f * dt;
                model.root.transform.localRotation = Quaternion.Euler(rx * Mathf.Rad2Deg, 0f, rz * Mathf.Rad2Deg);
            }
            public override void Dispose() { if (go != null) Object.Destroy(go); }
        }

        sealed class TrapVisual : EntityVisual
        {
            readonly TrapEntity e; readonly GameObject go; readonly ItemModel model; float scale; readonly float yaw0;
            public TrapVisual(ItemSystem sys, TrapEntity e, Transform parent)
            {
                this.e = e; go = new GameObject(e.kind); go.transform.SetParent(parent, false);
                model = e.slick ? ItemModels.Slick(go.transform) : ItemModels.CrabTrap(go.transform);
                yaw0 = sys.simRng.NextF() * 360f;
                go.transform.position = e.pos; go.transform.rotation = Quaternion.FromToRotation(Vector3.up, e.q.normal) * Quaternion.Euler(0f, yaw0, 0f);
                go.transform.localScale = Vector3.one * 0.001f;
            }
            public override void Tick(float alpha, float dt)
            {
                bool live = e.state == TrapState.Live;
                float target = live ? 1f : 0f;
                if (live && e.life < 3f) target = 0.85f + 0.15f * Mathf.Sin(e.t * 14f);          // blink when about to expire
                scale += (target - scale) * Mathf.Min(1f, (live ? 9f : 16f) * dt);
                float pop = e.t < 0.3f ? 1f + 0.35f * Mathf.Sin(e.t / 0.3f * Mathf.PI) : 1f;
                go.transform.localScale = Vector3.one * Mathf.Max(0.001f, scale * pop);
                if (e.slick) { bool vis = Mathf.FloorToInt(e.t * 2.5f) % 2 == 0 || !live; if (model.shine.gameObject.activeSelf != vis) model.shine.gameObject.SetActive(vis); }
                else { ItemModels.SetClaws(model, live ? 0f : 1f, e.t); var p = model.crab.localPosition; p.y = 0.45f + Mathf.Sin(e.t * 3f) * 0.04f; model.crab.localPosition = p; }
            }
            public override void Dispose() { if (go != null) Object.Destroy(go); }
        }

        sealed class HomerVisual : EntityVisual
        {
            readonly HomerEntity e; readonly GameObject go; readonly ItemModel model; float yaw;
            public HomerVisual(HomerEntity e, Transform parent)
            {
                this.e = e; go = new GameObject(e.kind); go.transform.SetParent(parent, false);
                model = e.kind == "parrot" ? ItemModels.Parrot(go.transform) : ItemModels.Gull(go.transform); model.root.transform.localScale = Vector3.one * 1.25f;
                yaw = e.yaw; go.transform.position = e.pos; go.transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
            }
            public override void Tick(float alpha, float dt)
            {
                go.transform.position = Vector3.Lerp(e.prev, e.pos, alpha);
                float dx = e.pos.x - e.prev.x, dz = e.pos.z - e.prev.z;
                if (dx * dx + dz * dz > 1e-6f) yaw = Mathf.Atan2(dx, dz);
                go.transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                model.root.transform.localRotation = Web.Rot(0f, 0f, Mathf.Sin(e.t * 3f) * 0.12f);
                model.root.transform.localPosition = new Vector3(0f, Mathf.Sin(e.t * 14f) * 0.06f, 0f);
                ItemModels.FlapWings(model, e.t * 22f);
            }
            public override void Dispose() { if (go != null) Object.Destroy(go); }
        }

        sealed class AnchorVisual : EntityVisual
        {
            readonly AnchorEntity e; readonly GameObject go; readonly Transform shadow, beam; readonly TintOpacity shadowTint, beamTint; readonly ItemModel anchor; bool anchorOn;
            public AnchorVisual(AnchorEntity e, Transform parent)
            {
                this.e = e; go = new GameObject("anchor"); go.transform.SetParent(parent, false);
                var sh = MeshUtil.Make("shadow", go.transform, ItemModels.PlaneMesh(), ItemMats.Alpha("target", true, -4f, 3003, ItemTextures.Target()), false, false); shadow = sh.transform; shadowTint = sh.AddComponent<TintOpacity>();
                anchor = ItemModels.Anchor(go.transform); anchor.root.SetActive(false);
                var bm = MeshUtil.Make("beam", go.transform, ItemModels.BeamMesh(), ItemMats.Add("beam", true, 0f, 3004), false, false); beam = bm.transform; beamTint = bm.AddComponent<TintOpacity>();
                beamTint.color = Hex.Linear(0xff3b30); beamTint.SetOpacity(0.3f);
                shadow.position = e.lockPos; beam.position = e.lockPos;
            }
            public override void Tick(float alpha, float dt)
            {
                var lk = e.lockPos;
                if (e.phase == AnchorPhase.Warn)
                {
                    float k = e.t / AnchorEntity.Warn;
                    var sp = Vector3.Lerp(shadow.position, lk, 1f - Mathf.Exp(-18f * dt)); sp.y = lk.y + 0.12f; shadow.position = sp;
                    float r = (9f - 5f * Mathf.Min(1f, k * 1.1f)) * 0.5f + 0.4f; float s = r * (1f + 0.08f * Mathf.Sin(e.t * (14f + 14f * k))) * 1.5f;
                    shadow.localScale = new Vector3(s, 1f, s); shadowTint.SetOpacity(0.55f + 0.4f * (0.5f + 0.5f * Mathf.Sin(e.t * (10f + 18f * k))));
                    shadow.rotation = Quaternion.Euler(0f, e.t * 1.5f * Mathf.Rad2Deg, 0f);
                    beam.position = sp; beam.localScale = new Vector3(1f, e.H == AnchorEntity.Height ? 1f : (e.H + 0.3f) / 40f, 1f);
                    beamTint.SetOpacity(0.18f + 0.22f * (0.5f + 0.5f * Mathf.Sin(e.t * (10f + 18f * k))));
                }
                else if (e.phase == AnchorPhase.Fall)
                {
                    if (!anchorOn) { anchorOn = true; anchor.root.SetActive(true); }
                    var sp = new Vector3(shadow.position.x, lk.y + 0.12f, shadow.position.z); shadow.position = sp;
                    float s = AnchorEntity.Radius * 0.9f * 1.5f; shadow.localScale = new Vector3(s, 1f, s); shadowTint.SetOpacity(0.9f); beam.position = sp; beamTint.SetOpacity(0.5f);
                    anchor.root.transform.SetPositionAndRotation(new Vector3(lk.x, e.anchorY, lk.z), Quaternion.Euler(0f, e.t * 3f * Mathf.Rad2Deg, 0f));
                }
                else
                {
                    float k = e.stuckT / 1.3f;
                    anchor.root.transform.position = new Vector3(lk.x, lk.y - Mathf.Max(0f, k - 0.6f) * 5f, lk.z);
                    shadowTint.SetOpacity(Mathf.Max(0f, 0.9f - k * 2f)); float s = AnchorEntity.Radius * 1.5f * (1f + k); shadow.localScale = new Vector3(s, 1f, s);
                    if (beam.gameObject.activeSelf) beam.gameObject.SetActive(false);
                }
            }
            public override void Dispose() { if (anchor != null) anchor.Destroy(); if (go != null) Object.Destroy(go); }
        }

        sealed class WaveVisual : EntityVisual
        {
            readonly WaveEntity e; readonly GameObject go; readonly ItemModel model;
            public WaveVisual(WaveEntity e, Transform parent) { this.e = e; go = new GameObject("wave"); go.transform.SetParent(parent, false); model = ItemModels.Wave(go.transform); Place(0f); }
            void Place(float dt)
            {
                e.grow = Mathf.Min(1f, e.grow + dt * 3f);
                go.transform.SetPositionAndRotation(e.pos, Quaternion.Euler(0f, e.yaw * Mathf.Rad2Deg, 0f));
                go.transform.localScale = new Vector3(e.hw * 2f, (0.6f + 0.4f * e.grow) * e.Fade, 1f);
                model.body.localPosition = new Vector3(0f, Mathf.Sin(e.t * 6f) * 0.1f, 0f);
            }
            public override void Tick(float alpha, float dt) { Place(dt); }
            public override void Dispose() { if (go != null) Object.Destroy(go); }
        }

        sealed class RingVisual : EntityVisual
        {
            readonly RingEntity e; readonly GameObject go; readonly TintOpacity tint;
            public RingVisual(RingEntity e, Transform parent)
            {
                this.e = e; var mat = e.additive ? ItemMats.Add("ring", true, 0f, 3002) : ItemMats.Alpha("ring", true, 0f, 3002);
                go = MeshUtil.Make("ring", parent, e.filled ? ItemModels.DiscMesh() : ItemModels.RingMesh(), mat, false, false); go.transform.position = new Vector3(e.x, e.y, e.z);
                tint = go.AddComponent<TintOpacity>(); tint.color = Hex.Linear(e.color); Tick(0f, 0f);
            }
            public override void Tick(float alpha, float dt)
            {
                float k = Mathf.Min(1f, e.t / e.life), ee = 1f - (1f - k) * (1f - k), s = e.r0 + (e.r1 - e.r0) * ee;
                go.transform.localScale = new Vector3(s, s, s); tint.SetOpacity(e.opacity * (1f - k) * (1f - k * 0.3f));
            }
            public override void Dispose() { if (go != null) Object.Destroy(go); }
        }

        sealed class DomeVisual : EntityVisual
        {
            readonly DomeEntity e; readonly GameObject go; readonly TintOpacity tint;
            public DomeVisual(DomeEntity e, Transform parent)
            {
                this.e = e; var mat = e.additive ? ItemMats.Add("dome", false, 0f, 3002) : ItemMats.Alpha("dome", false, 0f, 3002);
                go = MeshUtil.Make("dome", parent, ItemModels.SphereMesh(), mat, false, false); go.transform.position = new Vector3(e.x, e.y, e.z);
                tint = go.AddComponent<TintOpacity>(); tint.color = Hex.Linear(e.color); Tick(0f, 0f);
            }
            public override void Tick(float alpha, float dt)
            {
                float k = Mathf.Min(1f, e.t / e.life), ee = 1f - (1f - k) * (1f - k), s = e.r0 + (e.r1 - e.r0) * ee;
                if (e.follow != null) go.transform.position = new Vector3(e.follow.visPos.x, e.follow.visPos.y + 0.8f, e.follow.visPos.z);
                go.transform.localScale = new Vector3(s, s, s); tint.SetOpacity(e.opacity * (1f - k));
            }
            public override void Dispose() { if (go != null) Object.Destroy(go); }
        }

        sealed class JellyVisual : EntityVisual
        {
            readonly JellyPopEntity e; readonly ItemModel model;
            public JellyVisual(JellyPopEntity e, Transform parent) { this.e = e; model = ItemModels.Jelly(parent); Tick(0f, 0f); }
            public override void Tick(float alpha, float dt)
            {
                var t = model.root.transform; var p = e.kart.visPos;
                t.position = new Vector3(p.x, p.y + 2.6f + e.t * 0.8f, p.z);
                float s = 1.15f * (1f + 0.2f * Mathf.Sin(e.t * 28f)) * (e.t > 0.4f ? 1f + (e.t - 0.4f) * 6f : 1f);
                t.localScale = new Vector3(s, 1.15f, s); t.rotation = Quaternion.Euler(0f, e.t * 6f * Mathf.Rad2Deg, 0f);
            }
            public override void Dispose() { if (model != null) model.Destroy(); }
        }

        /// <summary>Ghost Run: additive glow sphere around the kart while the status lasts.</summary>
        sealed class AuraVisual : EntityVisual
        {
            readonly ItemSystem sys; readonly GhostAuraEntity e; readonly GameObject go; readonly TintOpacity tint;
            public AuraVisual(ItemSystem sys, GhostAuraEntity e, Transform parent)
            {
                this.sys = sys; this.e = e;
                go = MeshUtil.Make("ghostAura", parent, ItemModels.SphereMesh(), ItemMats.Add("aura", false, 0f, 3002), false, false);
                go.transform.localPosition = new Vector3(0f, 0.8f, 0f); go.transform.localScale = Vector3.one * 1.6f;
                tint = go.AddComponent<TintOpacity>(); tint.color = Hex.Linear(0xaecbff); tint.SetOpacity(0.24f);
            }
            public override void Tick(float alpha, float dt)
            {
                float left = e.TimeLeft(sys);
                tint.SetOpacity(left < 1.2f ? 0.1f + 0.12f * (Mathf.Floor(e.t * 10f) % 2f) : 0.24f + 0.06f * Mathf.Sin(e.t * 8f));
                go.transform.localScale = Vector3.one * 1.6f * (1f + 0.05f * Mathf.Sin(e.t * 6f));
            }
            public override void Dispose() { if (go != null) Object.Destroy(go); }
        }
    }
}
