using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// Per-shot hook. Postfix on `ProceduralWeaponAnimation.Shoot`: the recoil impulse (and the shot-index progression term of the game) is
    /// computed inside `Shoot -> ShotEffector.Process -> AddRecoilForce`, so a prefix would read stale values. The aim kick
    /// itself does not depend on those, but it is driven from the same per-shot event.
    public class RecoilShotEventPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.Shoot));

        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance)
        {
            var player = PlayerUtil.GetLocalPlayer(__instance);
            if (player == null) return;

            var shot = __instance.Shootingg;
            var weapon = shot?._firearmController?.Weapon;
            // Pistols get the aim kick and open the muzzle-control window; the camera shake and push are long guns only.
            LookInput.LastShotTime = Time.time; // opens the muzzle-control diversion window
            AimClimb.OnShot(player, weapon);
            if (weapon != null && WeaponClassifier.IsPistol(weapon)) return;

            if (RecoilConfig.ShakeDiagnostics.Value)
            {
                var cam = shot?.NewShotRecoil?.CameraRotationRecoil;
                Plugin.Log?.LogInfo($"[Shake] EFFECT weapon={weapon?.TemplateId} class={weapon?.WeapClass} " +
                                    $"currentRecoilEffect={shot?.CurrentRecoilEffect?.GetType().Name ?? "null"} " +
                                    $"camSpring intensity={cam?.Intensity ?? -1f:F3} return={cam?.ReturnSpeed ?? -1f:F3} " +
                                    $"damping={cam?.Damping ?? -1f:F3} | baseline captured={RecoilBaselines.Captured} " +
                                    $"intensity={RecoilBaselines.CamIntensity:F3} return={RecoilBaselines.CamReturn:F3} " +
                                    $"damping={RecoilBaselines.CamDamp:F3}");
            }
            CameraShake.OnShot(weapon);
            CameraPush.OnShot(__instance, weapon);
        }
    }
}
