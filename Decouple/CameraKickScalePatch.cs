using Aero.Recoil.Rifle;
using Aero.Recoil.Shared;
using EFT.Animations.NewRecoil;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Decouple
{
    /// Postfix on NewRecoilShotEffect.GetCameraRotationRecoil, the camera decouple lever. Scales the per-shot
    /// camera kick by RifleEngine.CameraFactor (class factor × muzzle control × the native-climb replacement,
    /// computed per frame by the engine). 0 fully decouples the view. Pistols pass through unchanged.
    public class CameraKickScalePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(NewRecoilShotEffect),
                nameof(NewRecoilShotEffect.GetCameraRotationRecoil));

        [PatchPostfix]
        private static void Postfix(NewRecoilShotEffect __instance, ref Vector3 __result)
        {
            if (PlayerUtil.GetLocalPlayer(__instance) == null) return;

            var weapon = __instance._firearmController?.Weapon;
            bool isPistol = weapon != null && WeaponClassifier.IsPistol(weapon);
            Vector3 term1Raw = __result;

            if (!isPistol) __result *= RifleEngine.CameraFactor;   // pistol camera = its own engine

            // The head shake rides this same channel. It is added after the scaling, inside this one patch
            // (not as a second postfix on the same method), so the order does not depend on Harmony
            // registration order. The shake carries its own magnitude and its own muzzle control reduction and
            // must not be re-scaled by the class factor. It applies to all weapon classes and does not steer
            // the bullet.
            Vector3 shake = CameraShake.CurrentOffset;
            __result += shake;

            // Diagnostic pair with [Shake] SHOT. Together they show where a missing head shake is lost:
            //   SHOT logged + DELIVER logged  : the shake reaches the camera; the cause is downstream
            //                                   (for example a magnified optic rendering through its own camera).
            //   SHOT logged, no DELIVER       : this weapon never routes through the camera getter of
            //                                   NewRecoilShotEffect, so the offset is never consumed.
            //   neither                       : the shot event itself is not reaching the mod.
            if (Config.RecoilConfig.ShakeDiagnostics.Value)
                CameraShake.RecordDelivery(term1Raw, shake, __result, __instance.GetType().Name);
        }
    }
}
