// SafeArea: keeps UI clear of notches, rounded corners and gesture bars. Screen.safeArea (pixels, origin bottom-left) is mapped into panel units and applied as
// absolute insets on a full-screen element. HudView and TouchControlsView use it; menus can too (SafeArea.Apply(host, inner) on a GeometryChanged callback).
// Debug: `-safeArea l,t,r,b` (pixels) simulates a cut-out on desktop for screenshots (LaunchOptions.safeInsets).
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.UI
{
    public static class SafeArea
    {
        /// <summary>Insets (left, top, right, bottom) in panel units for a safe-area rect inside a screen of sw x sh pixels, with the panel pw x ph units.</summary>
        public static Vector4 Insets(Rect safe, float sw, float sh, float pw, float ph)
        {
            if (sw < 1f || sh < 1f || pw < 1f || ph < 1f) return Vector4.zero;
            float l = Mathf.Max(0f, safe.xMin), r = Mathf.Max(0f, sw - safe.xMax), b = Mathf.Max(0f, safe.yMin), t = Mathf.Max(0f, sh - safe.yMax);
            return new Vector4(l / sw * pw, t / sh * ph, r / sw * pw, b / sh * ph);
        }

        /// <summary>The safe area in pixels: Screen.safeArea, or the -safeArea debug override.</summary>
        public static Rect Current()
        {
            var o = LaunchOptions.Current.safeInsets;
            if (o != null && o.Length >= 4) return new Rect(o[0], o[3], Screen.width - o[0] - o[2], Screen.height - o[1] - o[3]);
            return Screen.safeArea;
        }

        /// <summary>Fit `inner` (absolute, full-screen) inside the safe area of `host` (the full-screen parent). Call whenever host's geometry changes.</summary>
        public static void Apply(VisualElement host, VisualElement inner)
        {
            float pw = host.resolvedStyle.width, ph = host.resolvedStyle.height; if (float.IsNaN(pw) || float.IsNaN(ph)) return;
            var v = Insets(Current(), Screen.width, Screen.height, pw, ph);
            inner.style.left = v.x; inner.style.top = v.y; inner.style.right = v.z; inner.style.bottom = v.w;
        }
    }
}
