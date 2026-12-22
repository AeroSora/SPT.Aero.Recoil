using Aero.Recoil.Config;
using EFT.Animations;
using EFT.InventoryLogic;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// A short rearward push of the aim camera on each shot, added after the game's own camera step and taken
    /// out again before the next one. It moves HandsContainer.CameraTransform only; the game's camera spring
    /// is not used because it is added to the camera again on every frame.
    public static class CameraPush
    {
        static readonly CameraPushMotion Motion = new CameraPushMotion();
        static readonly CameraPushOwner Owner = new CameraPushOwner();
        static readonly System.Reflection.FieldInfo StrategyField =
            HarmonyLib.AccessTools.Field(typeof(ProceduralWeaponAnimation), "_strategy");

        static object Strategy(ProceduralWeaponAnimation pwa) { return StrategyField?.GetValue(pwa); }

        static Transform _cam;
        static Vector3 _added;
        static float _maxApplied;

        public static void OnShot(ProceduralWeaponAnimation pwa, Weapon weapon)
        {
            if (weapon == null || pwa == null) return;
            float total = weapon.RecoilTotal;
            float strength = CameraPushMath.Strength(total, RifleConfig.CameraPushStart, RifleConfig.CameraPushFull);
            float peak = RifleConfig.CameraPushDistance.Value * RifleConfig.OverallIntensity.Value * strength;
            Motion.Shot(Time.time, peak, RifleConfig.CameraPushTime, RifleConfig.CameraPushRecovery);
            if (RecoilConfig.ShakeDiagnostics.Value)
                Plugin.Log?.LogInfo($"[CameraPush] SHOT total={total:F1} strength={strength:F2} peak={peak:F2}");
        }

        public static void Apply(ProceduralWeaponAnimation pwa)
        {
            float offset = Motion.At(Time.time);
            if (offset <= 0f)
            {
                EndLog();
                Owner.Clear();
                _cam = null;
                return;
            }
            var cam = Camera.main;
            var t = pwa?.HandsContainer?.CameraTransform;
            if (cam == null || t == null) return;

            Vector3 dir = -cam.transform.forward;
            Vector3 before = t.localPosition;
            t.position += dir * (offset / 1000f);
            _added = t.localPosition - before;
            _cam = t;
            Owner.Set(pwa.HandsContainer.WeaponRootAnim, Strategy(pwa));
            float applied = _added.magnitude * 1000f;
            if (applied > _maxApplied) _maxApplied = applied;
        }

        public static void Remove(ProceduralWeaponAnimation pwa)
        {
            var t = pwa?.HandsContainer?.CameraTransform;
            if (_cam != null && ReferenceEquals(_cam, t) && Owner.Matches(pwa.HandsContainer.WeaponRootAnim, Strategy(pwa)))
                t.localPosition -= _added;
            Owner.Clear();
            _cam = null;
        }

        static void EndLog()
        {
            if (_maxApplied <= 0f) return;
            if (RecoilConfig.ShakeDiagnostics.Value)
                Plugin.Log?.LogInfo($"[CameraPush] END maxApplied={_maxApplied:F2}");
            _maxApplied = 0f;
        }
    }
}
