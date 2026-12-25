# Reuse map — existing repos for each v1 piece

Rule: reuse and modify first; build only what nothing covers. Checked on GitHub 2026-12-08.
Licence key: ✅ MIT/Apache/Unlicense (can ship in a paid closed app, keep notices) · ⛔ GPL/AGPL or no licence (can't ship; ideas only).

| v1 piece | Base we adapt | Licence | Fresh? | What we change |
|---|---|---|---|---|
| VR app core: stereo, lens warp, viewer QR, 6DoF, passthrough, hands (pinch/grab/ray), heat governor, app library | **brenpoly/CardboardXR** → `unity/` | ✅ Apache-2.0 | 2026-12 | Mid-range tuning (120 Hz, stutters, lighter hands), Bombay home, two windows, onboarding, branding |
| Cinema depth | [MiDaS v2.1 small](https://github.com/isl-org/MiDaS/releases/tag/v2_1), model_opt.tflite with LiteRT on Android | MiDaS project MIT, LiteRT Apache-2.0 | 2026-12 | SHA-256 pinned in Tools/fetch_depth.py. Check model redistribution terms before publishing. |
| Hand models runtime (Android) | **LiteRT 1.4.2** (`com.google.ai.edge.litert:litert` + `litert-gpu`) running MediaPipe Hand Landmarker's two models (`hand_landmarker.task`, float16), via our `BBBridge.androidlib` `BBModel` | ✅ Apache-2.0 (runtime and models) | 2026-12 | Replaces Unity Inference's CPU backend for hands (about 50 ms a model on the G57). **Rejected: MediaPipe Tasks 1.x**, because `TasksStatsLoggerFactory` always builds `TasksStatsProtoLogger` → `RemoteLoggingClient`, which sends app package, version, device info and usage events to Google over DataTransport, with no opt-out. Also rejected: LiteRT 2.x, which pulls in a Play AI-delivery alpha and coroutines. iOS later: the LiteRT/TFLite iOS runtime or Apple Vision. |
| Phone-apps window (share one app → live panel, taps) | **our probe** (`prototypes/android-probe/`): MirrorView, ProjectionService, VrA11yService | ours | 2026-12 | Hand-off from Unity to native overlay; nothing open-source does same-phone app mirroring |
| Android capture ↔ Unity texture pattern | t-34400/QuestMediaProjection | ✅ MIT | 2026-04 | Reuse its Unity↔MediaProjection plugin pattern for spectator clips / mirror texture |
| Wake word + voice commands (offline) | **EitanWong/com.eitan.sherpa-onnx-unity** (alt: xue-fei/sherpa-onnx-unity) | ✅ Apache-2.0 | 2026-11 | Keyword spotting + command grammar per language |
| Wake-word model training (if sherpa keyword spotting misfires) | dscripka/openWakeWord (+ rhasspy/openWakeWord-cpp) | ✅ Apache-2.0 code (check model licences) | 2026-12 | Train "Hey Bombay" style word |
| VR keyboard | ultraleap/XR-Keyboard (alt: campfireunion/VRKeys MIT) | ✅ Apache-2.0 | 2026-02 | Pinch/gaze typing, Hindi/Arabic layouts |
| Penalty Shootout | mertusta1996/Unity-Football-Freekick-Game | ✅ MIT | 2026-12 | Kick by hand swipe, keeper AI, VR camera |
| Super Over (cricket) | Dwitee/mobile-cricket (ball/bat physics) | ✅ MIT | 2026-09 | Batting by hand swing, VR stadium; most of the game is ours |
| Chess | ErkrodC/UnityChess (rules engine, 239★) | ✅ MIT | 2026-12 | 3D board, pinch to move |
| Ludo, Carrom | none usable (carrom only GPL; Ludo repos have no licence) | ⛔ | — | **Build** on the chess board/turn framework |
| Rhythm slicer | rhythm-game-utilities/rhythm-game-utilities | ✅ MIT | 2026-12 | Beat maps + slicing with hands; royalty-free music |
| Roller coaster | ajayyy/VosterCoaster (VR coaster) + SkS-GameDev/Graveyard-Roller-Coaster | ✅ MIT | 2026-09 / 2026-11 | City track, comfort settings, reaction-clip trigger |
| Cinema / 360 video | adrenak/UniVRMedia | ✅ MIT | 2025-08 | Gallery picker, SBS 3D, giant-screen room |
| Memories wall (AI depth photos) | ashkonk/DepthAnythingSentis (same Unity AI Inference engine CardboardXR uses) | ✅ MIT (use Depth Anything V2 **Small** — Apache; larger models are non-commercial) | 2026-10 | Parallax photo wall |
| Game scaffolding (menus, save, scenes) | Team-on/UnityGameTemplate | ✅ MIT | 2026-12 | Only the pieces CardboardXR lacks |
| Analytics, crash, remote config, storage, messaging | firebase/firebase-unity-sdk + firebase/quickstart-unity | ✅ Apache-2.0 | 2026-12 | Consent gate, events |
| 3D models, HDRI skies, textures | Kenney.nl, Poly Haven | ✅ CC0 | — | Environments and game props |
| Background music for every title | dig.ccMixter, 32 instrumental songs in `design/music/` | ✅ CC BY 3.0 / 2.5 (credit each song) | 2026-12 | Quiet background music; chosen per title in `MusicLibrary.cs`, credited on its menu |
| Prop mesh reduction (editor only, not shipped) | **Whinarn/UnityMeshSimplifier** v3.1.1 (`com.whinarn.unitymeshsimplifier`) | ✅ MIT | 2021 | Reduces Poly Haven props to the 150k-triangle budget (design.md 3.2a); results cached in `Art/Props/<id>/Reduced/` |
| Marketplace pack publishing (tooling only, not shipped in the app) | **rclone** | ✅ MIT | 2026-12 | Used by `docs/marketplace/scripts/` (publish, pull, withdraw) to upload packs to Firebase Storage and Cloudflare R2 |
| Fonts for all scripts | Google Noto | ✅ OFL | — | TextMesh Pro SDF atlases |

**Trial only, never in a release:** Android Vision's PinchDetector (GPL v3), in `BBBridge.androidlib/vision/`, at the founder's request (21 Dec). StereoBuilder blocks it outside `.qa` builds. Before release: ask its author for another licence, or delete the folder and use BBPinchIntent.

Avoid: Meta/Oculus SDK samples (Meta platform licence), anything GPL (ArcCreate, 3D-Chess-Unity, unity-carrom), repos with no licence.

Still to search: Ludo with a licence, onboarding/tutorial kits, Hindi/Arabic TextMesh Pro shaping, Play Billing for Unity (Unity IAP), install-referrer plugin.
| Hand mesh (the "Meta-style" hand) | Unity XR Hands 1.9 sample LeftHand/RightHand.fbx | ✅ Unity Package Distribution License (LICENSE-xr-hands.md beside them) | 2026-12 | Skinned by XRHandSkeletonDriver, our BBHand shader |
| Hand models on the GPU | Google LiteRT 1.4.2 + GPU delegate (MediaPipe's hand detector and landmarker .tflite) | ✅ Apache-2.0 | 2026-12 | BBModel.java, LiteRtHandModel.cs |
| Phone camera at 30 fps | Android Camera2 (platform API) | ✅ platform | — | BBCamera.java, AndroidHandCamera.cs |
| UI fonts | Fraunces (display), Instrument Sans (UI) | ✅ OFL-1.1 | 2026 | Instanced with fontTools; OFL texts in Art/Fonts |
| Artwork: panoramas, tiles, icons | Codex image generation, to our brief (docs/codex-prompts/v3-art-brief.md) | ✅ ours | 2026-12 | design/art, design/icons; export_art.py |

## Visuals and hand controls: libraries reviewed 24 December 2026

Licences read through the GitHub API. **None of these has been added to the app.** The Escapes are our own code.

| Repo | Licence | Use |
|---|---|---|
| brenpoly/CardboardXR | ✅ Apache-2.0 | Already our base |
| homuler/MediaPipeUnityPlugin | ✅ MIT | Alternative hand and pose tracking |
| MixedRealityToolkit-Unity | ✅ BSD-3 | Near-touch buttons, sliders, hand constraints |
| ultraleap/UnityPlugin, ultraleap/Unity-Hand-Interaction-Experiments | ✅ Apache-2.0, BSD-3 | Hands that push and grasp physical objects |
| oculus-samples/Unity-FirstHand, Unity-NorthStar, Unity-MoveFast | ⚠ MIT code, but may need Meta's SDK, which has its own licence | Study the techniques only |
| Depth-Anything-V2 (Small), Video-Depth-Anything | ✅ Apache-2.0 (Small only) | Candidates for Immersive 3D |
| sinnwrig/URP-Fog-Volumes, BasisVR/URPVolumetricFog | ✅ MIT | Fog, if the phone proves to have the headroom |
| ZloyKorovanovich/Oceana-URP, EggyStudio/Unity.Environment.Ocean | ✅ Apache-2.0, MPL-2.0 | Open sea for Wildwater |
| yessGlory17/android-vision | ⛔ GPL-3.0 | Can't ship in the app. Ideas and internal comparison only |
| blaineam/Afterglow | ⛔ AGPL | Avoid |
| Unity XR-Interaction-Toolkit-Examples, BoatAttack, googlevr/cardboard, keijiro/KinoGlitch | ❓ Licence not clear from the API | Don't use until read |
| google-research/football, `third_party/gfootball_engine` movements | ✅ Unlicense, read in the file | **In use:** GFC's 283 body movements, 0.29 MB packed |
| Quaternius Universal Base Characters, Standard | ✅ CC0, read in the file | **In use:** GFC's player bodies, reshaped; Night Circuit's pit crew |
