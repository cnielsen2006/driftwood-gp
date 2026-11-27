// Graphics quality: presets + the automatic fallback.
//
//   settings.quality = 'auto' | 'high' | 'medium' | 'low'      (save.settings; default 'auto')
//   settings.autoLevel                                         the level 'auto' currently uses (starts 'high', only ever lowered; remembered between sessions)
//   settings.shadows / settings.resScale                       user caps on top of the preset (shadows off stays off, 50 % stays 50 %)
//
// A preset scales everything that costs frame time: shadow map (on/size), render resolution, particle emission density.
// AutoQuality watches the real frame rate during a race: if it stays under `fps` for `seconds` consecutive seconds the level drops one
// step (high -> medium -> low) and the monitor goes quiet for a few seconds so the new level can settle. It never raises the level
// during a session (no flapping). Pause / hidden tabs / load hitches (frames over 0.5 s) never count.
export const LEVELS = ['high', 'medium', 'low'];
export const LEVEL_NAMES = { auto: 'Auto', high: 'High', medium: 'Medium', low: 'Low' };
export const PRESETS = {
  high:   { shadows: true,  shadowSize: 2048, res: 1,    particles: 1 },
  medium: { shadows: true,  shadowSize: 1024, res: 0.75, particles: 0.6 },
  low:    { shadows: false, shadowSize: 1024, res: 0.6,  particles: 0.3 },
};

/** The level actually in force for a settings object. */
export const levelOf = (settings) => (LEVELS.includes(settings.quality) ? settings.quality : (LEVELS.includes(settings.autoLevel) ? settings.autoLevel : 'high'));

export class AutoQuality {
  constructor({ fps = 40, seconds = 4, grace = 3, settle = 5, onDrop = () => {} } = {}) {
    Object.assign(this, { fps, seconds, graceT: grace, settleT: settle, onDrop });
    this.enabled = true;
    this.reset();
  }
  /** Call when a race (re)starts or the screen changes: skip the first seconds (shader compiles, texture uploads). */
  reset() { this.grace = this.graceT; this.n = 0; this.acc = 0; this.low = 0; this.lastFps = 0; }
  /** Feed one rendered frame's real duration (seconds). Returns true when it asked for a quality drop. */
  feed(dt) {
    if (!this.enabled) return false;
    if (dt > 0.5) { this.n = 0; this.acc = 0; this.low = 0; return false; }      // hitch / tab switch: not representative
    if (this.grace > 0) { this.grace -= dt; return false; }
    this.n++; this.acc += dt;
    if (this.acc < 1) return false;
    this.lastFps = this.n / this.acc; this.n = 0; this.acc = 0;
    if (this.lastFps < this.fps) this.low++; else this.low = 0;
    if (this.low >= this.seconds) { this.low = 0; this.grace = this.settleT; this.onDrop(this.lastFps); return true; }
    return false;
  }
}
