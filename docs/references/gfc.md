# GFC: Galactic Football Center

Research record for game 09. Checked 24 December 2026. Working title. **Single player.** Founder's brief: FIFA's player view, Galactik Football, and Inazuma Eleven's special moves.

## What we studied

| Reference | What it is | Checked how |
| --- | --- | --- |
| EA FC, Pro camera | Career as one player, camera behind them | Founder's two videos ([settings](https://www.youtube.com/watch?v=2BlVPpSsic8), [match](https://www.youtube.com/watch?v=Nf8E3eemhpE)) sampled as frames; founder's three pictures measured |
| [POV Vision mod](https://www.youtube.com/watch?v=PZ04_hkSlOw) (founder's link) | The same game through the player's own eyes | Sampled every 0.4 to 4 s |
| Inazuma Eleven: Victory Road | Football where named special moves decide duels | [A competitive match](https://www.youtube.com/watch?v=YB_di2YaSuQ) sampled; reviews below |
| Galactik Football | Animated series: teams with a power called Flux; Netherball, played in a sphere | [Wikipedia](https://en.wikipedia.org/wiki/Galactik_Football), [fan wiki](https://galactikfootball.fandom.com/wiki/Netherball), and the [final match](https://www.youtube.com/watch?v=dlVsa-IFft8) from its own channel, sampled every 0.7 s at four stretches |
| [Sunday league from a head camera](https://www.youtube.com/watch?v=aeQuVF89hvY) | Real football, real pace | Three stretches sampled |
| REMATCH | One player in a 5-a-side team, no fouls or offside | [Reviews at source](https://steamcommunity.com/app/2138720/negativereviews/?browsefilter=toprated) |

## The Pro camera, measured

The founder's video sets **Pro Camera Zoom 20, Speed 7, Swing 5, Power Shot Zoom off**. Those are the game's own units, so the position was worked out from the pitch markings in the founder's three pictures, assuming a 105 m pitch and standard markings.

| | Behind the ball in our half | Around midfield | Sprinting at goal |
| --- | --- | --- | --- |
| Height | 5.6 m | 2.6 m | 2.4 m |
| Distance behind the player | 20 m | 14 m | 4 m |
| Tilt down | 8° | 7° | 8° |
| Width of view | 82° | 82° | about 104° |
| Fit to the markings | 1.0 px | 0.9 px | 3.5 px, so less certain |

- **It moves in smoothly.** In the match video it goes from the far view at 147 s to right behind the player by 150 s: about 3 s.
- It always faces the goal being attacked, and turns with the player near the corners.
- **What changes in a headset.** The lenses fix the width of view, so it can't widen to 104° in a sprint: the edges are there when you turn your head instead. Speed is shown by closeness, streaks at the edges and sound. The camera never tips the horizon; it slides, with a soft vignette while it moves in.

**Eyes, the second camera** (switch at any time). Eye height, own arms and boots in view, ball at your feet. The founder asked for its running bounce. We tried to measure it frame by frame, but head turns and cuts hid the rhythm, so ours will be tuned side by side with the video. Because a bouncing view is a common cause of sickness in a headset, it gets its own setting: Full, Soft or Off. The bounce moves the view a little and swings the arms, and never tilts the horizon.

## Pace and play time

- A special move in Victory Road takes **about 9 s** from wind-up to the ball leaving (230 to 239 s), then 4 s more until the keeper's choice.
- In a study of 95 Japanese league matches a player has the ball for **2.5 s** on average ([paper](https://arxiv.org/pdf/2308.05460)). In the Sunday league film the ball is at the player's feet for only a few seconds at a time, with the head up and turning in between.
- Sprinting starts above 25 km/h ([CIES](https://football-observatory.com/IMG/sites/b5wp/2021/wp356/en/)); the hardest shots of one Bundesliga round were 102 to 113 km/h ([source](https://bundesliga.com/en/bundesliga/news/shot-speed-aws-bmf-match-facts-dfl-latest-matchday-25288)).
- Not found: Victory Road's match length.

## What people like

- Victory Road: matches called a mix of [simplicity and depth](https://game8.co/articles/reviews/8861), duels, chained shots, crowd and tackle sound, music.
- REMATCH: being one player, constant play. The top-voted complaint of its fans is that [teammates never pass](https://steamcommunity.com/app/2138720/reviews/?browsefilter=toprated).

## What people dislike

- Victory Road, in [a player's review after 86 hours](https://steamcommunity.com/app/2799860/negativereviews/?browsefilter=toprated): grinding for moves with 15 to 20 currencies, repeated matches, dull training games. Reviewers add a [crowded menu](https://twistedvoxel.com/inazuma-eleven-victory-road-review/) and a hard start.
- REMATCH: poor online matching, exploits, quiet music, a paid pass on top of the price. All avoided by being single player and free.
- EA FC career: the [camera losing the ball](https://forums.ea.com/discussions/fc-26-feedback-en/fc-26-%E2%80%93-core-gameplay-broken-by-camera-sync-issues/12616901) on long passes and weak AI teammates. One player asked for [true first person with head tracking](https://forums.ea.com/discussions/fc-26-general-discussion-en/add-first-person-camera--90-minute-matches-in-fc-26-ps4-support/12354777), which is what a headset gives.

## What we build

- **You are one player** in a team of seven. Two halves of three minutes. **Fast, no offside, no stoppages for throw-ins:** the ball comes back off an energy wall.
- **Teammates who pass.** They look for you, and call when they are free.
- **Duels and special moves.** Playing well fills your *Pulse*. A full Pulse lets you use a move of ours: shots, dribbles, tackles and saves. First time about 5 s, then 2.5 s, always skippable. You perform it: draw the shape with your hand, or hold and release on the controller. Timing decides its strength.
- **A season of at least three hours:** planets with their own stadium, weather, gravity and rival captain, from a daylight coast to a sphere arena in space. Every match brings a new place, rival or rule. Moves are earned by winning, with no currencies.
- **Controls.** Hands: hold a pinch and move it like a stick to run, look at a teammate and let go to pass, push forward to shoot. Controller: left stick runs, right trigger sprints, A passes, B shoots, X tackles, Y does a special move, right stick click changes camera.
- **Our own** names, teams, people, kits, moves, music and world. Nothing from FIFA, Galactik Football or Inazuma Eleven.
- Everything in [design.md 11.1](../design.md).

## The light in Galactik Football, and ours

What the light does in the final match, at the times shown:

| Seen | When | Ours |
| --- | --- | --- |
| Wisps rise off the head and shoulders like flame, before anything else happens | 490 to 497 s | **Wisps:** the player's Pulse filling. Everyone can see who is ready |
| Threads lash round arms and legs | 498 to 503 s, 912 to 915 s | **Threads:** a move being performed |
| A pillar stands from the grass to the roof | 503 s | **Pillar:** a full Pulse, once a match at most |
| A ring races out through the grass from the feet | 787 s | **Ring:** a jump or a strike. It also shows how far a tackle or save reaches |
| The ball becomes a white glow with a long tail | 917 to 924 s | **Comet:** a charged shot |

In the show a build-up lasts 6 to 14 s (911 to 917 s, 490 to 504 s). That works on television. Ours takes 5 s the first time and 2.5 s after.

**Ours is made of ropes with weight, not a drawn-on effect.** Each strand has 14 points. The first is tied to a hand, foot, back or the ball. The rest are dragged by the air, lifted like flame and stirred by a swirling wind. Running, turning and striking shape it without separate animation. On the ball, the strands wind the way the ball really spins, so **a keeper can read the curl from the light**. The light has a use: brightness is the charge left, colour is its nature, and it thins as the charge runs out.

Colours, names and shapes are ours: *Pulse*, not Flux.

## Rules of the match

Read at source: [the ball](https://theifab.com/laws/latest/the-ball/) (68 to 70 cm round, 410 to 450 g), [fouls](https://theifab.com/laws/latest/fouls-and-misconduct/). The FA's small-sided pitches are up to 60 by 40 m ([its laws](https://thefa.com/-/media/cfa/middlesexfa/files/cups-and-competitions/the-fa-small-sided-laws.ashx), seen in search results only).

| Real rule | GFC |
| --- | --- |
| 11 a side, 105 m pitch | 7 a side, **60 by 40 m**, so you are always near play. Goal 5 by 2.2 m |
| Two halves of 45 minutes | Two of 3 minutes; level after that, next goal wins |
| Offside | **Off by default**: with seven a side on a short pitch it stops more play than it adds. A switch in settings turns it on for people who want it |
| Throw-ins | None: the energy wall along the sides returns the ball, and playing off it is a skill |
| Corners and goal kicks | **Kept** (founder's list, 24 December). The wall stands along the sides only. Over the goal line off a defender: a corner, a cross to head or volley. Off an attacker: the keeper's goal kick, short or long |
| Kick-off | From the middle at the start, after half-time and after each goal |
| Half-time | 20 seconds: the score, best moment, change your three moves, music. Teams change ends |
| Fouls | Kept simple: a tackle that hits the player and not the ball, from behind or late, is a foul. Free kick, and the fouler's Pulse is emptied. Second one, a minute off. No red cards |
| Penalty | Kept, for a foul in the box: a duel of you and the keeper, 7 m |
| Free kick | Where the foul was, two in the wall, no Pulse charge above half |
| Goal | You choose the celebration with a gesture: knee slide first, more to earn. 6 s, can be skipped |
| Handball | A foul only when a player's arm is held out wide and stops a shot or pass. In the box, a penalty. An arm at the side is never one, so it can always be understood |
| Keeper may hold the ball 8 s, and can't pick up a pass back | Kept; 4 s |

**Skills without any Pulse, always available:** run, sprint, turn, shield, first touch, short and lofted pass, through ball, wall pass, low, placed, curled and chipped shot, volley, header, step-over, roulette, nutmeg, standing and sliding tackle, block, jockey. The 283 movements we have include running, control, passes, shots, trips, slides and saves; which of these skills lack one is not yet checked. A match can be won with none of the special moves.

### What is built, 24 December

**A whole match can be played on a computer. Nothing has run on a phone yet.**

| Built | Not built |
| --- | --- |
| Seven a side with kick-off, corner, goal kick, foul, free kick, penalty, handball, offside switch, halves, half-time and extra time that ends with the next goal. A wall of light keeps the ball in at the sides, so there are no throw-ins | A trailer while the game loads |
| Team-mates, rivals and keepers who think for themselves, three strengths | Downloading the game from our own servers |
| Pro camera and your own eyes, with soft, full or no running bounce | A season of three hours: today it is six matches |
| The six bold moves, meeting each other by charge | The other eighteen |
| Hands, controller, screen tap and, on a computer, keyboard | A lesson for the first match |
| Menu, quick match, settings, controls, pause, results, saved season and saved match, opening trailer, songs, crowd and stadium sounds | |

The keeper stands on the line between ball and goal and comes out as the ball nears. It sees a shot 0.19 to 0.34 s late and works out where it will cross from the ball's own flight. It isn't told where a shot was aimed, so dip and curl fool it.

### Pitches and weather

| Club | Pitch | Weather |
| --- | --- | --- |
| Paper Moons | Grass | Clear |
| Harbour Lights | Grass | Rain |
| Iron Orchard | Neon city | Clear |
| Salt & Thunder | Neon city | Rain |
| Red Meridian | Grass | Snow |
| Night Kings | Neon city | Snow |

- **The neon city** is a dark glass floor among towers and signs. It mirrors the lights and the players, and rings of light run out from the ball.
- **Weather is for the eye and ear only.** The founder decided on 24 December that rain and snow don't change how the ball rolls. The cost: a wet pitch doesn't play wet.
- In a quick match you choose both.

### Controls

| | Keyboard | Controller |
| --- | --- | --- |
| Run, sprint | WASD, Shift | Left stick, right trigger |
| Pass, or call for it | J or Space | A |
| Long pass | L | Right shoulder |
| Shoot, held for power | K | B |
| Skill, or tackle (a slide at a sprint) | I | X |
| Pulse, then again as the bar fills | U | Y |
| Camera | V | Right stick click |
| Pause | Esc | Start |

### Telling the actions apart

| | Body | Ball | Light |
| --- | --- | --- | --- |
| Pass | Inside of the foot, short swing, quiet body | Along the grass, 13 m/s | Faint short streak |
| Through ball | Leaning back, arms wide, long high swing | High arc, back spin | Thin arc |
| Shot | Leg cocked behind, hips then knee, leaves the ground | 27 m/s, curl | Hard white streak, sparks at the foot |
| Skill | Shoulder drop, or a whole turn round the ball | Stays at the feet | None |
| Tackle | Drops, one knee deep, stays up | Pops loose | Sparks at the foot |
| Sliding tackle | On the ground, one leg through | Knocked away | Grass thrown up |
| Pulse shot | Gather, leap, full twist, struck in the air | Pushed and dipping | Aura, ring, pillar, comet: **only here** |

## Special moves

### What we learned from Inazuma Eleven

- Moves are [shots, dribbles, blocks and catches](https://allthings.how/inazuma-eleven-victory-road-hissatsu-and-every-new-special-move), and each belongs to one of [four elements in a ring](https://inazuma-eleven.fandom.com/wiki/Elements), where each beats one and loses to one. A player using a move of their own element is stronger.
- In Victory Road, [duels fill a team's Tension, and moves spend it](https://www.operationsports.com/focus-zone-scramble-inazuma-eleven-victory-road-systems-explained). A keeper's strength wears down with each save, by search summaries only.
- Its loose-ball contest is settled mostly by numbers, so [good timing can still lose](https://www.operationsports.com/focus-zone-scramble-inazuma-eleven-victory-road-systems-explained). **Ours has no dice:** the same play always gives the same result.

### Who has them

**All fourteen players have a Pulse and can do the basic boost: a faster sprint or a harder strike. Named moves belong to positions.** If everyone could do everything, positions would mean nothing and the light would never stop.

| Position | Carries | In a match |
| --- | --- | --- |
| Strikers (2) | One shot each | Only they can shoot with a named move |
| Midfielders (2) | One dribble or pass move each | Bring the ball up, feed chains |
| Defenders (2) | One tackle or block each | Take charge out of a shot before the keeper |
| Keeper (1) | Two saves | Its strength wears down with each and returns slowly |
| **You** | **Any three you have earned**, plus the two team moves | You choose your position, and can change between matches |

Rival captains carry one of their own; beat them and it is yours. **At most three players show strong light at once**, which keeps it readable and light on the phone.

### The three natures

**Tide beats Ember, Ember beats Gale, Gale beats Tide.** The winner's charge counts for a quarter more. Three, not four, so it can be remembered in a headset. Each has a shape as well as a colour, for people who don't see colours alike: Ember spits sparks, Tide flows smooth, Gale is thin and torn.

### How moves meet

Every move becomes *charge*, on the ball or on a player. When two meet, the charges push against each other and what is left decides:

| Left over | What happens |
| --- | --- |
| Shot clearly stronger | **Through:** the ball goes on, slower and dimmer by exactly what the block took |
| Within a tenth of each other | **Struggle:** ball and guard hold for up to 1.5 s, light pouring off both. Pump the trigger or push with your hand to win it |
| Guard a little stronger | **Loose:** the ball spills, and anyone can have it |
| Guard clearly stronger | **Held:** tackled, blocked or caught |

What follows from that, with no extra rules:
- **Blocks add up.** Two defenders can wear down a shot that one could not stop, then the keeper takes the rest.
- **Chains.** A team-mate strikes a charged ball: it keeps four fifths and gains theirs, up to a limit.
- **Distance costs.** A shot loses about a third of its charge in 24 m, so getting closer is worth it.
- **Performance counts.** The timing or drawing of a move is worth from a fifth less to a fifth more.
- **Dribble against tackle** is the same meeting, with the ball at your feet: the loser stumbles for a second.
- **Shot against shot:** two strikers hit one ball at once, and it bursts upwards for anyone to head.

### How the ball moves

**A special move may push the ball, never place it.** The ball is real: weight, bounce, grass, posts, and air measured in a wind tunnel ([drag](https://arxiv.org/pdf/1710.02784), [curl](https://eprints.whiterose.ac.uk/11156/1/paper_2.pdf)). A move changes its launch, its spin, its weight for a moment, or adds a steady push. So it can still hit the post or be blocked by a leg, and it can be learned and read.

Checked against two published free kicks from 18 m: 0.87 s against 0.9 s struck straight, 1.38 s against 1.4 s curled. The same kick with 64 radians a second of spin lands 2.9 m to the side of one without.

### The twenty-four

First playable: the six in bold. A move is a body movement, a light recipe and a push on the ball, all data, so new ones arrive by download.

| Move | Who | Nature | The ball or body |
| --- | --- | --- | --- |
| **Monsoon Dive** | Shot | Tide | Climbs high, then heavy topspin drops it under the bar |
| **Red Local** | Shot | Ember | Flat and the fastest: about 40 m/s, no curl |
| Kite Cutter | Shot | Gale | Pushed one way, then the other |
| Deep Well | Shot | Tide | Slow and heavy; drags the keeper towards it |
| Firecracker Row | Shot | Ember | Skips off the grass three times, each harder to read |
| Long Dusk | Shot | Gale | From far out: loses half as much charge with distance |
| Tandem Star | Shot | Yours | Two players strike together |
| Ninth Planet | Shot | Any | The last to be earned. Hangs in the air, then falls |
| **Side Street** | Dribble | Gale | One long step aside, light left where you were |
| Wet Marble | Dribble | Tide | Slides round the defender on a ring |
| Sparkler | Dribble | Ember | A spin that throws sparks and hides the ball |
| Rooftop | Dribble | Gale | Over the top, ball between the feet |
| Slingshot | Dribble | Ember | Off the energy wall and meet it |
| **Speed Breaker** | Tackle | Ember | A ridge runs through the grass and pops the ball up |
| Undertow | Tackle | Tide | The ball is drawn off their foot to yours |
| Crosswind | Tackle | Gale | A sweeping slide with a wide ring |
| **Shutter** | Block | Tide | A wall of light drops in front of the shot |
| Stone Gate | Block | Ember | Two defenders link; twice as wide |
| **Big Drum** | Save | Ember | Both fists; the ball flies back out |
| Paper Lantern | Save | Gale | The ball loses its weight and floats into the hands |
| Sea Wall | Save | Tide | A wave across the whole goal, but weaker |
| Night Watch | Save | Any | Comes far off the line to meet it |
| Constellation | Team | Yours | Lines join all seven: passes can't be cut out for 6 s |
| Full Eclipse | Team | Any | Everyone's Pulse into one strike, once a match |

**Animations.** The body movements come mostly from the set we have: 283, each marked with the moment the foot meets the ball. By my reading about eight of the 24 need their own: Monsoon Dive, Tandem Star, Ninth Planet, Wet Marble, Rooftop, Stone Gate, Night Watch and Full Eclipse. Mirrored left-foot versions are made by the code.

**What you see.** The world slows; you stay behind your player and your head is never turned for you. No cut to a film.

## Keeping it light on the phone

Budget for each eye at 60 frames a second, to be measured on the phone and not yet proven:

| Part | How | Triangles |
| --- | --- | --- |
| Players | Three versions of each: 16,800 for the nearest, 5,700 within 16 m, 1,700 beyond | about 51,000 |
| Stadium, grass, sky, crowd | The crowd is drawn by the surface it sits on: no people are modelled | about 4,000 |
| All the light | Strands in one draw (80 at most), three skins of flame for each player who shines, one ribbon mesh | about 2,100, and 7,200 for each shining player |

- **Still to do before the phone:** each player is four parts now (suit, eyes, brows, hair), drawn twice for the ink line, plus a shadow: about 126 draws. Eyes and brows must join the suit's picture, and far players lose the ink line. The crowd's cut-out edges are also slow on phones.
- **The danger is glow, not triangles.** Each layer of light is painted again over the last, twice for two eyes. So strands are thin, at most three players shine, and there is no full-screen glow, blur or live shadow.
- **When the phone gets warm**, in this order: fewer strands, the lighter player versions sooner, a lower picture resolution. The ball, its comet and the rules never change.
- **Far players think less often:** ten times a second, spread out, while the ball runs at its full 240 steps.
- **Download.** All 283 movements are 0.29 MB. Bodies, suits, hair and light pictures are about 18 MB as source files, before phone compression. Target: under 40 MB to start playing, with music the largest part, then about 5 MB for each new planet. In the app itself: only code.

**Shortcuts and their downsides.** Clothes are cut from the body, so they bend with it and don't flutter. Crowds are flat pictures: fine from the pitch, wrong up close. All players share one build and face for now. No live shadows, only a soft dark spot. Far light is dimmer than near light.

## The look

**First look, 24 December: rejected by the founder** ("the look is very poor", energy and aura poor, characters poor, movement robotic). Beside the show it was a bright, evenly lit room with thin threads, plain kits and one hairstyle. The run was half a stride repeated without its mirror, joined by straight lines.

**Second look, same day**, filmed in Unity: [both pitches and the weather](../../reports/screens/gfc/look-2.jpg), [the game as it plays](../../reports/screens/gfc/match.jpg). The founder saw an early play-through and said it looked really bad: players were folded over and far away. The body springs had burst at a low frame rate. They now hold at any rate, the camera is closer and lower, and your own head no longer shows through your eyes.

- **Characters:** fitted suits painted on the body in metres, with lines that light up; five sculpted hairstyles; sharper faces; ink lines.
- **Movement** (`FootballMotion`): a whole running cycle, lean from real speed, braking and turning, hips against shoulders, a chest and arms that arrive late, feet that stay where they land, eyes on the ball. Jumps rise and fall as gravity says.
- **Hair** (`FootballHair`): stiff at the root, loose at the tip. It lags, falls and streams. Two points for each player, bent in the shader. Locks don't touch each other or the shoulders.
- **Energy:** the body's own shape swollen into flame, white threads, silk through the grass, and light thrown on players, grass and crowd.
- **Arena:** nearly dark, rings of white light, a running screen, 30 rows of people standing.

**The camera is closer than EA's.** Its measured distances make players tiny in a headset, so ours stays about 4 to 7 m behind you. The cost: you see less of the pitch.

**Both cameras face from your player to the ball** (founder, 24 December, after playing). With the ball at your own feet that line swings with every touch, so the camera then faces the goal you attack. Up on the stick is always away from the camera. This replaces the camera that always faced the goal, and the right stick's turns in Eyes. The cost: the view turns without your head turning, which can make people ill, more so in Eyes. Turns are eased, capped at 120° a second, and darken the edges. Comfort on a phone is still to be judged (FD-004).

**The founder's verdict after playing: "ok in first cut but needs work, will do later."**

**The menus, 24 December.** The first ones were rejected ("the menus suck"): grey pills on a dark sheet with the match showing through. [The new ones](../../reports/screens/gfc/menus.jpg) put both teams on the ground of the next match, in its weather, your player on your left and theirs on your right. Seven club badges, a logo, picture tiles for the grounds, a results row for the season, and a score page with bars. One amber button on each page is the way on. All drawn by [make_menu.py](../../tools/art/gfc/make_menu.py). Every club still wears the same kit, so only the badge and the light tell rivals apart.

**Still worse than the references:** all share one build and face; faces don't move; cloth doesn't flutter; the crowd is flat pictures. Unmeasured on a phone.

## What it can be made from

| Need | Source | Licence | Size |
| --- | --- | --- | --- |
| About 280 football movements: dribbles, passes, shots, dives, slides, headers, celebrations, each with the moment the ball is touched | [Google Research Football](https://github.com/google-research/football), from Gameplay Football | Public domain (Unlicense), read | about 1.3 MB |
| Two bodies and five hairstyles, about 13,000 triangles each | [Quaternius Universal Base Characters, Standard](https://quaternius.itch.io/universal-base-characters) | CC0, as its page says | 122 MB zip |

Both downloaded 24 Dec 2026, licences read in the files. The bodies come without clothes: kits, boots, more hair and faces are ours to make. Fourteen players in two eyes are too heavy at full detail, so far ones need lighter versions.

### Smoother bodies: what is free, 25 December

Founder: "everything is great but the characters, that is where we have to fix (search online free body animations to smoothen it)." **Noted, not built, nothing downloaded.**

| What | Good for | Licence | Can we use it? |
|---|---|---|---|
| [100STYLE](https://www.ianxmason.com/100style/) | over 4 million frames of one actor walking, running, sidestepping, going backwards, turning and idling in 100 styles | Creative Commons Attribution 4.0, read on its page | **Yes, with a credit.** First choice for running. [A version already on a character](https://github.com/orangeduck/100style-retarget) exists; its own licence is not checked |
| [Motion Matching for Unity](https://github.com/JLPM22/MotionMatching) | picks the next best moment of real movement many times a second, smooths the joins and locks feet to the ground | MIT, read on its page | **Yes.** Made for Unity 6. The author calls it work in progress; its cost for 14 players on a phone is unknown |
| [Mixamo](https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html) | celebrations, falls, tackles | free in commercial games, read on its page | **In the app, probably; in our public repository, no.** Forum answers say the raw files may not be shared, so they would stay on this computer. Needs an Adobe account |
| CMU motion capture | many everyday and sports moves | summaries say it may be used in products but not resold | Its site didn't answer, so not confirmed |
| [Bandai Namco](https://github.com/BandaiNamcoResearchInc/Bandai-Namco-Research-Motiondataset) | walking styles | non-commercial | **No** |

**What makes ours robotic, and the plan:** we have 283 short football clips and join them by fading, so weight vanishes at each join. Keep those clips for touches, shots and tackles. Take running, stopping and turning from 100STYLE, let the matcher choose, and keep our lean, hair and planted feet on top. Then test: feet slide under 2 cm a step, and no joint jumps at a join. **100STYLE has no football in it,** so the change from running to kicking is where the work is. If the matcher is too dear on the phone, only you and the nearest three players use it.

**Not checked:** comfort, hand controls for football, frame rate, any of the videos from start to end, other VR football games by hand.
