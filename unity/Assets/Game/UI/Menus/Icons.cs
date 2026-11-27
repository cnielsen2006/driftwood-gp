// Icon set of the menus: the web game's inline SVG icons (src/ui/menus/ui.js) as strings, drawn by SvgIcon (viewBox 64x64).
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.Menus
{
    public static class Icons
    {
        const string S = "stroke=\"#10243a\" stroke-width=\"4\" stroke-linejoin=\"round\" stroke-linecap=\"round\"";
        public static string Trophy(string kind)
        {
            string c0, c1;
            switch (kind)
            {
                case "gold": c0 = "#ffd60a"; c1 = "#ffb703"; break;
                case "silver": c0 = "#e4ebf2"; c1 = "#aebccb"; break;
                case "bronze": c0 = "#f0a066"; c1 = "#c9763c"; break;
                default:
                    return "<path d=\"M18 10h28v14c0 9-6 15-14 15s-14-6-14-15z\" fill=\"none\" stroke=\"#10243a\" stroke-opacity=\".35\" stroke-width=\"3.5\" stroke-dasharray=\"5 5\"/>" +
                           "<path d=\"M26 52h12M32 39v13\" stroke=\"#10243a\" stroke-opacity=\".35\" stroke-width=\"3.5\" stroke-dasharray=\"5 5\" fill=\"none\"/>";
            }
            return "<path d=\"M18 14H8c0 10 4 16 11 17M46 14h10c0 10-4 16-11 17\" fill=\"none\" " + S + " stroke-width=\"5\"/>" +
                   "<path d=\"M16 8h32v16c0 10-7 17-16 17S16 34 16 24z\" fill=\"" + c0 + "\" " + S + "/>" +
                   "<path d=\"M22 14v10c0 5 3 9 7 11\" fill=\"none\" stroke=\"#ffffff\" stroke-opacity=\".7\" stroke-width=\"3.5\" stroke-linecap=\"round\"/>" +
                   "<path d=\"M28 41h8v8h-8z\" fill=\"" + c1 + "\" " + S + "/>" +
                   "<path d=\"M20 56h24l-3-7H23z\" fill=\"" + c1 + "\" " + S + "/>";
        }

        public static readonly string Flag =
            "<path d=\"M14 8v50\" " + S + " stroke-width=\"5\" fill=\"none\"/><path d=\"M14 10c10-6 16 6 28 0v26c-12 6-18-6-28 0z\" fill=\"#ffffff\" " + S + "/>" +
            "<path d=\"M14 10c5-3 9-1 12 0v9c-4-1-8-3-12 0zM26 19c5 1 9 3 14 0v9c-5 3-9 1-14 0zM14 28c4-3 8-1 12 0v8c-4-1-8-3-12 0z\" fill=\"#10243a\"/>";
        public static readonly string Stopwatch =
            "<circle cx=\"32\" cy=\"36\" r=\"21\" fill=\"#fff7e0\" " + S + "/><path d=\"M26 6h12M32 6v9M49 17l5-5\" " + S + " fill=\"none\"/>" +
            "<path d=\"M32 36V22M32 36l9 6\" " + S + " stroke-width=\"5\" fill=\"none\"/><circle cx=\"32\" cy=\"36\" r=\"3\" fill=\"#ff5a4f\"/>";
        public static readonly string Lock =
            "<path d=\"M20 28V20a12 12 0 0 1 24 0v8\" fill=\"none\" " + S + " stroke-width=\"6\"/><rect x=\"12\" y=\"27\" width=\"40\" height=\"30\" rx=\"8\" fill=\"#ffd60a\" " + S + "/>" +
            "<circle cx=\"32\" cy=\"40\" r=\"4.5\" fill=\"#10243a\"/><path d=\"M32 42v8\" " + S + " stroke-width=\"5\"/>";
        public static readonly string Coin =
            "<circle cx=\"32\" cy=\"32\" r=\"24\" fill=\"#ffc72c\" " + S + "/><circle cx=\"32\" cy=\"32\" r=\"14\" fill=\"none\" stroke=\"#d98a00\" stroke-width=\"4\"/>" +
            "<path d=\"M24 20c3-3 8-4 12-2\" stroke=\"#ffffff\" stroke-opacity=\".85\" stroke-width=\"4\" fill=\"none\" stroke-linecap=\"round\"/>";
        public static readonly string Gear =
            "<path d=\"M27 6h10l2 8 6 3 7-4 7 7-4 7 3 6 8 2v10l-8 2-3 6 4 7-7 7-7-4-6 3-2 8H27l-2-8-6-3-7 4-7-7 4-7-3-6-8-2V27l8-2 3-6-4-7 7-7 7 4 6-3z\" transform=\"translate(-4 0) scale(.94)\" fill=\"#c9d3de\" " + S + "/>" +
            "<circle cx=\"32\" cy=\"32\" r=\"9\" fill=\"#fff7e0\" " + S + "/>";
        public static readonly string Garage =
            "<path d=\"M6 28 32 8l26 20v28H6z\" fill=\"#ffe08a\" " + S + "/><rect x=\"16\" y=\"32\" width=\"32\" height=\"24\" rx=\"3\" fill=\"#16b8d9\" " + S + "/><path d=\"M16 40h32M16 48h32\" " + S + " stroke-width=\"3\" fill=\"none\"/>";
        public static readonly string Play = "<path d=\"M18 8 54 32 18 56z\" fill=\"#ffd60a\" " + S + "/>";
        public static readonly string Check = "<path d=\"M12 34l14 14 26-30\" fill=\"none\" " + S + " stroke-width=\"9\"/>";
        public static readonly string CheckWhite = "<path d=\"M14 34l14 14 24-28\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"10\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>";
        public static readonly string Star = "<path d=\"M32 6l8 18 20 2-15 13 5 20-18-11-18 11 5-20L4 26l20-2z\" fill=\"#ffd60a\" " + S + "/>";
        public static readonly string ArrowL = "<path d=\"M40 10 18 32l22 22\" fill=\"none\" " + S + " stroke-width=\"9\"/>";
        public static readonly string ArrowR = "<path d=\"M24 10l22 22-22 22\" fill=\"none\" " + S + " stroke-width=\"9\"/>";
        public static readonly string ArrowLWhite = "<path d=\"M40 10 18 32l22 22\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"11\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>";
        public static readonly string ArrowRWhite = "<path d=\"M24 10l22 22-22 22\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"11\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>";
        public static readonly string ArrowKey = "<path d=\"M40 12 20 32l20 20\" fill=\"none\" stroke=\"#10243a\" stroke-width=\"9\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>";
        public static readonly string Ghost =
            "<path d=\"M12 56V30a20 20 0 0 1 40 0v26l-7-6-6 6-7-6-7 6-6-6z\" fill=\"#ffffff\" fill-opacity=\".9\" " + S + "/><circle cx=\"25\" cy=\"30\" r=\"3.5\" fill=\"#10243a\"/><circle cx=\"39\" cy=\"30\" r=\"3.5\" fill=\"#10243a\"/>";
        public static readonly string Kart =
            "<path d=\"M8 40c0-8 6-12 14-14l8-8h12l6 10c6 1 8 5 8 12z\" fill=\"#ff7a1a\" " + S + "/><circle cx=\"19\" cy=\"46\" r=\"8\" fill=\"#2b2b33\" " + S + "/><circle cx=\"47\" cy=\"46\" r=\"8\" fill=\"#2b2b33\" " + S + "/>" +
            "<circle cx=\"19\" cy=\"46\" r=\"2.5\" fill=\"#ffffff\"/><circle cx=\"47\" cy=\"46\" r=\"2.5\" fill=\"#ffffff\"/>";
        public static readonly string Person =
            "<circle cx=\"32\" cy=\"22\" r=\"13\" fill=\"#ffd9a8\" " + S + "/><path d=\"M10 58c0-14 10-20 22-20s22 6 22 20z\" fill=\"#16b8d9\" " + S + "/><path d=\"M18 18c0-10 8-12 14-12s14 2 14 12c-6-4-22-4-28 0z\" fill=\"#ff5a4f\" " + S + "/>";
        public static readonly string Wrench =
            "<path d=\"M44 8a14 14 0 0 0-13 19L10 48a6 6 0 0 0 8 8l21-21a14 14 0 0 0 19-13l-9 6-8-2-2-8z\" fill=\"#c9d3de\" " + S + "/>";
        public static readonly string Tilt = "<rect x=\"14\" y=\"8\" width=\"36\" height=\"48\" rx=\"8\" fill=\"#fff7e0\" " + S + "/><circle cx=\"32\" cy=\"48\" r=\"3\" fill=\"#10243a\"/><path d=\"M8 22c6-10 14-14 24-14M56 42c-6 10-14 14-24 14\" fill=\"none\" " + S + " stroke-width=\"4\"/>";
        public static readonly string Wave =
            "<svg viewBox=\"0 0 400 46\"><path d=\"M0 26c28-18 54-18 82 0s54 18 82 0 54-18 82 0 54 18 82 0 54-18 72-6v26H0z\" fill=\"#16b8d9\" stroke=\"#10243a\" stroke-width=\"5\" stroke-linejoin=\"round\"/>" +
            "<path d=\"M8 24c26-14 50-14 74 0s50 14 74 0 50-14 74 0 50 14 74 0 40-10 62-4\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"5\" stroke-linecap=\"round\" stroke-dasharray=\"26 16\"/></svg>";
    }
}
