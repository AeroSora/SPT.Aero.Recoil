using System;

namespace Aero.Recoil.Shared
{
    /// The game moves recoil in 60 Hz steps; this draws it evenly between two steps, at most one step late.
    /// No game or Unity types. Zero is an ordinary value everywhere here.
    public static class StepBlendMath
    {
        /// 1 at the step, 0 one step length later; 0 without a step length.
        public static float Weight(double drawTime, double stepTime, double step)
        {
            if (step <= 0.0) return 0f;
            double share = (drawTime - stepTime) / step;
            return (float)(1.0 - Math.Min(1.0, Math.Max(0.0, share)));
        }
    }

    /// One axis of one recoil output. offset = value before the step minus value after it, drawn away over the step;
    /// carry = what a change between steps took out of the value, kept until the next step blends it out.
    public struct StepChannel
    {
        private float _before, _offset, _carry;

        public void BeginStep(float raw) { _before = raw + _carry; _carry = 0f; }

        public void EndStep(float raw) { _offset = _before - raw; }

        public void Removed(float amount) { _carry += amount; }

        public void Clear() { _offset = 0f; _carry = 0f; }

        public float Drawn(float raw, float weight) => raw + _offset * weight + _carry;
    }
}
