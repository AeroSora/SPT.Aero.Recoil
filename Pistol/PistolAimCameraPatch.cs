using Aero.Recoil.Shared;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Pistol
{
    /// Records the backward kick that ApplyPosition adds to the weapon root for the local player's pistol.
    /// It is recorded here and not read later, because MuzzleControlReturnPatch changes the spring
    /// between ApplyPosition and the camera step.
    public class PistolKickRecordPatch : ModulePatch
    {
        internal static Vector3 Kick;

        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.ApplyPosition));

        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return; // another player's gun must not overwrite it

            var weapon = __instance.Shootingg?._firearmController?.Weapon;
            var eff = __instance.Shootingg?.CurrentRecoilEffect;
            if (weapon == null || eff == null || !WeaponClassifier.IsPistol(weapon))
            {
                Kick = Vector3.zero;
                return;
            }

            // Same terms ApplyPosition adds to WeaponRootAnim.localPosition besides the hands position.
            Kick = eff.GetHandPositionRecoil() + eff.WeaponRecoilEffect.GetPositionRecoil();
        }
    }

    /// While aiming, the camera target follows the aim depth of WeaponRootAnim, which carries the backward kick,
    /// so the view trails the gun after every shot. This removes that depth from the target.
    /// Depth only: x and y follow the sight slowly and move under 2 mm.
    public class PistolAimCameraPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.CalculateCameraPosition));

        // Default priority, so a Priority.Last postfix from another mod still runs after this one.
        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance)
        {
            if (!__instance.IsAiming) return;
            // Blindfire and mounted states do not use the kick-following target.
            if (!Mathf.Approximately(__instance.BlindfireBlender.Value, 0f)) return;
            if (__instance.ScopeAimTransforms.Count <= 0) return;
            if (__instance.IsMountedState) return;

            var weapon = __instance.Shootingg?._firearmController?.Weapon;
            if (weapon == null || !WeaponClassifier.IsPistol(weapon)) return;
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;

            var hands = __instance.HandsContainer;
            if (hands == null || hands.WeaponRootAnim == null || hands.WeaponRootAnim.parent == null) return;
            if (hands.WeaponRoot == null || hands.WeaponRoot.parent == null) return;
            // The target only follows the kick when the aim point is under the animated root.
            if (__instance.AimPointParent != hands.WeaponRootAnim) return;

            Vector3 world = hands.WeaponRootAnim.parent.TransformVector(PistolKickRecordPatch.Kick);
            __instance._vCameraTarget.z -= (Quaternion.Inverse(hands.WeaponRoot.parent.rotation) * world).z;
        }
    }
}
