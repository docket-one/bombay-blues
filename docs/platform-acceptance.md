# Platform acceptance log

This log covers the modular APK series on Moto G57 Power. A compile or an Editor test is not a real interaction trial. Production readiness requires the remaining tests on Android and iOS independently.

## Store

| Requirement | Observed | Outstanding |
| --- | --- | --- |
| Small default installation | APK inspection found Core and Home, no optional scene bundles, movie or MiDaS model. | Report expanded install space and release download size separately. |
| Catalogue and independent installs | A signed index on the local QA server published seven choices. The phone fetched Beach and Mirror. | Production hosting, authenticated operations console, cloud saves and entitlements. |
| Installed library and offline return | A subsequent cold start with USB forwarding removed loaded both signed products. | Exercise every entry through gaze, hand and controller paths. |
| Verification and incremental versions | Python tests cover rejected signatures, immutable digest reuse, failed publication and range transfers. | Measure device interruption, shared dependency removal, restart, downgrade and corrupt object recovery. |
| Product details | Cover art, description, install status, total MB and progress. | Display remote preview screenshots and trailers, remaining storage and clearer shared-file savings. |
| Remote updates | Known route files can change independently. | New routes still need runtime registration. Add manifest compatibility tests for Unity and texture formats, entitlement revocation, rollback and regional CDN staging. |

## Universal input

| Requirement | Implementation | Acceptance gap |
| --- | --- | --- |
| Hands and head | Existing gyro and hand ray, shared pinch arbitration, head dwell with fill and colour progress. | Lighting, occlusion, left-handed, motion, permission denial, accidental activation and comfort measurements. |
| Controller-first | Unity gamepad detection, cancellation of a pending pointer press, hand suppression, long Select for Quick settings and short Select for Home. | Test connection changes, supported remotes, focus navigation, input remapping and held objects with physical devices. |
| Shared interaction | Home, Library, Store, app panels and ScreenSnap use the shared UI. | Complete two-hand scaling, grip poses, swipes, dominant hand, sensitivity, window positioning and per-product capability declarations. |
| Setup and headsets | Android capture must be explicitly authorized through system UI. | Prove a pre-mount workflow with no need to remove the phone during playback. Do not assume all viewers expose the camera. |

## Mirror

The user reported YouTube failed and required manual task switching. The phone log confirms the consent selector started YouTube, projection began and Bombay Blues became active later. This does not show whether video frames were blocked, stopped, or rendered. The first run fails the mounted-use requirement.

The Theatre follow-up requests the existing activity stack once. The later Live headset option deliberately keeps the source activity foreground and uses a separate non-focusable GPU overlay. The installed build preserves all 370 Unity assets and native library entries from the timed APK. The Moto Adreno 710 driver compiled and linked the new shader in an offscreen EGL test.

On 18 December the user confirmed both views appeared and continued moving in Live headset on the Moto G57 Power. The selected source was visible. The first 20 complete reporting windows at 1440 x 648 delivered 2,431 frames in 60.276 s (40.3 transport fps), excluding the initial zero-duration sample. Two earlier short trials logged headset closure. A separate Theatre trial reported the source hidden and only three frames. Use Live headset for foreground playback.

One live sample showed 558,941 KB process PSS, thermal status 1, skin 38.112 �C, battery 33 �C and 95% charge on USB. This measures neither battery drain nor sustained thermal performance. Frame counts measure texture updates, not distinct source images or end-to-end latency. No screen or audio samples were saved. The test did not identify the source app. YouTube, specific games, controller input, audio, optical alignment and long sessions need separate checks. Run `python -B unity/Tools/mirror_status.py` for numeric counters. APK SHA-256 `f180880852ce80e9789c7be23ebab424715dad453d0ce3c3956c5e50c6f58019`.

Outstanding checks include portrait and landscape resizing, notification stop, permission denial, task switching, background pause, thermal load, lag, battery, source audio and controller behaviour. Treat protected sources as unsupported. Shared screen transmission, participant invitations, host control, voice and connection recovery have no live approval.

## ScreenSnap

Only Home and the three signed scenic routes are allowlisted. Permission, sensitivity, performance, coherent output, eye-specific content and passthrough gates can reject an otherwise eligible view. Unknown routes, Cinema, Mirror and personal media are blocked. There is no media upload. Local sharing requires user action. The local capture directory is separate from store receipts and objects.

| Trial | Result |
| --- | --- |
| First Android run | Wrong background and five frames in 3.022 s. Rejected. |
| Direct buffer and camera clear correction | Inspected the phone JPEG and a decoded H.264 frame. One correctly oriented star field with no second eye, lens borders or recording controls. The phone was aimed upwards. 530 frames in 29.625567 s at 1280 × 720. Failed duration and capture frame rate. |
| Timed Android QA, 30 s | Offline. FFprobe measured exactly 30.000000 s and 872 H.264 frames at 1280 × 720, averaging 29.07 fps. Frame timestamps increased throughout. Longest interval 66.74 ms. Unity reported 58.3–58.7 fps in the five interior samples. Inspected the snapshot and first, middle and last movie frames. All show one upright view of the stars with no headset borders. A stationary phone cannot establish motion handling. |
| Interrupted trial | Android thermal status reached 3 on the next run. The tester sent the app to the background. A 1.130822 s, 28-frame H.264 clip decoded successfully and appeared in Captures after resume. This is an interruption test only. The test runner now checks heat before launch and suspends the test at status 3. Automatic in-player thermal safeguards still need work. |
| Timed Android QA, 60 s retry | After cooling, the phone saved a 60.000000 s clip with 1,751 frames at 1280 × 720, or 29.18 fps. The 120-second test was deferred because the phone was locked or in use. |
| Input and policy tests | 234 Unity EditMode checks passed, including five capture-policy cases and cancellation without click. |

Use a fresh directory per run. `python -B unity/Tools/check_platform.py ../qa-30 --offline --seconds 30` assumes Beach and Mirror have already been installed. Also run with 60 and 120. The script checks codec, dimensions, decoding with the original demux time base, and duration within one millisecond. Inspect every capture visually, including a deliberate pan, and report measured values even when the smoke test returns success.

Remaining tests include stop early, low storage, interruption, thermal throttling, participant privacy, sensor loss, sharing, persistence after removal and native iPhone trials. Recording is silent. App audio, consented voice, preview thumbnails, filtering, multiple selection, detailed metadata and cold-start recovery of interrupted files remain open. Device playback and capture tests must be repeated with the headset mounted.

The 30-second run had 96% battery throughout while USB powered. Sampled skin temperature was 43.91–44.85 °C, battery temperature 35–36 °C, and process PSS 490,626–549,881 KB across the run including Home and the Mirror menu. During the clip, memory was around 524,000 KB PSS. There is no controlled unplugged battery measurement or incremental encoder memory isolation. These measurements do not describe live projection or prove sustained headset performance.
