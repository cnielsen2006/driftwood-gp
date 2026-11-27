// Plain data types describing a kart's paint job and a driver's look. The game owns the actual roster
// (see src/data/karts.js and src/data/drivers.js); this assembly deliberately holds no copy of it.
//
// All colours are display (sRGB) colours exactly as authored, e.g. 0xff7a1a. Use the uint-hex constructors to port
// the web data 1:1.
using System;
using UnityEngine;

namespace DriftwoodGP.KartModels
{
    /// <summary>Kart body id ("buggy", "roadster", "crab", "truck", "rocket", "rover"; unknown falls back to buggy) and palette.</summary>
    [Serializable]
    public sealed class KartStyle
    {
        public string body = "buggy";
        public Color primary = Hex(0xff7a1a);
        public Color secondary = Hex(0xffe08a);
        public Color accent = Hex(0x2b2b33);

        public KartStyle() { }
        public KartStyle(string body, Color primary, Color secondary, Color accent)
        { this.body = body; this.primary = primary; this.secondary = secondary; this.accent = accent; }
        public KartStyle(string body, uint primary, uint secondary, uint accent)
            : this(body, Hex(primary), Hex(secondary), Hex(accent)) { }

        /// <summary>0xRRGGBB (sRGB) -> Color.</summary>
        public static Color Hex(uint rgb) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }

    /// <summary>Driver colours and headgear id ("cap","captain","visor","diving","bun","fullface","bandana","antenna"; unknown = cap).</summary>
    [Serializable]
    public sealed class DriverLook
    {
        public Color skin = KartStyle.Hex(0xf1c27d);
        public Color outfit = KartStyle.Hex(0x3366cc);
        public Color helmet = KartStyle.Hex(0xffffff);
        public string hat = "cap";

        public DriverLook() { }
        public DriverLook(Color skin, Color outfit, Color helmet, string hat)
        { this.skin = skin; this.outfit = outfit; this.helmet = helmet; this.hat = hat; }
        public DriverLook(uint skin, uint outfit, uint helmet, string hat)
            : this(KartStyle.Hex(skin), KartStyle.Hex(outfit), KartStyle.Hex(helmet), hat) { }
    }
}
