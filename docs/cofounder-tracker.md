# Co-founder progress

Publish on lane/cofounder. See [assignments](codex-prompts/cofounder.md). Founder runs all Android checks.

## 2026-12-27 | lane/cofounder | a555806 review checkpoint

- Reviewed the product direction and the read-only `DepthFilterTest.java` snapshot. Product assessment: the strongest wedge is Cinema plus a shared 2D-to-3D engine and reliable hand interaction; the current evidence still describes a promising platform prototype, not a launch-ready product. The approved flagship games remain largely unbuilt, and sustained performance, headset comfort, device coverage, and the Android acceptance queue remain open.
- No product files were changed in this review. The checkout contains staged, uncommitted `DepthFilter.java` and `DepthFilterTest.java` changes adding temporal confidence for moving edges and subtitles. The JVM test covers the intended moving/static split, but shader integration and Android/device behavior are not verified here.
- Checks: founder status helper produced no report; both local trackers were read directly. Branch is `lane/cofounder`; working tree has the two staged depth-filter files. No Android request was created. Founder Android tests remain outstanding for Immersive depth lag, edge stability, protected-content fallback and headset alignment.
- Next action: commit the depth-filter change separately, run the JVM and Unity checks, then queue the full SHA for founder Android verification with reproducible metrics before calling Immersive ready.

## 2026-12-19 | main baseline fe6bea5 | assignment only

- Assigned Immersive 3D, Escapes, Drone Racer, Abyss, Orbital, The Ruins and Wildwater. No co-founder implementation or tests reported yet.
- Start with the shared depth engine. Establish a deterministic desktop comparison and add a regression test for moving edges. Then queue a revision for Android and proceed independently.
- Android requests pending: none. For each request include ID, full code SHA, setup, content version, steps, expected outcome, metrics to collect and desktop evidence. Read the matching result in the founder tracker.

## 2026-12-24 | lane/cofounder | a68b354 (Escapes), c5ead6dc78ed114c82b05ae80ceb1629adbbe2f0 (Drone Racer)

- **Escapes** (a68b354): Monsoon, Beach and Himalaya rebuilt as real 3D places with things to touch. No still pictures. Trees and huts there cast no moving shadows.
- **Drone Racer** (c5ead6d): the tabletop game is deleted and replaced by a pilot's-eye game. Three stages: Midnight Monsoon (night city), Kite Day (sunny old town), The Old Works (derelict plant, scored on stunts through violet gates, down inside a cooling tower). Speed blur, tremble and lean are a choice, Feel: Real, Steady or Full. **Freestyle** in every stage: one player, no rings, rivals, laps or clock.
- Flown by hand, simple Bluetooth controller, or looking. Only the controller has a brake, so only it can stop and hover in Freestyle.
- New rule: a research record before any title inspired by another ([docs/references](references/README.md)). Records so far: GILLA, drone racing. [Launch roadmap](launch-roadmap.md) is a proposal for 20 titles.
- Checks on the PC: EditMode 342/342; 45 of those fly Drone Racer. Model tests pass. A played run through a pretend controller finished all three races (101.0 s, 90.9 s, 77.0 s, each with its middle lap skipped), then flew Freestyle, stopped, paused and ended the run. The scripted pilot still missed 1 to 3 gates a race when boosting. Most triangles in view: 139,312 of the 150,000 allowed.
- Not checked: any phone, frame rate, heat, comfort, hand flying with a real hand, sound (never listened to), live rooms with a second player.
- **Android request CF-001**, revision c5ead6dc78ed114c82b05ae80ceb1629adbbe2f0. Escapes and Drone Racer.
  - Setup: Moto G57 Power, headset, a simple Bluetooth controller. Add "drone-racer" to `IncludedInPlayer` in `DemoScenes.cs` (founder's file), or the game will not be in the build. Content version: scenes as committed.
  - Steps: (1) each Escape for 3 minutes. (2) Drone Racer: one race in each stage by hand, then with the controller. (3) Freestyle in each stage for 3 minutes, including hover with the left trigger, a crash, pause and End run. (4) Feel on Real, then Steady. (5) 20 minutes of Kite Day, the heaviest stage.
  - Expected: steady 60 fps; daylight shadows present (drawn once into a 2048 half-float texture, never tried on this GPU); no rings in Freestyle; a crash returns you within a few seconds' flight.
  - Collect: frame times, thermal status, missing shadows or shader errors in the log, nausea from 0 to 10 for Real and Steady, whether a raised hand keeps control.
  - Desktop evidence: `reports/screens/drone-racer/`.
- For the founder to decide or change: `BBShell` turns hands off whenever a controller is connected, which conflicts with switching between them without a menu; slot 08, where the roadmap proposes an arm-run horror game.
- Dome show the user asked for: [record](references/dome-show.md) written, proposed for slot 20 in place of Immersive Music. Not started. Owner to be decided.
- Next: its first build, if agreed. After that, Immersive 3D's moving-edge test.

## 2026-12-24 (second session) | lane/cofounder | 274e1ed3f2cd889dc5983cc1b1cff795693766ba (Drone Racer physics and sound)

- **Flight rebuilt** after the co-founder's review ("way too stable", "AI slop"). Four motors, gravity, drag, wind, propeller wash, momentum, collisions that spin the drone. Level it can't travel; tilted it sinks without throttle; height is never held. The camera is bolted to the drone; *Camera: Steady* is the comfort choice.
- **Flying:** Level (default) and Acro use both sticks of a controller, or two raised hands. Easy flies the same drone from one stick, one hand or a look; one hand alone always flies Easy, whatever is chosen. The Real/Steady/Full choice, scripted turning and the hover brake outside Easy are gone.
- **Sound:** live motors, wind, 16 effects, rivals passing, a background for each place. Song slots are built but empty: three CC BY 3.0 songs were approved for download and are not saved yet.
- Checks on the PC: EditMode 355/355. A scripted pilot using only throttle, tilt and yaw finishes three laps of every stage with no crash or missed gate. A played run through a pretend controller finished all three stages (middle lap skipped) and Freestyle; the drawn view stayed within 0.4 degrees of the drone's camera mount. At most 139,602 triangles in view. Sound measured at -15 to -19 LUFS before a last small cut to the effects.
- Not checked: any phone, frame rate, nausea, two real hands as sticks, a person's hands on a real controller. Default difficulty may be too hard for a first-timer.
- **Android request CF-002**, revision 274e1ed3f2cd889dc5983cc1b1cff795693766ba. Replaces the Drone Racer part of CF-001; its setup and Escapes steps stand. Steps: (1) a race in each stage on Level with a controller, then with two hands, then on Easy with one hand. (2) Freestyle on Acro. (3) Camera Fixed for 5 minutes, then Steady. (4) 20 minutes of Kite Day. Expected: steady 60 fps, no crackle in the sound. Collect: frame times, heat, nausea 0 to 10 for each camera, whether both hands stay tracked, crashes per lap for a beginner.
- Next: add the songs once saved, then the dome show with seats, venue sound and the user's own videos.

## 2026-12-24 (third session) | lane/cofounder | 658369e578f73fab89f018fb8374f73425e5a33c (checkpoints, music, the Dome)

- **Drone Racer** (8b53959): the rings are gone. Two checkpoints and a finish each lap, a small guide arrow with the distance under it, 5 seconds for a missed checkpoint, boost that refills in flight. The arrow's mesh was left out of that commit and is in 658369e: use that or later.
- **Music:** 32 instrumental songs collected from dig.ccMixter, all CC BY, with licences and sources in `design/music/`. Four are used and pushed (three stages and the Dome). The other 28 audio files, about 100 MB, stay on the co-founder's PC, by the user's decision. Music starts at 3 of 10, one setting for every title. Nobody has listened to the songs.
- **The Dome** (85703c0), slot 20: a hall with three seats and one wraparound screen, a four-scene show drawn live, and any video file on the phone spread over the dome as it plays. Five shapes: fill, wrap, screen, 180 and 360. Sound stays with the stage as you turn. YouTube itself is not included: its terms don't allow downloading or changing its videos.
- Checks on the PC: EditMode 377/377. Played runs through a pretend controller: all three races and Freestyle with no crash or penalty; the Dome's menu, four scenes, seat change, and a real mp4 in every shape with sound. Dome 118,834 triangles, Drone Racer at most 124,142 in view. Loudness: Drone Racer -16.3 to -19.3 LUFS, with peaks touching 0 dBFS in two stages; the Dome -17.7 to -25.9.
- **In progress:** the Dome's audience looked bad on review. It is being replaced by empty, properly modelled theatre seats, with a more premium hall and more effects.
- Not checked: any phone or headset, frame rate, comfort, stereo depth, sound by ear, video formats other than mp4. The list of videos has no thumbnails. 3D films show the left picture to both eyes.
- **Android request CF-003**, revision 658369e578f73fab89f018fb8374f73425e5a33c. Drone Racer only; the Dome's request follows once its new look is in. Adds to CF-002. Setup: "drone-racer" in `IncludedInPlayer` (`DemoScenes.cs`, founder's file). Steps: (1) one race a stage, following only the arrow. (2) Miss a checkpoint on purpose. (3) Change the music with D-pad up and down. Expected: the arrow and distance are easy to read, and music stays under the motors. Collect: frame times, whether the way was ever lost, which music level feels right.
- Next: the Dome's new look, then its Android request. After that, Immersive 3D's moving-edge test.

## 2026-12-24 (handover) | lane/cofounder | code at 658369e, seat model in this commit

**What the user asked for last, in their words**
1. "what are these ugly turds?" (the Dome's audience), then "you can keep the seats empty also, just ensure proper seats".
2. "the dome is good but it has to look more premium and more effects".

Both are done: see the next session.

**How to check (Git Bash, repository root, one Unity at a time, `U` = Unity 6000.6.8f1's Unity.exe, `P` = `$(cygpath -m "$PWD/unity")`)**
- Rebuild a scene and take its pictures: `"$U" -batchmode -projectPath "$P" -executeMethod ProjectBootstrap.EscapeShots.Run -escape Dome -shots <folder> -logFile <log>` (about 40 s; `DroneRacer` also works).
- Play the Dome with a pretend controller: `-executeMethod ProjectBootstrap.DomeFilm.Run -film <folder> -video <any mp4>`. Drone Racer: `ProjectBootstrap.DroneFilm.Run -film <folder>`.
- Tests: `-runTests -testPlatform EditMode -testResults <xml> -logFile <log>` (about a minute, longer after an asset change; stopping it early looks like a Unity crash).
- Before committing, drop Unity's own change to `unity/ProjectSettings/ProjectSettings.asset`, and leave the four `_Project/UI/*SDF.asset` files out. Never `git add -A`: the `VR-Glass-*`, `probe` and `.claude` folders are not part of the project.

**Decided by the user:** the other 28 songs stay local, in `design/music/` on the co-founder's PC. Never commit the audio files there. Only songs a title uses are pushed, from `Audio/Music/`.

**Waiting on the user**
- Whether any of the old repository copies on that PC can be deleted. None has been touched.

## 2026-12-24 (fifth session) | lane/cofounder | b1ac0713553b10dba6ff163ad501b8414b0a1ae0 (the Dome's new look)

- **Seats:** no people. Every place is a padded theatre seat with armrests; full model round your three seats, simpler ones further off. Aisle and step lights. The clapping is gone too.
- **Light:** the screen is redrawn at 256 x 128 each frame and lights the seats, walls and stage from the side the picture is on. The stage floor reflects it. This works for the user's own videos too.
- **Effects:** laser fans, drifting sparks, bursts at the opening, at scene changes, on a pinch and in the finale, whales in Dawn, fireworks and their reflections in Lanterns, jewel colours and lacework in Rangoli, scene changes that burn through instead of fading.
- Checks on the PC: EditMode 377/377. Played run through a pretend controller: menu, opening, all four scenes, one scene change, a pinch, the finale, a seat change, and an mp4 in every shape. 140,330 triangles in all, 100,374 ahead of you, 22 draw calls, about 3 ms a view on the PC. No filmed part swings the whole picture's brightness more than 4 times in 10 s. Pictures: `reports/screens/dome/`.
- **Risk:** the screen's drawing is heavier than before, it fills most of the view, and no phone has run it. If it misses 60 fps, first drop the whales and fireworks, then one lantern layer.
- Not checked: headset, comfort, depth in stereo, sound by ear.
- **Android request CF-004**, revision b1ac0713553b10dba6ff163ad501b8414b0a1ae0. The Dome. Setup: "the-dome" in `IncludedInPlayer` (`DemoScenes.cs`, founder's file); one ordinary mp4 and one 360 video on the phone. Steps: (1) the whole show from Middle, 5 minutes. (2) Each seat. (3) *Calm* on. (4) Both videos, in every shape. (5) 20 minutes of the show on repeat. Expected: steady 60 fps, no crackle, the stage reflects the picture. Collect: frame times for each scene, heat, nausea 0 to 10, which seat feels best, whether seats near you look solid in both eyes.
- Next: Immersive 3D's moving-edge test, then the next game on the roadmap.

## 2026-12-24 | who did what (correction)

- The founder confirmed on 24 December that **their account wrote every 24 December session above** (Escapes, Drone Racer, the Dome). They were logged here by mistake. "The user" in those entries is the founder, and the quoted decisions are the founder's.
- From now on that account works on `lane/founder` and writes in the founder tracker. `lane/cofounder` is the co-founder's again: start from its latest commit.
- By the founder's instruction, the founder account is also doing Immersive 3D's moving-edge test now. Please don't start the same work.

## 2026-12-28 | lane/cofounder | 6d2f57d66bb1de5a55187f90f21558e5c5e7074e

- Pulled `origin/lane/cofounder` into the established co-founder checkout with a non-fast-forward merge, preserving the local `a555806` review checkpoint and bringing back the remote Escapes, Drone Racer and Dome implementation.
- Checks: `python tools/founder_status.py` fetched successfully and read both trackers; working tree was clean before pull; merge completed without conflicts. No Unity, Android build or phone test was run.
- Blockers and phone tests: founder still owns Android verification. CF-001 through CF-004 remain outstanding; no new Android request was created. Immersive 3D moving-edge work remains founder-owned per the correction above.
- Next: keep this merged checkout as the co-founder baseline, then choose the next product task after confirming the founder's latest lane and avoiding the in-progress Immersive 3D work.

## 2026-12-28 | lane/cofounder | no code revision

- Environment check: the user does not have Unity installed. This checkout has no `unity/Builds` directory or APK, so the Unity app cannot be launched from VS Code alone.
- Checks: founder status was refreshed; no source files changed, no Unity tests ran, and no Android build or phone test was attempted.
- Blocker: install Unity Hub with Unity 6000.6.8f1, or obtain a founder-produced APK. Android build and phone verification remain founder-only.
- Next: after Unity is available, open `unity/` as the Unity project and use VS Code for editing and terminal commands; otherwise use a supplied APK on an Android device.

## 2026-12-28 | lane/cofounder | no code revision

- Android APK instructions confirmed from `docs/android-device-test.md`: Unity 6000.6.8f1 with Android Build Support, SDK, NDK and OpenJDK is required; `unity/Tools/test_android.cmd` builds, installs and smoke-tests the QA APK.
- No build was run because Unity is unavailable and Android builds/phone verification belong to the founder. No source changes or phone tests.
- Next: founder builds the requested revision, or the user installs Unity and uses the documented command after the ownership handoff.

## 2026-12-29 | lane/cofounder | no code revision

- Answered the user's build question from the current checkout. The supported app artifact is a Unity Android APK from `unity/`; the standalone Gradle project under `prototypes/android-probe/` is research-only. Documented that `tools/store/store.py` is a signed local QA content origin and `tools/relay/server.py` is a private LAN WebSocket playtest relay, not a production API.
- Checks: `python tools/founder_status.py` ran from the Git checkout and fetched both remote trackers; branch is `lane/cofounder`, working tree was clean before this tracker checkpoint. No Unity, Android build or phone test was run.
- Blockers and phone tests: founder still owns Android builds and device verification. CF-001 through CF-004 remain outstanding; no new Android request was created. No production backend/API exists in this checkout.
- Next: if an API is required, choose the backend contract and hosting before implementing it; otherwise use the Unity APK flow in `docs/android-device-test.md`.

Append dated sessions with branch, code SHA, work, checks, blockers, Android requests and next action.
