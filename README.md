# Bombay Blues

Phone VR for a Cardboard-style viewer. Open [unity/](unity/) in Unity 6000.6.8f1 with Android Build Support. The Android app and its native bridge live inside the Unity project.

## Start here

- [Mandatory session rules](AGENTS.md) require reading both the [founder](docs/founder-tracker.md) and [co-founder](docs/cofounder-tracker.md) trackers. Run `python tools/founder_status.py` for the latest published updates. See [product ownership and the copyable co-founder prompt](docs/codex-prompts/cofounder.md).

- [Build tracker](docs/build-tracker.md) lists progress and open tests. Check the [build plan](docs/build-plan.md) and [design system](docs/design.md) before changing behavior.
- [Contributor instructions](CLAUDE.md) cover ownership, review and device testing.
- [DemoScenes.cs](unity/Assets/Editor/ProjectBootstrap/DemoScenes.cs) discovers experience builders. Change the builders and regenerate scenes in Unity using **Bombay Blues → Rebuild Scenes**.

## Repository map

| Folder | Contents |
| --- | --- |
| [unity](unity/) | App, native plugins, scenes, tests and build tools |
| [design](design/) | Artwork, tokens, mockups, icons and sound generator |
| [docs](docs/) | Plans, decisions, design rules and engineering notes |
| [prototypes](prototypes/) | Android research app and four original Unity archives |
| [reports](reports/) | Evaluations and approved reference captures |

## Android device check

From PowerShell at the repository root, run `.\unity\Tools\test_android.cmd`. The [Windows device test guide](docs/android-device-test.md) lists prerequisites, logs and hardware checks. The launcher installs a separate QA package.

## File conventions

Use lowercase hyphenated names for new top-level folders, documents and prototype archives. Prefix dated reports with YYYY-MM-DD. Keep Unity's directory casing, script class names and matching .meta files intact. Store UI sounds once in [BBSounds](unity/Assets/_Project/Audio/Resources/BBSounds/) and regenerate them with `python -I design/sounds/synth_ui_sounds.py`. Keep local builds and private captures out of Git.
