using RimWorld;
using Verse;

namespace Verse
{
    public class CompProperties { public Type compClass; }

    public class RecoveryMenuTestThing : ThingWithComps
    {
        public virtual IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn) => Array.Empty<FloatMenuOption>();
    }

    public class DroneExplosionTestThing : ThingWithComps
    {
        public int BaseKills;
        public virtual void Kill(DamageInfo? dinfo = null, Hediff exactCulprit = null)
        {
            BaseKills++;
            Destroy();
        }
    }

    public static class GenExplosion
    {
        public static readonly List<(Thing Instigator, int Damage, float Radius, List<Thing> Ignored)> Blasts = new();
        public static void DoExplosion(IntVec3 cell, Map map, float radius, DamageDef damageDef, Thing instigator,
            int damAmount = -1, float armorPenetration = -1f, object explosionSound = null,
            bool applyDamageToExplosionCellsNeighbors = false, float chanceToStartFire = 0f,
            bool damageFalloff = false, List<Thing> ignoredThings = null)
        {
            Blasts.Add((instigator, damAmount, radius, ignoredThings));
        }
    }
}

namespace RimWorld
{
    public class Pawn_GeneTracker
    {
        public int Ticks, IntervalTicks;
        public Action OnTick;
        public Action<int> OnInterval;
        public void GeneTrackerTick() { Ticks++; OnTick?.Invoke(); }
        public void GeneTrackerTickInterval(int delta) { IntervalTicks += delta; OnInterval?.Invoke(delta); }
    }

    public class CompProperties_Explosive
    {
        public float explosiveRadius = 3.1f, armorPenetrationBase = 0.65f, chanceToStartFire;
        public float chanceNeverExplodeFromDamage;
        public int damageAmountBase = 150;
        public DamageDef explosiveDamageType = DamageDefOf.Bomb;
        public object explosionSound;
        public bool applyDamageToExplosionCellsNeighbors, damageFalloff, explodeOnKilled;
    }

    public class CompExplosive
    {
        public CompProperties_Explosive Props = new();
        public bool destroyedThroughDetonation;
        public float ExplosiveRadius() => Props.explosiveRadius;

        // Reproduce vanilla's lethal-damage callback ordering, including resuming after virtual Kill.
        public void ApplyDamage(DroneExplosionTestThing drone, DamageInfo damage)
        {
            if (damage.Amount >= drone.HitPoints && Props.chanceNeverExplodeFromDamage < 1f)
            {
                Map map = drone.Map;
                destroyedThroughDetonation = true;
                drone.Kill();
                GenExplosion.DoExplosion(drone.Position, map, ExplosiveRadius(), Props.explosiveDamageType,
                    damage.Instigator, damAmount: Props.damageAmountBase);
                return;
            }
            drone.HitPoints -= (int)damage.Amount;
            if (drone.HitPoints <= 0) drone.Kill(damage);
        }
    }
}

namespace Rucksacks
{
    public static partial class RucksackUtility
    {
        public static bool UseCeExplosion;
        public static int CeExplosions;
        public static Thing CeExplosionInstigator;
        public static bool TryDetonateCombatExtendedExplosive(ThingWithComps thing, Thing instigator, float? direction)
        {
            if (!UseCeExplosion) return false;
            CeExplosions++;
            CeExplosionInstigator = instigator;
            return true;
        }
        public static bool HasCombatExtendedExplosive(ThingWithComps thing) => false;
    }
}
