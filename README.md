# Rucksacks

RimWorld 1.6 mod adding colonist-wearable rucksacks with tactical gizmo actions, deployed gear, and selected hostile AI support.

## Included Rucksacks

- Medical carry rucksack: straps another allied humanlike pawn to the wearer after a short job. The carrier receives a move speed penalty while carrying, and the passenger stays spawned on the map so a conscious drafted passenger can still use weapons from the carrier's position.
- Portable shield rucksack: deploys through a building-placement style preview into a rotatable 1x3 pass-through cover building. Right-click the deployed shield with a colonist to pack it back into a wearable rucksack.
- Breaching rucksack: deploys a shaped charge onto a structure. Right-click the deployed charge with a colonist to arm a five second countdown, or pack an unarmed charge back into a wearable rucksack. Nearby drafted and undrafted colonists are forced out of the blast radius while it counts down.
- Cryo rucksack: single-use emergency stasis pack. It auto-fires when the wearer is downed and near death from blood loss, and can also manually freeze the wearer or another humanlike pawn.
- Drone rucksack: carries a reloadable three-drone magazine. The wearer deploys one drone at a time, then the selected drone can be ordered to attack a target, races into it, and detonates on impact or when shot down. Idle drones can be packed back into a worn drone rucksack.
- Auto-turret rucksack: mounts a carried or equipped ranged weapon onto the rucksack. The mounted weapon contributes mass and market value to the rucksack, can be recovered from a dropped rucksack, and automatically engages hostile pawns and hostile attackable structures. Forced hostile targets clear when they stop being active threats.
- Decoy rucksack: launches a target decoy to draw hostile fire, with recharge and dismiss controls.
- Triage rucksack: carries a limited medicine reserve for emergency stabilization and can be reloaded from medicine.
- Nanomender rucksack: carries steel and fabric reserves and automatically spends them to repair the wearer's damaged apparel.
- Relay rucksack: projects a short-range combat relay link to nearby colonists.

## Hostile AI

Hostile pawns can use selected rucksack behavior instead of carrying dead gear. Raiders can generate and use an auto-turret weapon, launch decoys, deploy shields, deploy and launch drones, and place/arm breaching charges when useful.

## Damage behavior

The mod uses Harmony to adjust pawn damage before it is applied. Rear ranged hits against a pawn wearing the undeployed portable shield rucksack are reduced, and rear ranged hits against a pawn carrying someone in the medical rucksack are split so the strapped passenger takes most of the damage while the carrier takes the remainder.

## Combat Extended

Combat Extended is supported through a conditional XML patch. When CE is active, rucksacks use CE bulk stats, occupy the CE backpack layer, appear in the loadout category, and use CE's backpack apparel extension. The breaching charge and kamikaze drone swap to CE explosive and fragment comps so detonation uses CE explosive damage, armor penetration, fragmentation, and directional blast handling. The auto-turret rucksack also integrates with CE line-of-fire, fire mode, target mode, and ammo behavior.

## Build

```sh
dotnet build .vscode/mod.csproj
```

The built assembly is written to `1.6/Assemblies/Rucksacks.dll`.
