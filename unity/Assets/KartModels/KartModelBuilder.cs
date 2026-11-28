// Procedural kart + driver models for Driftwood GP (port of src/kart/kartModel.js). All original, no assets.
//
//   KartModel model = KartModelBuilder.Build(style, look, mats);
//
// See KartModel.cs for the object contract and sign conventions. Meshes are vertex-coloured and merged per material
// (chassis / metal / lights / glass, plus steering wheel, driver torso, driver head and the wheels); they are shared and
// ref-counted across karts (ModelCache), so Dispose() on one kart never frees something another kart still uses.
//
// HANDEDNESS: the web version is right-handed (+X = driver's left); Unity is left-handed (+X = driver's right). All
// geometry is authored in web space and converted once, in Parts.BuildMesh(); the hierarchy below applies the same
// conversion to positions (x -> -x) and rotations (about Y / Z negated, about X unchanged). The model is therefore not
// mirrored: a bandana driver's parrot sits on the driver's left shoulder, which is Unity -X.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.KartModels
{
    public static class KartModelBuilder
    {
        const double HAND_ANGLE = 0.62;   // rad above horizontal on the wheel rim (the "10 and 2" grip)

        static Vector3 U(Vector3 web) => new Vector3(-web.x, web.y, web.z);               // position: web -> Unity
        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Builds a kart + driver. Null style / look fall back to the web defaults; an unknown body id builds the buggy.</summary>
        public static KartModel Build(KartStyle style, DriverLook look, KartMaterials mats)
        {
            style = style ?? new KartStyle();
            look = look ?? new DriverLook();
            string name = style.body != null && Bodies.LAYOUTS.ContainsKey(style.body) ? style.body : "buggy";
            Layout L = Bodies.LAYOUTS[name];
            var pal = new Palette { primary = Col.FromSrgb(style.primary), secondary = Col.FromSrgb(style.secondary), accent = Col.FromSrgb(style.accent) };
            string hat = look.hat ?? "cap";
            var lk = new Look { skin = Col.FromSrgb(look.skin), outfit = Col.FromSrgb(look.outfit), helmet = Col.FromSrgb(look.helmet), hat = hat };
            string space = QualitySettings.activeColorSpace == ColorSpace.Linear ? "L" : "G";

            var held = new List<string>();
            T Get<T>(string key, Func<T> factory) where T : class { held.Add(key); return ModelCache.Acquire(key, factory); }

            // geometries (cached by body + colours)
            string pk = Hex(style.primary) + Hex(style.secondary) + Hex(style.accent);
            string bodyKey = $"kb:{space}:{name}:{pk}";
            PartMeshes geo = Get(bodyKey, () => { var S = new PartSet(); Bodies.BUILDERS[name](S, pal, L); return S.Build(bodyKey); });
            WheelStyle ws = Bodies.WheelStyleFor(name, pal);
            string wkey = $"kw:{space}:{name}:{pk}";
            Mesh wLeft = Get(wkey + ":l", () => Wheels.Build(ws, 1, wkey + ":l"));
            Mesh wRight = Get(wkey + ":r", () => Wheels.Build(ws, -1, wkey + ":r"));
            Vector3 handL, handR; HandTargets(L, out handL, out handR);
            string dkey = $"kd:{space}:{name}:{Hex(look.skin)}{Hex(look.outfit)}{Hex(look.helmet)}:{hat}";
            DriverMeshes drv = Get(dkey, () => { Driver.Build(lk, handL, handR, dkey, out Mesh torso, out Mesh head); return new DriverMeshes { torso = torso, head = head }; });
            string skey = $"ks:{space}:{name}:{Hex(look.skin)}";
            Mesh swMesh = Get(skey, () => BuildSteeringWheel(L, Col.FromSrgb(look.skin), 0x2b2b33, skey));

            var model = new KartModel { heldKeys = held.ToArray(), wheelRadius = (float)L.R };
            var rends = new List<Renderer>();
            int tris = 0;
            GameObject Mk(Transform parent, string goName, Mesh mesh, Material mat, bool shadow)
            {
                var go = new GameObject(goName);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;     // web: castShadow only
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                rends.Add(mr);
                tris += (int)(mesh.GetIndexCount(0) / 3);
                return go;
            }

            model.root = new GameObject("Kart_" + name);
            Transform root = model.root.transform;
            var bodyGo = new GameObject("Body"); bodyGo.transform.SetParent(root, false);
            Transform body = model.body = bodyGo.transform;
            if (geo.body != null) Mk(body, "Chassis", geo.body, mats.body, true);
            if (geo.metal != null) Mk(body, "Metal", geo.metal, mats.metal, true);
            if (geo.lights != null) Mk(body, "Lights", geo.lights, mats.lights, false);
            if (geo.glass != null) Mk(body, "Glass", geo.glass, mats.glass, false);

            // steering wheel (tilt about X is the same in both handedness)
            var rig = new GameObject("SteeringWheelRig"); rig.transform.SetParent(body, false);
            rig.transform.localPosition = U(L.wheel);
            rig.transform.localRotation = Quaternion.Euler((float)(L.tilt * Mathf.Rad2Deg), 0f, 0f);
            model.steeringWheel = Mk(rig.transform, "SteeringWheel", swMesh, mats.soft, true).transform;

            // driver
            var drvGo = new GameObject("Driver"); drvGo.transform.SetParent(body, false);
            drvGo.transform.localPosition = U(L.hip);
            drvGo.transform.localScale = Vector3.one * (float)L.driverScale;
            model.driver = drvGo.transform;
            Mk(drvGo.transform, "Torso", drv.torso, mats.soft, true);
            var headGo = new GameObject("Head"); headGo.transform.SetParent(drvGo.transform, false);
            // chibi head (STYLE.md 4.1): scaled about its centre, lifted so the bigger head still sits on the neck
            float hs = (float)L.headScale;
            headGo.transform.localPosition = new Vector3(0f, (float)(Driver.HEAD_Y + 0.21 * (hs - 1.0) * 0.7), 0f);
            headGo.transform.localScale = Vector3.one * hs;
            model.head = headGo.transform;
            Mk(headGo.transform, "HeadMesh", drv.head, mats.soft, true);

            // exhausts
            var ex = new Transform[L.exhausts.Length];
            for (int i = 0; i < ex.Length; i++)
            {
                var g = new GameObject("Exhaust" + i); g.transform.SetParent(body, false);
                g.transform.localPosition = U(L.exhausts[i]);
                ex[i] = g.transform;
            }
            model.exhausts = ex;

            // wheels. Web: left = +X. fl/rl use the left geometry (outside faces the driver's left = Unity -X).
            float R = (float)L.R;
            Transform Front(string n, double xWeb, Mesh m)
            {
                var pivot = new GameObject("Steer" + n); pivot.transform.SetParent(root, false);
                pivot.transform.localPosition = U(new Vector3((float)xWeb, R, (float)L.zf));
                var w = Mk(pivot.transform, "Wheel" + n, m, mats.rubber, true).transform;
                if (n == "FL") model.steer.fl = pivot.transform; else model.steer.fr = pivot.transform;
                return w;
            }
            Transform Rear(string n, double xWeb, double zWeb, Mesh m)
            {
                var w = Mk(root, "Wheel" + n, m, mats.rubber, true).transform;
                w.localPosition = U(new Vector3((float)xWeb, R, (float)zWeb));
                return w;
            }
            model.wheels.fl = Front("FL", L.tx, wLeft);
            model.wheels.fr = Front("FR", -L.tx, wRight);
            model.wheels.rl = Rear("RL", L.tx, L.zr, wLeft);
            model.wheels.rr = Rear("RR", -L.tx, L.zr, wRight);

            if (L.mid)
            {
                var extra = new Transform[2];
                extra[0] = Rear("ML", L.tx, 0, wLeft);
                extra[1] = Rear("MR", -L.tx, 0, wRight);
                model.extraWheels = extra;
                root.gameObject.AddComponent<ExtraWheelSync>().model = model;
            }

            model.renderers = rends.ToArray();
            model.info = new KartModelInfo { body = name, triangles = tris, renderers = rends.Count };
            return model;
        }

        sealed class DriverMeshes : IDestroyable
        {
            public Mesh torso, head;
            public void DestroyAll() { ModelCache.DestroyMesh(torso); ModelCache.DestroyMesh(head); }
        }

        /// <summary>Hand centres on the wheel rim in driver-local (hip) space, web space.</summary>
        static void HandTargets(Layout L, out Vector3 l, out Vector3 r)
        {
            double k = L.driverScale;
            double c = Math.Cos(L.tilt), s = Math.Sin(L.tilt);
            Vector3 One(double side)
            {
                double x = side * L.wr * Math.Cos(HAND_ANGLE), y = L.wr * Math.Sin(HAND_ANGLE), z = 0;
                // rotate about X by tilt (Euler(tilt, 0, 0))
                double y2 = y * c - z * s, z2 = y * s + z * c;
                return new Vector3((float)((x + L.wheel.x - L.hip.x) / k), (float)((y2 + L.wheel.y - L.hip.y) / k), (float)((z2 + L.wheel.z - L.hip.z) / k));
            }
            l = One(1); r = One(-1);
        }

        static Mesh BuildSteeringWheel(Layout L, Col skin, Col color, string key)
        {
            var P = new Parts();
            double R = L.wr;
            P.Tor(R, 0.03, color, null, null, 5, 14);
            P.Cy(0.035, 0.035, 0.05, color, V.v(0, 0, 0), V.v(Math.PI / 2, 0, 0), 8);
            for (int i = 0; i < 3; i++)
            {
                double a = ((double)i / 3) * Math.PI * 2 + Math.PI / 2;
                P.Bx(0.026, R, 0.02, color, V.v(Math.Cos(a) * R * 0.5, Math.Sin(a) * R * 0.5, 0), V.v(0, 0, a - Math.PI / 2));
            }
            foreach (double s in new[] { 1.0, -1.0 }) P.Sp(0.07, skin, V.v(s * R * Math.Cos(HAND_ANGLE), R * Math.Sin(HAND_ANGLE), 0), null, 7, 5);
            return P.BuildMesh(key);
        }
    }
}
