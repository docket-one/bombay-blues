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

### Live Cinema, 18 December 2026

The Android QA player reuses ten downloaded SharedHall meshes with 57,892 triangles and renders both eyes with a depth buffer. The Moto G57 Power loaded the saved back row. The first live trial confirmed playback. Frame delivery continued through a portrait resize and back. Over 20.042 seconds the phone delivered 1,189 stereo draws and 992 new rotation samples. Six full transport windows delivered 693 frames in 18.164 seconds. A sample showed 587,994 KB process PSS, skin 43.006 degrees C, thermal status 2, USB power and 94% charge. The user reported the room upside down and tracking reversed. That trial failed orientation acceptance.

The correction maps landscape-left screen right to device negative Y and screen up to device positive X. It locks the physical mount from gravity. Run unity/Tools/HallPoseTest.java alongside BBHallPose.java to check both mounts, all display rotations, yaw, pitch, roll and re-centring. On the installed corrected APK (SHA-256 8b4fa79322a2803a49f78c5c0c0acf821504cebbe2258f8abf6580cefd6c72fc), a moving synthetic grid and scripted views of the front, side, rear and ceiling rendered upright in both eyes. To repeat, cold-start the debuggable QA app with Mirror installed and launch extras `--ei demo 6 --ei dof 3 --ez qaHall true`. Use Android Back to leave the chart. This check uses no MediaProjection permission and cannot verify physical movement.

The corrected live test started at 15:32:41 local time. The user confirmed upright orientation, correct head tracking and continuous playback. Android reported the selected app visible. The renderer delivered 894 stereo draws in 15.015 s (59.5 per second) and received 743 new rotation samples. Six complete 1440 x 648 transport intervals delivered 690 frames in 18.111 s (38.1 per second). The user closed the viewer after 18.4 seconds. A live sample measured 623,765 KB process PSS, thermal status 1, 42.995 degrees C skin temperature and 94% battery on USB. The app was not identified. These counters do not verify specific YouTube or game compatibility, audio, controller input, end-to-end latency or long-session thermal stability.

The earlier player exceeded the Unity Input System budget with 5,242,952 bytes of gyroscope events after backgrounding. Native fusion now uses its own sensor stream without a duplicate Input System gyro. Fallback sensors stop on pause and resume with Unity. The error did not recur after the tested short returns. Repeat with sustained playback before claiming long-session stability.

### Live Cinema touch and lighting update

APK SHA-256 b99cb1eabf95dedb6702e028147e06e846069fe64d1d0f7fbdceed95b3c5ecf1. The prior viewer treated any short release as exit. Single taps and swipes now leave the viewer open. The lighting pass tones the auditorium's oak toward blue-black with a cool reveal near the projector screen. The Unity Cinema scene itself is unchanged. The Moto synthetic chart continued rendering after a tap and swipe. Four scripted views verified the darkened walls, seats, star ceiling and front screen.

In a live session the user confirmed taps and returning to Cinema worked. Android logged two cycles between Phone controls and Cinema restored within a single running session, with source frames continuing. Leaving the selected application can still end sharing.

### Screen curvature

The Cinema controls now offer Screen, Curve and 360 degrees. Curve keeps the viewer in the dark auditorium. It maps the fitted per-eye width along a 60-degree arc of a vertical cylinder and preserves height, without latitude mapping or inferred stereo packing. The initial 32-degree curve was too subtle in the user trial. Curve now also brings the centre 16 percent closer and keeps the lower edge at least 0.30 m above eye height. Legacy half-sphere playback is removed. The nominal 20.70 m by 11.64 m surface measures about 935 inches diagonally. On the full-width curve the edges come forward about 2.65 m from the centre of the curved surface. The cylindrical bend is distinct from the viewing angle. Flat mode spans approximately 90 degrees from the back seat and 96 from the middle in plan view. The equivalent curved values are approximately 117 and 125 degrees. These are geometric estimates before optical clipping.

The initial 32-degree Unity runtime build was installed and verified against SHA-256 6bf8c21c2b93f584ba81e764bac5872dc29b492ff649ef7893ef80d7a90e6851. All 238 EditMode tests passed, including curve arc length, vertical lines and UV coverage for 16:9, 2.39:1, 4:3 and 9:16. The Android Unity chart in the installed Mirror scene logged 130 vertices and aspect 1.777778. With the fixed level QA camera the upper portion of the large screen extends above the lens. The native Live Cinema chart used the cylindrical projection and showed the screen and seating at a 23-degree elevated view. These are synthetic tests. The user tested the initial curve. The current larger curve needs separate verification.

### Enlarged screen and blank-picture notice

Android QA APK SHA-256 bc20847fdb886ea372a48e4279a1d844b27eec8267118edcba8ae42a67ed8f24, 199,135,005 bytes. The Unity rebuild passed all 238 EditMode tests. The final change added the Android notice through the generated Gradle project. The Moto rendered both shapes from the same back-row camera with the enlarged curve covering a visibly wider area. A landscape setup check confirmed both radio buttons in the top row. The live two-finger gesture and subjective comfort of this larger shape still need a headset trial.

On a debuggable QA device with Mirror installed, add `--ei demo 6 --ez qaHall true --ez qaBlank true` for the synthetic blackout test. The chart is black for 13 seconds in each 20-second cycle. On the Moto both eyes showed the possible-protection message over the blank screen and the moving chart returned without a restart. This test does not involve a streaming subscription or assert that any service can be identified.

### Previous head-locked player

The user reported YouTube failed and required manual task switching. The phone log confirms the consent selector started YouTube, projection began and Bombay Blues became active later. This does not show whether video frames were blocked, stopped, or rendered. The first run fails the mounted-use requirement.

The Theatre follow-up requests the existing activity stack once. The later Live headset option deliberately keeps the source activity foreground and uses a separate non-focusable GPU overlay. The installed build preserves all 370 Unity assets and native library entries from the timed APK. The Moto Adreno 710 driver compiled and linked the new shader in an offscreen EGL test.

On 18 December the user confirmed both views appeared and continued moving in Live headset on the Moto G57 Power. The selected source was visible. The first 20 complete reporting windows at 1440 x 648 delivered 2,431 frames in 60.276 s (40.3 transport fps), excluding the initial zero-duration sample. Two earlier short trials logged headset closure. A separate Theatre trial reported the source hidden and only three frames. Use Live headset for foreground playback.

One live sample showed 558,941 KB process PSS, thermal status 1, skin 38.112 °C, battery 33 °C and 95% charge on USB. This measures neither battery drain nor sustained thermal performance. Frame counts measure texture updates, not distinct source images or end-to-end latency. No screen or audio samples were saved. The test did not identify the source app. YouTube, specific games, controller input, audio, optical alignment and long sessions need separate checks. Run `python -B unity/Tools/mirror_status.py` for numeric counters. APK SHA-256 `f180880852ce80e9789c7be23ebab424715dad453d0ce3c3956c5e50c6f58019`.

Outstanding checks include portrait and landscape resizing, notification stop, permission denial, task switching, background pause, thermal load, lag, battery, source audio and controller behaviour. Treat protected sources as unsupported. Shared screen transmission, participant invitations, host control, voice and connection recovery have no live approval.

## Input and playback regression checks

The wearer confirmed the restored viewing distances. Gesture reliability remains open. Check short pinches on a button while changing from pointing to pinching. The last visible control ray may be reused for 120 ms only on the same hand and if the same control still receives the ray. Dragging requires movement in two distinct tracker results. A pointing pose must never carry a panel as a grip.

On Home use the D-pad to move between visible buttons, A or right trigger to activate, B to dismiss the active panel, and the shoulders to page through lists. Turn the head more than 12° to resume head aiming. Check reconnection and Quick Settings or ScreenSnap focus with a physical controller.

For Immersive playback, check pause during a moving shot, resume, seek and switch source. A paused picture requires its own depth sample. The Android filter trims the outer 2% of sampled depths at each end to keep isolated extremes from changing the entire stereo range. A flat or invalid map contributes no parallax. Test the filter with `unity/Tools/DepthFilterTest.java` and the production `DepthFilter.java`. This does not exercise the headset optics or external Live Cinema renderer.

## Window interaction checks

Check with the phone mounted and both eyes open. Home tiles should stay at 2 m, the dock at 1.1 m outside Cinema, and the Cinema and Mirror library at 0.78 m. The 0.48 m fingertip press depth is an input threshold only.

| Input | Expected behaviour |
| --- | --- |
| Aim and pinch | The lifted dot follows the active hand. Release a short pinch over a tile to open it once. |
| Point and press | With the index finger extended toward a button, start at least 5 cm short of the press depth. Push forward and retract. A sideways pass should not activate the next button. |
| Pinch and drag | Hold and move a Home tile, Quick Settings, ScreenSnap panel or Cinema library. The panel moves at fixed radius. Releasing after a drag does not click. On the Cinema timeline, drag to preview a position and release to seek. |
| Grip and fist | Grip a blank panel area to carry it. Make a fist or release the grip to place it. Check that grabbing a game prop still works. |
| Double pinch | Pinch twice on blank space such as the Home header. Check that the panel centres and enlarges, then returns on the next double pinch. |
| Swipe | Swipe left to advance or right to go back on a paginated catalogue or Cinema library. Over local playback controls, skip ten seconds. |
| Thumbs up | On an installed app detail panel, open the app. Over paused local Cinema controls, resume playback. Never approve purchases, removals or Android permissions. |
| Palm menu | Turn the palm toward the viewer to invoke Quick Settings with a pinch. Hold still for two seconds to recenter. |

Android QA, 19 Dec. Installed and verified SHA-256 `356598cc340cf49d3e486576b0859dc7c8d6ba61b9d5fada4972c1aacb4628e4`. Home opened with four top-level tiles. 268 EditMode tests passed, including the 2 m press target, drag threshold, centre radius, zoom restoration and seek preview. Physical gesture accuracy and comfort await wearer feedback. The preceding build with near panels was rejected for stereo comfort. Its 110° ScreenSnap test crossed Beach, Home and Cinema in one 30 s video with 519 frames and synthetic AAC. The recording test predates the placement correction.

Repeat in low light. Check for missed or phantom presses after hand loss. The single camera estimates depth. Automated geometry checks cannot establish wearer comfort.

## Penthouse and return to Home

On 19 Dec, installed QA SHA-256 `64926ba24c090ffa90602a4d787612eb68c5d1ca09eef0c4cb558d8d3555fd3c` on the moto g57 power. Verified the Settings view with the QA tripod and checked the saved Sunset, Bright and Open selections. Individual lamps and curtains can differ. The group selector clears when their states differ. The screen stays at 2 m. All 275 EditMode tests passed.

Only the single static Home environment may remain inactive across app changes on devices reporting at least 5,500 MB. An OS low-memory signal discards it and prevents further parking for that session. Device low-memory eviction still needs hardware validation.

Offline Beach → Home → Cinema → Home completed with two Home resumes. Recording resumed after 162 ms on leaving Beach and 55 ms on leaving Cinema. The 30 s H.264 clip had 796 frames (26.53 fps), a 34.6 ms median interval and a 355.79 ms maximum interval entering Cinema. The 30 s AAC track passed the synthetic tone checks. Sampled peak process PSS was 629,625 KiB compared with 578,109 KiB in the previous warm offline run. This run started cooler. Frame sampling and thermal differences limit comparisons. The headset still renders separately.

## ScreenSnap

24 Dec: a tall 720 × 1280 shape for Reels is the default and is remembered. Wide 1280 × 720 stays. The frame pacing fixes made on `lane/qa-device` on 20 Dec are included. **Neither has run on a phone yet.** Every trial below is of the wide shape.

19 Dec QA on the connected phone, 110° centre view, 1280 × 720, 30 seconds with generated AAC tones. The cross-scene route was Beach → Home → Cinema chart → Home. The baseline and repeat used offline content. The middle run installed Cinema before recording. The separate Beach-only check produced 873 frames (29.1 fps) and a 67.46 ms maximum gap. That check used the pacing build before adding the Cinema preflight.

| Trial | Frames | FPS | Median interval | 95th percentile | Maximum | Over 100 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Earlier wide capture | 519 | 17.30 | 50.48 ms | 84.67 ms | 1258.99 ms | 10 |
| New pacing, cold start | 759 | 25.30 | 34.96 ms | 57.24 ms | 1225.51 ms | 3 |
| New pacing, warm repeat | 755 | 25.17 | 34.60 ms | 60.96 ms | 1091.28 ms | 3 |

Verified installed QA APK SHA-256 `2aea438b1ae196f1aef87ed8036f58735adee6d544bb0f9ac281acfebbc329de`. The longest gap in both new runs coincided with unloading Beach. The warm run held thermal status 1 during playback. The original run reached status 2. The baseline used the earlier close-panel layout. Results include those differences and are not a controlled isolation of individual changes. Audio and video track lengths matched, with both synthetic tones present at 1 and 28 seconds. Real device audio, microphone sync and long sessions need separate testing.

The Android recorder targets 30 fps with mild or no heat, 24 fps at moderate heat and 10 fps at severe heat. Sustained frame load can reduce those targets. At critical heat recording stops. A two-slot buffer absorbs bursts without waiting on the render thread. The saved picture is a wide centre-eye view and excludes the lens distortion used in the headset.

Run `python -B unity/Tools/check_platform.py <new-trial-folder> --pan --cross` for an off-headset QA pass. This requests missing Cinema content through the signed QA Store. Add `--offline` for subsequent trials with Cinema installed. Compare actual video frame count and presentation gaps in `captures.json` with display samples in `performance/frames.log`. A long scene transition may hold one frame. Verify the two clips use the same itinerary before comparing rates.

On Android, choose **Prepare for VR** in ScreenSnap, approve Android’s prompts, then mount the phone. Starting a recording within five minutes consumes this one-time approval. It can be cancelled from the panel or Android. A new session requires new consent. Backgrounding clears the prepared grant. Changing VR experiences keeps it active. No audio source is opened while only prepared.

Completed videos are copied to Movies/Bombay Blues and snapshots to Pictures/Bombay Blues through MediaStore, including existing local captures on upgrade. The Android version has no in-app gallery. Each temporary encoder output is removed after matching SHA-256 hashes against its public copy. Manage saved files in Android Files. Device photo backup settings may apply to public media. A failed export retains its temporary input for retry on launch.

Android offers **Device only** by default and **Full system** for eligible device playback plus microphone. Android requires RECORD_AUDIO and a new projection grant for either choice. Video uses the centre camera only. No virtual display is created. The playback filter selects media, games and unknown usage. Source policy, protected content, work profiles and device restrictions can prevent capture. Full system can pick up nearby sounds. Use headphones to avoid acoustic duplication.

For live acceptance, start eligible audio, record once with each option and listen locally. Confirm narration is absent from Device only and present with Full system. Test denial, revocation, backgrounding, manual stop, speaker and Bluetooth routing and a return to Device only. The automated development Store trial uses generated 440 and 880 Hz inputs instead of opening the microphone or requesting playback. It validates the mixer and muxer only.

ScreenSnap uses one 110° horizontal centre camera across Unity scenes, including Cinema, Your room and new VR routes. The camera includes one movie surface and excludes the right-eye duplicate, compositor, recording controls and toasts. During scene changes the encoder holds the last frame while the next scene loads. Android system UI and external activities are outside this renderer. Projection revocation, backgrounding, critical heat and device errors can interrupt recording. There is no media upload. Sharing is handled in Android Files. Temporary capture output is separate from store receipts and objects.

| Trial | Result |
| --- | --- |
| Android AAC test, 18 Dec 2026 | Installed QA APK SHA-256 `3986681b83199a9f3435a79294402f0e957432797e76c5222fe13b7dd2ff235d`. Cold launch recovered a finalized Beach MP4. The scripted Beach sweep saved a 1280 × 720 JPEG and H.264/AAC MP4. Both tracks measured 30.000 s. 875 video frames, 29.167 fps, longest interval 69.3 ms. Both generated tones passed at 1 s and 28 s. Android audio permission remained ungranted. The runner was stopped before collecting recovered files. Only this trial’s two saves were pulled and checked separately. 240 EditMode tests passed. |
| Home with live audio, 19 Dec | With thermal status 2, the earlier governor stopped three recordings early. Saved-frame counts were 132, 225 and 158. The first had two nonzero audio sources. The other two had one each. No user files were opened. The governor reduces capture rate to 24, 15 or 10 fps under load. Critical heat stops recording. |
| Android Files migration, 19 Dec | Initial export reported zero errors. Nine MP4s and eight JPEGs matched their original lengths. The next trial added one JPEG and one H.264/AAC clip, confirmed in the Android media index. Both tracks measured exactly 30 seconds. That trial exceeded its frame submission budget and was rejected for pacing. |
| Cinema offline, 19 Dec | After reconnecting USB, the signed store installed Cinema. After an APK update and with the USB route removed, the app loaded Cinema in 0.4 s. Validate the menu placement in the viewer at each seat. |
| Android Files-only upgrade | APK SHA-256 `12f1a7f73ff7b530250fb1f0b057d1f7b9dd8fc1dd7e4e8f31b8dcca7cc3e364`. Verified 10 public videos, 9 public pictures and no files left in the private staging folder. 252 EditMode tests and 4 Python Store tests passed. The build that made the initial copies was replaced. |
| Continuous VR session, 19 Dec | Verified installed APK SHA-256 `f6e2133039e4066e73b4539f5fc9224824ed20a855dd6705d5fa186a818fbbb6`. Offline automated Beach → Home → Cinema → Home test using `--cross --pan --seconds 30`. One 1280 × 720 MP4 had 711 frames at 23.7 fps and 30.000 s of both video and synthetic AAC audio. The chart and Home menu appeared in the decoded clip. Longest frame interval 1.055 s during loading. No private file remained. Android external overlays and real microphone audio were outside this test. All 258 EditMode tests passed. Physical palm alignment, Stop selection and headset comfort need wearer validation. |
| First Android run | Wrong background and five frames in 3.022 s. Rejected. |
| Direct buffer and camera clear correction | Inspected the phone JPEG and a decoded H.264 frame. One correctly oriented star field with no second eye, lens borders or recording controls. The phone was aimed upwards. 530 frames in 29.625567 s at 1280 × 720. Failed duration and capture frame rate. |
| Timed Android QA, 30 s | Offline. FFprobe measured exactly 30.000000 s and 872 H.264 frames at 1280 × 720, averaging 29.07 fps. Frame timestamps increased throughout. Longest interval 66.74 ms. Unity reported 58.3–58.7 fps in the five interior samples. Inspected the snapshot and first, middle and last movie frames. All show one upright view of the stars with no headset borders. A stationary phone cannot establish motion handling. |
| Interrupted trial | Android thermal status reached 3 on the next run. The tester sent the app to the background. A 1.130822 s, 28-frame H.264 clip decoded successfully and appeared in Captures after resume. This is an interruption test only. The test runner now checks heat before launch and suspends the test at status 3. Automatic in-player thermal safeguards still need work. |
| Timed Android QA, 60 s retry | After cooling, the phone saved a 60.000000 s clip with 1,751 frames at 1280 × 720, or 29.18 fps. The longest inter-frame interval was 71.57 ms. |
| Timed Android QA, 120 s | The offline run on the curve build decoded to 120.000000 s and 3,505 H.264 frames at 1280 × 720 (29.208 fps). The median interval was 33.456 ms and the longest was 71.466 ms. Unity averaged 58.33 fps over 23 interior samples. Physical camera orientation pointed at dark geometry on the sand. Duration passed, visual evidence was poor. |
| Input and policy tests | 234 Unity EditMode checks passed, including five capture-policy cases and cancellation without click. |

The scripted retry lost focus and Unity closed. A 13.504-second partial file was recovered on the workstation by remuxing without re-encoding. An inspected sequence showed a level shoreline, moving camera and no gaze reticle. It is a short motion sample, not a second successful two-minute run. On-device recovery after process death remains open.

The initial two-minute run sampled 514,731 to 604,873 KB process PSS across the whole route, including menu changes. Skin temperature ranged from 42.205 to 43.257 degrees C and Android thermal status from 1 to 2. USB was connected with charge at 93%. Run `python -B unity/Tools/snap_pacing.py ../qa-120` to measure decoded presentation timestamps. Frame counts relative to the target show cadence shortfalls, not a direct measure of encoder drops.

Use a fresh directory per run. `python -B unity/Tools/check_platform.py ../qa-30 --offline --seconds 30` assumes Beach and Mirror have already been installed. Also run with 60 and 120. For repeatable off-headset evidence use `--pan` to script a level horizontal sweep during Beach capture. The override is development-only and released before Mirror. This option cannot verify physical tracking. The script checks codec, dimensions, decoding with the original demux time base, and duration within one millisecond. Inspect every capture visually, including a deliberate pan, and report measured values even when the smoke test returns success.

Remaining tests include stop early, low storage, interruption, thermal throttling, participant privacy, sensor loss, sharing, persistence after removal and native iPhone trials. Android can recover finalized partial MP4s on cold start. Unfinalized files, live audio validation, preview thumbnails, filtering and multiple selection remain open. iOS video remains silent. Device playback and capture tests must be repeated with the headset mounted.

The 30-second run had 96% battery throughout while USB powered. Sampled skin temperature was 43.91–44.85 °C, battery temperature 35–36 °C, and process PSS 490,626–549,881 KB across the run including Home and the Mirror menu. During the clip, memory was around 524,000 KB PSS. There is no controlled unplugged battery measurement or incremental encoder memory isolation. These measurements do not describe live projection or prove sustained headset performance.

### Repeatable Cinema controller check

Use the development QA package with Cinema already installed and no physical gamepad connected. Start on an unlocked idle phone with no ongoing recording or projection. From the repo root run the following commands.

```sh
adb shell am start -W -S -n com.bombayblues.vr.qa/com.unity3d.player.UnityPlayerGameActivity --ei dof 3 --ei qaPad 1
python -B unity/Tools/check_pad.py
```

The virtual Unity controller enters Cinema, holds Select, dismisses Quick settings with B, then holds the left stick before pressing the right shoulder. ScreenSnap should open without starting a movie or a recording. B should return to Cinema. Tapping Select should return Home. The test removes the controller. The verifier checks the process log in memory and requires a populated library. It rejects any hand camera restart during controller mode and waits for camera and hand model initialization after disconnect. Grant camera access before the test. Leave the phone stationary after disconnect for six seconds. A dwell selection or controller disconnect requires moving the view by at least 2 degrees before the next dwell. Explicit clicks remain available. On a real controller also check that a normal left stick click opens the selected film on release, that Bluetooth reconnects, and that hand input returns after disconnect.

### Your Room hand interaction

In Your Room the rear camera texture is sampled within a tracked hand mesh. Its cool rim and index highlight warm on pinch or press. Index joint 8 sets the pointing direction without palm lift or a laser. Approach the same button with a straight finger from roughly 40 cm, extend to about 48 cm, then retract. Pinch and drag a movable window by its header. Verify aiming away from the centre of gaze, bright and dim lighting, both hands, a pinch crossing a button edge and a tracking interruption. Verify that release never clicks a second button.

The display uses 35% of the lens separation during passthrough and restores the normal separation on exit. The background is a single camera plane. The tracked geometry estimates hand boundaries. Neither pixel-accurate segmentation nor environmental depth reconstruction is provided. Check for double images and outline shift with a headset before accepting visual alignment.

On an unlocked QA phone, launch with the Android integer extra `qaRoom=1` to exercise approximately eighteen seconds of passthrough after Home. The RoomQA log shows drawn frames, images accepted by the hand tracker, frames matched against the displayed camera during initialization, peak hands, and eye separation before and after exit. A zero peak cannot validate hand alignment. No recording is needed.

### Room toolbar and placement

1. Open Your Room. The launcher should remain at its usual distance with a translucent panel and compact app icons. Look down to find the toolbar. Turn the palm toward the camera and pinch to bring the toolbar back in front. Controls opens Quick settings.
2. Slowly move the camera sideways facing a textured, well-lit table. Choose Scan and check that Stop is available even while localizing. Check the surface count. The full scan times out after 75 seconds if localization stalls. Hand tracking stays enabled in passthrough.
3. Pin the launcher after tracking starts. Move sideways and verify the window stays in place. Change pages without losing the pin. Pinch and drag the header to detach, then press Pin again. Recenter or closing Apps releases the pin.
4. Choose Clock after the scan has found a horizontal surface. Point at the interior of the table and pinch. Pick up the clock by grip or pinch and release it above another scanned area. Check the clock returns to its last surface for an invalid drop. Remove clears it. Anchors live for this room session.
5. Return Home and verify the room toolbar, clock and scanning are gone. Check full stereo separation and the original Home dock. The QA launch option qaRoom=1 tests toolbar state, scan start and end, hand pause state, tracking, frame count and return. It attempts one launcher anchor during tracking and reports whether it was located. It never simulates a physical pinch or saves camera imagery.

### Your Room hand acceptance

1. Hold the phone in landscape. Show one whole hand about 30–50 cm from the rear camera. Pass the hand across a panel. Camera pixels inside the tracked outline should cover the panel in both eyes. Check gaps between fingers, edges and tracking delay. The cutout is a landmark approximation.
2. Aim the index fingertip at Controls. The white dot should turn mint. Push forward about 4 cm without leaving the control. Confirm one settings panel opens and holding still does not select again. Repeat by closing and releasing a pinch. Check that holding the palm toward you does not steal the button pinch.
3. Check dragging on the window header, slider adjustment and recovery from a lost hand. Check the normal Home hand after exit.
4. The RoomQA foreground counter counts frames for which the renderer was submitted, not verified pixels. Hover counts require a tracked hand and an interactive target. Compare these with click counts and the wearer's report. Zero hands, missing highlight or a failed activation leaves acceptance open.

### Cinema return without capture

On the connected QA phone with Cinema already installed, run `python -B unity/Tools/check_cinema_return.py --power`. The QA launch plays the bundled film twice, without enabling ScreenSnap, opening the photo picker or sharing the screen. The runner prints numeric Android samples and checks both decode progress and Home returns. Remove `--power` for normal power management. Both modes retain Android's real thermal limits.

The covered interval runs from the end of the fade to the new scene being ready. Total exit time also includes the outward fade. Compare the covered interval with the prior 733 ms on the same G57. Check the Home resume flag on memory-rich devices. Low memory must release the parked scene. Keep a separate result for actual recording cadence. A successful playback transition cannot establish encoded video timestamps, battery drain or long-session stability.

### Repeated Cinema playback

Use `python -B unity/Tools/check_cinema_return.py --sustained` to check four separate launches of the bundled 1080p film in the same process. This does not start ScreenSnap. Five advancing decoder samples per visit, four successful returns with the recorder idle, and no detected crash or severe thermal pressure are required. Report actual thermal state and memory through the run. Median FPS comes from five-second Unity intervals after decoder startup. The idle camera rate measures CPU conversions only in intervals with zero hand placements, not sensor FPS or battery consumption.

Compare repeated runs under matched power and starting temperature conditions. Avoid interpreting this short QA check as evidence of long-term stability or battery life. A thermal interruption is an incomplete run. Do not override thermal status to keep the measurement going.

### Thermal forecast checks

Run the Unity EditMode PowerBudgetTests and `python -B unity/Tools/test_cinema_return.py` for local checks. The Android policy reads the 10-second forecast no more often than every 10 seconds. The trigger of 0.88 is a provisional tuning choice from one Moto G57 trace. Other phones may report different values or no forecast at all.

| Trigger | Eye resolution per axis | Frame rate ceiling |
| --- | --- | --- |
| Normal | Configured | Configured |
| Light pressure or battery saver | 88% | 60 fps |
| Android moderate, or light with forecast at least 0.88 | 76% | 60 fps |
| Severe, very low discharging battery or low memory | 69% | 30 fps |
| Critical heat or worse | 60% | 30 fps |

Existing lower frame targets take precedence. Recovery requires 30 seconds below the current tier for each step. For a later authorized hardware run, compare the individual thermal changes with actual Android status, rendered FPS, small text legibility, and hand reacquisition. The budget can increase before the reported status changes. A forecast alone does not establish that a device overheated.

### Continuous Cinema playback and battery

The movie target is three hours of sustained viewing. Start with a six-minute unplugged check, followed by 30 minutes and 180 minutes on approved devices. The QA-only trial repeats one installed 1080p clip using a single player. It does not exercise long-file seeking, variable frame rates, HDR, every codec or headset ventilation. Validate those separately with representative full-length, authorized films. Record initial thermal state, room temperature if known, brightness, headset, sound output, hand tracking, battery state and device model for comparisons.

Use an unlocked, cool QA device with Cinema installed. Verify the exact APK with `python -B unity/Tools/verify_qa.py --only`. Check that no capture or other session is active. Launch the QA activity with integer extras `dof=3`, `demo=0` (confirm Cinema is still first in DemoCatalog) and `qaMovieSeconds=360`, `1800` or `10800`. Add a fresh increasing integer with PowerShell `--ei qaMovieRun $([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())` for each launch. Replayed trials are ignored. In this mode gaze and player controls are blocked. Use Android Home or reconnect USB to interrupt. Clock drift over two seconds ends a continuous test. Do not combine with other QA launch modes. Wait for the MovieQA ready event before disconnecting USB. The app waits up to 90 seconds for disconnection. The test closes itself when finished or interrupted, including severe thermal status, low battery, stalled playback or reconnection. Reconnect after it closes.

Before starting another session, run `python -B unity/Tools/movie_endurance.py`. The tool reads only MovieQA events. The three values for temperature, memory and heap are initial, peak and final samples. Unity FPS describes rendering, not film FPS. Verify progress and check decoder and audio errors separately. Missing terminal events, long gaps and partial trials do not count as passes. A missing or inconsistent charge delta does not establish drain. A measured charge delta includes the whole phone. Never extrapolate the six-minute result to a three-hour guarantee.

#### Continuous-file diagnostic

Run `python -B unity/Tools/make_movie_fixture.py unity/Builds/BombayBlues-Cinema-3h.mp4` on the QA PC with FFmpeg, ffprobe and a monospace font (override with `--font`). Confirm 259200 frames, 1920×1080 H.264 at 24 fps and 10800 seconds on both streams. The clock and moving bar change on every frame. A brief stereo pulse coincides with SYNC every second. The generator refuses to overwrite files. Keep the output local and outside the APK, store and Git.

With a separately approved device window, check available space and stage only this diagnostic file under the same basename in `/sdcard/Android/data/com.bombayblues.vr.qa/files/`. Check its SHA256 against the PC copy. Add integer extra `qaMovieClock=1` to the trial launch above. This mode waits for unplug before starting the player. A missing file or incompatible duration or frame rate ends the test. It never substitutes the trailer. Use the shorter durations to check the same file from the start before reserving the device for the full run. Keep ScreenSnap off.

The report identifies the source. For the clock, check no frame reversals and at most two seconds of sampled deviation from elapsed time. The three-hour clock also requires the playback end event. These coarse samples can detect interruptions and accumulated delay. They cannot certify audio sync or smooth presentation between samples. Check the pulse against the visible cue at the start, middle and end, then repeat with a representative high-motion feature to evaluate real decoding load. Preserve the results before launching another session.

The offline report divides playback into approximately five-minute intervals using observed sample boundaries. Compare Unity render FPS, battery temperature, private and shared memory apportioned to the process (PSS), peak Android status and peak rendering budget across intervals. The first sampled status of at least 2 and the first budget level of at least 2 are reported separately. A forecast can trigger a reduction early. An incomplete session withholds all charge deltas. A USB start timeout has zero samples and must be repeated.
