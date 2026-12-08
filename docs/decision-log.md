# Decision log

Founder decisions and the facts behind them, newest first. A decision changes here (and in `docs/design.md`
when it's a design rule) before the code does.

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
