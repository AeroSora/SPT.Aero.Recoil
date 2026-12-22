using Aero.Recoil.Pistol;
using Aero.Recoil.Rifle;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Shared
{
    /// Per-frame enforcer for both engines.
    ///
    /// `OnAimOrPoseChanged` does not run every frame; it only fires on events (pose, scope swap, grenade, weapon
    /// change). Anything needing live updates, such as the active-aim braced state and live settings changes,
    /// would wait for a recalc event. `LerpCamera` runs every render frame (FPTweak relies on this), so the
    /// enforce is here.
    ///
    /// A prefix, so CameraFactor is fresh before the body of LerpCamera consumes it via GetCameraRotationRecoil.
    public class RecoilEnforcePatch : ModulePatch
    {
        /// True only while the local player's LerpCamera body runs. It gates the scaler of the second camera kick
        /// (WeaponRecoil has no player back-reference, so it is scoped to this window; Fika safe).
        public static bool LocalLerpActive;

        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation),
                nameof(ProceduralWeaponAnimation.LerpCamera));

        [PatchPrefix]
        private static void Prefix(ProceduralWeaponAnimation __instance)
        {
            var player = PlayerUtil.GetLocalPlayer(__instance);
            if (player == null) return;
            LocalLerpActive = true;
            CameraPush.Remove(__instance);
            var nrse = __instance.Shootingg?.NewShotRecoil;
            BurstSettlePatch.SetLocal(nrse);
            RecoilStepBlend.SetLocal(nrse);        // blend between game steps, local effect only
            float dt = Time.deltaTime;
            LookInput.Sample(player, dt);          // first: measure the genuine pull + apply diversion
            CompensationEngine.Tick(player, nrse); // then the authority that consumes it
            AimClimb.Tick(player, dt);             // settle climb debt against that pull, then auto-recover
            RifleEngine.Apply(nrse);
            PistolEngine.Apply(nrse, __instance);
        }

        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance)
        {
            if (LocalLerpActive) CameraPush.Apply(__instance);
            LocalLerpActive = false;
        }
    }
}
