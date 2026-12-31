# Optional RimWorld capture helper

This separate developer mod produces screenshots of pawns wearing Rucksacks. RimWorld supplies their bodies, faces, hair and clothing. It runs only with a capture directory, a separate save profile and the quit-after-boot flag. It never needs a colony save. Leave it out of the playable mod.

## Capture on RimWorld 1.7

1. Set `RIMWORLD_MANAGED` to the directory containing `Assembly-CSharp.dll`, `UnityStubs.dll` and `Waylith.dll`. On macOS that directory is inside the app at `Contents/MacOS`.
2. From this folder, run `dotnet build Capture.csproj -c Release` with the .NET 10 SDK or later. In an isolated test installation, create `Mods/RucksackIllustrations`. Copy the supplied `About` directory into it and put `bin/Release/Capture.dll` in its `Assemblies` subdirectory.
3. In the test profile, enable Harmony, Core, the current Rucksacks build and `gabriel.rucksackscapture` in that order. Use the same version of the textures and definitions as the art build.
4. Set `RUCKSACKS_SHOTS` to an empty directory outside the mod. Launch the test installation from the same environment with `-QuitAfterBoot` and `-savedatafolder=/absolute/path/to/test-profile`. Use a graphical session. Headless rendering produces empty pictures.
5. Check the game log and the capture directory's `trace.txt`. A successful run ends with `Finished.` and produces six large gallery shots and 200 fitting views. Each fitting view shows one of ten rucksacks on one of five body types in one of four directions.

From `Artwork/Tools`, keep `RUCKSACKS_SHOTS` set and run `sh run.sh` and `node gallery.cjs`. ImageMagick 7 crops and scales the gallery captures. Keep the local captures outside the playable package. The public gallery uses finished illustrations.
