# Abyss: deep-sea survival

Research record for game 02. Checked 28 December 2026. **Single player.** Roadmap line: "Air running out, something large below." A [second look](../../reports/screens/abyss/look-2.jpg) exists as still pictures; nothing plays. The design below is a proposal for the founder.

## What Abyss is

You pilot a tiny submarine into the deep sea, alone, to find out what happened to a station that went silent. Air is always running down. Your lamp shows the way, and it also shows something very large where you are.

## What we studied

| Reference | What it is | Checked how |
| --- | --- | --- |
| **Subnautica** (the named benchmark) | Survive and explore an alien ocean; 96% of 191,207 English reviews positive | [Top player reviews, for and against](https://steamcommunity.com/app/264710/negativereviews/?browsefilter=toprated); [VR review](https://www.uploadvr.com/subnautica-review-pc-vr/); [32 minutes in VR](https://www.youtube.com/watch?v=c7-VqL78QsI) and [a creature attack](https://www.youtube.com/watch?v=jQz-PlZkYC0) sampled as frames |
| Subnautica 2 | The sequel, early access, up to 4 players; 93% of 80,774 | [Reviews](https://steamcommunity.com/app/1962700/negativereviews/?browsefilter=toprated) |
| Subside | Realistic free-diving in VR; 96% of 534 | [Reviews](https://steamcommunity.com/app/2550040/negativereviews/?browsefilter=toprated), [UploadVR](https://www.uploadvr.com/subsides-steamvr-release-delivers-eye-watering-graphics/) |
| FREEDIVER: Triton Down | Escape a sinking ship on one breath, VR; 83% of 327 | [Reviews](https://steamcommunity.com/app/995230/negativereviews/?browsefilter=toprated) |
| Narcosis | Walk the sea floor in a heavy suit, VR optional; 75% of 1,216 | [Reviews](https://steamcommunity.com/app/366870/negativereviews/?browsefilter=toprated) |
| Iron Lung | Blind in a tiny submarine; 92% of 8,632 | [Reviews](https://steamcommunity.com/app/1846170/negativereviews/?browsefilter=toprated) |
| Ocean Rift | VR sea-life park; 78% of 128 | [Reviews](https://steamcommunity.com/app/422760/negativereviews/?browsefilter=toprated) |

## Play time and pace

- **Air is counted in seconds.** In the attack clip the gauge starts at 45 and falls by one a second. Going up for air and down again is the beat of the whole early game.
- **The big creature takes about three seconds.** At 34.6 s it is a faint shape in brown murk; by 37.6 s the screen is black. Nothing but empty water for the twenty seconds before. The empty water is the fear.
- **The best VR view is from inside a craft.** In the 32-minute film the wheel, the player's arms and the frame fill the lower third and stay still while the sea moves. Colour tells you the depth: blue-green and sunlit at 9 to 34 m, brown, then black, then lava red at about 1,430 m.
- **Length.** Reviewers who loved Subnautica report 30 to 90 hours. The short ones are punished for it: FREEDIVER (45 to 60 minutes) and Iron Lung (about an hour) are praised, then marked down for ending.
- **Real figures.** There is rarely any significant light below 200 m ([NOAA](https://oceanservice.noaa.gov/facts/light_travel.html)). Red goes first and blue lasts longest. The largest known siphonophore, a colony animal like a glowing rope, was estimated at 150 feet, about 45 m ([Schmidt Ocean Institute](https://schmidtocean.org/new-species-discovered-during-exploration-of-abyssal-deep-sea-canyons-off-ningaloo/)).

## What people like

- Finding out for yourself. Again and again: play it blind, no guides, "wish I could play it for the first time again". Knowing the animals is the real upgrade.
- Always a reason to go a little deeper, and a new tool that lets you.
- Wonder and dread together. Sounds from something you can't see.
- In Subside, how true the look and the sound of being under water are. Divers say so.
- In FREEDIVER, swimming with your arms, and holding your own breath along with the game.
- In Iron Lung, the smallest space and the best sound: you hear it before you know.

## What people dislike

- **Late grind.** Clomping about for one more material to go 200 m deeper. Food and water as a chore, not a challenge.
- **Lost progress.** No automatic save in Subnautica; no checkpoints in Narcosis.
- **VR as an afterthought.** Head tracking only, menus cut off or too close, panels you can't press.
- **Pests.** In the sequel, small creatures that attack without end and can't be driven off.
- **Searching for one tiny item** (Subside), and nothing to do once the view wears off.
- **Swimming by arm is tiring,** and fast rises or bad controls make people sick.
- **Air that runs out so fast** you only march from bottle to bottle (Narcosis), and scares that are only sudden jumps.
- Low-detail animals close up, and animals that aren't their true size (Ocean Rift).

## Our design

**Seven linked stories, 28 December:** the founder asked for them; the proposal is in [abyss-stories.md](abyss-stories.md). What follows is the craft and the sea they share, and the setting of story 1.

**You, the craft, the place.** You are the relief pilot of *Jugnu* ("firefly"), a one-seat submarine with a glass nose. Station Sagar, 1,100 m down on a canyon wall off India's west coast, stopped answering eleven days ago. Its lights are still on. Story, names, station and animals are ours.

**The one idea: light is life, and light gives you away.** The lamp is the only way to see, and it draws what lives down there. Lamp off, you steer by sonar, by the glow of small creatures, and by sound.

**The big one** is a colony animal, longer than the largest ever measured: a rope of glowing bells that can go dark. You first take it for the station's lights. It follows light and engine noise, never kills without warning, and always gives a sound and a fading of the small lights around you before it comes. Three seconds from shape to hit, as in the footage, but the warning starts at least ten seconds earlier.

**A dive:** go down, find, choose how much light to risk, bring back something that lets you go deeper, get to air. About 15 to 20 minutes, always ending in safety at an air bell.

**Four depths, each its own colour, animals and rule**

| Depth | Look | What is new |
| --- | --- | --- |
| 1. Reef edge, 0 to 60 m | Blue-green, sun shafts, kelp, fish | Steering, air, the claw |
| 2. The wreck slope, 60 to 300 m | Blue going to grey; a freighter on its side | Lamp, sonar, leaving the craft on one breath |
| 3. The canyon, 300 to 1,100 m | Black, with living lights | The big one; lamp off |
| 4. Station Sagar and below | Warm lamps in black water; vents | What happened, and the way out |

**Taken as techniques:** empty water before danger; colour as depth; tools that open new places; story found in things people left; the craft as a still frame for the eyes.

**Left out:** hunger, thirst, base building, and searching for single small items. Sonar always shows where the next thing is.

**What we do better:** made for VR from the start, with every gauge a real dial in the cabin and no floating menus; saves at every air bell and on leaving; pests that can always be driven off; true sizes, which only a headset can show.

## Controls

| | Hands | One hand only | Controller |
| --- | --- | --- | --- |
| Steer | Close a hand on the stick and move it | Same | Left stick |
| Up and down | Raise or lower that closed hand | Same | Triggers |
| Lamp, sonar | Press the switch in the cabin | Open the hand, then press | A and X |
| Claw | Other hand reaches and pinches | Let go: the craft holds its place | Right stick and right trigger |

The craft holds still when no hand is seen, so losing the hand is never a death.

## Comfort

Seated, head turning only, like our phone tracks. The cabin stays still; the sea moves. No rolling. Top speed 4 m/s, turns no faster than 45° a second, soft vignette on turns. Swims outside are slow, short, pulled along a line by hand, and can be skipped with the claw.

## Phone budget

150,000 triangles in view, nothing see-through covering the view, 60 frames a second. Deep water helps: beyond about 40 m there is nothing to draw. Fog is worked out in each surface's own shading, not laid over the picture. Lamp light is one cone in the shader, with one small shadow picture drawn from the lamp; it is the first thing to drop if the phone gets hot.

## Our look against the footage, 28 December

[Second look](../../reports/screens/abyss/look-2.jpg), after the founder asked for the look to be improved first ([first look](../../reports/screens/abyss/look-1.jpg)): the reef, the freighter from ahead and to your right, and the Long One, all from the pilot's seat. Compared with the [32-minute VR film](https://www.youtube.com/watch?v=c7-VqL78QsI) at 4:00, 16:00 and 18:00. **These are still pictures made on the PC. Nothing moves, plays or makes a sound yet.**

| | Subnautica in VR | Ours |
| --- | --- | --- |
| The seat | Wheel, arms and frame fill the lower third | As strong: stick, gloved hand with a cuff, painted dash, live-looking dials, claws outside |
| The sea | Sun shafts, colour by depth | Close. Shafts, light ripples on the sand, blue at 78 m, black at 897 m |
| Sea life and plants | Dense, many kinds, detailed close up | Much closer: golden kelp, six kinds of coral and growth, a turtle, a manta, three kinds of fish. **Still worse close up:** corals and kelp are painted cards, and the ground far to the side is plain |
| The wreck | Detailed inside and out | Closer: rusted plates, weed, portholes, cargo in a torn hold. **Still worse inside:** there are no rooms to enter, and the house at the stern is plain |
| Lamp light | Real shadows | The lamp now has shadows. Cards of growth do not cast any |
| The big creature | A monster with a face | Different on purpose, and now drawn after the real animal |

**The real animal.** Films by [MBARI](https://www.youtube.com/watch?v=-iuLe5inW84) and [Schmidt Ocean Institute](https://www.youtube.com/watch?v=rm8oit09pGs) show what a siphonophore looks like: clear bells in rows round a bright cord, a burning body in tassels, then a hair-thin line of light curled into an enormous spiral. Ours is much larger and brighter than life.

Triangles, whole scene counted: reef 143,206, wreck 97,312, Long One 111,444, against a budget of 150,000. **Frame rate on the phone hasn't been measured.** To check first for heat: the murk (six steps for every point on the screen, each now also looking up the shadow), the lamp's shadow picture (the scene drawn once more), the cut-out cards, and the see-through bells, which overlap many times where the animal is close. If they cost too much, the shadow in the murk goes first.

## What decides whether it is good

An underwater scene is not a survival game. The first dive counts as built when it starts, has a goal, can be lost, can be finished and is saved, with its own sound and music. The full game needs at least four hours (design.md 11.1).

## Not checked

- Nobody here has played these games in a headset. Films were sampled, not watched whole.
- Speeds in Subnautica weren't measured; ours are our own guess to be tuned.
- Whether holding a closed hand up for 15 minutes tires people. An arm rest position has to be tested on the phone.
