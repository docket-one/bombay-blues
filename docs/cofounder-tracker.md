# Co-founder progress

Publish on lane/cofounder. See [assignments](codex-prompts/cofounder.md). Founder runs all Android checks.

## 2026-12-27 | lane/cofounder | a555806 review checkpoint

- Reviewed the product direction and the read-only `DepthFilterTest.java` snapshot. Product assessment: the strongest wedge is Cinema plus a shared 2D-to-3D engine and reliable hand interaction; the current evidence still describes a promising platform prototype, not a launch-ready product. The approved flagship games remain largely unbuilt, and sustained performance, headset comfort, device coverage, and the Android acceptance queue remain open.
- No product files were changed in this review. The checkout contains staged, uncommitted `DepthFilter.java` and `DepthFilterTest.java` changes adding temporal confidence for moving edges and subtitles. The JVM test covers the intended moving/static split, but shader integration and Android/device behavior are not verified here.
- Checks: founder status helper produced no report; both local trackers were read directly. Branch is `lane/cofounder`; working tree has the two staged depth-filter files. No Android request was created. Founder Android tests remain outstanding for Immersive depth lag, edge stability, protected-content fallback and headset alignment.
- Next action: commit the depth-filter change separately, run the JVM and Unity checks, then queue the full SHA for founder Android verification with reproducible metrics before calling Immersive ready.

## 2026-12-19 | main baseline fe6bea5 | assignment only

- Assigned Immersive 3D, Escapes, Drone Racer, Abyss, Orbital, The Ruins and Wildwater. No co-founder implementation or tests reported yet.
- Start with the shared depth engine. Establish a deterministic desktop comparison and add a regression test for moving edges. Then queue a revision for Android and proceed independently.
- Android requests pending: none. For each request include ID, full code SHA, setup, content version, steps, expected outcome, metrics to collect and desktop evidence. Read the matching result in the founder tracker.

Append dated sessions with branch, code SHA, work, checks, blockers, Android requests and next action.
