# Bombay Blues design artifacts

Created 8 December 2026. Source brief: the requested phone-VR onboarding and Bombay Night Home; `docs/design.md` and `design/tokens.json` are authoritative. No product code was edited and no commit was made.

## Inventory

- `design/brand/logo.svg`: crescent, rising bubbles and horizon, plus an outlined Inter SemiBold wordmark. No SVG text elements or runtime font dependency.
- `design/brand/logo-mark.svg`: standalone mark.
- `design/brand/icon-foreground.svg`, `icon-background.svg`, `icon-monochrome.svg`: 108 × 108 adaptive layers. Foreground geometry lies within x=29–81.5, y=25.5–82, inside the central x/y=21–87 safe zone. The monochrome layer has one opaque colour and transparent negative space.
- `design/brand/icon-preview.png`: 512 × 512 composite; `icon-preview.html` is its offline rendering source. Android applies the launcher mask; the background intentionally bleeds to the edges.
- `design/brand/hand-pinch.svg`, `palm-up-menu.svg`, `slot-phone.svg`, `look-straight-ahead.svg`: original 320 × 240 line illustrations.
- `design/mockups/`: `welcome`, `language`, `age-terms`, `device-check`, `headset-qr`, `slot-phone`, `permission-camera`, `camera-denied`, `countdown`, `hand-tutorial`, `home`, `quick-settings`, `app-blocked`, `hand-not-seen`, each as HTML and PNG.
- `design/mockups/index.html`: linked visual atlas, with `index.png` as a contact sheet and `render-manifest.json` recording screen sizes.

## Design decisions

The mark is a broad open crescent of light, with two rising bubbles and a low horizon. Its solid silhouette survives small sizes and the monochrome themed icon. It contains no borrowed brand geometry. The wordmark uses outlines extracted from the repository's licensed Inter SemiBold font; the existing Inter OFL notice remains with the source font.

The sky uses only the Bombay Night zenith, horizon and horizon-glow tokens. City lights use the environment city-light token; stars use primary label white. A deterministic seed fixes their positions. Brand/orb shading uses these same palette values. UI surfaces use regular, thick and thin glass tints and alpha values, with a one-dp top rim. No live backdrop blur is used. Continuous squircle corners use CSS `corner-shape: squircle` in the installed Chromium renderer; older engines fall back to rounded corners.

Phone screens use 360 × 800 logical dp and a 3× transform to produce the required 1080 × 2400 PNG. Headset screens use a 1200 × 1080 single-eye review canvas with a minimum 14 px/dp label and 56 dp action targets. Typography follows the repo scale, with the bundled regular and semibold font files loaded through relative `@font-face` URLs. No network fonts, images or scripts are needed. Each screen embeds its CSS and vector illustrations.

Home shows two separate world-window compositions, a lower floating dock, a distant city-light band and a subtle floor. The four future Library experiences carry the exact availability message. Balloon Pop has the sole primary action. Generic Phone apps illustrations are original placeholders, without company marks. The cursor uses a dot and surrounding ring; the lost-hand screen substitutes the centre fallback reticle. Overlays leave the world visible beneath a token scrim.

The production spatial intent remains the repo's 1.75 m windows, 12° toe-in, 4° gap, 1.1 m dock and 1.25 m overlays. These PNGs are flat compositions, not stereo projections or evidence of headset comfort. No moving camera or looping UI animation is introduced. The countdown is a static 3–2–1 storyboard frame. The tutorial depicts the first pinch step and names the subsequent drag and palm-menu steps.

## Regeneration

From the repo root on Windows:

```powershell
python docs/codex-prompts/generate-design-artifacts.py
python docs/codex-prompts/render-design-artifacts.py
```

The generator uses Python's standard library and `outline-wordmark.ps1` (Windows System.Drawing) to create all artifacts. `wordmark-path.txt` retains the generated outline source. No dependency installation is required. The render script discovers installed Chrome or Edge, uses an isolated profile under `design/mockups/.render-profile`, checks PNG dimensions and parses every SVG as XML. Chrome required `--no-sandbox --disable-gpu --disable-software-rasterizer` in this restricted execution environment. Use these flags only for these trusted local artifacts. Remove the temporary profile after rendering.

No image-generation service was used. Reproduction art brief: “Original broad crescent of light with two rising bubbles above a quiet night horizon. Minimal, balanced, readable at 48 px. Bombay Night navy palette, primary label silhouette. No reference to existing brand marks.” Illustration brief: “Original rounded line art demonstrating a thumb/index pinch, palm-up menu, phone entering a simple headset with rear camera unobstructed, and a seated person looking straight ahead. Primary label strokes, accent-text directional hints, no borrowed iconography.”

## Verification and boundaries

All nine SVGs parse as XML. All fourteen screen PNGs have their requested dimensions; the icon composite is 512 × 512. The rendered atlas was visually inspected; the initial Welcome content overlap was corrected before final rendering. All screens are static design artifacts: language/age controls, sliders, permission requests, QR camera preview, settings and app launching are illustrative. Links provide a limited screen walkthrough, not app behaviour. Legal URLs, final age bands and guardian-consent rules are deliberately not invented. The Terms and Privacy labels are placeholders for supplied policy content. Hindi and Arabic are language names in this English selection mockup; translated layouts and font fallback validation are outside this artifact set.

Production stereo comfort, 1.3× text, RTL layouts, Android permission intents, live camera tracking and device frame rate require implementation and device validation. These artifacts do not claim those checks. All writes for this task are confined to `design/brand/`, `design/mockups/` and `docs/codex-prompts/`.
