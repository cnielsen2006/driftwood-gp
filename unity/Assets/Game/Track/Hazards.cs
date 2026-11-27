// Track hazards: moving / timed obstacles that hurt karts through the Kart hit API (port of src/track/hazards.js).
//
// Track defs list them as data (TrackDef.hazards: HazardDef { type, s, lat, num{}, str{} }); Race calls Hazards.Spawn(race) once (it is the default
// Race.HazardSpawner) after the racers exist, and each hazard becomes a race entity (race.AddEntity). A hazard is an IRaceEntity (the headless sim:
// timers, hit tests) that may also implement IRaceEntityView (RaceView attaches it: meshes, particles) and IHazard (publishes danger circles).
// To add a hazard type:   Hazards.Register("name", (def, race) => new MyHazard(def, race));
// Hazards that karts / the AI should steer around publish circles into race.dangers ({x, z, r, id, blindScale}) every step: the collector entity
// added by Spawn clears race.dangers and asks every hazard in turn, which AIDriver.Avoidance reads (and sometimes "misses": Cfg.AI.hazardBlind).
//
// Built-in types (the three below live in HazardsLavaBurst.cs / HazardsPenguin.cs / HazardsCannon.cs):
//   lava_burst    { s, lat, period=6, phase=0, warn=1.1, burst=0.9, radius=2.6 }                      geyser on the road edge: glow telegraph then eruption (spins karts)
//   penguin_cross { s, lat0=-1.3, lat1=1.3, period=16, phase=0, count=2, model='penguin' }            slow waddling crossing (model = theme builder)
//   cannon_shot   { s, lat=0.4, side=1, period=7, phase=0, radius=3, warn=1.3, flight=0.65 }           beach cannon lobs a ball at a marked spot on the road
//
// SIM / VIEW: sim state (timers, positions, counters) is plain C# and advances in Update(dt, race) at 60 Hz; particle effects are emitted by the
// VIEW from the sim state each frame (so a headless race creates no GameObjects), meshes live under view.root.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    /// <summary>A hazard that publishes danger circles for the AI.</summary>
    public interface IHazard : IRaceEntity { void Dangers(List<Danger> output); }

    public static class Hazards
    {
        public delegate IRaceEntity Factory(HazardDef def, Race race);
        static readonly Dictionary<string, Factory> reg = new Dictionary<string, Factory>();

        static Hazards()
        {
            Register("lava_burst", (d, r) => new LavaBurstHazard(d, r));
            Register("penguin_cross", (d, r) => new PenguinCrossHazard(d, r));
            Register("cannon_shot", (d, r) => new CannonShotHazard(d, r));
        }

        public static void Register(string type, Factory f) { reg[type] = f; }
        public static bool Has(string type) { return reg.ContainsKey(type); }

        /// <summary>Race.HazardSpawner: create an entity for every hazard in the track def, plus the danger collector.</summary>
        public static void Spawn(Race race)
        {
            race.dangers.Clear();
            var made = new List<IHazard>();
            foreach (var h in race.track.hazards)
            {
                Factory f; if (!reg.TryGetValue(h.def.type, out f)) continue;
                var e = f(h.def, race);
                if (e == null) continue;
                race.AddEntity(e);
                var hz = e as IHazard; if (hz != null) made.Add(hz);
            }
            if (made.Count > 0) race.AddEntity(new Collector { made = made });
        }

        sealed class Collector : IRaceEntity
        {
            public List<IHazard> made;
            public void Update(float dt, Race race) { var d = race.dangers; d.Clear(); for (int i = 0; i < made.Count; i++) made[i].Dangers(d); }
        }

        // ---------------------------------------------------------------- shared helpers
        /// <summary>Phase-adjusted hazard clock: 0 during the countdown, race time + phase after.</summary>
        public static float Clock(Race race, float phase) { return race.phase == RacePhase.Countdown ? 0f : race.time + phase; }
        public static float Wrap(float t, float period) { return ((t % period) + period) % period; }

        /// <summary>True if the kart is alive and within `radius` (xz) and `dy` (vertical) of `p`.</summary>
        public static bool Near(Kart k, Vector3 p, float radius, float dy)
        {
            if (k.respawnT >= 0f) return false;
            float dx = k.pos.x - p.x, dz = k.pos.z - p.z;
            return dx * dx + dz * dz < radius * radius && Mathf.Abs(k.pos.y - p.y) < dy;
        }

        // ---------------------------------------------------------------- view helpers
        /// <summary>Flat unlit overlay material (alpha blended or additive), fogged, double sided, no depth write, pulled towards the camera by `offset` (web polygonOffset).</summary>
        public static Material Overlay(bool additive, float offset)
        {
            var m = DWMaterials.New(DWMaterials.UnlitShader, additive ? "hazardAdd" : "hazardAlpha");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f); m.SetFloat("_Fog", 1f);
            m.SetFloat("_OffsetFactor", offset); m.SetFloat("_OffsetUnits", offset);
            m.renderQueue = 3000 + (additive ? 20 : 10);
            return m;
        }

        public static void SetTint(Material m, int hex, float alpha) { var c = Hex.Linear(hex); m.SetVector("_Color", new Vector4(c.r, c.g, c.b, alpha)); }

        /// <summary>Filled disc (THREE.CircleGeometry) lying in the XZ plane at y = 0.</summary>
        public static Mesh DiscMesh(float r, int seg, float rInner = 0f, string name = "disc")
        {
            var pos = new List<Vector3>(); var idx = new List<int>();
            if (rInner <= 0f)
            {
                pos.Add(Vector3.zero);
                for (int i = 0; i <= seg; i++) { float a = (float)i / seg * Mathf.PI * 2f; pos.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
                for (int i = 1; i <= seg; i++) { idx.Add(0); idx.Add(i); idx.Add(i + 1); }
            }
            else
            {
                for (int i = 0; i <= seg; i++) { float a = (float)i / seg * Mathf.PI * 2f; pos.Add(new Vector3(Mathf.Cos(a) * rInner, 0f, Mathf.Sin(a) * rInner)); pos.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
                for (int i = 0; i < seg; i++) { int a = i * 2; idx.Add(a); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 3); idx.Add(a + 2); }
            }
            var mesh = new Mesh { name = name }; mesh.SetVertices(pos); mesh.SetTriangles(idx, 0);
            var cols = new Color[pos.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; mesh.SetColors(cols);
            var nrm = new Vector3[pos.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up; mesh.SetNormals(nrm);
            mesh.RecalculateBounds(); return mesh;
        }

        /// <summary>Static mesh from a theme prop builder (Mesher.Web() output), or null when the theme has no such builder.</summary>
        public static Mesh ThemeModel(Race race, string kind, string name)
        {
            PropBuilder spec; if (!Themes.Get(race.track.themeId).builders.TryGetValue(kind, out spec) || spec.make == null) return null;
            return spec.make().Build(name);
        }
    }
}
