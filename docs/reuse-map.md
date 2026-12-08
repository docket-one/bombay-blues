# Reuse map — existing repos for each v1 piece

Rule: reuse and modify first; build only what nothing covers. Checked on GitHub 2026-12-08.
Licence key: ✅ MIT/Apache/Unlicense (can ship in a paid closed app, keep notices) · ⛔ GPL/AGPL or no licence (can't ship; ideas only).

| v1 piece | Base we adapt | Licence | Fresh? | What we change |
|---|---|---|---|---|
| VR app core: stereo, lens warp, viewer QR, 6DoF, passthrough, hands (pinch/grab/ray), heat governor, app library | **brenpoly/CardboardXR** → `unity/` | ✅ Apache-2.0 | 2026-12 | Mid-range tuning (120 Hz, stutters, lighter hands), Bombay home, two windows, onboarding, branding |
| Phone-apps window (share one app → live panel, taps) | **our probe** (`probe/`): MirrorView, ProjectionService, VrA11yService | ours | 2026-12 | Hand-off from Unity to native overlay; nothing open-source does same-phone app mirroring |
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
| Fonts for all scripts | Google Noto | ✅ OFL | — | TextMesh Pro SDF atlases |

Avoid: Meta/Oculus SDK samples (Meta platform licence), anything GPL (ArcCreate, 3D-Chess-Unity, unity-carrom), repos with no licence.

Still to search: Ludo with a licence, onboarding/tutorial kits, Hindi/Arabic TextMesh Pro shaping, Play Billing for Unity (Unity IAP), install-referrer plugin.
