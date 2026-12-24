# GFC: Galactic Football Center

Research record for game 09. Checked 24 December 2026. Working title. **Single player.** Founder's brief: FIFA's player view, Galactik Football, and Inazuma Eleven's special moves.

## What we studied

| Reference | What it is | Checked how |
| --- | --- | --- |
| EA FC, Pro camera | Career as one player, camera behind them | Founder's two videos ([settings](https://www.youtube.com/watch?v=2BlVPpSsic8), [match](https://www.youtube.com/watch?v=Nf8E3eemhpE)) sampled as frames; founder's three pictures measured |
| [POV Vision mod](https://www.youtube.com/watch?v=PZ04_hkSlOw) (founder's link) | The same game through the player's own eyes | Sampled every 0.4 to 4 s |
| Inazuma Eleven: Victory Road | Football where named special moves decide duels | [A competitive match](https://www.youtube.com/watch?v=YB_di2YaSuQ) sampled; reviews below |
| Galactik Football | Animated series: teams with a power called Flux; Netherball, played in a sphere | [Wikipedia](https://en.wikipedia.org/wiki/Galactik_Football), [fan wiki](https://galactikfootball.fandom.com/wiki/Netherball). No episode watched |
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
- **What changes in a headset.** The lenses fix the width of view, so it can't widen to 104° in a sprint: the edges are there when you turn your head instead. Speed is shown by closeness, streaks at the edges and sound. The camera never turns or tilts your head for you; it slides, with a soft vignette while it moves in.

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

## What it can be made from

| Need | Source | Licence | Size |
| --- | --- | --- | --- |
| About 280 football movements: dribbles, passes, shots, dives, slides, headers, celebrations, each with the moment the ball is touched | [Google Research Football](https://github.com/google-research/football), from Gameplay Football | Public domain (Unlicense), read | about 1.3 MB |
| Two bodies and five hairstyles, about 13,000 triangles each | [Quaternius Universal Base Characters, Standard](https://quaternius.itch.io/universal-base-characters) | CC0, as its page says | 122 MB zip |

Neither is downloaded yet. The bodies come without clothes: kits, boots, more hair and faces are ours to make. Fourteen players in two eyes are too heavy at full detail, so far ones need lighter versions.

**Not checked:** comfort, hand controls for football, frame rate, any of the videos from start to end, other VR football games by hand.
