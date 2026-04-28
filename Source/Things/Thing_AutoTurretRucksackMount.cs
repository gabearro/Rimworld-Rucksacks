using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class Thing_AutoTurretRucksackMount : Thing
    {
        public CompAutoTurretRucksack OwnerComp;

        public override Vector3 DrawPos
        {
            get
            {
                if (OwnerComp != null)
                {
                    return OwnerComp.TurretCasterDrawPos;
                }

                return base.DrawPos;
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
        }
    }
}
