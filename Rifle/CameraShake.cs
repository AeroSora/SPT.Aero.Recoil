using Aero.Recoil.Config;
using EFT.InventoryLogic;
using UnityEngine;

namespace Aero.Recoil.Rifle
{
    /// Head shake: models the physical chain of a shot:
    ///
    ///   weapon fires -> force into the shoulder -> shoulder is driven backward -> the head, connected by
    ///   the neck, is pulled down -> the shooter manually brings the head back up
    ///
    /// The waveform is therefore asymmetric: the drop is fast and involuntary (ShakeDropTime, tens of
    /// milliseconds) and the recovery is slower and deliberate (ShakeRecoverTime). The recovery ends at level.
    ///
    /// Sign convention: the camera recoil of the game drives `CameraRotation.x` negative to look up, so the
    /// downward drop is a positive x contribution and the recovery runs from it back to level, never below.
    ///
    /// The amplitude scales with the weapon's own camera-recoil stat (`RifleEngine.WeaponRecoilCameraStat`), so a
    /// heavy rifle rocks the head harder than a light one, consistent with every other channel.
    ///
    /// The offset is added onto the camera recoil result of the game (`GetCameraRotationRecoil`, consumed by
    /// LerpCamera). It cannot accumulate: LerpCamera reassigns `CameraTransform.localRotation` from scratch
    /// before adding recoil, so each frame starts clean.
    ///
    /// The amplitude also grows with the calibre's round weight (RifleEngine.RoundFactor).
    ///
    /// The shake is cosmetic: camera rotation does not steer the bullet, so it never affects accuracy at any
    /// strength.
    ///
    /// Within a burst the last shot is held close to the shake the burst already had, and the head comes back
    /// over twice the recovery time (ShakeBurst).
    public static class CameraShake
    {
        // One waveform, crossfaded between shots. Resetting it to zero on each shot would snap the head back
        // to centre between rounds. Instead the current offset is captured on each shot and blended out while
        // the new waveform blends in, so at t=0 the output still equals the previous offset (no jump) and the
        // carry covers the force-transfer delay of the next shot.
        static float   _t = 999f;
        static float   _scale = 1f;
        static float   _side = 1f;
        static Vector3 _carry;          // offset at the instant of the last shot, faded out over the blend
        static float   _lastShotAt = -99f;
        static float   _brace;          // 0 = relaxed, 1 = fully settled into the gun
        static Vector3 _offset;
        static int     _lastFrame = -1;
        static readonly ShakeBurst _burst = new ShakeBurst();

        public static void OnShot(Weapon weapon)
        {
            if (!RifleConfig.ShakeEnable.Value) return;

            float life = RifleConfig.ShakeDelay
                       + Mathf.Max(0.001f, RifleConfig.ShakeDropTime)
                       + Mathf.Max(0.001f, RifleConfig.ShakeRecoverTime.Value);

            // Bracing. The first round of a string moves the shooter most, because they are relaxed and have
            // not loaded against the impulse; each following round lands on a body already tensed into the
            // gun and moves them less. Bracing is not permanent: it builds with sustained fire and decays in
            // the gaps, so a semi-auto shot after a pause is a fresh unbraced shot at full strength, while
            // holding the trigger settles to a steady lower shake. The direction is set by config, not
            // hard-coded: the sustained fire shake is what a fully braced shooter settles to (below 1 ramps
            // down, above 1 ramps up).
            float gap = Time.time - _lastShotAt;
            float relax = Mathf.Max(0.0001f, RifleConfig.ShakeRelaxTime);
            _brace *= Mathf.Exp(-gap / relax);   // relax during the pause since the last round
            _lastShotAt = Time.time;

            // The weapon basis is the per-weapon camera-recoil stat of the game, a small multiplier on the order of
            // 0.05 for an assault rifle and 0.11 for a heavy sniper, not a magnitude in the range of RecoilForceUp.
            // Everything here is normalised against ShakeBaselineRecoil, which is in those units.
            float stat = Mathf.Max(0.0001f, RifleEngine.WeaponRecoilCameraStat);
            float baseline = Mathf.Max(0.0001f, RifleConfig.ShakeBaselineRecoil);

            // Harder-kicking guns brace the shooter in fewer rounds; softer ones leave them loose longer.
            float settleShots = Mathf.Clamp(RifleConfig.ShakeRoundsToSettle * (baseline / stat), 1f, 12f);
            _brace = Mathf.Clamp01(_brace + 1f / settleShots);

            // Both ends are settings: unbraced (first shot) to fully braced (sustained). The way it ramps depends
            // on how the two compare: 1.2 to 0.8 opens hard and settles, 0.8 to 1.2 builds instead.
            float ramp = Mathf.Lerp(Mathf.Max(0f, RifleConfig.ShakeFirstShot.Value),
                                    Mathf.Max(0f, RifleConfig.ShakeSustained.Value), _brace);

            // Anti-monotony: no two shots land identically.
            float v = Mathf.Clamp01(RifleConfig.ShakeVariance);
            float jitter = 1f + Random.Range(-v, v);

            // Ordering weapons by their own camera-recoil stat keeps the shake consistent with how the game
            // itself ranks them (this stat is unrelated to RecoilForceUp).
            float weaponScale = Mathf.Clamp(stat / baseline, 0f, 4f);

            _carry = _offset;   // start from the current offset so there is no discontinuity
            _t = 0f;
            _burst.Shot(gap, weapon != null ? weapon.FireRate : 0f);
            _scale = weaponScale * jitter * ramp * RifleEngine.RoundFactor;
            _side = Random.value < 0.5f ? -1f : 1f;

            if (RecoilConfig.ShakeDiagnostics.Value)
            {
                FlushWindow();
                _shotId++;
                _windowOpen = true;
                _windowEnd = Time.time + life + Mathf.Max(0.0001f, RifleConfig.ShakeBlendTime);
                _calls = 0; _peakShake = 0f; _peakResult = 0f; _effectType = "none";
                _peakTerm1Raw = 0f; _peakTerm2Raw = 0f; _peakTerm2Scaled = 0f;
                Plugin.Log?.LogInfo($"[Shake] SHOT id={_shotId} stat={stat:F3} weaponScale={weaponScale:F2} " +
                                    $"brace={_brace:F2} ramp={ramp:F2} round={RifleEngine.RoundFactor:F2} scale={_scale:F2}");
            }
        }

        // Per-shot delivery window (diagnostics only): every camera-getter call between this shot and the end
        // of its shake is counted, so a summary says whether the shake was consumed and how large it got.
        static int _shotId;
        static bool _windowOpen;
        static float _windowEnd;
        static int _calls;
        static float _peakShake, _peakResult;
        static float _peakTerm1Raw, _peakTerm2Raw, _peakTerm2Scaled, _cameraFactor;
        static string _effectType = "none";

        /// `term1Raw` is the NewRecoilShotEffect camera kick before CameraFactor is applied.
        public static void RecordDelivery(Vector3 term1Raw, Vector3 shake, Vector3 result, string effectType)
        {
            if (!_windowOpen) return;
            _calls++;
            _peakTerm1Raw = Mathf.Max(_peakTerm1Raw, term1Raw.magnitude);
            _peakShake = Mathf.Max(_peakShake, shake.magnitude);
            _peakResult = Mathf.Max(_peakResult, result.magnitude);
            _cameraFactor = RifleEngine.CameraFactor;
            _effectType = effectType;
            if (Time.time > _windowEnd) FlushWindow();
        }

        /// The second camera term (WeaponRecoil.GetCameraRotationRecoil) before and after CameraFactor.
        public static void RecordTerm2(Vector3 raw, Vector3 scaled)
        {
            if (!_windowOpen) return;
            _peakTerm2Raw = Mathf.Max(_peakTerm2Raw, raw.magnitude);
            _peakTerm2Scaled = Mathf.Max(_peakTerm2Scaled, scaled.magnitude);
        }

        static void FlushWindow()
        {
            if (!_windowOpen) return;
            _windowOpen = false;
            Plugin.Log?.LogInfo($"[Shake] WINDOW id={_shotId} getterCalls={_calls} peakShake={_peakShake:F3} " +
                                $"peakResult={_peakResult:F3} term1Raw={_peakTerm1Raw:F3} cameraFactor={_cameraFactor:F3} " +
                                $"term2Raw={_peakTerm2Raw:F3} term2Scaled={_peakTerm2Scaled:F3} effect={_effectType}");
        }

        public static Vector3 CurrentOffset
        {
            get
            {
                if (Time.frameCount != _lastFrame) { _lastFrame = Time.frameCount; Tick(); }
                return _offset;
            }
        }

        static void Tick()
        {
            if (!RifleConfig.ShakeEnable.Value) { _offset = Vector3.zero; return; }

            _t += Time.deltaTime;

            float delay = RifleConfig.ShakeDelay;
            float dropTime = Mathf.Max(0.001f, RifleConfig.ShakeDropTime);
            float recoverTime = Mathf.Max(0.001f, RifleConfig.ShakeRecoverTime.Value);

            // Muzzle control: a shooter actively fighting the gun holds their head steadier. This reads the
            // unfaded level.
            float mc = 1f;
            if (RifleConfig.CompEnable.Value)
                mc = Mathf.Clamp01(1f - RifleConfig.CompCameraReduction.Value * CompensationEngine.Level);

            // This shot's own contribution.
            float unit = 0f;
            float t = _t - delay;
            if (t >= 0f && t < dropTime + recoverTime)
            {
                if (t < dropTime)
                {
                    // Shoulder driven back, head pulled down. Fast, involuntary.
                    unit = Mathf.SmoothStep(0f, 1f, t / dropTime);
                }
                else
                {
                    // The shooter brings the head back up: slower, ending at level.
                    float w = (t - dropTime) / recoverTime;
                    unit = (1f - w) * (1f - w);
                }
            }

            float a = _scale * mc;
            Vector3 wave = new Vector3(
                RifleConfig.ShakeDropAmount.Value * unit * a,             // x: down (positive), then back to level
                RifleConfig.ShakeSideSway.Value  * unit * a * _side,      // y: small left/right
                RifleConfig.ShakeTilt.Value      * unit * a * _side);     // z: small tilt

            // Blend out whatever the head was already doing when this shot landed, so the transition between
            // shots is continuous instead of snapping. At _t = 0 this returns exactly the previous offset.
            float blend = Mathf.Max(0.0001f, RifleConfig.ShakeBlendTime);
            float cf = Mathf.Clamp01(1f - _t / blend);
            Vector3 result = wave + _carry * cf;

            float cap = RifleConfig.ShakeMaxTotal.Value * RifleEngine.RoundFactor;
            if (cap > 0f)
                result = new Vector3(
                    Mathf.Clamp(result.x, -cap, cap),
                    Mathf.Clamp(result.y, -cap, cap),
                    Mathf.Clamp(result.z, -cap, cap));

            _burst.Step(ref result.x, ref result.y, ref result.z, _t, Time.deltaTime, delay + dropTime, recoverTime);
            _offset = result;
        }
    }
}
