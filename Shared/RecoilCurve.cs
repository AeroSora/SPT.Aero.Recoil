using UnityEngine;

namespace Aero.Recoil.Shared
{
    /// Parametric per-channel curve: maps a weapon's base recoil stat (input axis) to an output
    /// multiplier, so heavier-recoil weapons can be scaled differently from light ones.
    ///
    ///   t    = clamp01( (magnitude - InputStart) / (InputEnd - InputStart) )
    ///   mult = Lerp( OutputAtStart, OutputAtEnd, t )
    public sealed class RecoilCurve
    {
        readonly float _inputStart, _inputEnd, _outputAtStart, _outputAtEnd;

        public RecoilCurve(float inputStart, float inputEnd, float outputAtStart, float outputAtEnd)
        {
            _inputStart = inputStart; _inputEnd = inputEnd;
            _outputAtStart = outputAtStart; _outputAtEnd = outputAtEnd;
        }

        public float Eval(float magnitude)
        {
            float denom = _inputEnd - _inputStart;
            float t = Mathf.Abs(denom) < 1e-6f
                ? (magnitude >= _inputEnd ? 1f : 0f)
                : Mathf.Clamp01((magnitude - _inputStart) / denom);

            return Mathf.LerpUnclamped(_outputAtStart, _outputAtEnd, t);
        }
    }
}
