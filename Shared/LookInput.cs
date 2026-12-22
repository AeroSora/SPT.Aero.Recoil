using Aero.Recoil.Config;
using Aero.Recoil.Rifle;
using EFT;
using UnityEngine;

namespace Aero.Recoil.Shared
{
    /// Player look input: the single source of truth for how hard the player is pulling down, and the
    /// place where muzzle control input diversion is applied.
    ///
    /// Sampled per-frame rather than hooked at the input, because mouse look does not pass through the
    /// `MovementContext.Rotation` property setter; it goes `Player.Rotate() -> CurrentManagedState.Rotate()`,
    /// and `Player.Rotate` is virtual with derived overrides, so a patch on it is fragile and can miss input
    /// paths. Reading the resulting rotation delta once per frame needs no hook and always sees the real pull.
    ///
    /// Self-write exclusion: aim climb and its auto-recovery also write that rotation, and recovery moves the
    /// view down, which is indistinguishable from the player compensating unless excluded. Each such write is
    /// reported through `ReportSelfWrite` and subtracted before the delta is read as player input.
    ///
    /// Angle-based: `MovementContext.Rotation` is in degrees, so authority and diversion are identical at any
    /// DPI or sensitivity. Nothing here reads raw mouse counts.
    public static class LookInput
    {
        static float _prevY;
        static bool  _hasPrev;
        static float _selfWrite;   // degrees the mod wrote since the last sample

        /// Degrees of downward pull the player made this frame (raw, what they asked for).
        public static float FrameDownDegrees { get; private set; }
        /// Degrees of that pull muzzle control absorbed instead of turning the view.
        public static float FrameDivertedDegrees { get; private set; }
        /// Degrees of that pull that actually moved the view (raw minus diverted).
        public static float FrameAppliedDegrees => Mathf.Max(0f, FrameDownDegrees - FrameDivertedDegrees);
        /// Downward pull rate in degrees/second, the control authority signal.
        public static float DownRate { get; private set; }

        /// Timestamp of the last shot. Diversion is live only inside a firing window; outside it this system
        /// is completely inert, so ordinary downward mouse movement between fights is never damped.
        public static float LastShotTime = -99f;

        /// Called by anything that writes MovementContext.Rotation itself, so the next sample can subtract it.
        public static void ReportSelfWrite(float degrees) => _selfWrite += degrees;

        /// Once per frame, before anything consumes the authority.
        public static void Sample(Player player, float dt)
        {
            var mc = player?.MovementContext;
            if (mc == null || dt <= 0f) { FrameDownDegrees = 0f; FrameDivertedDegrees = 0f; DownRate = 0f; return; }

            float y = mc.Rotation.y;                       // + = looking down
            float delta = _hasPrev ? (y - _prevY) - _selfWrite : 0f;  // player input only
            _selfWrite = 0f;

            float down = Mathf.Max(0f, delta);
            float diverted = 0f;

            // Diversion: spend most of a downward pull on controlling the gun rather than turning the view,
            // so fighting recoil does not walk the aim off target. It is a counter-rotation rather than an
            // interception of the input, because the input path is not safely patchable (see class note).
            // It only counteracts a downward pull during a firing window; upward look is never touched.
            if (down > 0f && RifleConfig.DiversionPercent.Value > 0f && HasUnresolvedRecoil(player))
            {
                float share = Mathf.Clamp01(RifleConfig.DiversionPercent.Value * 0.01f);
                // Never absorb more than the player pulled: the net movement must stay downward.
                // Guards against an accounting slip inverting the control direction.
                diverted = Mathf.Min(down * share, down);
                if (diverted > 0f)
                {
                    Vector2 r = mc.Rotation;
                    r.y -= diverted;                       // absorb part of the pull
                    mc.Rotation = r;
                    y = mc.Rotation.y;                     // re-read: the setter clamps
                    // Do not call ReportSelfWrite here. `_prevY` is captured below from this post-write value, so
                    // this write is already the baseline for the delta of the next frame. Reporting it too would
                    // subtract it a second time, inflating the measured pull of the next frame by exactly the amount
                    // diverted. That is a positive feedback loop that converges to diverting more than the player
                    // pulled (at 70% share it settles at 2.33x), which inverts the control direction so
                    // pulling down drives the view up. ReportSelfWrite is only for writes made outside this
                    // method, between two samples (aim climb and its recovery).
                }
            }

            FrameDownDegrees = down;
            FrameDivertedDegrees = diverted;
            DownRate = down / dt;
            _pullRaw += down;
            _pullDiverted += diverted;
            _pullApplied += Mathf.Max(0f, down - diverted);

            _prevY = y;
            _hasPrev = true;
        }

        /// Is there recoil for the player to control right now? Shared by both the diversion (here) and the
        /// compensation authority (CompensationEngine), so the two stay consistent.
        ///
        /// First-shot coverage: the recoil spring's `Current` is still about 0 on the exact frame a shot fires.
        /// `AddRecoilForce` only accumulates the impulse; it is integrated into `Current` a frame later in
        /// ProcessEffectors. Gating solely on `Current > threshold` therefore misses the first shot entirely,
        /// so pulling down on it either does nothing or drags the view off target. The game schedules the shot
        /// (ManualLateUpdate -> ProceduralWeaponAnimation.Shoot) and the camera and input pass (LerpCamera)
        /// independently and they cannot be reordered, so a short window right after the shot event opens
        /// control immediately. This is not pre-fire buffering: `LastShotTime` is only set when a round
        /// leaves, so nothing can be banked before firing.
        ///
        /// The window covers the opening and the spring displacement test covers the tail as the gun settles.
        /// Together they turn off shortly after the last shot. Testing `Current != 0` alone would stay on,
        /// because it never fully settles.
        public static bool HasUnresolvedRecoil(Player player)
        {
            float sinceShot = Time.time - LastShotTime;
            if (sinceShot > 1.5f) return false;                              // no recent shot at all
            if (sinceShot < RifleConfig.CompFirstShotWindow) return true; // fresh shot, cover the lag
            if (AimClimb.Debt > 0.01f) return true;
            var hr = player.ProceduralWeaponAnimation?.Shootingg?.NewShotRecoil?.HandRotationRecoil;
            return hr != null && hr.Current.magnitude > 0.15f;
        }

        static float _pullRaw, _pullDiverted, _pullApplied;

        /// Diagnostics: pull summed since the previous shot; returns it and restarts the window.
        public static void TakeShotWindow(out float raw, out float diverted, out float applied)
        {
            raw = _pullRaw; diverted = _pullDiverted; applied = _pullApplied;
            _pullRaw = 0f; _pullDiverted = 0f; _pullApplied = 0f;
        }
    }
}
