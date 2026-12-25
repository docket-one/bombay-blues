# Bombay Blues hand interaction

## What drives a selection

The existing phone camera and on-device model supply 21 landmarks per tracked hand. The new recognizer operates on these observations locally. It adds no camera stream, inference pass or network request. A rendered frame can move a predicted hand without voting again on the gesture.

Aim with the point midway between the thumb and index fingertips, in Your Room and VR. A forward poke alone does not select. Your Room shows a blue index dot that brightens over controls and a small hollow thumb marker. Pinching merges them into a green contact dot. A separate green ring follows the captured aim at its target depth. The camera supplies the hand image. The two markers replace the former silhouette and projected line.

Open the thumb and index before pinching. The recognizer compares the gap in the image and the fitted hand, each relative to palm size. A strong close can act on the first result. Borderline closes require two observations. Closing locks the most recent intended aim. Release to select. Hold the pinch and move the hand on an empty part of a window to drag it. Pull a window's bottom-right corner to resize it. Curling the fingers alone cannot move a window. Dragging a slider previews the new value and releasing commits it. Sweeping off a button cancels it.

A stale observation, loss of focus, palm reversal or overlapping palm centres can interrupt a gesture. A cancelled window pinch cannot commit a button or slider. A cancelled prop release carries no throw velocity. The tracker may briefly hide the markers when ownership is uncertain. Open the fingers again after separation. Grip, fist, point, swipe, thumbs-up and double pinch now read distinct observations.

On Android QA builds, [Android Vision's detector](../unity/Assets/Plugins/Android/BBBridge.androidlib/vision/NOTICE.md) (GPL v3) decides when a pinch closes and opens. It needs the hand open once before the first pinch. Builds without that folder, the Editor and iOS use BBPinchIntent. A result that arrives late holds the cursor for up to 180 ms and can't click.

## Penthouse and VR hand rendering

Home and VR experiences use a skinned hand. Its thumb carries the parent orientation through each bend, avoiding the roll flip when a thumb segment crosses the palm normal. The XR skeleton bounds segment lengths against wrist-to-middle-knuckle distance. An isolated implausible joint uses its neighbours or the previous direction. These are rendering heuristics. The input landmarks, pinch measurements and Your Room markers stay independent of this correction.

The Home fallback notice waits for half a second of continuous cursor loss. Reacquisition cancels the pending notice or dismisses the visible one. Test thumb opposition and rotation in both hands, then cover and uncover the thumb during a pinch. Check whether the visible thumb meets the index at the same time the pinch is detected.

## Reproducible desktop evidence

Run the Unity EditMode suite and filter the editor log for [HandReplay]. BBHandIntentTests uses seed 312, ten seconds of stationary yaw noise uniformly distributed over ±0.28 degrees and one six-degree step. Values below measure root mean square angular error of the input and filtered direction in degrees. They isolate the pointer filter and exclude detection, camera exposure and display latency.

| Samples per second | Raw | Filtered | First observation after step |
| --- | ---: | ---: | ---: |
| 15 | 0.1616 | 0.1207 | <0.001° error |
| 30 | 0.1611 | 0.1051 | <0.001° error |
| 60 | 0.1611 | 0.0963 | <0.001° error |

The 11841b2 timing regression replays 20 Hz observations at alternating 137 and 144 ms processing ages, rendered at 60 Hz. Separating delivery age from the post-delivery expiry eliminated simulated handovers in that test. Check live handovers separately. The current EditMode suite also checks the marker mesh, gesture routing and drag thresholds.

## Historical video replay on 21 December 2026 (370fbcc to 76d4ed0)

The first install (370fbcc) flickered on the Moto G57 Power according to the wearer. Its synthetic stationary test cannot diagnose hand loss. Revision 76d4ed0 gives the last drawable pose a 110 ms visual hold followed by a 120 ms fade. Gesture state still expires independently. In Your Room the outline follows the measured image rays with adaptive smoothing while retaining filtered hand distance. Camera mode no longer extrapolates the hand ahead of the camera texture.

The [ROC-HCI PARK sample videos](https://github.com/ROC-HCI/PARK/tree/main/code/feature_extraction_pipeline/finger_tapping/sample_videos) show ten thumb-index closures per hand by manual frame review. The revised pinch detector permits two strong image contacts when the fitted gap has also contracted substantially from the open pose. Both clips were used for tuning. The last pinch stays closed as each hand exits, so the expected number of explicit releases is nine per hand.

| Clip | Pinch starts before / after | Releases before / after | Median pointer gap before / after | 95th percentile before / after |
| --- | ---: | ---: | ---: | ---: |
| Left, 173 frames | 5 / 10 | 4 / 9 | 13.99 / 1.13 px | 37.30 / 4.65 px |
| Right, 155 frames | 1 / 10 | 0 / 9 | 14.49 / 0.46 px | 32.44 / 4.52 px |

Gap is the distance between the projected aim before target lock and the detector's index tip in the 640 × 480 image, over zero-based frames 40–125 inclusive. This measures filter alignment with the estimated point. It does not measure distance to a hand-labelled contour, button success, visibility in the headset, or camera-to-display latency. The harness uses Unity Inference on CPU, one hand per pass, estimated focal length of 520 pixels, no head motion and the original presentation timestamps. Acquisition, recovery and scheduling differ from the Android LiteRT path.

As negative controls, each half of [Finger-counting in Dutch](https://commons.wikimedia.org/wiki/File:Finger-counting_in_Dutch.webm) was cropped to one hand and fitted to 640 × 480 with padding. Both 397-frame runs produced zero pinch starts. Repeating frame 38 of each PARK clip 75 times also gave no pinch starts. These controls do not test crossing hands.

### Reproduce from local video files

Use an empty working folder outside the Unity project. Save the two original sample clips there as LEFT.mp4 and RIGHT.mp4. For each clip, produce a raw stream and one numeric presentation timestamp per line. Example for the left hand in PowerShell.

```powershell
ffmpeg -i LEFT.mp4 -an -fps_mode passthrough -pix_fmt rgba -f rawvideo LEFT.rgba
ffprobe -v error -select_streams v -show_entries frame=best_effort_timestamp_time -of csv=p=0 LEFT.mp4 |
    Where-Object { $_ -match '^\d' } | ForEach-Object { $_.Split(',')[0] } | Set-Content -Encoding ascii LEFT.time
```

Set BB_HAND_REPLAY to the absolute working folder. Run Unity with -batchmode -quit -projectPath pointing to the unity directory and -executeMethod ProjectBootstrap.HandVideoReplay.Run. This writes one CSV per .rgba file, replacing any same-named CSV. To compare revisions, preserve the baseline CSV files as LEFT.before.csv and RIGHT.before.csv before running the new code. For the original baseline, use the replay harness with the contour.Align call omitted on 370fbcc. Run `python tools/hand_replay_report.py <working-folder>` from the repository and open index.html locally. Keep videos, CSV traces and generated reports out of Git.

## Pending headset validation

Compare the current two-marker build with 76d4ed0 on the same phone, lens profile, brightness, light level and mount. Use aggregate counters without recording. Separate left and right hands, bright and dim rooms, and cool and thermally throttled runs.

1. Hold on the centre and four corners for five seconds each. Check index, thumb and pinch contact alignment in each eye during head turns.
2. Try 20 forward pokes without pinching and expect no selections. Then try 20 pinch-and-release selections on adjacent targets. Count correct first hits, misses, unintended activations and duplicate actions.
3. Drag the slider and panel ten times. Interrupt half the drags by crossing palms or leaving the image. Check for unwanted commits, throws and changes of owner.
4. Check open-hand swipes, point, fist, grip, double pinch and thumbs-up independently. Repeat after reducing the tracking cadence.
5. Report camera sample age, tracking and render cadence, pinch-to-feedback timing where measurable, and thermal status separately. A synthetic one-sample response cannot establish end-to-end latency.

The phone has a single rear view for this input. Occluded joints and depth are estimates. Device tuning is pending.
