# Known limitations

Hard walls we hit, said once and honestly. Each row says what the user sees, why, and what we do about it.
Updated with every build (plan: "Lightweight product documents").

| # | Limitation | Why | What the user gets | Status |
|---|---|---|---|---|
| 1 | Netflix, Prime, JioHotstar and banking apps can't play inside VR | They mark their video as protected (DRM). Android hands any capture a black frame, and DRM pixels can't be warped for the lenses. | "This app blocks VR. Watch it on your phone": opens the app on the phone. | Open problem. Only fixable through partnerships, which are excluded. One-eye Freeform tested on the G57 (Netflix plays); founder still to judge it through the lens. |
| 2 | 60 Hz while hand tracking or 6DoF is on | Android holds the display at 60 Hz whenever the camera runs (measured on the G57; CardboardXR `KNOWN_ISSUES.md`). | Steady 60 fps with a low-latency head pose. 120 Hz comes back by itself when Hands is off and the experience needs no camera. | Accepted (founder, 8 Dec). |
| 3 | Android's "share an app" prompt appears every session | Android requires consent for each screen-capture session; skipping it needs developer mode, which is rejected. | One prompt when Phone apps is first opened in a session, with our guide beside it the first time. | Accepted. |
| 4 | The hand must stay in the camera's view | Phone cameras see about 64° x 50°; the hand has to be roughly in front of the face, not resting low at the chest. | The cursor fades near the edge; after 0.5 s without a hand, head-aim plus tap takes over with a toast, and the hand cursor comes back on its own. | Accepted; relative gain keeps the arm movement small. |
| 5 | No whole-phone mirroring | Capturing the whole screen also captures our own VR view: an endless mirror loop (tested). | Phone apps open one app at a time. | Accepted. |
| 6 | Phone apps need our view on top of the shared app | A shared app only draws while it is in front, so Android puts it above Bombay Blues. On the G57 the mirror worked only from an accessibility overlay drawn above the app. | A one-time switch (Accessibility, or "Display over other apps") before the first phone app opens. | Open: founder to choose; see `decision-log.md`. |
| 7 | No iPhone phone-apps window | iOS doesn't let one app capture or control another. | The right window becomes the context window (Now Playing, downloads, detail). | Accepted ("parity of intent"). |
