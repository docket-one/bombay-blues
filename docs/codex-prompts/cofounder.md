# Bombay Blues founder assignments

Effective 19 December 2026. Each product owner handles design, implementation, assets, packaging, automated tests, performance work, documentation and fixes. The founder runs all Android tests for both accounts and approves merges. The co-founder can start with Unity on desktop.

| Owner | Products | Approved games |
|---|---|---|
| Founder | Universal controls and training, Home, Cinema, Mirror including Together, VR Store, ScreenSnap, shared runtime, accounts, build and release engineering, Android QA and iOS | Blackout, Night Circuit, Dead Frequency, Dead Signal, GFC, Hunter Inbound |
| Co-founder | Immersive 3D engine and Escapes | Drone Racer, Abyss, Orbital, The Ruins |

Changed 24 December 2026: Clubhouse is on hold and Wildwater is dropped; see the [launch roadmap](../launch-roadmap.md). Follow [Revision 6](../build-plan.md) for game scope and acceptance. The founder keeps all three launch games. Drone Racer counts once in the ten. The [founder tracker](../founder-tracker.md) records phone results. The [co-founder tracker](../cofounder-tracker.md) records feature work and test requests. Check the remote branches using [the session rules](../../AGENTS.md) to see work awaiting merge.

**ScreenSnap works in every app and game** (founder, 24 December 2026): people share tall Reels, and we film for our own Instagram. Your products must wait while its panel is open and look right in a tall clip. The rule is in [design.md 11.1](../design.md).

## Copy into the co-founder's coding session

```text
I am the co-founder of Bombay Blues. Work in github.com/docket-one/bombay-blues.
Read AGENTS.md, run python tools/founder_status.py and report both accounts before coding.
Use lane/cofounder from the latest origin/main on first setup. If the branch exists,
resume it and integrate main safely. Keep my changes off main until founder review.
Read docs/codex-prompts/cofounder.md, docs/build-plan.md Revision 6, docs/design.md
and docs/platform-acceptance.md. Follow my exclusive assignments and session rules.

Start with Immersive 3D. Reproduce the current output with a deterministic moving
scene in Unity, measure stereo stability around cuts, subtitles and moving edges,
then implement and test the first improvement. Supply reproducible before/after
evidence. Queue the commit for the founder's Android testing and continue locally.
I have no Android phone. Never mark device tests passed based on desktop results.

Own Escapes, Drone Racer, Abyss, Orbital and The Ruins as well.
Develop one complete playable experience at a time. Preserve optional downloads.
Update docs/cofounder-tracker.md and commit and push to lane/cofounder during
every session before the context runs low. Verify the remote SHA. Close with both
accounts' progress, outstanding tests and the next action.
```

## Boundaries and first deliverables

- **Immersive 3D** owns ImmersiveDepth.cs, BBDepth.java, DepthFilter.java, their tests and dedicated depth shaders. Keep a single engine for Cinema and Mirror. Test with local fixtures, including a flat fallback. Founder owns playback, projection, consent, UI and shared renderer wiring. Keep existing interfaces compatible. Put any proposed interface addition in an isolated adapter and document it while continuing with fixtures.
- **Escapes** owns EscapeDemo.cs, ScenicQuietState.cs, EscapeSetups.cs, environment assets, sound, animation and pack definitions. Build a distinct Calm Garden, animated sea and sky, weather and wildlife suited to each setting. Show motion in a continuous preview. Founder owns the pack loader and publishing infrastructure.
- **Drone Racer** owns DroneSolo.cs, DroneSoloRace.cs, DroneSoloSetup.cs and racing content. Audit existing assets first. Restore neon city and tropical water tracks with functional gates, lap timing, ghost, restart, controller support and repeatable races. Show both courses in motion.
- **Other games** get isolated product folders, scene builders, saves, tests and downloadable assets. Use existing interfaces and local test doubles for missing services. Keep unrelated content out of the base app. Follow the quality gates in the build plan. Keep shared shell, project settings, catalogue service and other owner's products untouched.

## Android handoff

Use a stable request ID per change. In the co-founder tracker include the full pushed code SHA, setup and content version, steps, expected result, performance checks and desktop evidence. Open a draft PR when ready. Keep working on the next independent item. The founder checks out the requested revision separately, builds and tests it, then records the ID, revision, phone, OS, observed result, logs or metrics and retest needs in the founder tracker. If integration changes the tested revision, record both revisions and verify the merged build. Keep failures open until a fixed revision passes. Only the founder approves release.
