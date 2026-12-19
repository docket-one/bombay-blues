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

Append dated sessions with branch, code SHA, work, checks, blockers, Android results and next action.
