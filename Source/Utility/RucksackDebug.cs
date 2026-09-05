using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public static class RucksackDebug
    {
        public static bool Enabled = false;

        private const string Prefix = "[Rucksacks trace] ";
        private static readonly Dictionary<string, int> nextLogTickByKey = new Dictionary<string, int>();

        public static void Trace(string message)
        {
            if (!Enabled)
            {
                return;
            }

            Log.Message(Prefix + "t=" + CurrentTick + " " + message);
        }

        public static void TraceThrottled(string key, string message, int intervalTicks = 120)
        {
            if (!Enabled)
            {
                return;
            }

            int tick = CurrentTick;
            if (nextLogTickByKey.TryGetValue(key, out int nextTick) && tick < nextTick)
            {
                return;
            }

            nextLogTickByKey[key] = tick + intervalTicks;
            Trace(message);
        }

        public static string PawnSummary(Pawn pawn)
        {
            if (pawn == null || pawn.DestroyedOrNull())
            {
                return "null";
            }

            try
            {
                string job = JobSummary(pawn.jobs?.curJob);
                string path = "pather=null";
                if (pawn.pather != null)
                {
                    path = "moving=" + pawn.pather.Moving + " dest=" + pawn.pather.Destination;
                }

                return pawn.LabelShortCap + "/" + pawn.ThingID +
                    " spawned=" + pawn.Spawned +
                    " dead=" + pawn.Dead +
                    " downed=" + pawn.Downed +
                    " pos=" + pawn.Position +
                    " job=" + job +
                    " " + path;
            }
            catch
            {
                return pawn.ThingID;
            }
        }

        public static string JobSummary(Job job)
        {
            if (job == null)
            {
                return "null";
            }

            return job.def?.defName +
                " forced=" + job.playerForced +
                " queued=" + job.playerInterruptedForced +
                " A=" + TargetSummary(job.targetA) +
                " B=" + TargetSummary(job.targetB) +
                " C=" + TargetSummary(job.targetC);
        }

        public static string TargetSummary(LocalTargetInfo target)
        {
            if (!target.IsValid)
            {
                return "invalid";
            }

            if (target.HasThing)
            {
                Thing thing = target.Thing;
                return thing == null ? "thing=null" : thing.LabelShortCap + "/" + thing.ThingID;
            }

            return target.Cell.ToString();
        }

        private static int CurrentTick
        {
            get
            {
                try
                {
                    return Find.TickManager?.TicksGame ?? -1;
                }
                catch
                {
                    return -1;
                }
            }
        }
    }
}
