"""The NCS songs we would like, where each would play, and a tidy home for them on this PC.

    python tools/music/ncs_songs.py          make the page and open it: press each song's button, download it on NCS's own site
    python tools/music/ncs_songs.py file     copy the downloaded songs out of Downloads into design/music/ncs/ and say what is missing

NCS asks automatic tools not to use its download links, so a person presses the buttons. The songs stay out of the app and out
of git until NCS has said yes: a game may need a licence (https://ncs.io/licensing).
"""
import html, json, os, re, shutil, sys, webbrowser
from pathlib import Path

HOME = Path(__file__).resolve().parents[2] / "design/music/ncs"
SONGS = {
    "Home": ["savannah|Savannah|Diviners, Philly K|3:29", "link|Link|Jim Yosef|3:44", "skyline|Skyline|Electro-Light, Kovan|3:50", "morningdrift|Morning Drift|Rameses B|3:55", "memory|Memory|Elektronomia, RUD|4:15"],
    "Dome and Cinema": ["imaginaryfriends|Imaginary Friends|Laszlo|6:21", "limitless|Limitless|Elektronomia|4:05", "shine|Shine|Spektrem|5:16"],
    "Night Circuit": ["cyberpunk|Cyberpunk|Max Brhon|3:35", "cybernetic|Cybernetic|Rameses B|4:04", "thefuture|The Future|Max Brhon|3:36", "hardwired|Hardwired|Rameses B|5:02", "mh_sunrise|Sunrise|More Plastic, Halvorsen|4:16", "overheat|Overheat|Cartoon, Siimi, Karl Killing, Blooom|3:07", "begone|Be Gone|Rival, CRVN, Sub Urban|3:54"],
    "Drone Racer": ["ufo|UFO|Rameses B|2:35", "rift|Rift|Rob Gasser, Miss Lina|3:27", "happy|Happy|Rob Gasser|2:47", "nekozilla|Nekozilla|Different Heaven|2:46", "shivers|Shivers|Netrum, Halvorsen|3:19", "allinmyhead|All In My Head|Rameses B, Southby|3:04"],
    "GFC": ["ht|Heroes Tonight|Janji, Johnning|3:28", "invincible|Invincible|DEAF KEV|4:40", "superhero|Superhero|Unknown Brain, Chris Linton|2:59", "royalty|Royalty|Egzod, Maestro Chives, Neoni|3:44", "arrow|Arrow|Jim Yosef|4:19", "cetus|Cetus|Lensko|4:49"],
    "Hunter Inbound": ["enslaved|Enslaved|M.I.M.E, Barren Gates|4:03", "devil|Devil|Barren Gates|2:56", "visionid|Vision|Lost Sky|3:54", "dreams|Dreams|Lost Sky|3:35", "warzone|War Zone|Unknown Brain, M.I.M.E|3:03"],
    "Orbital and calm apps": ["asteroidii|Asteroid II|Rameses B|3:57", "eternal|Eternal|Marin Hoxha, CRVN|3:51", "iwantu|i want u|Rameses B|3:19", "needyou|Need You|Lost Sky|4:38"],
}
rows = [(use, *s.split("|")) for use, songs in SONGS.items() for s in songs]
plain = lambda s: re.sub(r"[^a-z0-9]+", " ", s.lower()).strip()


def match(title, artist, files):
    first, other = plain(artist.split(",")[0]), {"pt", "part", "remix", "vip", "nightcore", "sped", "slowed", "instrumental"}
    good = [f for f in files if f" {plain(title)} " in f" {plain(f.stem)} " and first in plain(f.stem) and not other & (set(plain(f.stem).split()) - set(plain(title).split()))]
    return min(good, key=lambda f: len(f.stem), default=None)


def page():
    HOME.mkdir(parents=True, exist_ok=True)
    parts = []
    for use, songs in SONGS.items():
        parts.append(f"<h2>{html.escape(use)}</h2><ul>")
        for s in songs:
            slug, title, artist, length = s.split("|")
            parts.append(f'<li data-s="{slug}"><div><b>{html.escape(title)}</b><span>{html.escape(artist)} · {length}</span></div><a href="https://ncs.io/{slug}" target="_blank" rel="noopener">Open on NCS</a></li>')
        parts.append("</ul>")
    (HOME / "songs.html").write_text("""<!doctype html><html lang=en><meta charset=utf-8><meta name=viewport content="width=device-width"><title>Songs from NCS</title><style>
body{margin:0;background:#0F1A2E;color:#F4EFE4;font:16px/1.5 system-ui}main{max-width:760px;margin:auto;padding:56px 24px 96px}h1{font:600 38px/1.15 Georgia,serif;margin:0 0 12px}p{max-width:62ch;color:#C9CBD3;margin:0 0 8px}h2{font:600 20px Georgia,serif;margin:36px 0 8px}
ul{list-style:none;margin:0;padding:0}li{display:flex;gap:16px;align-items:center;justify-content:space-between;padding:12px 0;border-top:1px solid #ffffff1c}b{display:block;font-weight:600}span{color:#A9AFBF;font-size:14px}a{flex:none;color:#0F1A2E;background:#F4A02C;border-radius:12px;padding:10px 16px;text-decoration:none;font-weight:600}a:focus-visible{outline:3px solid #fff}
li.seen a{background:#ffffff1c;color:#F4EFE4}#n{position:sticky;top:0;background:#0F1A2E;padding:12px 0;font-weight:600;color:#F4A02C}</style><main><h1>Songs from NCS</h1>
<p>Press a button, then press Download on NCS's page. Leave the files in your Downloads folder; they get filed from there.</p><p>They stay on this PC. They go into a game only after NCS has said yes.</p><div id=n></div>""" + "".join(parts) + """</main><script>
const k='ncs',s=new Set(JSON.parse(localStorage[k]||'[]')),L=[...document.querySelectorAll('li')],show=()=>{L.forEach(l=>l.classList.toggle('seen',s.has(l.dataset.s)));n.textContent=s.size+' of '+L.length+' opened'};
L.forEach(l=>l.querySelector('a').onclick=()=>{s.add(l.dataset.s);localStorage[k]=JSON.stringify([...s]);show()});show()</script>""", "utf-8")
    webbrowser.open((HOME / "songs.html").as_uri())
    print(len(rows), "songs on", HOME / "songs.html")


def file(downloads=None):
    here = Path(downloads or Path(os.path.expanduser("~")) / "Downloads")
    files = [f for f in here.iterdir() if f.suffix.lower() in (".mp3", ".wav", ".m4a", ".flac")]
    HOME.mkdir(parents=True, exist_ok=True)
    kept, missing = [], []
    for use, slug, title, artist, length in rows:
        done = next((f for f in HOME.glob(slug + ".*")), None)
        found = None if done else match(title, artist, files)
        if found:
            done = HOME / (slug + found.suffix.lower())
            shutil.copy2(found, done)        # a copy: yours in Downloads is left alone
        if done:
            kept.append({"file": done.name, "title": title, "artist": artist, "for": use, "page": f"https://ncs.io/{slug}", "approved": False, "credit": f"Song: {artist} - {title} [NCS Release]. Music provided by NoCopyrightSounds. https://ncs.io/{slug}"})
        else:
            missing.append(f"{title} ({artist})")
    (HOME / "credits.json").write_text(json.dumps(kept, indent=1, ensure_ascii=False), "utf-8")
    print(f"{len(kept)} of {len(rows)} filed.", *(["Still to download:"] + missing if missing else []), sep="\n  ")


if __name__ == "__main__":
    file(*sys.argv[2:]) if sys.argv[1:2] == ["file"] else page()
