# Third-party notices

## Google Cardboard SDK

Parts of `Assets/_Project/Scripts/Stereo/` are C# ports of the Cardboard SDK
(https://github.com/googlevr/cardboard), licensed under the Apache License 2.0:

- `PolynomialRadialDistortion.cs` — from `sdk/polynomial_radial_distortion.cc`
- `LensDistortion.cs` — from `sdk/lens_distortion.cc` and `sdk/distortion_mesh.cc`
- `ViewerParams.cs` — field layout from `proto/cardboard_device.proto`, Cardboard v1 values from
  `sdk/qrcode/cardboard_v1/cardboard_v1.cc`

Parts of `Assets/_Project/Scripts/Tracking/` port the SDK's head tracking, under the same license:

- `SensorFusionEkf.cs` — from `sdk/sensors/sensor_fusion_ekf.cc`
- `GyroscopeBiasEstimator.cs` — from `sdk/sensors/gyroscope_bias_estimator.cc`
- `SensorFilters.cs` — from `sdk/sensors/lowpass_filter.cc`, `mean_filter.cc`, `median_filter.cc`
- `Rotation.cs`, `Vector3d.cs`, `Matrix3x3d.cs` — from `sdk/util/rotation.cc`, `vector.h`,
  `vectorutils.cc`, `matrix_3x3.cc`, `matrixutils.cc`

`Assets/Plugins/Android/CardboardXRImu.cpp` follows the SDK's Android sensor readers
(`sdk/sensors/android/device_gyroscope_sensor.cc`, `device_accelerometer_sensor.cc` and
`sensor_event_producer.cc`), rewritten to read both sensors on one thread into a buffer.

Changes from the original: translated from C++ to C#, triangle strips replaced with a triangle list,
an iteration cap added to the inverse distortion solver, the sensor fusion's mutex removed (samples
arrive on one thread), and `acos` clamped when reading a rotation's angle.

Copyright 2019 Google LLC. Licensed under the Apache License, Version 2.0:
http://www.apache.org/licenses/LICENSE-2.0

## ZXing.Net

`Assets/Plugins/ZXing/zxing.dll` is ZXing.Net 0.16.11 (https://github.com/micjahn/ZXing.Net),
the `lib/netstandard2.0` build from the NuGet package `ZXing.Net` 0.16.11, unmodified. Used to
decode viewer QR codes. Licensed under the Apache License 2.0.

- Package SHA-256: `7d39234d668e558b3d374d18116ed57021d7c0df482801f1e1db4f1db9314ec3`
- `zxing.dll` SHA-256: `f3b823b6fd6492525a7547989056883def5d43be1e12c4f63fa54df73e3c5cfc`

## BlazeHand models

`Assets/_Project/Hands/Models/hand_detector.onnx` and `hand_landmarks_detector.onnx` come from
https://huggingface.co/unity/inference-engine-blaze-hand, which converts Google's MediaPipe hand
models to ONNX. Licensed under the Apache License 2.0.

## Headset photos

The photos in `docs/photos/`, used by the headset timeline page, are from Wikimedia Commons. Each
keeps its own license (CC BY, CC BY-SA, CC0 or public domain), and the page credits its author and
license and links to its Commons page beside it.

## Phone door generator libraries

The phone door generator page bundles three libraries, unmodified, in `docs/door-generator/vendor/`. Their
licenses are in `vendor/LICENSES.txt` beside them.

- `manifold.js` and `manifold.wasm`: Manifold 3.5.4 (https://github.com/elalish/manifold), for the
  door's geometry. Licensed under the Apache License 2.0.
- `three.module.js`, `three.core.js` and `OrbitControls.js`: three.js r187 (https://threejs.org), for
  the 3D preview. MIT License.
- `fflate.js`: fflate 0.8.3 (https://github.com/101arrowz/fflate), for writing the 3MF and zip files.
  MIT License.

## MediaPipe hand models (LiteRT)

`Assets/Plugins/Android/BBBridge.androidlib/src/main/assets/bb_models/hand_detector.tflite` and
`hand_landmarks_detector.tflite` are Google's MediaPipe Hand Landmarker models
(https://ai.google.dev/edge/mediapipe/solutions/vision/hand_landmarker), run with LiteRT. Copyright
Google LLC. Licensed under the Apache License 2.0.

## Instrument Sans and Fraunces

`Assets/BombayBlues/Art/Fonts/InstrumentSans-*.ttf` (https://github.com/Instrument/instrument-sans) and
`Fraunces-SemiBold.ttf` (https://github.com/undercasetype/Fraunces), unmodified; the SDF font assets
beside them are generated from these. Licensed under the SIL Open Font License 1.1 (`OFL-*.txt` beside
the fonts).

## Sintel (trailer)

`Assets/StreamingAssets/Cinema/Sintel trailer.mp4`, the film bundled with Cinema: "Sintel" trailer,
(c) copyright Blender Foundation | durian.blender.org, https://download.blender.org/durian/trailer/.
Licensed under Creative Commons Attribution 3.0 (https://creativecommons.org/licenses/by/3.0/).
Shown in the library as "Sintel (trailer) · Blender Foundation, CC BY 3.0".

## Poly Haven models (Home's furniture, plants and objects)

- Source: https://polyhaven.com, licence CC0 1.0 (public domain; no attribution required, credited here anyway).
- Used in `Assets/BombayBlues/Art/Props/`, with textures converted to 8-bit and meshes reduced for phones:
  sofa_02, mid_century_lounge_chair, modern_arm_chair_01, Ottoman_01, modern_coffee_table_02,
  coffee_table_round_01, side_table_tall_01, modern_wooden_cabinet, steel_frame_shelves_03,
  modern_ceiling_lamp_01, brass_candleholders, potted_plant_01, potted_plant_02, potted_plant_04,
  brass_vase_01, ceramic_vase_01, ceramic_vase_03, hanging_picture_frame_01, wine_bottles_01.

## Songs from dig.ccMixter

Played quietly in the background, credited on each title's menu. Converted to Ogg Vorbis, trimmed and levelled.
The whole library of 32, with every song's credit and sources, is in `design/music/`; only these are in the app:

- Drone Racer, Monsoon: "Drive" by Alex, https://ccmixter.org/files/AlexBeroza/43098, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "Drive (Original RumbleStep Mix)" by cdk (CC BY 3.0).
- Drone Racer, Kites: "Spinnin'" by Alex, https://ccmixter.org/files/AlexBeroza/32423, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "Sticky Bumps (featuring Debbizo)" by spinningmerkaba (CC BY 3.0).
- Drone Racer, Works: "Reusenoise  (DNB Mix)" by spinningmerkaba, https://ccmixter.org/files/jlbrock44/56531, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "Last Minute Blues synth 80 bpm" by reusenoise (CC BY 3.0), "Last Minute Blues synth sequence 80 bpm" by reusenoise (CC BY 3.0), "Last Minute Blues x0x bass 80 bpm" by reusenoise (CC BY 3.0).
- the Dome: "Toward Isolation" by onlymeith, https://ccmixter.org/files/onlymeith/37438, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "Spatial voyage from A to B" by Hans Atom (CC BY 3.0).
- Hunter Inbound, menu and trailer: "Undercover" by Kraftamt, https://ccmixter.org/files/Karstenholymoly/40639, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "Say Ah" by Madam Snowflake (CC BY 3.0).
- Hunter Inbound, while nobody is near: "Interstellar Noodle" by Doxent Zsigmond, https://ccmixter.org/files/doxent/47699, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "Noodling again" by debbizo (CC BY 3.0).
- Hunter Inbound, hunted: "the dice are thrown" by My Free Mickey, https://ccmixter.org/files/myfreemickey/39210, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "Freedom to Share (stems)" by TheDICE (CC BY 3.0).
- Hunter Inbound, won: "Zest" by basematic, https://ccmixter.org/files/basematic/34457, CC BY 3.0 (http://creativecommons.org/licenses/by/3.0/). Uses "zest stems" by urmymuse (CC BY 3.0).

## UnityMeshSimplifier (editor only)

- https://github.com/Whinarn/UnityMeshSimplifier, v3.1.1, MIT licence, Copyright (c) 2017-2021 Mattias Edlund.
- Reduces the props' meshes once in the editor (`WorldBuilder.Reduced`); nothing of it ships in the app.

## MiDaS v2.1 small • Intel ISL

Android Immersive depth. Source and weights published at https://github.com/isl-org/MiDaS/releases/tag/v2_1 (model_opt.tflite).
MIT License

Copyright (c) 2019 Intel ISL (Intel Intelligent Systems Lab)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.


## Bombay Blues original and project-supplied sources

- GFC's 283 body movements are from Gameplay Football, as published in Google Research Football commit 3d9e754, third_party/gfootball_engine. Unlicense, public domain. Packed by unity/Tools/pack_football_moves.py.
- GFC's player body and eyes are from Quaternius, Universal Base Characters [Standard]. CC0 1.0. Reshaped by us. Suits, hair, boots, ball, stadium and light are ours.
- Night Circuit's pit crew wear our overalls and helmets over the same Quaternius body. CC0 1.0. Poses, tools and paint are ours.

- sea_salt is the original dining set and six procedural textures made with Blender 5.2.1. Rebuild from tools/art/sea_salt/dining.py in an empty output directory with Blender in background factory-startup mode. Verify the exported FBX there with verify.py. No external model or texture is used.
- HallSpec, the Auditorium mesh and finish generators and HallLights derive from the project-supplied prototypes/archives/cinema.zip (SHA-256 ac87c523b8c4b6ed4539c27a8f444f8595254f25ffb0b543be4ef85dcb9a6880). Geometry follows the supplied All-VR section 0.5. Confirm redistribution rights with the project owner before public distribution.

## Android Vision pinch detector • yessGlory17 (QA builds only)

`Assets/Plugins/Android/BBBridge.androidlib/vision/PinchDetector.kt`, from https://github.com/yessGlory17/android-vision at 3fb90eccd9990c2190d98c558481da67fbe78315, unchanged. GNU GPL v3, full text in `vision/LICENSE`. It is built only into QA apps (application id ending in `.qa`) and must not be in a published app: see `vision/NOTICE.md`.
