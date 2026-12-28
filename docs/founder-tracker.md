# Founder progress

Owner of platform, launch games and Android verification for both accounts. Publish through main. See [assignments](codex-prompts/cofounder.md).

## 2026-12-19 | lane/qa-device to main | fe6bea5cbfa0cb92f62bff2a5d2fe864a6f71f20

- Changed system panels to intercept input and consume the dismissing click. Added a regression test. EditMode passed 276/276.
- Android QA on Moto G57 Power, Android 17. Signed APK verified after install. Two cold launches reached the launcher with no exception in sampled startup logs. No new recording taken. APK is 242,486,394 bytes, above the initial target.
- Next, check quick settings and ScreenSnap with hands and Bluetooth in Cinema and a game. Confirm Back closes only the panel, no action leaks through and app control resumes. Physical interaction remains unverified. Revisit recorded frame pacing separately.
- Co-founder Android queue is empty. For each request log ID, requested and tested SHA, device, OS, steps, metrics, outcome and retest here.

## 2026-12-19 | lane/qa-device | 84fb160

- Cinema now defers left stick selection until release. Added an EditMode regression and a development-only virtual controller run for Cinema, Quick settings, ScreenSnap and returning Home.
- Checkpoint before Android verification. Pending Unity tests and phone run with qaPad. Physical Bluetooth and hand input remain open. No co-founder requests received.

## 2026-12-19 | lane/qa-device | a7d885c

- First phone run of 84fb160 on Moto G57 Power, Android 17 failed. Both system panels dismissed and no movie started. Scene transitions restarted hand tracking twice while a virtual pad was present. LiteRT output lookup threw ArgumentNullException on each cancelled setup.
- Added controller suppression to CoreServices and an early return during cancelled HandTracker setup. Building for repeat verification. Updated the session reader to pick up pending founder checkpoints.
- Next, repeat qaPad and check camera stays off between connect and disconnect and the detector returns afterward. Physical controller and gesture tests pending.

## 2026-12-19 | lane/qa-device | a7d885c phone retest and 122078c follow-up

- Moto G57 Power Android 17, a7d885c with a virtual gamepad. Both panels returned to Cinema, no playback started, short Select returned Home. Camera remained off throughout controller mode and the detector recovered 4.46 seconds after disconnect. No exceptions. 278 EditMode tests passed. Fixed a verifier marker typo and checked the same phone log.
- Follow-up found idle gaze clicking through tiles into Monsoon after disconnect. 122078c adds a 2 degree re-aim requirement after disconnect and dwell selection. Added a stationary Home check. Pending fresh build, phone retest and EditMode run. No physical controller test yet.

## 2026-12-19 | lane/qa-device to main | 122078c verified

- Moto G57 Power, Android 17. APK SHA-256 e5cf27e03d0f9a4dcab19a44bafcae1b0f62bb20e7ffaee12e32fec45621f541 verified after install. Unity EditMode 279/279. Export validated, 242,492,416 bytes, above target.
- Virtual controller passed on phone. Quick settings and ScreenSnap both dismissed to Cinema without playback. Short Select returned Home. Camera stayed off during controller use. Detector initialized 4.86 s after disconnect. No unintended clicks in the six-second stationary check. No new recording. Returned phone to launcher, thermal status 1. Earlier extended use reached thermal status 3.
- Next, test real Bluetooth and hands in Cinema and a game. Check the 2 degree gaze reset in a headset and investigate the hand restart delay and sustained heat. ScreenSnap frame pacing is still open. No co-founder Android requests as of this check.

## 2026-12-19 | lane/qa-device | d02e420

- Your Room now uses a reduced stereo baseline, camera-textured hand meshes and index fingertip aiming. Preserved panel positions, projected press at 48 cm, pinch and drag. Normal VR retains its existing cursor and full baseline.
- Checkpoint pending build, Unity tests, camera frame check and headset alignment. A single camera supplies the background. Hand boundaries approximate the tracked mesh. No co-founder Android requests.

## 2026-12-19 | lane/qa-device | ea7bb0b

- First Moto G57 Power Android 17 run of 92895fe drew 198 frames in eight seconds. Eye separation changed to 0.35 and returned to 1. The final hand count was zero with limited AR tracking. All 282 EditMode tests passed, including a fingertip press offset from head aim.
- Added a camera-relative hand path limited to fresh passthrough frames during pose initialization and peak hand counts. Pending repeat phone check and tests. No co-founder requests.

## 2026-12-19 | lane/qa-device to main | ea7bb0b verification

- Moto G57 Power Android 17. Verified installed QA APK d3c597381409a8dab9d20488f4e21f9274e01a71a3ef1065da840fd60ff27c5e. All 283 EditMode tests passed. The startup check timed out without focus on the first launch. After retry, Your Room displayed 187 frames in eight seconds and sent 46 camera-relative frames to hand tracking. Baseline 0.35 in the room and 1 on exit. No capture saved.
- Peak hands was zero. Pending physical headset acceptance for outline alignment, hovering, forward press, pinch drag and comfortable stereo separation. The initial 35% spacing is provisional. Review these with a visible hand before signing off. No co-founder Android requests.

## 2026-12-19 | lane/qa-device | reference review against 33ccf95

- Compared five supplied frames with CardboardXR documentation, our imported source at 09340d6 and the current Your Room path. See [reference review](your-room-reference.md). Direct video playback unavailable. No runtime changes or additional phone tests.
- Found the removed app library, palm settings and anchor placement paths. The existing RoomBoundary scan has no dock action. Next, verify real fingertip alignment and palm pinch before accepting the new rendering. Treat world anchoring as a separate test. No co-founder QA requests.

## 2026-12-19 | lane/qa-device | f007d73

- Added a room toolbar, translucent launcher, movable page group, full scan with hands enabled, session anchor binding for the launcher and a clock that can be placed on a detected horizontal surface. Uses existing passthrough lighting. No new catalogue entries.
- Build checkpoint. Pending EditMode, phone launch and physical tests of tracking, placement and gesture alignment. Co-founder has no queued requests.

## 2026-12-19 | lane/qa-device | 5f44b19

- f007d73 passed 285 EditMode tests. The previous phone test saw no hands. The founder reported no hand overlay and no selection. Mixed reality interaction remains unaccepted.
- 1c8c98a adjusts camera pose matching while tracking. 5f44b19 adds the live foreground mask, index push relative to the initial reach, button priority over palm pinches and a longer hands-on QA check. Pending Android build, EditMode and phone verification. No co-founder requests.

## 2026-12-19 | lane/qa-device | 0003088

- Thermal and abrupt exits now first, especially ScreenSnap with Cinema. On the G57, the last two sessions recorded 32/55 and 31/110 performance windows at status 3. The newest showed 44.7 fps targeting 60. All 16 retained Android exit reasons were package updates or requested stops. No OS crash attribution established.
- Added thermal, battery and low-memory handling, staged resolution and sample reduction, 30 fps under severe pressure, throttled hand conversion and slow quality recovery. Failed scene loads and entry exceptions return to Home with a message. Extended Home dwell to reduce accidental exits. Charge deltas require unplugged foreground evidence.
- Three telemetry tests passed. Hand-only build succeeded and was superseded before install. Combined build, EditMode and synthetic cross-scene QA pending. No co-founder requests.

## 2026-12-20 | lane/qa-device | 0003088 on Moto G57 Power, Android 17

- Installed and verified SHA256 05b94e1433a9dabf252c2e9ef8493c5dad56745905683baa1915a83c0f78dc62. 299/299 EditMode and 3/3 Python monitor tests passed. This build also contains the pending room mask. The hands-on room check was deferred to prioritize stability.
- ScreenSnap QA used synthetic sound with no mic. Notification shade initially held focus so the first monitor window was idle. Fresh foreground monitor covered 40.1 s. Simulated pressure lowered stereo to 75% at 30 fps and recovered to 88% at 60 fps. Actual thermal status 0, skin 34.45 to 36.34 C, battery 28 C, peak PSS 627568 KiB. Camera conversion around 15/s while searching. USB power excludes battery drain conclusions.
- One recording through Beach, Home, Cinema grid and Home, same process, no encoder drops. Photo and clip saved to public phone storage. Movies/Bombay Blues/20261220-033647-100_escape-beach.mp4 is H264 1280x720 with AAC, both 30.000 s. 705 frames, 23.5 fps, p95 68.69 ms, four gaps over 100 ms. Longest 785 ms around Cinema unload. No continuous smoothness claim.
- Separate direct Cinema run decoded bundled 1920x1080 film, confirmed playing at the first reduction. App remained alive at the second, rendered 29.9 fps. No crash reproduced. Ended QA process to clear launch options. No real heat soak or live audio test. Remain on QA pending physical checks. Next profile the Cinema unload gap, test actual video plus recording together and obtain matched unplugged drain samples. Co-founder queue empty.

## 2026-12-20 | lane/qa-device | bd934d4

- The previous 785 ms gap coincided with a 733 ms scene replacement. ScreenSnap suppressed all submissions and thermal tier 2 forced Home to reload. Keep encoding the black fade during replacement, reuse static Home when RAM allows, release on low memory, log transition duration.
- Added scheduler tests and qaCinemaReturn for repeated bundled decoder and Home checks. No recording authorized for this run. Android build and testing pending. Co-founder queue empty.

## 2026-12-20 | lane/qa-device | bd934d4 Android player, f1ee76e harness

- Verified installed Moto G57 Power APK 711b16562242599039d174c9e6a537b00fcf565da03bdb0eb1739e2fb0b03693, single QA launcher, two base scenes. APK 242577749 bytes. Compared with prior install, compressed entries increased only 4482 bytes across the same 822 names. Address APK overhead before release.
- No recording or screenshots. Two 1080p bundled film runs with qaCinemaReturn and simulated power reductions. Decoder advanced twice, ScreenSnap idle twice, same process. Home resumed in 394.8 and 395.3 ms including fade. Covered intervals 76.1 and 81.6 ms. Previous 733 ms was under recording with a chart so the two tests are not equivalent. No saved-video improvement claimed.
- Android status 0 to 1, skin 38.18 to 40.203 C, battery 33 C, peak sampled PSS 589540 KiB. USB powered. 303/303 Unity and 9/9 Python tests passed. Pending unplugged sustained testing, physical Your Room acceptance and encoded pacing only if recording is later requested. No co-founder Android requests. Keep on QA.

## 2026-12-20 | lane/qa-device | 037360c

- Android Camera2 defers redundant YUV conversion between idle palm searches. Leave 52 ms for fresh frames, bypass suppression while following hands. Suppress false hitch reports at reduced thermal frame rates. New QA-only sustained playback mode checks four 1080p Cinema runs.
- Pending build and tests. No recording. USB power prevents drain estimates. Co-founder queue empty.

## 2026-12-20 | lane/qa-device | 037360c player, 6cc4344 harness

- Installed and reverified QA APK 29fa363515facd428d0e02be5447a2c2b0c6728f04c55cb3863ab6ff6dd67900 on Moto G57 Power Android 17. 307/307 Unity and 11/11 Python tests passed. No recording, personal playback or simulated pressure. Co-founder queue empty.
- Four 1080p Cinema visits over 174.8 s, same process, 20/20 decoder progress checks. Per-visit median Unity FPS 59.8, 59.8, 59.6, 59.6. Exit ms 375.7, 379.9, 378.5, 367.9. Median idle image conversions/s 6.9, 6.8, 6.1, 6.4 versus roughly 15 in earlier idle samples. This is CPU work, not battery consumption or sensor FPS. Peak sampled PSS 602489 KiB, final 520335 KiB.
- Thermal pressure rose from normal before launch to light and then moderate at ~137 s. Skin 38.23 to 43.82 C and battery 33 to 35 C, USB powered. Back to light after stopping. No evidence for long-session cooling or drain yet. Next compare an earlier moderate-heat reduction under matched conditions and check physical hand reacquisition. ScreenSnap pacing and Your Room physical checks remain pending. Keep on QA.

## 2026-12-20 | lane/qa-device | ec1f61c

- Added a moderate thermal tier at 76% linear eye resolution with the existing 60 fps ceiling. On Android a 10-second forecast of at least 0.88 while already warm can trigger it early. Share the forecast with telemetry. Trim hidden Cinema control updates, seek UI updates and ambient readback frequency.
- Local build and tests pending. Founder is using the phone. Do not install or run phone tests until invited. No co-founder requests.

## 2026-12-20 | lane/qa-device | ec1f61c player and 5b50dc5 telemetry

- Local build only. Versioned APK unity/Builds/BombayBlues-QA-ec1f61c.apk is 242577089 bytes, SHA256 4af812b1fd3dfa01a031dc8ea40f20a87d8a5a180bc3bcd1a4b429b470eae782. Android v2 signature, package CRC, QA activity, forecast metadata, two base scenes and catalogue verification passed. Above 200 MB target.
- Unity EditMode 315/315 and eight offline Cinema and telemetry checks passed. No deployment or phone testing of this build. Forecast threshold and readability at 76% remain provisional. After permission, compare four repeat Cinema visits against the prior G57 run, including temperature, frame rate and hand response. No co-founder work queued.

## 2026-12-20 | lane/qa-device | ec1f61c player and 5b50dc5 telemetry on G57

- Phone available again. Installed and verified QA SHA256 4af812b1fd3dfa01a031dc8ea40f20a87d8a5a180bc3bcd1a4b429b470eae782. Android 17, 173.6 seconds of sustained Cinema QA. No recording, personal media or simulated pressure. Four 1080p visits in one process, all 20 progress checks passed. Median Unity FPS per visit 59.6, 59.8, 59.7, 59.8. Exit to Home 367.4, 368.7, 366.1, 375.7 ms. Peak sampled PSS 611298 KiB and final 534177 KiB.
- At about 120 s the 0.88 forecast triggered scale 0.76 at the 60 fps target while Android was still light. Peak Android status 1 versus 2 previously. First to last skin samples 37.11 to 42.30 C versus 38.23 to 43.82 C. Battery 32 to 33 C versus 33 to 35 C. Unequal starting temperatures and USB power preclude attribution or drain conclusions. Ended the QA process after completion.
- Pending headset text clarity and hand reacquisition at reduced scale, matched longer unplugged testing and Your Room hand acceptance. Recording remains off. No co-founder requests.

## 2026-12-20 | lane/qa-device | 0b8639f

- Three-hour Cinema endurance is the target. Added QA-only continuous looping of the bundled film for 6, 30 or 180 minutes, charge and memory counters logged on the phone, abort on severe heat, low battery or interrupted playback. Added error handling for rejected ScreenSnap GPU submissions with an offline test.
- Building now. User agreed to six minutes on battery after a signal. No recording authorized. Three-hour and real feature-film tests remain pending. No co-founder queue.

## 2026-12-20 | lane/qa-device | 1ea27ca, 822d322, 58f0ecd

- Fixed the Cinema to shell dependency via CoreServices. Unity EditMode 316/316 and three offline report tests passed. Installed verified QA APK d5135ce635b8b21cedf8b420fbdfe03dabd6a9878aa78e8461b165cfe6ebab62. Six-minute unplugged 1080p loop reached ready, USB disconnected, awaiting reconnection before collecting results. No recording.
- The supplied clip lasts 52.208 s. A separate synthetic movie generator passed short checks. Full 10800 s encode in progress locally, excluded from distribution and Git. Next add single-file playback checks. Longer device tests require a separate window. No co-founder queue.

## 2026-12-20 | lane/qa-device | 5b7d9b6

- Optional qaMovieClock=1 waits for unplug, plays one fixed synthetic file without looping and requires the end event for three hours. Five Python tests passed, including corrupted clock traces. Android build and hardware verification pending. USB still disconnected. No co-founder requests.

## 2026-12-20 | lane/qa-device | runtime 5b7d9b6, tools 89c23b3

- First Unity launch failed initializing UDS. Headless retry with three workers built Android QA with zero errors. Verified launcher and v2 signature, SHA256 740383b85589aecdb37d800bb962d48cb365f7d2de0783bb1012f58efd1ef224. Five Python tests passed. This APK is local only.
- Generated local 1723063442 byte H.264/AAC diagnostic, 259200 frames, 10800 s both streams. Decoded flash and stereo audio passed at seconds 0, 5400 and 10799. Verified final seek at 02:59:59.500. This low-motion source tests timing. Representative feature playback and heat remain open.
- Phone still disconnected. Read MovieQA via movie_endurance.py before any launch or install. No six-minute result yet. Arrange separate windows for clock trials and full-length film, ScreenSnap stays off. No co-founder requests.

## 2026-12-20 | lane/qa-device | 1ea27ca baseline and 5b7d9b6 follow-up

- Verified previous installed hash before updating. Unplugged 1080p trailer loop finished 360.855 s, 72 samples, six wraps. Whole phone 51.053 mAh, 100 to 99%, battery 31 to 35 C. Unity render 59.46 average and 59.48 median fps. Peak PSS 594692 KiB, final 566064 KiB. Budget increased to 2 at 137.558 s and Android status reached 2 at 259.862 s. Short baseline only.
- Installed and verified single QA launcher and APK 740383b85589aecdb37d800bb962d48cb365f7d2de0783bb1012f58efd1ef224. Staged continuous clock on phone and verified SHA256 match. User approved 30 min, ScreenSnap off. Waiting for unplug. No co-founder queue.

## 2026-12-20 | lane/qa-device | 58ccb5e

- The first 30-minute launch timed out on USB. A second launch reached ready at 18:41:51 local and USB disconnected near the 90 s deadline. Awaiting playback confirmation and counters. No recording.
- Offline report now distinguishes pre-start timeout and compares approximately five-minute intervals with first rise times for thermal status and rendering budget. Seven Python tests passed. No co-founder requests.

## 2026-12-20 | lane/qa-device | 5b7d9b6 player and 58ccb5e report

- User confirmed continuous clock moving after USB disconnect. The 30-minute window elapsed with no USB connection. Awaiting reconnection to inspect the MovieQA session. Read before launching again. Neither completion nor drain established. ScreenSnap stayed off. Remove only the staged diagnostic after device checks when no further clock trials are planned.
- Reviewed Android Vision 3fb90ecc as a reference only. Its 70 degree demo, stabilized recording pose and direct encoder surface at 1080p30 / 24 Mbps explain part of the visual difference. Keep ScreenSnap's requested 110 degree framing. Compare a direct GPU encoder path against current 720p / 6 Mbps readback before raising resolution under thermal load. No external code imported. Seven offline tests pass. Co-founder has no pending checks.

## 2026-12-20 | lane/qa-device | player 5b7d9b6, report 58ccb5e

- Verified installed APK 740383b85589aecdb37d800bb962d48cb365f7d2de0783bb1012f58efd1ef224. Recovered the continuous 1080p clock trial from session-previous.log after a later QA launch. Failed 30-minute endurance at 578.107 s with explicit end=thermal, Android status 3. No recording. 115 samples, max gap 5146 ms, zero movie reversals, largest sampled elapsed-time discrepancy 35 ms. Unity averaged 59.45 fps (59.43 then 59.47). PSS 520523 / 577617 / 566289 KiB. Battery 98 to 95%, 31 to 36 C. Incomplete trial, no drain projection.
- Android status reached 2 at 270.191 s. Scale 0.76 at 60 fps persisted from about 117 s until status 3. Reduction to 30 fps coincided with the QA abort. Next compare earlier sustained-load reduction in Cinema, preserve the stop and measure headset clarity and tracking separately. Investigate repeat QA launch. No co-founder requests.

## 2026-12-20 | lane/qa-device | 2282cbc

- Independent implementation inspired by Android Vision. Under moderate load target 30 fps after 2 s stillness for ordinary films up to 30 fps. Exclude active hands, controls and capture. Keep severe protection. Your Room maintains full framing and scales the camera texture up to 1080 with available source detail, avoids duplicate draws, damps fingertip tremors and matches child graphics to the same button.
- Penthouse baked floor contact and light falloff, adjusted upholstery, window treatments, lighting, art, shelves and sofa. Rendered six directions in Editor. EditMode 320/320 passed before final decorative changes. Unity generated metadata contains blank field spaces. Build and approved short Your Room test next, no recording. Longer unplugged thermal trial still pending. No co-founder queue.

## 2026-12-20 | lane/qa-device | 94a85f0

- Android build 2282cbc succeeded, 0 errors. Corrected picture rotation and positioning in 94a85f0 and rendered all six Editor views again. Before/after slider saved locally. Final Android rebuild, installation and authorized room check pending. No recording, no co-founder queue.

## 2026-12-20 | lane/qa-device | 94a85f0 Android check

- Final APK 071d18f74dec3fcbe2d2e6beb31ed915d03484cfa1685b858244dc39fa7815d5 built with zero errors. Installed and verified one matching launcher. Approved Your Room short live check with no media captured. Initial 1920x1080 image, 504 camera frames and 108 camera-relative detector images, toolbar and scan active, hands unpaused. NeedsLight true, no hands, hover, surface or anchor. Passthrough stopped and stereo baseline restored to 1. Home rendered 59.9 fps in three subsequent 5 s samples. Closed test process. No endurance evidence from this check.
- Pending well-lit hand and room test and 30-minute unplugged Cinema repeat. Before/after desktop renders and viewer under unity/Builds/Penthouse, excluded from Git. No co-founder requests.

## 2026-12-20 | lane/qa-device | 94a85f0 well-lit repeat

- Authorized 18 s Your Room repeat, same verified APK. Initial camera texture 1920x1080, 460 camera frames, 350 detector images, peak one hand. Foreground drawn 883 frames, hovered on 839. Window pinch selected once. Automated pin reported located, tracking true, needsLight false, surfaces 0 at scan end. No proof of tabletop persistence or natural fingertip alignment. Stereo baseline restored to 1. Camera off and process closed. ScreenSnap off.
- In-room five-second rendering windows 50.9, 57.3, 54.5 fps with some late frames. Back on Home 59.7 fps. Thermal status 1 after returning. Next investigate main-thread costs during hand tracking, confirm real plane detection and run an authorized unplugged Cinema retest. Seven Python report tests pass. No co-founder queue.

## 2026-12-20 | lane/qa-device | f694ad6 room work and 94a85f0 Cinema retest

- User reports hand disorientation and poor reliability. Keep interaction tuning in the controls pass. Current focus is rendering cost, room scanning and heat. Reuse foreground indices, reduce CPU pixel reads, space second-hand searches while mapping. Empty scans no longer count as successful. Added translation hints and provider, peak polygon and travel counters. 325 EditMode tests passed before removing a redundant scan branch. Android rebuild pending.
- User approved 30 min on installed 94a85f0 with ScreenSnap off. Verified APK 071d18f74dec3fcbe2d2e6beb31ed915d03484cfa1685b858244dc39fa7815d5. QA ready 20:03:00, disconnected by 20:03:19. Read MovieQA before launching again. Other remote branch and both PR heads are ancestors of main. No co-founder updates.

## 2026-12-20 | lane/qa-device | 94a85f0 phone, f694ad6 built

- Continuous 30-minute retest invalid. Play before unplug and a large seek by 56 s. Quick Settings then Gestures, end=left at about 357 s. No evidence of a crash. Another ready event appeared after reconnect. Stopped that instance.
- 70 samples, mean 50.53 render FPS with adaptive pacing, peak thermal status 1, battery 97 to 95%, 31 to 33 C. No endurance or drain conclusion. Isolate trial controls before repeating. Room build passed locally and awaits hardware checks.

## 2026-12-20 | lane/qa-device | 8b51367

- Isolated Cinema trial inputs, added single-use launch IDs and drift cutoff. Unity EditMode passed 327/327. Android QA build next. User requests build only. No installation or further phone tests.

## 2026-12-20 | lane/qa-device | 8b51367 local build result

- ARM64 com.bombayblues.vr.qa APK 216266258 bytes, SHA256 56FBF510FA3D10B058206E9BE087EB53B18FADA42905552BAB9B959553345413. Build succeeded with zero errors, aapt checked. No install or device run per user.
- CardboardXR base imported in 09340d6. Android Vision reviewed as reference only. Its renderer and recording pipeline are absent. Penthouse bay A/B shows lighting changes but blurred skyline and visually unsupported planters. Prioritize visible scene and passthrough comparisons before requesting more device time. Hand tuning deferred. Endurance remains unverified.

## 2026-12-20 | lane/qa-device | b451e5c spatial design study

- [Desktop concept](spatial-preview.html) and [quality plan](spatial-quality-plan.md). Inspected Chrome render. Store, card selection, width switch and Home passed a local browser check. No Unity changes or phone use.
- Hand alignment now a priority. Compare filtered touch ray with raw marker and per-eye camera mask depth. Next implement a single contact model and a compact launcher path. Device hand overlap, Room tracking and Cinema endurance remain open. No co-founder queue.

## 2026-12-20 | lane/qa-device | f41ca8b

- [Catalogue and audio plan](content-plan.md), original Marine Drive loop, Home and menu music, companion panels in Quick Settings, and desktop study. Active Android media keys only. Local contact favorites, on-device speech and SMS draft handoff. No direct account integration, live social messaging or automated sends.
- 328/328 EditMode passed. Android Java bridge compiled locally. Theme measured 96 s stereo, 1.34 MB. Unity metadata includes blank fields with trailing spaces. QA build and desktop interactions next. No device testing requested.

## 2026-12-20 | lane/qa-device | f41ca8b local QA result

- ARM64 QA APK succeeded with zero errors, 199229433 bytes, SHA256 C3E6E3BC324B937999BC799BD46DA5721E0EB06BB130BE26B7F5B1BB2540C159. Unity included the music. Manifest confirms BBCompanion, no READ_CONTACTS, WRITE_CONTACTS or SEND_SMS. No phone install, messages or recordings.
- Desktop side panel navigation and simulated draft flow passed in Chrome. Standalone viewer loaded all 11 icons and 96 s audio. Local MP3 and standalone HTML in unity/Builds. Next check physical panel placement, real music focus, picker, offline dictation and draft cancellation when authorized. Existing hand alignment, room and Cinema endurance checks still pending. No co-founder queue.

## 2026-12-20 | lane/qa-device | 2261d70

- Added content and catalogue at priority 6 in [the roadmap](spatial-quality-plan.md). Implemented a 50 degree Home surface at 2 m with an installed-first catalogue and session recent item. Music and Friends access from the dock. Reproject hand pixels onto the live image plane, place the contact marker on the actual control ray and cancel a press on lost tracking.
- In progress. EditMode checks running. Need local rendering, APK verification and eventual headset alignment tests. No device access or co-founder requests.

## 2026-12-20 | lane/qa-device | 8d2b0a6

- 330/330 EditMode passed at 2261d70. Added EnvironmentShots.Launcher. Center and offset desktop views under Builds/Spatial. First render exposed rain over the panel. Fixed render order, preview camera sky and dock initialization. Second center view verified. Test install state simulates Cinema available. ARM64 QA rebuild next, no installation. No co-founder requests.

## 2026-12-20 | lane/qa-device | e2990ee

- Replaced the featured item with twelve equal Home icons. Added soundtrack play and pause below Friends and [phone access](headset-apps.md) with user-picked file/folder access, launchable apps, Browser and YouTube links, Mirror and Cinema routes. Android handles external viewers and approvals. No embedded browser.
- EditMode 330/330 including all 16 Home targets. BBAccess compiled with Android SDK. Browser check verified grid and 96 s player placement. The build already underway at steering time was the earlier layout. Updated Unity render and new APK pending. Device untouched, no co-founder queue.

## 2026-12-20 | lane/qa-device | e2990ee grid build verification

- New grid APK built with zero errors. ARM64 com.bombayblues.vr.qa, 199242209 bytes, SHA256 5396CE4E952E750C87E2B90B10B1E4F2C7204B4B4FD68AD6434427810E8F0C43. DEX and manifest include BBAccess and BBCompanion. No MANAGE_EXTERNAL_STORAGE, QUERY_ALL_PACKAGES, READ_CONTACTS or SEND_SMS.
- Verified center view and measured all twelve icon positions across desktop offset renders. Vertical mismatch about 0.1 pixel maximum in this setup. Updated local standalone viewer with soundtrack below Friends. No phone installation. Pending physical file selection, navigation, Mirror consent, playback, speech, hand overlap and sustained Cinema checks. No co-founder queue.

## 2026-12-21 | lane/qa-device | 370fbcc

- Built original pinch recognition and adaptive pointer motion over the existing landmark input. Added camera freshness checks, overlap cancellation, intention-based aim timing, gesture sample gating, slider cancellation and room touch drift rejection.
- Initial desktop pass 342/342 with synthetic 30 Hz RMS jitter 0.1611 to 0.1051 degrees. Added two more regressions for palm collisions and depth drift. Next rerun EditMode and build the QA APK. Device untouched under build-only instruction. No co-founder device requests.

## 2026-12-21 | lane/qa-device | 370fbcc desktop verification

- Unity EditMode passed 344/344 at 370fbcc. [Interaction guide and replay](hand-interaction.md) covers per-rate RMS angular error and the pending physical tests. Raw versus filtered synthetic stationary yaw was 0.1616 to 0.1207 at 15 Hz, 0.1611 to 0.1051 at 30 Hz and 0.1611 to 0.0963 degrees at 60 Hz. Six-degree step response within 0.001 degree on the first sample. Real-world precision and latency remain unmeasured.
- Next build and inspect ARM64 QA. No installation, device checks or co-founder requests.

## 2026-12-21 | lane/qa-device | 370fbcc Android build verified

- Unity 6000.6.8f1 development build succeeded with zero errors. Local BombayBlues-Hands-370fbcc.apk, com.bombayblues.vr.qa ARM64, 199242231 bytes, SHA256 EC0401DB07E4AF607E0F928B549B7BBDBDD9C9574F16587433B16FA86A8DC1C3. APK signature v2 and archive integrity passed. Verified BBPointerMotion, BBPinchIntent, BBHandCursor and AimBeforePinch in packaged IL2CPP metadata. No generated files published.
- Build only. Next physical check when authorized is the [hand comparison](hand-interaction.md), including dim light, two-hand loss, small controls, and thermally limited tracking. Home phone access and Cinema endurance checks still open. No co-founder test request.

## 2026-12-21 | lane/qa-device | 76d4ed0

- Installed 370fbcc in place on Moto G57 Power. Verified device APK SHA256. User reported the hand rapidly disappearing and a poor outline. Added a short render-only hold and fade, smoother contour and knuckle coverage, camera-ray alignment independent of depth, and a second contact path for foreshortened pinches.
- Ran public left and right finger-tapping clips in the Unity CPU replay harness. 370fbcc detected 5 and 1 of ten visible closures respectively. 76d4ed0 detected 10 and 10 on those same tuning clips with 9 explicit releases each, then the pinched hand left view. Separate counting video, each hand cropped independently, zero false pinch starts in 794 single-hand frames. Source clips remain outside Git. No handset visual verification yet.
- Next finish EditMode, build and install the revised APK in place as approved. No camera, launch or recording. Co-founder queue empty.

## 2026-12-21 | lane/qa-device | 76d4ed0 installed, 2380efd report

- Passed 348/348 Unity EditMode and built Android ARM64 with zero errors. Signed APK 199248827 bytes SHA256 A10604024014DB86BA49C151BC0F799284066AC832CFCD6EE7660F25E8D16654. Verified runtime contains BBHandVisibility and BBHandContour. Installed in place on Moto G57 Power with approval and verified exact device APK hash and one QA launcher target. App and camera not launched.
- Verified [replay guide](hand-interaction.md) and generated local report under unity/Builds/HandReplay-76d4ed0. Browser check exercised both clips, pinch jumps and slow playback. Median pointer-to-estimated-tip separation reduced from 13.99 to 1.13 px and 14.49 to 0.46 px on tuning clips. Physical hand dropout, outline and screen alignment remain unverified. Next check those in the headset when authorized. No pending co-founder device requests.

## 2026-12-21 | lane/qa-device | 11841b2

- The wearer preferred the earlier behaviour. No screen clip was captured. Stop arrived after the start signal and before the capture command. Read existing QA logs only. During two adjacent 10 s Your Room windows on 76d4ed0 the cursor yielded to gaze 105 and 88 times, despite zero reported detector losses in the corresponding four 5 s samples. AR processing averaged 137–144 ms with roughly 20 images/s.
- Separated the 190 ms delivery-age check from a 125 ms post-delivery expiry and added counters for distinct pose loss causes. The simulated 20 Hz delivery and 60 Hz render regression using the two measured average ages alternately switched 100 times under the former rule and zero under the new rule. Passed 350/350 Unity EditMode tests. Desktop simulation only, no replacement APK built or installed. Next verify pose counters, hand contour and interaction continuity in an authorized live comparison. No co-founder changes or Android requests.

## 2026-12-21 | lane/qa-device | f047102

- Simplified hand input to index aim and pinch to select or drag. Your Room displays a fingertip dot and thumb ring merging into a green pinch with a separate target ring. Removed the inaccurate hand cutout, direct poke and grip-to-move. Kept explicit gestures, game grips and the timing fix from 11841b2.
- All 351 EditMode tests passed including marker geometry and pinch / drag checks. Next build Android ARM64 and verify the approved in-place install on the Moto G57 Power. No launch, camera or recording. Headset stability and alignment still need wear testing. No co-founder device requests.

## 2026-12-21 | lane/qa-device | f047102 installed

- Unity built Android ARM64 with zero errors. Signature and ZIP verified. Installed the 199242846-byte QA APK over 76d4ed0 on Moto G57 Power with adb install -r. The local and installed APK SHA256 both matched C3FE61C9379E542EDB22ABBE4AE302ED2C43F90D312F6395C120069E7073ADB4. Verified one Bombay Blues package and its QA launcher. No launch, camera, microphone or recording.
- Fresh desktop replay on the existing PARK tuning clips detected ten pinch starts and nine explicit releases on each hand, with the last pinch leaving frame closed. Median aim gap to estimated fingertip over frames 40–125 was 1.13 px left and 0.46 px right. Zero starts across both 397-frame finger-counting controls. These results measure recognition on known samples and do not establish live headset accuracy.
- Next check flicker, marker alignment over buttons in each eye, click accuracy and interrupted drags in Your Room when live testing is authorized. No pending co-founder Android requests.

## 2026-12-21 | lane/qa-device | 06beca9

- One requested Penthouse screenshot showed a hand over the launcher alongside a stale loss notice. Kept the image local. Reproduced thumb roll reversal and stretched joints in six failing cases. Stabilized the XR skeleton, smoothed extreme bends and delayed and cleared the warning. Preserved gesture input. Replaced the twelve launcher badges with a generated shared texture and rounded UI geometry.
- Passed 358/358 Unity EditMode tests and inspected Unity's Home render. Pending approved Android update, physical thumb validation and further work on in-headset browsing, persistent side panel and dictation. No co-founder requests.

## 2026-12-21 | lane/qa-device | 06beca9 installed

- Thumb and launcher revision passed 358 EditMode cases and built with zero Android errors. Verified v2 signature, archive, included marker and thumb code, Home art in the build report and SHA256 8E2ABEDBA53D6670047D8BF33DE5ADF7A11533D18DD1B8548F8E8AC5D9B51A23 on both sides of the approved in-place Moto G57 Power installation. One QA package. Did not launch the app or capture more images.
- Physical confirmation of rotation and reach remains open. Next verify browser, Friends and music side panel and message dictation separately. No pending co-founder tests.

## 2026-12-21 | lane/qa-device | e64b8dc

- Browser now uses a private Android display and WebView with in-headset HTTPS navigation, link presses, a virtual keyboard, zoom and page controls. Default Home shows a separate nonmodal Friends and Music canvas. Dictation previews partial speech and enables the Android SMS handoff only on a final draft.
- Passed 369 Unity tests after correcting keyboard cancellation in EditMode. Inspected new Home render. A temporary Android 14 emulator activity exercised the actual Java bridge against a local test document. Measured 1024 × 640 RGBA frames, verified a click by DOM and pixel colour, text input, 616 px scroll, rejection of a file URL and reader shutdown. Editor and native tests are separate. Pending ARM64 APK and integrated testing including phone WebView, headset input, microphone permission and dictation. No user messages sent or contacts read. Co-founder queue empty.

## 2026-12-21 | lane/qa-device | e64b8dc Android build and 76025e1 acceptance notes

- Android ARM64 development build succeeded with zero errors. Verified v2 APK signature, ZIP integrity, WebView and speech bridge classes, Unity browser, tap handling, thumb and sidebar code. Local BombayBlues-Browser-e64b8dc.apk is 199256286 bytes, SHA256 F209302E4DEC509EBA5BBE8D0EB572CB1CB7B4F4AC0DE705F63F690D55F3753C. No APK or private imagery in Git.
- 06beca9 is the last verified installation on Moto G57 Power. The newer browser update is built locally pending separate installation approval. No further phone launch, microphone use, contact access or recording. Next verify the integrated player and dictation with consent, check touch mapping, web input, battery and heat per docs/headset-apps.md. No reported co-founder changes or Android requests.

## 2026-12-21 | lane/qa-device | e64b8dc installed

- Installed the approved Browser, Friends and Music ARM64 QA update over 06beca9 with adb install -r on Moto G57 Power. Verified exact installed SHA256 F209302E4DEC509EBA5BBE8D0EB572CB1CB7B4F4AC0DE705F63F690D55F3753C, one Bombay Blues QA package and its launcher. Android reports WebView 159.0.8154.107, three speech recognition services and a Messages handler. Service presence does not confirm offline language availability.
- No launch, screen capture, microphone use, contact access or messages. Next check live headset browsing and thumb movement, then verify a non-sensitive dictated draft with permission and cancel it before sending. Check heat during web use. No new co-founder work or Android requests reported.

## 2026-12-21 | lane/qa-device | 420fe8b

- Reproduced 22 cursor handoffs in 200 delayed samples. EditMode 368/370, cursor retention and browser resize red. Moto QA showed old dim Home despite active render loop after automatic Cinema dwell. Private recording stays off Git. Next integrate Android Vision detector, stabilize aim and investigate display. Co-founder QA queue empty.

## 2026-12-24 | lane/founder | 134b824 and 9cba1eb

- This account is the founder from today; the 24 December sessions in the co-founder tracker were done here before that was corrected.
- **Immersive 3D (134b824).** Depth now follows motion, goes flat at cuts and leaves subtitles flat. A new moving-edge test measures it: wrong outline pixels 40% to 17%, background shimmer 0.30 to 0.02 px, near and far swapped after a cut 3.4% to 0. Details and downsides in [immersive.md](immersive.md).
- **YouTube and other apps on the Dome (9cba1eb).** Uses Cinema's sharing route: the app stays in front and the phone draws the hall round it. Fill or Wrap, black bars found and cut, seats lit by the picture. On the PC the shipping shaders were drawn from seven views in Chrome's WebGL, the bar finder passed its own test, the Java compiled and the Dome was played through with a pretend controller. **Nothing of this has run on a phone.**
- **Costs.** The video is started before mounting the phone, sharing ends after 30 minutes, the app's sound comes without the hall's acoustics, lasers and sparks are off, and protected apps show black. The Dome's hall is 130,000 triangles an eye, drawn in the phone's own renderer, not yet timed.
- **Catalogue (founder).** GFC and Hunter Inbound replace Clubhouse (on hold) and Wildwater (dropped); Dead Signal becomes a zombie survival shooter. Online: Drone Racer, Night Circuit and Hunter Inbound only. Every game must meet [design.md 11.1](design.md).
- EditMode 378/378.
- **Phone checks waiting, all ours now:** CF-001 Escapes, CF-002 to CF-003 Drone Racer, CF-004 the Dome, FD-001 Immersive 3D comfort and frame time, FD-002 YouTube on the Dome (start, orientation, head tracking, bars, Fill and Wrap by two-finger tap, return, 60 draws a second for 20 minutes).
- Four commits on `lane/qa-device` up to c0e9191 are still only on this computer.
- Next: GFC's record, its look for approval, then its first playable match.

## 2026-12-24 | lane/founder | GFC design and first look, ScreenSnap for Reels

- **ScreenSnap** (founder's rule: in every app and game): a tall 720 × 1280 Reel shape, now the default and remembered; the 20 December pacing fixes brought over from `lane/qa-device`; a test that every app and game can be recorded. Rule in design.md 11.1.
- **GFC**: rules, 24 special moves, who has them, how they meet, the light and the phone budget written in [gfc.md](references/gfc.md). Working and tested on the computer: real ball flight, the meeting rules, ropes of light, 283 movements on our players. The founder rejected the first look; see the next entry. No match plays yet.
- EditMode 394/394.
- **New phone checks:** FD-003 ScreenSnap tall and wide, 30 s each, in Home, Cinema, the Dome and Drone Racer: shape, sound, upright picture, frame gaps.
- Next: the founder judges the look, then the first playable match with six moves.

## 2026-12-24 | lane/founder | GFC playable, new look and menus; Night Circuit brief

- **GFC plays as a whole game on a computer**: seven a side, referee, set pieces, halves, a saved season of six clubs, quick matches, Pro camera and your own eyes, hands, controller or keyboard, opening trailer, music and crowd. Two grounds (grass and a neon city of glass), each clear, in rain or in snow. Weather is look and sound only, by the founder's decision. What is built and what is not: [gfc.md](references/gfc.md).
- **Founder's verdicts acted on:** the first look, an early play-through with folded players and a far camera, and the first menus were all rejected and rebuilt. Now: [grounds and weather](../reports/screens/gfc/look-2.jpg), [play](../reports/screens/gfc/match.jpg), [menus](../reports/screens/gfc/menus.jpg).
- **To try without a phone:** `unity/Builds/GFC-PC/GFC.exe`, made by `DeskBuild`; not in the repository.
- **Checks:** EditMode 408/408. A pretend controller played a season match, half-time, full time and the next match, in both cameras and with nothing in hand.
- **Not done:** a loading trailer, download from our own servers, eighteen of the twenty-four moves, a first lesson, a season of three hours, different kits for each club.
- **New phone check, FD-004 GFC:** 60 frames a second for 20 minutes in the neon city with rain, comfort of both cameras, playing by hand, reading the menus. About 126 draws an eye before merging, so expect work here.
- **Night Circuit (founder):** cockpit view without the bar overhead, several circuits, day, night and rain, drifting on real car physics. Brief and first research in [night-circuit.md](references/night-circuit.md). Nothing is built.
- Next: the founder plays GFC; finish Night Circuit's study and show its look.

## 2026-12-25 | lane/founder | Founder's changes after playing GFC and Drone Racer; Night Circuit's car

- **GFC (founder: "only the character and their physics need to do better, rest is great", later):** both cameras now face from your player to the ball, or the goal when the ball is at your own feet. Measured over a match: 17 degrees off the line on average, turns up to 115 degrees a second.
- **Drone Racer (founder: "epic"):** Easy has an accelerator, there is a Controls page, and the Steady camera is gone. This is the co-founder's product, changed at the founder's request; please merge before working on it.
- **PC versions of any game** to try without a phone: `DeskBuild -game gfc|drone`. Games that don't read keys get the keyboard as a controller.
- **Night Circuit:** study finished, our own car modelled and painted with our brand ([picture](../reports/screens/night-circuit/car.jpg)). Royal Park, 4.2 km, built to look at by day, at night and in rain with vibration, glare, drift, smoke, dust, lasting skid marks and rain on the glass ([picture](../reports/screens/night-circuit/look-1.jpg), film from `CircuitFilm`). Waiting for the founder's verdict; no driving yet.
- **YouTube on the Dome from a PC** (`unity/Tools/live_dome_desk.py`), for the founder to try: the phone's own shaders, YouTube in its own window, nothing saved. The phone version also loses the hairline round films; that change compiled but has not run on a phone.
- **Checks:** EditMode 414/414 with everything in. GFC's match and Drone Racer's three stages and freestyle played through by a pretend controller. Pinch to accelerate and fist to boost have not been tried by hand.
- **For the phone (FD-004, and Drone Racer's checks):** comfort of a camera that turns by itself in GFC, and of the fixed drone camera now that Steady is gone.
- Next: the founder's verdict on Night Circuit's look, then real driving with grip, weight and drift.

## 2026-12-25 | lane/founder | Night Circuit raced by the founder; GILLA studied; three games' next changes noted

- **Night Circuit can be raced on a computer:** real physics, hills, sound, rain on the visor, three laps, three rivals, best laps kept. Founder: "superb". `DeskBuild -game circuit`; the copy already built still has the old dust.
- **Dust built** to follow the ground and the force ("impact and surface dependent"). Seen on film on gravel, grass, a slide and a wall.
- **Noted, not built, by the founder's order:** seven points for [Night Circuit](references/night-circuit.md) (no help, 20 rivals, status low, damage and crashes, penalties, pits, fastest lap); one way to fly and stronger acceleration for [Drone Racer](references/drone-racing.md), which is the co-founder's; better body movement for [GFC](references/gfc.md), with free sources found and their licences read.
- **Eight circuits:** layouts drawn (`tools/art/circuit/circuits.py`), scenery not started.
- **Hunter Inbound:** started; see the next entry.
- **The Dome:** stays open through a hiccup, hall sound on a PC, edge softened less. The softer edge has not been looked at by the founder.
- **NCS songs:** a list to download by hand (`design/music/ncs/songs.html`); they stay on this PC until NCS says yes.
- **Heat and crashes on the phone:** [answer and budget](phone-vr-benchmarks.md). No PC game has run on the phone. One rival car is 40,752 triangles, so 20 of them cannot go there as they are.
- **Checks:** EditMode 422/422, then 3/3 new dust tests. A pretend keyboard raced a whole race in the editor. Nothing on a phone.
- Next, for the founder to choose: measure Night Circuit on the phone, the seven points, the eight circuits, or GFC's bodies.

## 2026-12-25 | lane/founder | 0080c1e, 2c12c9b, b4bd83a | Hunter Inbound's monkey and monster

- **Built:** a customisable monkey and a monster on one skeleton ([record](references/gilla.md)). They run, jump, grab, throw, get knocked over and get up, with fur, separate fingers and moving faces.
- **Founder's corrections, done:** walls are slapped and jumped off, up and along, never climbed (at most seven pushes before a floor; the limit is ours). The chest and arms lead and the lower body follows after, 11 to 13 cm behind while running; a spring error had thrown it ahead. The monster has two long clawed fingers and a thumb. The founder has not yet given a verdict on the new film.
- **Longer, fewer, faster strides** (founder: "the stride is longer with less steps"): 9.6 m/s with a hand down every 2.7 m, 3.5 times a second; it was 6.8 m/s at about twice the steps for the distance. The monster does 10.2 m/s. Hand and stick controls for it are written in the record, not built or tried.
- **Voice:** mouths follow the player's microphone and a shout becomes a scream. Every monkey sounds like a child, a monster deep, about 40 ms late. Sending voices to friends is not built.
- **Monsters studied up close, hands too:** a weapon hand, power and weakness is designed for each of ours. None is built.
- **Checks:** EditMode 439/439. A planted hand slides 0.0 cm. A body and its physics cost 0.11 to 0.16 ms a frame on the PC; fur drawing and the phone are not measured. The microphone was tried with recordings, never with a person speaking live.
- **Known flaws:** your own hands cross for a moment on landing; a thin crease shows at a sharply bent elbow. `HunterFilm` stops after about 750 pictures in one run, cause unknown: film two clips at a time.
- **Not playable yet:** seen only in a bare test room.
- **The Dome on the phone:** a test build (com.bombayblues.vr.qa) with the Dome is installed on the Moto G57 Power for recording a trailer. Nothing is recorded, and there is no result for CF-004 or the crashes yet. The Dome is not in the normal app build.
- **PC disk:** 56 GB free after a clean-up the founder approved. Unity's cache in the `lane/qa-device` copy is gone, so its first opening will be slow; its 4 unpushed commits are untouched.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December.
- Next: the Regal picture palace, the first of six maps, decorated on floor, walls, ceiling and props and shown in six directions. Then sounds, the see-through alert, ways to be caught, and bots, so one person can play as monkey or monster. Server choice and prices go to the founder before anything goes online.

## 2026-12-25 | lane/founder | Hunter Inbound's first map: the Regal

- **Built:** lobby with two stairs and a gallery, hall with rows to crawl under, balcony and four boxes, stage and backstage. All floors, walls, ceilings and props carry our own drawings. [Six directions of five spots](../reports/screens/hunter-regal/six-directions.jpg); how it is made and what it copies from life is in [the record](references/gilla.md).
- **Size:** 60,514 triangles in six pieces with one material; light worked out beforehand.
- **Tried by computer-driven bodies:** a monkey and a monster ran from the street doors to backstage without getting stuck, and a monkey jumped along the hall's wall.
- **Not built:** projection room, roof and neon sign; projector beam, swaying curtains, things to knock, open or throw; design.md's "something moving in every quarter" is met only in the lobby towards the street and in the hall towards the screen.
- **Not checked:** the phone, both eyes, a person playing.
- **Checks:** EditMode 440/440, one new (the map's size, solids and light).
- Next: the Regal's moving things and upper rooms, or controls and bots so one person can play in it.

## 2026-12-25 | lane/founder | lane/qa-device merged in

- **Joined, on the founder's word:** the newer Home (app grid with Browser, Phone apps, Friends and Music), 88 commits up to c0e9191, four of them never pushed before. Phone builds from `lane/founder` now have it. The Dome test build of 25 December did not, and had put the older Home on the phone.
- **Clashes settled:** Cinema keeps the shared hall sound and the movie trial; ScreenSnap keeps our line; two identical tests had doubled and one copy went; these notes are in date order.
- **Checks:** EditMode 526/526. An Android build of the same merge, made in a separate copy, succeeded. This branch itself has not been built for or run on the phone.

## 2026-12-25 | lane/founder | The Regal made cleaner

- **Founder:** "the rooms have to look cleaner - you have over decorated". Patterned walls, carpets and ceilings are now plain cream, sage green, deep red and brass; each room keeps one or two features. The rule is in design.md 3.2a and starts the next maps. The founder has not yet seen the new version in play.
- **Taken out:** patterned coffers and rays, both masks, most posters, half the lamps, extra trunks and trim. Kept: everything play needs, and the rain, film, mural and floor sun.
- **Size:** about 45,000 triangles, from 60,514. [Six directions](../reports/screens/hunter-regal/six-directions.jpg).
- **Checks:** the monkey and monster run the same route to backstage. EditMode 526/526. Not on a phone.

## 2026-12-25 | lane/founder | 1f7bba0 (Night Circuit), 3d165c6 (Hunter Inbound)

- **Night Circuit, points 1, 3, 5 and 7 of the founder's list:** no driving help, one slim status row low in the view and a live wheel screen, penalties, lap parts, fastest lap, results and records. The first part of point 4: hits cost grip and power. The car's own traction control and anti-lock brakes stay. Details in [the record](references/night-circuit.md).
- **PC version** built (270 MB, 0 errors) and opened for the founder. No verdict yet.
- **Hunter Inbound, the founder's corrections:** torso stiff in one piece, head, torso and arms in new proportions, small hands, torso rests on the floor when both arms are up, monster exactly as fast as players (9.6 m/s), six tools made and worn. A monster can swing its arm, with 0.42 s of warning. This undoes the loose back of 6bbdeee, which misread the founder.
- **Not built:** each tool's own power; most of the 27 ways to be caught; controls, so nobody can play Hunter Inbound yet; breaking parts, fire, 20 cars and pits in Night Circuit.
- **Checks:** EditMode 532/532. A computer driver won a two-lap race with no penalty. Filmed bodies ran, climbed the Regal's stage, threw, caught and struck; planted hands never slid. Nothing here has run on a phone.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 has no phone result yet.
- Next: the founder's word on both; then Hunter Inbound playable by one person with hands, controller and simple bots.

## 2026-12-25 | lane/founder | f44847e | Hunter Inbound: damage, blood, all 27 deaths, frightened faces

- **All 27 deaths from the founder's video** are made one by one and filmed: 1 punched, 2 neck stretched, 3 slammed, 4 stabbed, 5 head sawn, 6 head bitten, 7 hammered flat, 8 thrown at a wall, 9 arms then killed, 10 pulled in half, 11 sawn in half, 12 sawn from inside, 13 arm by arm, 14 sliced in the air, 15 skewered, 16 infected, 17 shapeshifter, 18 into another, 19 many at once, 20 shark, 21 screamer, 22 bear, 23 little one, 24 dynamite, 25 statue, 26 falling door, 27 shutter.
- **Damage:** three punches kill, a tool does more. Bruises, running cuts, a swollen eye and a trail of drops show it.
- **Blood:** drops, splashes, pools, raw ends and loose parts, with fixed limits (320 drops, 200 splashes). It can be switched off: cotton instead. No menu row for that yet.
- **Faces, the founder's correction:** 21 moods cut to 12 that differ; fear grows as a monster nears, with crying, tears, sweat, chattering, shaking and cowering. A test refuses look-alikes.
- **Downsides:** blood raises the store rating of the whole app to about 16+ or 18+, even with the switch. No sounds. The cellar, door and shutter are not in a map. Nobody can play it yet. Never run on a phone.
- **Checks:** EditMode 565/565, one of them for each death from start to end. Every death filmed and looked at. A body and its physics cost about 0.12 ms a frame on the PC.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- **Night Circuit** (damage, pits, 20 cars, circuits) is being built in its own session in the same folder; its files are not in this commit.
- Next: Hunter Inbound playable by one person with hands, controller and simple bots; each tool's own power; sounds.

## 2026-12-25 | lane/founder | bec4115, 52c27d5 | Night Circuit: the founder's whole list

- **Damage:** each part has its own state. Bent wings, bent arms, burst tyres, overheating, brake failure and engine fire all show and all change how the car drives. Rivals get the same rules. Big crashes are watched from beside the road in slow motion.
- **Pits:** three tyres, fuel as weight, a lane with an 80 km/h limit, a crew of our own. A full race needs one stop.
- **Field and circuits:** 20 rivals on one setting, the Rivals button gone, nine circuits in the menu with their own records.
- **Checks:** EditMode 555/555 on a copy without the newest Hunter Inbound tests. Whole races in the real game at Royal Park (day), Harbour Steps and Red Hills (rain) and Neon Docks (night), with pictures read; all nine circuits raced without pictures. Found and fixed on the way: grey mirrors, a status row cut by the car's nose, a queue that never cleared behind a stopped car.
- **Downsides:** nothing has run on a phone, and this is the heaviest thing we have. Bodywork bends and breaks off but does not crumple. In rain some rivals still slide off at Royal Park's first chicane. The other five circuits were not driven to the flag in the game itself.
- **PC build** opened for the founder: `unity/Builds/NightCircuit-PC` (not in git).
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays it; then frame rate and heat on the Moto G57.

## 2026-12-25 | lane/founder | 6d4a033 | Night Circuit: a tougher car, and a way out when it can't go on

- **The founder's verdict:** effects are right, but two or three crashes lead to a fire or a lost tyre, and a car on one tyre is forced to race on. Both fixed; the effects look as they did.
- **Measured first:** one missed corner with braking 0.8 s late burst a tyre in 74 of 100, tore off a wheel in 48 and lit a fire in 23. Now none of the three. Up to 130 km/h straight into a wall only bends things, and one crash counts once. Old and new limits are in `docs/references/night-circuit.md`.
- **When the car is finished** (a wheel gone, two burst tyres, no brakes, a dead engine, an empty tank): it is stopped within six seconds and a panel offers Tow to pits, Retire, Race again or Change race. Retire is in the pause menu too. Rivals pull off and retire.
- **Checks:** EditMode 598/598; after it, one line that aims the crash camera changed. In the real game: a wheel lost, towed and raced to the flag at Royal Park and at Red Hills in rain, and retired at Neon Docks. Found and fixed on the way: a car crept off its marks in the box, and the panel came back while the crew was still at work.
- **Downsides:** careless driving is punished less than in a real car. The tow is dark for two seconds, not shown. Hands are not connected to the car yet, so only the panel takes them. Nothing has run on a phone.
- **PC build** renewed and opened for the founder: `unity/Builds/NightCircuit-PC` (not in git).
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays it again; then frame rate and heat on the Moto G57.

## 2026-12-25 | lane/founder | d6b0391 | Night Circuit: slow motion only for the big moments

- **The founder:** "not every small damage % needs a slo mo, only failures, critical breakdowns, pit crew and similar". Until now any hit over 43 km/h started it.
- **Starts it now:** a wheel torn off, a tyre bursting, fire, a dead engine, no brakes on two wheels, a car that can't go on, your crew changing the wheels, and winning. No hit does, however hard, unless it breaks one of these. One event is one view.
- **While you watch** the car is kept on the road, and you get it back straight and at a fair speed. The crew's view slows the race clock too, so the stop costs the same, and you are back before you may go.
- **Checks:** EditMode 606/606. In the real game: five laps of Red Hills and seven of Royal Park in rain, each with a stop and three knocks, gave one view each, the crew. A lost wheel and a burst tyre gave one each, a win one.
- **Downsides:** a spin that breaks nothing big is now lived from the seat, which can make people queasy in a headset. A stop lasts two to three seconds longer for you, not for the race. Nothing has run on a phone.
- **PC build** renewed and opened for the founder: `unity/Builds/NightCircuit-PC` (not in git).
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays it again; then frame rate and heat on the Moto G57.

## 2026-12-25 | lane/founder | f44847e | Hunter Inbound: the deaths and the fear are approved

- **The founder's verdict** on the 27 deaths and the frightened faces: "these are good". No change to either.
- **Both games together:** EditMode 588/588 on 020f86e.
- **Open:** which comes first, one playable round on the PC (controller or keyboard, one computer monster, the Regal) or the hand-running test on the phone. Nothing is being built until the founder says.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.

## 2026-12-26 | lane/founder | db30dd2 | Night Circuit: solid walls, true steering, faster rivals who pit, twice the damage

- **The founder, after playing:** cars go through walls, steering doesn't follow the arrows, rivals are slower and never forced to pit, damage at twice the rate.
- **Walls:** outside tight corners on five circuits the game lost track of the car, and two barriers crossed themselves. Fixed. None of about 19,000 test cars gets through a wall on any circuit; before, about 1 in 40 did.
- **Steering:** slide control and stability control steered against the keys, and a bent arm pulled too hard. Now the car and the wheel you see go the way you press.
- **Rivals:** 0.88 to 0.74 of what the car can do, was 0.67 for all. The founder's best laps are 0.73 to 0.89. Everybody makes one stop in every race, the player too, or gets +30 s.
- **Damage:** every hit takes twice as much. What a single extreme hit does alone is unchanged.
- **Checks:** EditMode 630/630, before one last change to how far the wheel you see turns. Two real 3-lap races, Lake Bowl and Temple Esses: 20 of 20 rivals stopped. 27 whole races without pictures on all nine circuits: nobody lost.
- **Downsides:** rivals don't adapt to the player, so a very good driver will win every time. A stuck rival is put back on the road and may be seen to jump. The stop makes a 3-lap race 12 to 20 s longer. Nothing has run on a phone.
- **PC build** renewed: `unity/Builds/NightCircuit-PC` (not in git). Built from a temporary copy with the committed Hunter files, because another session was editing those.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays it again; then frame rate and heat on the Moto G57.

## 2026-12-26 | lane/founder | da3f683 | Hunter Inbound: the whole game, playable on the PC

- **The founder:** "continue complete hunter inbound". Built whole, alone against bots: Hunt, Shapeshifter, eight Night Shifts, free play; the Regal and a second building, the Sea View Lodge; seven monsters and four night creatures, each with its own face, build, colours, headgear and power; seven monkey powers. The 27 deaths and the fear are as approved.
- **Controls:** hands, controller, headset button, keyboard and mouse. A one-minute lesson for each.
- **Round it:** menu in the lobby, settings (blood off, calm speed, turning, rivals, microphone off by default), pause, saves with a fallback, own sounds and four songs, a 39 s opening trailer cut from real matches, a cover. Pictures: [matches](../reports/screens/hunter-game/match.jpg), [monsters](../reports/screens/hunter-game/monsters.jpg), [pages](../reports/screens/hunter-game/pages.jpg), [Regal](../reports/screens/hunter-game/regal.jpg), [Lodge](../reports/screens/hunter-game/lodge.jpg).
- **Found by letting bots play hundreds of rounds:** the Regal's upper walls could be walked out of; a wedged body never got free; bots hopped beside shut doors, so some nights never ended. All fixed.
- **Checks:** EditMode 666/666, then whole rounds again 30/30 after making that test shorter. Monkeys win about 9 in 10 hunts on easy, 1 in 3 on normal, 1 in 16 on clever; nights 1 to 4 nearly always, 5 to 7 about half, night 8 never yet, all by bots alone. PC build opened: trailer and menu run without errors. **Not done:** nobody has played a round in the PC build yet; sounds and songs were measured, not listened to.
- **Downsides:** bots don't talk, so Shapeshifter alone is about what you saw. Online for 11 is not in it. The numbers come from bots, not people. Hands were tested with made-up movements, never a camera.
- **Missing from design.md 11.1:** the loading trailer and the hosted download, which no game has yet and the shared app must bring; recording it with ScreenSnap is untried.
- **PC build:** `unity/Builds/HunterInbound-PC` (not in git). It is not in the phone app's list of reviewed games.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays it; then hands, comfort, heat and frame rate on the Moto G57; then online.

## 2026-12-26 | lane/founder | 24488f2 | Night Circuit: reverse

- **The founder, after playing:** "reverse option is not there". True: the brake only stopped the car.
- **Now:** once the car stands, hold Down, S or the left trigger and it backs away, up to 30 km/h, with R on the dash. Accelerate and it stops, then goes forward. In the pit lane and on fire it takes a new press, so holding the brake there never moves you; past your box you can now back into it. Backing into somebody is your fault, by the referee's rules.
- **Found on the way:** a car standing in gravel or on wet grass often couldn't move at all, either way (102 of 106 in wet gravel). Now none of about 1,000 test spots on nine circuits holds a car, for rivals too.
- **Checks:** 660 of 661 EditMode tests passed, all of Night Circuit's among them. The one failure is Hunter Inbound's unfinished entry in the app's list, another session's work; its whole-round tests were left out, too slow while that work goes on. In the real game the car backed 18 m off a wall in 3 s and drove on ([pictures](../reports/screens/night-circuit/reverse.jpg)). 18 whole races: 20 of 20 rivals stopped, nobody lost.
- **Downsides:** rivals don't reverse yet; a stuck one is still put back on the road. Everybody gets off the line a little quicker. Reverse was checked with keys only, not a controller. Nothing has run on a phone.
- **PC build** renewed: `unity/Builds/NightCircuit-PC` (not in git).
- **Next:** the founder plays it; then frame rate and heat on the Moto G57.

## 2026-12-26 | lane/founder | 1b4c593 | Hunter Inbound: the school, its basketball court, the dunk, thumps, and your own hands

- **The founder:** "add the school map - its the most famous one and make it large", "ensure the basket ball court", "as a monster i want to dunk the players".
- **Banyan High,** the third building and by far the largest: two floors round a courtyard with a banyan tree, long hall with lockers, classrooms, science room, library, canteen, assembly hall with a stage, pool, gym, and an old end nobody uses. Nights 9 to 12 are in it, so there are twelve. [Twelve rooms](../reports/screens/hunter-game/school.jpg).
- **The court:** 22 by 12.6 m, painted keys, long arcs, a real basketball, a board that keeps monkeys against monsters. Look at a hoop and throw: two points, three from outside the arc.
- **The dunk:** a monster holding somebody may carry them to a hoop (6 seconds on the court instead of 1.5) and throw: it leaps, puts them head first through the ring, hangs from the rim, drops down. All seven monsters can; bots do it too. [Pictures](../reports/screens/hunter-game/dunk.jpg). It is a 28th way to go; the approved 27 are untouched.
- **Thumps and footsteps:** the founder asked for monsters that "come with thumps - like trex thumps" and "normal footstep sounds for players". Monsters thump, and loose things near by hop; the two that sneak don't. Players have ordinary footsteps. The view never shakes.
- **Your own hands** ("i want to play with hand controls and do actual hand walking and killing"): each arm goes where your real hand goes. Pull with an open hand and that hand stands on the floor while the body passes it, one footfall a pull. Whichever fist you close catches (the left one if the right holds a tool), and they hang from it. Swing a fist and the blow lands at once; swing while you hold somebody and that ends them. The setting for the taking hand is gone.
- **On the phone's list:** Hunter Inbound is now the seventh title of the Android app, as a signed download.
- **Fixed on the way:** a piece couldn't be picked up when remains lay round it, or beside a door, so a night could not be won; a piece at the bottom of the pool comes back; throws from 10 m clipped the ring; a raised fire shutter stood in the doorway of the floor above, also at the Lodge; the Lodge's windows flickered like a film.
- **Checks:** the whole EditMode suite on the PC, 725 of 726. The one that fails is night 5: at the Lodge the bots kept falling into the sea fetching a key that lies at the upstairs veranda railing, and that round ran out of time. Not fixed yet. The app's signed downloads were checked against the build.
- **Downsides:** nights 8 and 12 have never been survived by bots alone. The school's light picture takes about 16 MB more memory on a phone. The ball helps you aim, so it is easier than real basketball. The board's points buy nothing. The opening trailer doesn't show the school. Sounds were measured, not listened to. **On the Moto G57:** test build installed as an update, the game downloaded and opened, no errors in the first minute. Not played on the phone yet. With the phone lying still, warm and on its cable, it ran at 47 to 49 frames a second, and after about 25 seconds the phone's heat protection took it down to 30, so the 60 frames a second gate is not met.
- **PC build** renewed: `unity/Builds/HunterInbound-PC` (not in git).
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays the school and dunks somebody; then hands, comfort, heat and frame rate on the Moto G57; then online.

## 2026-12-26 | lane/founder | 86019d2, e13ce14, d10b2ee | Hunter Inbound: hands on the phone

- **The founder, on the Moto G57, without a headset, the phone held in one hand:** "poor hand detection", "both hands not detected simultaneously", "my character is always moving", "only my hands should be detected and shown ... right hand as right and left as left", then of the version of 15:51: "not able to properly follow hand and do actions - detection also not accurate".
- **Rule since then:** every move has a one-hand version, because the other hand holds the phone.
- **Why it ran by itself:** the guessed distance of a still hand leaps by centimetres and counted as pulls. A pull must now get somewhere over several looks, and distance counts only as far as the hand's size in the picture agrees.
- **Why the hand didn't follow:** the arm was scaled from the shoulder and trailed behind the running body, 14 to 22 degrees off; now about 2, at any speed (PC tests). It was also smoothed twice, and the fingers on screen didn't close with yours. All changed.
- **Why actions failed:** a fist counted for 0.12 s only. Closed up to a second too soon it still grabs now; a hand lost in the middle of a throw still throws.
- **Detection:** the search for a second hand no longer holds up the first; one empty picture no longer drops a hand; a 10 ms shutter instead of 30 while hands are played with; a hint when hands leave at the bottom of the view.
- **Also:** only your own hands are shown, right as right; friends grow bolder late at night, so nights 4 and 9 no longer stall; the bots no longer fall into the sea on night 5.
- **Checks:** all 748 EditMode tests pass on the PC. **On the phone:** the version of 15:51 kept a hand for a median of about 0.65 s, 45 of 96 losses in the lowest third of the picture, both hands together in 118 pictures or more, severe heat and 30 fps. The new version (d10b2ee) is installed and opens; **not played yet, so none of its gains are proven there.**
- **Measuring:** this build changes between the short and the normal shutter every 20 seconds, to see which one keeps a hand longer.
- **Downsides:** the camera itself hands its pictures over about 0.1 s late; the hand overshoots a little when you stop suddenly; the short shutter is darker and noisier; an arm disappears when the camera loses the hand; hands first costs heat, which is not solved.
- **Waiting for the founder:** whether up to a minute of the back camera may be recorded while playing (kept on the phone and this PC, never uploaded, deleted afterwards), to replay real hands on the PC. The recorder is built and off.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays it; read the phone's log; choose the shutter; then heat and frame rate.

## 2026-12-26 | lane/founder | ce75d45 | Night Circuit: a map, and the next curve

- **The founder:** "what would help is a navigation or map with my position on it. I am not aware of the curves etc and it impacts my performance".
- **Map** over the left front tyre: the whole circuit, slow bends red, middling ones amber, you as a blue arrow, rivals as dots. The menu shows the same one.
- **Next curve** over the right front tyre: an arrow bent like the curve, metres to it, the speed to take it at, and a small arrow if another follows. Amber shortly before you must brake, red with "Brake" when you must. Facing the wrong way, it says so. It never brakes or steers. M or D-pad left puts both away. [Seen from the seat](../reports/screens/night-circuit/map.jpg).
- **Checks:** a pretend driver, flat out until the sign says Brake and 0.3 s late, got round all nine circuits, dry and in rain, without meeting a wall, 6 to 10 percent slower than the best rival's pace. Three test races in the real game. EditMode 783 of 785; the two others, HunterRoundTests.NeitherSideAlwaysWins, ran past their three-minute limit on a busy PC, with no wrong result.
- **Downsides:** the plates hide the front tyres; you look about 20 degrees aside for them, untested in a headset; the speed is for the racing line; no sound and no line on the road; not tried with a real controller or on a phone.
- **PC build:** `unity/Builds/NightCircuit-PC` (not in git), 18:15, 372 MB, no errors. Opened on the PC, runs.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: the founder plays it; then frame rate and heat on the Moto G57.

## 2026-12-26 | lane/founder | ff2421c | Hunter Inbound: walking with your own hand, and hands read twice as often

- **The founder, playing on the Moto G57:** "my hand detection has improved but i have trouble moving", "my strides should be much faster and longer", "not at all able to move as monster".
- **Why:** they pull as if on a rope, so the hand closes on its way down. Only pulls of an open hand counted: on their own recorded minute the game moved them 3 % of the time, at about a third of full speed. The monster uses the same hands; nothing else held it, but for some 9 seconds at the start of a round.
- **Now:** any arm coming down counts, open or closing. A normal pull is full speed (9.6 m/s), one carries you about 6 m, in a row about 10. A hand held still stops you; slow pulls are quiet. On that recording: moving 76 to 90 % of the main stretches of walking.
- **Detection:** hands are followed on a thread of their own, a lost one gets two more looks, the arm tells left from right, and the game is drawn at a steady 30 a second while hands are followed. The recording played back on the phone, one hand: 21 looks and 14 hand positions a second, before 14 and 7. With two hands in view only a little better.
- **Checks:** 171 hand and movement tests pass. All of EditMode: 794 of 796; EveryNightCanBePlayed(9) and (10) ran out of time, and passed when run again alone. Earlier today it was 7 and 11.
- **On the phone:** the build of 21:57 (detection, old walking) was played. **The walking is built (22:25, not in git) but not installed: the founder needs the phone. Not played yet.**
- **Downsides:** below the 60 fps gate on purpose while hands are followed, so turning the head is less smooth, and the picture is softer; lowering your hand to rest takes a short step; nothing can be picked up at a run; very fast swings still lose the hand; about 0.1 s behind; heat is not solved.
- **Open:** bot rounds at the school now and then stall until time runs out, on other nights each time.
- **Private:** the founder's camera recording is on the phone and this PC only, and is deleted when the tracking work is done.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December. CF-004 still waits for a phone check.
- Next: install when the founder says the phone is free; they play as monkey and as monster; read the log; then heat and frame rate.

## 2026-12-28 | lane/founder | c4b2cd5, 5cb806f, 3a2d19e | Hunter Inbound's rounds end; the founder's verdict; Abyss studied

- **The founder:** "only night racer and dome are good enough. GFC is certainly not. Drone Racer needs improvement. Hunter inbound even v1 is not ready." Then: design the others to our benchmark games, starting with Abyss, and "we have to complete everything in next 3 days".
- **Hunter Inbound (c4b2cd5):** rounds that never ended are fixed: doors with full hands, pieces nobody can reach, bots that get stuck.
- **Checks:** all of EditMode, 805 of 805. The two that ran out of time on 27 December did so because the PC went to sleep in the middle (Windows' own log shows it). Test runs now keep it awake.
- **Abyss (3a2d19e):** [record and design](references/abyss.md) from player reviews at source and two VR films. A first look is drawn on the PC; its files are 6083551, and all 805 tests passed again with them in. Abyss is on the co-founder's list; the founder asked for it here.
- **Three-day plan:** a [proposal in the roadmap](launch-roadmap.md), with what does not fit. Not agreed yet.
- **On the phone:** nothing installed or run today. The walking build of 26 December (22:25) lacks these fixes, so a new build is needed.
- **Waiting for a phone:** CF-001 to CF-004, FD-001, FD-002, FD-004, and Night Circuit's first run.
- **Not ours to forget:** about 70 files that Unity rewrites by itself are changed in the folder and left out of git on purpose.
- **Co-founder:** nothing new on `lane/cofounder` since 4ebc696, 24 December.
- Next: the founder judges Abyss's look and the three-day plan; a new phone build, installed with their yes; then Abyss's first dive and Drone Racer's one way to fly.

## 2026-12-28, later | lane/founder | b0ad863 | Abyss: a second look, and seven linked stories

- **The founder:** "Improve the look first." Then: at least 6 or 7 different stories of 4+ hours each, with different thrills and monster interactions, after reading fan fiction; monster interaction above all, choices that change the game, direction, checkpoints, characters, each story ending on a teaser and the 7th the ultimate one.
- **Look:** [second look](../reports/screens/abyss/look-2.jpg), with the [comparison and what is still worse](references/abyss.md). Stills from the PC only. Triangles 97,312 to 143,206 of 150,000; frame rate on the phone not measured.
- **Stories:** [a proposal](references/abyss-stories.md), about 30 hours in all. Nothing built. Archive of Our Own (robot check) and Reddit (closed to our tools) were not read.
- **Checks:** all of EditMode passed, 805 of 805, with the new look in.
- **On the phone:** nothing installed or run.
- Next: the founder judges the look and the stories; then story 1's first dive, whole. The new phone build and the phone checks listed above still wait.

Append dated sessions with branch, code SHA, work, checks, blockers, Android results and next action.
