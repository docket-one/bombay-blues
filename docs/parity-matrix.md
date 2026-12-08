# Android / iOS parity matrix and iOS notes

Founder rule 2: every phone-specific capability sits behind `IPlatform` (and `IHandTracker`, `IRecorder`, voice),
with an Android adapter (Java, `android/bbbridge/`) and an iOS adapter (Swift, `ios/bbbridge/`). Shared Unity
code covers stereo, UI, hands logic, content, and AR through AR Foundation (ARCore / ARKit).
"Parity of intent": iOS gets the same experience wherever iOS allows it, and never a fake tile where it doesn't.

Status today (8 Dec 2026): no Mac, iPhone or Apple developer account yet, so nothing has run on an iPhone.

## Feature parity

| Feature | Android | iOS | iOS notes |
|---|---|---|---|
| Stereo VR, lens correction, viewer QR | Yes | Yes | Cardboard SDK and CardboardXR support iOS. |
| Logo intro, 3-2-1 countdown, world-locked Home | Yes | Yes | Shared Unity code. |
| "Welcome back" when the phone is picked up | Yes | Yes | Same motion sensors (Core Motion). |
| Hand cursor (rear camera) | Yes | Yes | Use whichever passes the hands gate: Apple's Vision framework (hand pose, runs on the Neural Engine) or MediaPipe's iOS build. |
| "Hey Bombay" voice, 100% of features | Yes | Yes, while the app is open | sherpa-onnx ships an iOS build. iOS suspends the mic when the app is in the background, which doesn't matter in VR. |
| Record my screen (flat, to the gallery) | Yes (MediaCodec, MediaStore) | Yes (AVAssetWriter, Photos) | Asks once for "add to Photos" access. Recording stops if the app goes to the background. |
| AR: "Your room" Home, Portal, wall cinema | Yes (ARCore) | Yes (ARKit) | ARKit usually tracks better than ARCore. LiDAR on Pro models adds better surfaces. |
| 6DoF in experiences | Yes (ARCore) | Yes (ARKit) | Same AR Foundation code. |
| **Phone apps window (See + Touch)** | Yes (screen share + Accessibility) | **No** | iOS has no drawing over other apps, no one-app capture (whole screen only, which loops) and no input into other apps. The right window becomes the **context window** (Now Playing, downloads, experience detail). |
| Netflix / Prime / Hotstar | Hand-off "watch on your phone" | Same hand-off | Opened through each app's URL scheme (e.g. `nflx://`), which has to be listed in `LSApplicationQueriesSchemes`. |
| Cinema (local and downloaded video, 3D SBS) | Yes | Yes | Videos picked from Photos / Files. |
| Quick settings: brightness | Yes | Yes | `UIScreen.brightness`. |
| Quick settings: volume | Yes | **Limited** | iOS doesn't let apps set the volume directly. Use the system volume control (MPVolumeView) or the phone's buttons, and give voice "louder" an honest answer. |
| Battery, heat, Wi-Fi in the dock | Yes | Mostly | Battery: `UIDevice.batteryLevel`. Heat: `ProcessInfo.thermalState` (4 levels, no temperatures). Wi-Fi: connected or not (NWPathMonitor), no signal strength. |
| 120 Hz | When the camera is off | Pro models only (ProMotion) | Needs the `CADisableMinimumFrameDurationOnPhone` Info.plist key. Whether the camera caps it at 60 Hz as on Android is untested. |
| Open settings when a permission is denied | Yes (deep links) | App's own settings page only | `UIApplication.openSettingsURLString`. |
| Haptics | Yes | Yes | Core Haptics. |
| Magic Window (no headset) | Yes | Yes | Same motion sensors. |
| Keep screen awake | Yes | Yes | `isIdleTimerDisabled`. |

## iOS setup needed before the first iPhone build
- **Hardware and accounts:**
  - a Mac (Xcode only runs on macOS);
  - an iPhone for testing;
  - an Apple Developer account ($99 a year), needed for TestFlight and the App Store.
- **Windows side, now:** the Unity "iOS Build Support" module, so every build can check that Unity's Xcode export still works. I'll state its download size before downloading.
- **Info.plist permission text,** each shown when the feature is first used:
  - `NSCameraUsageDescription` (hands, AR, QR);
  - `NSMicrophoneUsageDescription` (voice, recording commentary);
  - `NSPhotoLibraryAddUsageDescription` (saving recordings).
- **Orientation:** landscape only, locked in Info.plist.
- **Minimum iOS version:** proposed iOS 16. Not yet decided; it depends on the hands and voice libraries.
- **Distribution:** TestFlight for the beta (up to 10,000 testers, no 14-day closed-test rule like Google Play's). App Store review needs privacy "nutrition labels" and an age rating.

## Rules for code written now, so the iOS port stays a straight port
- No Android call outside `BombayBlues/Platform/Android`. Everything goes through `IPlatform`.
- Every Android-only feature has an iOS answer in this table before it ships: the same feature, a context-window substitute, or an honest "not on iPhone".
- Recording, voice, hands and phone apps each sit behind their own interface, with an iOS stub that returns "unsupported" honestly until the Swift side exists.
- Store text and the website never promise phone apps on iPhone.
- **Launch order (recommended, not yet decided):** Android first, because the headline phone-apps feature works there. iOS follows as the "VR world" version: every feature except phone apps, said plainly on its store page.
