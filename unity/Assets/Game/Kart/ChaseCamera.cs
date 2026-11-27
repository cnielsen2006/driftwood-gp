// Chase camera: follows a kart with yaw lag, speed FOV, drift offset, look-back, shake and ground clamp (port of src/kart/ChaseCamera.js).
// Plain C# (outputs pos / lookAt / fov / roll); CameraRig applies the result to a Unity Camera.
//
//   var cam = new ChaseCamera();  cam.Snap(kart);  cam.Update(dt, kart, track);  cam.Shake(amount)
// UNITY SPACE: headings increase to the right, so the drift look-ahead and side offset are mirrored relative to the web code, and the camera
// roll (a LOCAL rotation: positive = head tilts left, like three's rotateZ) is -yawRate * 0.012 so the camera leans INTO the turn.
using UnityEngine;
using C = DriftwoodGP.Cfg.Camera;

namespace DriftwoodGP
{
    public sealed class ChaseCamera
    {
        public float aspect = 16f / 9f, near = 0.3f, far = 2600f;
        public float yaw, fov = C.fov, dist = C.distance, back, sideOff, roll, shakeAmp, time;
        public Vector3 pos = new Vector3(0, 5, -10), lookAt, offset, lookOff;
        public int hint = -1; readonly QueryResult q = new QueryResult();
        public Vector3 shakeOffset;

        public void Shake(float a) { shakeAmp = Mathf.Max(shakeAmp, a); }

        public void Snap(Kart kart)
        {
            yaw = kart.visHeading != 0f ? kart.visHeading : kart.heading;
            fov = C.fov; dist = C.distance; back = 0f; sideOff = 0f;
            Compute(1f / 60f, kart, null, true);
        }

        public void Update(float dt, Kart kart, Track track) { Compute(dt, kart, track, false); }

        void Compute(float dt, Kart kart, Track track, bool snap)
        {
            time += dt;
            float speed = Mathf.Max(0f, kart.vF);
            float sf = MathX.Clamp(speed / 30f, 0f, 1.2f);
            float boost = kart.boostTime > 0f ? 1f : 0f;
            float lb = kart.control.lookBack ? 1f : 0f;                     // look back
            back = MathX.Damp(back, lb, 10f, dt);
            // yaw: blend kart heading with its velocity direction, then lag
            float aim = kart.visHeading;
            if (speed > 4f) aim += MathX.Clamp(MathX.AngleDiff(Mathf.Atan2(kart.vel.x, kart.vel.z), kart.visHeading), -0.6f, 0.6f) * 0.5f;
            aim += kart.driftBlend * kart.driftDir * 0.12f;
            yaw = snap ? aim : MathX.DampAngle(yaw, aim, C.yawLag, dt);
            float yw = yaw + back * Mathf.PI;
            float d = (C.distance + 1.3f * sf + boost * 0.7f) * (1f - 0.22f * back);
            float height = C.height + 0.5f * sf - 0.5f * back;
            sideOff = MathX.Damp(sideOff, kart.drifting ? kart.driftDir * 0.9f * (1f - back) : 0f, 5f, dt);
            float sinY = Mathf.Sin(yw), cosY = Mathf.Cos(yw);
            // target point: slightly above the kart
            Vector3 target = kart.visPos; target.y += 0.8f;
            // behind the kart, shifted to the LEFT of the heading by sideOff (web: left = +X; Unity left = (-cos, 0, sin))
            Vector3 desired = new Vector3(target.x - sinY * d - cosY * sideOff, target.y + height, target.z - cosY * d + sinY * sideOff);
            // keep above the road surface
            if (track != null)
            {
                track.Query(desired, hint, q); hint = q.index;
                if (Mathf.Abs(q.lateral) < q.corridor + 1f) desired.y = Mathf.Max(desired.y, q.roadHeight + 1.1f);
            }
            desired.y = Mathf.Max(desired.y, kart.visPos.y + 0.9f);
            // smooth the offset from the kart (not the world position) so speed never creates a trailing lag
            Vector3 off = desired - kart.visPos;
            if (snap) offset = off;
            else
            {
                float k = 1f - Mathf.Exp(-C.posLag * dt);
                offset.x += (off.x - offset.x) * k; offset.z += (off.z - offset.z) * k;
                offset.y += (off.y - offset.y) * (1f - Mathf.Exp(-7f * dt));
            }
            pos = kart.visPos + offset;
            // look-at: ahead of the kart (behind it when looking back)
            float la = C.lookAhead * (1f - 2f * back);
            Vector3 look = new Vector3(target.x + Mathf.Sin(yaw) * la, target.y + 0.9f, target.z + Mathf.Cos(yaw) * la) - kart.visPos;
            if (snap) lookOff = look; else lookOff = Vector3.Lerp(lookOff, look, 1f - Mathf.Exp(-14f * dt));
            lookAt = kart.visPos + lookOff;
            // shake
            shakeAmp = MathX.Damp(shakeAmp, 0f, 6f, dt);
            float sh = shakeAmp;
            shakeOffset = new Vector3((Fx.Rand() - 0.5f) * sh, (Fx.Rand() - 0.5f) * sh, (Fx.Rand() - 0.5f) * sh);
            // gentle roll into corners (local rotation, + = head tilts left; Unity yawRate + = turning right)
            roll = MathX.Damp(roll, MathX.Clamp(-kart.yawRate * 0.012f, -0.05f, 0.05f) * (1f - back), 5f, dt);
            float fovT = C.fov + C.fovSpeed * MathX.Clamp(speed / 34f, 0f, 1.2f) + C.fovBoost * boost;
            fov = snap ? fovT : MathX.Damp(fov, fovT, 5f, dt);
        }

        /// <summary>Apply the computed state to a Unity camera.</summary>
        public void Apply(Camera cam)
        {
            Vector3 p = pos + shakeOffset;
            Vector3 fwd = lookAt - p; if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, roll * Mathf.Rad2Deg));
            if (Mathf.Abs(cam.fieldOfView - fov) > 0.01f) cam.fieldOfView = fov;
            cam.nearClipPlane = near; cam.farClipPlane = far;
        }
    }
}
