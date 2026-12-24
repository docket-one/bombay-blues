# Founder progress

Owner of platform, launch games and Android verification for both accounts. Publish through main. See [assignments](codex-prompts/cofounder.md).

## 2026-12-19 | lane/qa-device to main | fe6bea5cbfa0cb92f62bff2a5d2fe864a6f71f20

- Changed system panels to intercept input and consume the dismissing click. Added a regression test. EditMode passed 276/276.
- Android QA on Moto G57 Power, Android 17. Signed APK verified after install. Two cold launches reached the launcher with no exception in sampled startup logs. No new recording taken. APK is 242,486,394 bytes, above the initial target.
- Next, check quick settings and ScreenSnap with hands and Bluetooth in Cinema and a game. Confirm Back closes only the panel, no action leaks through and app control resumes. Physical interaction remains unverified. Revisit recorded frame pacing separately.
- Co-founder Android queue is empty. For each request log ID, requested and tested SHA, device, OS, steps, metrics, outcome and retest here.

## 2026-12-19 | lane/qa-device | 84fb160

- Cinema now defers left stick selection until release. Added an EditMode regression and a development-only virtual controller run for Cinema, Quick settings, ScreenSnap and returning Home.
- Checkpoint before Android verification. Pending Unity tests and phone run with qaPad. Physical Bluetooth and hand input remain open. No co-founder requests received.

## 2026-12-19 | lane/qa-device | a7d885c

- First phone run of 84fb160 on Moto G57 Power, Android 17 failed. Both system panels dismissed and no movie started. Scene transitions restarted hand tracking twice while a virtual pad was present. LiteRT output lookup threw ArgumentNullException on each cancelled setup.
- Added controller suppression to CoreServices and an early return during cancelled HandTracker setup. Building for repeat verification. Updated the session reader to pick up pending founder checkpoints.
- Next, repeat qaPad and check camera stays off between connect and disconnect and the detector returns afterward. Physical controller and gesture tests pending.

## 2026-12-19 | lane/qa-device | a7d885c phone retest and 122078c follow-up

- Moto G57 Power Android 17, a7d885c with a virtual gamepad. Both panels returned to Cinema, no playback started, short Select returned Home. Camera remained off throughout controller mode and the detector recovered 4.46 seconds after disconnect. No exceptions. 278 EditMode tests passed. Fixed a verifier marker typo and checked the same phone log.
- Follow-up found idle gaze clicking through tiles into Monsoon after disconnect. 122078c adds a 2 degree re-aim requirement after disconnect and dwell selection. Added a stationary Home check. Pending fresh build, phone retest and EditMode run. No physical controller test yet.

## 2026-12-19 | lane/qa-device to main | 122078c verified

- Moto G57 Power, Android 17. APK SHA-256 e5cf27e03d0f9a4dcab19a44bafcae1b0f62bb20e7ffaee12e32fec45621f541 verified after install. Unity EditMode 279/279. Export validated, 242,492,416 bytes, above target.
- Virtual controller passed on phone. Quick settings and ScreenSnap both dismissed to Cinema without playback. Short Select returned Home. Camera stayed off during controller use. Detector initialized 4.86 s after disconnect. No unintended clicks in the six-second stationary check. No new recording. Returned phone to launcher, thermal status 1. Earlier extended use reached thermal status 3.
- Next, test real Bluetooth and hands in Cinema and a game. Check the 2 degree gaze reset in a headset and investigate the hand restart delay and sustained heat. ScreenSnap frame pacing is still open. No co-founder Android requests as of this check.

## 2026-12-19 | lane/qa-device | d02e420

- Your Room now uses a reduced stereo baseline, camera-textured hand meshes and index fingertip aiming. Preserved panel positions, projected press at 48 cm, pinch and drag. Normal VR retains its existing cursor and full baseline.
- Checkpoint pending build, Unity tests, camera frame check and headset alignment. A single camera supplies the background. Hand boundaries approximate the tracked mesh. No co-founder Android requests.

## 2026-12-19 | lane/qa-device | ea7bb0b

- First Moto G57 Power Android 17 run of 92895fe drew 198 frames in eight seconds. Eye separation changed to 0.35 and returned to 1. The final hand count was zero with limited AR tracking. All 282 EditMode tests passed, including a fingertip press offset from head aim.
- Added a camera-relative hand path limited to fresh passthrough frames during pose initialization and peak hand counts. Pending repeat phone check and tests. No co-founder requests.

## 2026-12-19 | lane/qa-device to main | ea7bb0b verification

- Moto G57 Power Android 17. Verified installed QA APK d3c597381409a8dab9d20488f4e21f9274e01a71a3ef1065da840fd60ff27c5e. All 283 EditMode tests passed. The startup check timed out without focus on the first launch. After retry, Your Room displayed 187 frames in eight seconds and sent 46 camera-relative frames to hand tracking. Baseline 0.35 in the room and 1 on exit. No capture saved.
- Peak hands was zero. Pending physical headset acceptance for outline alignment, hovering, forward press, pinch drag and comfortable stereo separation. The initial 35% spacing is provisional. Review these with a visible hand before signing off. No co-founder Android requests.

## 2026-12-19 | lane/qa-device | reference review against 33ccf95

- Compared five supplied frames with CardboardXR documentation, our imported source at 09340d6 and the current Your Room path. See [reference review](your-room-reference.md). Direct video playback unavailable. No runtime changes or additional phone tests.
- Found the removed app library, palm settings and anchor placement paths. The existing RoomBoundary scan has no dock action. Next, verify real fingertip alignment and palm pinch before accepting the new rendering. Treat world anchoring as a separate test. No co-founder QA requests.

## 2026-12-24 | lane/founder | 134b824 and 9cba1eb

- This account is the founder from today; the 24 December sessions in the co-founder tracker were done here before that was corrected.
- **Immersive 3D (134b824).** Depth now follows motion, goes flat at cuts and leaves subtitles flat. A new moving-edge test measures it: wrong outline pixels 40% to 17%, background shimmer 0.30 to 0.02 px, near and far swapped after a cut 3.4% to 0. Details and downsides in [immersive.md](immersive.md).
- **YouTube and other apps on the Dome (9cba1eb).** Uses Cinema's sharing route: the app stays in front and the phone draws the hall round it. Fill or Wrap, black bars found and cut, seats lit by the picture. On the PC the shipping shaders were drawn from seven views in Chrome's WebGL, the bar finder passed its own test, the Java compiled and the Dome was played through with a pretend controller. **Nothing of this has run on a phone.**
- **Costs.** The video is started before mounting the phone, sharing ends after 30 minutes, the app's sound comes without the hall's acoustics, lasers and sparks are off, and protected apps show black. The Dome's hall is 130,000 triangles an eye, drawn in the phone's own renderer, not yet timed.
- **Catalogue (founder).** GFC and Hunter Inbound replace Clubhouse (on hold) and Wildwater (dropped); Dead Signal becomes a zombie survival shooter. Online: Drone Racer, Night Circuit and Hunter Inbound only. Every game must meet [design.md 11.1](design.md).
- EditMode 378/378.
- **Phone checks waiting, all ours now:** CF-001 Escapes, CF-002 to CF-003 Drone Racer, CF-004 the Dome, FD-001 Immersive 3D comfort and frame time, FD-002 YouTube on the Dome (start, orientation, head tracking, bars, Fill and Wrap by two-finger tap, return, 60 draws a second for 20 minutes).
- Four commits on `lane/qa-device` up to c0e9191 are still only on this computer.
- Next: GFC's record, its look for approval, then its first playable match.

## 2026-12-24 | lane/founder | GFC design and first look, ScreenSnap for Reels

- **ScreenSnap** (founder's rule: in every app and game): a tall 720 × 1280 Reel shape, now the default and remembered; the 20 December pacing fixes brought over from `lane/qa-device`; a test that every app and game can be recorded. Rule in design.md 11.1.
- **GFC**: rules, 24 special moves, who has them, how they meet, the light and the phone budget written in [gfc.md](references/gfc.md). Working and tested on the computer: real ball flight, the meeting rules, ropes of light, 283 movements on our players. [First look](../reports/screens/gfc/first-look.jpg) waits for the founder's judgement. No match plays yet.
- EditMode 394/394.
- **New phone checks:** FD-003 ScreenSnap tall and wide, 30 s each, in Home, Cinema, the Dome and Drone Racer: shape, sound, upright picture, frame gaps.
- Next: the founder judges the look, then the first playable match with six moves.

Append dated sessions with branch, code SHA, work, checks, blockers, Android results and next action.
