// More MenuKit helpers: aspect-ratio boxes (UI Toolkit has no aspect-ratio), grids of equal columns, the "selected" ring, image backgrounds.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    public static class MK2
    {
        /// <summary>Keep height = width / ratio (CSS aspect-ratio). The element must have a definite width from layout.</summary>
        public static T Aspect<T>(this T e, float ratio, float maxHeight = 0f) where T : VisualElement
        {
            e.RegisterCallback<GeometryChangedEvent>(ev =>
            {
                float w = ev.newRect.width; if (w < 1f) return;
                float h = w / ratio; if (maxHeight > 0f) h = Mathf.Min(h, maxHeight); if (Mathf.Abs(e.resolvedStyle.height - h) > 0.5f) e.style.height = h;
            });
            return e;
        }

        /// <summary>Rows of `cols` equal-width cells (the web's repeat(n, 1fr) grids). Cells are the given elements.</summary>
        public static VisualElement Grid(IList<VisualElement> cells, int cols, float gapX, float gapY)
        {
            var col = MK.Col(); col.style.alignItems = Align.Stretch;
            for (int i = 0; i < cells.Count; i += cols)
            {
                var row = MK.Row(0, Align.Stretch); row.style.flexShrink = 0f;
                if (i > 0) row.style.marginTop = gapY;
                for (int j = 0; j < cols; j++)
                {
                    if (i + j < cells.Count)
                    {
                        var c = cells[i + j]; c.style.flexGrow = 1f; c.style.flexShrink = 1f; c.style.flexBasis = 0f; c.style.minWidth = 0f;
                        if (j > 0) c.style.marginLeft = gapX; row.Add(c);
                    }
                    else { var sp = MK.Div(); sp.style.flexGrow = 1f; sp.style.flexBasis = 0f; if (j > 0) sp.style.marginLeft = gapX; row.Add(sp); }
                }
                col.Add(row);
            }
            return col;
        }

        /// <summary>A permanent-ring that is shown while `selected` (green ring + ink ring); returns the toggle.</summary>
        public static Action<bool> AddSelRing(VisualElement e, float radius, float w1, float w2, Color c1)
        {
            var a = MK.Div("sel-a"); a.style.position = Position.Absolute; a.style.left = -w1; a.style.top = -w1; a.style.right = -w1; a.style.bottom = -w1; a.Border(w1, c1, radius + w1);
            var b = MK.Div("sel-b"); b.style.position = Position.Absolute; b.style.left = -(w1 + w2); b.style.top = -(w1 + w2); b.style.right = -(w1 + w2); b.style.bottom = -(w1 + w2); b.Border(w2, MK.Ink, radius + w1 + w2);
            a.style.display = DisplayStyle.None; b.style.display = DisplayStyle.None;
            e.Insert(0, b); e.Insert(1, a);
            return on => { a.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; b.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; };
        }

        /// <summary>Show a RenderTexture / Texture2D as the element's cover-fit background (null clears it).</summary>
        public static void SetImage(VisualElement e, Texture tex)
        {
            if (tex == null) { e.style.backgroundImage = StyleKeyword.None; return; }
            var rt = tex as RenderTexture;
            e.style.backgroundImage = rt != null ? Background.FromRenderTexture(rt) : Background.FromTexture2D((Texture2D)tex);
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover); e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center); e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center); e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        }

        public static VisualElement Dashed(float top = 1.6f)
        {
            var d = MK.Div(); d.style.borderTopWidth = top; d.style.borderTopColor = MK.Dash; return d;
        }
    }
}
