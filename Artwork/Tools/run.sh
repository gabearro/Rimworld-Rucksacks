#!/bin/sh
set -eu
cd "$(dirname "$0")"
cat draw.js export.js gear.js > build.cjs
node build.cjs
node verify.cjs
node sheet.cjs
node preview.cjs
python3 check_art.py "$@"
python3 package.py
