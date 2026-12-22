using Aero.Recoil.Shared;
using BepInEx.Configuration;
using UnityEngine;

namespace Aero.Recoil.Config
{
    /// Full rifle (non-pistol) recoil surface: the settings are bound in RecoilSettings, the fixed values are constants here.
    /// The engine does Velocity *= Damping, so the final damping is clamped below 1 (see RifleEngine).
    public static class RifleConfig
    {
        // Settings
        public static ConfigEntry<float> OverallIntensity;
        public static ConfigEntry<float> RoundWeightInfluence;
        public static ConfigEntry<float> GunWeightInfluence;
        public static ConfigEntry<float> VerticalMult;
        public static ConfigEntry<float> FinalKickX;                  // sideways weapon kick, applied after everything else
        public static ConfigEntry<float> RearwardKickStrength;
        public static ConfigEntry<float> ConvergenceMult;             // HandRotationRecoil.ReturnSpeed
        public static ConfigEntry<float> RearwardRecoveryMult;        // HandPositionRecoil.ReturnSpeed
        public static ConfigEntry<float> ActiveAimVertical;           // active aim is bridged from FPTweak
        public static ConfigEntry<float> ActiveAimRearward;

        public static ConfigEntry<float> ClassAssaultRifle;
        public static ConfigEntry<float> ClassAssaultCarbine;
        public static ConfigEntry<float> ClassMarksman;
        public static ConfigEntry<float> ClassSniper;
        public static ConfigEntry<float> ClassMachinegun;
        public static ConfigEntry<float> ClassSmg;
        public static ConfigEntry<float> ClassShotgun;

        // Aim kick: unbounded climb via the aim channel (does affect where rounds go)
        public static ConfigEntry<bool>  AimClimbEnable;
        public static ConfigEntry<float> AimClimbPerShot;
        public static ConfigEntry<float> SideKickPerShot;
        public static ConfigEntry<float> FirstShotStrength;
        public static ConfigEntry<int>   ShotsToFullStrength;
        public static ConfigEntry<float> AimClimbRecoverSpeed;        // 0 = no return

        // Muzzle control: one control authority (how hard the mouse is pulled down against the climb)
        // driving independently tunable effects, plus its input diversion.
        public static ConfigEntry<bool>  CompEnable;
        public static ConfigEntry<float> CompVerticalReduction;       // upward kick reduction: per-shot recoil force
        public static ConfigEntry<float> CompSideReduction;           // sideways kick reduction: side kick held by control
        public static ConfigEntry<float> CompViewmodelReduction;      // gun movement reduction: viewmodel recoil animation
        public static ConfigEntry<float> CompReturnSpeed;            // gun return speed: weapon back to rest position
        public static ConfigEntry<float> CompCameraReduction;         // head shake reduction: camera shake
        public static ConfigEntry<float> CompFullPullSpeed;
        public static ConfigEntry<float> DiversionPercent;            // 0 = no diversion
        public static ConfigEntry<float> CompSustainedStrength;
        public static ConfigEntry<int>   CompShotsToSustained;
        public static ConfigEntry<float> KickEffectOnControl;

        // Head shake: models the shot -> shoulder -> neck -> head chain (cosmetic only)
        public static ConfigEntry<bool>  ShakeEnable;
        public static ConfigEntry<float> ShakeDropAmount;
        public static ConfigEntry<float> ShakeSideSway;
        public static ConfigEntry<float> ShakeTilt;
        public static ConfigEntry<float> ShakeRecoverTime;
        public static ConfigEntry<float> ShakeMaxTotal;
        public static ConfigEntry<float> ShakeFirstShot;
        public static ConfigEntry<float> ShakeSustained;

        public static ConfigEntry<float> CameraPushDistance;

        // Fixed values.
        public const float HBlendActual = 40f;           // percent of the horizontal stat mixed into the vertical-climb input
        public const float CompResponse = 6f;
        public const float CompFirstShotWindow = 0.12f;
        public const float ShakeDelay = 0.05f;
        public const float ShakeDropTime = 0.05f;
        public const float ShakeVariance = 0.1f;
        public const float ShakeRoundsToSettle = 3f;
        public const float ShakeRelaxTime = 0.6f;
        public const float ShakeBaselineRecoil = 0.04f;
        public const float ShakeBlendTime = 0.12f;
        public const float CameraPushStart = 500f;
        public const float CameraPushFull = 700f;
        public const float CameraPushTime = 0.12f;
        public const float CameraPushRecovery = 0.3f;

        // Maps the weapon's blended recoil stat to a multiplier on the vertical climb.
        public static readonly RecoilCurve VerticalCurve = new RecoilCurve(40f, 200f, 0.4f, 1.2f);

        /// Maps EFT WeapClass string → per-class factor.
        public static float ClassFactor(string weapClass)
        {
            switch (weapClass)
            {
                case "assaultRifle":   return ClassAssaultRifle.Value;
                case "assaultCarbine": return ClassAssaultCarbine.Value;
                case "marksmanRifle":  return ClassMarksman.Value;
                case "sniperRifle":    return ClassSniper.Value;
                case "machinegun":     return ClassMachinegun.Value;
                case "smg":            return ClassSmg.Value;
                case "shotgun":        return ClassShotgun.Value;
                default:               return 1.0f;
            }
        }
    }
}
