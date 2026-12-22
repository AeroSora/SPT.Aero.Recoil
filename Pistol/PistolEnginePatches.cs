using Aero.Recoil.Shared;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;

namespace Aero.Recoil.Pistol
{
    /// Hands the weapon's template values to PistolEngine on weapon switch and attribute change. Separate from the rifle
    /// flag patch (both postfix the same method, which Harmony allows).
    public class PistolRecalcFlagPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(NewRecoilShotEffect),
                nameof(NewRecoilShotEffect.RecalculateRecoilParamsOnChangeWeapon));

        [PatchPostfix]
        private static void Postfix(NewRecoilShotEffect __instance, WeaponTemplate template, float modsFactorRecoil)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;
            PistolEngine.OnRecalc(template, __instance._firearmController?.Weapon, modsFactorRecoil);
        }
    }
}
