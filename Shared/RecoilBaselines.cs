using EFT.Animations.NewRecoil;

namespace Aero.Recoil.Shared
{
    /// Captures the pristine serialized dynamics of the recoil processes that the game does not reset on
    /// weapon switch (HandPositionRecoil = rearward, CameraRotationRecoil = camera). Captured exactly once,
    /// on the first RecalculateRecoilParamsOnChangeWeapon, before any engine has written to them.
    ///
    /// Why: these fields are serialized constants. The pistol engine writes values into them, scaled from these baselines;
    /// without a pristine reference the rifle engine would (a) inherit the pistol's values after a
    /// pistol→rifle switch (rearward dies), and (b) re-capture its own scaled output each switch
    /// (compounding). Both engines scale from these immutable constants instead of live reads.
    ///
    /// HandRotationRecoil (vertical) is not here: the rifle engine takes its ReturnSpeed and Damping
    /// from the weapon template on each switch.
    public static class RecoilBaselines
    {
        public static bool Captured;

        public static float RearReturn, RearDamp, RearIntensity;
        public static float CamReturn,  CamDamp, CamIntensity;

        public static void CaptureOnce(NewRecoilShotEffect eff)
        {
            if (Captured || eff == null) return;

            if (eff.HandPositionRecoil != null)
            {
                RearReturn    = eff.HandPositionRecoil.ReturnSpeed;
                RearDamp      = eff.HandPositionRecoil.Damping;
                RearIntensity = eff.HandPositionRecoil.Intensity;
            }
            if (eff.CameraRotationRecoil != null)
            {
                CamReturn    = eff.CameraRotationRecoil.ReturnSpeed;
                CamDamp      = eff.CameraRotationRecoil.Damping;
                CamIntensity = eff.CameraRotationRecoil.Intensity;
            }
            Captured = true;
        }
    }
}
