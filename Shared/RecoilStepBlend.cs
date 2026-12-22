using Aero.Recoil.Config;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using UnityEngine;

namespace Aero.Recoil.Shared
{
    /// The game moves recoil in 60 Hz steps and every drawn frame reads the last step, so at 82 fps some frames
    /// show no movement. For the local player this draws the six recoil outputs between the steps (one step late at most).
    /// Outputs 0-2 are the effect's hand rotation, hand position and camera rotation (Current); 3-5 are the WeaponRecoil
    /// curve sums for hand position, hand rotation and camera rotation. Three axes each. Raw values are read from the
    /// state, never from the getters (the other patches of the mod scale those). Off by default (Smooth recoil between game steps).
    public static class RecoilStepBlend
    {
        private static readonly StepChannel[] Channels = new StepChannel[18];
        private static NewRecoilShotEffect _local;
        private static double _stepTime;
        private static bool _logged;

        private static bool On => RecoilConfig.SmoothRecoilBetweenGameSteps.Value;

        /// Called each frame from RecoilEnforcePatch after the local player test. A different effect starts clean.
        public static void SetLocal(NewRecoilShotEffect effect)
        {
            if (ReferenceEquals(effect, _local)) return;
            _local = effect;
            ClearAll();
        }

        public static void EnableAll()
        {
            RecoilConfig.SmoothRecoilBetweenGameSteps.SettingChanged += (s, e) => ClearAll();
            new StepPatch().Enable();
            new ShotPatch().Enable();
            new ResetPatch().Enable();
            new InitializePatch().Enable();
            new CameraFollowPatch().Enable();
            new HandRotationGetterPatch().Enable();
            new HandPositionGetterPatch().Enable();
            new CameraRotationGetterPatch().Enable();
            new CurvePositionGetterPatch().Enable();
            new CurveRotationGetterPatch().Enable();
            new CurveCameraGetterPatch().Enable();
        }

        private static void ClearAll()
        {
            for (int i = 0; i < Channels.Length; i++) Channels[i].Clear();
        }

        private static void ClearOutput(int output)
        {
            for (int a = 0; a < 3; a++) Channels[output * 3 + a].Clear();
        }

        private static bool IsLocal(NewRecoilShotEffect effect) => _local != null && ReferenceEquals(effect, _local);

        private static bool IsLocal(WeaponRecoil recoil) => _local != null && recoil != null && ReferenceEquals(recoil, _local.WeaponRecoil);

        private static bool IsLocalHandRotation(NewRotationRecoilProcess process) =>
            _local != null && process != null && ReferenceEquals(process, _local.HandRotationRecoil);

        /// The sum the game's WeaponRecoil getters make, from the processes' own state.
        private static Vector3 Sum(WeaponRecoil recoil, Target target)
        {
            Vector3 sum = default;
            WeaponRecoilValue[] values = recoil?.Values;
            if (values == null) return sum;
            for (int i = 0; i < values.Length; i++)
            {
                WeaponRecoilValue v = values[i];
                if (v != null && v.Enable && v.Target == target && v.Process != null) sum += v.Process.GetRecoil();
            }
            return sum;
        }

        private static Vector3 Raw(NewRecoilShotEffect effect, int output)
        {
            switch (output)
            {
                case 0: return effect.HandRotationRecoil.Current;
                case 1: return effect.HandPositionRecoil.Current;
                case 2: return effect.CameraRotationRecoil.Current;
                case 3: return Sum(effect.WeaponRecoil, Target.HandsPosition);
                case 4: return Sum(effect.WeaponRecoil, Target.HandsRotation);
                default: return Sum(effect.WeaponRecoil, Target.CameraRotation);
            }
        }

        private static void BeginOutput(int output, Vector3 raw)
        {
            Channels[output * 3].BeginStep(raw.x);
            Channels[output * 3 + 1].BeginStep(raw.y);
            Channels[output * 3 + 2].BeginStep(raw.z);
        }

        private static void EndOutput(int output, Vector3 raw)
        {
            Channels[output * 3].EndStep(raw.x);
            Channels[output * 3 + 1].EndStep(raw.y);
            Channels[output * 3 + 2].EndStep(raw.z);
        }

        private static void RemovedFrom(int output, Vector3 amount)
        {
            Channels[output * 3].Removed(amount.x);
            Channels[output * 3 + 1].Removed(amount.y);
            Channels[output * 3 + 2].Removed(amount.z);
        }

        private static Vector3 Draw(int output, Vector3 raw)
        {
            float weight = StepBlendMath.Weight(Time.timeAsDouble, _stepTime, Time.fixedDeltaTime);
            return new Vector3(
                Channels[output * 3].Drawn(raw.x, weight),
                Channels[output * 3 + 1].Drawn(raw.y, weight),
                Channels[output * 3 + 2].Drawn(raw.z, weight));
        }

        // ── the game's step: record the value before and after ─────────────────────────────────────────────
        public class StepPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(NewRecoilShotEffect), nameof(NewRecoilShotEffect.FixedUpdate));

            [PatchPrefix]
            private static void Prefix(NewRecoilShotEffect __instance, out bool __state)
            {
                __state = On && IsLocal(__instance);
                if (!__state) return;
                for (int o = 0; o < 6; o++) BeginOutput(o, Raw(__instance, o));
            }

            [PatchPostfix]
            private static void Postfix(NewRecoilShotEffect __instance, bool __state)
            {
                if (!__state) return;
                for (int o = 0; o < 6; o++) EndOutput(o, Raw(__instance, o));
                _stepTime = Time.fixedTimeAsDouble;
                if (_logged) return;
                _logged = true;
                Plugin.Log.LogInfo("[RecoilBlend] active, fixed step " + (Time.fixedDeltaTime * 1000f).ToString("0.##") + " ms");
            }
        }

        // ── changes outside a step ─────────────────────────────────────────────────────────────────────────
        private struct ShotState
        {
            public bool Active;
            public Vector3 Position, Rotation, Camera;
        }

        /// WeaponRecoil.OnShoot sets every curve's current value to zero; the drawn gun must not jump.
        public class ShotPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(WeaponRecoil), nameof(WeaponRecoil.OnShoot));

            [PatchPrefix]
            private static void Prefix(WeaponRecoil __instance, out ShotState __state)
            {
                __state = default;
                if (!On || !IsLocal(__instance)) return;
                __state.Active = true;
                __state.Position = Sum(__instance, Target.HandsPosition);
                __state.Rotation = Sum(__instance, Target.HandsRotation);
                __state.Camera = Sum(__instance, Target.CameraRotation);
            }

            [PatchPostfix]
            private static void Postfix(WeaponRecoil __instance, ShotState __state)
            {
                if (!__state.Active) return;
                RemovedFrom(3, __state.Position - Sum(__instance, Target.HandsPosition));
                RemovedFrom(4, __state.Rotation - Sum(__instance, Target.HandsRotation));
                RemovedFrom(5, __state.Camera - Sum(__instance, Target.CameraRotation));
            }
        }

        /// A weapon change calls Reset: a real cut, so the old weapon is not blended out. Inside CalculateRecoil
        /// (CalculateReturnTrajectory) EndStep sets the offset afterwards, so that case blends like any step.
        public class ResetPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(NewRotationRecoilProcess), nameof(NewRotationRecoilProcess.Reset));

            [PatchPostfix]
            private static void Postfix(NewRotationRecoilProcess __instance)
            {
                if (!On || !IsLocalHandRotation(__instance)) return;
                ClearOutput(0);
            }
        }

        /// Initialize replaces the curves (weapon change): the three curve outputs start clean.
        public class InitializePatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(WeaponRecoil), nameof(WeaponRecoil.Initialize));

            [PatchPostfix]
            private static void Postfix(WeaponRecoil __instance)
            {
                if (!On || !IsLocal(__instance)) return;
                for (int o = 3; o < 6; o++) ClearOutput(o);
            }
        }

        // ── the camera that follows the gun reads HandRotationRecoil.Current directly ─────────────────────
        private struct CameraState
        {
            public RecoilProcessBase Process;
            public Vector3 Raw;
            public bool Replaced;
        }

        public class CameraFollowPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.AddHandRecoilRotateToCamera));

            [PatchPrefix]
            private static void Prefix(ProceduralWeaponAnimation __instance, out CameraState __state)
            {
                __state = default;
                if (!On) return;
                NewRecoilShotEffect effect = __instance.Shootingg?.NewShotRecoil;
                if (effect == null || !IsLocal(effect)) return;
                RecoilProcessBase process = effect.HandRotationRecoil;
                if (process == null) return;
                __state = new CameraState { Process = process, Raw = process.Current, Replaced = true };
                process.Current = Draw(0, process.Current);
            }

            // A finalizer: the game's value comes back also when the call throws or the setting changed meanwhile.
            [PatchFinalizer]
            private static void Finalizer(CameraState __state)
            {
                if (__state.Replaced) __state.Process.Current = __state.Raw;
            }
        }

        // ── the six outputs: Priority.First, so the other patches of the mod scale the blended value ───────────────────────────
        public class HandRotationGetterPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(NewRecoilShotEffect), nameof(NewRecoilShotEffect.GetHandRotationRecoil));

            [PatchPostfix]
            [HarmonyPriority(Priority.First)]
            private static void Postfix(NewRecoilShotEffect __instance, ref Vector3 __result)
            {
                if (On && IsLocal(__instance)) __result = Draw(0, __result);
            }
        }

        public class HandPositionGetterPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(NewRecoilShotEffect), nameof(NewRecoilShotEffect.GetHandPositionRecoil));

            [PatchPostfix]
            [HarmonyPriority(Priority.First)]
            private static void Postfix(NewRecoilShotEffect __instance, ref Vector3 __result)
            {
                if (On && IsLocal(__instance)) __result = Draw(1, __result);
            }
        }

        public class CameraRotationGetterPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(NewRecoilShotEffect), nameof(NewRecoilShotEffect.GetCameraRotationRecoil));

            [PatchPostfix]
            [HarmonyPriority(Priority.First)]
            private static void Postfix(NewRecoilShotEffect __instance, ref Vector3 __result)
            {
                if (On && IsLocal(__instance)) __result = Draw(2, __result);
            }
        }

        public class CurvePositionGetterPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(WeaponRecoil), nameof(WeaponRecoil.GetPositionRecoil));

            [PatchPostfix]
            [HarmonyPriority(Priority.First)]
            private static void Postfix(WeaponRecoil __instance, ref Vector3 __result)
            {
                if (On && IsLocal(__instance)) __result = Draw(3, __result);
            }
        }

        public class CurveRotationGetterPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(WeaponRecoil), nameof(WeaponRecoil.GetRotationRecoil));

            [PatchPostfix]
            [HarmonyPriority(Priority.First)]
            private static void Postfix(WeaponRecoil __instance, ref Vector3 __result)
            {
                if (On && IsLocal(__instance)) __result = Draw(4, __result);
            }
        }

        public class CurveCameraGetterPatch : ModulePatch
        {
            protected override MethodBase GetTargetMethod()
                => AccessTools.Method(typeof(WeaponRecoil), nameof(WeaponRecoil.GetCameraRotationRecoil));

            [PatchPostfix]
            [HarmonyPriority(Priority.First)]
            private static void Postfix(WeaponRecoil __instance, ref Vector3 __result)
            {
                if (On && IsLocal(__instance)) __result = Draw(5, __result);
            }
        }
    }
}
