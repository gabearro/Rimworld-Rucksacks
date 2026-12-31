# Rucksacks

![Rucksacks](About/Preview.png)

**Compatible with Combat Extended (CE).** [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) is the only required mod. The mod supports RimWorld 1.6 and 1.7.

One of your pawns goes down in a firefight. You send another one to help. Now you've got two pawns out in the open, and the one still standing has both hands full.

I just wanted the rescuer to be able to shoot back. That's why I made the medical carry rucksack.

After that, I kept adding rucksacks whenever I thought of something else my pawns could use. Somehow I ended up with ten.

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867117092) · [Gameplay GIFs](docs/README.md#gameplay) · [Pack guides](docs/README.md#pack-guides) · [Source code](Source) · [Artwork](Artwork/README.md) · [Report a bug](https://github.com/gabearro/Rimworld-Rucksacks/issues)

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

## The ten rucksacks

### Getting your pawns home

- **Medical carry** — Strap a colonist or prisoner to your pawn's back. The rescuer moves more slowly but can still shoot. The passenger stays on the map, so a drafted colonist who's fit to fight can shoot from the rescuer's position too. The passenger takes most of the damage from shots to the rescuer's back.
- **Triage** — The pack stabilizes bleeding allies within 7 tiles and in the wearer's line of sight. It starts with the pawn who's losing blood the fastest. You can also choose a patient with **Triage target**. The pack holds 6 charges, and each unit of medicine restores 2.
- **Cryo** — Freeze the wearer or another humanlike pawn to stop blood loss. The pack can activate on its own if the wearer goes down and is about to bleed out. Each pack works once. While the pawn is frozen, health conditions, immunity and needs pause, and the pawn is protected from toxic exposure. Tending speeds up the thaw. The pawn wakes up exhausted, with hypothermia and frostbite. Frostbite affects separate extremities, and the pawn's Rest bar empties if they have one.

### Cover and decoys

- **Portable shield** — Rotate the preview before placing the shield. The deployed shield provides cover three tiles wide, and pawns can walk through it. Select a colonist and right-click the shield to recover the original rucksack. The standard deconstruction command is disabled. A folded shield reduces damage from shots to the wearer's back.
- **Decoy** — Launch a target decoy to draw enemy fire for up to 30 seconds. You can dismiss it early, and enemies can destroy it. The pack recharges automatically.

### Charges and drones

- **Breaching** — Attach a shaped charge to a wall or another structure. Select a colonist and right-click the charge to arm it or pack it back up. Arming starts a five-second countdown. The pawn who armed the charge, nearby allies of the same faction and player-controlled pawns move out of the blast radius.
- **Drone** — Each pack holds 3 kamikaze drones. Deploy one at a time and choose **Attack target**. The drone explodes on impact or if it gets shot down. Use **Stop attack** to leave it idle, then choose another target or use **Recall drone** to send a pawn to collect it. A drone reload pod refills the pack.

### Guns, repairs and a radio

- **Auto-turret** — Mount a gun from the wearer's inventory or use their equipped weapon. The turret automatically fires at hostile pawns and structures it can attack. It drops a forced target when that target stops being a threat. A biocoded gun only works for its owner, even if the rucksack changes hands. The gun adds its mass and market value to the pack. You can recover the gun from a dropped pack.
- **Nanomender** — Load the pack with steel and fabric. It uses those supplies to repair the wearer's clothes and armour automatically.
- **Relay** — The relay starts enabled. It increases shooting accuracy by 3 percentage points and reduces aiming delay by 20% for colonists within 12 tiles.

## Reload supplies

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

## Deployment and travel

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

Raiders can arrive with a gun mounted on a shoulder turret and use it in combat. They can also launch decoys, put up shields, send drones after your pawns and place and arm breaching charges.

When a drone mission ends without detonation, raiders retarget their idle drone
or retrieve it through the normal packing job if reachable. Retrieval also works
without a nearby enemy and does not restart an already-running packing job.

Offensive backpack deployments do not interrupt fleeing, map-exit duties, or
breaching-charge evacuation. Breaching packs can target valid nearby enemy
structures even when no standing enemy pawn is nearby.

## Damage behavior

The mod uses Harmony to adjust damage from ranged attacks that hit a pawn from behind. A folded shield reduces that damage by 55%. With a medical carry rucksack, the passenger takes 80% of the damage and the rescuer takes the remaining 20%.

Rear-hit direction uses the recorded damage angle, falling back to the attacker's
position only when no angle is available. Moving after firing does not change
which side of the victim a projectile hits.

Vanilla drone fragments use ranged bullet damage, retaining their configured
damage and penetration while allowing shield belts and rear protection to work.
Cryo frostbite only selects fingers, toes, ears, and noses by exact body-part
name, never similarly named vital organs such as the heart.

## Combat Extended

When Combat Extended is active, a conditional XML patch puts rucksacks in the CE backpack slot and loadout category. They use CE's bulk stats and backpack apparel extension. Breaching charges and kamikaze drones use CE's rules for explosive damage, armour penetration, fragmentation and blast direction. The shoulder turret uses CE's line-of-fire checks, fire modes, targeting modes and ammunition system.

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
