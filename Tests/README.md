# Regression Checks

Run from the repository root with a .NET 10 or newer SDK:

```sh
dotnet run --project Tests/Rucksacks.RegressionTests.csproj
dotnet build .vscode/mod.csproj
```

The checks compile selected production methods with Roslyn against small game-type
stand-ins. Cryo tick/exposure patches, the reload timer, packed-apparel storage,
passenger-release ownership handling, rear-damage handling, and the mounted-weapon value stat part are
source-linked directly. Reload supply-access checks and all three reload job
drivers are also source-linked, using lightweight toil and reservation stand-ins.
The cryo targeter and its job driver are source-linked, with the production
activation method checked against source-pack identity, target changes, contact,
and preserved automatic self-freeze behavior. Reload checks also cover requested
quantity limits when deficits change during the wait, timed passive refills,
and loaded CE firing versus reload eligibility while downed.
Reload source-identity checks exercise all three production job drivers against
removed, destroyed, transferred, and replaced apparel; restored job targets and
legacy jobs without source targets are covered. Mount callbacks are checked with
both equipped and inventory guns, and drone recovery rechecks hostility before
granting a charge. Forced mending eligibility is checked on both sides of the
automatic threshold without bypassing allowed-supply rules.
Mounted-weapon recovery, its saved map queue and destruction prefix, and CE
weapon-control reflection helpers are also source-linked.
Passenger storage checks exercise occupied hands, inventory and ground fallback,
failed preflight and transfer rollback, nested vehicle callbacks, and arrival.
Mounted-weapon checks cover normal, rare, long, and never tick modes, component
timers, duplicate callbacks, burst cancellation, and self-destruction. Turret
threat-history checks cover neutral-to-hostile-to-friendly transitions and saving.
All four deployment job drivers and their source-identity helper are source-linked.
They cover queuing, reconstructed jobs, removed/replaced/transferred packs, legacy
orders, late completion callbacks, and preserved placement/attack targets.
Passenger automatic fire and its carried-wait driver are source-linked, covering
Fire At Will, prisoners, incapacitation, busy weapons, explicit orders, invalid
targets, and the scan cadence. Caravan stasis tests exercise the needs guard while
thawing continues, then verify consumption resumes after removal.
Both gene tick patches are source-linked and exercised through frozen and thawing
stages on and off the map, including resumed gene effects and hemogen drain.
Shield eligibility and all shield/charge recovery and arming jobs are source-linked.
They reject one-sided hostility before reservation, during work, and at final
transfer, preserving the original pack. A stale shield menu rechecks on click.
Drone tests combine production death/detonation methods with both versions' XML
and a native lethal-damage callback model. The old configuration reproduces two
blasts; the corrected configuration preserves a single blast, launcher ownership,
shrapnel invocation, source cleanup, and the separate CE detonation path.
Caravan passenger reconciliation and its AddPawn postfix are source-linked,
with a caravan stand-in that preserves native hand-snapshot/despawn ordering.
They cover target retention, approach-job guards, grid registration, safe supply
defaults and ranking, health-tick isolation, reload completion/save state, faction
evacuation, damage attribution, passenger ownership, original-apparel recovery,
deployment invalidation, caster factions, inventory reloads, decoy landing,
visual-follow registration, decoy threat contracts, drone contact/visibility,
weapon biocoding, independent weapon valuation, CE bulk/cache handling, and
localization keys. Additional checks cover burst teardown and single-use weapon
consumption, relay accuracy scaling in both versions, hostile retreat and
evacuation guards, structure-only breaching, and distinct thaw-damage targets.
The drone path fixture counts the current cell and checks the final step on
approach to a building. The charge placement fixture checks both item and
faction-capable definitions while retaining the target structure.
They also exercise Hold Fire/target-loss/biocoding burst cancellation, post-burst
cooldowns and restored burst state, closed-door/corner path validation, recorded
damage direction, and whole-medicine automatic reloads versus manual top-offs.
Recovery checks also exclude vital organs from thaw damage, abort unreachable
drone missions, verify normal-speed rerouting, exercise ranged fragment damage
against rear defenses, preserve unrelated selections during shield deployment,
and restore forced wear when shields or charges are repacked and equipped.
Medical and packing checks cover contact-only strap locks, hostile passenger
rejection, interrupted-lock cleanup, effective bleeding eligibility and ranking,
native apparel compatibility delegation, rejected wear attempts, and recovery
rollback when neither inventory nor ground placement succeeds.
Needs checks cover frozen and thawing stages, already-starving patients, ongoing
thaw ticks, resumed needs after thaw, and real wake-up Rest exhaustion. Reload
checks exercise inventory loss, transfer to another pawn, missing or wrong-job
reservations, lost contact, changed maps, disallowed supplies, and incapacitation.
Turret checks cover stale and invalid apparel coordinates during destruction,
inventory and map-queue recovery fallbacks, dormant automatic targets versus
forced attacks, native CE fire modes, stale menus, timed ammunition changes,
round refunds, top-offs under Hold Fire, restored reload deadlines, and
one-round-at-a-time loading with ammunition disabled.
Caravan checks cover carrier-only, carrier-first, passenger-first, occupied-hand,
already-added, and rejected-transfer cases, including native world-registration
timing and unmount cleanup. Off-map unmounts skip map job selection, and native
hand-carried pawns still join the roster alongside medical passengers. Drone
checks cover pass-through cover, normal versus fence-blocked grids, impassable
terrain, fog, path-node consumption, and corners.
Mending checks cover repeated clicks, automatic/manual cooldown sharing, inventory
consumption guards, restored deadlines, and idle scans that do not block manual
repairs. Passenger release text, mount-source labels, and the CE line-of-fire
fallback are checked for keyed localization in both versions.
Additional checks reject nested carriers and conflicting strap locks, preserve
empty medical packs on passengers, and release legacy outer mounts without
breaking the original inner pair. Hostile drone checks exercise retargeting,
recovery with and without enemies, busy/reserved/inaccessible drones, packing
completion, magazine restoration, and retreat/evacuation/player-control guards.
The generated fallback charge's production initializer is compared with both XML
versions and exercised through packing eligibility and original-apparel recovery.
The CE ammunition-owner patch is source-linked and exercised through getter
discovery, absent CE accessors, magazine/burst callbacks, inventory-fed shot
preparation and consumption, ammo-disabled firing, and invalid mount contexts.
Passenger reload checks exercise the production job whitelist, supply validation,
triage/mending map selection, and all three reload drivers, including ownership
loss during the wait. Both shield definitions explicitly disable deconstruction
while preserving their timed packing path.
Drone transition checks cover hostility loss, downing/death, capture, fog, map
changes, stop/retarget commands, path cleanup, pre-impact cancellation, and saved
versus legacy target history. Joint evacuation checks exercise production charge
collection and destination selection across overlapping and newly armed charges,
different radii, unavailable hazards, repeated pulses, and unreachable cells.
Mounted relationship checks execute maintenance and release cleanup after berserk,
prison-break and faction transitions, recruitment, downed-prisoner recovery, and
transport return, preserving valid nonviolent passengers and unrelated jobs.
They do not replace tests inside RimWorld or Combat Extended.

## Package checks

The release tool also passes `--check-package <mod directory>` to the test
runner. This reads both DLLs using PE metadata and checks the custom classes
named in the XML against each assembly. It catches a stale DLL paired with
newer definitions, including the mounted gun market value stat part.
The checks also verify the pack rendering patch, all ten custom-layer entries,
the five body scales and the three directional sprites per pack. The game
mirrors the east view for west. For a graphical check, use the
[optional capture helper](../Artwork/Tools/Capture/README.md).

Verify that Rucksacks initializes with only Harmony and the base game, with
each optional integration separately and with both together. The optional
patches must skip Harmony processing when no applicable method exists.

## In-Game Checks

- Shoot a deployed drone down without CE. Confirm one blast, one shrapnel burst,
  and launcher attribution. Repeat with an impact, a saved-and-loaded drone, and
  CE enabled; CE should retain its own single explosion and fragmentation.
- Freeze a sanguophage on the map and in a caravan. Hemogen and gene-driven
  healing must remain paused throughout frozen and thawing stages, while the
  thaw timer advances. Verify normal gene processing resumes after thawing.
- Attempt to pack a hostile shield or unarmed charge, and to arm a hostile
  charge. The actions must be blocked. Change relations during approach, packing,
  and after opening a shield menu; no stale callback should transfer or arm it.
  Friendly and neutral salvage must still preserve the original backpack.
- Launch a drone at a hostile pawn, then down or capture the target before impact.
  Confirm the drone stops without detonating. Repeat with faction peace, with a
  forced neutral object across save/load, and with Stop attack and retargeting
  mid-flight. Confirm the stopped drone can be packed without adding extra drones.
- Arm two overlapping breaching charges with staggered countdowns. Confirm nearby
  pawns sprint to a destination outside both danger zones without alternating
  orders. Arm another charge covering that destination and confirm replanning.
- Carry a conscious pawn who becomes berserk, a prisoner who starts escaping, and
  a pawn whose faction changes. Confirm invalid passengers are unstrapped, normal
  jobs resume, and the carrier's movement penalty clears. Ordinary prisoners,
  recruitment, downed hostile prisoners, and nonviolent passenger mental states
  should retain valid carrying. Repeat an invalid relationship after transport.
- With CE enabled, fire a mounted magazine weapon through a full burst and a
  magazine-less inventory-fed weapon until its carried ammunition runs out.
  Confirm rounds are consumed, CE inventory totals update, the wearer keeps
  their current job, and no missing-wielder errors appear. Repeat without CE
  and confirm normal startup and vanilla mounted firing.
- Deploy a portable shield, confirm vanilla deconstruction is unavailable, and
  pack it. Confirm the original rucksack, quality, hit points, and forced-wear
  state are recovered. Repeat after saving and loading.
- Mount a conscious non-prisoner passenger with each reloadable rucksack and
  supplies in their own inventory. Order a reload while the carrier moves and
  confirm completion without dismounting. Repeat with only ground supplies,
  supplies in the carrier's inventory, and supplies transferred away mid-wait;
  confirm rejection/interruption without consuming inaccessible supplies.
- With A carrying B, try to strap A onto C. Confirm rejection without releasing
  B. Repeat with an empty medical pack on A, which should remain allowed. Load an
  old nested chain and confirm only the outer mount is released on the map.
- Let a raider drone lose its target or route. Confirm retargeting or normal
  packing, no restart of the packing job every AI interval, and reuse of the
  recovered magazine. Repeat after enemies disappear and while the raider flees.
- Exercise a generated fallback breaching charge in an isolated dev setup.
  Confirm an unarmed charge packs into its original apparel with normal timing,
  while an armed charge remains un-packable.
- Form a caravan with a medical passenger, selecting only the carrier, both pawns
  carrier-first, and both passenger-first. Confirm both appear in the caravan
  roster, no passenger remains in hands, the carrying penalty clears, and health,
  food, save/load, and map return work like normal caravan members.
- Send a drone through a deployed portable shield and other pass-through cover.
  Repeat beside corners, fences, closed/open doors, and unwalkable terrain.
- Click Mend repeatedly, then let automatic repair run. Confirm both share one
  cooldown and blocked clicks consume nothing. Save/load during recharge; also
  damage previously intact apparel after an idle scan and manually repair it.
- Switch languages and inspect the passenger release command, equipped/inventory
  mount options, and a CE no-line-of-fire rejection.
- Force a turret to attack a neutral item or building. Confirm lock-on, warmup,
  and firing complete. Down, capture, or move a hostile target out of range and
  confirm the target clears, including during a burst.
- Order shield packing, charge packing, and charge arming from several cells
  away. Confirm approach succeeds; interrupt the job or remove its target.
- Move a mounted turret and an attacking drone, then destroy or despawn them.
  Confirm no grid-related errors or invisible leftovers occur.
- Check fresh and old-save triage/nanomender reload policies. Confirm expensive
  supplies are excluded by default, opted-in supplies work, cheaper allowed
  supplies take precedence, and the policy survives save/load and unequipping.
  Check both inventory reloads and automatic hauling jobs.
- Freeze a diseased and bleeding pawn. Confirm disease severity, immunity,
  injuries, and health timers pause while thawing advances. Tend the stasis,
  save/load during thaw, and confirm normal health ticking resumes on removal.
- In CE, empty a slow-reloading mounted weapon. Confirm no ammunition is consumed
  until reload completion, normal reload modifiers apply, and a save/load does
  not complete the reload early. Repeat with ammunition disabled and a weapon
  reloaded one round at a time. Unequip or down the wearer during reload.
- Let a raider deploy a breaching charge near allies. Confirm the breacher and
  nearby allies retreat, player-pawn safety behavior remains, and already-safe
  pawns are not interrupted.
- Detonate a player drone on impact and by shooting it down. Confirm damage is
  attributed to the launcher rather than the target or the pawn shooting it down.
- Remove or destroy a shield, breaching, drone, or decoy backpack while its
  deployment job is running. Confirm deployment stops without spawning anything
  or consuming another pack's charges. Repeat after changing the pawn's gear.
- Change medical backpack gear while traveling in a caravan. Confirm the
  passenger remains in the caravan. Repeat with a passenger in a transport or
  vehicle, save/load before landing, and confirm safe release on map return.
- Save/load while carrying a spawned passenger. Confirm mounted position,
  visual offset, and weapon use resume normally.
- Deploy tainted, dyed, styled, high-quality shields and breaching packs.
  Damage the deployed object, save/load, and repack it. Confirm the original
  item and its properties return, with the damage retained. Also repack objects
  deployed in an older save; confirm old quality and health values still work.
- Recruit or change the faction of a turret-backpack wearer. Confirm subsequent
  shots and damage attribution use the new faction without remounting the gun.
- Empty a drone pack with reload pods only in inventory. Confirm automatic
  reload succeeds. For a reload-pod production bill, check target counts with
  multiple colonies, visiting traders, a selected stockpile, and the bill's
  include-equipped and item-validity options.
- Launch a decoy, then kill, despawn, or transfer the launcher to another map.
  Confirm it lands on the original map with the original faction and lifetime.
  Save/load in flight, block its landing area, and dismiss an airborne decoy.
- Place a decoy near hostile shooters using threat-only target scans. Confirm it
  can attract fire and stops qualifying as a threat after dismissal/destruction.
- Freeze a pawn on polluted terrain, in toxic gas, and during toxic fallout.
  Confirm toxic buildup and gas exposure do not increase while stasis remains,
  thawing still advances, and exposure resumes normally after thaw.
- Order drones against pawns, items, walls, and large buildings. Confirm movable
  targets are approached into impact range, nearby unrelated cells do not count
  as contact, building edges remain valid, and blocked corners prevent contact
  and fallback detonation. Repeat after loading an in-progress attack.
- Carry a weapon biocoded to another pawn and try to mount it. Confirm it is
  rejected. Transfer a pack with a coded weapon to an unauthorized wearer during
  a burst and confirm firing stops; return it to the coded pawn and confirm use
  resumes. Dismounting must remain available to unauthorized wearers.
- Mount the same gun on packs of different quality, condition, and taint. Confirm
  the total value is each pack's standalone value plus the gun's standalone
  value, apart from normal value rounding. Check trade, wealth, and stat details.
- In CE, compare weight and bulk before mounting, after mounting, and after
  dismounting or consuming a single-use weapon. Confirm mounted guns contribute
  full Bulk to both the worn and carried pack, without stale inventory totals.
- Dismount a weapon mid-burst, then leave it on the ground and re-equip it.
  Confirm no null-caster errors or resumed bursts. Repeat by unequipping the
  backpack and leaving the map. Interrupt a partially fired single-use weapon
  and confirm normal consumption, no destroyed item is dropped, and CE totals
  update.
- Enter and leave relay range. Confirm Shooting Accuracy gains 3 percentage
  points, not 300, and Aiming Time retains its 20% reduction.
- Give hostile backpack wearers flee jobs and map-exit duties. Confirm offensive
  deployment does not replace their escape, including while fleeing a charge.
  Save/load during charge evacuation and confirm the safety order remains.
- Put a hostile breacher near a reachable player structure with all colonists
  farther than 32 cells away. Confirm deployment and arming still work; invalid
  or unreachable structures must not produce a deployment order.
- Thaw pawns with several, few, or no eligible extremities. Confirm each part is
  hit at most once, missing parts and descendants of newly lost parts are
  skipped, and thaw tick/removal callbacks do not apply damage twice.
- Cancel a partially fired single-use burst weapon with Hold Fire, target loss,
  or a biocoding change. Confirm it is consumed normally, fires no further shots,
  and leaves no stale weapon or CE inventory totals.
- Time a mounted burst weapon's recovery from its last shot. Confirm the full
  cooldown applies before the next warmup, including after save/load mid-burst.
  Repeat with a single-shot weapon and a burst cancelled by Hold Fire.
- Order drones toward targets behind closed and open doors. Close a door after
  movement starts, and block a route at a diagonal door/wall corner. Confirm no
  closed-door traversal or corner clipping occurs; a door itself must
  remain attackable from outside.
- Fire at a shield or passenger carrier and move the shooter before impact.
  Confirm front/rear protection follows projectile travel rather than the
  shooter's new position. Repeat with damage whose angle is unavailable.
- Let a triage pack fall to five of six charges. Confirm automatic map and
  inventory reloads wait until a full two-charge refill fits. At three charges,
  confirm only one medicine is consumed automatically. A manual reload should
  still fill the final slot deliberately. Save/load during reload and repeat.
- Thaw a pawn with an injured heart and intact ears, fingers, toes, and nose.
  Confirm frostbite only affects the intended extremities, never the heart or
  other organs. Repeat with no eligible extremities remaining.
- Close off a moving drone's target with a door or new wall, outside explosion
  range. Confirm the drone returns to idle when no route remains, then retarget
  or pack it. When an alternate route exists, confirm normal-speed rerouting
  without neighboring-cell hopping. Repeat after loading a blocked mission.
- In vanilla, detonate a drone near shield-belt wearers, rear-shield wearers,
  and medical passenger carriers. Confirm fragments are treated as ranged hits,
  preserve launcher attribution, and still respect solid cover.
- Select colonists while a raider deploys a shield, and repeat with another map
  active. Confirm selection stays unchanged. For a player deployment, select
  someone else before it finishes; only a still-selected wearer on the current
  map should hand selection to the shield.
- Force-wear shield and breaching packs excluded by the pawn's outfit rules.
  Deploy, save/load, and repack them. Confirm equipped packs show Forced and are
  not immediately removed. Repeat packing into another pawn's equipment or
  inventory; only items actually equipped should become forced apparel.
- Order medical strapping from several cells away. Confirm the passenger keeps
  moving until the carrier reaches them. Cancel while approaching and while
  strapping; also down the carrier, remove the pack, or move either pawn away.
  Confirm no passenger remains movement-locked after an interruption.
- Try strapping a standing berserk colonist or prison-breaking prisoner. Confirm
  rejection without interrupting them. Ordinary prisoners and downed hostile
  colony prisoners must remain eligible.
- Put a frozen patient with severe wounds beside an actively bleeding patient.
  Confirm triage skips the frozen patient, including manual treatment, and
  prioritizes actual blood loss after stabilization and health-scale modifiers.
- Repack shields and charges while wearing apparel with overlapping body-part
  coverage, including differently named groups on modded bodies. Confirm no
  existing gear is dropped. Repeat with missing required body parts and a
  biocoding rejection; the recovered pack must go to inventory or nearby ground,
  never disappear or falsely report being equipped.
- Freeze a starving pawn with existing malnutrition and a well-fed pawn. Check
  food, Rest, and malnutrition during both frozen and thawing stages, including
  after save/load. Needs must pause while thawing continues, then resume on thaw.
  Confirm waking empties Rest, and sleepless pawns still thaw without errors.
- Start drone, triage, and mending reloads from inventory, then drop the supply
  during the wait. Confirm the job stops without consuming it. Repeat with
  reserved ground supplies that become unreachable or lose their reservation;
  normal inventory and adjacent reserved-ground reloads must still succeed.
- Wear a turret pack, move far from where it was equipped, and destroy it with
  ordinary damage. Confirm its gun drops near the wearer with no stale caster.
  Repeat after moving between maps and with placement/inventory unavailable;
  queued recovery must survive save/load and drop the same gun when space opens.
- Walk a turret wearer near a dormant mech cluster. Confirm no automatic first
  shot, then force an attack and confirm it works. Awakened targets should be
  acquired automatically; forced neutral objects must remain attackable.
- In CE, change a mounted gun between its supported fire modes and ammunition
  types. Confirm menu actions affect the mounted gun, not the primary weapon,
  and ammo changes refund existing rounds only when the reload completes.
  Top off under Hold Fire, save/load mid-reload, remove the supplies, down the
  wearer, and trigger a mental break. Repeat with one-at-a-time loading and
  ammunition disabled; verify magazine counts and inventory totals throughout.
- Start cryo targeting, then remove or replace the pack before selecting a
  target, during approach, and during the freeze delay. Save/load during the
  delay and repeat. Neither a stale order nor an invalid or distant target may
  consume a replacement pack. Downed emergency self-freeze must still work.
- Reload triage and nanomender packs with carried and reserved ground supplies.
  Spend additional charges while the reload is pending; completion must never
  consume more than the original job quantity. Fill some capacity by other means
  and confirm only the remaining requirement is consumed. Empty passive scans
  must not refill instantly or replace an existing reload job.
- Down a turret wearer with a loaded CE magazine and a valid hostile target.
  Confirm autonomous firing continues, stops when ammunition runs out, and does
  not reload while downed. Repeat with an inventory-fed weapon and with a
  pending manual reload; recovery must allow normal reload timing again.
- Open a turret's Mount menu, then remove, transfer, or destroy that pack before
  selecting a gun. The gun must remain in its original equipment or inventory.
- Start each backpack reload, then swap for another of the same type during
  approach or the wait. The replacement must receive no charges and supplies
  must remain untouched. Repeat after save/load with the original pack retained.
- Try packing an idle hostile drone and a non-hostile abandoned drone. Only the
  latter should be recoverable. Change hostility during an accepted packing job;
  completion must reject the newly hostile drone without granting a charge.
- With nanomender reserves above the automatic threshold but below full, order
  a right-click refill. It should work like the Reload command, while normal
  automatic work still waits until the reserve is low.
- Board a vehicle with a medical passenger while hauling an item. Confirm the
  item moves to inventory and the passenger arrives with the carrier. Repeat with
  inventory unavailable and another pawn in hands: cargo must be placed safely
  on the departure map, never inserted into inventory. Block both destinations;
  boarding must fail without losing either passenger or cargo. Save/load in
  transit, disembark, and confirm there is only one copy of each pawn and item.
- Force a turret to attack a neutral object, make it hostile, then friendly.
  Confirm it clears every aiming state, including after saving while hostile.
  Deliberate attacks on objects that remain neutral must still work.
- Mount a weapon with timed component behavior such as self-repair or charge
  regeneration. Confirm it progresses at the normal rate under Hold Fire and
  while firing, without extra burst shots. Repeat after loading, while the
  wearer is downed, and with normal/rare/long-ticking weapon definitions.
- Queue each deployment type, then remove, replace, transfer, or destroy its
  source backpack. Repeat after saving and loading during approach and the wait.
  No replacement pack or charges should be consumed. Unchanged packs should
  deploy at the original position and orientation; hostile drones should retain
  their initial attack target. Old jobs without a source reference should cancel.
- Strap a drafted shooter to a carrier and approach visible hostiles. The
  passenger should acquire targets without a manual order, stop acquiring them
  when Fire At Will is disabled, and preserve explicit attack/reload orders.
  Repeat after loading; verify prisoners, downed passengers, and temporary strap
  locks never auto-fire, and blocked/out-of-range targets are not attacked.
- Put a hungry frozen pawn in a caravan with food, drugs, and hemogen. Verify
  that the pawn consumes none while frozen or thawing, but its thaw timer keeps
  advancing. After thawing, normal caravan consumption should resume.
