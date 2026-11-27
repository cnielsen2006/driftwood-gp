// Driftwood GP audio - the 39 one-shot sfx recipes, ported 1:1 from src/core/audio/synth.js (SFX, SFX_TRIM).
// Each recipe schedules its chains on a Synth at time t with playback rate r (pitch up / time down) and returns its nominal duration.
using System;
using System.Collections.Generic;
using static DriftwoodGP.Audio.Kit;

namespace DriftwoodGP.Audio
{
    public delegate double SfxFn(Synth s, double t, double r);

    public static class SfxRecipes
    {
        const Wave Sin = Wave.Sine, Saw = Wave.Saw, Sq = Wave.Square, Tri = Wave.Triangle;
        const FilterType Bp = FilterType.BandPass, Hp = FilterType.HighPass, Lp = FilterType.LowPass;

        public static readonly Dictionary<string, SfxFn> Table = new Dictionary<string, SfxFn>
        {
            { "ui_move", UiMove }, { "ui_select", UiSelect }, { "ui_back", UiBack }, { "ui_buy", UiBuy }, { "ui_error", UiError },
            { "count_beep", CountBeep }, { "count_go", CountGo }, { "lap", Lap }, { "final_lap", FinalLap }, { "finish", Finish },
            { "position_up", PositionUp }, { "position_down", PositionDown }, { "coin", Coin }, { "item_box", ItemBox },
            { "item_roll", ItemRoll }, { "item_ready", ItemReady }, { "boost", Boost }, { "mini_turbo", MiniTurbo }, { "boost_pad", BoostPad },
            { "jump", Jump }, { "land", Land }, { "bump", Bump }, { "wall_hit", WallHit }, { "spinout", Spinout }, { "splash", Splash },
            { "fire_shot", FireShot }, { "explosion", Explosion }, { "zap", Zap }, { "shield_up", ShieldUp }, { "shield_pop", ShieldPop },
            { "drop_trap", DropTrap }, { "squish", Squish }, { "horn", Horn }, { "whoosh", Whoosh }, { "bird", Bird }, { "wave", WaveSfx },
            { "ink", Ink }, { "ghost", Ghost }, { "magnet", Magnet },
        };

        /// <summary>per-sfx loudness trim (measured offline on the web so every one-shot peaks in a similar range)</summary>
        public static readonly Dictionary<string, float> Trim = new Dictionary<string, float>
        {
            { "ui_move", 3.06f }, { "ui_select", 1.19f }, { "ui_back", 2.43f }, { "ui_buy", 1f }, { "ui_error", 0.95f }, { "count_beep", 0.72f },
            { "count_go", 0.84f }, { "lap", 0.91f }, { "final_lap", 1.3f }, { "finish", 1.02f }, { "position_up", 0.9f }, { "position_down", 0.97f },
            { "coin", 1f }, { "item_box", 1.17f }, { "item_roll", 2.61f }, { "item_ready", 1.06f }, { "boost", 1.67f }, { "mini_turbo", 2.59f },
            { "boost_pad", 1.82f }, { "jump", 2.46f }, { "land", 2.46f }, { "bump", 3.14f }, { "wall_hit", 2.31f }, { "spinout", 1.88f },
            { "splash", 2.08f }, { "fire_shot", 2.4f }, { "explosion", 1.21f }, { "zap", 2.35f }, { "shield_up", 1.09f }, { "shield_pop", 2.26f },
            { "drop_trap", 0.82f }, { "squish", 1.13f }, { "horn", 0.71f }, { "whoosh", 1.35f }, { "bird", 0.92f }, { "wave", 1.12f },
            { "ink", 1.6f }, { "ghost", 0.64f }, { "magnet", 1.08f },
        };

        static double UiMove(Synth s, double t, double r)
        {
            Tone(s, t, Tri, 700 * r, 0.06 / r, 0.4, f2: 860 * r);
            return 0.12 / r;
        }

        static double UiSelect(Synth s, double t, double r)
        {
            Tone(s, t, Sq, 660 * r, 0.07 / r, 0.16, lp: 3200);
            Tone(s, t + 0.065 / r, Sq, 990 * r, 0.13 / r, 0.16, lp: 3600);
            Tone(s, t + 0.065 / r, Sin, 1980 * r, 0.2 / r, 0.12);
            return 0.32 / r;
        }

        static double UiBack(Synth s, double t, double r)
        {
            Tone(s, t, Tri, 720 * r, 0.11 / r, 0.4, f2: 430 * r);
            Tone(s, t, Sin, 360 * r, 0.12 / r, 0.2, f2: 215 * r);
            return 0.2 / r;
        }

        static double UiBuy(Synth s, double t, double r)
        {
            Fm(s, t, 1568 * r, 0.5 / r, 0.34, ratio: 3.5, idx: 1.5, idx2: 0.05);
            Fm(s, t + 0.09 / r, 2093 * r, 0.7 / r, 0.34, ratio: 3.5, idx: 1.5, idx2: 0.05);
            NBurst(s, t, 0.03, 0.18, Hp, 4000);
            return 0.9 / r;
        }

        static double UiError(Synth s, double t, double r)
        {
            Tone(s, t, Sq, 150 * r, 0.08 / r, 0.3, lp: 900, gate: true, rel: 0.02);
            Tone(s, t + 0.11 / r, Sq, 130 * r, 0.15 / r, 0.3, lp: 800, gate: true, rel: 0.04);
            return 0.35 / r;
        }

        static double CountBeep(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 440 * r, 0.2 / r, 0.55, gate: true, a: 0.006, rel: 0.05);
            Tone(s, t, Tri, 880 * r, 0.2 / r, 0.14, gate: true, rel: 0.05);
            return 0.3 / r;
        }

        static double CountGo(Synth s, double t, double r)
        {
            Tone(s, t, Saw, 880 * r, 0.5 / r, 0.2, lp: 3000, gate: true, a: 0.008, rel: 0.12);
            Tone(s, t, Sin, 1320 * r, 0.5 / r, 0.28, gate: true, rel: 0.12);
            Tone(s, t, Sin, 1760 * r, 0.4 / r, 0.18, gate: true, rel: 0.12);
            Tone(s, t, Sin, 440 * r, 0.08 / r, 0.3, f2: 880 * r);
            return 0.7 / r;
        }

        static double Lap(Synth s, double t, double r)
        {
            double[] fs = { 1047, 1319, 1568 };
            for (int i = 0; i < 3; i++)
            {
                double f = fs[i];
                Tone(s, t + i * 0.075 / r, Tri, f * r, 0.2 / r, 0.34);
                Fm(s, t + i * 0.075 / r, f * 2 * r, 0.3 / r, 0.1, ratio: 3.5, idx: 1, idx2: 0.05);
            }
            return 0.6 / r;
        }

        static double FinalLap(Synth s, double t, double r)
        {
            double[] fs = { 784, 784, 1047, 1319, 1568 };
            for (int i = 0; i < 5; i++)
            {
                double f = fs[i];
                bool last = i == 4;
                Tone(s, t + i * 0.085 / r, Saw, f * r, (last ? 0.3 : 0.07) / r, 0.2, lp: 3500, gate: true, a: 0.006, rel: 0.08);
                Tone(s, t + i * 0.085 / r, Sin, f * 2 * r, (last ? 0.3 : 0.07) / r, 0.1, gate: true, rel: 0.08);
            }
            return 0.8 / r;
        }

        static double Finish(Synth s, double t, double r)
        {
            double[] a = { 523, 659, 784, 1047 };
            for (int i = 0; i < 4; i++) Tone(s, t + i * 0.1 / r, Saw, a[i] * r, 0.12 / r, 0.18, lp: 3200, gate: true, rel: 0.06);
            double[] b = { 1047, 1319, 1568 };
            for (int i = 0; i < 3; i++)
            {
                double f = b[i];
                Tone(s, t + 0.42 / r, Saw, f * r, 0.6 / r, 0.12, lp: 3500, gate: true, a: 0.01, rel: 0.3);
                Tone(s, t + 0.42 / r, Sin, f * 2 * r, 0.6 / r, 0.08, gate: true, rel: 0.3);
            }
            Fm(s, t + 0.42 / r, 2093 * r, 1.0 / r, 0.14, ratio: 3.5, idx: 1.2, idx2: 0.05);
            NBurst(s, t + 0.42 / r, 0.8 / r, 0.1, Hp, 6000);
            return 1.5 / r;
        }

        static double PositionUp(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 600 * r, 0.08 / r, 0.4, f2: 900 * r);
            Tone(s, t + 0.08 / r, Sin, 900 * r, 0.12 / r, 0.4, f2: 1250 * r);
            return 0.28 / r;
        }

        static double PositionDown(Synth s, double t, double r)
        {
            Tone(s, t, Tri, 520 * r, 0.1 / r, 0.35, f2: 380 * r);
            Tone(s, t + 0.1 / r, Tri, 400 * r, 0.14 / r, 0.3, f2: 270 * r);
            return 0.3 / r;
        }

        static double Coin(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 1319 * r, 0.07 / r, 0.4);
            Tone(s, t + 0.06 / r, Sin, 1760 * r, 0.3 / r, 0.4);
            Tone(s, t + 0.06 / r, Sin, 3520 * r, 0.2 / r, 0.1);
            return 0.45 / r;
        }

        static double ItemBox(Synth s, double t, double r)
        {
            double[] fs = { 784, 988, 1175, 1568, 1976 };
            for (int i = 0; i < 5; i++)
            {
                Tone(s, t + i * 0.045 / r, Tri, fs[i] * r, 0.14 / r, 0.28);
                Tone(s, t + i * 0.045 / r, Sin, fs[i] * 2 * r, 0.1 / r, 0.08);
            }
            NBurst(s, t, 0.35 / r, 0.12, Hp, 5000, a: 0.12);
            return 0.6 / r;
        }

        static double ItemRoll(Synth s, double t, double r)
        {
            Tone(s, t, Sq, 1500 * r, 0.02 / r, 0.2, lp: 4000);
            NBurst(s, t, 0.015 / r, 0.2, Bp, 3000, 0, 1.5);
            return 0.07 / r;
        }

        static double ItemReady(Synth s, double t, double r)
        {
            Fm(s, t, 1319 * r, 0.4 / r, 0.34, ratio: 3.5, idx: 1.4, idx2: 0.05);
            Fm(s, t + 0.1 / r, 1760 * r, 0.6 / r, 0.34, ratio: 3.5, idx: 1.4, idx2: 0.05);
            return 0.8 / r;
        }

        static double Boost(Synth s, double t, double r)
        {
            NBurst(s, t, 0.7 / r, 0.55, Bp, 300 * r, 3200 * r, 1.5, 0.08);
            Tone(s, t, Saw, 120 * r, 0.6 / r, 0.22, f2: 480 * r, lp: 1400);
            Tone(s, t, Sin, 60 * r, 0.5 / r, 0.4, f2: 200 * r);
            return 0.9 / r;
        }

        static double MiniTurbo(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 500 * r, 0.16 / r, 0.35, f2: 1800 * r);
            Tone(s, t, Saw, 200 * r, 0.18 / r, 0.14, f2: 800 * r, lp: 2000);
            NBurst(s, t, 0.2 / r, 0.4, Bp, 1500 * r, 4000 * r, 1.2, 0.01);
            return 0.32 / r;
        }

        static double BoostPad(Synth s, double t, double r)
        {
            Tone(s, t, Saw, 260 * r, 0.34 / r, 0.2, f2: 1300 * r, lp: 3000);
            Tone(s, t, Sin, 520 * r, 0.34 / r, 0.22, f2: 2600 * r);
            NBurst(s, t, 0.3 / r, 0.2, Hp, 3000, a: 0.03);
            Fm(s, t + 0.12 / r, 2400 * r, 0.3 / r, 0.14, ratio: 3.5, idx: 1, idx2: 0.05);
            return 0.55 / r;
        }

        static double Jump(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 220 * r, 0.2 / r, 0.5, f2: 660 * r, vibHz: 28, vibDepth: 40);
            Tone(s, t, Tri, 440 * r, 0.15 / r, 0.12, f2: 1320 * r);
            return 0.32 / r;
        }

        static double Land(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 150 * r, 0.18 / r, 0.75, f2: 45 * r);
            NBurst(s, t, 0.15 / r, 0.4, Lp, 900 * r, 200 * r);
            return 0.28 / r;
        }

        static double Bump(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 200 * r, 0.12 / r, 0.6, f2: 90 * r);
            NBurst(s, t, 0.08 / r, 0.32, Bp, 700 * r, 0, 0.8);
            return 0.22 / r;
        }

        static double WallHit(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 130 * r, 0.25 / r, 0.75, f2: 50 * r);
            NBurst(s, t, 0.22 / r, 0.55, Bp, 1100 * r, 300 * r);
            Tone(s, t, Sq, 90 * r, 0.15 / r, 0.2, f2: 60 * r, lp: 600);
            NBurst(s, t, 0.06 / r, 0.22, Hp, 2500);
            return 0.38 / r;
        }

        static double Spinout(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 1100 * r, 0.75 / r, 0.32, f2: 220 * r, vibHz: 9, vibDepth: 90);
            NBurst(s, t, 0.7 / r, 0.28, Bp, 2600 * r, 1400 * r, 4, 0.02);
            return 0.9 / r;
        }

        static double Splash(Synth s, double t, double r)
        {
            NBurst(s, t, 0.5 / r, 0.55, Bp, 1500 * r, 500 * r, 0.9, 0.01);
            NBurst(s, t, 0.25 / r, 0.24, Hp, 3500);
            for (int i = 0; i < 5; i++)
            {
                double f = (500 + s.Rand01() * 600) * r;
                Tone(s, t + (0.05 + i * 0.07) / r, Sin, f, 0.06 / r, 0.14, f2: f * 1.7);
            }
            return 0.7 / r;
        }

        static double FireShot(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 420 * r, 0.22 / r, 0.62, f2: 90 * r);
            NBurst(s, t, 0.15 / r, 0.38, Bp, 1800 * r, 500 * r);
            Tone(s, t, Tri, 800 * r, 0.1 / r, 0.16, f2: 200 * r);
            return 0.32 / r;
        }

        static double Explosion(Synth s, double t, double r)
        {
            NBurst(s, t, 0.95 / r, 0.85, Lp, 3000 * r, 150 * r, 0.7, 0.005);
            Tone(s, t, Sin, 90 * r, 0.8 / r, 0.85, f2: 30 * r);
            NBurst(s, t, 0.3 / r, 0.3, Bp, 800 * r);
            return 1.1 / r;
        }

        static double Zap(Synth s, double t, double r)
        {
            Tone(s, t, Saw, 1800 * r, 0.4 / r, 0.26, f2: 300 * r, vibHz: 55, vibDepth: 500, lp: 5000);
            NBurst(s, t, 0.35 / r, 0.3, Hp, 3500);
            Tone(s, t, Sq, 90 * r, 0.3 / r, 0.14, lp: 400);
            return 0.5 / r;
        }

        static double ShieldUp(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 300 * r, 0.5 / r, 0.32, f2: 1200 * r, a: 0.1);
            Fm(s, t + 0.25 / r, 1760 * r, 0.5 / r, 0.22, ratio: 3.5, idx: 1.2, idx2: 0.05);
            Tone(s, t, Tri, 600 * r, 0.4 / r, 0.12, f2: 2400 * r, vibHz: 14, vibDepth: 30);
            return 0.85 / r;
        }

        static double ShieldPop(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 1500 * r, 0.08 / r, 0.55, f2: 350 * r);
            NBurst(s, t, 0.06 / r, 0.38, Hp, 2500);
            NBurst(s, t, 0.15 / r, 0.16, Bp, 5000 * r);
            return 0.22 / r;
        }

        static double DropTrap(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 480 * r, 0.16 / r, 0.55, f2: 200 * r);
            Tone(s, t + 0.08 / r, Sin, 90 * r, 0.1 / r, 0.4);
            NBurst(s, t + 0.08 / r, 0.08 / r, 0.22, Lp, 600 * r);
            return 0.3 / r;
        }

        static double Squish(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 320 * r, 0.18 / r, 0.55, f2: 90 * r, vibHz: 32, vibDepth: 40);
            NBurst(s, t, 0.16 / r, 0.38, Bp, 500 * r, 200 * r, 3);
            Tone(s, t + 0.12 / r, Tri, 160 * r, 0.1 / r, 0.3, f2: 60 * r);
            return 0.3 / r;
        }

        static double Horn(Synth s, double t, double r)
        {
            Tone(s, t, Sq, 349 * r, 0.3 / r, 0.16, f2: 340 * r, lp: 1800, gate: true, a: 0.012, rel: 0.06);
            Tone(s, t, Sq, 438 * r, 0.3 / r, 0.16, f2: 428 * r, lp: 1800, gate: true, a: 0.012, rel: 0.06);
            Tone(s, t, Sin, 175 * r, 0.3 / r, 0.2, gate: true, rel: 0.06);
            return 0.42 / r;
        }

        static double Whoosh(Synth s, double t, double r)
        {
            NBurst(s, t, 0.3 / r, 0.45, Bp, 400 * r, 2800 * r, 0.8, 0.15);
            NBurst(s, t + 0.18 / r, 0.3 / r, 0.32, Bp, 2800 * r, 500 * r, 0.8, 0.02);
            return 0.62 / r;
        }

        static double Bird(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 1700 * r, 0.1 / r, 0.32, f2: 2500 * r, vibHz: 40, vibDepth: 80);
            Tone(s, t + 0.1 / r, Sin, 2500 * r, 0.14 / r, 0.32, f2: 1500 * r, vibHz: 38, vibDepth: 80);
            Tone(s, t + 0.28 / r, Sin, 1800 * r, 0.1 / r, 0.3, f2: 2300 * r, vibHz: 40, vibDepth: 70);
            Tone(s, t + 0.26 / r, Saw, 1300 * r, 0.22 / r, 0.1, f2: 1000 * r, lp: 2600);
            return 0.58 / r;
        }

        static double WaveSfx(Synth s, double t, double r)
        {
            NBurst(s, t, 0.9 / r, 0.5, Bp, 300 * r, 1100 * r, 0.5, 0.7 / r);
            NBurst(s, t + 0.5 / r, 1.0 / r, 0.28, Lp, 800 * r, 250 * r, 1, 0.3 / r);
            return 1.9 / r;
        }

        static double Ink(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 420 * r, 0.22 / r, 0.55, f2: 130 * r);
            NBurst(s, t, 0.35 / r, 0.36, Lp, 1200 * r, 300 * r);
            Tone(s, t + 0.05 / r, Sin, 900 * r, 0.12 / r, 0.16, f2: 300 * r);
            return 0.5 / r;
        }

        static double Ghost(Synth s, double t, double r)
        {
            Tone(s, t, Sin, 500 * r, 0.85 / r, 0.3, f2: 260 * r, a: 0.12, vibHz: 6, vibDepth: 25);
            Tone(s, t, Sin, 508 * r, 0.85 / r, 0.24, f2: 262 * r, a: 0.12, vibHz: 6.6, vibDepth: 25);
            Tone(s, t, Tri, 250 * r, 0.85 / r, 0.14, f2: 130 * r, a: 0.12);
            NBurst(s, t, 0.7 / r, 0.08, Bp, 1200 * r, 0, 5, 0.25);
            return 1.05 / r;
        }

        static double Magnet(Synth s, double t, double r)
        {
            Tone(s, t, Saw, 160 * r, 0.45 / r, 0.22, f2: 520 * r, vibHz: 18, vibDepth: 40, lp: 1200);
            Tone(s, t, Sin, 320 * r, 0.45 / r, 0.26, f2: 1040 * r);
            Tone(s, t + 0.38 / r, Sin, 1760 * r, 0.25 / r, 0.28);
            return 0.72 / r;
        }
    }
}
