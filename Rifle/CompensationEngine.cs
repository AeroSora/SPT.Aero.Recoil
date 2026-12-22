using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT;
using EFT.Animations.NewRecoil;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// Control authority: pulling the mouse down against the climb while firing reduces the recoil of
    /// subsequent shots. The downward-pull rate is measured in degrees (from LookInput) and smoothed into a
    /// 0..1 authority level that the rest of the mod reads.
    ///
    /// Rather than routing recoil through the aim channel and letting the player cancel it directly, the
    /// compensation is detected and rewarded as an explicit, tunable reduction, so the recoil architecture
    /// stays independent of the look input. Authority only accrues while recoil is unresolved, so ordinary
    /// looking-down between fights never banks a reward; the smoothed level decays once the pull or the burst
    /// stops.
    public static class CompensationEngine
    {
        /// 0..1: how hard the player is currently compensating (smoothed).
        public static float Level { get; private set; }

        static float _smoothedRate;   // deg/sec downward, exponentially smoothed

        public static void Tick(Player player, NewRecoilShotEffect eff)
        {
            if (!RifleConfig.CompEnable.Value || player?.MovementContext == null)
            {
                Level = 0f; _smoothedRate = 0f;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Same "is there recoil to control" gate the diversion uses (LookInput.HasUnresolvedRecoil), so
            // authority and diversion engage together, including on the first shot, whose spring has not
            // integrated yet (that method opens a short post-shot window to cover exactly that lag).
            bool recoilLive = LookInput.HasUnresolvedRecoil(player);

            // Authority comes from LookInput, not from a MovementContext.Rotation delta. Aim climb and its
            // auto-recovery both write that rotation, and recovery moves the view down, so reading the delta
            // would score the recovery as the player compensating (a feedback loop that would hold the
            // reward on with no input at all). LookInput samples the look rotation once per frame, subtracts
            // what the mod wrote and measures the pull before diversion, in degrees, so authority is identical at any
            // mouse sensitivity.
            float downRate = recoilLive ? LookInput.DownRate : 0f;

            // Exponential smoothing: builds while pulling, decays once the pull/burst stops. Response
            // sets the time constant (higher = snappier build and faster fade).
            float alpha = 1f - Mathf.Exp(-dt * RifleConfig.CompResponse);
            _smoothedRate = Mathf.Lerp(_smoothedRate, downRate, alpha);

            Level = Mathf.Clamp01(_smoothedRate / Mathf.Max(0.1f, RifleConfig.CompFullPullSpeed.Value));
        }

        /// Control authority after the sustained-fire fade: full on the first shot of a burst, falling to the
        /// sustained strength over the burst, then scaled by the gun's kick (RifleEngine.KickControl). Range 0 to
        /// 1.5. Muzzle control effects read this; the head shake reads Level.
        public static float FadedLevel => Level * RifleEngine.KickControl * AimKickMath.ControlStrength(AimClimb.Burst.Shot,
            RifleConfig.CompSustainedStrength.Value, RifleConfig.CompShotsToSustained.Value);

        /// Multipliers consumed by RifleEngine.Apply each frame (1.0 = no reduction).
        public static float VerticalFactor => Mathf.Max(0.1f, 1f - RifleConfig.CompVerticalReduction.Value * FadedLevel);
        /// Multiplier on the sideways kick: 1 without a pull, down to 1 - Sideways kick reduction at full control.
        public static float SideFactor => Mathf.Max(0.1f, 1f - RifleConfig.CompSideReduction.Value * FadedLevel);
        public static float CameraFactor   => 1f - RifleConfig.CompCameraReduction.Value * Level;
    }
}
