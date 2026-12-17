from pathlib import Path
from subprocess import run
from tempfile import TemporaryDirectory
base=Path(__file__).resolve().parents[2]
mono=Path("C:/Program Files/Unity/Hub/Editor/6000.6.8f1/Editor/Data/MonoBleedingEdge")
models=[next((base/"unity/Assets").rglob(name+".cs")) for name in ("DroneSoloRace","MuseumTour","DioramaBoard","LanternShift","ScenicQuietState","RooftopTagRound","RhythmRound","ClubGames")]
with TemporaryDirectory() as tmp:
    for test in sorted((base/"unity/Tools").rglob("*.cs"))+[base/"tests/drone-solo/Program.cs"]:
        if "Main(" not in test.read_text(encoding="utf-8-sig"):
            continue
        print(test.relative_to(base),flush=True)
        target=Path(tmp)/"test.exe"
        run([mono/"bin/mono.exe",mono/"lib/mono/4.5/csc.exe","-nologo","-out:"+str(target),*models,test],check=True)
        run([mono/"bin/mono.exe",target],check=True)
