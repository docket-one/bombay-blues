# Launch roadmap: 20 apps and games, at least 10 of them games

Written 24 December 2026 from the user's request that day. **Proposal for the founder's review.** The approved catalogue stays [build plan Revision 6](build-plan.md) until the founder changes it. Status here comes from the [build tracker](build-tracker.md) and both founders' trackers; nothing is called ready without a phone result.

What was asked for: thrill first (racing drones, stunts, race POV), standalone, long and high-quality play, strong multiplayer including a game like [GILLA](https://sidequestvr.com/app/64407/gilla), no balloon-pop fillers, and the phone's own features inside VR. Not everything at once: 20 in total, at least 10 games at launch.

## The one conflict to settle

Our record already holds exactly 20 numbered titles, 10 of them games. A GILLA-like game isn't among them, and Revision 6 says nothing joins the ten without the founder. **Recommendation:** let it take slot 08, Dead Signal. That game has not been started, covers the same survival ground, and would gain a multiplayer reason to exist. The alternative is an eleventh game, which means more work before launch.

## The games

| # | Game | The thrill | Players | Owner | State | Order |
| --- | --- | --- | --- | --- | --- | --- |
| 06 | **Drone Racer** | Pilot's-eye racing in three places (night city, sunny old town, derelict works), stunts that pay in boost, and Freestyle with no rings | Solo with rivals and a ghost, then live races | Co-founder | In development | 1 |
| 03 | **Night Circuit** | Cockpit racing | Solo, then live races | Founder | Planned | Flagship |
| 01 | **Blackout** | One complete tactical mission | Solo, then co-op | Founder | Planned | Flagship |
| 04 | **Dead Frequency** | Hunted through a dead metro | Co-op with nearby voices | Founder | Planned | Flagship |
| 08 | **Arm-run horror** (proposed; working title) | Move by pushing off floors and walls; scavenge while something listens | 4 to 8, one may be the monster | To be decided | Proposed | 2 |
| 05 | **Orbital** | Cockpit combat among wreckage | Solo, then wings of four | Co-founder | Planned | 3 |
| 07 | **The Ruins** | Climbing, traps, sword and bow | Solo, then co-op | Co-founder | Planned | 4 |
| 02 | **Abyss** | Air running out, something large below | Solo, then co-op | Co-founder | Planned | 5 |
| 09 | **GFC: Galactic Football Center** (working title) | Football through the player's own eyes, with huge special moves | Solo first, then live matches | Founder | Research started | Founder's request, 24 December |
| 10 | **Open**: suggested, the arm-run horror beside Dead Signal instead of replacing it | | | | Founder to decide | |

**On hold (founder, 24 December 2026):** Clubhouse and Wildwater. Nothing is deleted.

**A GILLA-like game on our hardware.** GILLA is arm-driven movement, scavenging, sound-hunting monsters and a mode where a player is the monster; its page rates it Mature 17+ and its comfort as Intense. Three things have to be proven first, in this order:

1. Pushing off surfaces with hands that only one rear camera can see. Test: cross a 20 m corridor ten times without a lost hand stopping you.
2. Comfort when the arms move you but the phone tracks only head rotation. Test: ten minutes, five people, with the vignette on.
3. Live rooms for eight. Today's relay is a test tool on one network. Public rooms also need accounts, reporting, blocking and an age gate.

Art, characters, levels and name must be our own.

## The apps

| # | App | What it does | Owner | State |
| --- | --- | --- | --- | --- |
| 11 | Cinema | Films, 2D and 3D, watch parties | Founder | In development |
| 12 | Mirror | The phone's screen in VR | Founder | Tested on the phone in part |
| 13 | Immersive 3D | Depth for flat video | Co-founder | In development |
| 15 | Escapes | Three real 3D places | Co-founder | Rebuilt; desktop tested |
| 17 | VRverse | A shared social space ("metaverse") | Founder's shared runtime | Planned |
| 20 | **The Dome** (proposed; working title) | A giant wraparound show drawn live, played with your hands or controller. Would become what Immersive Music is ([record](references/dome-show.md)) | To be decided | Built on the PC, waiting for a headset check |
| 14, 16, 18, 19 | Explore, Space Museum, Spatial Studio, Memories | See the build plan | Not decided | Planned or internal study |

## Phone features inside VR

These belong to Home rather than counting as separate titles. All are the founder's area.

| Feature | Route | Limits to be honest about |
| --- | --- | --- |
| Browser | Built on `lane/qa-device`: a private in-headset web page | Installed, not yet checked in the headset |
| Friends list, music | Built on `lane/qa-device`: side panel in Home | Same |
| Picking up notifications | Android's notification access, switched on by the user | A sensitive permission: needs clear consent and store approval. Nothing may be stored or sent |
| Replying on WhatsApp | The reply action that a message's own notification offers | Only while that notification exists; no chat history, no calls |
| WhatsApp and Instagram in full | Their real apps through Mirror | Apps may block capture, and touches can't be passed into them from VR. Signing in to their websites in our browser needs a terms check first |

## Controls, for every title

**Hands are the primary control. A simple Bluetooth controller can do everything too** (user, 24 December 2026). The reference controller has two sticks, a D-pad, A B X Y, two bumpers and two triggers. Each title must be playable start to finish either way, switch between them without a menu, and show the hints for whichever is in use. See design.md 6.

## What the reference list teaches

From general knowledge of these games, except where [a record exists](references/README.md); none was played. **Each needs its record before the title it feeds is built.** We take techniques, never names, characters, levels or art.

| References | What we want from them | Where it goes |
| --- | --- | --- |
| Iron Man VR, Star Wars VR | Flight you feel in your hands | Drone Racer, Orbital |
| Medal of Honor VR, Bonelab | Weight and physical objects | Blackout |
| The Climb 2, Spider-Man VR, AC Nexus, Batman: Arkham Shadow | Height, reach and moving through a city | The Ruins, later city tracks |
| Dungeons of Eternity, Asgard's Wrath 2, Blade and Sorcery, Behemoth, In Death | Melee, bow, co-op dungeons | The Ruins |
| Alien VR, Resident Evil 4, TWD, Ghost Town | Tension, scarce supplies, stealth | Dead Frequency, slot 08 |
| GILLA, Gorilla Tag | Moving with your arms, playing with friends | Slot 08 |
| Red Matter 2, House of Da Vinci, Wanderer | Machines worth touching, rich surfaces | Orbital, The Ruins |
| Real VR Fishing, Walkabout Mini Golf, Demeo | Relaxed company | Wildwater, Clubhouse |
| Deadpool VR | Pace and humour | No direct match |

## What "ready for launch" means

The Revision 6 list, unchanged: art direction, real levels, progression, save, sound, hands and controller, onboarding, pause and settings, and a steady 60 fps for 20 minutes on the Moto G57. **Ten games at that bar is a large amount of work and no launch date is implied here.** If a date matters more than the count, launching with fewer finished games is better than ten thin ones, as Revision 6 already says.
