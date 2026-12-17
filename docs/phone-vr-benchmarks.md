# Phone VR benchmark and acceptance tests

The target setup is a passive viewer, phone gyro, one BLE gamepad and optional camera hands. The first playable comparison is Lantern Range. The other rows below are design targets unless identified as changed. No Quest runtime dependency. No phone results recorded yet.

## What to compare

Use [UploadVR's Quest selection](https://www.uploadvr.com/top-25-best-meta-quest-3-games/) for discovery. These are observations from still images across platforms. They establish composition and hierarchy only. They cannot establish frame rate, latency, tracking quality or comfort. Keep the original assets outside the project.

| Reference image | Visible choice | Bombay Blues test |
| --- | --- | --- |
| [Walkabout Mini Golf, Cherry Blossom](https://images.squarespace-cdn.com/content/v1/5f526bb40c688205a903d329/1600744591316-B5JGZQ1G9PPVWEMPXWRG/WalkaboutMiniGolf-CherryBlossom-Day04.png) | Bright fairway, angular enclosing cliffs and scattered pink landmarks | In Escapes, cover the UI. Identify the location and the foreground, middle and far layers independently. Use a baked background and a small local foreground. |
| [Eleven Table Tennis](https://cdn.mos.cms.futurecdn.net/aNy9hHHccLveCSZi7MJihR.jpg) | An uninterrupted table and a clear net give the ball a scale reference | In Clubhouse, aim along a carrom board edge. Watch an angled bank shot from both seats. The striker must stay on the board. |
| [Bigscreen, PC store image](https://cdn.akamai.steamstatic.com/steam/apps/457550/ss_647cdccd8e17ebb6bb4f5abaa084b6f9fd423fb6.1920x1080.jpg?t=1593155766) | The screen dominates the room. Other people and furniture sit at the edges. | Cinema subtitles must clear the controls and remain visible to both eyes. Park companions beside the viewer. |
| [Pistol Whip](https://static.wixstatic.com/media/9c5f4c_2b0dd090d3a747fe870ebbc13c1f63cd~mv2.jpg/v1/fill/w_980%2Ch_551%2Cal_c%2Cq_85%2Cusm_0.66_1.00_0.01%2Cenc_avif%2Cquality_auto/9c5f4c_2b0dd090d3a747fe870ebbc13c1f63cd~mv2.jpg) | Warm silhouettes against cool architecture separate threats at a glance | Lantern Range uses a warm paper core and a contracting white sight over a target. Check gold versus ordinary lanterns at the far spawn distance. |

## Engine decisions

- [Cardboard for Unity](https://developers.google.com/cardboard/develop/unity/quickstart) provides the viewing baseline. Preserve head orientation one to one. Never add recoil, avatar bob, hand prediction or networking corrections to the eye pose. Derive avatar head motion separately from the recentered pose. Keep hands and positional tracking optional.
- [Meta hand UI](https://developers.meta.com/vr/design/hands-ui-best-practices/) informs the split between direct reach for props and gaze or ray selection for distant controls. Test the same actions with camera access denied. A BLE button is a select input, with no assumption of tracked wrist location.
- [Hand grab](https://developers.meta.com/vr/documentation/unity/unity-isdk-hand-grab-interaction/), [physics](https://developers.meta.com/vr/documentation/unity/unity-isdk-using-with-physics/) and [throwing](https://developers.meta.com/vr/documentation/unity/unity-sample-isdk-throwing/) inform separate held and released states. Existing kinematic grabs suit the blaster. Use fixed-step contact simulation for future sports. The current assisted bolt follows its selected target, so it cannot validate sport collision accuracy.
- [Animation](https://developers.meta.com/vr/design/animation/) and [comfort](https://developers.meta.com/vr/design/locomotion-comfort-usability/) guide feedback. Animate the affected object. Keep a stationary reference during travel. Prefer fixed viewpoints, fades or optional snap turns. Avoid automatic camera roll.
- [Mobile performance](https://developers.meta.com/vr/documentation/unity/unity-mobile-performance-intro/) informs measurement on target hardware. The prototype uses an opaque vertex-lit paper variant, three reusable shot renderers and a shared 448-triangle mesh. A single submesh does not guarantee one total draw call across targets and eyes. Profile actual batches, fill rate and allocations.

The 100 ms palm fit, 55 ms maximum sample gap, 6 m/s cap, 300 ms recovery, 5 degree prop recoil and 120 ms recovery are project tuning values. Check them on device. The fit samples estimated poses each Unity update, including tracker prediction. A slow camera may produce repeated estimates.

## Coverage beyond the first comparison

| Experience | First phone implementation target | Acceptance check |
| --- | --- | --- |
| Home, launcher and hand lessons | World-anchored shelf, recent content, focus outline and a nearby practice prop | Open and leave an app using gaze only. Lose and recover either hand without a stray click. |
| Cinema, browser and streaming | Dim room, one readable surface, transport controls below it | Play authorized content. Show an explicit error for unavailable playback. Check captions and seek. |
| Mirror Together | Shared playhead and seat positions, local playback and voice controls | Rejoin after a disconnect. Check sync, mute and participant removal. |
| Immersive phone screen, video, photos and games | One mode with bounded disparity, stable edges and readable text | Check a fast pan, a still portrait and small type in both eyes. Respect protected surfaces. |
| 360 Explorer and Virtual Tourism | Anchored panorama hotspots with short fades | Keep the horizon level and preserve forward direction through transitions. |
| Scenic Escapes | Beach surf, layered Himalayan ridges and monsoon rain under shelter | Test each location for stereo seams and excessive transparent layers. |
| Immersive Music and Calm | Beat-driven prop motion or slow environmental motion | Pause audio and confirm motion settles with no camera displacement. |
| Space Museum and Memories | Inspectable scale models and a photo rail | Verify rotation and reading from a seated position without reaching past the camera. |
| Skyline Pop and Lantern Range | Distinct balloon and paper materials, one sight and immediate hit feedback | Confirm no shots before Play or after Results. Restart while old targets leave. |
| Drone Racer and Night Circuit | Stable cockpit rim, steering on the vehicle, level horizon option | Run the tightest turn without forced head roll. Pause and recenter. |
| Lantern horror | Static viewpoints, baked pools of light and spatial cues | Reach the exit without forced camera pulls or a hand camera. |
| Penalty Shootout and Clubhouse | Timed aim or board strike using real dimensions and swept contact tests | Replay identical input at different render rates and compare impact positions. |
| VRverse | Seated avatars, head yaw and spatial voice | Remote pose jitter must leave the local camera untouched. |
| Spatial Drawing | Sample a stroke on a chosen depth plane with undo | Tracking loss ends the stroke. Reacquisition creates no bridge across the gap. |
| Bay Echo and Orbit Keeper | Prototype directional audio and anchored orbital targets respectively | Localize a cue and follow one target through a complete orbit while seated. |

## Windows Codex device task

Use a clean checkout of main. Preserve the existing local project and any uncommitted edits. Open docs/android-device-test.md, confirm the connected Android serial and Unity version, then run the following from the repo root.

```powershell
.\unity\Tools\test_android.cmd
```

Stop on any failing EditMode tests, shader import errors or build failures. Inspect the logs in %TEMP%\bombayblues. After QA startup, record the full session in another terminal with the Android SDK platform tools on PATH.

```powershell
adb logcat -v threadtime -s Unity > "$env:TEMP\bombayblues\range-session.txt"
```

1. Start in 3DoF. Capture a view from each eye. Verify balloon highlights still work in Skyline Pop and folded lanterns in Lantern Range have no missing faces, pink materials or eye mismatch.
2. Test gaze and BLE select separately with camera denied. Enable hands and try both hands. Move quickly, hide the gripping hand for 150 ms and restore it closed. The prop should stay held. Repeat open and repeat after 400 ms. Both drops must have zero launch speed. Check the automatic return after two seconds.
3. Fire repeatedly across round end and restart. Check the reticle, eased prop kick, nearby and far shots, scoring and disabled bolts at Results. Confirm the camera stays still during recoil.
4. Repeat rounds for 20 minutes. Keep a second matched run on the previous commit for comparison. Keep brightness, resolution, tracking, battery state and room temperature comparable. Record handset, OS, viewer, refresh rate and build SHA. Compare first and last five minutes. Repeat on a release build before sign-off.
5. Inspect [FramePace] every five seconds alongside [Perf] and the Unity Profiler. Percentiles round up to milliseconds and saturate at 250 ms. maxMs is uncapped. over60Hz counts intervals above 16.67 ms including scheduling jitter. These measure Unity Update spacing, not GPU time or presented frames. Verify actual presentation with a device trace. Target sustained 60 fps, no thermal collapse and no recurring missed frames. Report failures and attach captures before claiming readiness.
