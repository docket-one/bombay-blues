"""Local Cinema endurance fixture. One continuous timeline with visible frame numbers and sync pulses."""
import argparse
from array import array
import json
import shutil
import subprocess
from pathlib import Path


def check_cues(output, seconds):
    """Decode a flash and a pulse near the beginning, midpoint and end."""
    for t in sorted({0, seconds//2, seconds-1}):
        command = ["ffmpeg","-nostdin","-v","error","-ss",str(t),"-i",str(output)]
        # Horizontal stripe is bright for one frame, then dark for 23.
        stripe = subprocess.check_output(command + ["-an","-frames:v","2","-vf",
            "crop=64:4:960:720,format=gray","-f","rawvideo","-"])
        sound = array("h",subprocess.check_output(command + ["-vn","-af","atrim=end_sample=4096",
            "-ar","48000","-ac","2","-f","s16le","-"]))
        if (len(stripe)!=512 or sum(stripe[:256])-sum(stripe[256:])<256*60
                or len(sound)!=8192 or any(max(map(abs,sound[c:3200:2]))<500
                or max(map(abs,sound[4800+c::2]))>150 for c in (0,1))):
            raise RuntimeError(f"Missing or misaligned cue near second {t}")
        print(f"Verified flash and stereo pulse at {t}s")


def make(output, seconds, font):
    if output.exists():
        raise FileExistsError(output)
    if not font.is_file():
        raise FileNotFoundError(font)
    fps=24
    path=font.resolve().as_posix().replace(":", r"\:")
    def text(label, size, y, color):
        return (f"drawtext=fontfile='{path}':text='{label}':fontsize={size}:"
                f"x=(w-tw)/2:y={y}:fontcolor={color}")
    filters=[
        "drawbox=x=240:y=720:w=1440:h=4:color=0x426488:t=fill",
        "drawbox=x=240:y=720:w=1440:h=4:color=0x94ffdc:t=fill:enable='eq(mod(n,24),0)'",
        text("B O M B A Y   B L U E S     /     C I N E M A",42,225,"0x9cc5ef"),
        text(r"%{pts\:hms}",130,390,"white"),
        text(r"FRAME  %{n}    /    24 FPS",38,610,"0x92f7db"),
        text("SYNC",46,810,"0x92f7db")+":enable='eq(mod(n,24),0)'",
        "drawbox=x=230:y=707:w=22:h=30:color=0x92f7db:t=fill",
        "drawbox=x=1670:y=707:w=22:h=30:color=0x92f7db:t=fill",
        f"drawtext=fontfile='{path}':text='|':fontsize=65:fontcolor=white:y=686:x=225+1440*mod(n\\,24)/23",
    ]
    # 48 kHz gives exactly 2000 audio samples per video frame. A quiet tick
    # begins at each second, coincident with SYNC and the moving mark's reset.
    audio="aevalsrc=0.08*sin(2*PI*880*t)*lt(mod(t\\,1)\\,0.035):s=48000"
    codec = ["libx264","-preset","ultrafast","-crf","19","-threads","8"]
    subprocess.run(["ffmpeg","-nostdin","-hide_banner","-loglevel","error","-n",
        "-f","lavfi","-i",f"color=c=0x07172b:s=1920x1080:r={fps}",
        "-f","lavfi","-i",audio,"-t",str(seconds),"-vf",",".join(filters),
        "-c:v",*codec,"-g","48",
        "-pix_fmt","yuv420p","-c:a","aac","-b:a","96k","-ac","2",
        "-movflags","+faststart",str(output)],check=True)
    streams=json.loads(subprocess.check_output(["ffprobe","-v","error","-show_entries",
        "stream=codec_name,width,height,nb_frames,duration","-of","json",str(output)]))["streams"]
    if (len(streams)!=2 or streams[0]["codec_name"]!="h264" or streams[1]["codec_name"]!="aac"
            or (streams[0]["width"],streams[0]["height"]) != (1920,1080)
            or int(streams[0]["nb_frames"])!=seconds*fps
            or any(abs(float(s["duration"])-seconds)>.03 for s in streams)):
        raise RuntimeError(streams)
    print(streams)
    check_cues(output, seconds)


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output",type=Path)
    parser.add_argument("--seconds",type=int,default=10800)
    parser.add_argument("--font",type=Path,default=Path("C:/Windows/Fonts/consola.ttf"))
    args=parser.parse_args()
    if not 1<=args.seconds<=10800 or args.output.suffix.lower()!=".mp4":
        parser.error("Use an MP4 path and a duration between 1 and 10800 seconds")
    if shutil.disk_usage(args.output.parent).free < args.seconds*500000:
        parser.error("Insufficient working space")
    make(args.output,args.seconds,args.font)
