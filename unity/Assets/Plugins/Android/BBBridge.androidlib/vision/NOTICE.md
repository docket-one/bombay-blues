# Android Vision gesture input

PinchDetector.kt comes unchanged from [Android Vision by yessGlory17](https://github.com/yessGlory17/android-vision/blob/3fb90eccd9990c2190d98c558481da67fbe78315/app/src/main/kotlin/dev/kurucan/vision/PinchDetector.kt).
The accompanying LICENSE is the upstream GNU GPL v3. VisionBridge.kt is a Bombay Blues adapter added 2026-12-21. It supplies normalized observations from our tracker. Nothing outside this folder contains Android Vision code.

The Android library compiles the supplied Kotlin source with Unity's Gradle distribution. Keep the notices and source together. This integration is for internal evaluation. StereoBuilder refuses to build it into any app id that does not end in .qa. To remove it, delete this folder: the Gradle script skips it and HandSubsystemFeed falls back to BBPinchIntent, our own recognizer. Before distributing the combined app, review Unity and all dependencies for compatibility, licensing of the combined work, and corresponding source and build instructions. No permission to redistribute Unity is implied.
