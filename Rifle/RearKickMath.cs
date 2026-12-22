using System;

namespace Aero.Recoil.Rifle
{
    /// Rearward kick law for long guns. A shot's force is scaled by the gun's weight and then softened by how
    /// far back the gun is still travelling from earlier shots, relative to the travel one shot of that gun gives from rest.
    /// It repeats the game's own spring tick (RecoilProcessBase.CalculateRecoil): every tick does
    /// v = (v - current * returnSpeed) * damping and current += v. There is no cap and no travel bound.
    public static class RearKickMath
    {
        const int MaxTicks = 100000;

        /// Counts the times the tick loop gave up on non-finite input.
        public static int SafetyStops;

        /// Reference weight in kg at which the weight factor is 1.
        const float ReferenceKg = 3.6f;

        /// (3.6 / gunKg) ^ influence. A weight of 0 or NaN, or an influence of 0, gives 1.
        public static float WeightFactor(float gunKg, float influence)
        {
            if (!(gunKg > 0f) || float.IsInfinity(gunKg) || !(influence > 0f) || float.IsNaN(influence)) return 1f;
            return (float)Math.Pow(ReferenceKg / gunKg, influence);
        }

        /// How far back the gun goes from here, up to the first tick where it stops moving back. A gun that is
        /// not moving back returns its current position. Later swings after the spring reverses are not counted.
        public static float ImmediateExcursion(float current, float velocity, float returnSpeed, float damping)
        {
            if (velocity <= 0f) return current;
            if (float.IsNaN(current) || float.IsNaN(velocity) || float.IsInfinity(velocity) || float.IsInfinity(current)
                || float.IsNaN(returnSpeed) || float.IsNaN(damping) || damping >= 1f)
            {
                SafetyStops++;
                return current;
            }

            double c = current, v = velocity, r = returnSpeed, d = damping;
            if (r == 0.0) return (float)(c + v * d / (1.0 - d));

            double best = c;
            for (int i = 0; i < MaxTicks; i++)
            {
                v = (v - c * r) * d;
                if (v <= 0.0) return (float)best;
                c += v;
                if (c > best) best = c;
            }
            SafetyStops++;
            return (float)best;
        }

        /// Share of the force kept: 1 / (1 + r / ownTravel). 1 when nothing is left to travel, 0 when the gun has no travel of its own.
        public static float Hold(float remaining, float ownTravel)
        {
            if (!(ownTravel > 0f)) return 0f;
            if (!(remaining > 0f)) return 1f;
            return (float)(1.0 / (1.0 + (double)remaining / ownTravel));
        }
    }
}
