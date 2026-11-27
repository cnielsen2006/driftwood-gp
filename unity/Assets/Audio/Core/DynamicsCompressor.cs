// Driftwood GP audio - WebAudio DynamicsCompressorNode, ported from Chrome's DynamicsCompressorKernel so the master chain
// (comp -> limiter) reacts to transients, makeup gain and release exactly like the web version: soft-knee static curve,
// "(1/full-scale gain)^0.6" makeup, 6 ms lookahead on the un-delayed detector, sample-rate attack, adaptive release polynomial,
// sin() gain warp. Stereo linked, in place on separate L/R buffers, no allocation after construction.
using System;

namespace DriftwoodGP.Audio
{
    public sealed class DynamicsCompressor
    {
        const int Division = 32;
        const double ReleaseZone1 = 0.09, ReleaseZone2 = 0.16, ReleaseZone3 = 0.42, ReleaseZone4 = 0.98;
        const double SpacingDb = 5.0;

        readonly double sr;
        readonly double linThr, kneeThr, kneeThrDb, k, yKneeDb, slope;
        readonly double attackFrames, releaseFrames, satReleaseFrames;
        readonly double masterGain;
        readonly float[] dl, dr;
        readonly int mask;
        int wp, rp;

        double detectorAverage = 1.0, compressorGain = 1.0, maxAttackDiffDb = -1.0;
        double envelopeRate = 1.0, scaledDesiredGain = 1.0;
        int divPos;                   // position inside the current 32-frame division (persisted across calls)
        double warpedGain = 1.0, lastWarpSource = 1.0;
        readonly double satReleaseRateMin;
        readonly double relY1, relD1, relD2, relD3;

        public double MakeupGain => masterGain;

        public DynamicsCompressor(int sampleRate, double thresholdDb, double kneeDb, double ratio, double attackSec, double releaseSec, double preDelaySec = 0.006)
        {
            sr = sampleRate;
            linThr = Dsp.DbToLin(thresholdDb);
            kneeThrDb = thresholdDb + kneeDb;
            kneeThr = Dsp.DbToLin(kneeThrDb);
            slope = 1.0 / ratio;
            k = KAtSlope(slope, linThr, kneeThrDb);
            yKneeDb = Dsp.LinToDb(KneeCurve(kneeThr, linThr, k));
            masterGain = Math.Pow(1.0 / Saturate(1.0), 0.6);
            attackFrames = Math.Max(0.001, attackSec) * sr;
            releaseFrames = releaseSec * sr;
            satReleaseFrames = 0.0025 * sr;
            satReleaseRateMin = Dsp.DbToLin(2.0 / satReleaseFrames) - 1.0;
            double y1 = releaseFrames * ReleaseZone1, y2 = releaseFrames * ReleaseZone2, y3 = releaseFrames * ReleaseZone3, y4 = releaseFrames * ReleaseZone4;
            relY1 = y1; relD1 = y2 - y1; relD2 = y3 - 2 * y2 + y1; relD3 = y4 - 3 * y3 + 3 * y2 - y1;   // Newton forward differences of the cubic through the four zones
            int size = 1; int want = Math.Max(2, (int)Math.Round(preDelaySec * sampleRate));
            while (size < want + 1) size <<= 1;
            dl = new float[size]; dr = new float[size]; mask = size - 1;
            rp = 0; wp = want;
        }

        static double KneeCurve(double x, double linThr, double k) => x < linThr ? x : linThr + (1.0 - Math.Exp(-k * (x - linThr))) / k;

        static double SlopeAt(double x, double linThr, double k)
        {
            if (x < linThr) return 1.0;
            double x2 = x * 1.001;
            double xDb = Dsp.LinToDb(x), x2Db = Dsp.LinToDb(x2);
            double yDb = Dsp.LinToDb(KneeCurve(x, linThr, k)), y2Db = Dsp.LinToDb(KneeCurve(x2, linThr, k));
            return (y2Db - yDb) / (x2Db - xDb);
        }

        static double KAtSlope(double desired, double linThr, double kneeThrDb)
        {
            double x = Dsp.DbToLin(kneeThrDb), minK = 0.1, maxK = 10000.0, kk = 5.0;
            for (int i = 0; i < 15; i++)
            {
                if (SlopeAt(x, linThr, kk) < desired) maxK = kk; else minK = kk;
                kk = Math.Sqrt(minK * maxK);
            }
            return kk;
        }

        double Saturate(double x)
        {
            if (x < kneeThr) return KneeCurve(x, linThr, k);
            double yDb = yKneeDb + slope * (Dsp.LinToDb(x) - kneeThrDb);
            return Dsp.DbToLin(yDb);
        }

        public void Reset()
        {
            Array.Clear(dl, 0, dl.Length); Array.Clear(dr, 0, dr.Length);
            detectorAverage = 1.0; compressorGain = 1.0; maxAttackDiffDb = -1.0; envelopeRate = 1.0; scaledDesiredGain = 1.0; divPos = 0;
            warpedGain = 1.0; lastWarpSource = 1.0;
        }

        void BeginDivision()
        {
            double desiredGain = detectorAverage;
            scaledDesiredGain = Math.Asin(desiredGain) / (0.5 * Math.PI);
            bool releasing = scaledDesiredGain > compressorGain;
            double diffDb = Dsp.LinToDb(compressorGain / scaledDesiredGain);
            if (releasing)
            {
                maxAttackDiffDb = -1.0;
                if (double.IsNaN(diffDb) || double.IsInfinity(diffDb)) diffDb = -1.0;
                double x = diffDb;
                if (x < -12.0) x = -12.0;
                if (x > 0.0) x = 0.0;
                x = 0.25 * (x + 12.0);
                double rel = relY1 + x * relD1 + x * (x - 1.0) * 0.5 * relD2 + x * (x - 1.0) * (x - 2.0) / 6.0 * relD3;
                double dbPerFrame = SpacingDb / rel;
                envelopeRate = Dsp.DbToLin(dbPerFrame);
            }
            else
            {
                if (double.IsNaN(diffDb) || double.IsInfinity(diffDb)) diffDb = 1.0;
                if (maxAttackDiffDb < 0 || maxAttackDiffDb < diffDb) maxAttackDiffDb = diffDb;
                double effAtten = Math.Max(0.5, maxAttackDiffDb);
                double x = 0.25 / effAtten;
                envelopeRate = 1.0 - Math.Pow(x, 1.0 / attackFrames);
            }
        }

        public void Process(float[] L, float[] R, int off, int n)
        {
            for (int i = 0; i < n; i++)
            {
                if (divPos == 0) BeginDivision();
                int idx = off + i;
                float inL = L[idx], inR = R[idx];
                dl[wp] = inL; dr[wp] = inR;
                float a = inL < 0 ? -inL : inL, b = inR < 0 ? -inR : inR;
                double absIn = a > b ? a : b;

                double attenuation = 1.0, satRate;
                if (absIn > 0.0001 && absIn >= linThr)
                {
                    double shaped = Saturate(absIn);
                    attenuation = shaped / absIn;
                    double attenuationDb = -Dsp.LinToDb(attenuation);
                    if (attenuationDb < 2.0) attenuationDb = 2.0;
                    satRate = Dsp.DbToLin(attenuationDb / satReleaseFrames) - 1.0;
                }
                else satRate = satReleaseRateMin;
                bool isRelease = attenuation > detectorAverage;
                double rate = isRelease ? satRate : 1.0;
                detectorAverage += (attenuation - detectorAverage) * rate;
                if (detectorAverage > 1.0) detectorAverage = 1.0;

                if (envelopeRate < 1.0) compressorGain += (scaledDesiredGain - compressorGain) * envelopeRate;
                else { compressorGain *= envelopeRate; if (compressorGain > 1.0) compressorGain = 1.0; }

                if (compressorGain != lastWarpSource) { lastWarpSource = compressorGain; warpedGain = Math.Sin(0.5 * Math.PI * compressorGain); }
                float g = (float)(masterGain * warpedGain);
                L[idx] = dl[rp] * g; R[idx] = dr[rp] * g;
                wp = (wp + 1) & mask; rp = (rp + 1) & mask;
                if (++divPos == Division) divPos = 0;
            }
        }
    }
}
