# Bombay Blues hand interaction

## What drives a selection

The existing phone camera and on-device model supply 21 landmarks per tracked hand. The new recognizer operates on these observations locally. It adds no camera stream, inference pass or network request. A rendered frame can move a predicted hand without voting again on the gesture.

In Your Room, the index finger points at the panel. A forward stroke on the same control activates it. Retract to press again. The depth baseline follows slow changes, and an abrupt depth jump restarts the stroke. Outside passthrough an extended finger can reach a near control and the palm can aim at distant panels.

Open the thumb and index before pinching. The recognizer compares the gap in the image and the fitted hand, each relative to palm size. A strong close can act on the first result. Borderline closes require two observations. Closing locks the most recent intended aim. A deliberate sweep on a window background moves it. Dragging a slider previews the new value and releasing commits it. Sweeping off a button cancels it.

A stale observation, loss of focus, palm reversal or overlapping palm centres can interrupt a gesture. A cancelled window pinch cannot commit a button or slider. A cancelled prop release carries no throw velocity. The tracker may briefly hide both hand outlines when ownership is uncertain. Open the fingers again after separation. Grip, fist, point, swipe, thumbs-up and double pinch now read distinct observations.

## Reproducible desktop evidence

Run the Unity EditMode suite and filter the editor log for [HandReplay]. BBHandIntentTests uses seed 312, ten seconds of stationary yaw noise uniformly distributed over ±0.28 degrees and one six-degree step. Values below measure root mean square angular error of the input and filtered direction in degrees. They isolate the pointer filter and exclude detection, camera exposure and display latency.

| Samples per second | Raw | Filtered | First observation after step |
| --- | ---: | ---: | ---: |
| 15 | 0.1616 | 0.1207 | <0.001° error |
| 30 | 0.1611 | 0.1051 | <0.001° error |
| 60 | 0.1611 | 0.0963 | <0.001° error |

## Pending headset validation

Compare 370fbcc with the preceding grid build on the same phone, lens profile, brightness, light level and mount. Use aggregate counters without recording. Separate left and right hands, bright and dim rooms, and cool and thermally throttled runs.

1. Hold on the centre and four corners for five seconds each. Check finger, outline and contact alignment in each eye during head turns.
2. Attempt 20 taps and 20 pinches on adjacent targets. Count correct first hits, misses, unintended activations and duplicate actions.
3. Drag the slider and panel ten times. Interrupt half the drags by crossing palms or leaving the image. Check for unwanted commits, throws and changes of owner.
4. Check open-hand swipes, point, fist, grip, double pinch and thumbs-up independently. Repeat after reducing the tracking cadence.
5. Report camera sample age, tracking and render cadence, touch-to-feedback timing where measurable, and thermal status separately. A synthetic one-sample response cannot establish end-to-end latency.

The phone has a single rear view for this input. Occluded joints and depth are estimates. Device tuning is pending.
