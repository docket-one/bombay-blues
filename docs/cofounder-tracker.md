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

Append dated sessions with branch, code SHA, work, checks, blockers, Android requests and next action.
