using Verse;

namespace Verse
{
    public enum ThingCategory { Item, Building }

    public class Pawn_EquipmentTracker
    {
        public List<ThingWithComps> AllEquipmentListForReading = new();
        public void Remove(ThingWithComps gun) => AllEquipmentListForReading.Remove(gun);
    }
}
