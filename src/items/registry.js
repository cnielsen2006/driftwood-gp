// Registry of item / ability behaviour modules. Each module: { id, use(sys, kart, ctx) -> false if not used, held?() -> Object3D }.
import chili from './chili.js';
import coconut from './coconut.js';
import gull from './gull.js';
import crab from './crab.js';
import slick from './slick.js';
import bubble from './bubble.js';
import jelly from './jelly.js';
import storm from './storm.js';
import triple from './triple.js';
import anchor from './anchor.js';
import overclock from './abilities/overclock.js';
import foghorn from './abilities/foghorn.js';
import big_wave from './abilities/big_wave.js';
import ink_cloud from './abilities/ink_cloud.js';
import magnet from './abilities/magnet.js';
import hot_pie from './abilities/hot_pie.js';
import ghost_run from './abilities/ghost_run.js';
import parrot from './abilities/parrot.js';

export const ITEM_MODULES = { chili, coconut, gull, crab, slick, bubble, jelly, storm, triple, anchor };
export const ABILITY_MODULES = { overclock, foghorn, big_wave, ink_cloud, magnet, hot_pie, ghost_run, parrot };
