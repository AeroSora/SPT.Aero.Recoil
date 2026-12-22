using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;

namespace Aero.Recoil.Decouple
{
    /// Postfix on ProceduralWeaponAnimation.OnAimOrPoseChanged.
    ///
    /// The game sets CrankRecoil in InitWeaponData, and OnAimOrPoseChanged does not run every frame. The flag is
    /// therefore set again here after each aim or pose change.
    ///
    /// When Steady gun in the view is on, CrankRecoil is forced true for the local player, which locks the
    /// aim plane to the non-recoiling weapon root so the viewmodel does not lurch on each shot.
    /// Off leaves the game's default. This affects only the viewmodel/aim-plane, not the camera-vs-recoil
    /// relationship (that is CameraFactor: class factor, muzzle control and the native-climb replacement).
    public class CrankRecoilPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.OnAimOrPoseChanged));

        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance)
        {
            if (!RecoilConfig.StabilizeViewmodel.Value) return;
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;

            // Rifle-only: forcing crank on a pistol snaps its aim-plane into a twitch, so pistols are left
            // on the game's default.
            var weapon = __instance.Shootingg?._firearmController?.Weapon;
            if (weapon == null || WeaponClassifier.IsPistol(weapon)) return;

            __instance.CrankRecoil = true;
        }
    }
}
