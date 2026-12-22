using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Decouple
{
    /// Optional camera follow of the weapon's recoil climb (the opposite of decoupling). Rotates the camera by
    /// Euler(GetHandRotationRecoil() × strength), the same recoil vector the weapon uses for its visual climb,
    /// so the view tracks the muzzle. Strength 0 leaves the camera fully decoupled.
    public class CameraCouplePatch : ModulePatch
    {
        // The game shrinks the weapon's visual recoil rotation by the aim FOV compensation
        // (atan(tan(x) × _compensatoryScale)). The follow must mirror that shrink, or it rotates the camera
        // by the raw vector and over-rotates past the gun at high strengths.
        static readonly AccessTools.FieldRef<ProceduralWeaponAnimation, float> _compScaleRef =
            AccessTools.FieldRefAccess<ProceduralWeaponAnimation, float>("_compensatoryScale");

        static float _engage; // 0..1 engagement, ramps in and out so a burst start does not snap

        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation),
                nameof(ProceduralWeaponAnimation.LerpCamera));

        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;

            var shot = __instance.Shootingg;
            var weapon = shot?._firearmController?.Weapon;
            if (weapon == null) return;

            float strength = RecoilConfig.CameraCoupleStrength.Value;
            if (strength <= 0f) return;

            var eff = shot.CurrentRecoilEffect;
            if (eff == null) return;

            Vector3 climb = eff.GetHandRotationRecoil(); // the gun's live rotation recoil (peaks while firing)

            // Snap prevention: ramp the couple in when recoil goes live instead of applying the first
            // kick's full offset in one frame; ramp out smoothly when the spring settles.
            bool live = climb.sqrMagnitude > 4e-4f; // ~0.02 deg
            _engage = Mathf.MoveTowards(_engage, live ? 1f : 0f, Time.deltaTime / RecoilConfig.CameraCoupleEaseIn);
            if (_engage <= 0.001f || climb == Vector3.zero) return;
            climb *= _engage;

            // Mirror the game's FOV compensation of the visual recoil (x and z only) so the follow tracks the
            // rotation the gun shows. At strength 1 the camera then matches the visual climb.
            float cs = _compScaleRef(__instance);
            if (cs < 1f && __instance.ShotNeedsFovAdjustments)
            {
                climb.x = Mathf.Atan(Mathf.Tan(climb.x * Mathf.Deg2Rad) * cs) * Mathf.Rad2Deg;
                climb.z = Mathf.Atan(Mathf.Tan(climb.z * Mathf.Deg2Rad) * cs) * Mathf.Rad2Deg;
            }

            // Compose as a local rotation so the follow direction matches the game's own camera handling.
            __instance.HandsContainer.CameraTransform.localRotation *= Quaternion.Euler(climb * strength);
        }
    }
}
