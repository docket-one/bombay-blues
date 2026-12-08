# Mini apps and the cloud marketplace: evaluation and plan

Version 1.1 · 8 Dec 2026 · Status: **plan only, nothing built.** Written to flag problems before any build.

**Decided (founder, 8 Dec 2026): "engines in the app, mini apps from the cloud" (option A, section 3.2).** Mini apps are signed content packs run by engines compiled into Bombay Blues; no downloaded code, no WebView runtime, no hot-update C#.

Scope: the founder's list of Meta Quest non-game apps (about 45), merged into Bombay Blues mini-app concepts, each judged on our hardware, UX, licence and size. Then the design for downloadable mini apps from a cloud marketplace.

Our hardware, as every verdict assumes it: one Android phone in a Cardboard-class headset. The rear camera is the only sensor for hands and passthrough (about 64° x 50° view, 30 fps). Tracking is one hand today, with two hands in progress. Home is 3DoF; 6DoF (ARCore) only inside experiences that need it. The display runs at 60 Hz while the camera is on. There are no controllers, and the phone heats up.

Licence and repo facts were checked on GitHub (`gh api`) and on the vendors' own pages on 8 Dec 2026. Sources are at the end.

---

## 0. Problems before building (ranked)

Ranked by how much they change the plan. The first five change what a "mini app" can be; the rest kill or limit single items.

| # | Problem | What it blocks | Way through |
|---|---|---|---|
| 1 | **Neither store lets an app download new code that changes what it does.** Apple 2.5.2 bans downloading or running code "which introduces or changes features or functionality of the app". Apple 4.7 allows HTML5/JavaScript mini apps only, and the app may not expose native APIs to them without Apple's prior permission. Google Play bans downloaded dex/.so code. Its exception covers code in a VM or interpreter with only *indirect* API access, and that code must not allow any Play policy violation. Unity on Android (IL2CPP) and on iOS can't load new C# anyway. | A marketplace where each mini app brings its own logic, like Quest apps do. | **A mini app = a content pack run by an engine already inside our app.** New *content* can ship any day from the cloud. A new *kind* of app (a new engine) needs an app update. Section 3. |
| 2 | **No controllers, one camera, 30 fps hands, 3DoF Home.** Hand depth from one camera is a guess. The hand must stay in a 64° view. Hand-to-photon latency is roughly 70–100 ms. | Fast or precise 3D hand work: FitXR, Gravity Sketch, SculptrVR, Tribe XR, PianoVision/Imarok in MR, Measure in the headset, MR tracing in the headset. | Keep inputs coarse: pinch, ray, drag on a surface. Move precise work to a flat canvas in VR or to phone mode (no headset). |
| 3 | **"No browsers" rule.** | Reality Browser, Fluid, YouTube's official embed (its IFrame player needs a WebView), and any WebView-based marketplace runtime. Apple 4.7's only named route (HTML5/JS) is a web runtime too. | Skip. The question for the founder is whether a user's *own* Chrome or YouTube app shown in the Phone apps window breaks the rule. We don't build or embed a browser, so I'd say no. |
| 4 | **Content rights.** The documentaries (Anne Frank House, Titanic VR, Notes on Blindness, On the Morning You Wake, Spheres, NatGeo Explore, Blue Planet), Bigscreen's films and Xtadium's sports are licensed works. | Copying any of them. | Only by licensing. **Founder decision needed:** does a content licence count as a "partnership" (excluded)? Until then: Skip, and build our own versions from public-domain, CC and our own material. |
| 5 | **Map and Street View data costs money per use, can't be cached offline, and can't feed derived content.** Google Map Tiles API policies: no pre-fetching, storing or caching beyond what the Terms allow, no offline use, no models derived from the content. Cesium ion's free Community plan is non-commercial only; paid plans start at about US$149/month. | Wander, EarthQuest, Fly, World Lens as a free feature with no running cost. | Earth becomes a paid pack, or uses open data only (Panoramax, OSM). Budget per user session before building. |
| 6 | **Spotify and Discord SDKs are gated.** Spotify: extended Web API access only for registered organisations with large user bases (secondary sources say 250k MAU). Development mode needs Premium and has a few test users (Feb 2026). Discord Social SDK is free and supports Android and iOS in Unity. It needs Discord account linking, and its licence is revocable. | A native Spotify or Discord panel at launch. | Music: control whatever music app is playing (to test, section 2 "Music"). Discord: the user's Discord app in the Phone apps window. |
| 7 | **Social needs accounts, moderation and safety.** Apple 4.7.1 and 1.2 require filtering, reporting and blocking for user-generated content. v1 has no accounts. | Watch Together (Bigscreen), VRChat-style rooms, Discord voice in VR. | Later, behind an accounts decision. |
| 8 | **Open-source PC streaming clients are GPL.** Moonlight (client and common-c) and PhoneVR are GPL-3.0, so we can't ship them in our closed app. ALVR is MIT but streams SteamVR, whose games expect 6DoF controllers. | Shipping our own Virtual Desktop / Steam Link. | Use the Phone apps window: the user installs Moonlight or Steam Link from Play, and we show it in VR. Our own streaming client is a large build (section 2). |
| 9 | **Heat and battery.** Video decode, Wi-Fi streaming, camera hands and stereo rendering together heat the phone fast. | PC streaming, live 2D→3D conversion, Earth streaming, sessions longer than about 30 min. | Turn the camera off when a mini app doesn't need hands (gaze + voice), cap decode resolution, and enforce per-pack thermal budgets in the lab test. |
| 10 | **Unproven on phones: Gaussian splats and live 2D→3D video.** aras-p/UnityGaussianSplatting (MIT) says mobile is "not tested at all", and some iPhones and Androids fail. Video Depth Anything is too heavy for a phone. Per-frame Depth Anything V2 Small would flicker and cost heat. | BRINK-style photoreal places, Hyperscape replicas, Photon-style live 3D conversion. | Spike on the G57 before promising either. Ship 2D→3D as *offline* conversion of the user's own clip, with a progress bar. |
| 11 | **Pack compatibility.** AssetBundles are tied to the Unity version, the platform, the texture format and the scripts and shader variants inside the app. A pack built for app 1.3 can break in 1.4 when a script is renamed or stripped. | Silent breakage of downloaded mini apps after an app update. | An engine API version, a build matrix in the CDN catalog, and CI that loads every live pack against each release candidate. |
| 12 | **Phone-mode mini apps break the headset model.** Tracing on paper (SketchAR, Stencil) only works with the phone on a stand, not in a headset. | Treating every mini app as VR. | Add a "phone mode" app type. design.md needs a short section for it before it's built. |
| 13 | **Privacy.** Room scans (Hyperscape) are among the most sensitive data a phone holds. Mic pitch detection, location ("near me" in Earth) and gallery access all need consent. | Cloud room capture. Silent permission use by packs. | Room capture: Skip. A per-pack permission sheet (section 3.7), all processing on the phone. |
| 14 | **Selling packs.** Paid packs must use Play Billing and Apple in-app purchase (Apple 3.1.1: no other unlock mechanism). Store fees apply. Third-party creators need creator terms, review, payouts and tax handling. | An open creator marketplace at launch. | First-party packs only at first; creators later. |
| 15 | **Open Brush is a big port.** 1.2 GB repo, Unity 2022.3, built around 6DoF controllers. | Importing the whole app. | Import its brush shaders and stroke code only (Apache-2.0). |

**Decided:** problem 1, engines in the app + content packs from the cloud (founder, 8 Dec).

**Also decided (founder, 8 Dec):**
- Problem 3: the user's own browser app (e.g. Chrome) may be shown in the Phone apps window ("sure if you can"). We never build or embed a browser.
- Problem 5: Earth must be free only. Google's tiles and Cesium ion cost money, so **Earth is dropped** ("then leave it"). Wander, World Lens VR, EarthQuest and Fly are Skip.

- PC streaming: "use the convenient fix; user experience is non-negotiable". We build no PC app and no streaming client. The user's own Steam Link or Moonlight app is shown in the Phone apps window. It is listed in Explore only if it passes the UX gate in section 2.1; if it fails, it is not offered (no half-working tile).

- Problem 4: "if these artifacts are publicly available then sure, mention their licence; we will not pay for anything otherwise." **We use only content whose licence lets anyone reuse it for free, and we never pay for content.** Rules in section 2.9.

**Decisions still needed from the founder before building:** none for this evaluation.

---

## 1. The list, merged

Duplicates merged into **14 Bombay Blues concepts** (plus 9 items skipped). "Engine" is the code inside our app that runs downloadable packs (section 3).

| Concept | Founder's items merged | Verdict | Engine needed | Pack size (rough) |
|---|---|---|---|---|
| **Cinema+** (extends Cinema) | SkyBox VR, Moon VR, Bigscreen (solo), Photon | **Build + Import** | Player (exists) | Code in app ~4 MB; optional 2D→3D model pack ~50 MB |
| **Shorts** | VR Animation Player | **Content pack** for Cinema | Player | Streamed; ~0 MB installed, 100–300 MB per film if saved |
| **Now Playing** | Spotify | **Build (small)**, test first | Shell feature, not a pack | <1 MB |
| **Phone apps route** | YouTube VR, Discord, Steam Link, Virtual Desktop, Immersed (as user-installed apps) | **No build: Phone apps window** (Android only) | Phone apps (exists) | 0 |
| ~~Earth~~ | Wander, World Lens VR, EarthQuest, Fly | **Skip** (founder, 8 Dec: free only, so leave it) | — | — |
| **Escapes+ / Places** | BRINK Traveler, Blue Planet VR, NatGeo Explore (as our own places) | **Content packs** on Escapes | Panorama (exists), Scene (new) | 25–60 MB per place |
| **Space** | Mission ISS, Star Chart, (Spheres) | **Build + Import data** | Sky (new), Scene | ~40 MB |
| **Calm** | TRIPP, Guided Meditation VR, Liminal, Maloka | **Build** on Escapes | Calm (new, small) | 30–50 MB per world + ~0.5 MB per voice minute |
| **Paint** | Open Brush, Gravity Sketch, Vermillion, SculptrVR | **Build + Import** Open Brush brushes; no sculpting | Paint (new) | ~15 MB |
| **Trace** (phone mode) | SketchAR, Stencil, Pencil, Gesture VR | **Build (small)**, phone on a stand | Trace (new) | ~10 MB + pose library ~20 MB |
| **Molecules** | Nanome | **Build (small)**, education wave | Molecule (new) | ~6 MB; structures fetched (kB each) |
| **Keys** | PianoVision, Imarok | **Later, high risk** | Keys (new) | ~15 MB |
| **PC Link** | Virtual Desktop, Steam Link, Immersed | **Phone apps route only** (founder, 8 Dec), behind a UX gate; no own client or PC app | Phone apps (exists) | 0 |
| **Watch Together** | Bigscreen (social) | **Later** (needs accounts) | Player + networking | ~3 MB |
| Skipped | Reality Browser, Fluid (browsers); VRChat (social platform); Xtadium (sports rights); Anne Frank House, Titanic VR, Notes on Blindness, On the Morning You Wake, Spheres (licensed films); FitXR (safety + tracking); Tribe XR (music rights + precision); Mondly (content-heavy, revisit in education); Meta Hyperscape Capture (cloud room scans); Measure! (no use in a headset) | **Skip / Partner-only** | — | — |

Priority if the founder approves: **Calm, Space, Escapes+ packs, Cinema+** first. They reuse what exists, carry no running costs or licence traps, and fit a phone in a headset. Then Paint, Trace and Molecules after that.

---

## 2. Each concept in detail

Risk scale for UX/latency: **Low** (fits our input and frame budget), **Medium** (works with care), **High** (likely to feel bad on our hardware).

### 2.1 PC streaming and productivity

**Virtual Desktop, Steam Link, Immersed → PC Link.** Verdict: **Phone apps route only (founder, 8 Dec: "use the convenient fix; user experience is non-negotiable").** No PC app or streaming client of ours.

**UX gate before PC Link is offered** (G57 + test headset, home Wi-Fi 5 GHz, PC wired to the router). Every line must pass:
- Desktop text: 14 px Windows text readable on the panel at its default size and distance.
- Latency: mouse or gamepad press to photon under about 100 ms for the desktop, measured with the 240 fps slow-motion method from the v1 plan. Games are offered only if they stay under that too, and turn-based or slow games are the suggestion.
- Smoothness: steady 60 fps in our view with no stutter from the mirror for 20 minutes; no thermal brake in 30 minutes.
- Setup: from "open PC Link" to seeing the desktop in under 2 minutes the first time, with our guide covering the PC and phone installs, the share prompt and the Bluetooth pairing.
- Input: keyboard, mouse and gamepad over Bluetooth reach the streamed app while our hand cursor still works for our own controls.

If any line fails, PC Link isn't listed (no half-working tile). Known downsides even when it passes: Android only; the user installs two apps (Steam Link or Moonlight on the phone, Steam or Sunshine on the PC); the share prompt appears each session; a flat screen, not VR games.

Background (why not our own client):
- *Phone apps route (no build):* the user installs Moonlight (GPL, theirs to install) or Valve's Steam Link app from Play, and we show it as a giant VR screen. A Bluetooth gamepad pairs with the phone and drives the streamed game directly. Android only.
- *Own client:* the options are all heavy.
  - Moonlight's protocol code (moonlight-common-c) is GPL-3.0, so we can't ship it.
  - Sunshine (the PC host) is GPL-3.0. The user could install it themselves, but our client still can't use GPL code.
  - ALVR (MIT, 8.2k★, active) has a reusable `client_core` that compiles to a C library. It streams **SteamVR**, which assumes 6DoF and controllers, so most SteamVR games won't be playable with 3DoF and one camera hand.
  - PhoneVR (GPL-3.0) does what we want but can't be shipped.
  - A desktop-only streamer of our own needs a PC host app (screen capture + hardware encoder) and a phone client (Android MediaCodec decode into a Unity texture). That is several weeks of work, and it needs the founder's view on a PC helper app.
- *Immersed-style multi-monitor:* needs the host to make virtual displays (a Windows driver). Out of scope.
- **UX risk: High.** Mirroring adds 1–2 frames, Wi-Fi adds 20–60 ms, and keyboard and mouse must be real (Bluetooth). Text is readable only on a large, near panel at phone resolution.
- **Legal:** GPL client code is out. "Steam Link" and "Virtual Desktop" are product names; we can't use them in store text.
- **Size:** 0 MB on the Phone apps route; ~8 MB for our own client.

**Reality Browser, Fluid → Skip.** They are browsers; the founder rule is NO browsers.

### 2.2 Media

**SkyBox VR, Moon VR, Bigscreen (solo cinema), Photon → Cinema+.** Verdict: **Build on Cinema + Import.**
- *Formats and projections:* 2D, 3D SBS/TB (have), 180°/360° mono and stereo, equirect and fisheye. These are shader and mesh variants in Cinema.
- *Decoding:* **androidx/media (Media3/ExoPlayer, Apache-2.0)** plays HLS, DASH, MKV and more on Android via an Android plugin into a Unity texture; AVPlayer on iOS. Unity's own VideoPlayer is weak on MKV, HEVC 10-bit and subtitles.
  - The current reuse map lists **adrenak/UniVRMedia** for Cinema. GitHub shows it **archived, last push Oct 2018**, not 2025 as the map says. Flagged for the reuse map owner.
- *Network shares (SkyBox/Moon's best feature):* SMB via **hierynomus/smbj (Apache-2.0, 833★, active)**. DLNA via **jUPnP**, which is CDDL-1.0 (file-level copyleft: usable, but keep its files unmodified and list it). Android only; an iOS SMB library still needs a search.
- *2D→3D (Photon):* **Depth Anything V2 Small (Apache-2.0; the larger models are non-commercial)**, already in our reuse map for Memories. Run it *offline* on a user's clip or photo and save a 3D SBS copy. Live conversion while playing: High risk (flicker, heat). Video Depth Anything (Apache-2.0 code) is too heavy for phones.
- *Ambient lighting (Photon):* ours. Sample the frame's edge colours into the room's lights (one small GPU read per frame).
- **UX risk: Low** for playback; Medium for network browsing (needs our own file browser UI); High for live 2D→3D.
- **Legal:** none for the user's own files. No DRM content can be played this way (known limitation 1).
- **Size:** code ~4 MB in the app (Media3 + smbj); the depth model as an optional ~50 MB download.

**Bigscreen social → Watch Together.** Verdict: **Later.** Needs accounts, voice chat, moderation, and synced playback of content each person has rights to. Networking candidates: Mirror (MIT), Unity WebRTC (Unity Companion Licence), Agora (paid). Not before an accounts decision.

**YouTube VR → Phone apps route.** Verdict: **Not possible natively.**
- YouTube's official player needs a WebView (browser rule). Pulling streams directly (NewPipe-style) breaks YouTube's terms, and NewPipe is GPL.
- What works: the user's YouTube app in the Phone apps window, as a flat screen. 360° videos lose their 360 there.
- Reports up to 2022 say YouTube's Android app still had its own Cardboard mode (it was removed on iOS). We could hand off to it the way we hand off Netflix, at the cost of leaving our world. **To test on the G57.**

**VR Animation Player → Shorts pack in Cinema.** Verdict: **Content pack.**
- Blender Studio's open films are CC BY 4.0 and can be used commercially with attribution (Spring and Sprite Fright confirmed; check each film's page; logos excluded).
- Animated *360* shorts with an open licence are rare. Assume mostly flat films on the cinema screen.
- **Size:** stream by default; saving is optional (100–300 MB a film at 1080p).

**Spotify → Now Playing.** Verdict: **Build (small), only if a G57 test passes.**
- Spotify's SDK route is gated (problem 6), so we don't control Spotify itself. We control whatever music app is playing.
- Android's `AudioManager.dispatchMediaKeyEvent` sends play, pause and next to the active media session. I believe it needs no permission, but I haven't confirmed that. One Spotify user reported Spotify ignoring some keys sent this way. **Test on the G57.**
- Showing the song title and art needs Notification Access (another special switch). Without it: controls only, no title.
- Music keeps playing under our app because it's another app's audio. Voice: "Hey Bombay, next song".
- iOS: MPMusicPlayerController covers Apple Music only; other apps can't be controlled.
- **UX risk: Low.** **Legal: low.** No Spotify branding in our UI.

**Discord → Phone apps route; Discord Social SDK later.** **VRChat → Skip** (it's a whole social platform). **Xtadium → Skip** (sports rights are licensed; fails problem 4).

### 2.3 Travel and exploration

**Wander, World Lens VR, EarthQuest, Fly → Earth.** Verdict: **Skip (founder, 8 Dec: free only, so leave it).** Kept below for the record: it would have been built on CesiumGS/cesium-unity (Apache-2.0), and every good data source costs money.

| Data choice | Gives | Cost / terms |
|---|---|---|
| Google Photorealistic 3D Tiles (Map Tiles API) | The "fly over any city" wow | Billed per session. No caching beyond what the terms allow, no offline use, no derived models. Google attribution on screen. |
| Google Street View tiles (Map Tiles API) | Wander-style street panoramas | Billed. Same caching rules. Show the "report a problem" link. No Street View in promo videos. Re-projecting panoramas into a sphere for VR isn't addressed in the policy (the Terms page didn't load for me): **legal review needed.** |
| Cesium ion (World Terrain, OSM Buildings, Bing imagery) | Globe + terrain + simple buildings | Community plan is non-commercial. Commercial from ~US$149/month. |
| Panoramax (open, federated) | Street-level 360 photos | Free and open source. Licences vary by instance; IGN France is Licence Ouverte 2.0. Coverage is mostly France and Europe. |
| Mapillary | Street-level photos worldwide | Images are CC BY-SA. Commercial API use falls under separate Section 12 terms; **check before use.** |
| OpenStreetMap | Map data | ODbL; attribution and share-alike on derived databases. |

- **UX:**
  - Flying over a 3D city in 3DoF works if the camera moves on rails or with slow, vignetted flight. Free flight in 3DoF causes nausea (design.md section 10 wins).
  - Street View hops: fade between panoramas, never slide.
  - Tile streaming pops in over 1–3 s on mobile data.
  - **Risk: Medium–High** (comfort, pop-in, heat from streaming).
- **Size:** Cesium's native library adds roughly 15–25 MB per CPU type to the app. Native code can't be downloaded later (problem 1), so the Earth engine weighs on everyone's install unless it goes in a Play feature module. Data is streamed.

**BRINK Traveler, Blue Planet VR, NatGeo Explore → Escapes+ / Places.** Verdict: **content packs, our own material.**
- *Now:* stereo 360 photos and video of places, plus narration, on the Panorama engine. Content can be commissioned, our own, Codex-made (per decision log), or CC-licensed.
- *Photogrammetry or splats like BRINK:* after a G57 spike (problem 10).
  - aras-p/UnityGaussianSplatting is MIT but untested on mobile.
  - Photogrammetry meshes (glTF, decimated) run fine on phones today. Sketchfab and Poly Haven have CC models; check each one's licence.
- Blue Planet and NatGeo themselves are licensed works: **Skip** (problem 4).
- **UX risk: Low** (3DoF fits 360 content perfectly). **Size:** 25–60 MB a place (4K–8K panoramas in ASTC + Opus audio).

### 2.4 Documentaries and space

**Mission ISS, Star Chart, Spheres → Space.** Verdict: **Build + Import data.**
- *Planetarium:* positions from **cosinekitty/astronomy (Astronomy Engine, MIT, has C#)**. Stars from the **HYG database (CC BY-SA 4.0: attribute it, and share-alike applies to the star data file, not our app)** or the public-domain Yale Bright Star Catalogue. Constellation art and figures are ours, from Codex.
  - Note: the HYG repo is now archived on GitHub; take a tagged copy.
  - d3-celestial (BSD-3) has ready constellation line data.
  - Avoid Stellarium (GPL) and its sky cultures unless each one's licence is checked.
- *ISS tour:* NASA 3D Resources say their models are free and "without copyright". Follow NASA's media usage guidelines: no NASA logo as our branding, no implied endorsement. The GitHub mirror is 5.1 GB; download only the ISS model (ask before downloading).
- *Spheres:* licensed film → Skip. We tell our own "space story" with the Scene engine.
- **UX risk: Low** (3DoF, slow, seated). **Size:** ~40 MB.

**Anne Frank House, Titanic VR, Notes on Blindness, On the Morning You Wake → Skip / Partner-only.** All licensed works with estates or publishers behind them. Our substitute: a "Stories" pack type on the Scene engine for our own or public-domain history later (education wave).

### 2.5 Wellness

**TRIPP, Guided Meditation VR, Liminal, Maloka → Calm.** Verdict: **Build (small) on Escapes.**
- Breathing guide: a slow light orb that follows the breath, with sound synthesised in code like our ambience. Guided sessions: recorded voice per language (cost: voice talent per language) or on-device TTS (lower quality; check language coverage first).
- Maloka-style habit "island": a small 3D garden that grows one step per day. It needs only local save data, no account.
- Hands off: switch the camera off (back to 120 Hz, cooler phone), with gaze + voice only. This is the one mini app where that is clearly the better UX.
- **UX risk: Low.** **Legal: low** (our own content). Avoid medical claims in store text.
- **Size:** 30–50 MB per world + ~0.5 MB per voice minute (Opus).

**FitXR → Skip.** You can't see the room, the headset straps on cheap viewers slip under fast movement, and 30 fps camera hands can't score punches. Injury risk with no room boundary.

### 2.6 Learning

**PianoVision, Imarok → Keys.** Verdict: **Later; high risk.**
- MR-on-a-real-piano needs crisp, low-latency passthrough and finger tracking on ten fingers. One rear camera at 30 fps, seen through Cardboard lenses, can't do it.
- A VR version: falling notes onto a virtual keyboard, with the real keyboard connected over USB or Bluetooth MIDI (Android MIDI API; CoreMIDI on iOS). Problem: the player can't see their real keys while wearing the headset.
- Guitar: pitch detection from the mic with **spotify/basic-pitch (Apache-2.0)** running on LiteRT, which we already ship.
- Songs: public-domain MIDI only (pop songs need music licences).
- **UX risk: High.**

**Mondly → Skip for now.** Language courses are mostly content (lessons in many language pairs). Revisit in the education wave with on-device ASR (sherpa-onnx, which we ship).

**Tribe XR → Skip.** DJ-ing needs two precise hands and licensed music. Mixxx is GPL.

**Nanome → Molecules.** Verdict: **Build (small)**, education wave.
- Ball-and-stick and ribbon views in our own code. Structures come from the RCSB Protein Data Bank (wwPDB data are CC0) and are fetched on demand.
- UnityMol is GPL/LGPL with a commercial licence on request, so avoid it.
- Rotate with a one-hand pinch-drag; zoom with two hands when ready.
- **UX risk: Low–Medium.** **Size:** ~6 MB.

### 2.7 Creative

**Open Brush, Gravity Sketch, Vermillion, SculptrVR → Paint.** Verdict: **Build + Import Open Brush brushes.**
- **icosa-foundation/open-brush (Apache-2.0, 1.2k★, active)**. Its brush shaders and stroke mesh code can be reused. The whole app (Unity 2022.3, 6DoF controllers, a 1.2 GB repo) can't be imported as-is.
- What fits our hands: painting on a canvas or shell in front of you (Vermillion-like) and ribbon strokes on a fixed depth surface. One camera can't give the accurate hand depth that free 3D sculpting (Gravity Sketch, SculptrVR) needs, so: **no sculpting.**
- Gravity Sketch and Vermillion are closed products; we take only the idea.
- **UX risk: Medium.** 70–100 ms stroke lag is noticeable; smooth the strokes (predictive filter) and keep brushes soft.
- **Size:** ~15 MB.

**SketchAR, Stencil, Pencil, Gesture VR → Trace (phone mode).** Verdict: **Build (small), but not in the headset.**
- These apps work with the phone on a stand or glass over the paper, not on the face. In a Cardboard headset the camera view is mono, offset from the eyes and lagging, so the hand misses the line.
- Phone mode: ARCore image or plane anchor, the sketch overlaid on the camera view, opacity slider. Gesture-drawing timer with a pose library, which needs CC0 or commissioned photos.
- **UX risk: Medium** (anchor drift while drawing). Needs a phone-mode section in design.md.
- **Size:** ~10 MB + ~20 MB of poses.

### 2.8 MR utilities

**Meta Hyperscape Capture → Skip.** Training a room replica needs a server GPU and the user's room images in the cloud (privacy, cost). Viewing splats on phones is unproven (problem 10).

**Measure! → Skip.** Measuring by pinching surfaces through a lagging mono camera in a headset is worse than any phone measure app. Google retired its own.

---

### 2.9 Content: free and openly licensed only (decided 8 Dec)

**The rule.** Content goes into a pack only if its licence lets anyone reuse it, for free, in a commercial app:
- **OK:** public domain, CC0, CC BY (credit the author), Licence Ouverte 2.0.
- **OK with care:** CC BY-SA. Share-alike applies to that file and any edits of it, not to our app.
- **Never:** CC BY-NC (we sell packs and the core app is a product), CC BY-ND (we must re-project and compress), "free to watch" or "free to download" with no reuse licence, and anything that needs payment.

Each pack's manifest names every item's licence and credit line. The pack's detail page and Settings › About › Credits show them.

**"Free to watch" is not "free to reuse".** Example: Anne Frank House VR is free on Steam and Meta, but no licence lets others redistribute it, so we can't include it.

**The ten items that needed licensing:**

| Item | Openly licensed? | What we use instead (licence) |
|---|---|---|
| Anne Frank House VR | No (free to play, no reuse licence) | Nothing comparable. Skip. |
| Titanic VR | No | Skip. |
| Notes on Blindness | No | Skip. |
| On the Morning You Wake | No | Skip. |
| Spheres | No | Space pack from NASA 3D models and imagery ("without copyright"; follow NASA media guidelines: no NASA logo, no implied endorsement). |
| NatGeo Explore VR | No | Our own Escapes places. Smithsonian Open Access 3D models (CC0, checked per item) for museum objects. |
| Blue Planet VR | No | Our own ocean places (Codex art per decision log). |
| Xtadium (sports) | No | Skip. Sports broadcasts are never openly licensed. |
| Bigscreen's films | No | The user's own videos in Cinema; Blender Studio open films (CC BY 4.0; credit "(CC) Blender Foundation · studio.blender.org"; no Blender logos) in Shorts. |
| Pop songs in Keys | No | Public-domain compositions. Recordings and sheet editions carry their own rights: Musopen asks for credit and its own materials are restricted, so check each track. Mutopia Project's licence is still to check. |

**Free sources already confirmed:** NASA 3D Resources; Smithsonian Open Access (CC0 items only; some carry conditions); Blender Studio films (CC BY 4.0); Depth Anything V2 Small (Apache-2.0); HYG star data (CC BY-SA 4.0); Panoramax IGN imagery (Licence Ouverte 2.0); Poly Haven and Kenney (CC0, already in the reuse map).

## 3. The cloud marketplace: how downloadable mini apps work

### 3.1 The options

| Option | What a mini app is | Android (Play) | iOS (App Store) | UX/perf | Verdict |
|---|---|---|---|---|---|
| **A. Content packs on built-in engines** | Unity Addressables (AssetBundles): scenes, prefabs, ASTC textures, audio, video, strings, plus a JSON manifest. Logic is limited to scripts compiled into the app (engines) and declarative data (timelines, hotspot graphs). | Allowed (assets aren't executable code). | Allowed. Games download levels this way; 2.5.2 is about code. | Native speed, our design rules apply, our hands work. | **Recommended** |
| B. Scripting runtime + sandboxed API | Content pack + scripts in Lua (**MoonSharp**, BSD-3, pure C#, runs under IL2CPP; **xLua**, MIT, native), JavaScript (**Jint**, BSD-2, pure C#; **PuerTS**, BSD-3, V8/QuickJS), or WASM (**WAMR**, Apache-2.0, has an interpreter mode for iOS). | Allowed only if scripts reach Android APIs indirectly (through our API), and we're responsible for any policy breach a script makes possible. | Risky. 2.5.2 bans downloaded code that changes features. 4.7 names only HTML5/JS mini apps, and exposing native APIs to them needs Apple's prior permission (Mini Apps Partner Program). Lua or WASM isn't named. | Interpreters are 10–100x slower than IL2CPP C#, with GC spikes, so hot loops (hands, physics) must stay in our engines. | **Later, Android-only trial at most**, after legal review |
| B′. Hot-update C# (**HybridCLR**, MIT) | New C# downloaded and interpreted inside IL2CPP | Grey: full API access is not "indirect". | **Clear 2.5.2 breach.** | Good | **Rejected** |
| C. Web runtime (WebView, HTML5/JS) | A web page per mini app | Allowed. | The route Apple 4.7 names. | A WebView in a Unity stereo scene is slow (texture copy each frame), and hands and design.md don't reach inside it. | **Rejected: conflicts with the "NO browsers" rule.** |
| D. Separate apps per mini app (Play feature modules, or full APKs) | Code delivered by Play itself | Allowed (code comes from Play). Unity builds one IL2CPP library, so C# can't be split into feature modules. Native libraries (e.g. Cesium) could be. | No equivalent. | Install friction; leaves our world. | Only to keep **native libraries** out of the base install (Earth) |

### 3.2 Recommendation

**Option A: "engines in the app, mini apps from the cloud".** Agreed by the founder on 8 Dec 2026.
- An **engine** is a small C# module compiled into Bombay Blues: Player, Panorama, Scene, Sky, Calm, Paint, Trace, Molecule, Earth, plus our game templates.
- A **mini app** is a signed content pack that names one engine and carries everything else: world, art, audio, narration, strings, hotspots, levels, settings.
- New mini apps on an existing engine ship from the cloud any day, with no store review. A new engine ships with an app update, about once a month.

Why:
1. It passes both stores with no grey areas.
2. It keeps design.md and our hand input in charge of every mini app, which matters most for "UX is everything".
3. It gives native speed at 60/120 Hz.
4. It keeps packs small, because code, shaders and the shared UI live once in the app.

What it costs: third parties can't write logic, so an open creator marketplace is limited to what our engines can express. That's acceptable for a first-party marketplace. Option B can be trialled later on Android alone, if creators ask for it.

### 3.3 What is in a pack

```
pack/
  manifest.json      id, version, engine + min engine API, min app version, title/description per language,
                     age rating, size, permissions, price SKU (or free), content licences + attributions
  catalog_<platform>_<unity>.json   Addressables catalog for this build variant
  *.bundle           AssetBundles (ASTC textures, meshes, Opus audio, localized strings)
  signature          Ed25519 signature over manifest.json (which lists SHA-256 of every bundle)
```
Rules: packs reference only scripts in the app (no MonoBehaviours of their own); shaders come from the app's shader set (a pack can't add a shader variant the app stripped); one pack = one engine.

### 3.4 Hosting, CDN and fallback
- **Primary:** Firebase Cloud Storage + CDN (already in the v1 plan). Remote Config points to the catalog URL.
- **Fallback (rule 6):** a mirror bucket on a second provider (e.g. Cloudflare R2, which charges no egress) holding the same signed files. The client tries the primary, then the mirror. Signatures make the host untrusted, so a mirror can't serve fake packs.
- Play Asset Delivery only for content bundled at install (Home, tutorial); the marketplace uses our CDN so Android and iOS share one pipeline.

### 3.5 Versioning
- Three numbers per pack: pack version (semver), **engine API version** (bumped when an engine breaks old packs), and build variant (platform x Unity version x texture format).
- The catalog lists every variant. The client picks the newest compatible one. Packs that can't load on this app version show "Update Bombay Blues to open this", never a crash.
- CI loads every live pack against each release candidate before the app ships (problem 11). Rollback = re-point the catalog.

### 3.6 Signing and integrity
- Ed25519 manifests signed offline with a key that never touches the CDN. Public key pinned in the app; two keys pinned so one can rotate.
- Verify with BouncyCastle (bc-csharp, MIT, pure C#, works under IL2CPP) or libsodium.
- Bundle SHA-256 checked after download and before load. Addressables' own CRC detects corruption, not tampering, so it isn't enough on its own.

### 3.7 Permissions per mini app
- Each manifest declares what it uses: `hands` (camera), `mic`, `location`, `gallery.read`, `ar6dof`, `phoneMode`, `network:[domains]`.
- The download sheet lists them in plain words ("Uses your camera for hands"). The OS permission prompt comes only at first use, as today.
- Enforced by the engines: a pack has no code, so it can do only what its engine offers. Network calls go through one gateway that checks the domain allowlist.
- Age rating per pack; parental controls hide packs above the set age (also required by Apple 4.7.5 if we ever go option C/B on iOS).
- No telemetry from packs without the existing consent.

### 3.8 Size budgets and offline
- Target **≤60 MB per pack**, hard cap 150 MB. The first scene must open after **≤30 MB**; the rest streams in while you're inside.
- Ask before any download over mobile data, with the size shown. Check free storage first.
- Packs work offline once downloaded, except Earth (streamed by design) and the Shorts films (streamed unless saved).
- Least-recently-used packs are evicted when storage is low, except ones the user pins. Evicting never loses saves; save data lives apart from the pack.

### 3.9 Install UX (design.md rules apply)
- The marketplace is an Explore section, not a separate store screen. Tapping a pack shows size, permissions and price, then downloads in the background while you stay in Home. The tile fills like a progress ring and gives a soft sound when ready.
- Opening a downloaded pack must feel like opening a built-in experience: the same scene transition (design.md 7.4), under 1 s to the first frame.
- Paid packs: Play Billing / StoreKit non-consumable purchases, restored on a new phone through the store account (no accounts of our own needed).

### 3.10 iOS port
- Option A ports as-is. Addressables and Ed25519 run the same on iOS, and the engines are shared C#.
- Per-engine platform needs go behind interfaces (rule 2): Media3 → AVPlayer, SMB (Android only until an iOS library is found), MIDI → CoreMIDI, ARCore → ARKit.
- Packs that need the Phone apps window don't exist, so nothing in the catalog is Android-only except network-share browsing, which is marked per pack.

---

## 4. Follow-ups spotted (outside this task)
- `docs/reuse-map.md` lists adrenak/UniVRMedia as "2025-08"; GitHub shows it archived with its last push in Oct 2018. Cinema should look at Media3 + our own projection shaders instead.
- PhoneVR (GPL-3.0) should be added to the reuse map's "Avoid" line, next to Moonlight, so nobody pulls it in.

## 5. Sources (checked 8 Dec 2026)
- Repos via `gh api repos/...`: icosa-foundation/open-brush (Apache-2.0), icosa-foundation/open-blocks (Apache-2.0), alvr-org/ALVR (MIT), PhoneVR-Developers/PhoneVR (GPL-3.0), moonlight-stream/moonlight-android and moonlight-common-c (GPL-3.0), Sunshine (GitHub now resolves LizardByte/Sunshine to SunshineStream/Sunshine; GPL-3.0), CesiumGS/cesium-unity (Apache-2.0), cosinekitty/astronomy (MIT), astronexus/HYG-Database (CC BY-SA 4.0, archived), ofrohn/d3-celestial (BSD-3), nasa/NASA-3D-Resources (no licence file; NASA says "without copyright"), spotify/basic-pitch (Apache-2.0), hierynomus/smbj (Apache-2.0), androidx/media (Apache-2.0), aras-p/UnityGaussianSplatting (MIT; README: mobile untested), DepthAnything/Depth-Anything-V2 and Video-Depth-Anything (Apache-2.0 code), moonsharp-devs/moonsharp (BSD-3), sebastienros/jint (BSD-2), Tencent/puerts (BSD-3), Tencent/xLua (MIT), bytecodealliance/wasm-micro-runtime (Apache-2.0), focus-creative-games/hybridclr (MIT), bcgit/bc-csharp (MIT), MirrorNetworking/Mirror (MIT), Unity-Technologies/com.unity.webrtc (Unity Companion Licence), jupnp/jupnp (CDDL-1.0), rustdesk/rustdesk (AGPL-3.0), adrenak/UniVRMedia (MIT, archived, last push 2018-10), LBT-CNRS/UnityMol-Releases (GPL/LGPL + commercial).
- Google Play, Device and Network Abuse: https://support.google.com/googleplay/android-developer/answer/9888379
- Apple App Review Guidelines (2.5.2, 3.1.1, 4.7): https://developer.apple.com/app-store/review/guidelines/ and the Mini Apps Partner Program: https://developer.apple.com/programs/mini-apps-partner/
- Google Map Tiles API policies: https://developers.google.com/maps/documentation/tile/policies (the Maps Platform Terms page didn't load; section 3.2.3 still to be read by a person)
- Cesium ion pricing: https://cesium.com/platform/cesium-ion/pricing/
- Spotify Web API access: https://developer.spotify.com/blog/2025-04-15-updating-the-criteria-for-web-api-extended-access, https://developer.spotify.com/blog/2026-02-06-update-on-developer-access-and-platform-security, https://techcrunch.com/2026/02/06/spotify-changes-developer-mode-api-to-require-premium-accounts-limits-test-users/
- Discord Social SDK (mobile, terms): https://docs.discord.com/developers/discord-social-sdk/core-concepts/mobile, https://support-dev.discord.com/hc/en-us/articles/30225844245271-Discord-Social-SDK-Terms
- Mapillary licences: https://help.mapillary.com/hc/en-us/articles/115001770409 · Panoramax: https://docs.panoramax.fr/federated-catalog/
- Android media buttons: https://developer.android.com/media/legacy/media-buttons
- Blender Studio licensing: https://studio.blender.org/films/spring/pages/about/, https://studio.blender.org/terms-and-conditions
- NASA 3D Resources: https://science.nasa.gov/3d-resources/
- UnityMol: https://sourceforge.net/projects/unitymol/
- Smithsonian Open Access (CC0 3D): https://www.si.edu/openaccess · Musopen terms: https://musopen.org/faq/ · Anne Frank House VR (free, no reuse licence found): https://www.annefrank.org/en/about-us/what-we-do/publications/anne-frank-house-virtual-reality/
- YouTube Cardboard on Android (2022 status): https://piunikaweb.com/2022/10/28/youtube-for-ios-missing-watch-in-vr-option-heres-an-explanation/
