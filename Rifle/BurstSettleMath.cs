using System;

namespace Aero.Recoil.Rifle
{
    /// Full-auto settle maths. No Unity or game types.
    public static class BurstSettleMath
    {
        /// Time constant of the fall: the same number of shots at any fire rate; Muzzle return speed shortens it.
        public static float SettleTime(int stableShot, float fireRate, float convergence)
        {
            if (float.IsNaN(fireRate) || fireRate < 1f) fireRate = 1f;
            if (float.IsNaN(convergence) || convergence < 0.05f) convergence = 0.05f;
            float t = 0.95f * Math.Max(3, stableShot) * 60f / fireRate / convergence;
            return Math.Min(3f, Math.Max(0.05f, t));
        }

        /// One step: the game's damping on the speed, then the angle runs down at one constant rate.
        public static void Advance(ref float current, ref float velocity, float damping, float dt, float settle)
        {
            velocity *= damping;
            current += velocity;
            current *= (float)Math.Exp(-dt / settle);
        }
    }

    /// What is left of a burst after the trigger is released, for one axis. It fades on its own while the game's
    /// spring handles later single shots.
    public struct BurstRest
    {
        public float Angle, Speed;

        public void Take(ref float velocity)
        {
            velocity += Speed;
            Angle = Speed = 0f;
        }

        public void Release(ref float current, ref float velocity)
        {
            Angle = current; Speed = velocity;
            current = velocity = 0f;
        }

        public void Split(ref float current) => current -= Angle;

        public void Scale(float factor)
        {
            Angle *= factor; Speed *= factor;
        }

        public void Join(ref float current, float damping, float dt, float settle)
        {
            BurstSettleMath.Advance(ref Angle, ref Speed, damping, dt, settle);
            current += Angle;
        }
    }
}
