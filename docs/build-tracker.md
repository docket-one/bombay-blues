# Bombay Blues v1: build tracker

This file is the plan, checked against what is actually built. It is updated after every step.

The source is the approved plan, which includes the founder's Revisions 2 and 3, the core rules and the decisions log. Where they differ, the newest revision wins: Revision 3 over Revision 2, and Revision 2 over the original plan.

**Status key**
- ✅ Done and running on the G57.
- 🟡 Partly done (what is missing is written beside it).
- 🔨 Being built now.
- ⬜ Not started.

**Last updated:** 8 Dec 2026, evening.

> **Overall: about 30% of M1.** The new look, hands at 30 fps, two games or experiences, and the penthouse Home all run on the phone. Most of the interaction engine, multitasking, voice, the recorder, onboarding and the phone-apps window are not built yet.
>
> **Not on git yet:** everything since commit `7379da0`. That covers the new look, the hands and the experiences. It goes up with the next stable build.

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

## Revision 3: interaction, multitasking, wow (newest founder ask)

| # | Item | Status |
|---|---|---|
| R8.1 | Two hands tracked at once (gate: both hands at 20 or more updates a second, one hand at 25 or more) | ⬜ Today one hand is tracked. With no hand in view, the hand finder only checks 2 frames a second, so picking up a raised hand takes up to 0.5 s. To fix. |
| R8.2 | Gestures for both hands: pinch, pinch-hold, pinch-drag, two-hand scale/rotate, grab (fist), throw, point, palm-up menu, palm-hold recenter, thumbs-up, swipe | 🟡 Only pinch, pinch-drag and palm work today |
| R8.3 | Direct touch: a fingertip presses a near screen; grab a screen's bar to hold and move it | ⬜ |
| R8.4 | Props: `BBGrabbable` follows the hand and keeps its speed when let go; held sword or blaster; haptics and sound on every contact | ⬜ |
| R8.5 | Hands drawn like Meta's (soft outline, ray, pinch ring, glow on pinch) | 🟡 A hand mesh and cursor exist; the glow and pinch ring polish is still to do |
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
| R5.2 | Curved launcher with real artwork, clock, dock | ✅ |
| R5.3 | Anti-slop rules in `design.md`, our own palette and typefaces | ✅ |
| R5.4 | Environment picker (more Homes) | ⬜ |
| R6.1 | "Your room" Home (passthrough) | 🟡 A toggle exists; it needs ARCore 6DoF |
| R6.2 | Portal into Marine Drive; Balloon Pop in your room; cinema screen pinned to your wall | ⬜ |
| R7 | OTT: a clean "watch on your phone" hand-off when an app blocks VR | ⬜ (comes with the phone-apps window) |

## M1 content and experiences

| Item | Status |
|---|---|
| **Cinema:** curved Large or IMAX screen, your phone's videos, 3D side-by-side/top-bottom, lights down, screen light on the room | 🔨 Code written; being put into the app and tested now |
| Cinema bundled film (Sintel trailer, CC BY) | 🔨 Downloaded |
| **Skyline Pop:** a balloon game you pop by hand | ✅ |
| **Escapes:** Monsoon Ghats, Starlit Beach, Himalaya Sunrise | ✅ |
| Penalty Shootout | ⬜ The stadium artwork is ready |
| Memories (gallery wall) | ⬜ |
| Old CardboardXR Video demo deleted (rule 5) | ⬜ After Cinema works |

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
- **Mini-app marketplace evaluation** (separate session). Your Quest app list is being sorted into import, build or skip, with a cloud-download design for the mini apps and a list of problems to resolve before building. It writes to `docs/marketplace/`.

## Build order from here
1. Cinema into the app → build → test on the G57 → delete the old Video demo → **commit and push everything so far**.
2. R8: two hands, gestures, direct touch, props (with a prop game, e.g. sword or blaster).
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
- One hand tracked today.
- "Your room" needs ARCore.
- With the camera on, the display runs at 60 Hz (an Android rule).
