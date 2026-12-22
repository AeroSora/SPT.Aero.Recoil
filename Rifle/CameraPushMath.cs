using System;

namespace Aero.Recoil.Rifle
{
    /// Game-free maths for the camera push, so it can be checked outside the game.
    public static class CameraPushMath
    {
        /// 0 at or below start, 1 at or above full (or when full is not above start), linear between.
        public static float Strength(float total, float start, float full)
        {
            if (total <= start) return 0f;
            if (full <= start || total >= full) return 1f;
            return (total - start) / (full - start);
        }
    }

    /// The camera push offset in millimetres as a function of time only, so every frame rate gives the same push.
    public sealed class CameraPushMotion
    {
        bool _active;
        float _start, _from, _peak, _out, _recover;

        public void Shot(float now, float peak, float outSeconds, float recoverSeconds)
        {
            if (peak <= 0f) return;
            float current = At(now);
            _from = current;
            _peak = Math.Max(current, peak);
            _start = now;
            _out = Math.Max(0.0001f, outSeconds);
            _recover = Math.Max(0.0001f, recoverSeconds);
            _active = true;
        }

        public float At(float now)
        {
            if (!_active) return 0f;
            float t = now - _start;
            if (t < 0f) t = 0f;
            if (t <= _out)
            {
                float k = 1f - t / _out;
                return _from + (_peak - _from) * (1f - k * k);
            }
            float r = (t - _out) / _recover;
            if (r >= 1f) return 0f;
            float s = r * r * (3f - 2f * r);
            return _peak * (1f - s);
        }

        public void Reset() { _active = false; }
    }

    /// Remembers which weapon and mount state the camera push was added in, so it is only taken out in that state.
    public sealed class CameraPushOwner
    {
        object _root, _mode;
        bool _set;

        public void Set(object weaponRoot, object cameraMode) { _root = weaponRoot; _mode = cameraMode; _set = true; }
        public void Clear() { _root = null; _mode = null; _set = false; }
        public bool Matches(object weaponRoot, object cameraMode)
        {
            return _set && ReferenceEquals(_root, weaponRoot) && ReferenceEquals(_mode, cameraMode);
        }
    }
}
