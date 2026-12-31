# Rucksacks artwork

The editable drawings are in [draw.js](Tools/draw.js) and [gear.js](Tools/gear.js). They share the shield, charge, drone and decoy components. Medical carry and triage share one blue cross colour. The wearer offsets are in [placements.json](Tools/placements.json).

## Build

Use Node.js 22, npm and Python 3.9 or later. From the repository root, run

```sh
cd Artwork/Tools
npm ci --ignore-scripts
sh run.sh
python3 check_art.py ../..
```

The build produces 56 standalone SVGs, 46 game textures, a cover, west-facing proofs and a local fitting room in the Artwork directory. Open `Preview/Fitting-room.html` there to inspect the items, worn views and deployables. The last command checks the generated images against both supported versions and the shipped textures.

To update the game artwork after editing, copy the changed PNGs from `Artwork/Textures` to the matching paths under the repository's `Textures` directory. Copy `Artwork/About/Preview.png` to `About/Preview.png` if the cover changed. Run the final check again.

## Workshop images

After running `sh run.sh`, run `node gallery.cjs` from the same directory. It renders six 3200 × 1800 PNGs in `Artwork/Workshop/Gallery` and editable SVGs in `Artwork/Workshop/Source/Vectors`. The 2560 × 1432 cover uses the same vector drawings as the gallery. The wordmark is drawn with paths. The original captions use Avenir Next and Avenir Next Condensed on macOS. Check the line widths if your system substitutes a different font.

The [gallery](../docs/README.md) uses the PNGs in `docs` with the two-digit upload prefixes removed. The numbered files are for Steam. Only the cover belongs in `About`.
