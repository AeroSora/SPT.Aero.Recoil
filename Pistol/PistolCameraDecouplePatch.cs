using Aero.Recoil.Shared;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;

namespace Aero.Recoil.Pistol
{
    /// Disables the game's camera follow (AddHandRecoilRotateToCamera) for the local player's pistol.
    ///
    /// AddHandRecoilRotateToCamera lerps the camera toward the hand rotation recoil of the weapon through two
    /// branches chosen by AutoFireOn, so the fire cadence flips the camera between two behaviours roughly 40%
    /// apart. Skipping the method for pistols avoids that. Rifles keep the game's behaviour.
    public class PistolCameraDecouplePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.AddHandRecoilRotateToCamera));

        [PatchPrefix]
        private static bool Prefix(ProceduralWeaponAnimation __instance)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return true;

            var weapon = __instance.Shootingg?._firearmController?.Weapon;
            if (weapon == null || !WeaponClassifier.IsPistol(weapon)) return true; // pistol only

            return false; // skip AddHandRecoilRotateToCamera (no camera-follow) for the local pistol
        }
    }
}
