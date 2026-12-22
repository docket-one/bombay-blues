# Decision log

Founder decisions and the facts behind them, newest first. A decision changes here (and in `docs/design.md`
when it's a design rule) before the code does.

## 2026-12-21 — Browser inside the headset
Founder: "build proper browser and functions". This replaces the earlier "no browsers" rule for our own
in-headset browser (Android WebView, HTTPS only). Its window moves and resizes by pinch, like other windows.

## 2026-12-21 — Android Vision's pinch detector, for trial
Founder: "please use androidvision - controls are better than what you give me". Its PinchDetector decides when a
pinch closes and opens on Android QA builds. It is GPL v3: an app that contains it can't be published closed, so
StereoBuilder refuses it outside `.qa` app ids. OPEN before release: another licence from its author, or delete the
folder and ship BBPinchIntent, our own recognizer. The aim (midway between thumb and index) and the resizing are our own code.

## 2026-12-11 — Hands in every mode, VR and XR
Founder: "i should have hand gesture access in all modes, VR and XR". The hand cursor and every gesture work the same in
3DoF, 6DoF, "Your room" and AR experiences (design.md 6). Found the same day on the G57: ARCore tracks in a lit room,
but hands stop in 6DoF, so "Your room" can only be left by head-aim. Plan R13.5.

## 2026-12-10 — CardboardXR's 6DoF, XR and apps come back (Revision 5)
Founder: "please check if this is integrated properly. It has a different mechanism of control and visuals from what we have built: 1. more accurate 6dof control - inertial slam over gyro 2. XR capability 3. multiple applications like games, hand sketch, interative cubes and all". The check found the 6DoF code in our app but off everywhere, the room features half kept, and four
apps deleted in M1. Plan R13: a G57 spike first; then the XR foundation, and Air Paint, Cube Sandbox, Orb Rush and Portal
rebuilt in our look and input (not restored as they were). "Home runs in 3DoF" (8 Dec) stands until the spike shows ARCore
tracking in the viewer with hands at 25 updates a second or more and a steady 60 fps; then Home goes 6DoF, with 3DoF as the
automatic fallback.

## 2026-12-08 — iOS: minimum version and launch order
Founder: "ok to both". Android launches first (the phone-apps headline works there); iOS follows as the
VR-world version without phone apps, said plainly on its store page. Minimum iOS version: iOS 16.

## 2026-12-08 — Wake word, Home tracking, artwork
- Wake word: **"Hey Bombay"** (on-device). Every feature is reachable by voice (founder: "100% of our features should be accessible with voice").
- Home runs in **3DoF**; 6DoF (ARCore) only in experiences that need walking or room surfaces. Reason: in the first build ARCore barely tracked and took the camera and CPU from the hands.
- All artwork is made by Codex to our brief (founder: "this should never be a question"). No sparkle/AI star, no default icons.

## 2026-12-08 — Phone apps window: how our view stays on top (DECIDED: Accessibility)
**Decision (founder, 8 Dec): "ok accessibility is fine for android".** Android uses option A: one guided
Accessibility switch gives both See (our VR view drawn over the shared app) and Touch (pinch taps and
scrolls the app). The Play accessibility declaration is required. iOS has no equivalent (no drawing over
other apps, whole-screen capture only, no input into other apps), so on iPhone the right window is the
context window and there is no phone-apps feature.

Background:
**Fact found while porting the probe:** a shared app only draws while it is in front, so opening it puts
Android's window for that app above Bombay Blues, and Unity stops drawing once its own screen is covered.
On the G57 the mirror worked because the probe drew the VR view from an **accessibility overlay** above
the app (memory: G57 test results). So "See needs only Android's share prompt" was wrong: watching a phone
app in VR also needs our view drawn over it, which Android allows only through one of two one-time
switches:

| Option | Switch the user turns on once | Pinch-to-tap | Notes |
|---|---|---|---|
| A. Accessibility overlay (what the probe proved) | Accessibility: "Bombay Blues" (~20 s, deep link + our guide) | Yes, same switch | One switch for See and Touch. Play needs the accessibility declaration (already drafted for Touch). |
| B. "Display over other apps" for See, Accessibility for Touch | Display over other apps (~10 s) | Only with the second switch | Two switches for the full feature. Not yet tested on the G57. |

**Either way, Unity has to draw inside that overlay while a phone app is open.** That isn't something
Unity does out of the box: it needs a spike that moves the Unity view into the overlay window and keeps
the player running while its activity is in the background (the same trick live-wallpaper plugins use).
If the spike fails, the fallback is the probe's way: a native stereo view of the app alone (no Home
around it), with hands still working through the camera service.

## 2026-12-08 — OTT (Netflix, Prime, Hotstar)
Founder: "if the result is poor - the fallback is to be honest and tell this app blocks it". One-eye
Freeform is tested (Netflix plays in a Moto Freeform window); the picture through the lens is still to be
judged. Default: "This app blocks VR. Watch it on your phone".

## 2026-12-08 — The hand is the cursor
Founder: "instead of navigation of menu by moving my head - i will always prefer to open camera and control
by hand (hand becomes a cursor)". Hand ray + pinch is the primary input; head-aim + tap takes over
automatically after 0.5 s without a hand. design.md section 6.

## 2026-12-08 — 60 Hz with the camera on
Hands and 6DoF stay on at a steady 60 Hz (Android's limit while the camera runs); 120 Hz returns when the
camera is off.

## 2026-12-08 — Design artifacts from Codex
Founder: "use codex for design artifact for the app". Logo, icon, mockups and illustrations are made by
Codex, briefed with design.md (`docs/codex-prompts/`).

## 2026-12-08 — Home is the monsoon penthouse (Bible V3)
Founder: "i am expecting a major change in the app", with the Visual Product Bible V3. Home is now a warm
penthouse lounge with a curved rain-streaked window onto Marine Drive at night (Codex panorama, upscaled to
4096 x 2048), a 4 x 2 launcher of Codex tiles at 2 m, a clock on the wall and the dock. Built from code on
every build (HomeScene), so fixes always reach the next build. The old "Bombay Night" sky and the two
windows are deleted.

## 2026-12-08 — Hands: LiteRT on the GPU, Camera2 at 30 fps, in 3DoF too
Measured on the G57: the palm detector and landmarker run in about 11 ms each on LiteRT's GPU delegate
(37 ms on 4 CPU threads, 50 ms in Unity Inference). The phone camera runs through our own Camera2 bridge
held at 30 fps (WebCamTexture gave about 15 in dim light). Home is 3DoF, so hands now run in 3DoF from the
phone camera and in 6DoF from ARCore's images, one pipeline. Hands no longer force 6DoF on.

## 2026-12-08 — Meta-style hands
Founder: "hand should be like meta hand". Hands are drawn as the XR Hands sample's skinned hand mesh with
our shader (soft fill, bright rim, fading at the wrist, amber on pinch), replacing the joint lines.

## 2026-12-08 — Two-hand interaction engine, multitasking windows (Revision 3)
Founder asked for strong two-hand interaction (gestures, touching and holding screens, game props like a
sword or blaster), multiple screens with a focus mode at least 1.5x larger, per-window controls (volume,
minimise, close) and throwing a window away to end it. Planned as R8 (BB Interaction engine) and R9
(BBWindow); see the plan.

## 2026-12-08 — Sound made in code
Rain, the city, surf, wind, balloon pops: synthesised as they play (BBAmbience, SkylinePop), so there are
no audio files to license, download or ship.
