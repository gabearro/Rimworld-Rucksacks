using System.Reflection;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using UnityEngine;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestCombatAndAccountingFixes()
    {
        TestDecoyThreatContract();
        TestCryoExposureProtection();
        TestDroneContact();
        TestBiocodedMountedWeapons();
        TestMountedWeaponAccounting();
    }

    private static void TestDecoyThreatContract()
    {
        const string file = "Source/Buildings/Thing_RucksackDecoy.cs";
        var decoyType = Parse(file).DescendantNodes().OfType<ClassDeclarationSyntax>().Single();
        Check(decoyType.BaseList.Types.Any(type => type.Type.ToString() == "IAttackTargetSearcher"),
            "Decoys must implement the game's threat-searcher contract.");
        string properties = string.Join("\n", decoyType.Members.OfType<PropertyDeclarationSyntax>());
        dynamic fixture = Fixture("DecoyThreatFixture", "public bool ending; " + properties + Methods(file, "ThreatDisabled"),
            " : Building, IAttackTarget, IAttackTargetSearcher");
        IAttackTarget target = (IAttackTarget)fixture;
        Check(GenHostility.IsPotentialThreat(target), "An active decoy must pass the active-threat contract gate.");
        Check(((IAttackTargetSearcher)fixture).CurrentEffectiveVerb == null &&
            ((IAttackTargetSearcher)fixture).LastAttackTargetTick == -1,
            "Decoys must not fabricate an attacking verb or firing history.");
        Check(fixture.TargetPriorityFactor == 2.5f, "Decoy target priority must be retained.");
        fixture.ending = true;
        Check(!GenHostility.IsPotentialThreat(target), "Dismissed/ending decoys must not remain threats.");
        fixture.ending = false;
        ((Thing)fixture).Spawned = false;
        Check(!GenHostility.IsPotentialThreat(target), "Despawned decoys must not remain threats.");
    }

    private static void TestCryoExposureProtection()
    {
        Pawn pawn = new();
        bool ToxicAllowed() => ToxicUtility_DoPawnToxicDamage_CryoPatch.Prefix(pawn);
        bool GasAllowed() => GasUtility_PawnGasEffectsTickInterval_CryoPatch.Prefix(pawn);
        Check(ToxicAllowed() && GasAllowed(), "Normal pawns must retain toxic and gas effects.");
        Hediff stasis = new() { def = RucksackDefOf.Rucksack_CryoStasis };
        pawn.health.hediffSet.hediffs.Add(stasis);
        Check(!ToxicAllowed(), "Stasis must block the shared pollution/fallout/toxic-gas buildup entry point.");
        Check(!GasAllowed(), "Stasis must also block gas exposure hediffs added outside health ticking.");
        Check(!Pawn_HealthTracker_HealthTick_CryoPatch.Prefix(pawn) && stasis.PostTickCount == 1,
            "Environmental protection must not stop the stasis thaw tick.");
        pawn.health.RemoveHediff(stasis);
        Check(ToxicAllowed() && GasAllowed(), "Environmental exposure must resume immediately on thaw.");
        Check(ToxicUtility_DoPawnToxicDamage_CryoPatch.Prefix(null) && GasUtility_PawnGasEffectsTickInterval_CryoPatch.Prefix(null),
            "The exposure prefixes must not invent state for null pawns.");
    }

    private static void TestDroneContact()
    {
        dynamic fixture = Fixture("DroneContactFixture", """
            public Thing targetThing;
            public CompProperties_KamikazeDrone DroneProps = new();
            """ + Methods(DroneFile, "ReachedTarget", "CanDetonateFromCurrentPosition", "DistanceToImpactTarget",
                "HasImpactLineOfSight", "DetonationFallbackRadius", "DistanceToTargetRect"), " : Thing");
        Thing drone = (Thing)fixture;
        Pawn target = new() { Map = drone.Map, Position = new IntVec3(1) };
        fixture.targetThing = target;
        Check(!fixture.ReachedTarget(), "An adjacent pawn is not yet within the configured impact radius.");
        drone.DrawPosition = new Vector3(1.1f, 0f, 0.5f);
        Check(fixture.ReachedTarget(), "A visible pawn inside the configured impact radius should be hit.");
        drone.Map.ClearSight = false;
        Check(!fixture.ReachedTarget() && !fixture.CanDetonateFromCurrentPosition(),
            "Neither contact nor fallback detonation may trigger through blocked cover.");
        drone.DrawPosition = null;
        target.Position = new IntVec3(1, 0, 1);
        Check(!fixture.ReachedTarget() && !fixture.CanDetonateFromCurrentPosition(),
            "Diagonal adjacency across blocked corners must not trigger an explosion.");
        drone.Map.ClearSight = true;
        target.Position = new IntVec3(6);
        Check(!fixture.CanDetonateFromCurrentPosition(), "Fallback detonation must still respect its distance limit.");

        Building building = new() { Map = drone.Map, Position = new IntVec3(1), Width = 3 };
        fixture.targetThing = building;
        drone.DrawPosition = new Vector3(0.65f, 0f, 0.5f);
        Check(fixture.ReachedTarget(), "Large buildings must be hit at their near surface, not only their center.");
        building.Spawned = false;
        Check(!fixture.ReachedTarget() && !fixture.CanDetonateFromCurrentPosition(), "Unspawned targets must never trigger contact.");
        building.Spawned = true;
        building.Map = new Map();
        Check(!fixture.ReachedTarget(), "Targets on another map must never trigger contact.");
        string path = Methods(DroneFile, "TryEnsurePathToTarget");
        Check(path.Contains("PathEndMode.OnCell") && path.Contains("peMode: endMode") && path.Contains("target, endMode, traverseParms"),
            "Movable targets must be approached to their cell rather than stopping a cell short of impact.");
    }

    private static void TestBiocodedMountedWeapons()
    {
        dynamic fixture = Fixture("BiocodeFixture", Methods(TurretFile, "IsMountedGunAuthorized"));
        MethodInfo method = ((object)fixture).GetType().GetMethod("IsMountedGunAuthorized");
        Pawn wearer = new();
        ThingWithComps gun = new();
        bool Allowed(Pawn pawn, ThingWithComps weapon) => (bool)method.Invoke(null, new object[] { pawn, weapon });
        Check(Allowed(wearer, gun), "Uncoded guns must remain usable.");
        CompBiocodable code = new() { CodedPawn = wearer };
        gun.Components[typeof(CompBiocodable)] = code;
        Check(Allowed(wearer, gun), "A biocoded gun must work for its coded wearer.");
        Pawn other = new();
        Check(!Allowed(other, gun), "Changing wearers must not bypass biocoding.");
        code.CodedPawn = other;
        Check(!Allowed(wearer, gun) && Allowed(other, gun), "Re-coding must take effect without reloading or remounting.");
        code.CodedPawn = null;
        Check(Allowed(wearer, gun), "Removing biocoding must restore ordinary use.");
        gun.Destroyed = true;
        Check(!Allowed(wearer, gun) && !Allowed(null, gun) && !Allowed(wearer, null),
            "Missing or destroyed guns and absent wearers must be rejected.");

        foreach (string name in new[] { "AddMountOption", "TryMountGun", "EnsureTurretMount" })
            Check(Methods(TurretFile, name).Contains("IsMountedGunAuthorized(wearer,"), $"{name} must enforce biocoding.");
        string tick = Methods(TurretFile, "NotifyWearerTick");
        int authorization = tick.IndexOf("!IsMountedGunAuthorized(wearer, mountedGun)", StringComparison.Ordinal);
        int verbsTick = tick.LastIndexOf("TickMountedGun()", StringComparison.Ordinal);
        Check(authorization >= 0 && authorization < verbsTick && tick.Contains("ResetVerb(mountedVerb)"),
            "Unauthorized wearers must cancel existing bursts before another shot ticks.");
    }

    private static void TestMountedWeaponAccounting()
    {
        dynamic offsets = Fixture("MountedOffsetsFixture", "public ThingWithComps mountedGun; " +
            Methods(TurretFile, "GetStatOffset", "MountedGunMass", "MountedGunBulk"), " : ThingComp");
        StatDef bulk = new() { defName = "Bulk" }, wornBulk = new() { defName = "WornBulk" };
        ThingWithComps gun = new() { MarketValue = 400f };
        gun.Stats["Mass"] = 7f;
        gun.Stats["Bulk"] = 12f;
        offsets.mountedGun = gun;
        DefDatabase<StatDef>.AllDefsListForReading = new() { bulk, wornBulk };
        Check(offsets.GetStatOffset(StatDefOf.Mass) == 7f, "Mounted weapon mass must be included once.");
        Check(offsets.GetStatOffset(bulk) == 12f && offsets.GetStatOffset(wornBulk) == 12f,
            "Both carried Bulk and WornBulk must include the mounted weapon's full Bulk.");
        Check(offsets.GetStatOffset(StatDefOf.MarketValue) == 0f,
            "Finalized weapon value must not be inserted before backpack quality, condition, or taint modifiers.");
        DefDatabase<StatDef>.AllDefsListForReading.Clear();
        Check(offsets.GetStatOffset(wornBulk) == 0f, "Missing CE definitions must not break vanilla stat evaluation.");

        Apparel pack = new();
        CompAutoTurretRucksack comp = new() { MountedGun = gun };
        pack.Components[typeof(CompAutoTurretRucksack)] = comp;
        StatRequest request = new() { Thing = pack };
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement patch = XDocument.Parse(Read(version + "/Patches/Patches.xml")).Root.Elements().Single();
            Check(patch.Element("xpath").Value == "Defs/StatDef[defName=\"MarketValue\"]/parts",
                $"{version} must attach the value contribution to the native market-value pipeline.");
            XElement part = patch.Element("value").Elements().Single();
            Check(part.Attribute("Class").Value == typeof(StatPart_RucksackMountedWeaponValue).FullName,
                $"{version} must reference the production stat part.");
            StatPart_RucksackMountedWeaponValue contribution = new() { priority = (float)part.Element("priority") };
            StatPart[] parts = { contribution, new MultiplierPart(3f), new MultiplierPart(0.2f), new MultiplierPart(0.5f) };
            float value = 100f;
            foreach (StatPart statPart in parts.OrderByDescending(statPart => statPart.priority)) statPart.TransformValue(request, ref value);
            Check(Math.Abs(value - 430f) < 0.001f,
                $"{version}: pack modifiers must produce 30 in pack value plus the unchanged 400 in gun value.");
            Check(contribution.ExplanationPart(request) != null, "The independent value contribution must have a stat explanation.");
            float ordinary = 25f;
            contribution.TransformValue(new StatRequest { Thing = new Thing() }, ref ordinary);
            Check(ordinary == 25f, "Non-rucksack items must not be affected by the added stat part.");
            comp.MountedGun = null;
            contribution.TransformValue(request, ref ordinary);
            Check(ordinary == 25f && contribution.ExplanationPart(request) == null,
                "Dismounted weapons must stop contributing value immediately.");
            comp.MountedGun = gun;
        }
        gun.Destroyed = true;
        float destroyedValue = 10f;
        new StatPart_RucksackMountedWeaponValue().TransformValue(request, ref destroyedValue);
        Check(destroyedValue == 10f && offsets.GetStatOffset(StatDefOf.Mass) == 0f,
            "Consumed or destroyed mounted guns must not retain phantom value or mass.");

        dynamic refresh = Fixture("CeInventoryRefreshFixture", "private static readonly BindingFlags InstancePublic = BindingFlags.Instance | BindingFlags.Public; " +
            Methods(TurretFile, "RefreshCombatExtendedInventory"));
        MethodInfo update = ((object)refresh).GetType().GetMethod("RefreshCombatExtendedInventory");
        Pawn wearer = new();
        update.Invoke(null, new object[] { wearer });
        CombatExtended.CompInventory inventory = new();
        wearer.AllComps.Add(inventory);
        update.Invoke(null, new object[] { wearer });
        Check(inventory.Updates == 1, "CE inventory caches must refresh when a mounted weapon changes.");
        foreach (string name in new[] { "SetMountedGun", "TryDetachMountedGunToMap", "MountedGunComp" })
            Check(Methods(TurretFile, name).Contains("RefreshCombatExtendedInventory"), $"{name} must refresh CE inventory totals.");
    }

    private sealed class MultiplierPart : StatPart
    {
        private readonly float factor;
        public MultiplierPart(float factor) { this.factor = factor; }
        public override void TransformValue(StatRequest req, ref float val) { val *= factor; }
        public override string ExplanationPart(StatRequest req) => null;
    }
}
