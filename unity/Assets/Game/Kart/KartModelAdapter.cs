// KartModelAdapter: the game-side IKartModelFactory over the DriftwoodGP.KartModels assembly (procedural karts + drivers, port of src/kart/kartModel.js).
//
//   KartDef.style / DriverDef.look (Data.KartStyle / Data.DriverLook, sRGB hex ints)  ->  KartModels.KartStyle / DriverLook (display colours)
//   materials: the game's own Driftwood/VertexLit family (DWMaterials), mirroring the web's MeshStandardMaterial settings:
//   tuned to docs/STYLE.md 3.4 (arcade candy, not showroom PBR; the web's MeshStandardMaterial numbers were body 0.5 / 0.05, metal 0.28 / 0.85):
//       body   gloss toy plastic (roughness ~0.28, metalness 0.08: tight highlight + clear-coat sky reflection)
//       soft   roughness 0.75     rubber roughness 0.9 (matte; the knobs carry the form)
//       metal  bright chrome (roughness ~0.15, metalness 0.92: sky/ground reflection + sun highlight)
//       lights MeshBasicMaterial -> Driftwood/Unlit (vertex colour, fog)
//       glass  transparent, opacity 0.3, no depth write -> VertexLit alpha-blend variant (DWMaterials.LitGlass)
//   The kart meshes never receive shadows (web: castShadow only); the shadow-casting renderers are exposed as KartModel.renderers for the shadow LOD.
// The KartModels assembly writes vertex colours linear in a Linear colour-space project (see Col.ToVertexColor), which the shaders expect.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using DriftwoodGP.Data;
using KM = DriftwoodGP.KartModels;

namespace DriftwoodGP
{
    public sealed class KartModelAdapter : IKartModelFactory
    {
        public static KM.KartMaterials Materials()
        {
            return new KM.KartMaterials(
                DWMaterials.LitSpec(0.5f, 72f, 0.08f, "kart_body"),
                DWMaterials.LitSpec(0.04f, 12f, 0f, "kart_soft"),
                DWMaterials.LitSpec(0.03f, 8f, 0f, "kart_rubber"),
                DWMaterials.LitSpec(1.25f, 96f, 0.92f, "kart_metal"),
                DWMaterials.Unlit(null, true, false, 0f, 0f, "kart_lights"),
                DWMaterials.LitGlass(0.3f, 1f, 120f, 0.35f));
        }

        public static KM.KartStyle Convert(Data.KartStyle s) { return new KM.KartStyle(s.body, (uint)s.primary, (uint)s.secondary, (uint)s.accent); }
        public static KM.DriverLook Convert(Data.DriverLook l) { return new KM.DriverLook((uint)l.skin, (uint)l.outfit, (uint)l.helmet, l.hat); }

        public KartModel Build(KartDef kart, DriverDef driver)
        {
            var src = KM.KartModelBuilder.Build(Convert(kart.style), Convert(driver.look), Materials());
            var m = new KartModel
            {
                group = src.root.transform, body = src.body, driver = src.driver, head = src.head, steeringWheel = src.steeringWheel,
                wheelFL = src.wheels.fl, wheelFR = src.wheels.fr, wheelRL = src.wheels.rl, wheelRR = src.wheels.rr,
                steerFL = src.steer.fl, steerFR = src.steer.fr,
                exhausts = src.exhausts, extraWheels = src.extraWheels, wheelRadius = src.wheelRadius,
            };
            m.animate = src.Animate;
            m.dispose = src.Dispose;
            var casters = new List<Renderer>(src.renderers.Length);
            foreach (var r in src.renderers) if (r != null && r.shadowCastingMode == ShadowCastingMode.On) casters.Add(r);
            m.renderers = casters.ToArray();
            return m;
        }
    }
}
