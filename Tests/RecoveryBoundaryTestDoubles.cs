using RimWorld;
using Verse;

namespace RimWorld
{
    public class Pawn_OutfitTracker { public OutfitForcedHandler forcedHandler = new(); }
    public class OutfitForcedHandler
    {
        private readonly HashSet<Apparel> forced = new();
        public bool IsForced(Apparel apparel) => forced.Contains(apparel);
        public void SetForced(Apparel apparel, bool value) { if (value) forced.Add(apparel); else forced.Remove(apparel); }
    }
}

namespace Verse
{
    public class LookTargets { public LookTargets(params Thing[] things) { } }
    public class Selector
    {
        public readonly HashSet<object> Selected = new();
        public int Clears;
        public bool IsSelected(object thing) => Selected.Contains(thing);
        public void ClearSelection() { Clears++; Selected.Clear(); }
        public void Select(object thing) { Selected.Add(thing); }
    }
}

namespace Rucksacks
{
    public class Building_PortableShield : ThingWithComps { }
}
