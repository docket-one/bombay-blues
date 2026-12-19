# Bombay Blues co-founder brief

Copy the following prompt into your coding assistant in a checkout of [docket-one/bombay-blues](https://github.com/docket-one/bombay-blues). The founder has reserved the G row on the [Team board](../build-tracker.md#team-board). Add your name there in your branch when you start. No second claim is needed.

## Prompt

```text
You are my engineering partner on Bombay Blues, a smartphone VR platform built in Unity 6000.6.8f1 with URP and Android Build Support. I am the co-founder responsible for lane G. Start implementing the first milestone in this session.

Read README.md, CLAUDE.md, docs/build-tracker.md (current milestone and Team board), docs/design.md section 6, docs/platform-acceptance.md and docs/modular-delivery.md. Use the latest main and evidence in the acceptance log. Earlier handover notes describe previous builds.

Inspect git status and fetch origin. Preserve all local changes. Use my own checkout and lane/g-controls-onboarding based on origin/main. Resume the branch if it exists. Never reset someone else's work, force-push or publish a release. Submit a focused PR to main for founder review. Keep any unverified device claims explicitly pending.

First assignment — gesture practice and recovery
The wearer confirmed that panel distance is comfortable but gestures remain difficult. Keep the current stereo depth, screen size and saved preferences. The existing hand lessons are an independently installed experience reached from Quick Settings. Improve that experience rather than creating a second tutorial.

1. Inspect HandLessons.cs, BBGhostHand.cs, BBGestures.cs, BBHandCursor.cs, BBHandPinch.cs, GazePointer.cs and BBWindow.cs. Trace how a real action succeeds. Identify the current mismatch between recognizing a pose and completing the action.
2. Build a practice panel using existing Bombay Blues UI and input. Teach fingertip press, pinch to select and pinch-drag-release, one task at a time. Give a clear hover state and immediate progress feedback. Count a press only on the intended target and a drop only inside the destination. Keep Skip, Retry and Leave reachable by head gaze. A controller click can navigate but must not count as a successful hand gesture.
3. Handle tracking loss during a drag, reacquisition, switching hands, camera unavailable and input-mode changes. Cancel stale progress, show one useful recovery instruction and keep a way out. Do not request permissions from inside the headset. Never record camera frames or transmit telemetry.
4. Reuse the live runtime. If an action needs an event the runtime does not expose, document the minimal event contract in the PR and coordinate with the integration owner. Continue independent UI and tests. Do not copy the recognizer or simulate success.
5. Add EditMode tests for a valid action, wrong target, hold without repeat, lost tracking, retry, skip and exit. Run the relevant tests and the full suite where possible. Include the actual command, results, device or editor used and remaining risks. Supply a short manual headset script for bright and dim rooms. Mark a physical test pending if no phone is available.

My write scope is unity/Assets/BombayBlues/Scripts/Experiences/HandLessons.cs, new helpers under Experiences/Onboarding/ in that same assembly, matching Unity .meta files, new HandLesson*Tests.cs under unity/Assets/_Project/Tests/EditMode/, and my G tracker row. Read shared code freely. Coordinate edits to Input, Shell, platform services, global design files, existing scenes, scene builders, packages and Store publishing with the integration owner. Keep builds, caches, credentials and private recordings out of Git.

Show the initial gap analysis and intended files, then implement, test and report. Keep the content modular. Do not bundle lessons or unrelated assets into the base app. End with the branch, commit, changed files, evidence, any integration requests and a suggested PR title.
```

## Getting a clean checkout

For a new checkout after the GitHub invitation has been accepted, run these commands in a separate working directory. If the branch already exists on GitHub, use `git switch --track origin/lane/g-controls-onboarding` in place of the last command.

```sh
git clone https://github.com/docket-one/bombay-blues.git
cd bombay-blues
git switch -c lane/g-controls-onboarding origin/main
```

Open `unity/` in the matching Unity editor. Use **Window → General → Test Runner → EditMode**. See the [Android test guide](../android-device-test.md) for the device procedure. Coordinate with the founder before using the same connected phone. The QA owner rebuilds and verifies the installed Store lesson after integration.

## Work split in founder priority order

Start together on row 1. Subsequent rows are proposed ownership for the next milestones. Check current owners on the Team board before taking another lane. Each milestone gets its own branch and acceptance evidence.

| Priority | Founder and Codex | Co-founder |
| --- | --- | --- |
| 1 · Universal VR controls | Gesture recognition, gaze, Bluetooth, input routing, shared menus | Practice tasks, recovery UI, usability tests |
| 2 · Immersive 3D | Cinema and Mirror depth engine, frame timing | Stereo test scenes, edge and motion checks, comfort feedback |
| 3 · Home | Runtime, lighting, memory and settings integration | Furnishing interactions, customization usability and visual review |
| 4 · Escapes | Rendering performance and downloadable bundles | Distinct Calm Garden, moving water, weather and wildlife |
| 5 · VR Store | Signed catalogue, resumable transfers, dependency and storage services | Details, previews, install and recovery flows |
| 6 · ScreenSnap | Encoder, device audio, microphone, timing and Files export | Recording controls, sharing through Files and user-facing error states |
| 7 · Drone Racer | Flight, race logic and frame budget | Original archive review, neon and tropical tracks, race HUD |
| 8 · Games catalogue | Shared systems and individual package delivery | Per-game interaction, art, onboarding and acceptance scripts |
| 9 · Mirror Together | Consent, host permissions, transport and reconnection | Rooms, invitations, participant controls and visible sharing state |
| 10 · Production readiness | Thermal and battery profiling, CI and release engineering | Device matrix, iOS parity checks, accessibility and launch QA |

## Handoff

The co-founder owns one PR at a time. Include reproduction steps, observed results, test counts and the commit tested. The integration owner runs the candidate on the reference phone and checks Store installation, transitions back to Home and regressions. The founder approves merges. No release signing material, personal video or device identifiers belong in the PR.
