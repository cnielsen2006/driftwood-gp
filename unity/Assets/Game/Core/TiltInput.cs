// Tilt steering device layer: enables the motion sensors via the Input System, feeds TiltSteering (pure maths, see TiltMath.cs), supports
// calibration and a debug override so the whole path can be exercised in the editor / on Windows without a phone.
//
//   var tilt = new TiltInput();  tilt.Start();            // when a race begins (enables GravitySensor / Gyroscope / Accelerometer at >= 60 Hz)
//   float steer = tilt.Update(dt);                         // every frame: -1 (left) .. +1 (right)
//   tilt.Calibrate();                                      // "Calibrate" button: current pose becomes straight ahead
//   tilt.Stop();                                           // leaving the race: sensors off (battery)
// Sources: GravitySensor (accelerometer + gyroscope fusion, preferred) with Gyroscope angular velocity blended in for responsiveness;
// Accelerometer (low-passed into a gravity estimate) when there is no gravity sensor. Debug: tilt.SetDebugRoll(deg) / keys [ and ] in GameInput.
// ScreenOrientation: the Input System compensates sensor axes for the screen orientation by default (InputSystem.settings.compensateForScreenOrientation);
// then the data is already in screen axes and Portrait is passed to the maths; if the setting is off, Screen.orientation is used.
using UnityEngine;
using UnityEngine.InputSystem;
using Gyro = UnityEngine.InputSystem.Gyroscope;

namespace DriftwoodGP
{
    public sealed class TiltInput
    {
        public readonly TiltSteering steering = new TiltSteering();
        public bool running;
        public bool debugActive; public float debugRollDeg;
        Vector3 accelLow; bool accelInit;
        public string source = "none";

        /// <summary>True when the device has a motion sensor we can steer with.</summary>
        public static bool SensorsAvailable { get { return GravitySensor.current != null || Accelerometer.current != null; } }
        public bool Available { get { return SensorsAvailable || debugActive; } }
        public float steer { get { return steering.steer; } }
        public float rollDeg { get { return steering.rollDeg; } }

        public void ApplySettings(SaveSettings s)
        {
            steering.settings = new TiltSettings { fullLockDeg = s.tiltSensitivity, deadZoneDeg = 2f, curve = 1.35f, points = ResponseCurve.Sanitize(s.tiltCurve), invert = s.tiltInvert };
        }

        static void Enable(InputDevice d, float hz)
        {
            if (d == null) return;
            try
            {
                var s = d as Sensor; if (s != null) s.samplingFrequency = Mathf.Max(hz, s.samplingFrequency);
                InputSystem.EnableDevice(d);
            }
            catch (System.Exception e) { Debug.LogWarning("tilt: could not enable " + d.name + ": " + e.Message); }
        }

        public void Start()
        {
            Enable(GravitySensor.current, 60f); Enable(Gyro.current, 60f);
            if (GravitySensor.current == null) Enable(Accelerometer.current, 60f);
            steering.Reset(); accelInit = false; running = true;
        }

        public void Stop()
        {
            running = false;
            try
            {
                if (GravitySensor.current != null) InputSystem.DisableDevice(GravitySensor.current);
                if (Gyro.current != null) InputSystem.DisableDevice(Gyro.current);
                if (Accelerometer.current != null) InputSystem.DisableDevice(Accelerometer.current);
            }
            catch (System.Exception e) { Debug.LogWarning("tilt: could not disable sensors: " + e.Message); }
        }

        /// <summary>App paused (home button / screen off): sensors off without losing the calibration.</summary>
        public void Suspend()
        {
            if (!running) return;
            try
            {
                if (GravitySensor.current != null) InputSystem.DisableDevice(GravitySensor.current);
                if (Gyro.current != null) InputSystem.DisableDevice(Gyro.current);
                if (Accelerometer.current != null) InputSystem.DisableDevice(Accelerometer.current);
            }
            catch (System.Exception e) { Debug.LogWarning("tilt: could not suspend sensors: " + e.Message); }
        }

        public void ResumeSensors()
        {
            if (!running) return;
            Enable(GravitySensor.current, 60f); Enable(Gyro.current, 60f);
            if (GravitySensor.current == null) Enable(Accelerometer.current, 60f);
        }

        public void Calibrate() { steering.Calibrate(); }

        /// <summary>Editor / Windows: inject a fake device roll (degrees, + = clockwise = steer right). Call again to move it; ClearDebug() to stop.</summary>
        public void SetDebugRoll(float deg) { debugActive = true; debugRollDeg = deg; }
        public void ClearDebug() { debugActive = false; debugRollDeg = 0f; steering.Reset(); }

        static ScreenOrientation EffectiveOrientation()
        {
            if (InputSystem.settings != null && InputSystem.settings.compensateForScreenOrientation) return ScreenOrientation.Portrait;   // already in screen axes
            var o = Screen.orientation;
            return o == ScreenOrientation.AutoRotation || o == ScreenOrientation.Portrait && Screen.width > Screen.height ? ScreenOrientation.LandscapeLeft : o;
        }

        public float Update(float dt)
        {
            if (debugActive)
            {
                source = "debug";
                steering.Update(dt, true, TiltMath.SynthGravity(debugRollDeg, 25f, ScreenOrientation.Portrait), ScreenOrientation.Portrait, false, 0f);
                return steering.steer;
            }
            if (!running) return 0f;
            bool hasGrav = false, hasGyro = false; Vector3 g = Vector3.zero; float rateZ = 0f;
            var gs = GravitySensor.current;
            if (gs != null && gs.enabled) { g = gs.gravity.ReadValue(); hasGrav = g.sqrMagnitude > 1e-6f; source = "gravity"; }
            else
            {
                var acc = Accelerometer.current;
                if (acc != null && acc.enabled)
                {
                    var a = acc.acceleration.ReadValue();
                    if (!accelInit) { accelLow = a; accelInit = true; } else accelLow = Vector3.Lerp(accelLow, a, 1f - Mathf.Exp(-dt / 0.08f));
                    g = accelLow; hasGrav = g.sqrMagnitude > 1e-6f; source = "accelerometer";
                }
            }
            var gy = Gyro.current;
            if (gy != null && gy.enabled) { rateZ = gy.angularVelocity.ReadValue().z; hasGyro = true; }
            steering.Update(dt, hasGrav, g, EffectiveOrientation(), hasGyro, rateZ);
            return steering.steer;
        }
    }
}
