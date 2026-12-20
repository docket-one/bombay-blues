# Bombay Blues spatial experience plan

[Try the desktop study](spatial-preview.html). Drag the header, compare widths, switch tabs, select a card and recenter. This uses existing art and simulated content. The wider mode compares proportions. Neither mode simulates lenses or tracking. The background uses the local Penthouse render when available and a panorama otherwise.

[Content catalogue, release order and soundtrack](content-plan.md) · [Listen to Marine Drive](../unity/Assets/_Project/Audio/Resources/BBSounds/marine-drive.ogg)

## Delivery priorities

| Priority | Workstream | Deliverable |
| --- | --- | --- |
| 1 | Hand accuracy | Finger overlap, outlined hands, direct touch, reliable pinch and drag |
| 2 | XR rendering | Clear passthrough, correct per-eye occlusion, spatial alignment and anchored windows |
| 3 | UI redesign | Compact panels, smaller icons, detached dock, gentle curvature and shared navigation |
| 4 | Spatial interactions | Move, resize, pin, minimize and restore windows with gestures |
| 5 | Penthouse overhaul | Better geometry, materials, skyline, lighting and contact shadows |
| 6 | [Content and catalogue](content-plan.md) | Five flagships, all ten games, experiences, shared Immersive 3D, soundtracks, Music, Friends and shared viewing. Deliver optional titles as independent downloads. |
| 7 | ScreenSnap | Direct GPU encoding, smooth wide-angle recording and public file output |
| 8 | Endurance validation | Measure heat and battery throughout development, then verify three-hour Cinema playback |

### Content delivery within priority 6

Use real content during earlier UI and XR work. These are release groups, not a requirement for either owner to wait.

- **Five flagships** — Home and Cinema plus Blackout, Night Circuit and Dead Frequency. Test a complete mission, circuit and chapter respectively.
- **Experiences and services** — Escapes with four distinct environments, Memories, Mirror, Immersive 3D, Music, Friends, voice-to-text and private viewing rooms. Develop sound and accessibility alongside each screen.
- **Remaining games** — Drone Racer, Abyss, Orbital, The Ruins, Dead Signal, Clubhouse and Wildwater. Each needs an independent install, save and update path, actual gameplay footage, comfort settings and a verified return Home.
- **Release gate** — Use the [content plan](content-plan.md) for ownership, individual scope, audio treatment and publishing checks. Only expose an Open action for installed content.

## First milestone

Build one complete path through Home → Library → Cinema → Home → Your Room. Use the same interaction model throughout. In Your Room a user should be able to touch a control, drag, resize and pin a window, adjust passthrough brightness and return Home. Extend the design to other screens once this path passes desktop checks.

## 1. Align hand, camera and touch

- Keep the existing CardboardXR foundation. Independently implement the useful rendering techniques from [Android Vision](https://github.com/yessGlory17/android-vision/tree/3fb90ecc) without importing GPL code. Keep the Android permission model unchanged.
- Compare camera frame time, landmark time, head pose and eye render time. Replay synthetic joints with known delays. Draw a diagnostic grid of the camera, hand mask, visible point and hit target per eye. Measure stationary taps and moving fingers before changing smoothing.
- BBHandCursor filters the interaction ray while BBRoomHand draws the marker at joint 8. Derive the visible contact and hit from one filtered sample. Keep the outline registered to the camera image when a pinch locks the target. Put the locked selection feedback on the control. Cancel incomplete input on tracking loss and never transfer a drag to another hand.
- PassthroughController positions the image at a variable depth. BBRoomHand flattens joints at fingertip depth. Test per-eye displacement across distances. Align mask and camera image using the same crop, pose, orientation and projection. Preserve depth for virtual interaction. Compare the current joint mask with feathered edges and local contour refinement around the hand. Show an outlined camera hand over panels in Your Room and evaluate a translucent tracked hand in opaque VR.
- Reuse a shared camera texture across eyes and foreground. Check real source detail and lens correction before raising resolution. Avoid repeated frame processing. Reduce room scanning once anchored. When confidence falls, fade the outline and offer gaze or controller input.

## 2. Compact spatial controls

- Keep the accepted 2 m launcher distance. Compare 46°, 50° and 54° content widths against the current 64° before margins. Start at 50°. Compare a shallow horizontal arc with flat panels and match the hit surface to the visible shape. Check corners in both eyes.
- Replace the four large Home tiles with a navigation rail, one resume or featured item and three recent or installed items. Use actual install state. Empty libraries lead to Store. Keep text legible and provide generous separate touch areas behind smaller symbols.
- Use a detached dock for Home, Room, Recenter, ScreenSnap and Controls. Reveal scan, pin, brightness and placement in context. Distinguish hover, press, drag, disabled and tracking loss by outline and shape. Keep windows reachable and provide a visible grip. Test gaze, touch, pinch and controller input on the same actions. Suppress dwell during dragging and duplicate tap events during a pinch.

## 3. Penthouse and ScreenSnap

- Start with the bay. Support the planters on a visible terrace, improve skyline detail, add depth at the window, vary furnishings, smooth faceted models and bake light spill and contact shadows. Compare GPU cost before adding real-time reflections. Review the same six views with menus open and closed.
- Evaluate a direct GPU path to the Android encoder against current 1280 × 720 readback. Preserve wide framing, both audio modes, timer, Stop, continuity across Bombay Blues experiences and public Files output. Respect protected content. Compare delivered frames, audio sync and heat before selecting 1080p30. Evaluate headset quality separately.

## Proposed checks

These are goals. No new phone results are claimed.

| Stage | Evidence |
| --- | --- |
| Desktop first | Side-by-side eye renders with fixed pose, resolution and lens profile. Center and eight edge targets, both hands, crossing, pinch, drag, loss and reacquisition. Target under one pixel of stationary synthetic marker-to-hit error per eye and zero duplicate or tracking-loss clicks. Check empty and full libraries. |
| Phone after approval | Compare bright and dim lighting separately. Include head motion. Target 95 successful first selections in 100 normal-light attempts, at most one false activation and 95th percentile visible contact error below a quarter of the smallest target width. Check comfort and real finger overlap. |
| Thermal and battery | Match brightness and content. Track render, camera and hand rates separately alongside CPU and GPU time, battery charge per hour, memory and heat. Target 60 Hz when interacting on the reference phone. Reduce decorative effects first. Keep safety exits. Pass the isolated 30-minute film trial before investigating three hours. |
| Recording with separate approval | Check saved frame timing, audio drift and Files visibility across Home and Cinema. Test interruption and recovery. Leave recording off during unrelated trials. |

Founder owns this sequence and Android checks. Co-founder work proceeds independently. No phone use is part of this desktop plan.
