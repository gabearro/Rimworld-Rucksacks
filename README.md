# Rucksacks

RimWorld 1.6 mod adding colonist-wearable rucksacks with timed gizmo actions.

## Included Rucksacks

- Medical carry rucksack: straps another allied humanlike pawn to the wearer after a short job. The carrier receives a move speed penalty while carrying, and the passenger stays spawned on the map so a conscious drafted passenger can still use weapons from the carrier's position.
- Portable shield rucksack: deploys through a building-placement style preview into a rotatable 1x3 pass-through cover building. Right-click the deployed shield with a colonist to pack it back into a wearable rucksack.
- Breaching rucksack: deploys a shaped charge onto a structure. Right-click the deployed charge with a colonist to arm a five second countdown; nearby drafted and undrafted colonists are forced out of the blast radius while it counts down.
- Drone rucksack: carries a reloadable three-drone magazine. The wearer deploys one drone at a time, then the selected drone can be ordered to attack a target, races into it, and detonates on impact or when shot down. Idle drones can be packed back into a worn drone rucksack.

## Damage behavior

The mod uses Harmony to adjust pawn damage before it is applied. Rear ranged hits against a pawn wearing the undeployed portable shield rucksack are reduced, and rear ranged hits against a pawn carrying someone in the medical rucksack are split so the strapped passenger takes most of the damage while the carrier takes the remainder.

## Combat Extended

Combat Extended is supported through a conditional XML patch. When CE is active, rucksacks use CE bulk stats, occupy the CE backpack layer, appear in the loadout category, and use CE's backpack apparel extension. The breaching charge and kamikaze drone swap to CE explosive and fragment comps so detonation uses CE explosive damage, armor penetration, fragmentation, and directional blast handling.

## Build

```sh
dotnet build .vscode/mod.csproj
```

The built assembly is written to `1.6/Assemblies/Rucksacks.dll`.
