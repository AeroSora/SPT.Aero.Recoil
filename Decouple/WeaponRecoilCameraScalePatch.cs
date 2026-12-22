using Aero.Recoil.Rifle;
using Aero.Recoil.Shared;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Decouple
{
    /// Scales the second camera-only kick. LerpCamera adds two camera recoil terms:
    ///   localEulerAngles += NewRecoilShotEffect.GetCameraRotationRecoil()   (first term, CameraKickScalePatch)
    ///                     + WeaponRecoilEffect.GetCameraRotationRecoil();    (second term, this patch)
    /// The second term is a pure camera kick (WeaponRecoil sums the values targeting the camera rotation). Left
    /// alone it would bypass CameraFactor (class factor, muzzle control and the native-climb replacement), and
    /// the camera kick could never be switched off fully. Both terms share the one lever, RifleEngine.CameraFactor.
    ///
    /// WeaponRecoil has no player back-reference, so the patch is scoped to the local LerpCamera window via
    /// RecoilEnforcePatch.LocalLerpActive (Fika safe: draws of remote players are outside the window).
    /// CameraFactor is 1 for pistols / no-baseline, so those pass through as vanilla.
    public class WeaponRecoilCameraScalePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(WeaponRecoil), nameof(WeaponRecoil.GetCameraRotationRecoil));

        [PatchPostfix]
        private static void Postfix(ref Vector3 __result)
        {
            if (!RecoilEnforcePatch.LocalLerpActive) return;
            Vector3 raw = __result;
            __result *= RifleEngine.CameraFactor;
            if (Config.RecoilConfig.ShakeDiagnostics.Value) CameraShake.RecordTerm2(raw, __result);
        }
    }
}
