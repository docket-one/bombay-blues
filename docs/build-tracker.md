# Bombay Blues v1: build tracker

This file is the plan, checked against what is actually built. It is updated after every step. **It is the one tracker shared by everyone building Bombay Blues**: every account works from it and keeps its own lane's rows current. The plan itself is `docs/build-plan.md`; the working rules are in `CLAUDE.md` at the repo root.

The source is the approved plan, which includes the founder's Revisions 2, 3 and 4, the core rules and the decisions log. Where they differ, the newest revision wins: Revision 4 over 3, 3 over 2, and 2 over the original plan.

**Status key**
- ✅ Done and running on the G57.
- 🟡 Partly done (what is missing is written beside it).
- 🔨 Being built now.
- ⬜ Not started.

**Last updated:** 8 Dec 2026, 9 pm.

> **Overall: about 38% of M1.** The new look, two-hand tracking, the hand cursor, Cinema, two games or experiences, the penthouse Home furnished in every direction, and the interaction engine (gestures, grab, throw, haptics) run on the phone. Multitasking, voice, the recorder, onboarding and the phone-apps window are not built yet.
>
> **On git (`main`):** the furnished Home and the interaction engine, on top of `f67a66c`. 171 EditMode tests pass. **Open:** Home drops from 60 to 45 fps once the phone runs hot (lane A is on it).

---

## Team board

How to join (details in `CLAUDE.md`):
1. Pull `main` and read this file, `docs/build-plan.md` and `docs/design.md`.
2. Take an **open** lane: write your name and branch in its row, commit only that change to `main` and push it straight away.
3. Work on your branch (`lane/<letter>-<short-name>`), and update your lane's rows below after every step.
4. Finished work goes to `main` through a pull request when it is stable (tests pass, it runs on a phone without exceptions). The founder approves every merge.

| Lane | Scope (rows below) | Owner | Branch | Status | Notes |
|---|---|---|---|---|---|
| A | Interaction engine (R8), Home look and speed (R5.1a), hand camera and hand gates (R2), Cinema | Account 1 | `main` | 🔨 | Owns StereoBuilder, HomeScene and WorldBuilder edits for now. Next: 0.5× wide camera for hands, Home holding 60 fps when the phone is hot, direct touch, prop game |
| B | Marketplace: packs, store, Calm and Space packs (R11) | Account 1, marketplace session | `worktree-packs` | 🔨 | Pack system (77 tests) and Calm logic (35 tests) ready; waiting for the founder's OK to merge |
| C | Multiplayer: rooms, presence, voice, VRverse (R12) | Account 1, multiplayer session | `multiplayer` | 🔨 | Design and foundation |
| D | Multitasking windows: bars, focus mode, throw to close (R9.1–R9.4), Home "Windows" (shell 23) | **open** | | ⬜ | New code in `BombayBlues/Scripts/Windows/`; touches BBShell (hot file) |
| E | Voice (R3: "Hey Bombay", `BBCommands` registry) and off-head / "Welcome back" / saved place (R1.1–R1.4) | **open** | | ⬜ | sherpa-onnx (Apache-2.0); ask before downloading the models |
| F | Screen recorder (R4) and the Phone apps window with the DRM hand-off (shell 21, R7) | **open** | | ⬜ | Mostly Java in `BBBridge.androidlib` behind `IPlatform` |
| G | Onboarding on the phone and in the headset, recovery screens, Settings pages, hidden Diagnostics (shell 7–17, 24b, 26–27, 37–47) | **open** | | ⬜ | Recovery screens need the hands-not-seen and camera-denied states from lane A |
| H | Content: Penalty Shootout, Memories, environment picker (R5.4), Portal and AR experiences (R6.2) | **open** | | ⬜ | Rooms must be rich in every direction (design.md 3.2a) |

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

## Revision 4: marketplace and multiplayer (newest founder ask)
Founder, 8 Dec: "not all apps have to be built on the device: they can be downloaded as required" and "we would be hosting multiplayer apps: VRverse, multiplayer games and apps". This replaces the original plan's "not in v1: online multiplayer and the marketplace". Third-party libraries are fine as long as they are free.

| # | Item | Status |
|---|---|---|
| R11.1 | Pack system: apps and experiences download when you want them, signed and checked before they run | 🔨 Built in its own branch with 77 tests; waiting for your OK to merge |
| R11.2 | Store in Home: browse, download (size shown first), update, remove | ⬜ |
| R11.3 | First downloadable packs: Calm, then Space | 🔨 Being built in the marketplace session |
| R12.1 | Multiplayer base: rooms, people's presence and voice, shared objects | 🔨 Being designed and built in its own session |
| R12.2 | VRverse: a shared social space | ⬜ |
| R12.3 | Hosting multiplayer games and apps | ⬜ |

## Revision 3: interaction, multitasking, wow

| # | Item | Status |
|---|---|---|
| R8.1 | Two hands tracked at once (gate: both hands at 20 or more updates a second, one hand at 25 or more) | 🟡 Both hands tracked and shown (a hand model per hand, hand-over between them). With no hand in view the finder now looks 6–7 times a second (was 2). The speed gate is not measured with hands in view yet. |
| R8.2 | Gestures for both hands: pinch, pinch-hold, pinch-drag, two-hand scale/rotate, grab (fist), throw, point, palm-up menu, palm-hold recenter, thumbs-up, swipe | 🔨 Grip, fist, point, thumbs-up, swipe and double pinch for both hands are now in the app; being checked on the G57. Pinch, pinch-drag and palm work. Two-hand scale/rotate is still to do. |
| R8.3 | Direct touch: a fingertip presses a near screen; grab a screen's bar to hold and move it | ⬜ |
| R8.4 | Props: `BBGrabbable` follows the hand and keeps its speed when let go; held sword or blaster; haptics and sound on every contact | 🔨 Grab (grip or pinch), hold, trigger and throw are in the app, with phone haptics. CardboardXR's grab rig, placed cubes and anchors are deleted (rule 5). The sword or blaster game is still to do. |
| R8.5 | Hands drawn like Meta's (soft outline, ray, pinch ring, glow on pinch) | 🟡 Both hands drawn, a thin ray to the cursor, the rim warms on pinch; the pinch ring is still to do |
| R8.6 | Two hands, one cursor, no conflict: the cursor follows the hand from a virtual shoulder; the other hand shows a faint dot; a fresh pinch with the other hand takes the cursor | ✅ Built and on the phone; to be checked with hands in the headset |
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
| R2 gates | 25 or more updates a second, 100 ms or less from hand to cursor, over 95% of 40 targets hit | ⬜ Not measured with a hand in view yet |
| R3 | Voice: "Hey Bombay" wake word (sherpa-onnx), every action in a `BBCommands` registry, a build test that fails if any action has no phrase, voice orb, captions | ⬜ |
| R4 | Screen recorder: MediaCodec to the Gallery, 16:9 or 9:16, 30/60 fps, mic on/off, no time limit | ⬜ |
| R5.1 | Home that looks like a product: penthouse over Marine Drive at night, in the rain | ✅ |
| R5.1a | Home rich in every direction (design.md 3.2a, founder 8 Dec): coffered ceiling with downlights, patterned rug, sofa, lounge chairs, coffee table, plants inside and on the terrace, shelves of books, a credenza with candles and framed art, globe pendants. Six-direction screenshots in `reports/screens/home/` | 🟡 Built and on git. 60 fps while the phone is cool, but 45 fps after about 3 minutes once it runs hot (thermal status 2–3, skin 45 °C). Being fixed |
| R5.2 | Curved launcher with real artwork, clock, dock | ✅ |
| R5.3 | Anti-slop rules in `design.md`, our own palette and typefaces | ✅ |
| R5.4 | Environment picker (more Homes) | ⬜ |
| R6.1 | "Your room" Home (passthrough) | 🟡 A toggle exists; it needs ARCore 6DoF |
| R6.2 | Portal into Marine Drive; Balloon Pop in your room; cinema screen pinned to your wall | ⬜ |
| R7 | OTT: a clean "watch on your phone" hand-off when an app blocks VR | ⬜ (comes with the phone-apps window) |

## M1 content and experiences

| Item | Status |
|---|---|
| **Cinema:** curved Large or IMAX screen, your phone's videos, 3D side-by-side/top-bottom, 180° and 360° video, lights down, screen light on the room | 🟡 In the app and running; not yet watched in the headset |
| Cinema bundled film (Sintel trailer, CC BY) | ✅ |
| **Skyline Pop:** a balloon game you pop by hand | ✅ |
| **Escapes:** Monsoon Ghats, Starlit Beach, Himalaya Sunrise | ✅ |
| Penalty Shootout | ⬜ The stadium artwork is ready |
| Memories (gallery wall) | ⬜ |
| Old CardboardXR Video demo deleted (rule 5) | ✅ |

## M1 shell

| # | Item | Status |
|---|---|---|
| 1–6 | Name, app id, no Unity splash, icon, intro | ✅ |
| 7–13 | Onboarding on the phone: welcome, language, age and terms, permissions asked just in time, device check, headset QR, "slot your phone" | ⬜ |
| 14 | Countdown that sets "forward" | ✅ |
| 15–17 | World build-in, hands tutorial (branched by what the phone can do), reward game | ⬜ |
| 18–19 | Environment and ambient sound | ✅ |
| 20 | Our menu: Library, Explore, Settings | 🟡 Launcher and category pages work; the Settings pages are a short list; Explore is not built |
| 21 | **Phone apps window** (Accessibility overlay, See + Touch, DRM hand-off) | ⬜ |
| 22 | Dock | ✅ The battery, Wi-Fi and heat readouts are missing |
| 23 | Windows: move, resize, recenter | ⬜ (this is R9) |
| 24 | Toasts | ✅ |
| 24b | Recovery screens (camera denied, hand not seen, hot phone, offline…) | ⬜ |
| 24c | Full state model on every control | 🟡 |
| 25 | Hand cursor: One Euro filter, pinch lock, sticky targets | ✅ |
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
- **Multiplayer and VRverse** (separate session, Revision 4). It designs and builds the multiplayer base in its own branch.

## Build order from here
1. ✅ Cinema into the app, old Video demo deleted, everything committed and pushed (`f67a66c`).
1a. 🟡 Home furnished in every direction (your feedback): built and committed; holding 60 fps when hot is still open.
2. 🔨 R8: two hands, gestures, direct touch, props (with a prop game, e.g. sword or blaster). The engine is in the app; direct touch and the prop game are next.
3. R9: windows with their own bars, focus mode, throw to close.
4. R1: off-head detection and "Welcome back", deliberate recenter, saved place.
5. R3: voice ("Hey Bombay" plus the `BBCommands` registry).
6. R4: screen recorder.
7. Phone-apps window (Accessibility overlay).
8. Penalty Shootout and Memories.
9. Onboarding, recovery screens, Settings pages, Diagnostics.
10. Full check against this file, then the final report: everything that is in, the shortcuts and the downsides.

## Known shortcuts and downsides (so far)
- The panoramas are upscaled from Codex output with Lanczos (no AI upscaler). They are soft up close.
- No live weather.
- Home has about 160k triangles, a little over its 150k budget; props are reduced from Poly Haven's originals (up to 176k triangles a plant). Frame rate on the G57 decides whether more is cut.
- "Your room" needs ARCore.
- With the camera on, the display runs at 60 Hz (an Android rule).
