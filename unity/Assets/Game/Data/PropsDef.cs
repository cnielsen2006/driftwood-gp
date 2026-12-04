// Data-defined props (the JSON `props` block, TrackDef.extra["props"]): scenery the Track Designer INVENTS as data, because the shipped game cannot compile new code.
// A def is a list of primitive parts (box, cylinder, sphere, roof, wedge, arch, sign) in the def's LOCAL space; `place` lists where instances of defs stand.
//   LOCAL SPACE (web / three.js convention, so a def reads the way it is drawn): metres, +y up, origin on the ground at the middle of the footprint, +z = the FRONT (the
//   side that faces the road once placed), +x = the viewer's RIGHT when looking at the front from +z (a sign's text therefore reads along +x). A part's `at` is its BASE centre.
//   rot = yaw degrees about y (positive turns +z toward +x), tilt = degrees about the part's own x axis (positive tips the top toward +z), both around `at`.
// This file is data only; the reader / writer is Designer/TrackJson.cs, the checks Designer/TrackValidator.cs (PropChecks), the geometry Track/TrackPropsMesh.cs and the
// placement maths Track/TrackProps.cs. Colours stay "#rrggbb" strings here (the validator reports a bad one; the mesh builder falls back to grey).
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    /// <summary>`windows` of a box: cols x rows dark panes on its side faces (faces: all | front | frontback), `lit` = share (0-1) of them drawn glowing in litColor.</summary>
    public sealed class PropWindows { public int cols = 2, rows = 2; public string color = "#2b3a55", litColor = "#ffd98a", faces = "all"; public float lit; }

    /// <summary>`stripes`: `count` equal bands along `axis` (x | y | z; cylinders only y) alternating the part colour and `color`.</summary>
    public sealed class PropStripes { public string color = "#ffffff", axis = "y"; public int count = 6; }

    public sealed class PropPart
    {
        public static readonly string[] Shapes = { "box", "cylinder", "sphere", "roof", "wedge", "arch", "sign" };
        public static readonly string[] RoofStyles = { "gable", "hip", "shed", "flat" };
        public string shape, color = "#c8c8c8";
        public float[] size;                 // [w, h, d] (x, y, z extents); sign: [w, h] or [w, h, thickness]; null for cylinder / round sphere
        public float[] at = { 0f, 0f, 0f };  // base centre in def space
        public float rot, tilt;
        public float? r, h, top;             // cylinder / sphere: radius r, height h, optional top radius
        public int sides;                    // cylinder segments (0 = 12)
        public string style = "gable";       // roof
        public PropWindows windows; public PropStripes stripes;
        public bool emissive;
        public string text, ink; public bool both;      // sign / arch text, text colour (null = black or white by contrast), text on both faces
        public float? leg, beam;                        // arch: leg width, lintel height
    }

    public sealed class PropDef { public string name; public List<PropPart> parts = new List<PropPart>(); }

    /// <summary>One placement: `s` (+ `lat`), `at` [x, z], or a row (`from`, `to`, `step`, `side`). `over` = an arch spanning the road at `s`.</summary>
    public sealed class PropPlace
    {
        public string def;
        public bool hasS, hasAt, hasRow;
        public float s, atX, atZ, from, to, step = 20f;
        public float? lat;                   // metres between the corridor edge and the prop's front (sign = side, + right); default 6
        public string side = "both";         // rows: left | right | both
        public float rot, scale = 1f;
        public bool over;
    }

    public sealed class PropsDef
    {
        public const int MaxDefs = 24, MaxParts = 40, MaxInstances = 300, MaxTriangles = 60000;
        public const float MinDim = 0.05f, MaxDim = 120f, MaxWidth = 150f, MaxHeight = 200f, MinScale = 0.25f, MaxScale = 4f, FarDistance = 250f, OverClear = 6f, RoadMargin = 0.5f;
        public List<PropDef> defs = new List<PropDef>();
        public List<PropPlace> place = new List<PropPlace>();
        public PropDef Def(string name) { if (name != null) foreach (var d in defs) if (d.name == name) return d; return null; }
    }
}
