using System.Reflection;
using Aero.Recoil.Config;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace Aero.Recoil.Shared
{
    /// Keeps the hipfire sway penalty from going negative with a light or laser switched on.
    ///
    /// Player.FirearmController.UpdateHipInaccuracy (4.1) sets
    ///   active tactical device:  HipInaccuracy = 0.3 - ergonomics / 400
    ///   otherwise:               HipInaccuracy = 1 - Clamp01(ergonomics / 250 - 0.15)
    /// and copies it to ProceduralWeaponAnimation.Breath.HipPenalty. The device branch has no lower bound, so above
    /// 120 effective ergonomics it turns negative. BreathEffector multiplies both the per-shot hand recoil offset
    /// (OnShot) and the continuous hip sway (Process) by HipPenalty, so a negative value inverts the hipfire kick
    /// against the sway on every shot and the recoil spring snaps it back. The no-device branch never goes below 0;
    /// this clamps the device branch the same way, so a device can reduce the penalty to nothing but not invert it.
    /// Local player only, like every Aero.Recoil patch: bots and remote players keep vanilla.
    public class HipPenaltyClampPatch : ModulePatch
    {
        private static float _lastLoggedRaw = float.NaN;

        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.UpdateHipInaccuracy));

        [PatchPostfix]
        private static void Postfix(Player.FirearmController __instance)
        {
            // Local player only (Fika safety): AI and remote players keep vanilla values.
            if (__instance._player == null || !__instance._player.IsYourPlayer)
                return;
            float raw = __instance.HipInaccuracy;
            bool clamp = raw < 0f;
            if (clamp)
            {
                __instance.HipInaccuracy = 0f;
                var pwa = __instance._player?.ProceduralWeaponAnimation;
                if (pwa?.Breath != null)
                    pwa.Breath.HipPenalty = 0f;
            }
            // Diagnostic: every change of the local player's value with its inputs,
            // so a report can be checked against the actual effective ergonomics and device state.
            if (RecoilConfig.ShakeDiagnostics.Value && raw != _lastLoggedRaw)
            {
                _lastLoggedRaw = raw;
                bool device = false;
                try { device = __instance.AimingDevices != null && System.Array.Exists(__instance.AimingDevices, x => x.Light != null && x.Light.IsActive); } catch { }
                float breath = __instance._player.ProceduralWeaponAnimation?.Breath?.HipPenalty ?? float.NaN;
                Plugin.Log.LogInfo($"[Aero.Recoil] hipfire penalty {raw:0.000}{(clamp ? " -> clamped to 0" : "")} | device active={device} " +
                                   $"effective ergonomics={__instance.TotalErgonomics:0.0} weapon ergonomics={__instance.Item?.ErgonomicsTotal:0.0} " +
                                   $"Breath.HipPenalty={breath:0.000} weapon={__instance.Item?.ShortName.Localized()}");
            }
        }
    }
}
