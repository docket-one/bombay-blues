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

An asynchronous readback takes a 256-square sample at most ten times per second. A separate LiteRT worker runs MiDaS v2.1 small with two CPU threads. The filter normalizes inverse depth and smooths stable regions. Each eye uses an opposite horizontal shift with a maximum of 0.35 percent of screen width per eye. Invalid maps, changed luminance, borders and depth discontinuities suppress the effect. Moving content fades toward zero displacement for maps aged 160–360 ms. The original frame remains visible. Stationary photos reuse one depth estimate. Controls are rendered outside the effect. Text embedded in the source is not individually segmented. Single-view estimation cannot reconstruct hidden surfaces.

## Regression check

From unity with JDK 17 or newer run the following in Git Bash. These tests exercise normalization, vertical orientation, depth polarity, temporal stability and fallback.

```bash
out=$(mktemp -d)
javac -d "$out" Assets/Plugins/Android/BBBridge.androidlib/src/main/java/com/bombayblues/bridge/DepthFilter.java Tools/DepthFilterTest.java
java -cp "$out" com.bombayblues.bridge.DepthFilterTest
```
