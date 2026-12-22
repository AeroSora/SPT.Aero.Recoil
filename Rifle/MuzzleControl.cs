using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// Muzzle control: gun movement reduction and gun return speed.
    ///
    /// One authority (0..1, how hard the player is currently pulling down against the climb) drives five
    /// separate, independently tunable effects. The first four read `CompensationEngine.FadedLevel`, which
    /// weakens over a sustained burst; the head shake reads the unfaded level:
    ///   - Upward kick reduction: softens subsequent shot forces (RifleEngine, via VerticalFactor).
    ///   - Sideways kick reduction: softens the sideways part of the gun kick and of the aim kick (via SideFactor).
    ///   - Gun movement reduction: damps the visible recoil animation (here).
    ///   - Gun return speed: drives the weapon back to its rest pose (here).
    ///   - Head shake reduction: steadies the view (CameraShake; the camera kick of the game follows it via CameraFactor).
    ///
    /// Gun movement reduction and gun return speed are deliberately distinct rather than one setting:
    ///   - Gun movement reduction is a multiplier on what gets rendered this frame. It calms the animation
    ///     without touching the underlying spring, so releasing the mouse restores the full kick at once with
    ///     no stored state.
    ///   - Gun return speed bleeds the accumulated state of the spring toward rest. It removes the drift a long
    ///     burst builds up (the gun creeping upward relative to the view when the camera is decoupled). It is
    ///     persistent, so the gun stays where the player put it instead of springing back once the pull eases.
    /// Together, holding the muzzle down stops the thrashing and walks the gun back to where it started.
    ///
    /// Not limited to aiming: muzzle control works from the hip as it does aimed.
    /// Local player only (rifles and pistols). Neutral when the authority is 0 (not pulling down) or the settings are 0.
    public static class MuzzleControl
    {
        /// Gun movement reduction strength for this frame (0 = untouched, towards 1 = animation fully damped).
        public static float AnimationDamp =>
            RifleConfig.CompEnable.Value
                ? RifleConfig.CompViewmodelReduction.Value * CompensationEngine.FadedLevel
                : 0f;

        /// Gun return rate for this frame, in units/sec of state bled toward rest.
        public static float ReturnRate =>
            RifleConfig.CompEnable.Value
                ? RifleConfig.CompReturnSpeed.Value * CompensationEngine.FadedLevel
                : 0f;
    }

    /// Gun movement reduction: damps the visible recoil animation while the player holds the muzzle down.
    ///
    /// Postfix on `GetHandRotationRecoil`, which is what `ApplyComplexRotation` consumes to rotate the
    /// viewmodel. Scaling the returned value (not the stored `Current`) keeps this purely presentational:
    /// no state is altered, so easing off the mouse restores the full animation on the very next frame.
    ///
    /// Capped at 0.95 so the result never reaches exactly zero. `CompensationEngine` reads the raw
    /// `HandRotationRecoil.Current` for its "is recoil live" gate (not this getter), but a hard zero here
    /// would still blank the viewmodel and read as a freeze rather than as control.
    public class MuzzleControlAnimationPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(NewRecoilShotEffect),
                nameof(NewRecoilShotEffect.GetHandRotationRecoil));

        [PatchPostfix]
        private static void Postfix(NewRecoilShotEffect __instance, ref Vector3 __result)
        {
            float damp = MuzzleControl.AnimationDamp;
            if (damp <= 0f) return;

            var fc = __instance._firearmController;
            if (fc == null) return;
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;   // local only

            __result *= 1f - Mathf.Min(damp, 0.95f);
        }
    }

    /// Gun return speed: walks the weapon back to its rest pose while the player holds the muzzle down.
    ///
    /// Prefix on `ApplyComplexRotation`: the game integrates the recoil springs earlier in the visual frame
    /// (ProcessEffectors) and consumes them here, so bleeding the state at this point applies the same frame
    /// with no lag, and persists into the next frame's integration.
    ///
    /// Bleeds both channels toward rest:
    ///   - HandRotationRecoil: the angular drift (barrel creeping up relative to the camera);
    ///   - HandPositionRecoil: the translational drift (gun shoved back into the shoulder over a burst).
    /// Velocity is bled alongside Current, or the spring would simply re-expand the offset next frame.
    ///
    /// MoveTowards only: monotonic removal toward rest. It never adds an impulse and cannot overshoot its
    /// target, so it can only cancel recoil, never create it.
    public class MuzzleControlReturnPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation),
                nameof(ProceduralWeaponAnimation.ApplyComplexRotation));

        // Largest hand rotation magnitude of the running burst; the held rise is a share of it.
        static float _peak;
        static float _lastShotTime = -99f;
        static NewRecoilShotEffect _lastEff;

        [PatchPrefix]
        private static void Prefix(ProceduralWeaponAnimation __instance)
        {
            var eff = __instance.Shootingg?.NewShotRecoil;
            var fc = eff?._firearmController;
            if (fc == null) return;
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;   // local only

            // Track the peak before any bleeding this frame.
            var hr = eff.HandRotationRecoil;
            int shot = AimClimb.Burst.Shot;
            bool newShot = LookInput.LastShotTime != _lastShotTime;
            if (!ReferenceEquals(eff, _lastEff) || (newShot && shot <= 1))
                _peak = 0f;
            _lastEff = eff;
            _lastShotTime = LookInput.LastShotTime;
            if (hr != null) _peak = Mathf.Max(_peak, hr.Current.magnitude);

            float rate = MuzzleControl.ReturnRate;
            if (rate <= 0f) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float step = rate * dt;

            if (hr != null)
            {
                float target = AimKickMath.HeldRise(_peak, RifleEngine.KickControl);
                var cur = hr.Current;
                if (cur.magnitude > target)
                {
                    hr.Current  = Vector3.MoveTowards(cur, cur.normalized * target, step);
                    hr.Velocity = Vector3.MoveTowards(hr.Velocity, Vector3.zero, step);
                }
            }

            var hp = eff.HandPositionRecoil;
            if (hp != null)
            {
                // Position units are metres, not degrees, so the rate is scaled down. One setting then drives
                // both channels instead of the translation snapping home far ahead of the rotation.
                float pStep = step * 0.01f;
                hp.Current  = Vector3.MoveTowards(hp.Current,  Vector3.zero, pStep);
                hp.Velocity = Vector3.MoveTowards(hp.Velocity, Vector3.zero, pStep);
            }
        }
    }
}
