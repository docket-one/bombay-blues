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
- **GFC**: rules, 24 special moves, who has them, how they meet, the light and the phone budget written in [gfc.md](references/gfc.md). Working and tested on the computer: real ball flight, the meeting rules, ropes of light, 283 movements on our players. The founder rejected the first look; see the next entry. No match plays yet.
- EditMode 394/394.
- **New phone checks:** FD-003 ScreenSnap tall and wide, 30 s each, in Home, Cinema, the Dome and Drone Racer: shape, sound, upright picture, frame gaps.
- Next: the founder judges the look, then the first playable match with six moves.

## 2026-12-24 | lane/founder | GFC playable, new look and menus; Night Circuit brief

- **GFC plays as a whole game on a computer**: seven a side, referee, set pieces, halves, a saved season of six clubs, quick matches, Pro camera and your own eyes, hands, controller or keyboard, opening trailer, music and crowd. Two grounds (grass and a neon city of glass), each clear, in rain or in snow. Weather is look and sound only, by the founder's decision. What is built and what is not: [gfc.md](references/gfc.md).
- **Founder's verdicts acted on:** the first look, an early play-through with folded players and a far camera, and the first menus were all rejected and rebuilt. Now: [grounds and weather](../reports/screens/gfc/look-2.jpg), [play](../reports/screens/gfc/match.jpg), [menus](../reports/screens/gfc/menus.jpg).
- **To try without a phone:** `unity/Builds/GFC-PC/GFC.exe`, made by `DeskBuild`; not in the repository.
- **Checks:** EditMode 408/408. A pretend controller played a season match, half-time, full time and the next match, in both cameras and with nothing in hand.
- **Not done:** a loading trailer, download from our own servers, eighteen of the twenty-four moves, a first lesson, a season of three hours, different kits for each club.
- **New phone check, FD-004 GFC:** 60 frames a second for 20 minutes in the neon city with rain, comfort of both cameras, playing by hand, reading the menus. About 126 draws an eye before merging, so expect work here.
- **Night Circuit (founder):** cockpit view without the bar overhead, several circuits, day, night and rain, drifting on real car physics. Brief and first research in [night-circuit.md](references/night-circuit.md). Nothing is built.
- Next: the founder plays GFC; finish Night Circuit's study and show its look.

## 2026-12-25 | lane/founder | Founder's changes after playing GFC and Drone Racer; Night Circuit's car

- **GFC (founder: "only the character and their physics need to do better, rest is great", later):** both cameras now face from your player to the ball, or the goal when the ball is at your own feet. Measured over a match: 17 degrees off the line on average, turns up to 115 degrees a second.
- **Drone Racer (founder: "epic"):** Easy has an accelerator, there is a Controls page, and the Steady camera is gone. This is the co-founder's product, changed at the founder's request; please merge before working on it.
- **PC versions of any game** to try without a phone: `DeskBuild -game gfc|drone`. Games that don't read keys get the keyboard as a controller.
- **Night Circuit:** study finished, our own car modelled and painted with our brand ([picture](../reports/screens/night-circuit/car.jpg)). Royal Park, 4.2 km, built to look at by day, at night and in rain with vibration, glare, drift, smoke, dust, lasting skid marks and rain on the glass ([picture](../reports/screens/night-circuit/look-1.jpg), film from `CircuitFilm`). Waiting for the founder's verdict; no driving yet.
- **YouTube on the Dome from a PC** (`unity/Tools/live_dome_desk.py`), for the founder to try: the phone's own shaders, YouTube in its own window, nothing saved. The phone version also loses the hairline round films; that change compiled but has not run on a phone.
- **Checks:** EditMode 414/414 with everything in. GFC's match and Drone Racer's three stages and freestyle played through by a pretend controller. Pinch to accelerate and fist to boost have not been tried by hand.
- **For the phone (FD-004, and Drone Racer's checks):** comfort of a camera that turns by itself in GFC, and of the fixed drone camera now that Steady is gone.
- Next: the founder's verdict on Night Circuit's look, then real driving with grip, weight and drift.

## 2026-12-25 | lane/founder | Night Circuit raced by the founder; GILLA studied; three games' next changes noted

- **Night Circuit can be raced on a computer:** real physics, hills, sound, rain on the visor, three laps, three rivals, best laps kept. Founder: "superb". `DeskBuild -game circuit`; the copy already built still has the old dust.
- **Dust built** to follow the ground and the force ("impact and surface dependent"). Seen on film on gravel, grass, a slide and a wall.
- **Noted, not built, by the founder's order:** seven points for [Night Circuit](references/night-circuit.md) (no help, 20 rivals, status low, damage and crashes, penalties, pits, fastest lap); one way to fly and stronger acceleration for [Drone Racer](references/drone-racing.md), which is the co-founder's; better body movement for [GFC](references/gfc.md), with free sources found and their licences read.
- **Eight circuits:** layouts drawn (`tools/art/circuit/circuits.py`), scenery not started.
- **Hunter Inbound:** started; see the next entry.
- **The Dome:** stays open through a hiccup, hall sound on a PC, edge softened less. The softer edge has not been looked at by the founder.
- **NCS songs:** a list to download by hand (`design/music/ncs/songs.html`); they stay on this PC until NCS says yes.
- **Heat and crashes on the phone:** [answer and budget](phone-vr-benchmarks.md). No PC game has run on the phone. One rival car is 40,752 triangles, so 20 of them cannot go there as they are.
- **Checks:** EditMode 422/422, then 3/3 new dust tests. A pretend keyboard raced a whole race in the editor. Nothing on a phone.
- Next, for the founder to choose: measure Night Circuit on the phone, the seven points, the eight circuits, or GFC's bodies.

## 2026-12-25 | lane/founder | 0080c1e, 2c12c9b, b4bd83a | Hunter Inbound's monkey and monster

- **Built:** a customisable monkey and a monster on one skeleton ([record](references/gilla.md)). They run, jump, grab, throw, get knocked over and get up, with fur, separate fingers and moving faces.
- **Founder's corrections, done:** walls are slapped and jumped off, up and along, never climbed (at most seven pushes before a floor; the limit is ours). The chest and arms lead and the lower body follows after, 11 to 13 cm behind while running; a spring error had thrown it ahead. The monster has two long clawed fingers and a thumb. The founder has not yet given a verdict on the new film.
- **Longer, fewer, faster strides** (founder: "the stride is longer with less steps"): 9.6 m/s with a hand down every 2.7 m, 3.5 times a second; it was 6.8 m/s at about twice the steps for the distance. The monster does 10.2 m/s. Hand and stick controls for it are written in the record, not built or tried.
- **Voice:** mouths follow the player's microphone and a shout becomes a scream. Every monkey sounds like a child, a monster deep, about 40 ms late. Sending voices to friends is not built.
- **Monsters studied up close, hands too:** a weapon hand, power and weakness is designed for each of ours. None is built.
- **Checks:** EditMode 439/439. A planted hand slides 0.0 cm. A body and its physics cost 0.11 to 0.16 ms a frame on the PC; fur drawing and the phone are not measured. The microphone was tried with recordings, never with a person speaking live.
- **Known flaws:** your own hands cross for a moment on landing; a thin crease shows at a sharply bent elbow. `HunterFilm` stops after about 750 pictures in one run, cause unknown: film two clips at a time.
- **Not playable yet:** seen only in a bare test room.
- **The Dome on the phone:** a test build (com.bombayblues.vr.qa) with the Dome is installed on the Moto G57 Power for recording a trailer. Nothing is recorded, and there is no result for CF-004 or the crashes yet. The Dome is not in the normal app build.
- **PC disk:** 56 GB free after a clean-up the founder approved. Unity's cache in the `lane/qa-device` copy is gone, so its first opening will be slow; its 4 unpushed commits are untouched.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December.
- Next: the Regal picture palace, the first of six maps, decorated on floor, walls, ceiling and props and shown in six directions. Then sounds, the see-through alert, ways to be caught, and bots, so one person can play as monkey or monster. Server choice and prices go to the founder before anything goes online.

## 2026-12-25 | lane/founder | Hunter Inbound's first map: the Regal

- **Built:** lobby with two stairs and a gallery, hall with rows to crawl under, balcony and four boxes, stage and backstage. All floors, walls, ceilings and props carry our own drawings. [Six directions of five spots](../reports/screens/hunter-regal/six-directions.jpg); how it is made and what it copies from life is in [the record](references/gilla.md).
- **Size:** 60,514 triangles in six pieces with one material; light worked out beforehand.
- **Tried by computer-driven bodies:** a monkey and a monster ran from the street doors to backstage without getting stuck, and a monkey jumped along the hall's wall.
- **Not built:** projection room, roof and neon sign; projector beam, swaying curtains, things to knock, open or throw; design.md's "something moving in every quarter" is met only in the lobby towards the street and in the hall towards the screen.
- **Not checked:** the phone, both eyes, a person playing.
- **Checks:** EditMode 440/440, one new (the map's size, solids and light).
- Next: the Regal's moving things and upper rooms, or controls and bots so one person can play in it.

Append dated sessions with branch, code SHA, work, checks, blockers, Android results and next action.
