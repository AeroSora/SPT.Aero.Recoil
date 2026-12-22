using BepInEx.Configuration;

namespace Aero.Recoil.Config
{
    /// Camera-follow, viewmodel-stabilisation and diagnostic settings. They are bound in RecoilSettings.
    public static class RecoilConfig
    {
        // General
        public static ConfigEntry<bool>  RecoilForEveryRoundInLongFrames { get; internal set; }
        public static ConfigEntry<bool>  SmoothRecoilBetweenGameSteps { get; internal set; }

        // Camera
        public static ConfigEntry<bool>  StabilizeViewmodel { get; internal set; }
        public static ConfigEntry<float> CameraCoupleStrength { get; internal set; }

        // Diagnostics
        // Backs the setting "Log recoil details".
        public static ConfigEntry<bool>  ShakeDiagnostics { get; internal set; }

        // Seconds to ramp the camera follow in when recoil starts and out when it settles.
        public const float CameraCoupleEaseIn = 0.15f;
    }
}
