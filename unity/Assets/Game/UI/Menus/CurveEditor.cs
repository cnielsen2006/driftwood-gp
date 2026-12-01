// Response-curve editor (Settings > Steering): a square plot of input (across: how far you tilt / push the slider) against steering (up), with the
// curve drawn through three draggable points between the fixed ends (0,0) and (1,1) - see ResponseCurve in SteerMath.cs for the maths and the rules
// that keep it valid (points stay in order, the curve never goes down).
//
//   var ed = new CurveEditor(points, pts => save..., "curve-tilt", "TILT");  ed.SetPoints(p);  ed.SetLive(0.4f);   // live marker, < 0 hides it
//
// Touch / mouse: drag a point (the nearest one within reach of the finger). Keyboard / gamepad: the editor is one focusable item; Enter / A picks the
// next point, left / right lowers / raises it.
using System;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    public sealed class CurveEditor : VisualElement
    {
        const float PlotSize = 196f, Inset = 14f, DotSize = 26f, Reach = 46f;
        static readonly Color Grid = new Color(0.063f, 0.141f, 0.227f, 0.12f), Diagonal = new Color(0.063f, 0.141f, 0.227f, 0.28f);

        float[] pts; readonly Action<float[]> onChange;
        readonly VisualElement plot, live; readonly VisualElement[] dots = new VisualElement[ResponseCurve.Count];
        int drag = -1, sel = 1; float liveX = -1f; bool focused;

        public float[] Points { get { return ResponseCurve.Copy(pts); } }

        public CurveEditor(float[] points, Action<float[]> onChange, string key, string xLabel)
        {
            this.onChange = onChange; pts = ResponseCurve.Sanitize(points);
            style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; style.alignSelf = Align.FlexStart; style.flexShrink = 0f;
            var yl = MK.Txt("STEER", 12.8f, MK.Ink2); yl.style.rotate = new Rotate(-90f); yl.style.width = 18f; yl.style.marginRight = 6f; Add(yl);
            var col = MK.Col(0, Align.Center); Add(col);
            plot = MK.Div("curve-plot"); plot.style.width = PlotSize; plot.style.height = PlotSize; plot.style.backgroundColor = new Color(1f, 0.97f, 0.88f, 1f); plot.Border(3f, MK.Ink, 12f);
            plot.pickingMode = PickingMode.Position; plot.generateVisualContent += Draw;
            col.Add(plot);
            var xl = MK.Txt(xLabel + "  →", 12.8f, MK.Ink2); xl.style.marginTop = 3f; col.Add(xl);
            for (int i = 0; i < 2; i++)
            {
                var end = MK.Div(); end.pickingMode = PickingMode.Ignore; end.style.position = Position.Absolute; end.style.width = 10f; end.style.height = 10f; end.style.marginLeft = -5f; end.style.marginTop = -5f;
                end.style.backgroundColor = MK.Ink; end.Border(0f, MK.Ink, 5f); end.name = i == 0 ? "curve-end0" : "curve-end1"; plot.Add(end);
            }
            live = MK.Div("curve-live"); live.pickingMode = PickingMode.Ignore; live.style.position = Position.Absolute; live.style.width = 14f; live.style.height = 14f; live.style.marginLeft = -7f; live.style.marginTop = -7f;
            live.style.backgroundColor = MK.Coral; live.Border(2.5f, MK.Ink, 7f); live.style.display = DisplayStyle.None; plot.Add(live);
            for (int i = 0; i < dots.Length; i++)
            {
                var d = MK.Div("curve-pt" + i); d.pickingMode = PickingMode.Ignore; d.style.position = Position.Absolute; d.style.width = DotSize; d.style.height = DotSize;
                d.style.marginLeft = -DotSize / 2f; d.style.marginTop = -DotSize / 2f; d.Border(3f, MK.Ink, DotSize / 2f); dots[i] = d; plot.Add(d);
            }
            plot.RegisterCallback<GeometryChangedEvent>(e => Layout());
            plot.RegisterCallback<PointerDownEvent>(OnDown); plot.RegisterCallback<PointerMoveEvent>(OnMove);
            plot.RegisterCallback<PointerUpEvent>(OnUp); plot.RegisterCallback<PointerCaptureOutEvent>(e => EndDrag());
            this.MakeNav(key, () => { sel = (sel + 1) % dots.Length; Layout(); }, "ui_move", d => Nudge(d)); AddToClassList("curve");
            MK.AddRing(this, 14f, 2.5f, 2.5f, MK.Sun);
            RegisterCallback<FocusInEvent>(e => { focused = true; Layout(); }); RegisterCallback<FocusOutEvent>(e => { focused = false; Layout(); });
            Layout();
        }

        /// <summary>Replace the curve (a preset was picked) without calling onChange.</summary>
        public void SetPoints(float[] p) { pts = ResponseCurve.Sanitize(p); Layout(); }

        /// <summary>Live input 0..1 shown as a dot riding on the curve (the current tilt); a negative value hides it.</summary>
        public void SetLive(float x)
        {
            float nx = x < 0f ? -1f : Mathf.Clamp01(x);
            if (Mathf.Abs(nx - liveX) < 1e-3f) return;
            liveX = nx; PlaceLive();
        }

        // ------------------------------------------------------------------ geometry
        Rect Area()
        {
            var r = plot.contentRect; if (r.width < 4f) r = new Rect(0f, 0f, PlotSize - 6f, PlotSize - 6f);
            return new Rect(r.x + Inset, r.y + Inset, r.width - 2f * Inset, r.height - 2f * Inset);
        }
        Vector2 ToPlot(float x, float y) { var a = Area(); return new Vector2(a.x + x * a.width, a.yMax - y * a.height); }
        Vector2 FromPlot(Vector2 p) { var a = Area(); return new Vector2((p.x - a.x) / a.width, (a.yMax - p.y) / a.height); }

        static void Place(VisualElement e, Vector2 p) { e.style.left = p.x; e.style.top = p.y; }

        void Layout()
        {
            Place(plot.Q("curve-end0"), ToPlot(0f, 0f)); Place(plot.Q("curve-end1"), ToPlot(1f, 1f));
            for (int i = 0; i < dots.Length; i++)
            {
                Place(dots[i], ToPlot(pts[i * 2], pts[i * 2 + 1]));
                bool hot = i == drag || (drag < 0 && i == sel && focused);
                dots[i].style.backgroundColor = hot ? MK.Sun : Color.white;
                dots[i].style.scale = new Scale(Vector3.one * (i == drag ? 1.2f : 1f));
            }
            PlaceLive(); plot.MarkDirtyRepaint();
        }

        void PlaceLive()
        {
            if (liveX < 0f) { live.style.display = DisplayStyle.None; return; }
            live.style.display = DisplayStyle.Flex; Place(live, ToPlot(liveX, ResponseCurve.Evaluate(pts, liveX)));
        }

        void Draw(MeshGenerationContext mgc)
        {
            var p = mgc.painter2D; var a = Area();
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            p.lineWidth = 1.5f; p.strokeColor = Grid;
            for (int i = 1; i < 4; i++)
            {
                float f = i / 4f;
                p.BeginPath(); p.MoveTo(new Vector2(a.x + f * a.width, a.y)); p.LineTo(new Vector2(a.x + f * a.width, a.yMax)); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(a.x, a.y + f * a.height)); p.LineTo(new Vector2(a.xMax, a.y + f * a.height)); p.Stroke();
            }
            p.lineWidth = 2f; p.strokeColor = Diagonal;
            p.BeginPath(); p.MoveTo(ToPlot(0f, 0f)); p.LineTo(ToPlot(1f, 1f)); p.Stroke();      // linear, for reference
            p.lineWidth = 5f; p.strokeColor = MK.Sea;
            p.BeginPath(); p.MoveTo(ToPlot(0f, 0f));
            const int steps = 64;
            for (int i = 1; i <= steps; i++) { float x = i / (float)steps; p.LineTo(ToPlot(x, ResponseCurve.Evaluate(pts, x))); }
            p.Stroke();
        }

        // ------------------------------------------------------------------ input
        int Nearest(Vector2 local)
        {
            int best = -1; float bd = Reach;
            for (int i = 0; i < dots.Length; i++) { float d = Vector2.Distance(local, ToPlot(pts[i * 2], pts[i * 2 + 1])); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        void OnDown(PointerDownEvent e)
        {
            int i = Nearest(e.localPosition); if (i < 0) return;
            drag = i; sel = i; plot.CapturePointer(e.pointerId); e.StopPropagation();      // also keeps the settings scroll view from scrolling
            MK.Sfx("ui_move", 0.5f); Layout();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (drag < 0 || !plot.HasPointerCapture(e.pointerId)) return;
            var v = FromPlot(e.localPosition); Change(ResponseCurve.MovePoint(pts, drag, v.x, v.y)); e.StopPropagation();
        }

        void OnUp(PointerUpEvent e) { if (plot.HasPointerCapture(e.pointerId)) plot.ReleasePointer(e.pointerId); EndDrag(); }
        void EndDrag() { if (drag < 0) return; drag = -1; Layout(); }

        void Nudge(int d)
        {
            Change(ResponseCurve.MovePoint(pts, sel, pts[sel * 2], pts[sel * 2 + 1] + d * 0.04f));
            MK.Sfx("ui_move", 0.4f, 0.8f + pts[sel * 2 + 1] * 0.6f);
        }

        void Change(float[] np)
        {
            bool same = true; for (int i = 0; i < np.Length && same; i++) same = Mathf.Abs(np[i] - pts[i]) < 1e-5f;
            if (same) return;
            pts = np; Layout(); if (onChange != null) onChange(ResponseCurve.Copy(pts));
        }
    }
}
