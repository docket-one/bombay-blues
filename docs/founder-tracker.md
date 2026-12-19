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

Append dated sessions with branch, code SHA, work, checks, blockers, Android results and next action.
