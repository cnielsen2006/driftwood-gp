// RaceView: the render half of a Race. Builds the environment, kart views, particles and coins for a Race, applies the chase camera to a
// Unity Camera and reacts to the race events (sparks, dust, camera shake) and to entities added later (IRaceEntityView). The Race itself
// stays plain C# - a headless race never creates a RaceView.
//
//   var view = RaceView.Create(race, camera, new RaceViewOptions { shadows = true, shadowSize = 2048, particles = 1f });
//   each frame (after race.Update): view.Tick(dt)         view.Dispose()
// Extension: entities implementing IRaceEntityView get Attach(view) (view.root is their parent Transform, view.particles the shared FX) and
// UpdateVisual(alpha, dt, view) every frame. view.chase exposes the ChaseCamera (Shake, Snap).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public sealed class RaceViewOptions { public bool shadows = true; public int shadowSize = 2048; public float particles = 1f, propDensity = 1f; }

    public sealed class RaceView : MonoBehaviour
    {
        [System.NonSerialized] public Race race; [System.NonSerialized] public Camera cam; [System.NonSerialized] public ChaseCamera chase = new ChaseCamera();
        [System.NonSerialized] public SceneEnvironment env; [System.NonSerialized] public ParticleFx particles; [System.NonSerialized] public Transform root;
        public readonly List<KartView> kartViews = new List<KartView>();
        readonly List<IRaceEntityView> entityViews = new List<IRaceEntityView>();
        readonly Dictionary<Kart, IEngineVoice> engines = new Dictionary<Kart, IEngineVoice>();
        readonly Dictionary<IRaceEntity, IRaceEntityView> viewOf = new Dictionary<IRaceEntity, IRaceEntityView>();
        Dictionary<string, ILoopVoice> loops;
        readonly List<Action> unsubs = new List<Action>();
        GameObject[] coinObjs; Mesh coinMesh; float clock;
        bool shadowsOn; public bool freeCam;   // freeCam: someone else (debug / screenshot runner) positions the camera

        public static RaceView Create(Race race, Camera cam, RaceViewOptions q)
        {
            var go = new GameObject("RaceView");
            var v = go.AddComponent<RaceView>();
            v.Init(race, cam, q ?? new RaceViewOptions()); return v;
        }

        void Init(Race race, Camera cam, RaceViewOptions q)
        {
            this.race = race; this.cam = cam; root = transform; shadowsOn = q.shadows;
            var theme = Themes.Get(race.track.themeId);
            env = SceneEnvironment.Build(race.track, theme, root, new EnvOptions { shadows = q.shadows, shadowSize = q.shadowSize, propDensity = q.propDensity });
            env.SetShadows(q.shadows, q.shadowSize);
            if (Quality.Mobile) chase.far = Mathf.Min(chase.far, theme.fog.far * 1.1f + 40f);      // beyond the fog everything is the fog colour already: do not draw it
            particles = new ParticleFx(root, 1600) { density = Mathf.Clamp01(q.particles), enabled = q.particles > 0f };
            foreach (var k in race.karts) kartViews.Add(new KartView(k, root));
            BuildCoins();
            foreach (var e in race.Entities) OnEntityAdded(e);
            race.EntityAdded += OnEntityAdded; race.EntityRemoved += OnEntityRemoved;
            Subscribe();
            WireAudio();
            if (race.cameraTarget != null) { foreach (var k in race.karts) k.UpdateVisual(1f, 1f / 60f); chase.Snap(race.cameraTarget); chase.Apply(cam); }
        }

        // ---------------------------------------------------------------- events -> FX
        bool Mine(EvData d) { return d.race == race; }
        void Subscribe()
        {
            Func<string, Action<EvData>, Action> on = (n, fn) => Events.Bus.On(n, d => { if (Mine(d)) fn(d); });
            unsubs.Add(on("wall", d =>
            {
                var k = d.kart; if (k == race.cameraTarget) chase.Shake(Mathf.Min(0.5f, d.strength * 0.03f));
                var f = k.forward; var r = k.right; float side = k.q.lateral > 0f ? 1f : -1f;
                for (int i = 0; i < Mathf.Min(14, 4 + (int)d.strength); i++)
                    particles.Emit(true, new Vector3(k.pos.x + r.x * side * 0.9f, k.pos.y + 0.5f, k.pos.z + r.z * side * 0.9f),
                        new Vector3(f.x * 3f + (Fx.Rand() - 0.5f) * 6f - r.x * side * 2f, 1f + Fx.Rand() * 3f, f.z * 3f + (Fx.Rand() - 0.5f) * 6f - r.z * side * 2f), 0.35f, 0.28f, 0.04f, 0xfff0a0, 0xff8a20, 1f, 0f, 10f);
            }));
            unsubs.Add(on("land", d =>
            {
                var k = d.kart; if (k == race.cameraTarget) chase.Shake(Mathf.Min(0.35f, d.impact * 0.02f));
                int n = Mathf.Min(14, 4 + (int)d.impact);
                for (int i = 0; i < n; i++)
                {
                    float a = Fx.Rand() * Mathf.PI * 2f;
                    particles.Emit(false, new Vector3(k.pos.x, k.pos.y + 0.1f, k.pos.z), new Vector3(Mathf.Cos(a) * 3f, 0.8f, Mathf.Sin(a) * 3f), 0.6f, 0.6f, 2.2f, 0xfff0c8, 0xf0dcae, 0.55f, 0f, 0f, 2f);
                }
            }));
            unsubs.Add(on("spinout", d => { if (d.kart == race.cameraTarget) chase.Shake(0.4f); }));
            unsubs.Add(on("results", d => GameAudio.PlayMusic("results")));      // web flow.js: the results tune replaces the race music
            unsubs.Add(on("bump", d =>
            {
                var rf = race.cameraTarget; if (d.a == rf || d.b == rf) chase.Shake(Mathf.Min(0.4f, d.strength * 0.04f));
                for (int n = 0; n < 6; n++) particles.Emit(true, d.pos, new Vector3((Fx.Rand() - 0.5f) * 6f, 1f + Fx.Rand() * 3f, (Fx.Rand() - 0.5f) * 6f), 0.3f, 0.25f, 0.04f, 0xffffff, 0xffd060, 1f, 0f, 8f);
            }));
            unsubs.Add(on("coin", d =>
            {
                var c = d.pos;
                for (int n = 0; n < 6; n++) particles.Emit(true, c, new Vector3((Fx.Rand() - 0.5f) * 4f, 1f + Fx.Rand() * 3f, (Fx.Rand() - 0.5f) * 4f), 0.4f, 0.3f, 0.05f, 0xffe066, 0xffa800, 1f, 0f, 6f);
            }));
        }

        // ---------------------------------------------------------------- coins
        void BuildCoins()
        {
            var coins = race.track.coins; if (coins.Count == 0) return;
            var m = new Mesher(); m.Cyl(0.62f, 0.62f, 0.14f, 16, 0xffc72c, new Xf { rx = Mathf.PI / 2f });
            coinMesh = m.Build("coin");
            var mat = DWMaterials.LitEmissive(0x7a4a00);
            coinObjs = new GameObject[coins.Count];
            var parent = new GameObject("coins").transform; parent.SetParent(root, false);
            for (int i = 0; i < coins.Count; i++) { coinObjs[i] = MeshUtil.Make("coin", parent, coinMesh, mat, false, false); coinObjs[i].transform.position = coins[i].pos; }
        }

        void UpdateCoins(float t)
        {
            if (coinObjs == null) return;
            var coins = race.track.coins;
            for (int i = 0; i < coinObjs.Length; i++)
            {
                bool alive = race.coinState[i] != 0;
                if (coinObjs[i].activeSelf != alive) coinObjs[i].SetActive(alive);
                if (!alive) continue;
                var p = coins[i].pos; p.y += Mathf.Sin(t * 2.4f + i) * 0.08f;
                coinObjs[i].transform.SetPositionAndRotation(p, Quaternion.Euler(0f, (t * 3.2f + i * 0.7f) * Mathf.Rad2Deg, 0f));
            }
        }

        // ---------------------------------------------------------------- entities
        void OnEntityAdded(IRaceEntity e)
        {
            var v = e as IRaceEntityView; if (v == null || viewOf.ContainsKey(e)) return;
            v.Attach(this); entityViews.Add(v); viewOf[e] = v;
        }
        void OnEntityRemoved(IRaceEntity e)
        {
            IRaceEntityView v; if (!viewOf.TryGetValue(e, out v)) return;
            v.Dispose(); entityViews.Remove(v); viewOf.Remove(e);
        }

        // ---------------------------------------------------------------- audio
        void WireAudio()
        {
            try
            {
                loops = new Dictionary<string, ILoopVoice>();
                if (race.player != null) foreach (var n in GameAudio.LoopNames) loops[n] = GameAudio.CreateLoop(n);
            }
            catch (Exception) { loops = null; }
        }

        List<KeyValuePair<float, Kart>> near = new List<KeyValuePair<float, Kart>>(); HashSet<Kart> want = new HashSet<Kart>(); List<Kart> gone = new List<Kart>();
        void AudioFrame(float dt)
        {
            var rf = race.cameraTarget; if (rf == null) return;
            var r = rf.right; float duck = race.results != null ? 0.25f : 1f;
            want.Clear(); want.Add(rf); near.Clear();
            foreach (var k in race.karts) { if (k == rf) continue; float d = Mathf.Sqrt((k.pos.x - rf.pos.x) * (k.pos.x - rf.pos.x) + (k.pos.z - rf.pos.z) * (k.pos.z - rf.pos.z)); if (d < 60f) near.Add(new KeyValuePair<float, Kart>(d, k)); }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < Mathf.Min(3, near.Count); i++) want.Add(near[i].Value);
            foreach (var k in want)
            {
                IEngineVoice e; if (!engines.TryGetValue(k, out e)) { e = GameAudio.CreateEngine(); engines[k] = e; }
                float d = k == rf ? 0f : Mathf.Sqrt((k.pos.x - rf.pos.x) * (k.pos.x - rf.pos.x) + (k.pos.z - rf.pos.z) * (k.pos.z - rf.pos.z));
                float vmax = Mathf.Max(10f, k.stats.maxSpeed * 1.1f);
                float rpm = MathX.Clamp(0.12f + 0.88f * Mathf.Abs(k.vF) / vmax + (k.boosting ? 0.1f : 0f) + (k.grounded ? 0f : 0.15f), 0f, 1f);
                float pan = k == rf ? 0f : MathX.Clamp(((k.pos.x - rf.pos.x) * r.x + (k.pos.z - rf.pos.z) * r.z) / 30f, -1f, 1f);
                e.Update(rpm, MathX.Clamp(k.control.throttle, 0f, 1f), (k == rf ? 1f : MathX.Clamp(1f - d / 60f, 0f, 1f) * 0.55f) * duck, pan);
            }
            gone.Clear(); foreach (var kv in engines) if (!want.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var k in gone) { engines[k].Stop(); engines.Remove(k); }
            if (loops != null && race.player != null)
            {
                var k = race.player.kart;
                loops["skid"].Update((k.drifting || k.slideTime > 0f ? 0.7f : 0f) * duck, 0f, 1f);
                loops["offroad"].Update((k.grounded && k.surface == Surf.Sand && k.vF > 3f ? MathX.Clamp(k.vF / 25f, 0f, 1f) : 0f) * duck, 0f, 1f);
                loops["boost_flame"].Update((k.boosting ? 0.8f : 0f) * duck, 0f, 1f);
                loops["wind"].Update(MathX.Clamp((k.vF - 12f) / 25f, 0f, 1f) * 0.6f * duck, 0f, 0.8f + k.vF / 60f);
            }
        }

        // ---------------------------------------------------------------- per frame
        public void SetQuality(bool shadows, int shadowSize, float particleDensity)
        {
            shadowsOn = shadows; env.SetShadows(shadows, shadowSize);
            particles.density = Mathf.Clamp01(particleDensity); particles.enabled = particleDensity > 0f;
        }

        public void SetCameraTarget(Kart k) { race.SetCameraTarget(k); k.UpdateVisual(1f, 1f / 60f); chase.Snap(k); chase.Apply(cam); }

        /// <summary>Visual update for one rendered frame; the race has already advanced (race.alpha is the sub-step interpolation).</summary>
        public void Tick(float dt)
        {
            clock += dt;
            var target = race.cameraTarget;
            foreach (var k in race.karts) k.UpdateVisual(race.alpha, dt);
            Vector3 camPos = chase.pos; bool hasCam = true;
            for (int i = 0; i < kartViews.Count; i++) kartViews[i].Tick(dt, particles, camPos, hasCam, shadowsOn, kartViews[i].kart == target);
            if (target != null && !freeCam) { chase.Update(dt, target, race.track); chase.Apply(cam); }
            particles.Update(dt);
            env.Update(dt, cam, target != null ? target.visPos : Vector3.zero, target != null);
            UpdateCoins(clock);
            for (int i = 0; i < entityViews.Count; i++) entityViews[i].UpdateVisual(race.alpha, dt, this);
            AudioFrame(dt);
        }

        void OnDestroy() { Dispose(); }

        bool disposed;
        public void Dispose()
        {
            if (disposed) return; disposed = true;
            if (race != null) { race.EntityAdded -= OnEntityAdded; race.EntityRemoved -= OnEntityRemoved; }
            foreach (var u in unsubs) u(); unsubs.Clear();
            foreach (var v in entityViews) v.Dispose(); entityViews.Clear();
            foreach (var e in engines.Values) e.Stop(); engines.Clear();
            if (loops != null) foreach (var l in loops.Values) l.Stop();
            foreach (var kv in kartViews) kv.Dispose(); kartViews.Clear();
            if (particles != null) particles.Dispose();
            if (env != null) env.Dispose();
            if (coinMesh != null) Destroy(coinMesh);
            if (this != null && gameObject != null) Destroy(gameObject);
        }
    }
}
