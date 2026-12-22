# Aero.Recoil

Recoil overhaul for SPT: your real aim climbs while you hold the trigger, and pulling the mouse down controls it. Long guns and pistols have separate recoil, with head shake and camera push on top.

## Requirements

- SPT 4.1.x (client only, nothing is installed on the server)
- Optional: Fika. The mod works with it and sends nothing extra to other players.

## Installation

Copy the `BepInEx` folder from the release archive into your SPT folder, so that the mod ends up in:

```
BepInEx/plugins/Aero.Recoil.dll
```

## Features

Almost everything has its own setting in the BepInEx configuration manager (F12).

- Aim kick: every shot moves your real aim up and a little sideways, so a burst keeps climbing until you pull it down. The first shot kicks softer and the kick builds up over the next few rounds. How hard it is depends on the weapon's recoil stats and attachments.
- Muzzle control: pulling the mouse down against the climb holds the gun. The next shots kick less, the gun moves less and the head stays steadier. It fades in long bursts, and harder-kicking guns are harder to hold. It works aimed, from the hip and on pistols.
- Long guns: upward, sideways and backward kick each have their own strength. Heavier rounds kick back harder and a heavier gun absorbs some of it. There is also a multiplier per weapon type.
- Pistols: pistol recoil is separate from long guns. The gun flips around the hand, and the wobble after a shot is adjustable.
- Head shake and camera: each shot from a long gun pushes the head down and the player brings it back up. Hard-kicking guns also push the camera back. This part is only visual and does not change where rounds go.
- Lights and lasers no longer flip the hipfire kick on guns with very high ergonomics.
- Optional, off by default: smoother recoil at high frame rates, and a kick for every round when the game hitches.

## Compatibility

- Do not use it together with other recoil mods.
- With Aero.FPTweak installed, active aim also softens the recoil.

## Multiplayer (Fika)

Fika is optional. The mod sends nothing to other players.

## License

MIT, see `LICENSE`.
