using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class StatPart_RucksackMountedWeaponValue : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            ThingWithComps gun = MountedGunFor(req);
            if (!gun.DestroyedOrNull())
            {
                val += Mathf.Max(0f, gun.MarketValue);
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            ThingWithComps gun = MountedGunFor(req);
            return gun.DestroyedOrNull() ? null : "Rucksacks_MountedWeaponStatOffset".Translate(
                gun.LabelCap, Mathf.Max(0f, gun.MarketValue).ToString("0.##"));
        }

        private static ThingWithComps MountedGunFor(StatRequest req)
        {
            return req.Thing?.TryGetComp<CompAutoTurretRucksack>()?.MountedGun;
        }
    }
}
