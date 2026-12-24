# Immersive in Cinema

**Android engineering build, pending Unity and phone acceptance.** Select a normal video, choose **Photo**, or choose **Share app** on Android 14 and later. Use the one **Immersive** button on the playback bar to add estimated depth. Tap again to return to the original. Returning to Library stops the session. The picture starts unchanged on each visit. Side-by-side, top-bottom, 180° and 360° media bypass conversion.

## Build and verify

Use the [Windows QA launcher](android-device-test.md). Its model fetch downloads MiDaS small once (66,338,288 bytes) and verifies SHA-256 on every run. For a manual Unity build, first run `python -I Tools/fetch_depth.py` from unity. Do not commit model binaries. Existing phone video permissions are independent of the one-image picker. No model inference service or cloud account is required.

1. In Cinema play the bundled trailer. Test the toggle during motion, pause, seek, resume and cuts. Check the unmodified original with the effect off. Switch to native stereo and panoramic modes and confirm no extra disparity.
2. Choose an ordinary photo with a near subject and distant background. Try a portrait, a dark frame, text, and cancellation. Verify upright orientation, accurate aspect and no movement on a stationary picture. Inspect both eyes and compare foreground against the background. Stop if uncomfortable.
3. On a compatible Android phone select Share app, grant single-app capture in the system picker and return to Cinema. Choose a different, unprotected app. Verify the notification, live updates, rotation, sharing stop from notification and Library, and no restart after permission revocation. Check a static app and one with movement. Never use full-screen sharing. The viewer marks its own window secure during selection/sharing to prevent recursion. No input forwarding, shared app audio, DRM bypass or guarantee of background game execution. A paused source may freeze. Some phones cannot keep the selected app rendering once Cinema is foreground.
4. Compare 20 minutes with depth on and off. Record rendering FPS, P95 frame time, battery temperature, memory, model latency and tracking continuity with hands enabled. Test at least two GPU families before release. Target sustained 60 FPS for rendering. Pause distribution for reversed depth, double text, persistent edge tearing, dropped tracking, or thermal regression.
5. Review foreground-service declarations, capture disclosure, model rights and store requirements before publishing. This implementation does not add iOS conversion.

## Implementation

The existing Unity Cinema screen receives a video render texture or an upright copy of the selected photo or app frame. Photo decoding is capped at 2048 pixels on the long edge. App sharing uses Android MediaProjection with a foreground notification, latest-frame queue and a 960-pixel long edge. This CPU copy path targets a maximum of about 24 source frames per second. It needs device profiling before fast gameplay.

An asynchronous readback takes a 256-square sample at most ten times per second. A separate LiteRT worker runs MiDaS v2.1 small with two CPU threads. The filter keeps the overall range steady and starts afresh when the layout of light and dark says a new shot has begun. Each answer belongs to a picture shown a fraction of a second ago, so `BBImmersiveFollow.hlsl` finds on the GPU where everything has moved since and carries the depth along, snapped to outlines. Anything just uncovered takes the depth of what is behind it. At a cut the depth goes flat at once and returns over a third of a second. Subtitles in the lower third are held flat at the screen. Each eye uses an opposite horizontal shift with a maximum of 0.35 percent of screen width per eye. If no new map arrives, depth fades between 0.7 and 1.1 s. Stationary photos reuse one depth estimate. Controls are rendered outside the effect. Text outside the lower third, or without a dark outline, is not recognised. Single-view estimation cannot reconstruct hidden surfaces.

## Regression check

From unity with JDK 17 or newer run the following in Git Bash. These tests exercise normalization, vertical orientation, depth polarity, temporal stability and fallback.

```bash
out=$(mktemp -d)
javac -d "$out" Assets/Plugins/Android/BBBridge.androidlib/src/main/java/com/bombayblues/bridge/DepthFilter.java Tools/DepthFilterTest.java
java -cp "$out" com.bombayblues.bridge.DepthFilterTest
```

## Moving-edge test

`Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.ImmersiveEdges.Run -edges <folder>` (about a minute, desktop GPU). It plays a made-up film whose depth is known through the shipping timing code, Java filter and shaders, with an imitated depth model that answers after 0.15 s and then after 0.3 s. It exits 1 if a figure passes its limit.

Averages once a shot has settled, 0.15 s model, 24 December 2026. Pixels are of a 1280-wide picture.

| | Before | After |
| --- | --- | --- |
| Depth between near and far | 1.7 px, swinging by 0.67 | 4.9 px, swinging by 0.12 |
| Wrong pixels at outlines | 40% | 17%, mostly the soft step from near to far |
| Background shimmer per frame | 0.30 px | 0.02 px |
| Bend across subtitles | 0.10 px | 0 |
| Near drawn far, or far near, just after a cut | 3.4% | 0% |

**Downsides.** About nine million texture reads for each new film frame, not yet timed on a phone. Depth is absent for up to about 0.7 s after a cut on a slow phone. Things that turn or change shape quickly can take the depth behind them for a moment. The depth between near and far is now almost three times what reached the eye before, so comfort needs a fresh check. The real depth model makes mistakes this test does not imitate.
