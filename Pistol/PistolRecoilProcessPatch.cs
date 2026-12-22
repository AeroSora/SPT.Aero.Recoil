using Aero.Recoil.Config;
using Aero.Recoil.Rifle;
using Aero.Recoil.Shared;
using EFT;
using EFT.Animations.NewRecoil;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Pistol
{
    /// Amplifies the local player's pistol recoil per channel. EFT routes each shot's recoil vector through
    /// ShotEffector.RecoilShotVal.Process; this prefix rescales that vector before it reaches the native
    /// spring, then lets the original run so nothing downstream is bypassed. Gated to the local player on a
    /// pistol via _recoilShotEffectTarget -> _firearmController -> Player, so AI, remote players and rifles are
    /// never touched.
    ///
    /// The scale is assembled as a per-channel vector and applied with a single component-wise multiply,
    /// so the up/side/back trims for each channel live in one place.
    public class PistolRecoilProcessPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ShotEffector.RecoilShotVal),
                nameof(ShotEffector.RecoilShotVal.Process));

        [PatchPrefix]
        private static bool Prefix(ShotEffector.RecoilShotVal __instance, ref Vector3 rnd)
        {
            var eff = __instance._recoilShotEffectTarget as NewRecoilShotEffect;
            var fc = eff?._firearmController;
            if (fc == null) return true;

            var player = fc.GetComponent<Player>();
            if (player == null || !player.IsYourPlayer) return true;
            if (!WeaponClassifier.IsPistol(fc.Weapon)) return true;

            rnd = Vector3.Scale(rnd, ChannelScale(__instance.ProcessType));
            return true;
        }

        /// Per-channel component scale. Components not driven by a channel stay at 1 (identity).
        static Vector3 ChannelScale(Target channel)
        {
            switch (channel)
            {
                case Target.CameraRotation:
                    return new Vector3(PistolConfig.EffCamUp, PistolConfig.EffCamSide, 1f);
                case Target.HandsPosition:
                    return new Vector3(1f, 1f, PistolConfig.EffBack);
                case Target.HandsRotation:
                    return new Vector3(PistolConfig.EffUp * CompensationEngine.VerticalFactor,
                                       PistolConfig.EffSide * CompensationEngine.SideFactor, 1f);
                default:
                    return Vector3.one;
            }
        }
    }
}
