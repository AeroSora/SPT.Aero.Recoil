using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT;
using EFT.Animations.NewRecoil;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// Final per-axis trim on the rifle recoil vector, applied at the per-shot stage after every other
    /// calculation (strengths, curves, per-class factors, dynamics). Scales only the weapon channels
    /// (hands position and hands rotation) and leaves the camera channel to CameraFactor (class factor,
    /// muzzle control and the native-climb replacement).
    ///
    /// The recoil vector is x = climb, y = sideways, z = rearward; the three trims are assembled into a
    /// scale vector and applied with one component-wise multiply. After that, for every long gun, the rearward
    /// push on the gun position channel is scaled by the gun's weight and softened by the travel still left from
    /// earlier shots (RearKickMath), so a heavy gun kicks back less and a burst builds up less. Rifle + local player only (pistols are
    /// handled by their own process patch, which gates on the opposite class so the two never overlap).
    public class RifleFinalKickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ShotEffector.RecoilShotVal),
                nameof(ShotEffector.RecoilShotVal.Process));

        [PatchPrefix]
        private static bool Prefix(ShotEffector.RecoilShotVal __instance, ref Vector3 rnd)
        {
            if (__instance.ProcessType == Target.CameraRotation) return true; // weapon channels only

            var scale = new Vector3(1f, RifleConfig.FinalKickX.Value, 1f);
            // For hands rotation y is the sideways part; the scale also carries muzzle control for the side.
            if (__instance.ProcessType == Target.HandsRotation) scale.y *= CompensationEngine.SideFactor;
            // The game routes rnd.z (rearward) to the gun position channel.
            bool rearward = __instance.ProcessType == Target.HandsPosition && __instance._from == 2;
            bool neutral = scale == Vector3.one; // identity, nothing to scale
            if (neutral && !rearward) return true;

            var eff = __instance._recoilShotEffectTarget as NewRecoilShotEffect;
            var fc = eff?._firearmController;
            if (fc == null) return true;
            var player = fc.GetComponent<Player>();
            if (player == null || !player.IsYourPlayer) return true;
            if (WeaponClassifier.IsPistol(fc.Weapon)) return true;

            if (!neutral) rnd = Vector3.Scale(rnd, scale);

            if (rearward) HoldRearward(__instance, eff, fc.Weapon, ref rnd);
            return true;
        }

        static int _safetyStopsLogged;

        static void HoldRearward(ShotEffector.RecoilShotVal shot, NewRecoilShotEffect eff, Weapon weapon, ref Vector3 rnd)
        {
            var spring = eff.HandPositionRecoil;
            if (spring == null || weapon == null) return;
            int k = shot._component;
            float force = rnd[shot._from] * shot.IntensityMultiplicator;
            if (force == 0f) return;
            float sign = force > 0f ? 1f : -1f;
            float current = spring.Current[k];
            if (spring.UseOffset) current -= spring.Offset[k];
            float velocity = spring.Velocity[k] + spring.ForceAccumulatorLimitless[k] * spring.Intensity;

            float kg = weapon.TotalWeight;
            float w = RearKickMath.WeightFactor(kg, RifleConfig.GunWeightInfluence.Value);
            float own = RearKickMath.ImmediateExcursion(0f, System.Math.Abs(force) * w * spring.Intensity,
                                                        spring.ReturnSpeed, spring.Damping);
            float left = System.Math.Max(0f, RearKickMath.ImmediateExcursion(current * sign, velocity * sign,
                                                                              spring.ReturnSpeed, spring.Damping));
            float h = RearKickMath.Hold(left, own);
            rnd[shot._from] *= w * h;

            if (RecoilConfig.ShakeDiagnostics.Value)
                Plugin.Log?.LogInfo($"[RearKick] kg={kg:F2} W={w:F3} T={own * 1000f:F1} mm r={left * 1000f:F1} mm H={h:F3}");
            if (RearKickMath.SafetyStops != _safetyStopsLogged)
            {
                _safetyStopsLogged = RearKickMath.SafetyStops;
                Plugin.Log?.LogWarning($"[RearKick] the spring tick was stopped on unusable input ({_safetyStopsLogged} times)");
            }
        }
    }
}
