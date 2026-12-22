using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;

namespace Aero.Recoil.Pistol
{
    /// Scales the pistol's animation-curve "visual recoil", the post-shot left/right weapon wobble that the
    /// per-shot recoil vector never touches, so no other slider affects it. EFT builds a fresh WeaponRecoil
    /// with fresh curve parameters whenever a weapon is set up in ProceduralWeaponAnimation.InitWeaponData,
    /// so the trim is applied by postfixing that method: the curve's value multipliers set the bounce
    /// magnitude and its time multiplier sets how fast it settles.
    ///
    /// Applies only when the animation belongs to the local player and its own weapon is a pistol, so
    /// other players' and AI weapons are left untouched.
    public class PistolWeaponRecoilPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.InitWeaponData));

        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;
            var weapon = __instance.Shootingg?._firearmController?.Weapon;
            if (weapon == null || !WeaponClassifier.IsPistol(weapon)) return;
            var values = __instance.Shootingg.NewShotRecoil?.WeaponRecoil?.Values;
            if (values == null) return;

            float bounceMag  = PistolConfig.VisualBounce.Value;
            float settleRate = PistolConfig.VisualBounceSpeed;
            if (bounceMag == 1f && settleRate == 1f) return; // identity, nothing to change

            foreach (var value in values)
            {
                var process = value?.Process;
                if (process == null) continue;
                process.CurveValueMultiply       *= bounceMag;
                process.CurveAimingValueMultiply *= bounceMag;
                process.CurveTimeMultiply        *= settleRate;
            }
        }
    }
}
