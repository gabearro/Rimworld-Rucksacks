using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Rucksacks
{
    public class RucksackMapComponent : MapComponent
    {
        private const int CacheRefreshIntervalTicks = 60;

        private readonly List<CachedRucksackPawn> cachedRucksackPawns = new List<CachedRucksackPawn>();
        private int nextCacheRefreshTick;

        public RucksackMapComponent(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();

            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame >= nextCacheRefreshTick)
            {
                RebuildRucksackCache(ticksGame);
            }

            // Strap locks are short-lived and can begin between cache refreshes, so
            // retain the cheap dictionary lookup for every pawn. The expensive
            // apparel/component lookups below only run for actual rucksack wearers.
            if (RucksackUtility.HasActiveStrapLocks)
            {
                IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    RucksackUtility.MaintainStrapLock(pawns[i]);
                }
            }

            for (int i = cachedRucksackPawns.Count - 1; i >= 0; i--)
            {
                CachedRucksackPawn cached = cachedRucksackPawns[i];
                Pawn pawn = cached.Pawn;
                if (pawn == null || pawn.Destroyed || !pawn.Spawned || pawn.Map != map)
                {
                    cachedRucksackPawns.RemoveAt(i);
                    continue;
                }

                cached.MedicalCarry?.MaintainCarry();
                cached.Cryo?.MaintainAutoTrigger();
                cached.Triage?.MaintainTriage();
                cached.Relay?.MaintainRelay();
                RucksackUtility.MaintainHostileRucksackAI(pawn);
            }
        }

        private void RebuildRucksackCache(int ticksGame)
        {
            nextCacheRefreshTick = ticksGame + CacheRefreshIntervalTicks;
            cachedRucksackPawns.Clear();

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int pawnIndex = 0; pawnIndex < pawns.Count; pawnIndex++)
            {
                Pawn pawn = pawns[pawnIndex];
                if (pawn?.apparel == null)
                {
                    continue;
                }

                CachedRucksackPawn cached = new CachedRucksackPawn { Pawn = pawn };
                IReadOnlyList<Apparel> wornApparel = pawn.apparel.WornApparel;
                for (int apparelIndex = 0; apparelIndex < wornApparel.Count; apparelIndex++)
                {
                    Apparel apparel = wornApparel[apparelIndex];
                    if (cached.MedicalCarry == null)
                    {
                        cached.MedicalCarry = apparel.GetComp<CompMedicalCarryRucksack>();
                    }
                    if (cached.Cryo == null)
                    {
                        cached.Cryo = apparel.GetComp<CompCryoRucksack>();
                    }
                    if (cached.Triage == null)
                    {
                        cached.Triage = apparel.GetComp<CompTriageRucksack>();
                    }
                    if (cached.Relay == null)
                    {
                        cached.Relay = apparel.GetComp<CompRelayRucksack>();
                    }

                    cached.HasAnyRucksack = cached.HasAnyRucksack ||
                        cached.MedicalCarry != null ||
                        cached.Cryo != null ||
                        cached.Triage != null ||
                        cached.Relay != null ||
                        apparel.GetComp<CompPortableShieldRucksack>() != null ||
                        apparel.GetComp<CompBreachingRucksack>() != null ||
                        apparel.GetComp<CompDroneRucksack>() != null ||
                        apparel.GetComp<CompAutoTurretRucksack>() != null ||
                        apparel.GetComp<CompDecoyRucksack>() != null ||
                        apparel.GetComp<CompMendingRucksack>() != null;
                }

                if (cached.HasAnyRucksack)
                {
                    cachedRucksackPawns.Add(cached);
                }
            }
        }

        private struct CachedRucksackPawn
        {
            public Pawn Pawn;
            public CompMedicalCarryRucksack MedicalCarry;
            public CompCryoRucksack Cryo;
            public CompTriageRucksack Triage;
            public CompRelayRucksack Relay;
            public bool HasAnyRucksack;
        }
    }
}
