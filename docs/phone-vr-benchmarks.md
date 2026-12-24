# Phone VR benchmark and acceptance tests

The reference setup is a passive viewer, phone gyroscope and Bluetooth gamepad. Camera hands are optional. The last two columns below define experiments and acceptance checks. Only the [build tracker](build-tracker.md) records implementation status. Retired target games, Lantern and other legacy demos belong in internal diagnostics only.

## Flagship reference matrix · 17 December 2026

| Experience and source | Reference technique | Original Bombay Blues implementation target | Check on the phone |
| --- | --- | --- | --- |
| Penthouse Home · [Apple spatial layout](https://developer.apple.com/design/human-interface-guidelines/spatial-layout/) and [WWDC23 presentation transcript](https://developer.apple.com/videos/play/wwdc2023/10076/) | World placement and small differences in perceived depth communicate focus. | Place the dock at a fixed location beside the lounge furniture. Use a light response and shallow lift for selection. Leave the ocean view clear. | Hide all UI. Identify the nearby rug and furniture, balcony edge and coastal skyline separately. Turn away and back, then verify the selected tile remains anchored and readable in both eyes. |
| Cinema · [Bigscreen store gallery](https://store.steampowered.com/app/457550/Bigscreen_Beta/) and supplied All-VR hall reference | The room establishes scale and makes shared viewing possible. | Keep a clear sightline from the raked middle row. Use the project hall dimensions for the screen. Keep a restrained response to sound along the plinth and place companions outside the subtitle area. | Compare the same dark and bright shots with controls open and hidden. Check the lower screen corners, subtitle baseline and seat occlusion from both eyes. Pause and resume audio. Measure drift with two independent clients. |
| BLACKOUT · [London Studio gameplay notes](https://blog.playstation.com/2019/05/28/blood-truth-out-today-for-ps-vr-post-launch-content-detailed/) | Different object handling and reload actions give tangible feedback during a mission. | Build one legible route from the apartment through a failed access panel to extraction. Tie switch travel, sound, room light and checkpoint state together. Animate equipment independently of the viewer. | Complete the 5–10 minute mission with camera access denied. Interrupt a reload, restore a checkpoint and verify inventory, enemy state and unlocked doors. Check that recoil leaves the physical view unchanged. |
| NIGHT CIRCUIT · [Polyphony Digital PS VR interview](https://blog.playstation.com/2016/11/15/how-gran-turismo-sport-makes-the-most-of-ps4-pro-and-ps-vr/) and [VR Tour player screenshots](https://ameblo.jp/psvr-kannrininn0/entry-12320837417.html) | The seated cockpit provides a consistent local reference while the course moves past. | Anchor instruments and mirrors to the vehicle. Preserve independent head movement. Compare wet road highlights and tunnel lighting at two reflection update rates. | Drive the same lap against AI. Check wheel angle, speed and gear against simulation data. Look toward an apex and back. Compare frame time entering a wet tunnel and verify a complete lap, finish and restart. |
| DEAD FREQUENCY · [Creative Assembly interview](https://blog.playstation.com/archive/2014/03/26/behind-terror-alien-isolation-exclusive-interview/) | Behaviour, animation and layered audio work together to establish a responsive threat. | Connect railway relay clicks, emergency lights and a directional threat cue to actual power and patrol states. Preserve a readable route through maintenance corridors. | With headphones, localize a patrol before seeing it, close a door and compare attenuation. Restore power, fail and resume the chapter. Verify the electrical puzzle and inventory survive the checkpoint. |

## Meta Quest 3S benchmark: visual quality and immersive controls · 24 December 2026

Drawn from published specifications, design guides and reviews. No Quest app was run or compared side by side, so nothing here claims parity.

### The hardware gap

| | Quest 3S | Moto G57 Power in a Shinecon | What it means for us |
| --- | --- | --- | --- |
| Pixels per eye | [1832 × 1920](https://developers.meta.com/horizon/resources/compare-devices/) | At most about 1200 × 1080, before the lenses crop it ([1080 × 2400 panel](https://m.gsmarena.com/_moto_g57_power_5g-14282.php)) | We can't match its sharpness. Large type, bold shapes, and nothing thinner than about 2 pixels. |
| Refresh | 72, 90 or 120 Hz | 120 Hz panel; 60 Hz while the camera is on | Steady 60 fps is the gate. |
| Head tracking | 6DoF | 3DoF | Everything is laid out around a fixed seat. |
| Hands | Dedicated tracking cameras | One rear camera, hands only where it can see them | Things to touch go in front, between hip and eye height. |
| Lens spacing | [3 settings](https://www.uploadvr.com/quest-3s-specs/) | Depends on the Shinecon model | The user's model and fit are **not known**. Some models [only take phones up to 6.5"](https://e-catalog.com/VR-SHINECON-SC-G04BS.htm); the G57 is 6.72". |

### Visual quality targets

| Quest reference | Our target | Escapes today (desktop evidence) |
| --- | --- | --- |
| Real depth at every distance | No backdrop pictures; both eyes see geometry | Met: all three places are geometry (design.md 3.2b) |
| [Red Matter 2](https://roadtovr.com/red-matter-2-quest-2-graphics-technical-showcase/): reflections, dynamic light | Water, brass and wet stone respond to the light that is there | Moon and lighthouse on the sea, sky in the bell, firelight on nearby surfaces. No cast shadows. |
| Air and weather | Distance haze, mist, moving weather in every quarter | Met on desktop |
| Steady frame rate | 60 fps for 20 minutes on the G57 | **Not measured.** Needs the founder's phone. |

### Immersive control targets

| Quest guidance | Number | Our rule |
| --- | --- | --- |
| [Target size](https://developers.meta.com/vr/design/styles_inputs_hit_targets/) | 22 mm at least, 12 mm apart | Grabbable things are 60 mm or more, as phone hand tracking is noisier |
| [Pinch](https://developers.meta.com/vr/design/hands-ui-best-practices/) | Starts under 1.6 cm, lets go over 3 cm | Starts at 5 cm and lets go at 7 cm between the tracked joints (`HandSubsystemFeed`). Wider than Meta's because one phone camera is noisier; the gap stops flicker |
| Touch or ray | Touch to about 46 cm, ray from about 1 m | Touch what is in reach; head-aim beyond it |
| Feedback | Something seen and heard on every contact | Every contact moves the object, sounds, and ticks the phone |
| [Tracking loss](https://developers.meta.com/vr/design/hands-limitations-mitigations/) | Let go of what is held | Same, and a returning hand never triggers a touch on its first frame |
| [Direct touch and grab](https://developers.meta.com/horizon/blog/introducing-first-hand/) | Push, grab, throw | Beach: stir the water, grab and skip stones. Monsoon and Himalaya: strike a bell |
| [Real-world occlusion](https://developers.meta.com/vr/documentation/unity/unity-depthapi-overview/) | Depth sensing hides objects behind real ones | Not in Escapes. Belongs to Your Room; the phone has no depth sensor |

## Shared runtime reference matrix

| Area and source | Engineering application | Verification |
| --- | --- | --- |
| [Google Cardboard XR](https://developers.google.com/cardboard/develop/unity/quickstart) and [Meta locomotion comfort](https://developers.meta.com/vr/design/locomotion-comfort-usability/) | Preserve one-to-one head rotation, viewer calibration and independent eye projections. Offer fades, snap turns and reduced motion. | Capture both eyes, then check binocular alignment, recenter and subjective comfort inside the actual viewer. |
| [Unity Input Actions](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/Actions.html), [Meta hand grabs](https://developers.meta.com/vr/documentation/unity/unity-isdk-hand-grab-interaction/) and [Unity collision detection](https://docs.unity3d.com/6000.0/Documentation/Manual/ContinuousCollisionDetection.html) | Map equivalent actions across gaze, gamepad and hands. Assign one owner per held object. Reserve continuous collision detection for measured tunnelling risks. | Interrupt a held action by unplugging the controller or losing hand confidence. Release without an impulse. Replay fast prop contact at varied render rates with a fixed physics step. |
| [Meta Movement sample](https://developers.meta.com/vr/documentation/unity/unity-sample-movement/), [Unity two-bone IK](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/constraints/TwoBoneIKConstraint.html) and [Meta XR Audio](https://developers.meta.com/vr/downloads/package/meta-xr-audio-sdk/) | Separate inferred elbows and torso motion from tracked head data. Position remote voices relative to avatars. Meta examples inform design only. | Disconnect tracking mid-gesture and introduce packet jitter. The local eye pose must remain stable. Compare left and right voices before and after turning. |
| [Unity URP performance](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/optimize-for-better-performance.html), [Meta Android guidance](https://developers.meta.com/vr/documentation/unity/unity-mobile-performance-intro/) and [Arm mobile VR guide](https://developer.arm.com/-/media/developer/Graphics%20and%20Multimedia/VR%20Downloads/VR%20on%20Arm%20-%20Developer%20Guide%20Unity.v2.pdf?la=en&revision=6643fc9f-599c-4fe2-b898-a6ac0db5e0b5) | Compare baked room lighting, opaque geometry and bounded transparent effects. Isolate the cost of shadows, render scale and extra texture passes. | Profile one variable at a time at identical viewing angles. Check repeated draw calls per eye, transparent overdraw, GPU time and the visibility of foreground material detail. |
| [Android GPU Inspector](https://developer.android.com/agi/frame-trace/frame-profiler), [Qualcomm Snapdragon Profiler](https://www.qualcomm.com/developer/software/snapdragon-profiler) and [Android Thermal API](https://developer.android.com/games/optimize/adpf/thermal) | Measure rendering cost and sustained thermal behaviour before assigning device tiers. | Compare cold and warm frame times, PSS, thermal state and battery temperature. Verify device and graphics API compatibility before relying on GPU counters. |
| [Unity Addressables remote content](https://docs.unity3d.com/Packages/com.unity.addressables@2.7/manual/remote-content-intro.html) | Separate executable functionality from versioned downloadable environments. Keep the last verified local set available during an update. | Interrupt a local test download, reject a corrupted bundle, restart offline and check that the last good environment loads. |

## Research limits

The [Seattle Times roundup](https://www.seattletimes.com/explore/shop-northwest/the-10-best-vr-games-of-2019/) was attempted first but was inaccessible. It supplies no evidence here. The comparison draws on published descriptions, gallery references, interviews, documentation and the WWDC transcript. Full gameplay video review and hands-on comparisons remain outstanding. Gallery references cannot establish latency, comfort, lighting methods or any phone performance figure.

Further research is needed on commercial Gear VR and Oculus Go games, Quest launch titles, the Red Matter series, open-world streaming, sports physics, social and creative tools, and the remaining named references in the product directive. Check exact package versions before using sample APIs. Availability of AGI and Qualcomm profiling on this device remains unverified. The [Android QA notes](device-qa-2026-12-17.md) describe an earlier stationary Home baseline. That workload cannot qualify a new environment or active gameplay.

## Earlier visual references

These stills from the earlier review are preserved for comparison. Their external image hosts have not been revalidated.

| Reference image | Visible choice | Bombay Blues test |
| --- | --- | --- |
| [Walkabout Mini Golf, Cherry Blossom](https://images.squarespace-cdn.com/content/v1/5f526bb40c688205a903d329/1600744591316-B5JGZQ1G9PPVWEMPXWRG/WalkaboutMiniGolf-CherryBlossom-Day04.png) | Bright fairway, angular enclosing cliffs and scattered pink landmarks | In Escapes, cover the UI. Identify the location and the foreground, middle and far layers independently. Use a baked background and a small local foreground. |
| [Eleven Table Tennis](https://cdn.mos.cms.futurecdn.net/aNy9hHHccLveCSZi7MJihR.jpg) | An uninterrupted table and a clear net give the ball a scale reference | In Clubhouse, aim along a carrom board edge. Watch an angled bank shot from both seats. The striker must stay on the board. |
| [Bigscreen, PC store image](https://cdn.akamai.steamstatic.com/steam/apps/457550/ss_647cdccd8e17ebb6bb4f5abaa084b6f9fd423fb6.1920x1080.jpg?t=1593155766) | The screen dominates the room. Other people and furniture sit at the edges. | Cinema subtitles must clear the controls and remain visible to both eyes. Park companions beside the viewer. |

## Additional experience checks

| Experience | First phone implementation target | Acceptance check |
| --- | --- | --- |
| Home, launcher and hand lessons | World-anchored shelf, recent content, focus outline and a nearby practice prop | Open and leave an app using gaze only. Lose and recover either hand without a stray click. |
| Cinema, browser and streaming | Dim room, one readable surface, transport controls below it | Play authorized content. Show an explicit error for unavailable playback. Check captions and seek. |
| Mirror Together | Shared playhead and seat positions, local playback and voice controls | Rejoin after a disconnect. Check sync, mute and participant removal. |
| Immersive phone screen, video, photos and games | One mode with bounded disparity, stable edges and readable text | Check a fast pan, a still portrait and small type in both eyes. Respect protected surfaces. |
| Explore | Anchored panorama hotspots with short fades | Keep the horizon level and preserve forward direction through transitions. |
| Scenic Escapes | Beach surf, layered Himalayan ridges and monsoon rain under shelter | Test each location for stereo seams and excessive transparent layers. |
| Immersive Music | Beat-driven prop motion or slow environmental motion | Pause audio and confirm motion settles with no camera displacement. |
| Space Museum and Memories | Inspectable scale models and a photo rail | Verify rotation and reading from a seated position without reaching past the camera. |
| Drone Racer and Night Circuit | Stable cockpit rim, steering on the vehicle, level horizon option | Run the tightest turn without forced head roll. Pause and recenter. |
| Clubhouse | Timed aim or board strike using real dimensions and swept contact tests | Replay identical input at different render rates and compare impact positions. |
| VRverse | Seated avatars, head yaw and spatial voice | Remote pose jitter must leave the local camera untouched. |
| Spatial Studio | Sample a stroke on a chosen depth plane with undo | Tracking loss ends the stroke. Reacquisition creates no bridge across the gap. |


## Device comparison procedure

Preserve local work. Follow [Android device testing](android-device-test.md) and run the QA build from the repository root. After launch, start an active test in a single experience. Use a new private evidence directory outside the repository for each run.

```powershell
.\unity\Tools\test_android.cmd
$run = Join-Path $env:TEMP ("bb-" + [guid]::NewGuid().ToString())
python -B unity/Tools/monitor_android.py $run --seconds 1200 --interval 30
python -B unity/Tools/summarize_android.py (Join-Path $run "frames.log")
```

1. Record the build SHA, viewer, orientation, scene, route, permissions, gamepad, brightness, refresh mode, charging and room temperature. Capture the Unity view, both eyes, Android screen and gameplay using only authorized content. Separate recording overhead from the timed run.
2. Repeat the same route on the comparison build. Include camera-denied and hands-enabled runs. Inspect the first and last five minutes and any background samples, missing intervals, restarts or thermal changes. Exclude interrupted trials from continuous-play claims.
3. Compare the Unity frame log with a presentation trace where available. Five-second averages and worst frames cannot prove every frame met the 16.67 ms target. Check clarity and comfort in the viewer before sign-off. Repeat on release builds.

## Can a phone run these games without crashing or overheating? 25 December

The founder asked. **Honest answer: as they are now on the computer, no. Cut down to a budget, probably, and only a run on the phone will tell.** Not one of the PC games (GFC, Night Circuit) has run on it.

**What the G57 has shown**

- Home, about 206,000 triangles: 60 pictures a second cool, 45 after about three minutes hot, with the hand camera on.
- A 35 minute run of an earlier build at 120 pictures a second: smooth for 20 minutes, then down to about 90. Skin of the phone 44.9 degrees, memory 486 MB, no crash. We now stop at 60, which is far less work.
- Long use on 19 December reached heat level 3, "severe".

**What Night Circuit asks for, measured on this PC**

| | Now | With 20 rivals, unchanged | Aim for the phone |
|---|---|---|---|
| Triangles, whole scene | 298,000 | about 1 million | 150,000 in view |
| One rival | 40,752, in 11 pieces | 815,000 for all, 220 pieces | nearest three 8,000; the next six 2,000; the rest 300 |
| Driving and dust | 0.2 ms for 4 cars | about 1 ms, several times that on a phone | full physics for the nearest cars, simple for the rest |

Two eyes double the drawing, and mirrors draw it again.

**What we do, for every game**

1. **Simpler copies far away,** each drawn in one piece.
2. **No picture layers over the whole view:** rain on the visor and glow cost most. On a phone, fewer drops and smaller clouds.
3. **The game steps down before the phone does.** It reads the phone's own heat warning and, in this order, softens the picture, drops mirrors to every third frame, thins rain and crowd, then offers a break. It never drops below 60, and driving never changes.
4. **The camera is off in games played on a controller.** That saves the hand models' work as well, the largest steady cost outside drawing.
5. **One circuit or ground in memory at a time,** cleared before the next: this is what prevents crashes.
6. **Race length matched to heat:** 5 to 8 minutes, with a cooler menu between.
7. **A game counts as working only after 20 minutes at a steady 60 on the G57,** in the headset, not plugged in.

**What this costs:** far cars and crowds look plainer, and the phone will not look as rich as the PC version. **Next step before more is added:** put Night Circuit as it is on the phone once and measure it. An hour of measuring decides how many cars, how much rain and how many mirrors we can have, instead of guessing. It needs the founder's phone and go-ahead.
