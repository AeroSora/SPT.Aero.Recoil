using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using HarmonyLib;
using SPT.Reflection.Patching;
using System;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// In an automatic burst the game picks random stable points (the gun is pulled back mid-burst) and then
    /// returns at full speed at once. For the local player's burst one law replaces the game's step: each shot adds
    /// its kick and the angle runs down at one constant rate. At release what is left fades as a separate rest, and
    /// the game's own spring runs from zero for later single shots. The stable flag is not touched: the camera reads it.
    public class BurstSettlePatch : ModulePatch
    {
        private static NewRecoilShotEffect _local;
        private static bool _burst, _rest;
        private static BurstRest _x, _y, _z;
        private static float _settle, _damping = 0.85f, _written;
        // Log values of the running burst.
        private static int _shots;
        private static float _peak, _worstFall, _releasedAt;
        private static bool _logOpen;
        private static readonly AccessTools.FieldRef<ProceduralWeaponAnimation, Vector3> _headRotation =
            AccessTools.FieldRefAccess<ProceduralWeaponAnimation, Vector3>("_headRotationVec");

        private static bool GameHoldsCamera(NewRecoilShotEffect effect)
        {
            var pwa = PlayerUtil.GetLocalPlayer(effect)?.ProceduralWeaponAnimation;
            return pwa != null && pwa.IsAiming && _headRotation(pwa) == Vector3.zero;
        }

        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(NewRotationRecoilProcess), nameof(NewRotationRecoilProcess.CalculateRecoil));

        public static void SetLocal(NewRecoilShotEffect effect)
        {
            if (ReferenceEquals(effect, _local)) return;
            _local = effect;
            _burst = _rest = false;
            _x = _y = _z = default;
            _written = 0f;
            _logOpen = false;
        }

        [PatchPrefix]
        private static bool Prefix(NewRotationRecoilProcess __instance, float deltaTime)
        {
            var local = _local;
            if (local == null || !ReferenceEquals(__instance, local.HandRotationRecoil)) return true;

            if (_rest)
            {
                if (__instance.Current == Vector3.zero) { _rest = false; _x = _y = _z = default; CloseLog(); }
                else
                {
                    float mag = __instance.Current.magnitude;
                    float f = _written < 0.001f ? 1f : Mathf.Clamp01(mag / _written);
                    _x.Scale(f); _y.Scale(f); _z.Scale(f);
                }
            }

            var weapon = local._firearmController?.Weapon;
            if (weapon == null)
            {
                _burst = _rest = false;
                _x = _y = _z = default;
                return true;
            }

            bool justReleased = false;
            if (__instance.AutoFireOn && local._autoFireShotIndex >= 2 && !_burst)
            {
                _burst = true;
                CloseLog();
                var v = __instance.Velocity;
                _x.Take(ref v.x); _y.Take(ref v.y); _z.Take(ref v.z);
                __instance.Velocity = v;
                _rest = false;
                _shots = 0; _peak = _worstFall = 0f; _logOpen = true;
            }
            if (_burst && !__instance.AutoFireOn)
            {
                _burst = false;
                justReleased = true;
                var c = __instance.Current;
                var v = __instance.Velocity;
                _x.Release(ref c.x, ref v.x); _y.Release(ref c.y, ref v.y); _z.Release(ref c.z, ref v.z);
                __instance.Current = c;
                __instance.Velocity = v;
                _rest = true;
                __instance._previousCurrent = Vector3.zero;
                __instance._returnTrajectoryOn = false;
                __instance._afterOffsetCalculateCurrentX = 0f;
                _releasedAt = Time.time;
            }

            if (_burst)
            {
                if (__instance.NeedUpdate)
                {
                    __instance.Velocity += __instance.ForceAccumulatorLimitless * __instance.Intensity;
                    __instance.ForceAccumulatorLimitless = Vector3.zero;
                    __instance.NeedUpdate = false;
                }
                // In the stable phase the game holds the aim camera at its target only while aiming and with no
                // head rotation (AddHandRecoilRotateToCamera), so only then the settle law pauses and the gun
                // does not drift away from the camera. Otherwise the settle law runs on. Muzzle control still
                // acts on Current.
                if (__instance.StableOn && GameHoldsCamera(local))
                {
                    __instance.Velocity = Vector3.zero;
                    __instance._previousCurrent = __instance.Current;
                    float sm = __instance.Current.magnitude;
                    TrackForLog(local._autoFireShotIndex, sm);
                    _written = sm;
                    return false;
                }
                _damping = __instance.Damping;
                _settle = BurstSettleMath.SettleTime(local.RecoilStableShotIndex, weapon.FireRate,
                    WeaponClassifier.IsPistol(weapon) ? 1f : RifleConfig.ConvergenceMult.Value);
                var cur = __instance.Current;
                var vel = __instance.Velocity;
                float cx = cur.x, cy = cur.y, cz = cur.z, vx = vel.x, vy = vel.y, vz = vel.z;
                BurstSettleMath.Advance(ref cx, ref vx, _damping, deltaTime, _settle);
                BurstSettleMath.Advance(ref cy, ref vy, _damping, deltaTime, _settle);
                BurstSettleMath.Advance(ref cz, ref vz, _damping, deltaTime, _settle);
                __instance.Current = new Vector3(cx, cy, cz);
                __instance.Velocity = new Vector3(vx, vy, vz);
                __instance._previousCurrent = __instance.Current;

                float m = __instance.Current.magnitude;
                TrackForLog(local._autoFireShotIndex, m);
                _written = m;
                return false;
            }

            if (_rest && !justReleased)
            {
                var c = __instance.Current;
                _x.Split(ref c.x); _y.Split(ref c.y); _z.Split(ref c.z);
                __instance.Current = c;
            }
            return true;
        }

        [PatchPostfix]
        private static void Postfix(NewRotationRecoilProcess __instance, float deltaTime)
        {
            var local = _local;
            if (local == null || _burst || !_rest || !ReferenceEquals(__instance, local.HandRotationRecoil)) return;

            var c = __instance.Current;
            _x.Join(ref c.x, _damping, deltaTime, _settle);
            _y.Join(ref c.y, _damping, deltaTime, _settle);
            _z.Join(ref c.z, _damping, deltaTime, _settle);
            __instance.Current = c;
            _written = c.magnitude;

            float angle = new Vector3(_x.Angle, _y.Angle, _z.Angle).magnitude;
            float speed = new Vector3(_x.Speed, _y.Speed, _z.Speed).magnitude;
            if (angle < 0.02f && speed < 0.001f)
            {
                _rest = false;
                _x = _y = _z = default;
                CloseLog();
            }
        }

        private static void TrackForLog(int shot, float magnitude)
        {
            _shots = Math.Max(_shots, shot);
            _peak = Math.Max(_peak, magnitude);
            _worstFall = Math.Max(_worstFall, _peak - magnitude);
        }

        private static void CloseLog()
        {
            if (!_logOpen) return;
            _logOpen = false;
            if (RecoilConfig.ShakeDiagnostics.Value)
                Plugin.Log?.LogInfo($"[Burst] END shots={_shots} settle={_settle:F2} peak={_peak:F2} " +
                                $"worstFall={_worstFall:F2} settledIn={Mathf.Max(0f, Time.time - _releasedAt):F2}");
        }
    }
}
