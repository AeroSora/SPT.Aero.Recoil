using System.Reflection;
using Aero.Recoil.Config;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace Aero.Recoil.Shared
{
    /// FirearmController.InitiateShot sets bool_6 once per round and stores float_5; ManualLateUpdate then tests
    /// bool_6, clears it and calls ProceduralWeaponAnimation.Shoot(float_5) once. Rounds fired in one long frame
    /// therefore share one recoil kick. These patches count the local player's rounds and call Shoot again for each
    /// extra round after the late update. Known limit: replayed rounds use the last round's strength.
    internal static class RoundsPerFrame
    {
        internal static readonly RoundLedger Ledger = new RoundLedger();
        internal static readonly AccessTools.FieldRef<Player.FirearmController, bool> ShotPending =
            AccessTools.FieldRefAccess<Player.FirearmController, bool>("bool_6");
        internal static readonly AccessTools.FieldRef<Player.FirearmController, float> ShotStrength =
            AccessTools.FieldRefAccess<Player.FirearmController, float>("float_5");
    }

    public class RoundCountPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.InitiateShot));

        [PatchPostfix]
        private static void Postfix(Player.FirearmController __instance)
        {
            if (!RecoilConfig.RecoilForEveryRoundInLongFrames.Value) return;
            if (__instance._player == null || !__instance._player.IsYourPlayer) return;
            RoundsPerFrame.Ledger.OnRound(__instance);
        }
    }

    public class RoundReplayPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.ManualLateUpdate));

        [PatchPrefix]
        private static void Prefix(Player.FirearmController __instance, out bool __state)
        {
            __state = RoundsPerFrame.ShotPending(__instance);
        }

        [PatchPostfix]
        private static void Postfix(Player.FirearmController __instance, bool __state)
        {
            // The flag was not consumed this frame (for example the spirit-player early return).
            if (!__state || RoundsPerFrame.ShotPending(__instance)) return;
            int extra = RoundsPerFrame.Ledger.TakeReplays(__instance);
            if (extra == 0 || !RecoilConfig.RecoilForEveryRoundInLongFrames.Value) return;
            var pwa = __instance._player?.ProceduralWeaponAnimation;
            if (pwa == null) return;
            float str = RoundsPerFrame.ShotStrength(__instance);
            for (int i = 0; i < extra; i++)
                pwa.Shoot(str);
            if (RecoilConfig.ShakeDiagnostics.Value)
                Plugin.Log.LogInfo($"[RoundReplay] rounds={extra + 1} replayed={extra} frame={Time.unscaledDeltaTime * 1000f:F0} ms weapon={__instance.Weapon?.TemplateId}");
        }
    }
}
