using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT;
using EFT.Animations;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Pistol
{
    /// Makes a pistol turn around a point behind the right-hand marker (by Lift per shot) instead of the
    /// template's RecoilCenter. RecoilCenter sits 8 to 12 cm ahead of and 4 to 9 cm above the hand, so the
    /// recoil rotation swings the whole pistol about a point in front of the wrist.
    ///
    /// The game reads HandsContainer.RecoilPivot in ApplyComplexRotation (first person), in
    /// ApplyTacticalReloadTransformations and in the third-person ApplySimpleRotation. The pivot is swapped
    /// only for the duration of ApplyComplexRotation and the game's value is put back afterwards, so the other
    /// two keep their pivot. The marker is a child of the weapon root, so its position does not move with the recoil.
    /// A mounted pistol keeps the game's mounting pivot (the game does not read RecoilPivot then).
    public class PistolWristPivotPatch : ModulePatch
    {
        static readonly AccessTools.FieldRef<Player, Transform[]> Markers =
            AccessTools.FieldRefAccess<Player, Transform[]>("_markers");

        static readonly HashSet<int> Logged = new HashSet<int>();

        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(ProceduralWeaponAnimation),
                nameof(ProceduralWeaponAnimation.ApplyComplexRotation));

        [PatchPrefix]
        private static void Prefix(ProceduralWeaponAnimation __instance, out Vector3? __state)
        {
            __state = null;

            var weapon = __instance.Shootingg?._firearmController?.Weapon;
            if (weapon == null || !WeaponClassifier.IsPistol(weapon)) return;

            var player = PlayerUtil.GetLocalPlayer(__instance);
            if (player == null) return;

            var markers = Markers(player);
            if (markers == null || markers.Length < 2) return;
            Transform marker = markers[1];                       // the right hand
            var container = __instance.HandsContainer;
            if (container == null) return;
            Transform root = container.WeaponRootAnim;
            if (marker == null || root == null) return;          // Unity null: the marker can be destroyed

            __state = container.RecoilPivot;
            Vector3 native = __state.Value;
            Vector3 wrist = Quaternion.Inverse(root.rotation) * (marker.position - root.position);

            if (RecoilConfig.ShakeDiagnostics.Value && Logged.Add(marker.GetInstanceID()))
                Plugin.Log?.LogInfo($"[PistolPivot] wrist=({wrist.x:F3}, {wrist.y:F3}, {wrist.z:F3}) " +
                                    $"native=({native.x:F3}, {native.y:F3}, {native.z:F3})");

            // +y points back towards the shooter, so the hand rises with the muzzle.
            wrist.y += PistolConfig.KickLiftArm.Value * 0.01f;

            container.RecoilPivot = wrist;
        }

        [PatchPostfix]
        private static void Postfix(ProceduralWeaponAnimation __instance, Vector3? __state)
        {
            if (__state.HasValue && __instance.HandsContainer != null)
                __instance.HandsContainer.RecoilPivot = __state.Value;
        }
    }
}
