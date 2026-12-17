#!/usr/bin/env bash
# Fetches the on-device models the app ships but git doesn't hold (*.tflite is gitignored).
# Hand Landmarker (MediaPipe, Apache-2.0): the .task bundle is a zip of the two LiteRT models.
set -eu
cd "$(dirname "$0")/.."
DEST="Assets/Plugins/Android/BBBridge.androidlib/src/main/assets/bb_models"
URL="https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task"
mkdir -p "$DEST"
python -I Tools/fetch_depth.py
if [ -f "$DEST/hand_detector.tflite" ] && [ -f "$DEST/hand_landmarks_detector.tflite" ]; then
  exit 0
fi
TMP="$(mktemp -d)"
echo "== fetching hand models (7.8 MB)"
curl -fsSL -o "$TMP/hand_landmarker.task" "$URL"
python -I -c "import sys,zipfile; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])" "$TMP/hand_landmarker.task" "$DEST"
rm -rf "$TMP"
ls -l "$DEST"
