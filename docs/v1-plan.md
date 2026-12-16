# Bombay Blues v1 — product + build plan (global product)

## Context
Bombay Blues is an entertainment + education VR app (v1 = entertainment). It turns the user's own phone + a cheap off-the-shelf headset (Cardboard-class, ~US$10–15 / ₹999) into a Meta-Quest-like device. It is a **global product**: built for every market from day one (languages, content, pricing, privacy law, devices), with launch waves chosen by data. Decisions so far: same phone, software-only v1, bought headset (rear camera must be uncovered), hand tracking is the v1 input, no developer mode, "install and use", no browsers, core app free, seamless experience only on supported phones (no degraded mode), git from day one, iOS later at ~90% parity. A working probe on the moto g57 proves the VR home, gaze select and same-phone app mirror (60–90 fps). This plan turns it into a shippable v1 modelled on Meta Quest (Horizon OS universal menu, First Steps tutorial, Horizon+ subscription, store IAP).

## Positioning and target consumer
- **What it is:** an entertainment + education VR app for the phone you already own. **v1 focus = entertainment**; education grows from v1.2 (Teleport becomes guided field trips, then science/history experiences, then the schools B2B pilot).
- **Core niche (launch):** **18–30-year-old mid-range Android owners in emerging markets** (India, Indonesia, Brazil, Mexico, Philippines first) who:
  - want the Quest "wow" but won't spend US$300+ on a headset;
  - already live on their phone for video and casual/sports games (cricket, football fans);
  - love showing friends something new and posting it (Reels, Status, TikTok) — our growth engine.
  Why 18+: avoids under-18 parental-consent rules (India DPDP, COPPA) at launch; teens join via parental consent later.
- **Secondary (v1, not marketed to):** families "passing the headset" at home (guest mode), VR-curious buyers in richer markets wanting a cheap taster.
- **Later (education):** parents buying for kids' learning, schools and coaching centres (B2B).
- **Their jobs to be done in v1:** 1) "Show my friends something mind-blowing" (roller coaster, peek, reaction clips). 2) "Watch my videos on a giant screen in private" (Cinema). 3) "Quick fun game in 5 minutes" (Penalty Shootout, Super Over, Rhythm). 4) "Go somewhere I can't afford to travel" (Teleport — the bridge to education).
- **What they hate (so we avoid it):** setup pain, blurry/laggy picture, phone overheating, empty apps, paywalls before the wow, ads in their face.

## Supported devices (candidates — each one certified in our lab before it's listed)
Bar (from section 0.5): 6.1–6.9" screen, ≥90 Hz, game rotation sensor, rear camera ≥30 fps, ≥6 GB RAM, mid-range+ chip, Android 14+ / iOS 17+. Foldables, mini phones and tablets excluded in v1.

**Android (v1)**
| Brand | Candidate models |
|---|---|
| Samsung | Galaxy S23 / S24 / S25 series, A35, A55, A36, A56, M35, M55 |
| Google | Pixel 7 / 7a, 8 / 8a, 9 / 9a, 10 series |
| Motorola | moto g57 power (dev phone), g85, g86, edge 50 / 50 fusion / 50 pro, edge 60 series |
| Xiaomi / Redmi / POCO | Redmi Note 13 Pro / Pro+, Note 14 Pro / Pro+, POCO X6 Pro, X7 Pro, F6, Xiaomi 14 / 15 |
| OnePlus | Nord 4, Nord CE4, 12, 12R, 13, 13R |
| realme | 12 Pro+, 13 Pro / Pro+, GT 6 / GT 7 series |
| vivo / iQOO | V30, V40, iQOO Z9, iQOO Neo 9 / Neo 10 |
| OPPO | Reno 12 / 13 series, F27 Pro+ |
| Nothing | Phone (2), (2a), (3a) |
| Tecno / Infinix | Camon 30 series, Infinix GT 20 Pro, Zero 40 |

**iOS (later, same bar)**
| Group | Models |
|---|---|
| 120 Hz (fully meets bar) | iPhone 13 Pro / Pro Max, 14 Pro / Pro Max, 15 Pro / Pro Max, 16 Pro / Pro Max, iPhone 17 series and newer |
| 60 Hz (needs a decision) | iPhone 12, 13, 14, 15, 16, 16e (all ≥6.1") — certified only if our 60 Hz lab test passes the comfort/latency bar; otherwise excluded |
| Excluded | iPhone SE, 12 mini, 13 mini, anything before iPhone 12 |

Notes: the list is a starting set from specs, not yet tested; lab results add or remove models; Remote Config updates the list without an app update; I'll check Android 14+ share and top sellers per launch country before locking it.

## V1 scope at a glance

### A. User features
| Area | What ships in v1 |
|---|---|
| Install & device check | Install blocked on unsupported phones; 10-sec self-check; "not supported yet" + waitlist |
| Onboarding (phone) | 3D logo intro, language (auto from phone), age check by country rules + terms, permissions one by one, headset QR scan / pick / "no headset" |
| Onboarding (headset) | 3-2-1 zero-point countdown, world build-in, hands tutorial, wake-word test, balloon-pop reward |
| Home | 5 environments (Bombay rooftop at night — brand signature, Northern-lights cabin, Tropical beach, Space station, Zen garden), ambient sound, world-locked two windows |
| Menu (dock) | Home · Library · Explore · Phone apps · Quick settings · clock/battery/Wi-Fi/heat |
| Windows | Left: our menu (no sharing). Right: phone apps. Move, resize, curved, recenter |
| Phone apps (Android only) | Installed-app grid → share → live panel; pinch = tap/scroll inside app; black-screen (DRM) message |
| Controls | Hands (ray+pinch, drag, palm menu, palm recenter, two-hand resize, fist grab, thumbs-up); gaze-dwell fallback; voice wake word + 10 commands in launch languages; headset touch button |
| Quick settings | Brightness, volume, recenter, hands/gaze/voice toggles, comfort vignette, battery & heat, screenshot/record |
| Settings | No account needed; headset/lens, display, controls, language & region, phone apps, privacy, parental controls & guest mode, battery & heat, help, about |
| Capture & share | Screenshot + 30-sec clip (flat "spectator" view, mic audio, watermark) → any share app (WhatsApp, Instagram, TikTok, etc.) |
| Magic Window | Full app usable without a headset (move phone to look around) |
| Explore | Featured experiences, festival drops by region, daily Teleport |
| Wow layer | World build-in, glowing hands + sparks, pinch ripple + sounds, cinema lights-out + floor glow, camera "peek" at the room, festival skies |
| Money | Free core; 2 premium one-time packs (local price tiers); headset affiliate link per country |
| Virality | Reaction clips, challenge deep links with install credit, referral unlock, guest/party mode |

### B. Launch bundle (built by us)
Games: **Penalty Shootout** (football — global) · **Super Over** (cricket batting — South Asia, UK, Australia, Africa) · **Roller coaster over the city** · **Table games: Ludo, Chess, Carrom** (pass-and-play) · **Rhythm slicer** · **Balloon pop** (tutorial game).
Apps: **Cinema** (gallery/downloaded + 3D side-by-side videos) · **Teleport** (CC-licensed 360 photos of world landmarks, narration in launch languages) · **Memories wall** (gallery photos with on-device AI depth) · **Rain room** (relax/breathing).
Explore and the store front adapt by region (e.g. cricket first in India, football first in Brazil).
Premium packs (paid): Monsoon/Storm environment pack · Night stadium pack (football + cricket).

### C. App engines (shared C++ core unless marked)
1. **Bombay Engine** on Google Filament — scene graph, PBR + HDRI lighting, bloom, stereo cameras, lens warp + headset QR profiles (Cardboard SDK), 90/120 Hz pacing, late-latched head pose.
2. **Panel/UI engine** — Quest-style curved panels, hover/press tweens, full text shaping for all scripts (Latin, Devanagari, Arabic right-to-left, CJK) via HarfBuzz + Noto fonts.
3. **Input engine** — MediaPipe hands → gestures; gaze dwell; voice (sherpa-onnx wake word + command models per language, on-device); touch button.
4. **Audio engine** — miniaudio + spatial audio (Resonance Audio), UI sounds, ambience.
5. **Experience runtime** — common API every game/app uses (scene, input, audio, save data, score, locale).
6. **Localization system** — all strings in resource files, plural/number/date rules, per-language voice commands; translation workflow from day one.
7. **Asset pipeline** — glTF models, KTX2 textures, HDRI → Filament lighting (cmgen), packed via Play Asset Delivery.
8. **Phone bridge** (Android only) — one-app share, live panel, accessibility taps, DRM detection.
9. **Capture engine** (Android shell) — spectator view encode (MediaCodec), watermark, share sheet.
10. **Device & performance governor** — self-check, certified-list match, frame/thermal monitor, emergency brake.
11. **Physics** — only if a game needs it (Jolt).

### D. Cloud services (Firebase: one vendor, global, free tier, iOS SDKs)
| Service | Use in v1 |
|---|---|
| Analytics (consent-gated) | Funnel, session length, feature use, by country |
| Crashlytics | Crash + ANR reports |
| Remote Config | Certified phone list, feature switches, Explore layout per region |
| Cloud Storage + CDN | Festival drops, Teleport photos, new environments |
| Firestore | Leaderboards (global + country), challenge links, referral credits, waitlist |
| Cloud Messaging | Drop / challenge notifications (local time zones) |
| Cloud Functions | Play purchase verification, referral crediting |
| Not Firebase | Play Billing (local payment methods + price tiers), Play Install Referrer, Play Asset Delivery, App Links on our own domain (Firebase Dynamic Links is shut down), landing page + privacy policy + terms in launch languages, support email |
No user accounts in v1 (seamless; purchases tied to the store account). No cloud AI in v1 — voice and depth photos run on the phone, so private data never leaves it (also simplest for GDPR/DPDP).
Needs from founder before launch: domain, Firebase project (free), Play Console account (one-time fee), privacy policy review, list of launch countries.

### E. Not in v1
Room-scale 6DoF (ARCore), online multiplayer, marketplace, design engine / cloud AI builder, subscription (v1.2), ring/gamepad, ads, iOS build, own-brand headset.

## 0. Founder decisions this round
- **Testing:** on the G57 alone for now (Magic Window + side-by-side view). Test headset: **Irusu Monster** on amazon.in — removable front panel (camera can see out), phones up to 6.9", touch button; check live listing first. Globally any Cardboard-compatible headset works through its QR profile; we keep a "recommended headsets" list per country (camera-open models only).
- **Graphics engine (first, fast):** Google Filament (free, Apache 2.0, PBR, glTF, Android + iOS). Unity/Godot rejected: the phone-apps window needs our scene drawn inside the accessibility overlay above the shared app; Filament renders to any surface. Looks amazing for little time: PBR + HDRI (Poly Haven CC0) + bloom + ready glTF models (Kenney CC0).
- **Money in v1 (my evaluation):** ship free core + 2 premium one-time packs (store price tiers per country) + headset affiliate links (Amazon Associates in each Amazon country; local retailers elsewhere) + Play Billing + consented analytics. Subscription "Bombay Blues+" at v1.2 once 10+ experiences and weekly drops. In parallel outside the app: one B2B pilot (schools or real estate) and one sponsored-world pilot (confirm: deals with businesses vs your "no OEM/OTT partnerships" rule). Not in v1: ads, data insights, own-brand headset.

## 0.2 Git from day one + iOS-ready
- New repo at `VR-Glass/` (probe kept under `prototypes/android-probe/`), `.gitignore` for builds, `local.properties`, keystores, downloaded models. Private GitHub repo `docket-one/bombay-blues` (approved); commit + push at every working step.
- Historical proposal (superseded by the [Unity layout](../README.md)): `core/` (C++, CMake: engine, scenes, games, input logic), `android/` (Gradle app `com.bombayblues.vr`, Java shell; NDK 28 + CMake 3.22 already installed), `ios/` (placeholder), `assets/`, `locales/`, `docs/`.
- iOS later (~90% same): Swift shell for camera, Core Motion, audio, StoreKit. Differences on iPhone: no phone-apps window, no Accessibility features, Apple in-app purchase. No Mac/CI/Apple account needed now.

## 0.5 Seamless experience + supported devices (no degraded mode)
- **Minimum phone (draft, tuned by lab tests):** Android 14+, game rotation sensor, 90/120 Hz screen, 6.1–6.9" screen, rear camera ≥30 fps, GL ES 3.2/Vulkan, ≥6 GB RAM, mid-range-or-better chip (confirm by benchmark).
- **Blocked at install:** manifest requirements + Play Console device catalog exclusions.
- **10-second self-check** on first open → full experience or honest "not supported yet" + waitlist.
- **Certified list (global):** top-selling models per brand across launch regions — Samsung, Xiaomi/Redmi/POCO, Motorola, Google Pixel, Oppo, Vivo/iQOO, Realme, OnePlus, Tecno/Infinix; each brand's share screen + Accessibility flow scripted and verified.
- **Performance budget, not throttling:** every scene holds full frame rate for 45 min on the minimum phone; thermal brake is emergency only.
- **Unavoidable Android steps made smooth:** animated guides, deep links to the exact setting, automatic success check.
- Trade-off: fewer phones at launch; I'll pull Android 14+ share per launch country before launch.

## 0.7 Global readiness
- **Languages (v1):** English, Hindi, Spanish, Portuguese (Brazil), Indonesian, Arabic (right-to-left); more by data. UI, voice commands, narration, store listing, privacy policy all localized.
- **Privacy & kids law:** one consent system that meets the strictest rules we ship to — GDPR (EU/UK), UK Children's Code, COPPA (US, under 13), India DPDP (under 18 parental consent, phased in ~May 2027), Brazil LGPD. Age gate by country; parental controls; data minimised; delete-my-data.
- **Pricing:** store price tiers per country (purchasing-power pricing), local payment methods via Play.
- **Content & culture:** region-aware Explore, festival calendar (Diwali, Holi, Eid, Lunar New Year, Christmas, Carnival, Halloween), no region-locked core features.
- **Launch waves:** pick 3–5 first countries by Android 14+ share, cheap-headset availability and creator reach (candidates: India, Indonesia, Brazil, Mexico, Philippines, plus English-speaking markets); rest follow.

## 1. App infrastructure
| Module | Job | Reuse from probe (`prototypes/android-probe/app/src/main/java/com/bombayblues/vrprobe/`) |
|---|---|---|
| xr-core | head pose, lens warp, QR profiles, frame pacing | `HomeRenderer` (pose, gaze), `MirrorView` barrel shader |
| ui-panels | curved panels, hit-testing, animation | `HomePainter` painting + hit-testing |
| input | hands, gaze, voice | gaze code in `HomeActivity`/`HomeRenderer` |
| phone-bridge (Android) | share → panel, taps, DRM detection | `Probe`, `ProjectionService`, `VrA11yService`, `MirrorView` |
| shell | home, dock, library, explore, quick settings, capture | `HomeActivity` |
| experiences | launch bundle on the experience runtime | — |
| services | analytics, crash, config, billing, referral, asset delivery | — |
**Day-1 blocking test:** does the camera (hands) keep working while a shared phone app is in front? If not, the phone-app panel uses gaze + voice; hands everywhere else.

## 2. Onboarding (phone first, then headset — like Quest's phone pairing + First Steps)
Phone (~2 min): 3D logo → language → age check + terms → permissions with reasons (camera = hands, mic = voice optional, Accessibility = phone apps, optional) → headset (QR / list / none → Magic Window) → "slot your phone" animation.
Headset (~3 min): 3-2-1 "look straight" → world builds around you → raise hand, glowing hand → pinch orb → drag → palm-up pinch menu → hold = recenter → say wake word → balloon-pop reward → Home.

## 3. Controls
Hands (v1): ray + pinch, pinch-drag, palm-up pinch menu, palm hold recenter, two-hand resize, fist grab, thumbs-up. Gaze dwell 1 s fallback. Voice: wake word + home, back, recenter, louder, quieter, pause, play, open <app>, screenshot — per language; sherpa-onnx first, Porcupine (paid) if false triggers are high. Later: ring trackpad, gamepad.

## 4. Distribution and virality (global)
Works without a headset (Magic Window) · reaction clips with watermark · challenge deep links + install credit · referral (invite 3 → premium environment) · guest/party mode · regional festival drops · creator seeding per launch country · localized store listings with wow videos (no OTT logos) · QR cards in headset boxes via sellers (flag: seller deals).

## 5. Money (core free) — full list
Consumer: 1) Bombay Blues+ subscription (v1.2) 2) one-time packs 3) AI credits (later, design engine) 4) rewarded ads in phone mode (not v1) 5) sponsored worlds & in-game placements 6) own-brand headset (later) 7) paid 360 events from independent creators 8) marketplace commission (later).
B2B: 9) schools VR field trips 10) real-estate 360 visits 11) tourism boards/hotels 12) brand activations 13) corporate training 14) showroom product viewers 15) "VR mode" SDK for other apps 16) aggregated, consented insights (never personal, hand, voice or camera data).
Downsides: store fees on digital goods; ads break immersion; consent + kids rules differ by country; B2B needs sales; telecom bundles excluded.

## 6. Codex support
Prompts in `docs/codex-prompts/`, run via the Codex plugin (`codex:setup` first). Codex owns `design/` + `android/app/src/main/res/drawable*`: app icon, UI icon set (SVG), badges, onboarding illustrations, store graphics per language; environment panoramas if it can generate images (else Poly Haven CC0 + shaders); phone onboarding screens as their own package. Claude builds engine, input, phone bridge, experiences, services.

## 7. Build order
Downloads (hands approved; others announced first): Filament + gltfio, MediaPipe tasks-vision + hand model, Cardboard SDK, sherpa-onnx + keyword models, HarfBuzz + Noto fonts, miniaudio, Resonance Audio, CC0 assets.
1. Git repo + push; foundation: Bombay Engine (stereo, lens, panels), localization system, governor, MediaPipe hands + day-1 camera test, gaze fallback.
2. Shell: countdown, environments, dock, two windows, library, quick settings, capture & share.
3. Onboarding (phone + headset) with Codex art; voice.
4. Launch bundle (first: Roller coaster, Penalty Shootout, Cinema, Teleport).
5. Services: Firebase, billing, referral, Magic Window, asset delivery, translations.
6. Closed beta (10–20 people across 2–3 countries), then Play Store in wave-1 countries.

## Verification
- Device lab script on every certified phone: 45-min session at full frame rate, self-check pass, share + Accessibility flow, hands bright/dim, each launch language (incl. Arabic right-to-left layout). Fail = not listed as supported.
- On the G57 via adb after each step: frame-time overlay; motion-to-photon from 240 fps slow-mo (<20 ms); `dumpsys thermalservice` + battery over 30 min; pinch success rate; wake-word false triggers per hour of movie audio; phone-app taps land correctly; DRM message for Netflix; onboarding run by someone new; Play pre-launch report.
- Every working step committed and pushed to `docket-one/bombay-blues`.
