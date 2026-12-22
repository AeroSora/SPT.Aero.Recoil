using System.Collections.Generic;
using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using Comfort.Common;
using EFT.Animations.NewRecoil;
using EFT.InventoryLogic;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// The rifle recoil engine. It is fed by the recoil values of the game.
    ///
    /// Strategy: take the baseline once per weapon switch (the two strengths the game has just set, the hand rotation spring from the weapon template), then every
    /// frame re-apply `baseline × settings × curve × class × active-aim` (rearward: baseline × strength × class ×
    /// active-aim × round weight factor; the game's camera kick: class × muzzle control × the native-climb replacement). Because it always writes
    /// `baseline × factor` (never `*=`), nothing compounds across frames or weapon switches, and live
    /// config / active-aim changes take effect immediately.
    ///
    /// The camera channel is not written here (so it stays decoupled); instead CameraFactor is published
    /// for CameraKickScalePatch (postfix on GetCameraRotationRecoil) to apply.
    public static class RifleEngine
    {
        /// Read by CameraKickScalePatch each call. 1.0 when no rifle is active.
        public static float CameraFactor = 1f;

        /// Weapon-derived scales for the aim kick, which fires per shot rather than per frame: overall
        /// intensity × per-class factor × the weapon's own recoil stats and attachments, but without the
        /// per-channel magnitude sliders, so the aim kick keeps its own independent knob.
        /// AimKickUpScale and AimKickSideScale size the aim kick (see AimKickMath). Both are 1.0 when no rifle
        /// is active.
        public static float AimKickUpScale = 1f;
        public static float AimKickSideScale = 1f;

        /// Muzzle control multiplier from the gun's kick (AimKickMath.ControlByKick); 1 for pistols and no rifle.
        public static float KickControl = 1f;

        /// The weapon's own camera-recoil stat (`WeaponTemplate.RecoilCamera`), the value the game itself uses to
        /// decide how hard a given gun shakes the view (it is written straight into the camera channels'
        /// IntensityMultiplicator in RecalculateRecoilParamsOnChangeWeapon). Head shake scales off this rather
        /// than off RecoilForceUp: the two are unrelated per-weapon numbers, and scaling the shake by the
        /// vertical stat while the game scales its own by RecoilCamera would rank guns in the wrong
        /// order relative to each other.
        public static float WeaponRecoilCameraStat;

        /// Strength factor from the weight of the weapon's round (see RoundWeightMath). Scales the rearward kick
        /// here and the camera shake in CameraShake. 1.0 when no rifle is active.
        public static float RoundFactor = 1f;

        // ── Baseline (captured once per weapon-switch, after EFT finishes its setup) ──
        static bool _needBaseline;
        static bool _haveBaseline;
        static bool _isPistol = true;        // until proven otherwise, treat as non-rifle (skip)
        static string _weapClass = "";

        static Vector2 _baseVertStrength;
        static Vector2 _baseRearStrength;
        static float   _baseVertReturn, _baseVertDamp; // HandRotation: both come from the weapon template (return speed with the game's convergence multiplier), because the live spring already holds this engine's own output
        // HandPosition (rearward) + CameraRotation dynamics come from RecoilBaselines (pristine, captured once)
        // because EFT never resets them and the pistol engine writes into them.

        // Curve inputs derive from the weapon's two comparable recoil stats: vertical (RecoilForceUp) and
        // horizontal (RecoilForceBack). The vertical channel blends them per its config % (see RifleConfig).
        static float _rawVert, _rawHoriz;
        static float _modsFactor;      // attachment recoil sum (e.g. -0.29), from the recalculate call
        static float _roundGrams;      // typical round weight of the weapon's calibre, 0 when unknown

        // Typical round weight per calibre, filled from the item templates on first use.
        static readonly Dictionary<string, float> _gramsByCaliber = new Dictionary<string, float>();

        /// Typical weight in grams of the rounds of a calibre. 0 (not cached) when the item templates are not
        /// loaded yet or the calibre is empty.
        static float TypicalGramsOf(string caliber)
        {
            if (string.IsNullOrEmpty(caliber)) return 0f;
            float cached;
            if (_gramsByCaliber.TryGetValue(caliber, out cached)) return cached;

            EFT.ItemFactory factory = Singleton<EFT.ItemFactory>.Instance;
            if (factory == null || factory.ItemTemplates == null) return 0f;

            List<float> grams = new List<float>();
            foreach (ItemTemplate template in factory.ItemTemplates.Values)
            {
                AmmoTemplate ammo = template as AmmoTemplate;
                if (ammo != null && ammo.Caliber == caliber) grams.Add(ammo.Weight * 1000f);
            }
            float typical = RoundWeightMath.TypicalGrams(grams.ToArray());
            _gramsByCaliber[caliber] = typical;
            return typical;
        }

        /// Called from the RecalculateRecoilParamsOnChangeWeapon postfix with the weapon-static data
        /// (template recoil stats + class). The two strengths are captured later, on the first enforce
        /// frame, once EFT has finished its per-switch setup.
        public static void OnRecalc(WeaponTemplate tpl, Weapon weapon, float modsFactorRecoil, float recoilConvergenceMult)
        {
            _baseVertReturn = (tpl?.RecoilReturnSpeedHandRotation ?? 0f) * recoilConvergenceMult;
            _baseVertDamp   = tpl?.RecoilDampingHandRotation ?? 0f;
            _weapClass = weapon?.WeapClass ?? "";
            _isPistol  = weapon == null || WeaponClassifier.IsPistol(weapon);
            _rawVert  = tpl?.RecoilForceUp   ?? 0f; // "vertical recoil"   stat
            _rawHoriz = tpl?.RecoilForceBack ?? 0f; // "horizontal recoil" stat (same scale)
            _modsFactor = modsFactorRecoil;
            WeaponRecoilCameraStat = tpl?.RecoilCamera ?? 0f;
            _roundGrams = _isPistol ? 0f : TypicalGramsOf(tpl?.ammoCaliber);
            _needBaseline = true;

            // One line per weapon. These three stats are unrelated per-weapon numbers and the shake basis
            // depends on RecoilCamera specifically, so this is what makes a "this gun barely shakes" report
            // diagnosable instead of guesswork.
            if (!_isPistol && RecoilConfig.ShakeDiagnostics.Value)
                Plugin.Log?.LogInfo(
                    $"[Recoil] weapon class={_weapClass} RecoilForceUp={_rawVert:F1} " +
                    $"RecoilForceBack={_rawHoriz:F1} RecoilCamera={WeaponRecoilCameraStat:F2} mods={_modsFactor:F2} " +
                    $"RecoilCenter={tpl?.RecoilCenter} caliber={tpl?.ammoCaliber} roundGrams={_roundGrams:F1} " +
                    $"roundFactor={RoundWeightMath.Factor(_roundGrams, RifleConfig.RoundWeightInfluence.Value):F2}");
        }

        /// Per-frame enforce (called from the LerpCamera prefix, local player only).
        public static void Apply(NewRecoilShotEffect eff)
        {
            if (eff == null) return;

            if (_needBaseline) Capture(eff);
            if (!_haveBaseline || _isPistol)
            {
                CameraFactor = 1f; AimKickUpScale = 1f; AimKickSideScale = 1f;
                KickControl = 1f;
                RoundFactor = 1f;
                return;
            }

            RoundFactor = RoundWeightMath.Factor(_roundGrams, RifleConfig.RoundWeightInfluence.Value);

            float intensity = RifleConfig.OverallIntensity.Value;
            float classF    = RifleConfig.ClassFactor(_weapClass);

            bool braced = ActiveAimBridge.IsBraced;
            float aaVert = braced ? RifleConfig.ActiveAimVertical.Value : 1f;
            float aaRear = braced ? RifleConfig.ActiveAimRearward.Value : 1f;

            // Curve input for the vertical channel = blend of vertical (RecoilForceUp) and horizontal
            // (RecoilForceBack), weighted by HBlendActual. The rearward channel has no curve:
            // the game's base strength already contains RecoilForceBack and the attachment sum.
            float inVert = Mathf.Lerp(_rawVert, _rawHoriz, RifleConfig.HBlendActual   * 0.01f);

            float vertF = RifleConfig.VerticalMult.Value * intensity * classF * aaVert * RifleConfig.VerticalCurve.Eval(inVert)
                        * CompensationEngine.VerticalFactor;
            float rearF = RifleConfig.RearwardKickStrength.Value * intensity * classF * aaRear;
            rearF *= RoundFactor;

            // ── Magnitudes (overwrite from baseline every frame: stable, no compounding) ──
            eff.BasicPlayerRecoilRotationStrength = _baseVertStrength * vertF;
            eff.BasicPlayerRecoilPositionStrength = _baseRearStrength * rearF;

            // ── Dynamics ──
            if (eff.HandRotationRecoil != null)
            {
                eff.HandRotationRecoil.ReturnSpeed = _baseVertReturn * RifleConfig.ConvergenceMult.Value;
                eff.HandRotationRecoil.Damping     = ClampDamp(_baseVertDamp);
            }
            if (eff.HandPositionRecoil != null)
            {
                // From pristine baselines (not live): undoes any pistol contamination and prevents compounding.
                eff.HandPositionRecoil.Intensity   = RecoilBaselines.RearIntensity;
                eff.HandPositionRecoil.ReturnSpeed = RecoilBaselines.RearReturn * RifleConfig.RearwardRecoveryMult.Value;
                eff.HandPositionRecoil.Damping     = ClampDamp(RecoilBaselines.RearDamp);
            }
            if (eff.CameraRotationRecoil != null)
            {
                eff.CameraRotationRecoil.ReturnSpeed = RecoilBaselines.CamReturn;
                eff.CameraRotationRecoil.Damping     = ClampDamp(RecoilBaselines.CamDamp);
            }

            // ── Camera magnitude factor (consumed by CameraKickScalePatch) ──
            CameraFactor = classF * CompensationEngine.CameraFactor;

            // Upward aim kick replaces the native view climb rather than stacking on it. The camera recoil of the game is a
            // self-returning spring: during sustained fire it settles at an equilibrium and stops rising;
            // that equilibrium is the "stable area" plateau. Leaving it active alongside aim climb gives
            // "native plateau + a separate linear climb", which reads as the gun kicking hard and then
            // suddenly slowing. Suppressing it means all sustained climb comes from the one unbounded
            // source. Per-shot punch is unaffected: head shake is added after this factor, so the view still
            // jolts on every round.
            if (RifleConfig.AimClimbEnable.Value) CameraFactor = 0f;

            // ── Weapon-derived scales for the aim kick ──
            // Deliberately excludes the vertical magnitude slider (VerticalMult) and the
            // compensation factors: the aim kick owns its own knob and applies muzzle control itself.
            // The aim kick follows the weapon's recoil stats and attachments without a ceiling; the visible
            // gun spring above keeps using the vertical curve.
            AimKickUpScale   = intensity * classF * AimKickMath.UpScale(_rawVert, _rawHoriz, RifleConfig.HBlendActual, _modsFactor);
            AimKickSideScale = intensity * classF * AimKickMath.SideScale(_rawHoriz, _modsFactor);
            KickControl = AimKickMath.ControlByKick(
                AimKickMath.UpScale(_rawVert, _rawHoriz, RifleConfig.HBlendActual, _modsFactor),
                RifleConfig.KickEffectOnControl.Value);
        }

        static void Capture(NewRecoilShotEffect eff)
        {
            _needBaseline = false;

            _baseVertStrength = eff.BasicPlayerRecoilRotationStrength;
            _baseRearStrength = eff.BasicPlayerRecoilPositionStrength;

            // Rearward + camera dynamics intentionally not captured here, see RecoilBaselines.

            _haveBaseline = true;
        }

        // Velocity *= Damping each frame → Damping must stay < 1 or recoil diverges.
        static float ClampDamp(float d) => Mathf.Clamp(d, 0f, 0.999f);
    }
}
