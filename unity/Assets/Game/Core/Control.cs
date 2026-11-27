// Per-kart control state (port of makeControl in src/core/input.js).
//   steer -1 left .. +1 right (driver-relative), throttle 0..1, brake 0..1, drift, useItem, ability, lookBack
namespace DriftwoodGP
{
    public sealed class Control
    {
        public float steer, throttle, brake;
        public bool drift, useItem, ability, lookBack;
        public void Clear() { steer = throttle = brake = 0f; drift = useItem = ability = lookBack = false; }
        public void CopyFrom(Control o) { steer = o.steer; throttle = o.throttle; brake = o.brake; drift = o.drift; useItem = o.useItem; ability = o.ability; lookBack = o.lookBack; }
    }
}
