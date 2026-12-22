using BepInEx.Configuration;
using BepInEx.Logging;

namespace Aero.Recoil.Config
{
    // Every setting the player sees, bound in the order the settings screen shows them: sections in the order of their
    // first entry, and inside a section a falling Order, so the order of the lines below is the order on screen. The
    // fields stay in the classes that read them; this class only binds them. Fixed values are constants in those
    // classes.
    internal static class RecoilSettings
    {
        static int _order;

        static ConfigEntry<T> Add<T>(ConfigFile config, string section, string key, T value, string description, AcceptableValueBase range = null) =>
            config.Bind(section, key, value, new ConfigDescription(description, range, new ConfigurationManagerAttributes { Order = _order-- }));

        static ConfigEntry<bool> Toggle(ConfigFile config, string section, string key, bool value, string description) => Add(config, section, key, value, description);

        static ConfigEntry<float> Slider(ConfigFile config, string section, string key, float value, float min, float max, string description) =>
            Add(config, section, key, value, description, new AcceptableValueRange<float>(min, max));

        static ConfigEntry<int> Whole(ConfigFile config, string section, string key, int value, int min, int max, string description) =>
            Add(config, section, key, value, description, new AcceptableValueRange<int>(min, max));

        internal static void Bind(ConfigFile config, ManualLogSource log)
        {
            // Nothing is written while the settings are bound; the file is saved once at the end.
            bool saveOnSet = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try { BindAll(config); }
            finally { config.SaveOnConfigSet = saveOnSet; }
            try { config.Save(); }
            catch (System.Exception e) { log.LogWarning("The settings file could not be saved, the values stay in use: " + e.Message); }
        }

        static void BindAll(ConfigFile config)
        {
            _order = 1000;

            // General
            RifleConfig.OverallIntensity = Slider(config, "General", "Recoil strength", 1f, 0f, 10f, "Scales the upward kick, backward kick, aim kick and camera push of long guns together. 1 = as tuned, 0 = none of them. Pistols are not affected.");
            RifleConfig.RoundWeightInfluence = Slider(config, "General", "Heavier rounds kick harder", 1f, 0f, 3f, "How much rounds heavier than 5.56 strengthen the backward kick and the head shake. 1 = a 12 gauge round gives twice the 5.56 strength, 0 = no effect. Pistols are not affected.");
            RifleConfig.GunWeightInfluence = Slider(config, "General", "Gun weight softens the kick", 1f, 0f, 1f, "How much a long gun's own weight softens its backward kick. 1 = a heavier gun kicks back less and a lighter one more, measured against a 3.6 kg gun; 0 = weight is ignored. Pistols are not affected.");
            RecoilConfig.RecoilForEveryRoundInLongFrames = Toggle(config, "General", "Recoil for every round in long frames", false, "When several rounds are fired within one long frame (a hitch), each round gets its own kick. Off = the game merges them into one kick, so recoil is lighter during hitches.");
            RecoilConfig.SmoothRecoilBetweenGameSteps = Toggle(config, "General", "Smooth recoil between game steps", false, "Draws your gun and camera recoil evenly between the game's 60 steps a second, so a kick does not stall at higher frame rates. It trails the game by up to 16.7 ms. Off = the game's own timing.");

            // Long gun kick
            RifleConfig.VerticalMult = Slider(config, "Long gun kick", "Upward kick", 1.2f, 0f, 10f, "Strength of the upward gun kick of long guns, scaled further by how hard the weapon kicks. 1 = the game's strength, 0 = none.");
            RifleConfig.FinalKickX = Slider(config, "Long gun kick", "Sideways kick", 1f, -10f, 10f, "Strength of the sideways gun kick of long guns, applied after everything else. 1 = the game's strength, 0 = none, below 0 = flipped.");
            RifleConfig.RearwardKickStrength = Slider(config, "Long gun kick", "Backward kick", 2.6f, 0f, 10f, "Strength of the backward kick into the shoulder, as a multiple of the weapon's own backward force. 1 = the game's strength, 0 = none.");
            RifleConfig.ConvergenceMult = Slider(config, "Long gun kick", "Muzzle return speed", 1f, 0f, 10f, "How fast the muzzle returns after a shot. Higher = snappier, and the gun climbs less in a full-auto burst. 1 = the game's speed.");
            RifleConfig.RearwardRecoveryMult = Slider(config, "Long gun kick", "Backward kick return speed", 1.2f, 0f, 10f, "How fast the backward kick returns to rest. Higher = quicker. 1 = the game's speed.");
            RifleConfig.ActiveAimVertical = Slider(config, "Long gun kick", "Upward kick in active aim", 0.7f, 0f, 5f, "Upward kick while in active aim, as a multiple of the normal upward kick. 1 = no change, below 1 = softer. Needs the Aero.FPTweak mod.");
            RifleConfig.ActiveAimRearward = Slider(config, "Long gun kick", "Backward kick in active aim", 0.75f, 0f, 5f, "Backward kick while in active aim, as a multiple of the normal backward kick. 1 = no change, below 1 = softer. Needs the Aero.FPTweak mod.");

            // Weapon types
            RifleConfig.ClassAssaultRifle = Slider(config, "Weapon types", "Assault rifles", 1f, 0f, 10f, "Recoil multiplier for assault rifles. 1 = no change, 0 = no recoil.");
            RifleConfig.ClassAssaultCarbine = Slider(config, "Weapon types", "Assault carbines", 1f, 0f, 10f, "Recoil multiplier for assault carbines. 1 = no change, 0 = no recoil.");
            RifleConfig.ClassMarksman = Slider(config, "Weapon types", "Marksman rifles", 1f, 0f, 10f, "Recoil multiplier for marksman rifles. 1 = no change, 0 = no recoil.");
            RifleConfig.ClassSniper = Slider(config, "Weapon types", "Sniper rifles", 1f, 0f, 10f, "Recoil multiplier for bolt-action and sniper rifles. 1 = no change, 0 = no recoil.");
            RifleConfig.ClassMachinegun = Slider(config, "Weapon types", "Machine guns", 1f, 0f, 10f, "Recoil multiplier for machine guns. 1 = no change, 0 = no recoil.");
            RifleConfig.ClassSmg = Slider(config, "Weapon types", "Submachine guns", 1f, 0f, 10f, "Recoil multiplier for submachine guns. 1 = no change, 0 = no recoil.");
            RifleConfig.ClassShotgun = Slider(config, "Weapon types", "Shotguns", 1f, 0f, 10f, "Recoil multiplier for shotguns. 1 = no change, 0 = no recoil.");

            // Aim kick
            RifleConfig.AimClimbEnable = Toggle(config, "Aim kick", "Aim kick", true, "Every shot also moves your real aim, upward and a little sideways, so a burst keeps climbing until you pull down. Rounds really land higher. Pistols use it too. Off = only the game's own recoil climb.");
            RifleConfig.AimClimbPerShot = Slider(config, "Aim kick", "Upward aim kick (degrees)", 0.5f, 0f, 3f, "Degrees your aim moves up per shot at full strength, before scaling by the weapon's recoil stats and attachments. Small values add up fast on full auto. 0 = none.");
            RifleConfig.SideKickPerShot = Slider(config, "Aim kick", "Sideways aim kick (degrees)", 0.35f, 0f, 3f, "Degrees your aim moves sideways per shot, scaled the same way. The direction is random on the first shot of a burst and then mostly kept. 0 = none.");
            RifleConfig.FirstShotStrength = Slider(config, "Aim kick", "First shot strength", 0.6f, 0f, 1f, "Share of the full aim kick used on the first shot of a burst. The kick builds up from this to full strength over the rounds set below. 1 = no build-up.");
            RifleConfig.ShotsToFullStrength = Whole(config, "Aim kick", "Rounds to full strength", 4, 1, 20, "The round of a burst at which the aim kick reaches full strength. 1 = full strength from the first shot.");
            RifleConfig.AimClimbRecoverSpeed = Slider(config, "Aim kick", "Aim return speed (degrees per second)", 0f, 0f, 60f, "How fast your view drifts back down after a burst, in degrees per second. Climb you already pulled down yourself is not returned twice. 0 = off: the climb stays until you pull it down.");

            // Muzzle control
            RifleConfig.CompEnable = Toggle(config, "Muzzle control", "Muzzle control", true, "Pulling the mouse down against the climb builds control: it softens the next shots, holds the sideways kick, calms the gun's recoil animation, returns the gun to rest and steadies the head shake. Works aimed and from the hip, on pistols too.");
            RifleConfig.CompVerticalReduction = Slider(config, "Muzzle control", "Upward kick reduction", 0.2f, 0f, 1f, "Share of the recoil force removed from the following shots at full control. Higher = a controlled burst stays tighter. 0 = none.");
            RifleConfig.CompSideReduction = Slider(config, "Muzzle control", "Sideways kick reduction", 0.7f, 0f, 1f, "Share of the sideways kick removed from the next shots at full control, for both the aim and the gun. 0 = none.");
            RifleConfig.CompViewmodelReduction = Slider(config, "Muzzle control", "Gun movement reduction", 0.4f, 0f, 1f, "How much of the gun's visible recoil animation is damped at full control. Higher = the gun thrashes less while you hold it down. 0 = none.");
            RifleConfig.CompReturnSpeed = Slider(config, "Muzzle control", "Gun return speed", 10f, 0f, 40f, "How fast the gun is driven back to its rest position at full control, per second. 0 = it is never actively returned.");
            RifleConfig.CompCameraReduction = Slider(config, "Muzzle control", "Head shake reduction", 0.3f, 0f, 1f, "Share of the head shake removed at full control. 0 = none.");
            RifleConfig.CompFullPullSpeed = Slider(config, "Muzzle control", "Pull speed for full control (degrees per second)", 10f, 0.5f, 90f, "How fast you must pull down, in degrees per second, to count as full control. Lower = a gentle pull already counts as full control.");
            RifleConfig.DiversionPercent = Slider(config, "Muzzle control", "Pull spent on control (percent)", 70f, 0f, 95f, "Share of your downward pull that goes into muzzle control instead of turning your view, while recoil is unresolved. At 70, pulling down 10 degrees turns your view 3 and spends 7 on the gun. 0 = off.");
            RifleConfig.CompSustainedStrength = Slider(config, "Muzzle control", "Control left in long bursts", 0.4f, 0f, 1f, "How much control is left once a burst has gone on for the number of rounds set below. 1 = as strong as on the first shot, 0 = control fades out completely in long bursts.");
            RifleConfig.CompShotsToSustained = Whole(config, "Muzzle control", "Rounds until control fades", 15, 1, 60, "The round of a burst at which control has faded down to the amount above. It fades evenly from the first shot. A burst ends after about a third of a second without firing.");
            RifleConfig.KickEffectOnControl = Slider(config, "Muzzle control", "Harder guns resist control", 2f, 0f, 3f, "How much harder-kicking guns resist muzzle control. 0 = the same control on every gun; higher = heavy kickers keep more of their recoil and light ones are easier to hold. Pistols are not affected.");

            // Head shake
            RifleConfig.ShakeEnable = Toggle(config, "Head shake", "Head shake", true, "Each shot drives your head down and you bring it back up, harder for a heavier-kicking weapon. Cosmetic only: it never changes where rounds go. Muzzle control steadies it.");
            RifleConfig.ShakeDropAmount = Slider(config, "Head shake", "Head drop (degrees)", 1.5f, 0f, 5f, "How far each shot drives your head down, in degrees. The main strength control for the head shake. 0 = no drop.");
            RifleConfig.ShakeSideSway = Slider(config, "Head shake", "Side sway (degrees)", 0.24f, 0f, 2f, "Small sideways swing of the head per shot, in degrees. The direction flips randomly from shot to shot. 0 = none.");
            RifleConfig.ShakeTilt = Slider(config, "Head shake", "Tilt (degrees)", 0.15f, 0f, 2f, "How far each shot rolls your head to the side, in degrees. A little adds weight; a lot is disorienting. 0 = no tilt.");
            RifleConfig.ShakeRecoverTime = Slider(config, "Head shake", "Recovery time (seconds)", 0.4f, 0.02f, 1.5f, "How long you take to bring your head back up after a shot, in seconds. Longer = the head hangs low through a burst.");
            RifleConfig.ShakeMaxTotal = Slider(config, "Head shake", "Most shake at once (degrees)", 2.5f, 0f, 15f, "Ceiling on the combined shake, in degrees, for a 5.56 gun; heavier rounds allow more. Keeps a fast, hard-kicking weapon from throwing your view at the sky. 0 = no limit.");
            RifleConfig.ShakeFirstShot = Slider(config, "Head shake", "First shot shake", 0.7f, 0f, 2f, "Shake strength of a fresh first shot, as a multiple of the head drop. Together with sustained fire shake it sets whether a burst eases off or builds up.");
            RifleConfig.ShakeSustained = Slider(config, "Head shake", "Sustained fire shake", 1f, 0f, 2f, "Shake strength once you are braced into the gun in a long burst, as a multiple of the head drop. Below first shot shake = it eases off, above = it builds. A shot after a pause uses the first shot value.");

            // Camera
            RecoilConfig.StabilizeViewmodel = Toggle(config, "Camera", "Steady gun in the view", true, "Keeps the gun's aim point on its non-recoiling root so the gun does not lurch on each shot. Off = the game's own behaviour.");
            RecoilConfig.CameraCoupleStrength = Slider(config, "Camera", "Camera follows the muzzle", 0f, 0f, 3f, "How much the camera follows the gun's recoil climb, for long guns and pistols. 1 = follows the muzzle 1:1, 0 = the camera stays put. Pistols climb harder, so start low.");
            RifleConfig.CameraPushDistance = Slider(config, "Camera", "Camera push distance (mm)", 60f, 0f, 150f, "How far a shot from a hard-kicking weapon pushes the camera back, aimed or from the hip, in millimetres. 0 = off.");

            // Pistols
            PistolConfig.UpRecoil = Slider(config, "Pistols", "Upward kick", 2f, 0f, 9f, "Upward muzzle flip of pistols, as a multiple of the tuned reference. 0 = none.");
            PistolConfig.SideRecoil = Slider(config, "Pistols", "Sideways kick", 1.5f, 0f, 9f, "Sideways muzzle movement of pistols, as a multiple of the tuned reference. 0 = none.");
            PistolConfig.BackRecoil = Slider(config, "Pistols", "Backward kick", 1.5f, 0f, 9f, "Backward kick of pistols into the hand, as a multiple of the tuned reference. 0 = none.");
            PistolConfig.AimKickStrength = Slider(config, "Pistols", "Aim kick", 0.5f, 0f, 5f, "Aim kick of pistols, as a multiple of the long-gun aim kick for the pistol's own recoil stats. 0 = off.");
            PistolConfig.KickLiftArm = Slider(config, "Pistols", "Lift per shot (cm)", 2f, 0f, 30f, "How far behind the right hand the pistol turns, in centimetres. Larger = the pistol and hand rise more with each shot. 0 = it turns in the hand.");
            PistolConfig.CameraUp = Slider(config, "Pistols", "Upward camera kick", 2f, 0f, 9f, "Upward camera kick of pistols, as a multiple of the tuned reference. 0 = none.");
            PistolConfig.CameraSide = Slider(config, "Pistols", "Sideways camera kick", 4f, 0f, 9f, "Sideways camera kick of pistols, as a multiple of the tuned reference. 0 = none.");
            PistolConfig.AngReturnSpeed = Slider(config, "Pistols", "Muzzle return speed", 0.5f, 0f, 9f, "How fast a pistol's muzzle returns after a shot, as a multiple of the tuned reference. Lower = smoother.");
            PistolConfig.PosReturnSpeed = Slider(config, "Pistols", "Backward kick return speed", 0.5f, 0f, 9f, "How fast a pistol's backward kick returns to rest, as a multiple of the tuned reference.");
            PistolConfig.VisualBounce = Slider(config, "Pistols", "Wobble after a shot", 1.2f, 0f, 9f, "Size of the left-right wobble of a pistol after a shot. 0 = none, 1 = the game's own.");

            // Diagnostics
            RecoilConfig.ShakeDiagnostics = Toggle(config, "Diagnostics", "Log recoil details", false, "Writes extra recoil lines to the log: weapon values, bursts, replayed rounds, hipfire penalty, head shake, aim kick and camera push. Verbose; turn on only while investigating.");
        }
    }
}

// Display hint object passed as a ConfigDescription tag. ConfigurationManager reads it by type name and field name, so only
// the field this plugin sets is declared here.
internal sealed class ConfigurationManagerAttributes
{
    // Position of the setting within its section.
    public int? Order;
}
