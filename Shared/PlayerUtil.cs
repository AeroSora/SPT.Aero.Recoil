using EFT;
using EFT.Animations;
using HarmonyLib;

namespace Aero.Recoil.Shared
{
    /// Helpers for resolving the local player from game animation objects.
    public static class PlayerUtil
    {
        static readonly System.Reflection.FieldInfo _fcField =
            AccessTools.Field(typeof(ProceduralWeaponAnimation), "_firearmController");

        /// Returns the local Player from a PWA instance, or null if not local / not ready.
        public static Player GetLocalPlayer(ProceduralWeaponAnimation pwa)
        {
            var fc = pwa?.Shootingg?._firearmController;
            if (fc == null) fc = _fcField?.GetValue(pwa) as Player.FirearmController;
            if (fc == null) return null;
            var player = fc.GetComponent<Player>();
            return (player != null && player.IsYourPlayer) ? player : null;
        }

        /// Returns the local Player from a NewRecoilShotEffect instance, or null if not local.
        public static Player GetLocalPlayer(EFT.Animations.NewRecoil.NewRecoilShotEffect nrse)
        {
            var fc = nrse?._firearmController;
            if (fc == null) return null;
            var player = fc.GetComponent<Player>();
            return (player != null && player.IsYourPlayer) ? player : null;
        }
    }
}
