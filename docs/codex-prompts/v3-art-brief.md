# Bombay Blues v3 art brief (Codex)

Source of truth: `docs/design.md` (section 4 "Monsoon Penthouse" palette, section 5 type and icons) and the founder's Visual Product Bible V3 (8 Dec 2026). All art is original. No Apple, Meta, Netflix or other brand artwork, logos, UI or recognisable trademarks. No sparkle / "AI star" motifs, no neon-void backgrounds, no purple-blue gradient heroes, no glassmorphism-for-its-own-sake, no text baked into images.

## Look

- Mood: a monsoon evening in a Mumbai penthouse. Warm amber interior light (lamps, LED coves, candle glass) against cool blue-hour navy outside. Rain.
- Palette anchors: night navy `#0B1020`, deep sea `#12304A`, sodium amber `#E9A23B`, lamp glow `#F2C27A`, warm white `#F7F3EE`, monsoon teal `#3FB8AF`, coral `#F2705E`.
- Rendering: photographic, cinematic, physically plausible light, soft highlights, high dynamic range but no blown whites, no lens flares, no chromatic aberration, no film grain, no depth-of-field blur (VR needs everything sharp).

## Panoramas (equirectangular, 2:1, seamless where the left and right edges meet, horizon exactly on the vertical centre, no people, no text, no watermark)

Generate each at the largest 2:1 size available. Save as PNG with the exact names.

1. `design/art/pano/marine-drive-night-rain.png`: the view from the 22nd floor over Marine Drive (Queen's Necklace), blue hour after rain. The curved promenade of amber street lights sweeps from the left to the far right, traffic light trails on the road, the Arabian Sea with reflections, the city skyline of tall residential towers with lit windows across the bay, low heavy monsoon clouds, light rain haze. The half behind the viewer continues the city (towers, lights, hills of Malabar Hill) so the image is a full 360. Outside only: no window frames, no interior.
2. `design/art/pano/marine-drive-dusk-rooftop.png`: the same bay at dusk (sun just set, coral and amber sky to the west over the sea, deep navy above), seen from a rooftop terrace at the 30th floor. Outside only; no railing, no floor (the game adds its own rooftop).
3. `design/art/pano/escape-monsoon-ghats.png`: a covered wooden deck of a hill cabin in the Western Ghats during monsoon: mist-filled green valley, waterfalls on cliffs, heavy rain, dusk. Outside landscape only (the app adds the near deck).
4. `design/art/pano/escape-starlit-beach.png`: a quiet beach at night under a clear sky full of stars and the Milky Way, calm sea with gentle surf, a few palms, a distant lighthouse. Natural colours, not neon.
5. `design/art/pano/escape-himalaya-sunrise.png`: a Himalayan overlook at sunrise above a sea of clouds, snow peaks catching pink and gold light, a few prayer-flag-free pines in the foreground slope.
6. `design/art/pano/stadium-night.png`: inside an open-air football stadium at night, seen from the penalty spot facing the goal end: floodlights, packed stands with an abstract crowd (no faces readable, no logos, no ad boards text), green pitch fading into the stands. The goal itself is NOT in the image (the app adds it).

## Launcher and card art (square 1024 × 1024 PNG, a rounded-square tile composition is added by the app, so fill the full square, subject centred with breathing room, single key light from the top-left)

Save to `design/art/tiles/<name>.png`:

- `cinema`: a private theatre: a huge softly curved screen glowing with a mountain dawn, warm architectural edge lights, two plush seats in silhouette.
- `arcade`: luminous teal, amber and coral balloons floating over a dusk skyline seen from a rooftop.
- `escape`: a monsoon cabin deck looking into a misty green valley, warm lantern on the rail.
- `memories`: a warm gallery wall with framed photographs (abstract family-and-travel images, no readable faces), a small spotlight.
- `phone-apps`: a phone floating in a warm room, its screen showing an abstract grid of colourful rounded app tiles (no real app logos).
- `your-room`: a real living room seen through a soft circular reveal, with one floating window in the room (mixed reality).
- `settings`: a beautiful machined brass dial and toggle on smoked dark glass.
- `home`: the penthouse sofa and glazing with the Marine Drive night view.
- `skyline-pop`: hero card for the balloon game: balloons bursting into warm particles over the dusk bay.
- `penalty`: hero card for the football game: a ball on the penalty spot under floodlights, the goal and keeper in soft focus is NOT allowed (keep everything sharp): keeper mid-dive, night stadium.
- `escape-monsoon`, `escape-beach`, `escape-himalaya`: small cards matching panoramas 3–5.

## Icon set (SVG, hand-drawn by Codex in vector code, no image generation)

Save to `design/icons/<name>.svg`, 24 × 24 viewBox, 1.75 stroke, round caps and joins, `stroke="currentColor"`, no fill except where named "filled". One consistent family; slightly soft geometry with a warm, architectural character (not Material, not SF Symbols, not Lucide copies).

home, apps, cinema, arcade, escape, memories, phone, room, settings, mic, mic-off, record, stop, recenter, back, close, play, pause, skip-back-10, skip-forward-10, volume, volume-off, captions, screen-size, brightness, hand, eye, battery, wifi, rain, sun, moon, bell, profile, search, plus, check, chevron-left, chevron-right, trophy, restart, timer, photo, landscape-16x9, portrait-9x16, wake-voice.

Also `design/icons/sheet.png`: all icons on one dark sheet (`#1E1B19`) in warm white for review.
