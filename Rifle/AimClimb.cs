using Aero.Recoil.Config;
using Aero.Recoil.Shared;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// Aim climb: an unbounded aim kick made by moving the real look direction of the player, up and a little sideways.
    ///
    /// The native climb of the game lives in self-returning springs (`NewRotationRecoilProcess`:
    /// `Velocity -= Current * _autoFireSpeed`), and `AddRecoilForce` flips `HandRotationRecoil` into stable
    /// mode at `_autoFireShotIndex == RecoilStableShotIndex`, after which it random-walks a captured point
    /// instead of integrating. A spring only reaches equilibrium, so neither magnitude tuning nor a
    /// stable-mode override gives an unbounded climb; they only move the plateau. Moving the aim of the
    /// player climbs without a ceiling.
    ///
    /// Each shot kicks the aim up by Upward aim kick × the weapon's up scale (its recoil stats and
    /// attachments, see AimKickMath.UpScale, with no upper limit) × the burst build-up, and sideways by
    /// Sideways aim kick × the weapon's side scale × the same build-up. Shot 1 picks a side evenly and each later
    /// shot of the burst keeps it with chance 0.65 (AimKickBurst.Side). The burst
    /// (shots less than 0.3 s apart) gives the shot number for the build-up and for the fade of muzzle
    /// control. Both kicks are softened by muzzle control.
    ///
    /// The vertical clamp is the game's own: the setter of `MovementContext.Rotation` runs `ClampRotation`,
    /// so the climb stops at vertical and never flips over the top.
    ///
    /// Every shot records the up kick as `_debt`: the angle taken from the player and not yet returned. The
    /// player's own pull pays it down first, then optional auto-recovery returns the rest, clamped to the
    /// debt so it can never aim below where the player started. The side kick is not repaid.
    /// The side kick turns the body with the look, so the look-to-body angle stays the same.
    public static class AimClimb
    {
        // Degrees kept from the turn limit, above the rounding error of the angle.
        const float LimitMargin = 0.002f;
        static float _debt;

        public static readonly AimKickBurst Burst = new AimKickBurst();

        public static float Debt => _debt;

        public static void OnShot(Player player, Weapon weapon)
        {
            // Counted first so muzzle control fades over a burst even with the climb off.
            Burst.NextShot(Time.time);
            LookInput.TakeShotWindow(out float pullRaw, out float pullDiverted, out float pullApplied);
            if (!RifleConfig.AimClimbEnable.Value) return;

            float buildUp = AimKickMath.BuildUp(Burst.Shot, RifleConfig.FirstShotStrength.Value, RifleConfig.ShotsToFullStrength.Value);
            float control = CompensationEngine.VerticalFactor; // muzzle control softens it

            float up = RifleConfig.AimClimbPerShot.Value
                     * RifleEngine.AimKickUpScale * buildUp * control;
            float side = RifleConfig.SideKickPerShot.Value
                       * RifleEngine.AimKickSideScale * buildUp * CompensationEngine.SideFactor
                       * Burst.Side(Random.value, Random.value);
            if (up == 0f && side == 0f) return;

            // Bank only what was applied. Once the climb reaches the vertical clamp of the game the write is
            // discarded, and crediting the requested angle anyway would build a phantom debt that
            // auto-recovery would later repay by driving the view below where the player started.
            ApplyKick(player, side, -up, out float appliedYaw, out float appliedPitch);
            _debt += Mathf.Max(0f, -appliedPitch);

            if (RecoilConfig.ShakeDiagnostics.Value)
            {
                var hr = player?.ProceduralWeaponAnimation?.Shootingg?.NewShotRecoil?.HandRotationRecoil;
                float handX = hr != null ? hr.Current.x : 0f;
                float handY = hr != null ? hr.Current.y : 0f;
                Plugin.Log?.LogInfo($"[AimClimb] SHOT shot={Burst.Shot} up={up:F3} side={side:F3} " +
                                    $"appliedUp={-appliedPitch:F3} appliedSide={appliedYaw:F3} buildUp={buildUp:F3} " +
                                    $"upScale={RifleEngine.AimKickUpScale:F3} sideScale={RifleEngine.AimKickSideScale:F3} " +
                                    $"control={control:F3} sideControl={CompensationEngine.SideFactor:F3} debt={_debt:F3} " +
                                    $"pullRaw={pullRaw:F3} pullDiverted={pullDiverted:F3} pullApplied={pullApplied:F3} " +
                                    $"level={CompensationEngine.Level:F3} faded={CompensationEngine.FadedLevel:F3} kickControl={RifleEngine.KickControl:F3} handX={handX:F3} handY={handY:F3}");
            }
        }

        /// Per-frame: settle the debt against player input, then optionally auto-recover the remainder.
        public static void Tick(Player player, float dt)
        {
            // A return speed of 0 leaves the climb to the player. A kept debt would hold
            // LookInput.HasUnresolvedRecoil open after the gun has settled and keep absorbing the player's pull.
            if (RifleConfig.AimClimbRecoverSpeed.Value <= 0f) { _debt = 0f; return; }
            if (_debt <= 0f || dt <= 0f) return;

            // Credit only the part of the pull that actually moved the view. Input diversion spends most of a
            // downward pull on control rather than turning the view, so crediting the full pull would pay the
            // debt down far faster than the aim actually recovered.
            float paid = LookInput.FrameAppliedDegrees;
            if (paid > 0f) _debt = Mathf.Max(0f, _debt - paid);

            if (_debt <= 0f) return;

            float step = Mathf.Min(_debt, RifleConfig.AimClimbRecoverSpeed.Value * dt);
            if (step <= 0f) return;
            ApplyKick(player, 0f, step, out _, out float applied);  // positive = down, back toward the start
            _debt -= Mathf.Max(0f, applied);
        }

        /// Writes yaw and pitch in one rotation write and returns what was actually applied: the setter
        /// clamps pitch, so it may be less than requested. Only the pitch is reported to LookInput.
        static void ApplyKick(Player player, float yaw, float pitch, out float appliedYaw, out float appliedPitch)
        {
            appliedYaw = 0f; appliedPitch = 0f;
            var mc = player.MovementContext;
            if (mc == null) return;
            Vector2 before = mc.Rotation;
            float angle = mc.HandsToBodyAngle;
            // The game's prone turn test: a blocked turn loses its yaw there too.
            if (yaw != 0f && mc.IsInPronePose && !mc.IsAbleToRotateProne(Vector3.zero, yaw, Quaternion.Euler(0f, 2f * yaw, 0f), mc.PlayerTransform.Original, out _)) yaw = 0f;
            Vector2 r = before;
            r.x += yaw;
            r.y += pitch;
            mc.Rotation = r;   // setter clamps via ClampRotation: stops at vertical, never flips
            Vector2 after = mc.Rotation;
            appliedYaw = Mathf.DeltaAngle(before.x, after.x);
            appliedPitch = after.y - before.y;
            // The game starts a 90 degree turn when the look passes 45 degrees from the body, so the body turns with the kick.
            // At the limit it also turns a small margin inward, so rounding cannot put the angle over it.
            float inward = Mathf.Abs(angle) > mc.TrunkRotationLimit - LimitMargin ? Mathf.Sign(angle) * LimitMargin : 0f;
            if (appliedYaw != 0f && !mc.IsInMountedState && mc.StationaryWeapon == null) mc.ApplyRotation(mc.TransformRotation * Quaternion.Euler(0f, appliedYaw + inward, 0f));
            LookInput.ReportSelfWrite(appliedPitch); // never read back as player input
        }
    }
}
