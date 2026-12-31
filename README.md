# Rucksacks

![Rucksacks](About/Preview.png)

**Combat Extended compatible.** [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) is the only required mod. Supports RimWorld 1.6 and 1.7.

Originally, I just wanted a way for a pawn to strap another pawn to their back and haul them out of battle without having to put their gun away.

After that I kept adding more rucksacks as they made sense to me. There are ten now.

[Source code](https://github.com/gabearro/Rimworld-Rucksacks/tree/master/Source) · [Workshop description](docs/Workshop.txt) · [Gallery](docs/README.md) · [Artwork](Artwork/README.md) · [Report a bug](https://github.com/gabearro/Rimworld-Rucksacks/issues)

## Using a local copy

Copy `About`, `LoadFolders.xml`, `Textures`, `1.6` and `1.7` into a single
`Rucksacks` directory in RimWorld's `Mods` folder. Load Harmony first. If you
use Combat Extended or Vehicle Framework, load them before Rucksacks. With both enabled,
load Vehicle Framework before Combat Extended. Use only one local or
Workshop copy at a time.

Rucksacks have their own apparel slot. The mod uses RimWorld’s pack rendering
for that slot so each rucksack follows the wearer’s body type and facing.
[See the equipped views](docs/README.md).

![Where to make each rucksack](docs/Crafting.png)

## Included Rucksacks

- Medical carry rucksack: straps another allied humanlike pawn to the wearer after a short job. The carrier receives a move speed penalty while carrying, and the passenger stays spawned on the map so a conscious drafted passenger can still use weapons from the carrier's position.
- Portable shield rucksack: deploys through a building-placement style preview into a rotatable 1x3 pass-through cover building. Right-click the deployed shield with a colonist to recover the original wearable rucksack by packing it. Vanilla deconstruction is disabled.
- Breaching rucksack: deploys a shaped charge onto a structure. Right-click the deployed charge with a colonist to arm a five second countdown, or pack an unarmed charge back into a wearable rucksack. The arming pawn, nearby same-faction allies, and player pawns are forced out of the blast radius while it counts down.
- Cryo rucksack: single-use emergency stasis pack. It auto-fires when the wearer is downed and near death from blood loss, and can also manually freeze the wearer or another humanlike pawn. Other health conditions, immunity, and needs pause while the stasis thaws, and toxic environmental exposure is blocked until thaw. Thaw frostbite strikes distinct, still-present extremities rather than repeatedly damaging the same part. Wake-up exhaustion empties the Rest need when the pawn has one.
- Drone rucksack: carries a reloadable three-drone magazine. The wearer deploys one drone at a time, then the selected drone can be ordered to attack a target, races into it, and detonates on impact or when shot down. Attacks can be stopped or retargeted before detonation. Idle drones can be packed back into a worn drone rucksack.
- Auto-turret rucksack: mounts a carried or equipped ranged weapon onto the rucksack. The mounted weapon contributes mass and its independent market value to the rucksack, can be recovered from a dropped rucksack, and automatically engages hostile pawns and hostile attackable structures. Biocoded guns only work for their coded wearer, including after equipment changes. Forced hostile targets clear when they stop being active threats.
- Decoy rucksack: launches a target decoy to draw hostile fire, with recharge and dismiss controls.
- Triage rucksack: carries a limited medicine reserve for emergency stabilization and can be reloaded from medicine.
- Nanomender rucksack: carries steel and fabric reserves and automatically spends them to repair the wearer's damaged apparel.
- Relay rucksack: projects a short-range combat relay link to nearby colonists, adding 3 percentage points of shooting accuracy and reducing aiming delay by 20%.

## Reload Supplies

Triage and nanomender rucksacks have a per-pack reload-supplies filter, retained
across save/load and equipment changes. Triage defaults to medicine no pricier
than industrial medicine; nanomenders default to steel and cloth. Premium
supplies require opt-in. Automatic reload work and reload commands choose
cheaper allowed supplies before using distance as a tiebreaker. Inventory
reloads also honor the filter and prefer cheaper carried supplies.

Automatic triage reloads only consume whole medicine refills that fit in the
reserve. Manual reloads can still top off a single remaining charge slot.
Triage and nanomender passive effects only spend already-loaded charges. Refills
use timed reload work or the Reload command, including supplies in inventory;
passive scans never interrupt the wearer's current job to refill. Reloads consume
no more than the quantity requested when the job started, even if passive effects
spend more charges during the wait.
All three reload jobs retain the original backpack through save/load and stop if
it is removed, destroyed, or transferred. Older saved reload jobs without that
reference cancel safely and must be ordered again. Forced right-click nanomender
reloads can top off reserves above the automatic threshold, just like Reload;
they still respect the pack's allowed-supplies filter.

Empty drone packs can automatically reload from pods in the wearer's inventory.
Inventory reloads stop if the supply leaves the wearer's inventory. Ground
supplies must remain immediately reachable and reserved by the current reload
job before they can be consumed.
Mounted medical passengers can reload drone, triage, and nanomender rucksacks
from their own inventory without dismounting. They cannot fetch ground supplies
or use another pawn's inventory, including the carrier's. Forced reload orders
retain this restriction.
Reload-pod production bills use the game's normal map, stockpile, item-validity,
and include-equipped counting options.

## Deployment And Travel

Deployment jobs retain their original backpack through queuing and save/load,
and stop if it is removed, destroyed, transferred, or replaced. Older saved
deployment jobs without a source-pack reference cancel safely and must be ordered
again. Portable
shields and breaching charges retain the original apparel item through deployment
and save/load, preserving taint, dye, style, quality, and component state. Repacking
applies deployed damage to the recovered pack. Older deployed objects retain their
saved quality and health when repacked.
Packing-and-wearing marks the recovered item as forced apparel, matching a manual
Wear order so outfit rules do not immediately remove it.
Generated fallback breaching charges use the same recovery definition and pack
time as their XML counterparts, retaining the original apparel when available.

Manual cryo targeting and jobs remain bound to the original worn pack. Removing
or replacing it cancels the action without consuming the replacement. The target
must remain valid and within touch range at completion. Old saved cryo jobs that
lack a source-pack reference cancel safely and must be ordered again.

Shield deployment only selects the new shield when its player-controlled wearer
is still selected on the current map. Raider and off-screen deployments leave
the player's selection unchanged.

Medical passengers released off-map stay owned by their caravan or transport
carrier; deferred releases complete when the carrier returns to a map. Mounted
passenger visuals are restored after loading. Turret casters follow wearer faction
changes, and launched decoys retain their launch map, faction, and lifetime even
if their launcher leaves or dies.

Entering a caravan unstraps medical passengers into the normal caravan roster,
including when only the carrier was selected. Passenger-first and carrier-first
selection orders are supported without leaving passengers in the carrier's hands.
Vehicle and transport passengers retain their existing stored-travel behavior.
Before storing a medical passenger, hand-carried items move to inventory when
possible or are placed safely on the departure map. Hand-carried pawns are never
put in inventory. Vehicle boarding is rejected when passenger storage cannot be
prepared safely; unexpected transfer failures release the passenger with a warning.
Medical passengers cannot themselves carry another passenger, and mounted or
currently restrained pawns cannot begin another carry. Legacy nested chains are
unstrapped at the outer mount on returning to normal map carrying, preserving
the original inner carrier/passenger pair.
Mounted relationships are also revalidated when factions or hostility change.
Conscious passengers who become actively hostile are released, as are passengers
whose carrier can no longer use the pack during a mental break. Ordinary prisoners,
downed prisoners, and nonviolent passenger mental states retain valid carrying.
Stored transport passengers are revalidated after returning to the map.
Drafted mounted passengers fire automatically from the carrier's position while
Fire At Will is enabled. Explicit attack and reload jobs keep control; prisoners,
incapacitated passengers, and temporary strap locks do not auto-fire.
Cryo stasis also pauses caravan needs handling and both gene tick paths, so
frozen or thawing members do not consume food, drugs, or hemogen, or advance
gene-driven healing until stasis ends. The thaw timer continues.

Dismounting a turret weapon or removing its hidden mount cancels active bursts
before clearing the caster. Recovered guns cannot resume a stale burst, and
interrupted single-use weapons retain the game's normal consumption behavior.
Hold Fire, target loss, and biocoding changes use the same consumption cleanup.
Burst weapons start their full recovery cooldown after the final shot, not while
the burst is still firing.
Mount-menu actions recheck that the original pack is still intact and worn before
removing a gun from equipment or inventory.
Mounted weapons keep their normal component ticking, including timed effects,
without advancing firing verbs twice. Hold Fire and invalid targets still cancel
bursts before component ticks can fire another shot.

Automatic turret targeting skips dormant structures and sleeping mechs, matching
vanilla target eligibility. Forced attacks can still deliberately engage them.
Forced objects that become hostile acquire persistent threat history; they stop
being targeted if hostility later ends. Objects that remain neutral can still be
attacked deliberately.
Ordinary destruction of a worn turret pack recovers its gun at the wearer's
captured location. Failed placement falls back to inventory or a saved map-held
retry queue. Explicit Vanish cleanup retains its existing destruction behavior.

Drones pass through open doors but cannot cross closed doors, including doors
that close after a route is planned. Path steps respect door and wall corners.
Pass-through shields, cover, and fences remain traversable using the same normal
walkability grid as drone pathfinding; impassable terrain still blocks movement.
Blocked paths are replanned normally; if no route or valid detonation remains,
the drone returns to idle and can be retargeted or packed instead of circling forever.
Drone missions track whether their target was hostile. Downing or capturing that
target, or ending hostility, cancels the mission before movement or detonation.
Deliberate forced attacks on neutral objects remain valid, including after loading.
The Stop attack command leaves the deployed drone idle without consuming it or
refunding an extra drone to the magazine.
Drone recovery rejects hostility in either direction, including hostility that
begins during packing. Friendly and non-hostile abandoned drones remain recoverable.

Breaching-charge evacuation chooses destinations outside every armed charge's
configured danger radius. Overlapping charges preserve a shared safe escape job;
a newly armed charge only forces replanning when that destination becomes unsafe.

Manual and automatic nanomender repairs share the configured repair cooldown.
The Mend command is disabled while recharging. Idle scans remain throttled without
blocking manual repairs when new damage appears.

## Hostile AI

Hostile pawns can use selected rucksack behavior instead of carrying dead gear. Raiders can generate and use an auto-turret weapon, launch decoys, deploy shields, deploy and launch drones, and place/arm breaching charges when useful.

When a drone mission ends without detonation, raiders retarget their idle drone
or retrieve it through the normal packing job if reachable. Retrieval also works
without a nearby enemy and does not restart an already-running packing job.

Offensive backpack deployments do not interrupt fleeing, map-exit duties, or
breaching-charge evacuation. Breaching packs can target valid nearby enemy
structures even when no standing enemy pawn is nearby.

## Damage behavior

The mod uses Harmony to adjust pawn damage before it is applied. Rear ranged hits against a pawn wearing the undeployed portable shield rucksack are reduced, and rear ranged hits against a pawn carrying someone in the medical rucksack are split so the strapped passenger takes most of the damage while the carrier takes the remainder.

Rear-hit direction uses the recorded damage angle, falling back to the attacker's
position only when no angle is available. Moving after firing does not change
which side of the victim a projectile hits.

Vanilla drone fragments use ranged bullet damage, retaining their configured
damage and penetration while allowing shield belts and rear protection to work.
Cryo frostbite only selects fingers, toes, ears, and noses by exact body-part
name, never similarly named vital organs such as the heart.

## Combat Extended

Combat Extended is supported through a conditional XML patch. When CE is active, rucksacks use CE bulk stats, occupy the CE backpack layer, appear in the loadout category, and use CE's backpack apparel extension. The breaching charge and kamikaze drone swap to CE explosive and fragment comps so detonation uses CE explosive damage, armor penetration, fragmentation, and directional blast handling. The auto-turret rucksack also integrates with CE line-of-fire, fire mode, target mode, and ammo behavior.

Mounted weapons contribute their full CE Bulk to both worn and carried rucksacks.
Mounting, dismounting, and consuming a mounted weapon refresh CE inventory totals.
Mounted CE weapons expose fire-mode selection, magazine counts, ammunition
selection, and manual reloads. Selecting carried ammunition starts a timed
change, refunding the old rounds through CE's normal unloading behavior. Manual
reloads work under Hold Fire and support top-offs and one-round-at-a-time loading.
Downing the wearer or a mental break cancels an unfinished manual reload.
Already-loaded mounted weapons can still fire autonomously while the wearer is
downed, as in vanilla; empty magazines cannot reload until the wearer recovers.
CE ammunition ownership follows the wearer during shot preparation, bursts,
and post-shot inventory updates, while aiming and projectiles retain the hidden
turret caster. Magazine-less weapons can draw ammunition from the wearer's
inventory; normal equipped and inventory weapons retain CE's native ownership.

## Build

```sh
dotnet build .vscode/mod.csproj
```

The built assembly is written to `1.6/Assemblies/Rucksacks.dll`.

For RimWorld 1.7, build against the installed Waylith game assemblies:

```sh
dotnet build Rucksacks.1.7.csproj -c Release
```

The project defaults to the standard Steam library on macOS. For a different
library, set `SteamAppsPath` in a local `Rucksacks.local.props` file next to the
project. This file is ignored by Git. Set `GameManagedPath` and
`HarmonyAssemblyPath` separately if the game and Harmony are in different
libraries or you use a different OS.

```xml
<Project>
  <PropertyGroup>
    <GameManagedPath>/path/to/directory/with/Assembly-CSharp.dll</GameManagedPath>
    <HarmonyAssemblyPath>/path/to/1.7/Assemblies/0Harmony.dll</HarmonyAssemblyPath>
  </PropertyGroup>
</Project>
```

You can also pass these properties on the command line with `-p:GameManagedPath=...`
and `-p:HarmonyAssemblyPath=...`.
The 1.7 assembly is AnyCPU for the native ARM64 runtime. `LoadFolders.xml` selects
one version's content and assembly, with shared textures at the mod root.
The Combat Extended apparel extensions mark the packs as soft armor, retaining
their existing armor ratings while allowing CE's fabric damage handling.

## Workshop package

Run `python3 Tools/release.py` from the project directory to create a clean
`dist/Rucksacks` directory. Supply a different output path for the next build.
The tool leaves existing outputs intact. With a populated NuGet cache,
`python3 Tools/release.py --offline` uses only local dependencies.

Both versions are rebuilt in Release mode. The test runner checks all class
references in the definitions and patches against the packaged DLLs before
running the regression suite. The output contains only runtime files and
preserves `About/PublishedFileId.txt` when present. Keep the ID from the first
Steam upload in the project for updates. Copy for the listing is in
[docs/Workshop.txt](docs/Workshop.txt).

## Verification

```sh
dotnet run --project Tests/Rucksacks.RegressionTests.csproj
```

See [Tests/README.md](Tests/README.md) for regression-test scope and the in-game
verification checklist, including Combat Extended reload timing.
