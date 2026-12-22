using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// Flags a baseline recapture whenever EFT recalculates recoil params (weapon switch, attribute change).
    public class RifleRecalcFlagPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(NewRecoilShotEffect),
                nameof(NewRecoilShotEffect.RecalculateRecoilParamsOnChangeWeapon));

        [PatchPostfix]
        private static void Postfix(NewRecoilShotEffect __instance, WeaponTemplate template, GlobalConfiguration.AimingConfiguration AimingConfig, float modsFactorRecoil)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;
            RecoilBaselines.CaptureOnce(__instance); // pristine, before any engine writes
            RifleEngine.OnRecalc(template, __instance._firearmController?.Weapon, modsFactorRecoil, AimingConfig.RecoilConvergenceMult);
        }
    }
}
