# Bombay Blues development tracker

## Current milestone · 18 December 2026

The master product directive supersedes the legacy catalog below. Only the current table describes delivery status. The earlier [device report](device-qa-2026-12-17.md) records a different APK. Its 36-minute stationary run had no camera inference and cannot qualify this build. See [reference comparisons](phone-vr-benchmarks.md), [Android setup](android-device-test.md) and [third-party notices](../unity/THIRD_PARTY_NOTICES.md).

| Scope | Status | Evidence and next verification |
| --- | --- | --- |
| Android distribution | DEVICE TESTED | The 199,135,005 byte QA player contains only Core and Home. The phone installed Beach and Mirror and loaded both with the QA origin disconnected. Seven products use eight signed-index objects (133,975,712 bytes). Installed SHA-256 matched bc20847fdb886ea372a48e4279a1d844b27eec8267118edcba8ae42a67ed8f24. See [delivery design and reproduction](modular-delivery.md). Production hosting, account entitlements, cloud saves, dynamic new routes, previews in the UI, and iOS content distribution are open. |
| Universal input | EDITOR TESTED | Shared gaze dwell and gamepad selection, switching, cancellation and progress. Need live controller, hand occlusion, remapping, lighting and headset acceptance tests. |
| ScreenSnap | PARTIAL DEVICE TEST | Centre camera with 1280 × 720 JPEG and H.264 video with Android AAC playback capture and optional microphone, capture policy and automatic Android Files storage with verified cleanup of encoder output. EditMode checks cover the single-view Cinema mask, future routes, palm alignment and recording cadence. A 30-second Moto recording spanned Beach, Home, Cinema and Home in a single file. A 30 s Android test verified both generated inputs in the saved AAC mix. Native iOS bridge uncompiled on Windows. 30, 60 and 120 second files decoded at their requested durations. Earlier duration trials used silent video. Live audio signals were logged. Verify the new approval and timing flows with a wearer. |
| Recovery and player selection | EDITOR TESTED | Merged upstream 7871418. DemoScenes and DemoLogTagTests restrict the player to Cinema, three Escapes, Calm and hand onboarding. Lantern, Lantern Range, Skyline Pop, tabletop Drone Solo and other studies are internal. Do not use the old 20-entry screenshots or demo indexes for this build. |
| QA and shared runtime | DEVICE TESTED ON PRIOR APK | Removed vrprobe, vr and vr.qa on the Moto G57 Power, confirmed zero installations and installed the fresh QA APK. Only Bombay Blues QA remains in Apps → Games. Cold launch and reopening from Recents reached the expected Unity activity. 228/228 EditMode checks passed with zero skips. Four offline package verification tests passed. Hands, controller dropout, tracking loss and sustained performance still need testing. |
| Asset import | EDITOR TESTED | AssetReview found zero warnings and errors in both scenes. Home has 18 Poly Haven IDs and the original Sea Salt dining set, 99 renderers and 206,300 triangles. Cinema has 10 generated renderers and 57,892 triangles. Counts describe source geometry. |
| Penthouse Home | IN DEVELOPMENT | Reviewed six Editor directions and observed stereo Home on the phone. Added the dining area and textile UVs. Check dark furniture, dimmable lamps, movable curtains, outlook switching and persistence in the headset. Daylight, navigation, personal photos and social features remain open. |
| 11 Cinema | IN DEVELOPMENT | HallSpec places a flat 20.70 × 11.64 m screen above 234 seats in nine raked rows. The lower edge is 2.15 m above the viewer floor. Front, middle and back selection persists. Editor decoded frame 160 at 1920 × 1080. Observed stereo trailer playback on Android across launches. Verify elevation, shadow detail, sound, permission recovery, subtitles, resume and comfort in-headset. |
| Cinema screen | DEVICE CHART TESTED | Dark room lighting, flat and enlarged curved screens, separate 360 mode. Four mesh aspect-ratio tests passed. Mirror offers Flat and Curve in setup. The synthetic blackout check showed the notice and cleared it on picture recovery. Live playback on the curved option still needs a mounted test. |
| 12 Mirror | LIVE CINEMA DEVICE TESTED | My Phone keeps the source in front. Live Cinema uses the installed hall, a flat video screen and rotational tracking. After correcting the inverted mount axes, the user confirmed upright orientation, correct head tracking and continuous playback on the Moto. See [device results](platform-acceptance.md#mirror). Controller routing and latency remain open. MirrorSession and tools/relay. Independent loopback processes verified host control and guest rejection. Two phones, accounts, invitations, consented device streaming and production voice remain open. No public relay. |
| 13 Immersive | IN DEVELOPMENT | ImmersiveDepth, BBDepth, BBProjection and BBVisual from upstream. MiDaS weights verified by the pinned download script. JVM DepthFilterTest passed. Measure depth lag, edge stability and protected-content fallback on Android. |
| 15 Escapes | EDITOR TESTED | EscapeDemo and CalmWorld rendered. Check ambient audio, gaze selection and returning Home on device. |
| 01 Blackout | PLANNED | After Home and Cinema approval, build and time the apartment-to-extraction mission. |
| 03 Night Circuit | PLANNED | One cockpit circuit with suspension, grip, opponents and lap validation. |
| 04 Dead Frequency | PLANNED | One complete metro opening with sound, stealth and electrical puzzles. |
| 06 Drone Racer | IN DEVELOPMENT | Supplied project and engineering preview retained as references. The earlier miniature time trial does not qualify. Integrate the streamed course and actual flight physics after the first five flagships. |
| 09 Clubhouse and 16 Space Museum | IN DEVELOPMENT | Internal studies only. Replace menu-led games and exhibits with physical interactions before catalog review. |
| 02 Abyss, 05 Orbital, 07 The Ruins, 08 Dead Signal, 10 Wildwater | PLANNED | No approved playable missions. Follow the flagship order first. |
| 14 Explore, 17 VRverse, 18 Spatial Studio, 19 Memories, 20 Immersive Music | PLANNED | No approved standalone experiences. Shared media or panorama support does not qualify an application. |

The earlier pre-store 18 December APK was 286,454,626 bytes. Installed SHA-256 matched `43c1689e6d96dd57b0576bb9c282b8fc0b99f4456f8411441ae21bebd961cf69` using `python -B unity/Tools/verify_qa.py --only`. Local evidence is in `../fresh-proof`. Launch took 935 ms in one run. Short frame samples of roughly 55–60 fps do not establish sustained performance.

See the [platform acceptance log](platform-acceptance.md) for failed trials and open tests. The modular runtime passed 234/234 Unity EditMode tests and three local publisher tests. Verify with `python -B tools/store/verify_export.py`. Run the local catalogue while installing via USB. Do not interpret prior device playback or thermal results as certification of the modular player.

### Reproduction

Use Unity 6000.6.8f1 with Android modules. Run `ProjectBootstrap.AllAppsGallery.Run` with graphics enabled in batch mode to rebuild and audit the selected scenes. Output is in `../revised` relative to repository root. Editor views use a stationary camera and muted listener. A UnityEditor.Search.SearchDatabase indexing exception appeared during the review, independently of the six captures. Investigate before relying on unattended editor indexing.

Run `.\unity\Tools\test_android.cmd` for the gated Android build. The QA application ID is `com.bombayblues.vr.qa`. Run `python -B unity/Tools/tour_android.py ../tour-NEW` with an unlocked phone and a fresh directory. The tour fixes the view for repeatable shots, plays only the bundled movie and switches scenes. Use `.\unity\Tools\open_qa.cmd` for live tracking. Run `python -B unity/Tools/monitor_android.py ../thermal-NEW --seconds 1200` with the tested scene in the foreground. Check gaps, actual use and thermal samples before interpreting frame intervals. No commercial release approval.

## Historical records

The remainder describes prior builds, lane assignments and past plans. Legacy checkmarks and percentages are historical.

The source is the approved plan, which includes the founder's Revisions 2 to 6, the core rules and the decisions log. Where they differ, the newest revision wins: Revision 6 over 5, 5 over 4, 4 over 3, 3 over 2, and 2 over the original plan.

**The milestone is five flagships, not twenty apps** (Revision 6, 17 Dec). In order: the luxury penthouse Home (R14.1); Cinema with shared watch parties (R14.2); BLACKOUT, one complete tactical mission (R14.3); NIGHT CIRCUIT, one complete playable circuit (R14.4); DEAD FREQUENCY, one complete survival horror chapter (R14.5). The Immersive 2D-to-3D engine is built alongside the platform and shared by Cinema and every catalogue game (R14.6). The ten-game catalogue, the removed experiences and the quality gate are in `docs/build-plan.md` Revision 6; the status of the five is in the Revision 6 table below.


**Status key**
- ✅ Done and running on the G57.
- 🟡 Partly done (what is missing is written beside it).
- 🔨 Being built now.
- ⬜ Not started.

**Android QA, 17 Dec 2026** · Local branch lane/qa-device at GitHub base de5904d. See the [20-experience matrix and device findings](device-qa-2026-12-17.md). The corrected baseline passed 172 EditMode tests. The integrated candidate passed 223/223 after the Calm lifecycle test called the callback directly. All eleven offline gameplay fixtures and both loopback transport suites passed. No release sign-off.

**17 Dec 2026 · Phone VR** — 🟡 [Reference comparisons and device checks](phone-vr-benchmarks.md). Shared release motion, tracking recovery, Lantern Range paper rendering, sight feedback, pooled bolts and Android frame pacing added. Unity import, on-device controls, stereo and a 20-minute thermal test remain open.

**17 Dec 2026 · Android Cinema** — [Immersive](immersive.md) added for 2D video, a picked photo and experimental app sharing. Core model and filter checked off-device. Unity build, phone performance and headset acceptance pending.

**Prior update:** 11 Dec 2026, midday (launcher resized to the old probe's sizes, missing Cinema/Arcade/Escape tiles fixed: R5.2). Earlier on 11 Dec: G57 test (ARCore tracks, hands stop in 6DoF, "Your room" traps you); founder rule: hands in every mode. Before that: 9 Dec, 2 am, lane A handover.

> **Overall: about 38% of M1, the shell.** **Of the five flagships: the penthouse Home is built and runs (frame rate when hot is still open), Cinema is partly built, and BLACKOUT, NIGHT CIRCUIT and DEAD FREQUENCY are not started.** The new look, two-hand tracking, the hand cursor, Cinema, two arcade experiences (both removed from the catalogue by Revision 6), the penthouse Home furnished in every direction, and the interaction engine (gestures, grab, throw, haptics) run on the phone. Multitasking, voice, the recorder, onboarding and the phone-apps window are not built yet.
>
> **On git (`main`):** the furnished Home and the interaction engine (`70c2286`). 171 EditMode tests pass. **Open:** Home drops from 60 to 45 fps once the phone runs hot.
>
> **On branch `lane/a-cursor-lessons` (pushed 9 Dec, not on `main` yet):** the 0.5× ultra-wide hand camera, faster hand re-finding, HDR off, Lantern Range, the new cursor ray and the hand lessons. See the lane A handover below.

### Lane A handover (9 Dec, 2 am): where the next account picks up
Branch `lane/a-cursor-lessons`, one commit on top of `main` holding two kinds of work:
1. **In the verified phone build** (171/171 EditMode tests, APK built and ran on the G57 with no exceptions):
   - hands use the 0.5× ultra-wide (camera 2, 96°), opened by id with fallback to the main camera (`BBCamera.java`);
   - weak hand readings are ridden through, and a lost hand is searched for on every image for 1 s (`HandTracker`);
   - eye cameras' HDR off (`StereoRig`);
   - `BBHandCursor.TryGetAim`;
   - **Lantern Range** (`LanternRange.cs`, `LanternRangeSetup.cs`). In the catalog, not yet played on the phone.
2. **Not compiled yet** (written after that build; open Unity or run the tests first):
   - **New cursor ray** (founder, 9 Dec: "its not predictable or linear for me to control - not sure what orientation of hand it works with"). Cause: the ray went from a guessed shoulder through the 3D pinch point, and with one camera the hand's distance is guessed from the palm's apparent size, so turning the hand swung the cursor. Now: from the camera (`TrackedHand.CameraPosition`) through the palm centre (`HandGeometry.PalmCentre`), lifted 15° (design.md 6 "Ray", tokens `rayLiftDeg` 15, shoulder tokens removed). `HandCursorTests` rewritten. A `[Cursor]` line every 10 s logs how often the hand pointed, handovers to the head, and still-hand shake.
   - **Hand lessons** (design.md 8, step 9): `HandLessons.cs` (9 lessons, live detection, Skip/Leave), `BBGhostHand.cs` (the hand model posed in code: finger curls, thumb by CCD toward its target), `HandLessonsSetup.cs` (starlit beach, orb, drop ring), `BBHandEvents.cs` (palm shown / menu opened / recentred, raised by `BBPalmMenu`), and a Quick settings button "Show me the gestures" (`BBQuickSettings`, `BBShell`: hot file).
   - `BBSparks` (shared sparks, moved out of `LanternRange`).
   - `GhostHandShots.cs`: run `-executeMethod ProjectBootstrap.GhostHandShots.Render` and look at `reports/screens/lessons/` to check the ghost's finger curl direction, thumb and turns **before** a phone build. If a finger curls backwards, the palm-side sign in `BBGhostHand.Prepare` is the place.
3. **Next steps, in order:** run the tests (fix compile errors); render the ghost shots and fix poses; build to the G57 (`TESTS=1 bash Tools/build_android_windows.sh`); ask the founder to try the cursor, then Quick settings → "Show me the gestures", then Lantern Range; read `[Cursor]`, `[Lessons]` and `[Hands]` lines; then a PR to `main`.
4. **Still open in lane A:** Home at 45 fps when hot (HDR off was not enough: thermal status 3 still gives 45 fps; next try `renderScale` 0.85 or cutting Home's triangles); the 40-target and latency gates; direct touch (R8.3), which also unlocks the "point" lesson; two-hand scale/rotate; pinch ring (R8.5); sword; Codex tile art for Lantern Range.
5. **Waiting on the founder:** merging lane B (`worktree-packs`, now 52b8c98 with Calm's visuals, 187 tests); the two hosting decisions in `docs/marketplace/cloud-plan.md` section 0; Calm's garden art (Codex deck, or a Poly Haven download). When lane B is merged, set `CalmWorld.ReduceMotion` from the Reduce motion setting.
6. **Asked of lane A by lane C (multiplayer, 9 Dec):**
   - Build an APK from branch `multiplayer` (or from `main` once it's merged), with a launcher entry for `Assets/BombayBlues/Scenes/Multiplayer/TestRoom.unity` (hands on, 6DoF off, passthrough off).
   - Test it on **two phones on the same Wi-Fi**: phone A taps "Host here", phone B taps "Find a host". Each sees the other's head and hands, and either can throw the ball or block on the table. This needs a second phone; only the G57 is here.
   - **With one phone:** the PC plays the second player. On the G57 open the test room and tap "Host here"; build the desktop client (`-executeMethod BombayBlues.Multiplayer.Editor.MultiplayerBuild.BuildWindowsTestClient`); on the same Wi-Fi run `BombayBluesTestRoom.exe -bbfind -bbbot -bbname Bot -bbshot bot-view.png` (under `Builds/Multiplayer/`). The phone should show the bot's head and waving hands; once the bot sees the phone's hands it saves `bot-view.png` and quits. Throw the ball on the phone first and the picture should show it moved. This checks one direction only; the two-phone test is still needed before merging.
   - Add a public `BBGrabber.Drop(BBGrabbable)`, so a lost grab race drops only that object.
   - Server and desktop-bot build commands are in `docs/multiplayer/design.md` on that branch.

---

## Team board

**19 December 2026 · Two-founder work split.** [Copy the co-founder prompt and see the ten milestones](codex-prompts/cofounder.md). Current priority is universal controls. The 9 December handover above is historical. The co-founder owns the practice experience in G, including `HandLessons.cs` from the earlier A handover. The integration owner handles shared input, shell changes, Android packaging and phone verification. Coordinate changes in those files before editing.

How to join (details in `CLAUDE.md`):
1. Pull `main` and read this file, `docs/build-plan.md` and `docs/design.md`.
2. Take an **open** lane: write your name and branch in its row, commit only that change to `main` and push it straight away.
3. Work on your branch (`lane/<letter>-<short-name>`), and update your lane's rows below after every step.
4. Finished work goes to `main` through a pull request when it is stable (tests pass, it runs on a phone without exceptions). The founder approves every merge.

| Lane | Scope (rows below) | Owner | Branch | Status | Notes |
|---|---|---|---|---|---|
| A | Interaction engine (R8), Home look and speed (R5.1a), hand camera and hand gates (R2), Cinema, hand lessons | Account 1, **handing over 9 Dec** | `lane/a-cursor-lessons` | 🔨 | Read the lane A handover above. Hot files touched on the branch: `BBShell.cs` (Quick settings → lessons; 11 Dec: launcher tiles built after the catalog). Lantern Range, which this lane built, is removed from the catalogue by Revision 6. |
| B | Marketplace: packs, store, Calm and Space packs (R11) | Account 1, marketplace session | `worktree-packs` | 🔨 | Pack system, Calm (logic and visuals), cloud scripts and store screen ready on worktree-packs (52b8c98; 187 EditMode tests). Not built as an APK. Waiting for the founder's OK to merge, then a phone check. |
| C | Multiplayer: rooms, presence, voice, VRverse (R12) | Account 1, multiplayer session | `multiplayer` | 🟡 | Rooms, presence, head and hands sync, shared grab-and-throw objects, LAN host and test room on `multiplayer` (3dc0b33, on 70c2286); 215 EditMode tests pass. Not on a phone yet (needs main's APK build and a launcher entry). Not built: voice, encryption, sign-in, hosting |
| D | Multitasking windows: bars, focus mode, throw to close (R9.1–R9.4), Home "Windows" (shell 23) | **open** | | ⬜ | New code in `BombayBlues/Scripts/Windows/`; touches BBShell (hot file) |
| E | Voice (R3: "Hey Bombay", `BBCommands` registry) and off-head / "Welcome back" / saved place (R1.1–R1.4) | **open** | | ⬜ | sherpa-onnx (Apache-2.0); ask before downloading the models |
| F | Screen recorder (R4) and the Phone apps window with the DRM hand-off (shell 21, R7) | **open** | | ⬜ | Mostly Java in `BBBridge.androidlib` behind `IPlatform` |
| G | Controls onboarding, gesture practice and recovery (first milestone) | Co-founder | `lane/g-controls-onboarding` | Assigned | Start with the [practice and recovery brief](codex-prompts/cofounder.md). Use real interaction events. Coordinate integration with QA. |
| QA | Platform integration, shared input and navigation, Android builds and release checks | Founder + Codex | `lane/qa-device` | In progress | Owns shared input and shell. Verify G on the reference phone before merge. |
| H | Content: Memories, environment picker (R5.4), AR experiences in your room (R6.2: wall cinema) | **open** | | ⬜ | Rooms must be rich in every direction (design.md 3.2a). Portal moved to lane I. Balloon Pop is removed and Penalty Shootout is held by Revision 6 (neither is in the ten-game catalogue), so neither is scheduled here |
| I | 6DoF, XR foundation and the CardboardXR apps: Air Paint, Cube Sandbox, Orb Rush, Portal (R13) | **open** | | ⬜ | Spike R13.1 on the G57 first. Touches `HeadPoseFusion` and lane A's hand camera (`HandCamera`, `BBCamera.java`): agree with lane A first. `StereoBuilder.cs` is a hot file |

---

## Founder core rules (apply to every item)
1. User experience is everything: no shortcuts that make it worse.
2. Built so an iOS port is smooth: every phone capability sits behind an interface, with an Android adapter.
3. Open source wherever the work is heavy, converted to our structure, with its licence recorded.
4. `design.md` is law: a rule changes in the doc first.
5. Stable builds only on git. Fixes carry forward, and unused code is deleted.
6. Fallbacks for services that can become a bottleneck.

**Standing decisions**
- Install and use: no developer mode, Shizuku or helper apps.
- No browsers.
- No OEM or OTT partnerships.
- Free core app.
- Wake word "Hey Bombay".
- Home runs in 3DoF.
- Codex makes all artwork.
- Android first; iOS minimum version 16.

---

## Revision 6: five flagships, and the catalogue cut (17 Dec, newest)
Founder, 17 Dec: "Quality takes priority over catalogue size. Do not deliver twenty mediocre applications when five exceptional applications would make a stronger product." The catalogue is ten games and nothing else. Lantern, Lantern Range, Skyline Pop, balloon popping, elementary target shooting, children's arcade experiences and generic Unity demonstrations leave it, with their reusable engineering kept as components. The full text, the requirement list for DEAD FREQUENCY, the quality gate and the visual bar are in `docs/build-plan.md` Revision 6; the visual bar is a rule in `docs/design.md` 11.

| # | Item | Status |
|---|---|---|
| R14.1 | Luxury penthouse Home as the flagship: rich in every direction (design.md 3.2a), holding 60 fps when hot | 🟡 Built and on git (rows R5.1, R5.1a). 60 fps while cool, 45 fps after about 3 minutes hot. Next: `renderScale` 0.85 or fewer triangles |
| R14.2a | Cinema: curved Large or IMAX screen, your videos, 3D side-by-side, 180° and 360°, lights down | 🟡 In the app and running; not yet watched in the headset |
| R14.2b | Shared watch parties: one playhead, companions seated beside you, voice | ⬜ Needs R12 (rooms and presence: built, not on a phone) and voice, which is not built. Only the test room exists |
| R14.3 | BLACKOUT: one complete tactical mission | ⬜ Not started |
| R14.4 | NIGHT CIRCUIT: one complete playable circuit | ⬜ Not started |
| R14.5 | DEAD FREQUENCY: one complete survival horror chapter, to the requirement list in build-plan.md Revision 6 | ⬜ Not started. Co-op and proximity voice need R12 and voice |
| R14.6 | The Immersive 2D-to-3D engine, shared by Cinema and the catalogue | 🟡 The toggle is in Android Cinema (docs/immersive.md); the Unity build and the phone check are pending |
| R14.7 | The catalogue cut in the code: Lantern Range and Skyline Pop leave the catalog, the launcher, the scenes and the build, and their components stay | ⬜ Documentation only so far. The entries are `unity/Assets/_Project/Demos/DemoCatalog.asset` lines 36 and 50, with their `DemoSetup` files under `unity/Assets/Editor/ProjectBootstrap/Experiences/` |
| R14.8 | Quality gate on each flagship: the completeness list, the visual bar (design.md 11), 60 fps on the G57 with the camera on, and the 20-minute thermal run | ⬜ Nothing has been through it yet |

**Removed by Revision 6: archived, not dropped by accident.**

| Removed experience | Where it lives | What is kept underneath |
|---|---|---|
| Lantern (horror prototype) | `prototypes/archives/lantern.zip`, a separate project from Lantern Range (`prototypes/README.md`); never in the app | Nothing yet. DEAD FREQUENCY (R14.5) replaces it |
| Lantern Range (blaster target game, R8.4) | Catalog entry `lantern-range` (`DemoCatalog.asset` line 50), `LanternRange.cs`, `LanternRangeSetup.cs`, `Demos/LanternRange/` | The blaster prop, aim-follows-the-cursor, recoil, pooled bolts, the hit tests, `BBSparks`, the balloon shader |
| Skyline Pop (balloon popping) | Catalog entry `skyline-pop` (`DemoCatalog.asset` line 36), `SkylinePop.cs`, `SkylinePopSetup.cs`, `Demos/SkylinePop/` | The balloon shader, pooled targets, the Ready / Playing / Results card, combo and best score, the rooftop panorama and its ambience |
| Balloon pop in your room (R6.2) and the balloon reward in onboarding (M1 item 17) | Not built | The tutorial step keeps its place; the reward needs new content |
| Elementary target shooting | It is what Lantern Range was built on; no separate entry exists | The shot and hit code above |
| Generic Unity demonstration games | Air Paint, Cube Sandbox, Orb Rush and Portal were deleted in M1 (`09340d6`, rule 5) | Recoverable from `09340d6` if the founder wants them as tools (R13.4) |

**Open from Revision 6, for the founder**
- The onboarding reward game, now that the balloon pop has gone (M1 item 17).
- The Arcade page: it empties when the two entries go, and `BBShell.TopLevelTiles` hides a category with nothing in it, so the tile disappears by itself until a catalogue game exists.
- Which of M4's and M5's games, if any, fold into a catalogue game, and which are dropped.
- Whether R13.4's Air Paint, Cube Sandbox, Orb Rush and Portal are built as tools.
- DEAD FREQUENCY's co-op and proximity voice: wait on R12, or ship the chapter single-player first.

## Revision 5: 6DoF, XR and the CardboardXR apps (newest founder ask)
Founder, 10 Dec: "please check if this is integrated properly. It has a different mechanism of control and visuals from what we have built: 1. more accurate 6dof control - inertial slam over gyro 2. XR capability 3. multiple applications like games, hand sketch, interative cubes and all". The check: CardboardXR's 6DoF code is in our app but switched off in Home and every experience; its room features are half kept (passthrough, surfaces and boundary in, anchors deleted); four of its apps were deleted in M1. The comparison, the plan and the downsides are in `docs/build-plan.md`, Revision 5.

| # | Item | Status |
|---|---|---|
| R13.1 | 6DoF spike on the G57: ARCore tracking inside the viewer, hands' camera alongside ARCore, hand rate, steady 60 fps and heat for 20 minutes. Decides whether Home goes 6DoF | 🟡 Tested 11 Dec (lit room, phone in hand): **ARCore tracks on the G57**, 1.3 s to lock, 21–27 Hz fixes within 1–20 mm, 56–60 fps, 2 position jumps in the first 30 s. So the first build's failure was the dark or the CPU, not the phone. **Hands stop in 6DoF** (AR images dropped for want of a matching pose, then none at all). Still to do: a dim room, 20 minutes with hands, in a headset. Details: build-plan.md Revision 5 |
| R13.2 | 6DoF by default wherever it tracks (Home included if R13.1 passes), automatic 3DoF fallback with a toast, seated or standing, boundary warning | ⬜ The 6DoF code (`HeadPoseFusion`, `ArPoseSource`, accelerometer) is in the app, off in Home and all six experiences |
| R13.3 | XR foundation: room scan in our look, surfaces as colliders, anchored objects, passthrough with hands on real tables, LiDAR on iPhone Pro | 🟡 Passthrough, surfaces and the boundary code are in the app but unused; anchored objects were deleted in M1 (recover from `09340d6`) |
| R13.4a | Air Paint (hand sketch): paint in the air, colours, brushes, size, undo, in your room or a VR room | ⬜ Recoverable from `09340d6`, to rebuild in our look and input |
| R13.4b | Cube Sandbox (interactive objects): place, grab, throw and stack on real surfaces with physics, on the R8 engine | ⬜ Recoverable from `09340d6` |
| R13.4c | Orb Rush (hand rhythm game): hit orbs at their rings with either hand, best score, haptics | ⬜ Recoverable from `09340d6` |
| R13.4d | Portal (also R6.2): a doorway on your floor into Marine Drive | ⬜ Recoverable from `09340d6` |
| R13.5 | Hands in every mode, VR and XR (founder, 11 Dec; design.md 6): hand cursor and gestures at 25 updates a second or more in 3DoF, 6DoF, "Your room" and AR experiences; "Your room" left by one deliberate action (dock Home or palm menu) | ⬜ Today hands work in 3DoF only; in 6DoF they stop (R13.1) |

## Revision 4: marketplace and multiplayer
Founder, 8 Dec: "not all apps have to be built on the device: they can be downloaded as required" and "we would be hosting multiplayer apps: VRverse, multiplayer games and apps". This replaces the original plan's "not in v1: online multiplayer and the marketplace". Third-party libraries are fine as long as they are free.

| # | Item | Status |
|---|---|---|
| R11.1 | Pack system: apps and experiences download when you want them, signed and checked before they run | 🔨 Built in its own branch with 77 tests; waiting for your OK to merge |
| R11.2 | Store in Home: browse, download (size shown first), update, remove | 🟡 Store screen built and tested in its branch (browse, details, download with pause and resume, installed, offline states). Not on main or a phone yet; the launcher hook is lane A's. |
| R11.3 | First downloadable packs: Calm, then Space | 🟡 Calm engine done (logic and visuals, 51 tests); the first pack waits for garden art (a deck or ledge): Codex draws a teak deck and about 12 garden pieces (brief in docs/marketplace/calm.md 3), or a CC0 Poly Haven deck (a download, founder to OK). Space not started. |
| R12.1 | Multiplayer base: rooms, people's presence and voice, shared objects | 🟡 Rooms, presence, head and hands sync and shared objects built and tested on branch `multiplayer` (EditMode, two real UDP clients); not yet on a phone; voice not built (needs native echo cancelling) |
| R12.2 | VRverse: a shared social space | ⬜ Designed as a content pack for a space engine (docs/multiplayer/design.md 8); only the test room exists |
| R12.3 | Hosting multiplayer games and apps | ⬜ Costs and providers in docs/multiplayer/design.md 3; founder to pick provider and region; server build targets ready, not built |

## Revision 3: interaction, multitasking, wow

| # | Item | Status |
|---|---|---|
| R8.1 | Two hands tracked at once (gate: both hands at 20 or more updates a second, one hand at 25 or more) | 🟡 Both hands tracked and shown (a hand model per hand, hand-over between them). With no hand in view the finder now looks 6–7 times a second (was 2). The speed gate is not measured with hands in view yet. |
| R8.2 | Gestures for both hands: pinch, pinch-hold, pinch-drag, two-hand scale/rotate, grab (fist), throw, point, palm-up menu, palm-hold recenter, thumbs-up, swipe | 🔨 Grip, fist, point, thumbs-up, swipe and double pinch for both hands are now in the app; being checked on the G57. Pinch, pinch-drag and palm work. Two-hand scale/rotate is still to do. |
| R8.3 | Direct touch: a fingertip presses a near screen; grab a screen's bar to hold and move it | ⬜ |
| R8.4 | Props: `BBGrabbable` follows the hand and keeps its speed when let go; held sword or blaster; haptics and sound on every contact | 🔨 Grab (grip or pinch), hold, trigger and throw are in the app, with phone haptics. **Lantern Range** (blaster game, design.md 6) is on branch `lane/a-cursor-lessons` and in the phone build of 9 Dec, not yet played; its tile uses the Arcade art until Codex paints its own. The sword is still to do. **Lantern Range is removed from the catalogue by Revision 6**: the prop, blaster and hit machinery stay, the game does not. |
| R8.5 | Hands drawn like Meta's (soft outline, ray, pinch ring, glow on pinch) | 🟡 Both hands drawn, a thin ray to the cursor, the rim warms on pinch; the pinch ring is still to do |
| R8.6 | Two hands, one cursor, no conflict: the cursor follows the hand; the other hand shows a faint dot; a fresh pinch with the other hand takes the cursor | 🔨 Built and on the phone. The ray changed on 9 Dec (founder: not predictable, depends on how the hand is turned): now camera through the palm centre, so only where the hand is in the image moves it. On the branch, not compiled yet |
| R9.1 | Several windows at once: Cinema, Phone apps, a game panel, Memories | ⬜ |
| R9.2 | Each window has its own bar: grab, volume, minimise, focus, close | ⬜ |
| R9.3 | Focus mode: one window 1.6× larger, the others dim and step back | ⬜ |
| R9.4 | Grab a window and throw it to end that session, with an undo toast | ⬜ |
| R10 | Wow pass: tile hover parallax, room build-in, spatial sounds, glowing hands | 🟡 Hover glow, rain on the glass and room sounds are in |

## Revision 2: fixes from the first build

| # | Item | Status |
|---|---|---|
| R1.1 | Off-head detection (phone still, lying flat, or app paused), then dim and freeze | ⬜ |
| R1.2 | "Welcome back": fade and turn Home to face you | ⬜ |
| R1.3 | Your place is saved and restored, even after the app is killed | 🟡 `BBPlace` saves the forward direction; pages, windows and the current experience are not saved |
| R1.4 | Palm-hold recenter made deliberate: a 2 s hold with a filling ring | ⬜ |
| R1.5 | Home in 3DoF; ARCore only for experiences that need it | ✅ |
| R2 | Hand speed: the camera at 30 fps and the hand models on the GPU | ✅ The camera runs at 30 fps and the models run on the GPU on the phone |
| R2 gates | 25 or more updates a second, 100 ms or less from hand to cursor, over 95% of 40 targets hit | 🟡 25–27 updates a second measured with a hand in view (9 Dec). Founder, 9 Dec: "it recognises hand very late", "hand cursor is not proper". Logs showed the hand dropped in plain view every few seconds and took 0.3–0.8 s to be found again, flipping the cursor to head-aim. Fixed in the 9 Dec build (ride through weak readings, re-search on every image for 1 s after a loss); the founder hasn't tried it yet. Founder, 9 Dec, later: \"its not predictable or linear for me to control - not sure what orientation of hand it works with\": cause and fix in R8.6. Latency and the 40-target test still to measure |
| R2.1 | Hands through the 0.5× ultra-wide camera (founder, 9 Dec): about 96° × 80° instead of 69° × 54° | ✅ On the G57: the hands now use camera 2, the 1.64 mm ultra-wide (96° across, focal 287 px at 640×480), opened by id because the phone leaves it out of apps' camera list. Other phones: the widest rear lens, or the lowest zoom ratio; falls back to the main camera if refused. Downside: a hand appears smaller in the wider image, so very far hands (over about 0.6 m) may be found less often |
| R3 | Voice: "Hey Bombay" wake word (sherpa-onnx), every action in a `BBCommands` registry, a build test that fails if any action has no phrase, voice orb, captions | ⬜ |
| R4 | Screen recorder: MediaCodec to the Gallery, 16:9 or 9:16, 30/60 fps, mic on/off, no time limit | ⬜ |
| R5.1 | Home that looks like a product: penthouse over Marine Drive at night, in the rain | ✅ |
| R5.1a | Home rich in every direction (design.md 3.2a, founder 8 Dec): coffered ceiling with downlights, patterned rug, sofa, lounge chairs, coffee table, plants inside and on the terrace, shelves of books, a credenza with candles and framed art, globe pendants. Six-direction screenshots in `reports/screens/home/` | 🟡 Built and on git. 60 fps while the phone is cool, but 45 fps after about 3 minutes once it runs hot (thermal status 2–3, skin 45 °C). 9 Dec: HDR off on the eye cameras did not fix it (45 fps at thermal status 3). Next: `renderScale` 0.85 or fewer triangles |
| R5.2 | Curved launcher with real artwork, clock, dock | 🟡 Founder, 11 Dec: the old probe's screen "was much better - the overall size and icons size". Resized to the probe's on-screen sizes (design.md 3.3, tokens `space3d.launcher`, on main 874e13e): 64° of smoked glass behind the tiles (was 42° with no panel), wide 16:9 tiles about 15° × 8.3° with art cropped to fit, names 28 dp (was 17), greeting 44 dp, Home dimmed 50% (was 35%). Also fixed a bug from 8 Dec: Cinema, Arcade and Escape were missing from the launcher (the tile list was built before the launcher had the catalog); 5 tiles now show. Lane A branch, not committed yet; 172 EditMode tests pass, built and running on the G57 at ~60 fps with no exceptions. Not done: a screenshot of the open launcher on the phone (the phone was lying flat), the founder's look at it |
| R5.3 | Anti-slop rules in `design.md`, our own palette and typefaces | ✅ |
| R5.4 | Environment picker (more Homes) | ⬜ |
| R6.1 | "Your room" Home (passthrough) | 🟡 A toggle exists; it needs ARCore 6DoF. Founder, 10 Dec: "XR only opens camera - no VE". As built it hides the whole penthouse and shows only the camera, nothing virtual is made for the room, and the launcher may land off to the side when ARCore's forward differs from Home's (not yet checked on the phone). Fix with R13.3 |
| R6.2 | Portal into Marine Drive; Balloon Pop in your room; cinema screen pinned to your wall | ⬜ Portal is now R13.4d (lane I). Balloon Pop is removed by Revision 6; the wall cinema and Portal stand |
| R7 | OTT: a clean "watch on your phone" hand-off when an app blocks VR | ⬜ (comes with the phone-apps window) |

## M1 content and experiences

| Item | Status |
|---|---|
| **Cinema:** curved Large or IMAX screen, your phone's videos, 3D side-by-side/top-bottom, 180° and 360° video, lights down, screen light on the room | 🟡 In the app and running; not yet watched in the headset |
| Cinema bundled film (Sintel trailer, CC BY) | ✅ |
| ~~**Skyline Pop:** a balloon game you pop by hand~~ | ✅ Built, then **removed from the catalogue by Revision 6** (see the Revision 6 table above: the components stay, the game goes) |
| **Escapes:** Monsoon Ghats, Starlit Beach, Himalaya Sunrise | ✅ |
| Penalty Shootout | ⬜ Held by Revision 6: not in the ten-game catalogue, so not scheduled. The stadium artwork is ready |
| Memories (gallery wall) | ⬜ |
| Old CardboardXR Video demo deleted (rule 5) | ✅ |

## M1 shell

| # | Item | Status |
|---|---|---|
| 1–6 | Name, app id, no Unity splash, icon, intro | ✅ |
| 7–13 | Onboarding on the phone: welcome, language, age and terms, permissions asked just in time, device check, headset QR, "slot your phone" | ⬜ |
| 14 | Countdown that sets "forward" | ✅ |
| 15–17 | World build-in, hands tutorial (branched by what the phone can do), reward game | 🔨 The gesture lessons are written (Hand lessons, on branch `lane/a-cursor-lessons`, not compiled yet): a ghost hand loops each gesture, then you practise it on a live target. They open from Quick settings → \"Show me the gestures\"; onboarding (lane G) runs the same lessons. Founder, 9 Dec: "the gestures are not clear to me". The tutorial must teach every gesture in design.md 6 (pinch, pinch-drag, grip and fist, point, palm up, palm hold, thumbs up, swipe, double pinch) with a looping hand animation of each, practised on a live target, before Home. **The balloon-pop reward is removed by Revision 6**, so this step needs a new reward (open, founder) |
| 18–19 | Environment and ambient sound | ✅ |
| 20 | Our menu: Library, Explore, Settings | 🟡 Launcher and category pages work; the Settings pages are a short list; Explore is not built |
| 21 | **Phone apps window** (Accessibility overlay, See + Touch, DRM hand-off) | ⬜ |
| 22 | Dock | ✅ The battery, Wi-Fi and heat readouts are missing |
| 23 | Windows: move, resize, recenter | ⬜ (this is R9) |
| 24 | Toasts | ✅ |
| 24b | Recovery screens (camera denied, hand not seen, hot phone, offline…) | ⬜ |
| 24c | Full state model on every control | 🟡 |
| 25 | Hand cursor: One Euro filter, pinch lock, sticky targets | 🟡 Built, but the founder finds navigation hard (9 Dec). Two fixes on the branch: the hand found again faster (in the 9 Dec phone build), and a cursor ray that follows only where the hand is in the image (R8.6, not compiled yet). Then measure the 40-target test |
| 26 | Hand not seen: switch to head-aim with a toast | 🟡 Head-aim works; the toast is missing |
| 27 | Gaze-dwell as an accessibility option | ⬜ |
| 28–29 | Palm menu, palm-hold recenter | ✅ (the hold is to be made deliberate: R1.4) |
| 31–36 | Quick settings: brightness, volume, recenter, hands, sounds, Your room | 🟡 Comfort vignette and Peek still to check |
| 37–47 | Settings pages: headset, display, controls, sound, language, privacy, parental, battery, help, about/licences, hidden Diagnostics | 🟡 Recenter, Hands, Sounds, Headset and About only |
| 55 | Launch hitch hidden behind the intro | 🟡 A 1 s hitch at frame 1 is still there |
| 56 | 60 Hz with the camera on, 120 Hz with it off | ✅ |
| — | iOS Xcode export check in every build | ⬜ Needs the Unity iOS module (download size to confirm) |

## Running in parallel
- **Mini-app marketplace** (separate session). The evaluation is done (`docs/marketplace/`); only openly licensed, free content is used. You approved building: the pack system, then Calm, then Space, in its own branch. It hands back only work that is ready to merge and run. The pack system is ready (77 tests) and waits for your OK to merge.
- **Multiplayer and VRverse** (separate session, Revision 4). It designs and builds the multiplayer base in its own branch. Paused on 9 Dec: that account reached its usage limit (resets 6 am).

## Build order from here
The flagship order for Revision 6 is the five-item milestone above (R14.1 to R14.6), and it comes before this list. The list below is the M1 shell order and still holds for it.
1. ✅ Cinema into the app, old Video demo deleted, everything committed and pushed (`f67a66c`).
1a. 🟡 Home furnished in every direction (your feedback): built and committed; holding 60 fps when hot is still open.
2. 🔨 R8: two hands, gestures, direct touch, props (with a prop game, e.g. sword or blaster). The engine is in the app; direct touch and the prop game are next.
2a. R13.1: the 6DoF spike on the G57 (lane I). It decides whether Home goes 6DoF; then R13.3 (XR foundation) and the apps (R13.4), Air Paint and Cube Sandbox first.
3. R9: windows with their own bars, focus mode, throw to close.
4. R1: off-head detection and "Welcome back", deliberate recenter, saved place.
5. R3: voice ("Hey Bombay" plus the `BBCommands` registry).
6. R4: screen recorder.
7. Phone-apps window (Accessibility overlay).
8. Memories (Penalty Shootout is held by Revision 6).
9. Onboarding, recovery screens, Settings pages, Diagnostics.
10. Full check against this file, then the final report: everything that is in, the shortcuts and the downsides.

## Known shortcuts and downsides (so far)
- The panoramas are upscaled from Codex output with Lanczos (no AI upscaler). They are soft up close.
- No live weather.
- Home has about 160k triangles, a little over its 150k budget; props are reduced from Poly Haven's originals (up to 176k triangles a plant). Frame rate on the G57 decides whether more is cut.
- "Your room" needs ARCore.
- With the camera on, the display runs at 60 Hz (an Android rule).
- 6DoF (R13) shares the rear cameras with the hands: if the phone can't run both, hands in 6DoF use the narrower main camera and leave the view more often. It also adds CPU and heat. Measured in the R13.1 spike before any decision.
