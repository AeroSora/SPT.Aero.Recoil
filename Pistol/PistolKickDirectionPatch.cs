using Aero.Recoil.Shared;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Pistol
{
    /// Centres the pistol's kick direction. The game draws the kick angle from the template's RecoilAngle
    /// (70 to 85 degrees), so the sideways part has a mean that is not zero and the pistol drifts to one side.
    /// The kick is centred on 90 degrees, so it falls evenly left and right.
    public class PistolKickDirectionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(NewRecoilShotEffect),
                nameof(NewRecoilShotEffect.CalculateBaseRecoilParameters));

        [PatchPostfix]
        private static void Postfix(NewRecoilShotEffect __instance)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;
            var weapon = __instance._firearmController?.Weapon;
            if (weapon == null || !WeaponClassifier.IsPistol(weapon)) return;

            Vector2 r = __instance.BasicPlayerRecoilDegreeRange;
            float half = (r.y - r.x) * 0.5f;

            __instance.BasicPlayerRecoilDegreeRange = new Vector2(90f - half, 90f + half);
            __instance.BasicRecoilRadian = __instance.BasicPlayerRecoilDegreeRange * Mathf.Deg2Rad;
        }
    }
}
