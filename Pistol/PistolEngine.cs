using Aero.Recoil.Config;
using Aero.Recoil.Rifle;
using Aero.Recoil.Shared;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using EFT.InventoryLogic;
using UnityEngine;

namespace Aero.Recoil.Pistol
{
    /// Pistol recoil engine, fully separate from the rifle path. Sets the pistol's spring values every frame from the
    /// weapon template and the serialized baselines (times the fitted bases and the sliders); the damping is calculated
    /// from the spring step actually used (PistolSpringMath). Also sets the pistol's aim kick scales (the aim kick itself
    /// is the long-gun one, driven from RecoilShotEventPatch) after RifleEngine.Apply has reset them.
    public static class PistolEngine
    {
        static bool  _isPistol;
        static float _recoilUp, _recoilBack, _modsFactor, _tplReturn;

        public static void OnRecalc(WeaponTemplate tpl, Weapon weapon, float modsFactorRecoil)
        {
            _isPistol = weapon != null && WeaponClassifier.IsPistol(weapon);
            if (!_isPistol) return;

            _recoilUp    = tpl?.RecoilForceUp ?? 0f;
            _recoilBack  = tpl?.RecoilForceBack ?? 0f;
            _modsFactor  = modsFactorRecoil;
            // The template value, not the live spring, so a recalculation cannot compound.
            _tplReturn   = tpl?.RecoilReturnSpeedHandRotation ?? 0f;
        }

        public static void Apply(NewRecoilShotEffect eff, ProceduralWeaponAnimation pwa)
        {
            if (eff == null || !_isPistol) return;

            // RifleEngine.Apply ran first and set both scales to 1 for a pistol. The pistol's aim kick is the
            // long-gun aim kick for its own recoil stats, times its own strength. Recoil strength stays a rifle setting.
            RifleEngine.AimKickUpScale   = PistolConfig.AimKickStrength.Value * AimKickMath.UpScale(_recoilUp, _recoilBack, RifleConfig.HBlendActual, _modsFactor);
            RifleEngine.AimKickSideScale = PistolConfig.AimKickStrength.Value * AimKickMath.SideScale(_recoilBack, _modsFactor);

            if (eff.HandRotationRecoil != null)
            {
                float curve = eff.HandRotationRecoil.ReturnSpeedCurve != null ? eff.HandRotationRecoil.ReturnSpeedCurve.Evaluate(0f) : 0f;
                if (curve > 0f)
                {
                    float step = PistolSpringMath.MuzzleStep(_tplReturn * PistolConfig.MuzzleReturnBase * PistolConfig.AngReturnSpeed.Value * curve);
                    eff.HandRotationRecoil.ReturnSpeed = step / curve;
                    eff.HandRotationRecoil.Damping     = PistolSpringMath.MuzzleDamping(step);
                }
            }
            if (eff.HandPositionRecoil != null && RecoilBaselines.Captured)
            {
                eff.HandPositionRecoil.Intensity   = RecoilBaselines.RearIntensity;
                eff.HandPositionRecoil.ReturnSpeed = RecoilBaselines.RearReturn * PistolConfig.BackReturnBase * PistolConfig.PosReturnSpeed.Value;
                eff.HandPositionRecoil.Damping     = PistolSpringMath.BackDamping(eff.HandPositionRecoil.ReturnSpeed);
            }
            // Reset camera-recoil dynamics from the pristine baseline (undoing any rifle-side writes), then
            // apply the pistol multipliers. Lower Return makes shots stack into a continuous camera motion;
            // higher Intensity makes the first shot punchier.
            if (eff.CameraRotationRecoil != null && RecoilBaselines.Captured)
            {
                eff.CameraRotationRecoil.Intensity   = RecoilBaselines.CamIntensity * PistolConfig.CamIntensity;
                eff.CameraRotationRecoil.ReturnSpeed = RecoilBaselines.CamReturn    * PistolConfig.CamReturnSpeed;
                eff.CameraRotationRecoil.Damping     = ClampDamp(RecoilBaselines.CamDamp);
            }
            if (pwa != null) pwa.CameraSmoothRecoil = PistolConfig.CameraSmooth;
        }

        static float ClampDamp(float d) => Mathf.Clamp(d, 0f, 0.999f);
    }
}
