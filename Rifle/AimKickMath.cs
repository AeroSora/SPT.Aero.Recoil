using System;

namespace Aero.Recoil.Rifle
{
    /// Pure maths for the aim kick: how large a shot's up and side kick are, how the kick builds up over a
    /// burst, and how muzzle control fades over sustained fire. No game types, so it can be checked offline.
    public static class AimKickMath
    {
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// Up kick scale of a weapon relative to a standard M4 (recoil up 119, back 342, attachments -29 %),
        /// which scales to 1.2. Blends the two recoil stats by the blend percent and
        /// follows the attachment sum. Not limited above.
        public static float UpScale(float up, float back, float backSharePercent, float modsFactor)
        {
            float share = backSharePercent / 100f;
            float mods = Math.Max(0f, 1f + modsFactor);
            return 1.2f * Lerp(up, back, share) * mods / (Lerp(119f, 342f, share) * 0.71f);
        }

        /// Side kick scale: the weapon's back recoil stat with attachments, relative to a standard M4.
        public static float SideScale(float back, float modsFactor)
        {
            return back * Math.Max(0f, 1f + modsFactor) / (342f * 0.71f);
        }

        /// Strength of the kick on a shot of a burst: firstShot on shot 1, rising linearly to 1 on shotsToFull,
        /// then 1. Always 1 when shotsToFull is 1.
        public static float BuildUp(int shot, float firstShot, int shotsToFull)
        {
            if (shotsToFull <= 1 || shot >= shotsToFull) return 1f;
            if (shot <= 1) return firstShot;
            return Lerp(firstShot, 1f, (shot - 1f) / (shotsToFull - 1f));
        }

        /// Muzzle control multiplier for a gun's kick: 1.2 is the up scale of a standard M4. Harder kickers get
        /// less control, lighter ones more. Clamped to 0.25..1.5; influence 0 gives 1.
        public static float ControlByKick(float upScale, float influence)
        {
            float ratio = 1.2f / Math.Max(0.1f, upScale);
            float v = (float)Math.Pow(ratio, influence);
            return Math.Min(1.5f, Math.Max(0.25f, v));
        }

        /// Recoil rise kept while control holds the gun: peak reduced by strength (1 or more removes it all).
        public static float HeldRise(float peak, float strength)
        {
            return peak * (1f - Math.Min(1f, strength));
        }

        /// Muzzle control strength on a shot of a burst: 1 on shot 1 and below, falling linearly to sustained at
        /// shotsToSustained, then sustained.
        public static float ControlStrength(int shot, float sustained, int shotsToSustained)
        {
            if (shot <= 1) return 1f;
            if (shotsToSustained <= 1 || shot >= shotsToSustained) return sustained;
            return Lerp(1f, sustained, (shot - 1f) / (shotsToSustained - 1f));
        }
    }

    /// Tracks the current burst (shots less than PauseSeconds apart) and the side direction of its kick.
    public sealed class AimKickBurst
    {
        public const float PauseSeconds = 0.3f;

        float _lastShotAt;
        float _direction = 1f;

        /// Shot number within the burst, 0 before the first shot. Keeps its value after the last shot.
        public int Shot { get; private set; }

        /// Registers a shot at the given time and returns its number in the burst.
        public int NextShot(float now)
        {
            if (Shot == 0 || now - _lastShotAt > PauseSeconds) Shot = 1;
            else Shot++;
            _lastShotAt = now;
            return Shot;
        }

        /// Signed side kick in -1..1 for the current shot. Shot 1 picks left or right evenly; later shots keep
        /// the direction with chance 0.65. The size is 0.4 to 1.
        public float Side(float directionRoll, float sizeRoll)
        {
            if (Shot <= 1) _direction = directionRoll < 0.5f ? -1f : 1f;
            else if (directionRoll >= 0.65f) _direction = -_direction;
            return _direction * (0.4f + 0.6f * sizeRoll);
        }

        public void Reset() { Shot = 0; }
    }
}
