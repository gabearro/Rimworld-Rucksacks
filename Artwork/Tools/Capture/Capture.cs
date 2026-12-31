using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Verse;
using RimWorld;

namespace LocalRucksackPhotos;

[StaticConstructorOnStartup]
public static class Capture
{
    private static readonly string Output = Environment.GetEnvironmentVariable("RUCKSACKS_SHOTS");
    private static void Trace(string message)
    {
        File.AppendAllText(Path.Combine(Output, "trace.txt"), message + "\n");
    }

    static Capture()
    {
        var args = Environment.GetCommandLineArgs();
        if (string.IsNullOrWhiteSpace(Output) ||
            !args.Contains("-QuitAfterBoot", StringComparer.OrdinalIgnoreCase) ||
            !args.Any(arg => arg.StartsWith("-savedatafolder=", StringComparison.OrdinalIgnoreCase)))
            return;

        Directory.CreateDirectory(Output);
        LongEventHandler.ExecuteWhenFinished(CaptureOnce);
    }

    private static void CaptureOnce()
    {
        try
        {
            Trace("Rendering clothed pawns with the installed Rucksacks definitions.");
            if (Current.Game != null) throw new InvalidOperationException("Run the capture only at startup in a clean test profile.");
            Current.Game = new Game();
            Find.TickManager.gameStartAbsTick = GenDate.TicksPerDay;
            CaptureView("MedicalCarry", "Male", Rot4.East, 1024);
            CaptureView("Triage", "Female", Rot4.North, 1024);
            CaptureView("Cryo", "Thin", Rot4.East, 1024);
            CaptureView("AutoTurret", "Male", Rot4.East, 1024);
            CaptureView("Mending", "Female", Rot4.North, 1024);
            CaptureView("Relay", "Female", Rot4.East, 1024);
            Trace("Gallery complete.");

            foreach (string id in new[] { "MedicalCarry", "Triage", "Cryo", "PortableShield", "Breaching", "Drone", "Decoy", "AutoTurret", "Mending", "Relay" })
                foreach (string build in new[] { "Male", "Female", "Thin", "Hulk", "Fat" })
                    foreach (Rot4 facing in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
                        CaptureView(id, build, facing, 256);
            Trace("Finished.");
        }
        catch (Exception ex)
        {
            Trace("EXCEPTION " + ex);
            Log.Error("Rucksacks capture failed: " + ex.Message);
        }
    }

    private static void CaptureView(string kind, string body, Rot4 dir, int size)
    {
        // Use real game apparel and let the pawn renderer select the textures.
        var pawn = (Pawn)ThingMaker.MakeThing(ThingDefOf.Human);
        pawn.kindDef = PawnKindDefOf.Colonist;
        PawnComponentsUtility.CreateInitialComponents(pawn);
        pawn.gender = body == "Female" ? Gender.Female : Gender.Male;
        pawn.Name = new NameTriple("Lee", "Lee", "Parsons");
        pawn.ageTracker.AgeBiologicalTicks = 28 * GenDate.TicksPerYear;
        pawn.ageTracker.AgeChronologicalTicks = pawn.ageTracker.AgeBiologicalTicks;
        pawn.story.bodyType = DefDatabase<BodyTypeDef>.GetNamed(body);
        pawn.story.headType = DefDatabase<HeadTypeDef>.GetNamed((pawn.gender == Gender.Female ? "Female" : "Male") + "_AverageNormal");

        string hair = kind switch
        {
            "MedicalCarry" => "Rookie",
            "Triage" => "Bob",
            "Cryo" => "Messy",
            "AutoTurret" => "Recruit",
            "Mending" => "BriefPonytail",
            "Relay" => "Bob",
            _ => "Rookie"
        };
        pawn.story.hairDef = DefDatabase<HairDef>.GetNamed(hair);
        pawn.story.SkinColorBase = kind switch
        {
            "AutoTurret" => new Color32(152, 101, 74, 255),
            "Cryo" => new Color32(201, 145, 111, 255),
            "Triage" => new Color32(161, 110, 82, 255),
            _ => new Color32(223, 179, 149, 255)
        };
        pawn.story.HairColor = kind switch
        {
            "AutoTurret" or "Triage" => new Color32(47, 37, 35, 255),
            "Cryo" => new Color32(126, 80, 54, 255),
            "Relay" => new Color32(116, 57, 38, 255),
            "Mending" => new Color32(185, 142, 88, 255),
            _ => new Color32(73, 50, 35, 255)
        };
        if (pawn.style != null) pawn.style.beardDef = BeardDefOf.NoBeard;

        string key = (kind == "Cryo" ? "CryoStasis" : kind) + "_" + body + "_" + new[] { "north", "east", "south", "west" }[dir.AsInt];
        var dest = Path.Combine(Output, size == 256 ? "Fitting" : "Gallery");
        Directory.CreateDirectory(dest);

        void Wear(string def, ThingDef stuff, Color? tint = null)
        {
            var app = (Apparel)ThingMaker.MakeThing(ThingDef.Named(def), stuff);
            if (tint.HasValue) app.SetColor(tint.Value, false);
            pawn.apparel.Wear(app, false);
        }

        Wear("Apparel_Pants", ThingDefOf.Cloth, new Color32(74, 84, 86, 255));
        Color32 shirt = kind switch
        {
            "AutoTurret" => new Color32(137, 132, 90, 255),
            "Relay" => new Color32(118, 156, 146, 255),
            "Mending" => new Color32(103, 115, 126, 255),
            "Cryo" => new Color32(145, 130, 113, 255),
            _ => new Color32(105, 144, 153, 255)
        };
        Wear("Apparel_BasicShirt", ThingDefOf.Cloth, shirt);
        Wear("Rucksack_" + kind, null);
        var items = pawn.apparel.WornApparel;
        if (items.Count != 3 || !items.Any(a => a.def.defName == "Rucksack_" + kind && a.RenderAsPack())
            || items.Count(a => a.RenderAsPack()) != 1)
            throw new Exception("Pack or clothing classification failed: " + key);

        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        Texture2D pic = null;
        var prev = RenderTexture.active;
        try
        {
            PawnCacheCameraManager.PawnCacheRenderer.RenderPawn(pawn, rt, Vector3.zero, size == 256 ? 1.09f : 1.16f, 0f, dir, true, true, true, false);
            RenderTexture.active = rt;
            pic = new Texture2D(size, size, TextureFormat.RGBA32, false);
            pic.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
            var bytes = pic.EncodeToPNG();
            Trace(key + " " + size + " " + bytes.Length + " " + string.Join(",", items.Select(a => a.def.defName)));
            File.WriteAllBytes(Path.Combine(dest, key + ".png"), bytes);
        }
        finally
        {
            RenderTexture.active = prev;
            if (pic != null) UnityEngine.Object.Destroy(pic);
            rt.Release();
            UnityEngine.Object.Destroy(rt);
        }
    }
}
