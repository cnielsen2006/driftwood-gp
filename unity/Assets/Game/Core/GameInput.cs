// Keyboard + gamepad + touch buttons + tilt input (port of src/core/input.js). Poll(dt) returns the shared per-kart control object:
//   { steer(-1 left..+1 right), throttle(0..1), brake(0..1), drift, useItem, ability, lookBack }
// Edge-triggered actions (pause, reset, confirm) are read with Consume("pause" | "reset" | "confirm").
//
// Control schemes (Save.settings.controlScheme): "auto" | "tilt" | "touch" | "gamepad".
//   auto    -> tilt on a phone / tablet that has a motion sensor, touch buttons on other touch devices, keyboard / gamepad elsewhere
//   tilt    -> steer by turning the device, auto-accelerate, on-screen buttons for drift / item / ability / brake
//   touch   -> on-screen left / right / drift / item / ability / brake buttons, auto-accelerate
//   gamepad -> no on-screen controls (keyboard and gamepad are ALWAYS active, in every scheme)
// Debug (editor / Windows): [ and ] hold to ramp a fake device roll, \ clears it; -tilt / -touch command-line flags force a scheme.
using UnityEngine;
using UnityEngine.InputSystem;

namespace DriftwoodGP
{
    public enum ControlScheme { KeyboardPad, Tilt, Touch }

    /// <summary>On-screen button state (written by TouchControls, read by GameInput).</summary>
    public sealed class TouchState
    {
        public bool active, left, right, brake, drift, item, ability;
        public void Release() { left = right = brake = drift = item = ability = false; }
    }

    /// <summary>Alt+Enter / F11 on desktop: borderless fullscreen at the display's resolution and back to the window it came from (Unity's own switch is off in the player settings).</summary>
    public static class WindowMode
    {
        static int winW = 1280, winH = 720;
        public static void Toggle()
        {
            if (Application.isMobilePlatform) return;
            if (Screen.fullScreen) Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
            else { winW = Screen.width; winH = Screen.height; var d = Screen.currentResolution; Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); }
            Debug.Log("[Driftwood] window mode -> " + (Screen.fullScreen ? "fullscreen" : "windowed") + " (requested)");
        }
    }

    public sealed class GameInput
    {
        public readonly Control control = new Control();
        public readonly TouchState touch = new TouchState();
        public readonly TiltInput tilt = new TiltInput();
        public bool enabled = true, gamepadConnected;
        public ControlScheme scheme = ControlScheme.KeyboardPad;
        float steerKb, debugRoll;
        bool pausePressed, resetPressed, confirmPressed, padStartPrev, padAPrev;

        public bool Consume(string name)
        {
            switch (name)
            {
                case "pause": { bool v = pausePressed; pausePressed = false; return v; }
                case "reset": { bool v = resetPressed; resetPressed = false; return v; }
                case "confirm": { bool v = confirmPressed; confirmPressed = false; return v; }
            }
            return false;
        }
        public void ClearEdges() { pausePressed = resetPressed = confirmPressed = false; }
        public void RequestPause() { pausePressed = true; }

        /// <summary>Resolve the effective scheme from the setting + hardware.</summary>
        public static ControlScheme Resolve(string setting, bool sensors, bool touchDevice)
        {
            switch (setting)
            {
                case "tilt": return sensors ? ControlScheme.Tilt : (touchDevice ? ControlScheme.Touch : ControlScheme.KeyboardPad);
                case "touch": return touchDevice ? ControlScheme.Touch : ControlScheme.KeyboardPad;
                case "gamepad": return ControlScheme.KeyboardPad;
                default: return touchDevice ? (sensors ? ControlScheme.Tilt : ControlScheme.Touch) : ControlScheme.KeyboardPad;
            }
        }

        public static bool IsTouchDevice { get { return Application.isMobilePlatform || (Touchscreen.current != null && Application.platform != RuntimePlatform.WindowsEditor && Application.platform != RuntimePlatform.WindowsPlayer); } }

        public void SetScheme(ControlScheme s)
        {
            if (scheme == s) return;
            scheme = s;
            touch.active = s != ControlScheme.KeyboardPad;
            if (!touch.active) touch.Release();
        }

        static bool Down(Keyboard k, Key a) { return k != null && k[a].isPressed; }

        public Control Poll(float dt)
        {
            var c = control;
            if (!enabled) { c.Clear(); return c; }
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame) pausePressed = true;
                if (kb.rKey.wasPressedThisFrame) resetPressed = true;
                bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                if (kb.f11Key.wasPressedThisFrame || (alt && kb.enterKey.wasPressedThisFrame)) WindowMode.Toggle();       // Alt+Enter / F11: fullscreen <-> window (never also a "confirm")
                else if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) confirmPressed = true;
            }
            bool tiltOn = scheme == ControlScheme.Tilt || tilt.debugActive;
            // debug tilt injection (editor / Windows)
            if (kb != null)
            {
                float ramp = 0f;
                if (kb.leftBracketKey.isPressed) ramp -= 1f; if (kb.rightBracketKey.isPressed) ramp += 1f;
                if (ramp != 0f) { debugRoll = Mathf.Clamp(debugRoll + ramp * 60f * dt, -45f, 45f); tilt.SetDebugRoll(debugRoll); tiltOn = true; }
                if (kb.backslashKey.wasPressedThisFrame) { debugRoll = 0f; tilt.ClearDebug(); tiltOn = scheme == ControlScheme.Tilt; }
            }
            bool T = touch.active;
            bool left = Down(kb, Key.LeftArrow) || Down(kb, Key.A) || (T && touch.left);
            bool right = Down(kb, Key.RightArrow) || Down(kb, Key.D) || (T && touch.right);
            float target = Mathf.Clamp((right ? 1f : 0f) - (left ? 1f : 0f), -1f, 1f);
            float rate = target == 0f ? 14f : (Mathf.Sign(target) != Mathf.Sign(steerKb) && steerKb != 0f ? 18f : 9f);
            steerKb = MathX.Approach(steerKb, target, rate * dt);
            float steer = steerKb;
            float throttle = Down(kb, Key.UpArrow) || Down(kb, Key.W) ? 1f : 0f;
            float brake = Down(kb, Key.DownArrow) || Down(kb, Key.S) ? 1f : 0f;
            bool drift = Down(kb, Key.Space) || Down(kb, Key.LeftShift) || Down(kb, Key.RightShift);
            bool useItem = Down(kb, Key.E) || Down(kb, Key.LeftCtrl) || Down(kb, Key.RightCtrl) || Down(kb, Key.Enter);
            bool ability = Down(kb, Key.Q);
            bool lookBack = Down(kb, Key.C);
            // gamepad
            var p = Gamepad.current;
            gamepadConnected = p != null;
            if (p != null)
            {
                float ax = p.leftStick.x.ReadValue(); ax = Mathf.Abs(ax) < 0.14f ? 0f : (ax - Mathf.Sign(ax) * 0.14f) / 0.86f;
                if (ax != 0f) steer = Mathf.Clamp(ax, -1f, 1f);
                throttle = Mathf.Max(throttle, p.rightTrigger.ReadValue(), p.buttonSouth.ReadValue());
                brake = Mathf.Max(brake, p.leftTrigger.ReadValue(), p.buttonEast.ReadValue());
                drift = drift || p.rightShoulder.isPressed || p.buttonWest.isPressed;
                useItem = useItem || p.buttonNorth.isPressed || p.leftShoulder.isPressed;
                ability = ability || p.leftStickButton.isPressed;
                lookBack = lookBack || p.rightStickButton.isPressed;
                bool st = p.startButton.isPressed; if (st && !padStartPrev) pausePressed = true; padStartPrev = st;
                bool a = p.buttonSouth.isPressed; if (a && !padAPrev) confirmPressed = true; padAPrev = a;
            }
            // tilt: replaces the on-screen left / right arrows; keyboard / gamepad steering still wins when used
            if (tiltOn)
            {
                float ts = tilt.Update(dt);
                if (Mathf.Abs(steer) < 0.01f || Mathf.Abs(ts) > Mathf.Abs(steer)) steer = ts;
            }
            if (T) { if (!touch.brake) throttle = 1f; brake = Mathf.Max(brake, touch.brake ? 1f : 0f); drift = drift || touch.drift; useItem = useItem || touch.item; ability = ability || touch.ability; }
            c.steer = steer; c.throttle = throttle; c.brake = brake;
            c.drift = drift; c.useItem = useItem; c.ability = ability; c.lookBack = lookBack;
            return c;
        }
    }
}
