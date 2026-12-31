using System;
using Verse;

namespace Rucksacks
{
    public class RucksackReloadTimer : IExposable
    {
        private int completeTick = -1;

        public bool Active => completeTick >= 0;

        public int TicksRemaining(int currentTick)
        {
            return Active ? Math.Max(0, completeTick - currentTick) : 0;
        }

        public bool TryFinish(int currentTick, int durationTicks)
        {
            if (!Active)
            {
                completeTick = currentTick + Math.Max(1, durationTicks);
                return false;
            }
            if (currentTick < completeTick)
            {
                return false;
            }

            Reset();
            return true;
        }

        public void Reset()
        {
            completeTick = -1;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref completeTick, "completeTick", -1);
        }
    }
}
