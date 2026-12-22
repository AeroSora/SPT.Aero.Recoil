using BepInEx.Configuration;

namespace Aero.Recoil.Config
{
    /// Pistol recoil surface, fully separate from the rifle engine.
    ///
    /// Every knob is a 1.0-centred multiplier so the config reads in single digits. Each pistol value starts
    /// from the game's own value for that gun (weapon template, serialized baselines), times a fitted base
    /// below, times the knob.
    public static class PistolConfig
    {
        // Fitted bases: the value a slider at 1.0 gives.
        public const float KickUpBase       = 11f;
        public const float KickSideBase     = 1.1f;
        public const float KickBackBase     = 1.6f;
        public const float MuzzleReturnBase = 3.8f;
        public const float BackReturnBase   = 2f;

        // Settings: knobs around 1, bound in RecoilSettings.
        public static ConfigEntry<float> UpRecoil;
        public static ConfigEntry<float> SideRecoil;
        public static ConfigEntry<float> BackRecoil;
        public static ConfigEntry<float> AimKickStrength;
        public static ConfigEntry<float> KickLiftArm;
        public static ConfigEntry<float> CameraUp;
        public static ConfigEntry<float> CameraSide;
        public static ConfigEntry<float> AngReturnSpeed;
        public static ConfigEntry<float> PosReturnSpeed;
        public static ConfigEntry<float> VisualBounce;   // the BSG animation-curve weapon shake, the left-right post-shot bounce

        // Fixed values.
        public const float CameraSmooth = 0.08f;
        public const float VisualBounceSpeed = 3f;
        // Camera-recoil dynamics (the CameraRotationRecoil spring: per-shot stacking and continuity), multipliers on the baseline
        public const float CamIntensity = 1.5f;
        public const float CamReturnSpeed = 0.6f;

        public static float EffUp      => UpRecoil.Value   * KickUpBase;
        public static float EffSide    => SideRecoil.Value * KickSideBase;
        public static float EffBack    => BackRecoil.Value * KickBackBase;
        public static float EffCamUp   => CameraUp.Value;
        public static float EffCamSide => CameraSide.Value;
    }
}
