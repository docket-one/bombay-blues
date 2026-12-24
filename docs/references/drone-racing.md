# Drone racing games

Checked 24 December 2026. For Drone Racer.

| Game | What it is | Reception |
| --- | --- | --- |
| [Liftoff](https://store.steampowered.com/app/410340/Liftoff_FPV_Drone_Racing/) | PC simulator: racing, freestyle, online play, track and drone editor; needs a gamepad or radio | Overwhelmingly Positive, 7,347 English reviews |
| [TRYP FPV](https://store.steampowered.com/app/1881200/TRYP_FPV_Drone_Racer_Simulator/) | PC simulator in early access: large real-looking places, chases, freestyle | Very Positive, 1,349 English reviews |
| [DVR Simulator](https://www.meta.com/experiences/dvr-simulator/3744737298949811/), [Liftoff XR](https://www.meta.com/ja-jp/experiences/liftoff-xr-drone/7255273587928394/), [RotorX](https://www.meta.com/experiences/rotorx/1390028137531764/) | Quest drone games; RotorX has computer rivals | Listings only, reviews not read |

**Play time.** The Liftoff reviewers we read had 5 to 2,780 hours. None of these games has a story; people stay for skill, tracks and tuning.

**Liked:** the feel of getting better within days, bold flying without breaking a real drone, beautiful places to fly through, building and sharing tracks. ([top Liftoff reviews](https://steamcommunity.com/app/410340/reviews/?browsefilter=toprated))

**Disliked, and what we do about it:**

| Complaint | Our answer |
| --- | --- |
| Sudden frame drops [made a player feel sick](https://steamcommunity.com/app/410340/negativereviews/?browsefilter=toprated) | Frame rate outranks looks; one mesh and few draw calls |
| Tutorial makes you let go of the controls, can't be skipped, starts you crooked | Learn while flying; hints never pause you; you always start and return lined up |
| Getting stuck in walls and ground | Solid things push you out, a hard hit puts you back at the last gate in about a second; tested with random flying |
| "Hard" tracks easy and "easy" ones impossible | Rival levels are set by lap time |
| Too few places | One finished city first, then a water course; the course is data, so more can follow |
| [Floaty, drifting or sluggish drones](https://steamcommunity.com/app/1881200/negativereviews/?browsefilter=toprated) | Quick, heavy feel: real weight and momentum |
| Chased things speed up unfairly | Rivals fly their own pace and never adjust to yours |

**Comfort.** A [reviewer of a Quest drone game](https://duuro.net/blog/drone-simulator-vr-review-meta-quest-3) felt sharp turns at first and then adapted. We ship with the camera fixed to the drone, as asked for by the co-founder on 24 December 2026 after trying a level-horizon version; the vignette is there for comfort. The *Steady* camera was removed at the founder's wish on 25 December; only the system's Reduce motion still levels the horizon. Not yet tried in a headset.

## Flight physics (rebuilt 24 December 2026)

The first version steered a speed along the drone's nose: no thrust, gravity or tilt, and turns no propeller could hold. The co-founder's verdict: "way too stable", "AI slop instead of realistic game". Reviewers of [Velocidrone and Liftoff](https://blog.uavmodel.com/fpv-drone-simulator-showdown-2026-liftoff-vs-velocidrone-vs-tryp-vs-uncrashed/) judge a simulator by the same things: weight, throttle and propeller wash. "Floaty" is the usual complaint.

| Real drone | Ours |
| --- | --- |
| Thrust to weight [8:1 to 10:1](https://www.unmannedtechshop.co.uk/blogs/knowledge-base/fpv-drone-thrust-to-weight-ratio-how-to-calculate-twr) | 7:1, 10:1 on boost |
| Top speed [about 165 km/h measured](https://oscarliang.com/speedybee-mario-5) on one 5-inch quad | 155 km/h, 167 on boost, measured in our tests |
| Drag from the rotors grows [in line with speed](https://arxiv.org/abs/1712.02402) | Rotor drag, plus body drag that is worse flat-on |
| Turns by driving motors unequally | Four motors with their own lag; thrust first gives way to turning |
| Shudders when dropped into its own wash | The same, only when falling straight |
| Self-levelling or full manual ("acro") | *Level* (default) and *Acro*; *Easy* moves the same sticks for you |

**An accelerator for Easy** (founder, 24 December, after playing on a PC: "epic", but "I could not find myself accelerating"). Easy held one speed, reached in under a second. Now you press to go: a crawl of 25 km/h with nothing pressed (a hover in freestyle), building to 145 km/h in about three seconds, and boost on top. The motors strain and the air streaks while you gain speed. By hand a pinch accelerates and a fist boosts; an open hand flies at half pace. With no hand in sight it still holds a steady pace by itself. *Level* and *Acro* keep the real throttle on the left stick. A **Controls** page lists it all for the way you fly.

**Simpler than real:** the body is round for turning purposes (no gyroscopic effects), wind blows evenly everywhere, propellers never break one at a time, and there is no motor tuning. Motor lag, weight distribution and rotor drag are typical values we chose, not measured from one drone.

**Checked by test:** level flight goes nowhere sideways; 40 degrees of tilt at hover throttle sinks; dead motors fall at 1 g; it slides on after levelling; a clipped propeller spins it; a scripted pilot using only throttle, tilt and yaw finishes all three stages with no crash or missed gate.

**Noted 25 December, not built** (founder): "dont add multiple controls - keep one, acceleration can be higher."

- **One way to fly.** Easy, Level and Acro become one: Easy's accelerator flying, the one the founder called "epic" after the fix. The choice goes from the menu, and the Controls page gets shorter. The cost: drone pilots who want full manual flying lose it.
- **Stronger acceleration.** Now about three seconds from the 25 km/h crawl to 145 km/h. Aim for under two. The real 5-inch drones above have the thrust for it. More push means stronger edge darkening for comfort.
- Drone Racer belongs to the co-founder: agree who does it before starting.

## Pace, against real footage

Watched frame by frame, 24 December 2026.

| Footage | What it shows | What we did |
| --- | --- | --- |
| [GoPro night race](https://www.youtube.com/watch?v=lMyCMinOBYw), [2016 DRL pilot feeds](https://www.youtube.com/watch?v=QSZmSNL_0r8), [2026 MultiGP final](https://www.youtube.com/watch?v=_LDYBkr9M0M) | A gate or flag every 0.5 to 1 s; 4 to 8 visible ahead as a curving trail; almost always banking | Ours came every 2.4 s. We matched it, and the co-founder found it "way too many rings". Now two checkpoints a lap and a guide arrow; the buildings give the sense of speed |
| [DRL fastest lap, Miami](https://www.youtube.com/watch?v=GTifvVZBNWs) (user's link) | Night stadium, neon corridors, LED gates, heavy blur, lap of about 53 s | Best laps of 38 to 49 s in our test flights |
| [Mountain run](https://www.youtube.com/watch?v=YPNtouPtkJY) (user's link) | Ground streaks outward from a sharp centre and horizon; the frame rolls and trembles | Blur worked out per surface from the drone's own speed, turning and motor buzz |
| [Coal factory](https://www.youtube.com/watch?v=_CpXa8K1BhI) (user's link; first 40 of 60 s seen) | Dive past a derelict plant, through a window, dark beams, a drop, silos, cooling towers with rolls, autumn woods | The Old Works stage, scored on stunts |
| [Rooftop run](https://www.youtube.com/watch?v=480NCbWEpVQ) | Skimming low over roofs in daylight | Kite Day |

**Freestyle** (user, 24 December 2026). Liftoff and TRYP both offer flying with no race. Ours has no rings, rivals, laps or clock, in all three stages, for one player.

## Sound

Measured from [The Sound of Drone Racing](https://www.youtube.com/watch?v=See1PJCPW4k), 24 December 2026: a hum at 140 to 180 Hz, the blades' own note at 500 to 680 Hz nearly as strong, and a roar that is even from 120 Hz to 4 kHz and falls away above. Our motors are made live from the four motors' actual speeds, so a turn, a climb or a cut throttle is heard as it happens. Rivals are heard from where they are, their pitch falling as they pass. Effects and each place's air are made by `design/sounds/synth_drone_sounds.py`.

**Not checked:** Velocidrone (often praised for its feel), DRL Simulator, the last 20 s of the coal factory video, hands-on play.
