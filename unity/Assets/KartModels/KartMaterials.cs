// The six materials a kart model renders with. The CALLER supplies them (the game passes its own URP vertex-colour
// shaders); the model code only assigns them. All meshes carry vertex colours (linear in a Linear colour-space project,
// gamma-encoded in a Gamma project) and normals, no UVs.
//
//   body   painted panels             (web: standard, roughness 0.5, metalness 0.05)
//   soft   driver, steering wheel     (web: standard, roughness 0.75)
//   rubber tyres and hubs             (web: standard, roughness 0.9)
//   metal  chrome / steel             (web: standard, roughness 0.28, metalness 0.85, env-mapped)
//   lights headlights, tail lights    (web: unlit; should be unlit/emissive, ignores shading)
//   glass  windscreens, canopy        (web: transparent, opacity 0.3, no depth write; queue Transparent)
using UnityEngine;

namespace DriftwoodGP.KartModels
{
    public sealed partial class KartMaterials
    {
        public Material body, soft, rubber, metal, lights, glass;

        public KartMaterials() { }

        public KartMaterials(Material body, Material soft, Material rubber, Material metal, Material lights, Material glass)
        { this.body = body; this.soft = soft; this.rubber = rubber; this.metal = metal; this.lights = lights; this.glass = glass; }
    }
}
