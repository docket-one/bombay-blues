# Co-founder progress

Publish on lane/cofounder. See [assignments](codex-prompts/cofounder.md). Founder runs all Android checks.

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

For whoever picks this up next. No Unity, Blender or helper is running, and nothing unfinished is in the app itself: 658369e builds and passes 377/377.

**What the user asked for last, in their words**
1. "what are these ugly turds?" (the Dome's audience), then "you can keep the seats empty also, just ensure proper seats".
2. "the dome is good but it has to look more premium and more effects".

**Step 1: empty hall, proper seats. Seat made, not in the scene yet.**
- `design/models/theatre-seat.json` is the finished seat. Two versions, `near` (1,012 triangles) and `far` (160), each a list of parts with `kind` (cloth, shell, arms, plate), `v`, `n`, `shade` (baked shadow) and `t`. Metres, x right, y up, z toward the stage, origin on the floor.
- Remake it in about 20 s: `blender -b --factory-startup --python design/models/theatre_seat.py -- design/models/theatre-seat.json <preview folder>` (Blender 5.2). Known flaw: small pinches where the two back seams meet the lower cushion. Start the seams higher.
- In `DomeSetup.cs`: delete `Crowd()`, `Neighbours()`, `s_Clothes`, `Near`, `Yours`, `k_Person`, `k_Phone`, and the "rail of chair backs" strip in `Steps()`. Put a seat at every `DomeHall.Seats()`: `near` within about 2.2 m of the three seats you can sit in, `far` within about 5 m, a simple box seat of about 10 triangles beyond. Colour = part colour x `shade`. Neighbours share an armrest: draw one per seat and an extra at the start of each row.
- An empty hall can't clap: delete `Applaud`, `m_Crowd` and `m_Applause` in `DomeSound.cs`, both calls in `DomeShow.cs`, `Audio/Dome/applause.wav`, `design/sounds/synth_dome_sounds.py`, and the person and phone branches and sway in `BBDomeHall.shader`.
- Keep the whole scene under 150,000 triangles (118,834 now, of which 63,160 near people and about 35,000 crowd go away).
- Change `docs/design.md` 3.2c and `docs/references/dome-show.md` first: both still say crowd.

**Step 2: more premium, more effects. Nothing started. Proposed:**
- Hall: glossy stage floor that reflects the screen, warm lights along the steps and aisles, panelled walls, a brighter rim, haze that takes the screen's colour.
- In the air: fans of thin lasers and moving beams that change pattern with each scene, sparks or petals that leave the screen and drift past you, a burst when the small picture opens to fill the dome, a ripple from each pinch.
- Scenes: whales or birds crossing Dawn, more depth and gold in Rangoli, better paper lanterns (they are plain trapezoids), a surface pass and ring shadow on the planet, stronger scene changes, a finale.
- Limits: never pulse the whole screen faster than three times a second, *Calm* must tone all of it down, no added post-processing, everything in few draw calls (21 now).

**Step 3: finish.** Pictures from every seat, a played film, all tests, a clip for the user, then Android request CF-004 for the Dome ("the-dome" in `IncludedInPlayer`).

**How to check (Git Bash, repository root, one Unity at a time, `U` = Unity 6000.6.8f1's Unity.exe, `P` = `$(cygpath -m "$PWD/unity")`)**
- Rebuild a scene and take its pictures: `"$U" -batchmode -projectPath "$P" -executeMethod ProjectBootstrap.EscapeShots.Run -escape Dome -shots <folder> -logFile <log>` (about 40 s; `DroneRacer` also works).
- Play the Dome with a pretend controller: `-executeMethod ProjectBootstrap.DomeFilm.Run -film <folder> -video <any mp4>`. Drone Racer: `ProjectBootstrap.DroneFilm.Run -film <folder>`.
- Tests: `-runTests -testPlatform EditMode -testResults <xml> -logFile <log>` (about a minute, longer after an asset change; stopping it early looks like a Unity crash).
- Before committing, drop Unity's own change to `unity/ProjectSettings/ProjectSettings.asset`, and leave the four `_Project/UI/*SDF.asset` files out. Never `git add -A`: the `VR-Glass-*`, `probe` and `.claude` folders are not part of the project.

**Decided by the user:** the other 28 songs stay local, in `design/music/` on the co-founder's PC. Never commit the audio files there. Only songs a title uses are pushed, from `Audio/Music/`.

**Waiting on the user**
- Whether any of the old repository copies on that PC can be deleted. None has been touched.

Append dated sessions with branch, code SHA, work, checks, blockers, Android requests and next action.
