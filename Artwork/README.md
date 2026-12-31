# Rucksacks artwork

The editable drawings are in [draw.js](Tools/draw.js) and [gear.js](Tools/gear.js). They share the shield, charge, drone and decoy components. Medical carry and triage share one blue cross colour. The game uses the body offsets in each version’s `Defs/RucksackDefs.xml`. [placements.json](Tools/placements.json) records the same settings for the artwork tools.

## Build

Use Node.js 22, npm, ImageMagick 7 and Python 3.9 or later. From the repository root, run

```sh
cd Artwork/Tools
npm ci --ignore-scripts
sh run.sh
python3 check_art.py ../..
```

The build produces 56 standalone SVGs, 46 game textures, a cover, west-facing proofs and a local fitting room in the Artwork directory. Open `Preview/Fitting-room.html` there to inspect the items, directional sprites and deployables. The last command checks the generated images against both supported versions and the shipped textures.

To update the game artwork after editing, copy the changed PNGs from `Artwork/Textures` to the matching paths under the repository's `Textures` directory. Copy `Artwork/About/Preview.png` to `About/Preview.png` if the cover changed. Run the final check again.

## Lossless PNGs

The 1.6 and 1.7 definitions read the same 46 PNGs from `Textures`. Keep that directory when adding the 1.7 asset pack. Each sprite is a 256 × 256, eight-bit RGBA image. The opaque menu cover can use RGB.

The [renderer](Tools/render.cjs) redraws the vectors and compares the output with any existing compressed PNGs. It reuses a file only when every RGBA value still matches. For new drawings, ImageMagick 7 tries several PNG filters and OxiPNG tries additional lossless compression when available. Without these tools the renderer keeps the lossless PNG output.

For a fresh compression pass, install ImageMagick 7 and OxiPNG 10 locally and run `RECOMPRESS=1 sh run.sh` from `Artwork/Tools`. The binaries can also be selected with `MAGICK_BIN` and `OXIPNG_BIN`. This pass is slower. It checks every colour and transparency value before using the smaller files. Tool versions can affect the final byte counts.

## Workshop images

After running `sh run.sh`, run `node gallery.cjs` from the same directory. It renders six 3200 × 1800 PNGs in `Artwork/Workshop/Gallery` and editable SVGs in `Artwork/Workshop/Source/Vectors`. The gallery keeps its own landscape and uses the path lettering from the [rescue cover](Cover.svg). The original captions use Avenir Next and Avenir Next Condensed on macOS. Check the line widths if your system substitutes a different font.

The [gallery](../docs/README.md) uses the PNGs in `docs` with the two-digit upload prefixes removed. The numbered files are for Steam. Only the cover belongs in `About`.

### Rescue cover and gameplay

The 2560 × 1440 cover master combines a RimWorld 1.7 render of the rescuer and passenger with a generated dusk landscape, the original lettering and vector effects. The passenger sits a little farther back on the cover so both pawns and the blue cross are visible at thumbnail size. The first [gameplay clip](../docs/Gameplay/01-Medical-carry.gif) shows the normal in-game position.

Edit `Artwork/Cover.svg` and run the build above. The renderer exports the cover at 1600 × 900. Keep it under 1 MB. If you move the pack, update the medical cross check in `render.cjs` to match its new location.

The six [gameplay GIFs](../docs/Gameplay) are additional Workshop images. Keep them out of the game download. The clips use a staged test map, a title strip and edited timing. The rescue, shield, decoy, breach, drone and turret actions are in-game footage.

## Pawn previews

The equipped pawns in the gallery are screenshots made by RimWorld 1.7. The gallery builder can reuse the finished scenes in `docs` for caption edits. [Capture new views](Tools/Capture/README.md) whenever the rucksack art or fit changes. Use `RUCKSACKS_SHOTS` for both builds.

The offline fitting room shows equipped pawns when local captures are available. It checks all 200 views for blank images, missing-texture markers and clipping. A fresh checkout without captures shows only pack sprites. The game archive includes only the mod’s own textures.

Each illustrated section owns its instructions. Keep the timing, range and capacity next to the item they describe. The gallery builder checks that no shared caption appears below the pictures and that no caption touches a column divider.
