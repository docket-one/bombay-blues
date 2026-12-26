# Hunter Inbound's opening trailer, shot by shot, for make_trailer.py: 30 pictures a second.
#   film: folder/take, first and last picture, and what is laid over it (sound, seconds from the cut, how loud)
#   words: big, small, pictures; black: pictures
SONG = ("epic-undercover.ogg", 8.0, .62)   # quiet for ten seconds, then it rises
MONSTERS = ("Grinner", "Tinker", "Crusher", "Hook", "Climber", "Whisper", "Bellows")
SHOTS = [
    ("words", "THE REGAL", "Bombay. Last show, half past nine.", 66, {"sounds": [("bell", .5, .35)]}),
    ("film", "regal/gather1", 28, 110, {"up": 12}),
    ("words", "ONE OF YOU", "is about to change.", 54, {"sounds": [("warn", .5, .45)]}),
    ("film", "lodge/turn1", 6, 92, {"sounds": [("turn", .9, .75), ("roar", 1.9, .8)]}),
    ("words", "RUN", "", 26, {"sounds": [("slam", 0, .5)]}),
    ("film", "regal/chase1", 0, 70),
    ("film", "lodge/leap1", 6, 48),
    ("film", "lodge/chase1", 26, 72),
    ("film", "regal/stare2", 0, 40, {"sounds": [("break", .7, .8)]}),
    ("film", "lodge/grab1", 0, 26),
    ("film", "regal/glass1", 12, 66, {"sounds": [("bellow", 0, .9)]}),
    ("words", "HIDE", "", 30),
    ("film", "regal/fear1", 18, 64, {"sounds": [("sob", .1, .7), ("growl", 1.0, .5)]}),
    ("film", "lodge/chase2", 30, 80, {"sounds": [("rope", .1, .5), ("growl", .7, .7)]}),
    ("words", "SEVEN MONSTERS", "Take turns being one.", 48, {"sounds": [("slam", 0, .5)]}),
] + [("film", f"cast/{k}", 9, 25, {"sounds": [(s, 0, .5)]}) for k, s in zip(MONSTERS, ("roar", "saw", "slam", "rope", "click", "whimper", "shout"))] + [
    ("words", "EIGHT NIGHTS", "Find the reels. Start the show. Get out.", 54, {"sounds": [("warn", 0, .4)]}),
    ("film", "night/leap4", 20, 62),
    ("film", "night/stare1", 10, 50, {"sounds": [("door", 0, .6)]}),
    ("film", "cast/Usher", 8, 26, {"sounds": [("stone", 0, .8)]}),
    ("film", "cast/Screamer", 8, 26, {"sounds": [("shriek", 0, .7)]}),
    ("film", "cast/Chhota", 6, 26, {"sounds": [("chatter", 0, .7)]}),
    ("film", "night/grab4", 0, 12, {"sounds": [("roar", 0, .9)]}),
    ("words", "HUNTER INBOUND", "Use your hands. Don't look back.", 100, {"sounds": [("boom", 0, .8), ("heart", 1.2, .6), ("heart", 2.1, .6)]}),
]
