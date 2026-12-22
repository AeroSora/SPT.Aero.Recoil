using System;

namespace Aero.Recoil.Pistol
{
    /// Spring limits for the pistol engine, with no game types so it can be checked outside the game.
    /// The damping is calculated from the spring step that is really used, so both springs stay on one side
    /// of rest: the characteristic roots are real and not negative for these dampings.
    public static class PistolSpringMath
    {
        /// The muzzle spring step (ReturnSpeed times its curve), limited to 0..0.9.
        public static float MuzzleStep(float k)
        {
            if (!(k > 0f)) return 0f;
            return k > 0.9f ? 0.9f : k;
        }

        /// Muzzle damping for a used step: min(0.8, (1 - sqrt step)^2).
        public static float MuzzleDamping(float step)
        {
            float s = step > 0f ? step : 0f;
            float r = 1f - (float)Math.Sqrt(s);
            return Math.Min(0.8f, r * r);
        }

        /// Backward damping for a used step: min(0.8, 1 / (1 + sqrt step)^2). No upper limit on the step.
        public static float BackDamping(float step)
        {
            float s = step > 0f ? step : 0f;
            float r = 1f + (float)Math.Sqrt(s);
            return Math.Min(0.8f, 1f / (r * r));
        }
    }
}
