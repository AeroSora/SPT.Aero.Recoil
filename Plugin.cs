using Aero.Recoil.Config;
using Aero.Recoil.Decouple;
using Aero.Recoil.Pistol;
using Aero.Recoil.Rifle;
using BepInEx;
using BepInEx.Logging;

namespace Aero.Recoil
{
    [BepInPlugin("aero.recoil", "Aero.Recoil", "0.1.1")]
    // Stance Overhaul moves the gun in a patch on Spring.Get. The runtime inlines that method into the two methods patched here,
    // so its patch only takes effect when it is applied first.
    [BepInDependency("com.fontaine.spt-stance-overhaul", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = base.Logger;

            RecoilSettings.Bind(Config, Log);

            // Camera scaling and viewmodel stabilisation.
            new CameraKickScalePatch().Enable();          // scales the spring camera-kick + adds head shake
            new WeaponRecoilCameraScalePatch().Enable();  // scales the curve camera-kick by the same factor
            new CrankRecoilPatch().Enable();              // Steady gun in the view
            new CameraCouplePatch().Enable();             // optional camera-follow of the barrel climb

            // Per-frame driver: look-input sampling + diversion, control authority, aim-climb recovery, and
            // the rifle/pistol dynamics enforcers (LerpCamera runs every render frame).
            new Shared.RecoilEnforcePatch().Enable();
            Shared.RecoilStepBlend.EnableAll();           // smooth recoil between game steps (off by default)
            new Shared.HipPenaltyClampPatch().Enable();   // light/laser hipfire penalty never negative

            // Rifle recoil engine.
            new RifleRecalcFlagPatch().Enable();
            new BurstSettlePatch().Enable();
            new RifleFinalKickPatch().Enable();

            // Muzzle control: gun movement reduction and gun return speed. The other effects (upward kick, sideways kick,
            // head shake) are applied through RifleEngine and CameraKickScalePatch from the same control level.
            new MuzzleControlAnimationPatch().Enable();
            new MuzzleControlReturnPatch().Enable();

            // Per-shot events: camera shake (cosmetic) and unbounded aim climb (on by default, moves aim).
            new Shared.RoundCountPatch().Enable();        // count local rounds so long frames kick once per round
            new Shared.RoundReplayPatch().Enable();
            new RecoilShotEventPatch().Enable();

            // Pistol recoil engine, fully separate from the rifle path.
            new PistolRecalcFlagPatch().Enable();
            new PistolRecoilProcessPatch().Enable();
            new PistolWeaponRecoilPatch().Enable();
            new PistolCameraDecouplePatch().Enable();
            new PistolWristPivotPatch().Enable();
            new PistolKickDirectionPatch().Enable();
            new PistolKickRecordPatch().Enable();
            new PistolAimCameraPatch().Enable();

            Log.LogInfo("Aero.Recoil v0.1.1 loaded");
        }
    }
}
