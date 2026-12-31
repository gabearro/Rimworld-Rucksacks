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
