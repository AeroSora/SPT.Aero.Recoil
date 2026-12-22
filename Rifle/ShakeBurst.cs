using System;

namespace Aero.Recoil.Rifle
{
    /// Keeps the camera shake of the last shots of a burst close to what the burst already had, and brings the
    /// head back over a longer time once the burst's own shake has ended. Plain floats only.
    public sealed class ShakeBurst
    {
        // Same pause as AimKickBurst.PauseSeconds (Rifle/AimKickMath.cs): a shot sooner than this after the last is in a burst.
        const float PauseSeconds = 0.3f;
        // Number of shot peaks the running mean covers.
        const int MeanShots = 4;
        // The return starts once the time since the shot passes this multiple of the longest gap in the burst.
        const float GapMargin = 1.1f;
        // The return takes this multiple of the recovery time.
        const float ReturnFactor = 2f;

        int _count;
        float _mean, _longest, _peak, _limit, _interval, _previous, _start;
        bool _burst, _returning;
        float _sx, _sy, _sz;

        /// Called on each shot with the gap since the previous one and the fire rate in rounds per minute (0 = no limit).
        public void Shot(float gap, float fireRate)
        {
            _burst = gap < PauseSeconds;
            if (!_burst) { _count = 0; _mean = 0f; _longest = 0f; }
            else
            {
                _count++;
                _mean += (_peak - _mean) / Math.Min(_count, MeanShots);
                _longest = Math.Max(_longest, gap);
            }
            _peak = 0f;
            _limit = 0f;
            _returning = false;
            _interval = fireRate > 0f ? 60f / fireRate : 0f;
        }

        /// Called every frame with the offset about to be stored; t is the time since the shot, dropEnd the end of the drop.
        public void Step(ref float x, ref float y, ref float z, float t, float dt, float dropEnd, float recover)
        {
            float size = (float)Math.Sqrt(x * x + y * y + z * z);
            if (_burst && _interval > 0f && t > _interval + dt)
            {
                if (_limit == 0f) _limit = Math.Max(_mean, _previous);
                float limit = _limit;
                if (size > limit) { float k = limit / size; x *= k; y *= k; z *= k; }
                if (!_returning && t > _longest * GapMargin && (size >= limit || t >= dropEnd))
                {
                    _returning = true;
                    _sx = x; _sy = y; _sz = z; _start = t;
                }
            }
            if (_returning)
            {
                float span = ReturnFactor * recover;
                float w = Math.Max(0f, 1f - (t - _start) / span);
                float f = w * w;
                x = _sx * f; y = _sy * f; z = _sz * f;
            }
            float put = (float)Math.Sqrt(x * x + y * y + z * z);
            _peak = Math.Max(_peak, put);
            _previous = put;
        }
    }
}
