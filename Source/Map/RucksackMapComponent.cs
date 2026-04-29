using System.Collections.Generic;
using Verse;

namespace Rucksacks
{
    public class RucksackMapComponent : MapComponent
    {
        public RucksackMapComponent(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                RucksackUtility.MaintainStrapLock(pawn);
                RucksackUtility.GetMedicalCarryComp(pawn)?.MaintainCarry();
                RucksackUtility.GetCryoComp(pawn)?.MaintainAutoTrigger();
                RucksackUtility.GetTriageRucksackComp(pawn)?.MaintainTriage();
                RucksackUtility.GetRelayRucksackComp(pawn)?.MaintainRelay();
                RucksackUtility.MaintainHostileRucksackAI(pawn);
            }
        }
    }
}
