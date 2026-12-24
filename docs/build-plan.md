<!-- The shared build plan. Status lives in docs/build-tracker.md; product positioning in docs/v1-plan.md.
     Change this file only for a founder decision, and say which revision it belongs to. -->
# Bombay Blues v1: full build inventory and build order (on the Unity / CardboardXR base)

## Revision 6 (17 Dec, founder): a premium games platform, five flagships first
Founder, verbatim intent: "Bombay Blues is a premium VR gaming and entertainment platform targeting teenagers and adults"; "Quality takes priority over catalogue size. Do not deliver twenty mediocre applications when five exceptional applications would make a stronger product"; "Do not confuse a working mechanic with a complete game. A working gun is not an FPS." This replaces Revisions 2 to 5 wherever they conflict: Revision 6 over 5, 5 over 4, 4 over 3, 3 over 2, and 2 over the original plan.

**The approved catalogue: ten games, and only these.** Nothing joins it without the founder.
Changed by the founder on 24 December 2026: GFC and Hunter Inbound replace Clubhouse (on hold) and Wildwater (dropped), and
Dead Signal is now a zombie shooter. Only Drone Racer, Night Circuit and Hunter Inbound are played online. The
[launch roadmap](launch-roadmap.md) holds the current detail.

| # | Game | What it is |
|---|---|---|
| 01 | **BLACKOUT** | Tactical cinematic FPS |
| 02 | **ABYSS** | Underwater exploration and survival |
| 03 | **NIGHT CIRCUIT** | Realistic racing simulator |
| 04 | **DEAD FREQUENCY** | Psychological survival horror (new: below) |
| 05 | **ORBITAL** | Space exploration and combat |
| 06 | **DRONE RACER** | FPV drone simulation |
| 07 | **THE RUINS** | Fantasy action adventure |
| 08 | **DEAD SIGNAL** | Zombie survival shooter: a long story with checkpoints |
| 09 | **GFC: GALACTIC FOOTBALL CENTER** | Football as one player, with huge special moves |
| 10 | **HUNTER INBOUND** | One monster hunts ten survivors, online or with bots |

The catalogue is for teenagers and adults, and it holds games. Home, Cinema, the Escapes, the hand lessons and Memories
are platform features and experiences: nothing in this revision removes them, and none of them counts as one of the ten.

**Removed from the consumer catalogue (17 Dec).** Out as products:
- **Lantern**: the horror prototype, archived in `prototypes/archives/lantern.zip`. It is a separate project from Lantern
  Range (`prototypes/README.md`).
- **Lantern Range**: the blaster target game (R8.4).
- **Skyline Pop**: the balloon game.
- **Balloon popping**, in every form, including R6.2's balloon pop in your room and the balloon reward in onboarding
  (M1 item 17).
- **Elementary target shooting**: the shooting practice Lantern Range was built on. No other shooting experience is in
  the catalogue, and target practice is not a game.
- **Children's arcade experiences**: the Arcade page as it stands, and anything built to that brief.
- **Generic Unity demonstration games**, and **any experience built merely to increase the application count**. The
  CardboardXR demos (Air Paint, Cube Sandbox, Orb Rush, Portal) went in M1 for this reason (rule 5, `09340d6`); they
  stay deleted.

**Reusable engineering is preserved as components, not products.** The removal takes the products away, never the
machinery underneath them. Kept:
- the hand cursor, the gesture set, grab, throw and haptics (R8), and the aim-follows-the-cursor rule with its recoil;
- the paper and balloon shader (`BombayBlues/Balloon`), pooled targets, pooled shots and `BBSparks`;
- the Ready / Playing / Results card, the combo and best-score code, the swept-shot and hit tests with their tuning
  (`docs/phone-vr-benchmarks.md`);
- the rooftop panorama, its ambience and its lamp rig;
- the blaster prop on its stand, as a prop, not as a game.

Rule 5 still applies underneath: what no catalogue game uses is deleted, and new code replaces old code for the same job.
Taking the two entries out of the catalog, the launcher and the scenes is a code task in the tracker (R14.7), not part
of this revision.

**GAME 04 is DEAD FREQUENCY: psychological survival horror.** An abandoned underground metropolitan railway system,
after a mysterious citywide evacuation. Required before it counts as built:
- realistic industrial architecture: platform halls, cross-passages, escalators, tunnels, service corridors;
- abandoned trains, inside and out;
- flooded tunnels;
- emergency lighting as the only light, with falloff, flicker and failure;
- electrical control rooms: breakers, switchgear, gauges;
- interactive machinery: doors, lifts, pumps and gates that need power;
- environmental storytelling: the evacuation told in objects and rooms, not in text;
- intelligent enemy behaviour: it searches, hears, hunts and loses you again;
- inventory and resource management;
- environmental puzzles: power, water, access, sequence;
- spatial sound: footsteps, drips, a train, the enemy, each placed;
- cooperative multiplayer, with proximity voice communication inside it;
- cinematic narrative progression: the story moves in scenes;
- multiple endings.

Where an older line names the horror differently, this wins: the "Lantern horror" row in `docs/phone-vr-benchmarks.md`
now tests DEAD FREQUENCY, and the first prop game in `design.md` 6 (Lantern Range) is no longer a catalogue game. Co-op
and proximity voice rest on R12, which is built but not on a phone, and on voice, which is not built at all: that is the
largest dependency in this revision, named here rather than found later.

**Quality: a complete game, not a working mechanic.** A flagship is accepted only when every one of these is true, and
this list is the acceptance test, not advice:
- a distinct artistic identity;
- professionally designed environments;
- believable materials and lighting;
- meaningful gameplay mechanics;
- environmental interaction;
- physics that fit the game;
- character and object animation;
- spatial audio;
- progression and objectives;
- replayability;
- save and resume;
- controller support;
- the multiplayer the game needs;
- proper onboarding;
- pause and settings menus;
- polished transitions;
- performance measured on the reference phone.

**The working-mechanic rule.** A working gun is not an FPS. A moving car is not a racing simulator. A dark corridor is
not a horror game. An underwater scene is not a survival game. A mechanic is a component, not a product (rule 5), and a
build report that shows a mechanic working says so in those words instead of calling the game done.

**The visual bar.** Target the visual ambition of premium 2019 PCVR and PlayStation VR games, on a phone, with modern
mobile rendering. Benchmark against Half-Life: Alyx, Asgard's Wrath, Stormland, Blood & Truth, Red Matter 2, Resident
Evil 4 VR, Metro Exodus, Alien Isolation, Gran Turismo Sport, Subnautica, The Walking Dead: Saints & Sinners. Never
default to low-poly or cartoon because the hardware is a smartphone: the graphical limit is found by profiling the
device, not assumed. Detailed assets, baked lighting, physically based materials, atmospheric depth, environmental
animation, realistic proportions, intelligent optimisation. The rules are in `design.md` 11.

**The first production milestone: five flagships, with the Immersive engine beside them.** Everything else waits behind
these.

| # | Item | Complete means |
|---|---|---|
| R14.1 | **Home: the luxury penthouse** | the furnished penthouse in every direction (3.2a), holding the frame-rate gate when hot |
| R14.2 | **Cinema**, with shared watch parties | curved screen, your videos in 2D and 3D, 180° and 360°, and a party that watches together over R12 |
| R14.3 | **BLACKOUT**: one complete tactical mission | a mission that starts, plays and ends, at the quality and visual bar |
| R14.4 | **NIGHT CIRCUIT**: one complete playable circuit | a circuit, a car with believable handling, a cockpit, timing, and a reason to run it again |
| R14.5 | **DEAD FREQUENCY**: one complete survival horror chapter | a chapter that starts, plays and ends, with the list above |
| R14.6 | **The Immersive 2D-to-3D engine** | one engine, shared by Cinema and the catalogue, built alongside the platform (not one per app) |

These five set the commercial quality benchmark for everything after them. Quality outranks catalogue size: five
exceptional applications, not twenty mediocre ones.

**What this changes in Revisions 2 to 5**
- Revision 2's "smaller, polished first content slice" (Balloon Pop, Cinema, Teleport, Penalty Shootout, Rain Room) is
  replaced by the five flagships. Cinema carries forward inside them; Balloon Pop is removed.
- The games named in M4 and M5 that are not in the ten are not scheduled: Teleport, Penalty Shootout, Rain Room, Super
  Over, Ludo, Chess, Carrom, the rhythm slicer and the roller coaster over the city. **For the founder:** which of these,
  if any, fold into a catalogue game (Penalty Shootout and Super Over into CLUBHOUSE, the roller coaster into NIGHT
  CIRCUIT) and which are dropped. Until that is answered, none of them is built.
- M1 item 17's balloon-pop reward and R6.2's balloon pop in your room lose their content. Onboarding's reward step needs
  a new reward, and the Arcade page empties until a catalogue game exists. **For the founder:** what the reward becomes.
- R13.4's Air Paint, Cube Sandbox, Orb Rush and Portal are tools and demos, not catalogue games: they are not flagships
  and they do not count towards the ten. Whether they are built as tools is the founder's call.
- "Not in v1: ... gamepad input" is overridden for the flagships: controller support is now a requirement (R14.3 to
  R14.5).
- Everything technical stands: the 60 fps gate on the G57 with the camera on, the 20-minute thermal test, the acceptance
  gates, the iOS export check, and founder rules 1 to 6.

**Shortcuts and downsides, said now:**
- **Five flagships is a smaller catalogue and a slower fill.** The store, the packs and the other five games wait behind
  them, so the app ships with five things to do. That is the founder's trade, made for quality.
- **Premium visuals pull against the 60 fps gate on a phone.** Home already falls to 45 fps when hot in its 3DoF build.
  The profiling rule decides what each scene carries, and a scene that misses the gate is cut back rather than shipped.
- **DEAD FREQUENCY cannot be complete without co-op and proximity voice**, which need R12 on a phone and voice from
  scratch. Either the milestone waits on R12, or the chapter ships single-player first. The founder decides which.
- **A psychological horror game for teenagers and adults leans on the age gate.** M7's age gate and parental controls
  stop being paperwork and start being load-bearing.
- **Save and resume per game is more than R1.3's saved place.** Each flagship needs its own save state, and no platform
  piece for it exists yet.
- **Controller support means gamepad input**, which the "Not in v1" list excludes. It is now in scope for the flagships,
  and it is a platform piece, not a game piece.

## Revision 5 (10 Dec, founder): CardboardXR's 6DoF, XR and apps, in our look and input
Founder, verbatim intent: "please check if this is integrated properly. It has a different mechanism of control and visuals from what we have built: 1. more accurate 6dof control - inertial slam over gyro 2. XR capability 3. multiple applications like games, hand sketch, interative cubes and all". This adds to Revision 4. Where it conflicts with the 8 Dec decision "Home runs in 3DoF",
the G57 spike (R13.1) decides; until then that decision stands.

**What the check found (10 Dec: our `unity/` against brenpoly/CardboardXR `2cb46a2`, upstream's latest, which we copied on 8 Dec):**

| Capability | CardboardXR | Bombay Blues now |
|---|---|---|
| Stereo, lens distortion, viewer QR, gyro fusion | Yes | Kept and in use |
| 6DoF: ARCore/ARKit visual-inertial tracking fused with the gyro, accelerometer in position (`HeadPoseFusion`, `ArPoseSource`, `NativeImu`) | On by default; the lobby starts in 6DoF with a room scan | Code kept, but **off everywhere**: Home and all six experiences ask for 3DoF (`DemoCatalog.HomeRequirements`, each `*Setup.cs`). Reason (decision log, 8 Dec): in the first G57 build ARCore barely tracked (0 Hz, 100 poses rejected) and took the camera and CPU from the hands. That failure was never root-caused |
| Hands | BlazeHand on Unity Inference, from ARCore's camera images; gaze plus pinch | Our LiteRT GPU pipeline on our Camera2 bridge (the 0.5× ultra-wide since 9 Dec) in 3DoF; ARCore's images in 6DoF (`HandCamera`). Input is the hand cursor (founder, 8 Dec), not gaze |
| Passthrough | Yes | Kept: the "Your room" toggle. Flat (one camera) |
| Surfaces, floor, boundary warning (`RoomBoundary`, `SurfaceMesh`, `PlaneCollider`) | Yes | Kept, unused (nothing runs in 6DoF) |
| Anchored objects (`AnchorPlacer`, `PlacedObject`, `PlacementSurface`) | Yes | Deleted in M1 |
| iOS LiDAR teaches hand size (`DepthSampler`) | Yes | Kept |
| Apps: 360 Video, Air Paint, Orb Rush, Portal, Cube Sandbox | Yes | 360 Video became Cinema. The other four were deleted in M1 (rule 5, `7379da0`); recoverable from `09340d6` |
| Material 3 UI, checkerboard lobby, gear button | Yes | Replaced by the BB kit and the penthouse Home (founder decisions; they stay) |

So the different control and visuals are ours by decision and stay. What is missing is the capability: 6DoF in use, the XR
features, and the apps.

**R13. 6DoF, XR and the CardboardXR apps, rebuilt as Bombay Blues**
- **R13.1 6DoF spike on the G57, first** (about a day; it gates the rest of R13):
  - ARCore tracking inside the viewer, lit room and dim room: tracking rate, time lost, drift over 10 minutes; find why
    the first build got 0 Hz.
  - Can the hands keep the 0.5× ultra-wide while ARCore holds the main camera (Android concurrent cameras, ARCore Shared
    Camera)? If not, hands in 6DoF use ARCore's image of about 69° × 54°.
  - Frame rate and heat with ARCore, both hands and Home for 20 minutes (gate: a steady 60 fps). Home already falls to
    45 fps when hot in 3DoF.
  - Hand updates a second in 6DoF (R2 gate: 25 or more).
  - If it passes: **6DoF becomes the default wherever it tracks, Home included**, with 3DoF as the automatic fallback
    (rule 6). The 8 Dec "Home in 3DoF" decision changes in the decision log and design.md first (rule 4). If it fails,
    6DoF stays per experience and the numbers go to the founder.
- **R13.2 6DoF by default** (after the spike): lean and move in Home and every experience; automatic 3DoF fallback with a
  toast in the dark or when tracking is lost, and back by itself; recenter keeps working; a seated or standing choice; the
  boundary warning (a grid on real surfaces within reach) whenever you may step.
- **R13.3 XR foundation**: a room scan in our look (floor and tables, skippable, once a session); surfaces as colliders;
  anchored objects that stay where you put them (`AnchorPlacer`, `PlacedObject`, `PlacementSurface` recovered and
  converted to BB); passthrough "Your room" with hands grabbing on real tables; LiDAR on iPhone Pro. All through AR
  Foundation, so ARCore and ARKit share it (rule 2).
- **R13.4 The CardboardXR apps, rebuilt as ours**: recovered from `09340d6`, then given our names, Codex art, sound, hand
  cursor, `BBGrabbable` and BB kit. Never the old demo look ("ship the product, not the base"). design.md gets each one
  first; VR rooms are rich in every direction (design.md 3.2a); their EditMode tests come along.
  - **Air Paint (hand sketch)**: pinch to paint strokes in the air, in your room or in a VR room; colours, brushes (Ink,
    Tube, Glow), size, undo; the palette in the other hand.
  - **Cube Sandbox (interactive objects)**: place objects on real tables and the floor; grab, throw and stack them, with
    physics on real surfaces, on our R8 engine.
  - **Orb Rush (hand rhythm game)**: orbs fly to rings and you hit them with either hand; best score; haptics on hits.
  - **Portal** (R6.2): a doorway on your floor into Marine Drive; step through it.
- Order: R13.1, then R13.3, then the apps (Air Paint and Cube Sandbox first: they show hands and the room best), then
  R13.2 if the spike passed.

**Findings (10 Dec from code; the G57 test on 11 Dec below):**
- **Why 6DoF failed in the first build.** The first build's logs are gone (the phone keeps its last two sessions, both
  3DoF runs of 9 Dec). The test phone is a **moto g57 power** (Android 17), which is **not on Google's certified ARCore
  list** (it jumps from g56 5G to g62 5G), yet Google Play Services for AR 1.57 is installed and ARCore starts: "Your
  room" showed the camera image, which comes through ARCore. So ARCore runs and then tracks badly. Likely causes, to
  tell apart in the test:
  1. No certification, so Google has no calibration for this phone's camera and motion sensors. If this is it, code
     can't fix it, and 6DoF is reliable only on certified phones.
  2. Light: the 9 Dec sessions ran around 1 am, and ARCore needs a lit room with texture.
  3. CPU: in that first build the hand models ran on the CPU at 100–120 ms an update, which can starve ARCore's
     tracking. Hands now run on the GPU.
  4. **A bug found in our code** (later builds only): when 6DoF starts, `BBCamera.close()` posts the hand camera's
     close to its own thread and returns at once, and `ArPoseSource` enables the AR session in the same frame, so ARCore
     can try to open the camera before ours lets go. The fix: wait for the camera to close (or for ARCore's camera
     frames) before counting 6DoF as started.
- **Why "Your room" shows only the camera.** As built: passthrough hides the whole penthouse (everything under
  `VirtualEnvironment`) and shows the camera image in both eyes. Nothing virtual is made for the room: every experience
  asks for 3DoF, so opening one switches the camera off, and the room content (anchored objects, Portal, Balloon Pop in
  your room) was deleted or never built. The launcher is built outside the hidden root and should stay, but that isn't
  confirmed on the phone: switching to 6DoF moves the view onto ARCore's frame of reference, so if ARCore isn't tracking,
  or its forward differs from Home's, the launcher can end up to the side or behind. "Your room" needs: the launcher and
  dock kept in front, ARCore's forward aligned to Home's, and something virtual in the room (R13.3, R13.4).
- **The test that settles it:** open "Your room" with the phone held in a lit room, read the `[AR]`, `[Pose]` and
  `[Hands]` lines from the session log, and screenshot both eyes. (`--ei arView 1` no longer works in our fork: Home's
  3DoF requirement switches 6DoF straight back off. Fix or delete it, rule 5.)

**G57 test (11 Dec, about 11:28, daytime lit room, phone held by hand without a headset, today's build of
`lane/a-cursor-lessons`; 172 EditMode tests pass):**
- **ARCore tracks on the G57.** "Tracking" 1.3 s after "Your room" opened; 6DoF fixes at 21–27 Hz (ARCore poses 23–30
  Hz), matching our prediction within 1–20 mm rms. Two position jumps (32 cm and 12 cm) in the first 30 s while moving,
  each re-anchored; the floor found after 22 s. ARCore has no profile for this phone ("Found nothing for mumba_gp/mumba")
  and borrows another (`xnXIXH:16`), and it works with it. Our gyro heading drifted against ARCore's: the heading
  correction reached −29° in a minute, which ARCore fixes. 56–60 fps at 60 Hz, CPU 1.7–2.3 cores (ARCore's tracking
  about 0.25), thermal status 1–2 over 2 minutes.
- **So the first build's 0 Hz was not the phone itself.** Left: the dark (those sessions ran around 1 am) and the CPU
  (hands then ran on the CPU at 100–120 ms an update). To confirm: the same test in a dim room, and 20 minutes with
  hands in view.
- **Hands stop in 6DoF.** In the first 5 s of "Your room" hands got 0.6 images a second, and 79 AR images were thrown
  away because no ARCore pose matched their time stamp (`HandCamera.TryTake` → `TryFindPose`); after that no image
  reached the hand models for 90 s. The status line only prints when an image got through, so it went quiet instead of
  saying so. Hand cursor and gestures don't work in XR at all. Founder rule (11 Dec, design.md 6): hands work in every
  mode, VR and XR.
- **"Your room" traps you.** The penthouse is hidden; the camera image is a flat 67° × 41° picture with a grey border
  inside the 80° view; the dock follows you, but the launcher wasn't in front (it stays where Home's forward was). With
  no hands, the only way out was to find the "Your room" tile by head-aim: the founder needed an app restart. The dock's
  Home button reopens the launcher but doesn't leave "Your room". This breaks the Home invariant (24d: Home one
  deliberate action away, no screen traps the user).
- **Floor height went wrong after a re-anchor:** 1.44 m below the eyes at first, then 0.5–0.6 m ("kept from an earlier
  check").
- **Not seen in this run:** the `BBCamera.close()` race (the AR camera image came 0.8 s after the switch). The bug
  stays on the list: it isn't safe, only lucky.

**Shortcuts and downsides, said now:**
- ARCore and the hand camera both need the rear cameras. If the G57 can't run both at once, 6DoF means hands on the
  narrower main camera (about 69° × 54° instead of 96° × 80°), so hands leave the view more often (in CardboardXR's tests
  4 of 8 cube drags lost the hand at the image's edge).
- More CPU and heat: ARCore's tracking and surface finding on top of the hand models, while the 60 fps gate is already
  missed when hot.
- ARCore needs light and texture: in a dark room or facing a plain wall it falls back to 3DoF. Surfaces can take ARCore
  minutes to find.
- Passthrough is one flat image (one camera): no depth, so judging a hand against a real table is hard. Objects glow
  when a pinch would grab them.
- On Android a hand's distance is estimated from the palm's apparent size (no depth sensor), so 3D grabbing is less exact
  than on an iPhone Pro.
- Phones without Google Play Services for AR stay in 3DoF, with a guided install (rule 6).
- Still not room-scale: Portal and Cube Sandbox need a step or two, with the boundary warning.

## Revision 4 (8 Dec night, founder): adds to Revision 3, overrides where they differ
Founder, verbatim intent: "i dont have any issue with 3rd party libraries - it should be free thats all"; "build marketplace -
not all apps have to built on the device - they can be downloaded as required"; "build multiplayer capability - we would be
hosting multi player apps - VRverse, Multiplayer games and apps". This overrides "Not in v1: online multiplayer and the
marketplace" below.
**R11. Marketplace** (marketplace session, own branch): signed packs (RSA-3072/SHA-256, AssetBundles) downloaded on demand;
a store in Home (browse, size shown before download, update, remove); first packs Calm, then Space.
**R12. Multiplayer** (multiplayer session, own branch): rooms, presence, voice, shared objects; then VRverse (a shared social
space) and hosted multiplayer games and apps. Any library used must be free.

## Revision 3 (8 Dec evening, founder): adds to Revision 2, overrides where they differ
Founder, verbatim intent: "interaction of objects with hands has to be very strong ... 2 hands ... increase gestures ...
element touch (holding screen) and even game interaction (props like sword gun etc) should be reactive ... build an engine";
"multi tasking - multi screen view and single focus mode (larger size, at least 1.5x of multi) - each screen should have
their own setting menu (volume, close, minimise - grab and throw to end session)"; "wow factors strengthened as much as possible".

**R8. BB Interaction engine (ours, on XR Hands joints from HandTracker)**
- Two hands tracked at once, measured on the G57 (gate: both hands >= 20 updates/s, one hand >= 25).
- Gesture recogniser for both hands: pinch, pinch-hold, pinch-drag, two-hand pinch (scale/rotate a screen), grab (fist),
  release with velocity (throw), point, palm-up menu, palm-hold recenter, thumbs-up, swipe.
- Direct touch: a fingertip poking a near screen presses it; grabbing a screen's bar holds it to move.
- Props: anything grabbable (BBGrabbable) follows the hand with smoothing and keeps velocity on release; held props
  (sword, blaster) align to the hand's grip and fire or swing from gestures (trigger = index curl/pinch). Haptic and
  sound on every contact.
**R9. Multitasking windows**
- Several screens at once (Cinema, Phone apps, a game's panel, Memories), each a BBWindow at a world spot.
- Each window has its own bar under it: grab handle, volume, minimise (to the dock), focus, close.
- Focus mode: one window 1.6x larger, centred, the others dim and step back; tap focus again to return.
- Grab the bar and throw the window away to end that session (with a short undo toast).
**R10. Wow**: tile hover parallax and glow, room build-in, rain sound, hands that glow on pinch, spatial sounds.


## Revision 2 (8 Dec, founder feedback on the first M1 build): this section overrides the rest

**What the first build proved (G57 logs, 35-minute session):**
- Hands were seen, but the hand model updates only **8–10 times a second**: each update takes 100–120 ms on the CPU, and camera images are already 114–138 ms old when they arrive. So the cursor lags about a quarter-second behind the hand. That is "hand controls not working". Our gate is ≤100 ms.
- ARCore 6DoF was **not tracking for most of the session** (0 Hz, 100 poses rejected), yet it still held the camera and CPU.
- **Palm-hold recenter fired twice by accident** while you were just using the hand. Each one swung Home to a new place, which adds to "I lose where I was".
- Putting the phone on the table and picking it up again leaves Home wherever "forward" was before.

**R1. Position that holds ("where was I")**
- The app detects the phone **off your head**: still for 1.5 s, lying flat (more than 60° from upright), or the app paused. It then dims and freezes the scene.
- When you pick it up and hold it upright again, it shows "Welcome back", fades through black and turns Home to face you (yaw only, about 1 s). This works like Quest's recenter when you put the headset back on.
- Your place inside Home (open page, window positions, the experience you're in) is saved and restored, including after the app is killed.
- Palm-hold recenter becomes deliberate: a 2 s hold with a filling ring, cancelled if the hand moves or the cursor is over a window. Recenter also works through voice ("recenter") and the palm menu.
- **Home runs in 3DoF** (rotation only, gyro). 6DoF ARCore turns on only for experiences that need walking or room surfaces. Home doesn't need position, and ARCore was eating the hands' camera and CPU budget.

**R2. Hand control that works (gate: ≥25 updates/s, ≤100 ms hand-to-cursor, >95% of 40 targets hit)**
- Spike on the G57 first, measuring three options with the same test:
  - (a) the current model on the GPU (Unity Inference GPU backend);
  - (b) Google **MediaPipe Hand Landmarker** native (Apache-2.0, GPU delegate, Android AAR; it also exists for iOS);
  - (c) (b) with the camera at 30 fps 640×480.
  The fastest option that passes the gate ships, behind an `IHandTracker` interface (rule 2).
- Hands are drawn as soft outline hands with a ray and a pinch ring, as in the Quest reference image.

**R3. Voice: wake word plus 100% of features by voice (pulled from M3 into M1)**
- On-device, built on **sherpa-onnx** (Apache-2.0, Unity/C# bindings, Android and iOS):
  - an open-vocabulary keyword spotter for the wake word (no training needed);
  - a small streaming speech recogniser for commands;
  - a grammar mapped to actions.
  The model download size is stated before downloading.
- **"100% by voice" is enforced in code.** Every action the UI can do is registered once in a `BBCommands` registry with its voice phrases. Buttons, the dock, the palm menu and voice all call the registry. A build test fails if any action has no phrase. Examples:
  - "go home", "open library", "open phone apps", "recenter";
  - "start recording", "stop recording";
  - "louder", "brightness up", "turn hands off", "peek";
  - "open balloon pop", "select", "back", "scroll down", "what can I say".
- Voice orb, live captions, a one-line result, and a mic indicator whenever the mic is listening.

**R4. Record my screen (new, M1)**
- A flat recording of what you see, saved to the phone's Gallery (Movies/Bombay Blues) through MediaStore. Android 10+ needs no storage permission for this.
- **Spectator camera:** one mono view following your head, with light or medium smoothing. Smoothing replaces "stabilization", so there is no cropping and no black bars.
- **Settings:**
  - 16:9 (1920×1080) or 9:16 (1080×1920);
  - 30 or 60 fps;
  - 14–20 Mbps H.264 (HEVC where the phone supports it);
  - mic commentary on/off;
  - app sound always recorded.
- **No time limit.** Recording stops only when storage drops below 1 GB, with a warning first; files roll over every 30 minutes so a crash never loses everything.
- **Controls:** a record button on the dock and in quick settings, voice "start recording", and a red dot plus timer while recording.
- **Built as:** our own Java encoder in `bbbridge` (MediaCodec input surface + MediaMuxer), fed from a Unity RenderTexture, behind `IPlatform.Recorder`. On iOS this becomes AVAssetWriter. The paid NatCorder isn't used.

**R5. Home that looks like a product, not a demo**
- **Environment:** an environment you are inside, the Vision Pro way:
  - a high-resolution 360° backdrop (one cubemap, cheap on the GPU);
  - real near objects for depth (floor, terrace railing, plants, lights);
  - an environment picker.
  The signature environment is **"Marine Drive at night"** (Queen's Necklace, sea, city lights), custom-made. 3–4 more environments come from CC0 sources (Poly Haven) to start.
- **Launcher, per the Instinct brief:**
  - one large curved panel, 60° wide at 1.5 m and 12° below eye level;
  - a left icon rail: Home, Library, Phone apps, Explore, Settings;
  - a hero banner for the featured experience, with custom art;
  - rails of tiles with real artwork;
  - a right column: Now playing, Recent, Phone apps;
  - the environment dimmed 35–50% behind the panel;
  - the dock below, with status and the record button.
  This replaces the two small windows, which looked empty.
- **Anti-slop rules written into design.md first (rule 4):**
  - no sparkle/AI star;
  - no default blue accent: Bombay Blues gets its own accent and palette;
  - no generic gradients or glassmorphism-for-its-own-sake;
  - our own display typeface for headings;
  - every icon and illustration custom-made to one brief, never stock or default.
  VR comfort conventions stay where they serve comfort: dark panels, rounded targets, minimum target size.

**R6. AR/XR: use the camera**
- **"Your room" Home:** passthrough Home, with windows floating in your real room (like visionOS's living-room Home). It is a choice in the environment picker.
- **AR experiences:**
  - Balloon Pop in your room;
  - pin the cinema screen to your wall;
  - **Portal**: a doorway on your floor into Marine Drive. CardboardXR's Portal demo is recoverable from git (deleted in this M1), converted to our look.
- **Peek** (see your room) stays in quick settings, and gets a voice command.

**R7. Inputs from the documents**
- **Codex OTT research:** it agrees with our decision. Netflix and JioHotstar have no route; Prime is unverified; SonyLIV and ZEE5 are "prototype only, legal confirmation needed". YouTube works best as the real YouTube app in the phone-apps window, not as a browser (no-browsers rule).
  New fact: Android does support protected video as a VR texture (EGL protected content), but only in a player we own. That is a route for licensed content later, not for Netflix.
- **Instinct design brief:** its visual and spatial numbers are adopted (distances, angles, type sizes, states, comfort rules). It was written for a different product ("Surf's Up", wake word "Hey Surf", mascot, ocean default) and assumes no hand tracking, no passthrough, its own browser and PC casting. Those parts conflict with our founder decisions and are **not** adopted.

**Revised M1 build order**
1. Hands spike (R2).
2. 3DoF Home + off-head/welcome-back (R1).
3. Design rules update (R5 anti-slop) plus the custom art brief.
4. New launcher + environment (R5).
5. Voice registry + wake word (R3).
6. Recorder (R4).
7. "Your room" Home + Portal (R6).
8. Phone-apps window: Accessibility overlay (decided 8 Dec): one switch for See + Touch; Unity drawn inside the overlay (spike), fallback the probe's native stereo view. Android only; iOS gets the context window.
9. Onboarding, recovery screens and settings, as listed below.

## Context
The last build was CardboardXR's demo app with a new skin. It had no Bombay Blues splash, icon, onboarding, custom UI, navigation or controls, and a Unity splash at launch. Its panels follow the head, so "forward" never stays put. The founder asked for the plan to be built properly. They also asked for everything to be listed up front, so they never have to name features or fixes one at a time.

This file is that list. It merges:
- the approved v1 plan (`docs/v1-plan.md`: positioning, supported devices, scope A–E, money, global readiness);
- the founder's 7-point vision;
- every founder rule from this session;
- the design system (`docs/design.md`, `design/tokens.json`);
- the reuse map (`docs/reuse-map.md`);
- every open issue found on the G57.

**Engine change since the plan was approved:** the founder pointed to CardboardXR (Unity 6000.6.8f1, Apache-2.0). It is now the base, in place of Google Filament. It gives us stereo and lens distortion, viewer QR, 3DoF/6DoF fusion, camera hand tracking (pinch and palm), a gaze pointer, a scene/experience loader, a thermal log and 120 Hz requests. **Everything the user sees is ours.** CardboardXR's toolbar, gear button, library, lobby flow, demos and Material look are removed from the user-facing app; CardboardXR stays underneath only.

**Rule for every build handed to the founder:**
- It looks and flows like Bombay Blues: our brand, UI kit, flows and sounds.
- It lists what isn't done yet and the downsides.
- It is committed and pushed to `docket-one/bombay-blues`.
- Screenshots go in `reports/screens/`.

---

## Founder core rules (8 Dec 2026): they override everything below
1. **User experience is everything.** No shortcut that makes the experience worse.
2. **Built so iOS is a smooth port.** Every phone-specific capability sits behind one C# interface, `IPlatform`, with:
   - an Android adapter: Java plugin in `android/bbbridge/`;
   - an iOS adapter: Swift plugin in `ios/bbbridge/`, filled when the Mac and iPhone arrive.
   No Android call lives outside `BombayBlues/Platform/Android`. Shared Unity covers stereo, UI, hands, content and ARCore/ARKit through AR Foundation. Every milestone checks the Unity **iOS Xcode export** from Windows. This needs Unity's "iOS Build Support" module, and its download size will be stated before asking.
3. **Open source wherever work is heavy or hard** (`docs/reuse-map.md`). Each library is wrapped behind our own interface, put in our folders, and has its licence recorded.
4. **design.md is law.** No deviation. A rule changes in the doc first.
5. **Stable builds only on git.** Every fix is carried into every later build. Root-cause fixes, not workaround fallbacks. **Unused code is deleted, and new code replaces old code for the same job.** So CardboardXR's user-facing UI code is removed and replaced by our `BB` kit:
   - `LobbyFlow`, `AppLibrary`, the toolbar parts of `SettingsSummoner`, `SettingsPanelHub`, the gear button;
   - the `M3*` components, with the premium changes ported into `BB*`;
   - the Material fonts and Roboto.
   CardboardXR demos that aren't in our plan (Cube Sandbox, Air Paint, Orb Rush, Portal) are deleted. The 360 Video demo's player code is converted into our Cinema and Teleport.
6. **Fallbacks for services that can fail or bottleneck**, so the user is never stuck:
   - **Netflix/OTT (DRM black screen):** detect it and offer the chosen fallback (decision below).
   - **Hands** in low light or out of view: switch to head-aim plus tap/headset button with a toast, and switch back when the hand returns.
   - **6DoF** when ARCore or ARKit isn't tracking: 3DoF automatically, then back.
   - **Accessibility service off:** the phone-apps window works view-only, with a guide to turn control on.
   - **Screen-share consent declined:** explain, retry, or stay in our apps.
   - **Network or cloud down:** bundled content, cached Remote Config, queued analytics, cached purchases.
   - **Thermal:** governor steps before the OS throttles, then a calm cool-down card.
   - **ARCore / Google Play Services for AR missing:** guided install through Play.
   - **Camera permission denied:** a recovery screen with the reason and an "Open settings" button.

## Evaluation of "Bombay Blues: Android + iOS Product Blueprint" (founder-supplied .docx)
**Adopted. Each improves the experience and fits our rules:**
- ~~Gaze targets, hands confirm.~~ **Overridden by the founder (8 Dec):** "instead of navigation of menu by moving my head – I will always prefer to open camera and control by hand (hand becomes a cursor)". The **hand cursor is primary**. Head-aim is only the automatic fallback when the hand is out of camera view (see Controls).
- **Permissions just in time.** Each is asked when its feature is first used, not front-loaded in onboarding. This replaces plan item 10.
- **The hands tutorial branches by capability:**
  - hands good: look → pinch → drag → palm;
  - hands marginal: also teach tap;
  - no hands: tap/headset button;
  - dwell, if the accessibility option is on.
- **Recovery screens as real states** (in M1):
  - camera denied, AR unavailable, tracking lost, hand not seen;
  - QR failed;
  - hot device, critical heat, low battery;
  - audio interrupted, app resumed after a switch;
  - invalid content, download failed, offline, unsupported device.
- **Home invariant:** Home and Recenter are always one deliberate action away, and no screen traps the user.
- **Full state model for every control:** resting → targeted → primed → pressed → active → success/error → disabled.
- **Right window becomes a "context window":** Now Playing, active download, experience detail, or Phone apps where the platform allows it. On iOS there is no fake Phone apps tile ("parity of intent").
- **Token groups extended:** depth, interaction (target angle, dwell, pinch debounce, palm-hold time, drag threshold, lost-hand timeout) and comfort (vignette, motion limits, fade rules).
- **Hidden Diagnostics in Settings:** frame time, refresh rate, camera rate, tracking, hand rate, thermal state, late frames, device-check result, viewer profile. This replaces my "testing menu".
- **Acceptance gates for every build:**
  - stable frame rate of at least 60 fps on the target, with no oscillating;
  - no visible hitch on Home;
  - input acknowledged on the next frame;
  - branded visual in under 1 s, usable in under 3 s;
  - recenter in under 1.5 s;
  - tracking-loss message in under 500 ms;
  - a 20-minute session without problems;
  - a 100% crash-free scripted run;
  - over 95% of intended selections succeed;
  - onboarding completable with no help.
- **A smaller, polished first content slice:** Balloon Pop, Cinema (local and 3D side-by-side), Teleport (one polished destination), Penalty Shootout, and Rain Room. **The roller coaster moves later, behind a comfort gate,** because it is the fastest way to make a new user sick. Cricket, board games, rhythm and memories stay in the plan, after.
- **Lightweight product documents in `docs/`:**
  - screen inventory, navigation map, platform parity matrix;
  - interaction spec, permissions matrix;
  - known-limitations ledger, decision log;
  - golden screenshots per build in `reports/screens/`.
- **Launch calendar facts to act on now:**
  - New Google Play personal accounts need a **closed test with 12 testers for 14 days** before production, so start that clock early.
  - TestFlight is used for iPhone beta later.

**Founder decisions (8 Dec):**
- **Netflix/OTT:** no one-eye cinema or picture-in-picture. They are compromises: one eye only, and no lens correction, because DRM pixels can't be warped. Both violate rule 1. When the app detects a DRM black screen it shows a clean "This app blocks VR. Watch it on your phone" hand-off, which opens the app on the phone. Unprotected apps (YouTube, etc.) play in VR through the phone-apps window. OTT inside VR stays an **open problem** in the known-limitations ledger, solvable only through partnerships, which are excluded now.
- **Netflix/OTT, update (8 Dec):** lens-bending DRM video is impossible, because Android gives us a black frame. The founder asked to **test a one-eye mode first**: the real Netflix app in Android split-screen on one half of the screen, under one lens. This is the first M1 task, done before the shell, about 30 minutes on the G57:
  - Does Netflix play in split-screen?
  - Which half can it take in landscape?
  - How does it look through the lens (bend, colour fringes)?
  - Do its controls work with the Touch switch?
  Screenshots and photos through the lens go to `reports/screens/ott-one-eye/`. The founder then decides between hand-off only and an opt-in "Phone screen mode (one eye)". Until then the plan ships the hand-off.
- **Refresh rate:** hands and 6DoF stay always on at a steady 60 Hz with a low-latency head pose. Whenever the camera isn't in use (hands off, or an experience that needs no camera), the display goes back to 120 Hz automatically.
- **iOS:** add the iOS Xcode export check to every build. The download size of Unity iOS Build Support is stated before downloading.

**Corrected or conflicting, so the founder decides (questions asked):**
- **"Exclude Phone apps from core"** → founder decided: **M1 ships "See" plus an optional "Touch" switch.**
  - Everyone can watch apps in VR; that needs only Android's share prompt.
  - A guided one-time Accessibility switch (deep link, about 20 s) adds pinch to tap and scroll.
  - Without it, the window is view-only, with a "Turn on Touch" guide.
  - iOS shows the context window instead.
- **"OTT excluded from v1"** → founder decided: a clean hand-off, no compromised VR (see above).
- **"iOS first-class from M1"** → corrected. There is no Mac, iPhone or Apple account yet ("will get both later"). Rule 2 plus an iOS export check on every build is what's possible now.
- **Not in the blueprint but critical:** Android holds 60 Hz whenever the camera runs (CardboardXR `KNOWN_ISSUES.md`; also measured on our G57) → founder decided: 60 Hz with the camera on, 120 Hz with it off.

---

## Complete inventory: everything v1 contains, by milestone
Each milestone ends with an APK on the G57, screenshots, a measured frame rate and heat, and a commit. Milestones go in order; M1 is the next build you get.

### M1 — Bombay Blues shell (the app itself; the next build shared)
**Brand and start**
1. App renamed **Bombay Blues**, app id `com.bombayblues.vr`, version 0.1.0.
2. Unity splash removed (allowed on Unity 6 Personal).
3. App icon (adaptive Android icon): a vector logo, rendered to PNG at build time.
4. Android system splash: the icon on Bombay Night navy.
5. In-app **3D logo intro**: the logo forms from rising bubbles, with the `go` sound, about 2 s.
6. Brand assets kept as source: `design/brand/logo.svg`, `icon.svg`.

**First-run onboarding, on the phone (flat screen, before the phone goes in the headset)**

7. Welcome screen.
8. Language: auto-detected from the phone. EN ships in M1; the others come with M7.
9. Age check by country plus terms and privacy acceptance.
10. Permission education, not a list of prompts. Each permission is requested **just in time**, when its feature is first used, with our reason card first:
    - camera, at the hands step;
    - microphone, when voice ships;
    - screen share, the first time Phone apps is used;
    - Accessibility "Touch", from the phone-apps window.
    Every "no" leads to a recovery screen with "Open settings".
10b. **Device check** (about 10 s, on the flat screen): gyro, refresh rate, ARCore/ARKit support, camera rate, thermal state. The result is shown as "Ready for VR" or an honest reason.
11. Headset step: scan the viewer QR (reuses `ViewerSetupController` / `ViewerQrScanner`), pick from a list, or "no headset". "No headset" goes to Magic Window (M6).
12. "Slot your phone" animation, then the app switches to stereo.
13. A step indicator ("Step 2 of 5"), with progress saved so onboarding resumes where it stopped.

**First-run onboarding, in the headset (choreographed: the wow moment)**

14. **3-2-1 "look straight ahead" countdown.** It sets the **zero frame**: forward for everything. Each number plays `tick`, then "Go" plays `go`.
15. **World build-in:** Bombay Night grows from the floor outward over 1.6 s (a reveal parameter in the sky shader).
16. Interaction tutorial, **branched by what the phone can do**:
    - **Hands good:** raise your hand, and the cursor appears → point it at the glowing orb → pinch → pinch-drag it → palm-up menu → palm hold to recenter. It also teaches the "hand zone": a soft glow shows where the camera sees your hand.
    - **Hands marginal:** the same, and the head-aim fallback with tap is taught too.
    - **No usable hands:** look → tap the screen or headset button.
    - **Dwell on:** the dwell tutorial.
    Each step shows its success with sparks and the `success` sound.
17. Balloon-pop reward game (the tutorial game in the launch bundle), then Home.

**Every launch after first run:** logo intro, then countdown, then Home. No other screens.

**Home (world-locked at the zero frame; nothing follows the head except the dock and toasts, and only lazily)**

18. The Bombay Night environment, retuned: natural stars, a subtle floor, a pool of light where you stand, city lights.
19. Ambient sound: a quiet night-city bed with distant traffic and wind. Synthesised or CC0 (Kenney / freesound CC0), credits in `assets/CREDITS.md`.
20. **Left window: "Bombay Blues"**, our menu, which needs no screen share. Pages:
    - **Library:** the launch-bundle tiles, playable or "Coming in update" (honest).
    - **Explore:** featured and festival placeholders; real content in M6.
    - **Settings.**
21. **Right window: "Phone apps", live in M1 (the founder's headline feature: native phone apps mirrored into VR).**
    - **Installed-app grid:** real icons and names, read from Android, searchable, with recent apps first.
    - **Opening an app:** pick it, and Android's one-app share consent appears once per session (it can't be skipped without developer mode; our guide sits beside it the first time). The app then launches and runs **live in the right window** through a native Android plugin (`android/bbbridge/`, Java) built from the probe's `Probe`, `ProjectionService`, `VrA11yService` and `MirrorView`. The plugin does single-app MediaProjection, with frames going into a Unity texture (SurfaceTexture → external OES texture).
    - **See (everyone):** watch any app that allows sharing.
    - **Touch (optional, founder decision):** a one-time Accessibility switch, opened through a deep link with our guide (about 20 s). With it, a pinch on the panel = tap, pinch-drag = scroll, and palm menu → back/home inside the app. The Play declaration text is drafted. Without it, the panel is view-only and shows a "Turn on Touch" card. Switching apps works from the grid.
    - **Our service never acts on its own.** Every action comes from a user's pinch, as Play policy requires; nothing auto-clicks system dialogs.
    - **Hands while an app is in front:** hands keep working through the camera foreground service (proven on the G57 on day 1).
    - **Apps that block capture** (Netflix, Prime, Hotstar, banking): the panel goes black. The app detects this and shows a clean "This app blocks VR. Watch it on your phone" hand-off. There is no one-eye cinema and no picture-in-picture (founder rule 1).
    - **iOS:** this window is the context window (Now Playing, download, detail). No fake Phone apps tile.
    - **Not possible:** whole-phone-screen mirroring. It captures itself in an endless loop without developer mode (tested).
22. **Dock pill:** Home · Library · Explore · Phone apps · Quick settings · clock · battery · Wi-Fi · heat indicator.
23. **Windows:**
    - grab bar to move (gaze plus pinch-hold to drag);
    - resize corner;
    - recenter puts them back.
    Curved panels come in M2.
24. **Toasts** in the toast lane with the `bubble` sound: heat, battery, "hand not seen" hints.
24b. **Recovery screens as real states**, each with a reason and a way forward:
    - camera denied, AR unavailable, tracking lost (message within 500 ms), hand not seen;
    - QR failed;
    - hot device, critical heat, low battery;
    - audio interrupted (calls), resumed after an app switch;
    - invalid content, download failed, offline, unsupported device;
    - screen-share declined, Touch switch off, DRM black.
24c. **Every control has the full state model:** resting → targeted → primed → pressed → active → success/error → disabled.
24d. **Home invariant:** Home and Recenter are always one deliberate action away, and no screen traps the user. Safety messages and toasts may follow the head; Home content never does.

**Controls (M1 part)**

25. **Your hand is the cursor (founder decision, 8 Dec).** Raise your hand in front of you and a cursor appears on the windows. Move your hand to move it; pinch to click; pinch and hold to drag or scroll. The camera is always on for this (60 Hz, already decided). It is built on CardboardXR's existing hand ray (`HandRayView`, `HandInteractorRig`, `NearFarInteractor`, which today only grab), turned into our UI pointer (`BBHandCursor`), which feeds the same `GazeCanvas` click path so every control works with it. To make it feel good, not just work:
    - **Steady ray:** cast from a virtual shoulder point through the pinch point (between thumb and index), not the fingertip. The pinch point moves least when you pinch.
    - **No jitter:** a One Euro filter (open-source algorithm, BSD) smooths the cursor when the hand is slow and stays sharp when it moves fast.
    - **No "pinch drift":** at the moment a pinch starts, the cursor locks to where it was a few frames earlier, so the click lands where you aimed.
    - **Easy hits:** sticky targets (the cursor gently snaps to the nearest button within 2°) and the 56 dp minimum target size.
    - **Less arm fatigue:** a relative gain, so a small hand movement covers a whole window and the arm can rest at chest height. The cursor stays where it was when the hand drops, and Home sits slightly below eye level.
    - **Less lag:** run the hand camera at 60 fps where the phone supports it (else 30), with short motion prediction. Measured motion-to-cursor latency is a gate (target ≤ 100 ms on the G57).
    - **Visible states:** the cursor shows hover (grows), pinch (fills accent), drag (ring) and "hand nearly out of view" (fades at the camera edge). Every control shows resting → targeted → pressed.
26. **Automatic fallback when the hand isn't seen** (rule 6): after 0.5 s with no hand (out of the camera's 68° × 42° view, dark room, covered camera), the hand cursor fades and the head-aim reticle takes over, with a toast "Hand not seen: look and tap". When the hand returns, the cursor comes back by itself. Screen tap and the headset button always act as a click.
27. Gaze-dwell (1 s ring): an accessibility option in settings, off by default.
28. **Palm-up pinch:** the menu (Home, Recenter, Quick settings). Replaces CardboardXR's gear toolbar.
29. **Palm hold for 1 s:** recenter, which re-runs a 1 s countdown and resets the zero frame.
30. Back:
    - in an experience, palm menu → Home;
    - on the home pages, a "back" chevron in the window header.

**Quick settings (overlay at 1.25 m)**

31. Brightness, volume, recenter.
32. Toggles: hands, gaze-dwell, UI sounds.
33. Comfort vignette.
34. **Peek:** the camera passthrough "see your room" wow feature, reusing CardboardXR's passthrough.
35. Battery and heat readout.
36. The screenshot and record buttons appear in M6.

**Settings pages**

37. Headset and lens (re-scan QR).
38. Display (brightness, larger text 1.0 / 1.15 / 1.3, reduce motion).
39. Controls (dwell on/off, handedness).
40. Sound (UI sounds, ambient).
41. Language and region.
42. Privacy (consent toggles; the delete-my-data stub becomes real in M7).
43. Parental controls and guest mode (UI in M1, enforcement in M7).
44. Battery and heat.
45. Help.
46. About, with licences (the Apache NOTICE for CardboardXR, OFL for Inter and Noto).
47. **Hidden Diagnostics page** (Settings → About, tap seven times). It is not Android's Developer options, and users never need it. It shows:
    - frame time, refresh rate, camera rate;
    - tracking state, hand-model rate, thermal state, late frames;
    - device-check result, viewer profile;
    - session log export.
    CardboardXR's demos are deleted, not hidden (rule 5).

**Every user gets these by default (no Android developer mode, no settings to change):**
- The VR effect: two-eye view, lens correction, headset QR.
- Hand control: pinch to select, palm menu, palm-hold recenter.
- 6DoF head tracking, switched on automatically wherever ARCore tracks, falling back to 3DoF by itself in low light.

The only needs are an uncovered rear camera and some light. USB debugging is only how test builds get onto the G57 from the PC; users install from the Play Store.

**Custom UI kit: `BB*` components, ours, on uGUI and TextMeshPro, all values from tokens**
48. Components:
    - `BBWindow`: glass, rim and header bar;
    - `BBButton`: filled, glass and text variants;
    - `BBTile`: app tile with icon art, title and badge;
    - `BBDock`;
    - `BBToggle`, `BBSlider`, `BBList` rows;
    - `BBToast`, `BBModal` with scrim;
    - `BBStepper` and the onboarding card;
    - `BBCountdown`;
    - `BBReticle` (dwell ring, press ripple).
49. Motion per design.md 7: springs, origin-aware opens, tile-to-window expand, and scene transitions through black with head tracking kept.
50. Sound per design.md 9.
51. Reduce motion and larger text.
52. Right-to-left-ready layout. Arabic itself comes with M7.
53. `design/tokens.json` is copied into Unity Resources and read at runtime by `BBTheme`, so there is one source of values.

**Fixes found on the G57 (in M1)**

54. The world-locked home fixes "position never sustains". 3DoF yaw drift is held by CardboardXR's `YawAligner`/bias estimator, and the palm-hold recenter covers the rest.
55. The ~2.5 s first-frame hitch at launch is hidden behind the logo intro (loading is pre-warmed there).
56. **Camera means 60 Hz on Android** (Android policy; CardboardXR documents it on Pixel and we measured it on the G57). Founder decision:
    - hands and 6DoF are always on, at a steady 60 fps, with a late-latched low-latency head pose and no oscillation;
    - when the camera is off (hands turned off, or an experience that needs no camera), the app asks for 120 Hz again automatically.
    - The camera's auto-exposure range is set to [30,30] so hands get steady frames.
57. Unity Personal licence terms checked (revenue cap) and written in `docs/`.
58. `SENTIS_ANALYTICS_ENABLED` checked; turned off if the app sends anything.
59. The unused Filament download (83 MB in `third_party/downloads/`) deleted.

### M2 — Full hands and window polish (the live phone-apps window moved into M1)
60. Phone-apps extras:
    - text input through the phone keyboard, mirrored;
    - landscape and portrait apps fitted;
    - audio from the shared app placed at its window.
64. Curved windows, two-hand resize, fist grab, thumbs-up, and a direct-touch mode for windows within arm's reach. The hand cursor itself is in M1.
65. Glowing hand outline with fingertip glow, pinch sparks and a pinch ripple.

### M3 — Voice
66. Wake word plus 10 commands, on-device:
    - home, back, recenter, louder, quieter, pause, play, open \<app\>, screenshot, help;
    - built on sherpa-onnx-unity (Apache) and openWakeWord (Apache).
67. A voice orb with live words, and a "try: …" hint when a command isn't understood.
68. False-trigger test over 1 hour of movie audio.
69. Hindi, Spanish, PT-BR, Indonesian and Arabic models in M7.

### M4 — Launch bundle, part 1 (a polished, comfortable first slice; blueprint adopted)
70. **Cinema:**
    - from UniVRMedia (MIT), plus the player code from CardboardXR's 360 Video demo, converted;
    - plays gallery and downloaded videos, including 3D side-by-side;
    - lights-out and floor-glow wow effects.
71. **Teleport:** one polished 360 destination first (CC-licensed, Poly Haven / Wikimedia), with EN narration; more destinations follow.
72. **Penalty Shootout:** from Unity-Football-Freekick (MIT), aim by head, kick by pinch, Kenney CC0 stadium.
73. **Rain room:** relax and breathing (atmospheric).
74. Balloon pop (from M1) polished as a standalone game.

### M5 — Launch bundle, part 2, plus environments
75. **Super Over:** cricket, from mobile-cricket (MIT).
76. **Ludo, Chess (UnityChess, MIT) and Carrom:** pass-and-play; Ludo and Carrom are built by us.
77. **Rhythm slicer:** from rhythm-game-utilities (MIT), with CC0 or our own tracks.
78. **Memories wall:** gallery photos with on-device depth (Depth Anything V2 Small, MIT, via Unity Inference).
79. **Roller coaster over the city:** from VosterCoaster (MIT), placed **behind a comfort gate** (a "comfort: intense" label, seated, vignette, speed choice). It is not a first-session experience.
80. Four more home environments:
    - Northern-lights cabin;
    - Tropical beach;
    - Space station;
    - Zen garden.
81. Two premium packs:
    - Monsoon/Storm environment;
    - Night stadium.

### M6 — Capture, Magic Window, Explore, virality
82. Screenshot plus a 30 s clip:
    - flat "spectator" view;
    - microphone audio;
    - watermark;
    - shared through the Android share sheet.
83. **Magic Window:** the full app without a headset (move the phone to look around).
84. **Explore:**
    - featured;
    - festival drops by region (Diwali, Holi, Eid, Lunar New Year, Christmas, Carnival, Halloween skies);
    - daily Teleport.
85. Reaction clips, challenge deep links with install credit, referral (invite 3 → a premium environment), and guest/party mode.

### M7 — Services, compliance, global
86. Firebase:
    - analytics, gated by consent;
    - Crashlytics;
    - Remote Config with the certified phone list and feature switches;
    - Cloud Storage and CDN for drops;
    - Firestore for leaderboards, challenges, referrals and the waitlist;
    - Cloud Messaging;
    - Cloud Functions.
87. Play Billing for the packs, Play Install Referrer, Play Asset Delivery, and App Links on our domain.
88. **Device self-check** (10 s) and certified-list match. Unsupported phones get "not supported yet" and the waitlist. Install blocking through the manifest and the Play device catalog.
89. **Performance governor:** full frame rate for 45 minutes; the thermal brake is for emergencies only.
90. Localisation:
    - EN, HI, ES, PT-BR, ID and AR (right-to-left);
    - Noto fonts;
    - voice models;
    - store listing.
91. Privacy and kids:
    - age gate by country (GDPR, UK Children's Code, COPPA, DPDP, LGPD);
    - parental controls enforced;
    - delete-my-data;
    - privacy policy and terms pages.
92. Codex:
    - store graphics per language;
    - onboarding illustrations;
    - icon set (`docs/codex-prompts/`, after `codex:setup`).

### M8 — Closed beta, then Play Store
93. A device-lab run on certified phones (45 minutes at full frame rate, hands bright and dim, each language).
94. The Play pre-launch report.
95. A beta with 10–20 people in 2–3 countries.
96. Wave-1 launch.

### Not in v1 (unchanged from the plan, founder's later vision)
- Room-scale walking. Head-position 6DoF stays where ARCore tracks well, with 3DoF as the fallback.
- Online multiplayer and the marketplace or "multiverse".
- The design engine / vibe building with a cloud AI agent.
- Subscription (v1.2), ads, ring and gamepad input, iOS (later, ~90% parity), and an own-brand headset.

### Founder rules applied to every milestone
- No developer mode, Shizuku or helper app: "install and use".
- No browsers. No OEM or OTT partnerships. The core app is free.
- Full experience only on certified phones, with no degraded mode.
- Repos first, converted to our format, with licences recorded in `docs/reuse-map.md` and `THIRD_PARTY_NOTICES`.
- Ask before large downloads.
- State downsides before decisions and after every build.
- Commit and push every working step.
- The founder's personal details never go to outside services.
- Still open: **OTT/DRM black screens**. From M1 the app shows a clean "watch on phone" hand-off, with no compromised VR mode. No real fix exists without partnerships.
- Play Store timeline: if the Play Console account is a new personal account, production needs a **closed test with 12 testers for 14 days**. That test starts as soon as M1 is stable, not at M8.

---

## M1 architecture (what gets written now)
- **New assembly `BombayBlues`** at `unity/Assets/BombayBlues/`, with folders:
  - `Scripts/Shell`, `Scripts/UI` (the `BB` kit), `Scripts/Onboarding`, `Scripts/Home`, `Scripts/Input`;
  - `Scripts/Platform` (the `IPlatform` interface, plus `Android/` and `iOS/` adapters);
  - `Art`, `Audio`, `Resources`.
  It references the CardboardXR engine assemblies (Stereo, Tracking, Hands, Interaction) and reuses:
  - `CoreServices` (Head, Fusion, Gaze, PinchInput, HandTracker, Demos, Passthrough);
  - `HeadPoseFusion.Recenter()` and `SetMode`;
  - `GazeCanvas` and `GazePointer` for clicks;
  - `PalmGesture` for the palm menu and palm hold;
  - `ViewerSetupController` / `ViewerQrScanner` for QR;
  - `DemoManager.Enter/ExitToLobby`, which becomes our experience loader;
  - `DisplayRefreshRate` (re-requests 120 Hz whenever the camera stops);
  - the `StereoRig` pause used by the QR flow, for the flat phone screens.
- **`IPlatform`** (rule 2) covers:
  - installed apps, the app-share session, Touch (accessibility) state and injection;
  - DRM-black detection, thermal state, battery, Wi-Fi, brightness, volume;
  - share sheet, open-settings deep links, haptics, audio interruptions.
  There is an Android Java plugin in `android/bbbridge/`, built into an AAR and copied to `unity/Assets/Plugins/Android/`. The iOS stub returns "unsupported" honestly; Swift comes with the Mac.
- **Ported, then the old code deleted (rule 5):**
  - The `M3*` UI and my premium edits move into the `BB` kit (`BBTheme`, `BBShapes`, `BBRim`, `BBSound`, `BBEase`, `BBFade`, `BBStateLayer`, …). `M3*`, `LobbyFlow`, `AppLibrary`, `AppTileGaze`, `LobbyHint`, `SettingsPanelHub` and the gear toolbar parts of `SettingsSummoner` are removed. CardboardXR code that still needs a panel uses `BB`.
  - The Cube Sandbox, Air Paint, Orb Rush and Portal demos are deleted, with their editor setup in `DemoScenes`. The 360 Video player is kept and converted for Cinema/Teleport in M4.
  - The probe's Java logic moves into `android/bbbridge/`. The probe app stays as a reference in `prototypes/android-probe/` until M1 passes, then it is removed.
- **`BBShell`**: one state machine:
  - Boot → LogoIntro → DeviceCheck → PhoneOnboarding → Countdown → HeadsetOnboarding → Home ↔ Experience;
  - plus Recovery states (24b) and Safety overlays;
  - first-run and resume state are kept in PlayerPrefs.
- **`StereoBuilder.BuildCoreScene`** (`unity/Assets/Editor/ProjectBootstrap/StereoBuilder.cs`):
  - builds our shell objects (`BBShell`, Home, Dock, Toasts, Recovery, Diagnostics);
  - no CardboardXR user UI;
  - the lobby becomes our Home scene (Bombay Night): passthrough off, with 6DoF if ARCore is tracking, else 3DoF.
- **Tokens extended** (`design/tokens.json`, `docs/design.md` updated first, rule 4) with:
  - depth planes (home, modal, toast, dock, safety);
  - interaction (target angle, sticky radius 2°, cursor gain, One Euro filter values, pinch-lock frames, dwell 1 s, pinch debounce, palm hold 1 s, drag threshold, lost-hand timeout 0.5 s);
  - design.md section 6 (input) is rewritten first: hand cursor primary, head-aim fallback (rule 4).
  - comfort (vignette, motion limits, fade rules).
- **iOS check:** after the Android build, the script runs a Unity iOS export (Xcode project) from Windows and fails the build if it breaks.
- **Branding step `BBBranding.Ensure()`** (editor), called from `BuildScenes()`:
  - sets productName, companyName and the app id;
  - turns the splash off;
  - renders the SVG icon to adaptive icon layers using Unity's vector graphics module.
- **`DemoCatalog`** becomes our experience catalog (`BBCatalog`):
  - Balloon Pop is playable in M1;
  - the M4 slice shows as "Coming in the next update", with a one-line description, never a fake launch.
- **Build script** `unity/Tools/build_android_windows.sh`:
  - PKG becomes `com.bombayblues.vr`;
  - the activity and log paths are updated;
  - the APK is named `BombayBlues.apk`;
  - builds the `bbbridge` AAR first;
  - runs the iOS export check;
  - captures the golden screenshots.
- **Docs written with M1** (in `docs/`):
  - `v1-plan.md`, updated for Unity/CardboardXR and this milestone list;
  - `screen-inventory.md`, `navigation-map.md`, `parity-matrix.md`;
  - `interaction-spec.md`, `permissions-matrix.md`;
  - `known-limitations.md` (OTT/DRM, 60 Hz with camera, share prompt every session);
  - `decision-log.md`.

## Verification (each milestone; M1 in full)
- Fresh install on the G57 (uninstall first), then run through:
  1. the app icon and name in the launcher;
  2. the Android splash, with no Unity splash;
  3. the logo intro and sound;
  4. phone onboarding: every step, back, and resume after killing the app mid-way;
  5. QR scan;
  6. the countdown sets forward; the home stays world-locked after 2 minutes of looking around;
  7. palm-hold recenter;
  8. the hands tutorial, the balloon pop, then Home;
  9. the dock, every page and every quick setting;
  10. a toast with the bubble sound;
  11. opening and leaving an experience through the fade.
- Screenshots of every screen into `reports/screens/m1/`, via adb `screencap`.
- Logs: `[Frames]` fps, late percentage and hitches; `dumpsys thermalservice` over 15 minutes; display refresh votes (for the 60 Hz camera cap).
- Second launch skips onboarding and goes logo → countdown → Home.
- Reduce motion and larger text checked.
- **Phone apps:**
  - share YouTube: plays live in the right window;
  - Touch off: view-only card;
  - Touch on: pinch taps, pinch-drag scrolls;
  - Netflix: black detected, then the clean hand-off;
  - hands still work while YouTube is in front.
- **Fallbacks forced:**
  - cover the camera: tap mode, with a toast;
  - dim room: 3DoF, with a toast;
  - deny the camera: recovery screen;
  - airplane mode: offline state;
  - decline the share: explanation and retry.
- **Hand cursor:**
  - hit 40 targets by hand only: over 95% success;
  - measured hand-to-cursor latency ≤ 100 ms (high-speed phone video of hand and screen);
  - no cursor jump when pinching;
  - drop the hand out of view: head-aim takes over in 0.5 s with a toast, and the cursor comes back on return;
  - a 10-minute Home session without arm strain (hand resting at chest height).
- **Refresh:** 60 Hz with the camera on; 120 Hz when hands are turned off (display votes logged).
- **Acceptance gates (blueprint):**
  - steady at least 60 fps;
  - no Home hitch;
  - branded visual in under 1 s;
  - recenter in under 1.5 s;
  - tracking-loss message in under 500 ms;
  - a 20-minute session;
  - over 95% of selections succeed in a 40-target scripted test;
  - crash-free scripted run.
- iOS Xcode export succeeds.
- Report to the founder: what's in, what's still missing for later milestones, downsides, numbers. Commit and push.
