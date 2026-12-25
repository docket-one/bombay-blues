"""Marine Drive / original Bombay Blues title music. Run with numpy, scipy and ffmpeg."""
from pathlib import Path
import subprocess
import numpy as np
from scipy.signal import butter, sosfilt

sr = 48000
length = 96 * sr
rng = np.random.default_rng(32071)
music, drums, echo = [np.zeros((length, 2), np.float32) for _ in range(3)]
tau = 2*np.pi


def time(seconds):
    return np.arange(round(seconds*sr))/sr


def put(bus, beat, signal, pan=0):
    at = round(beat*sr/2) % length
    n = min(len(signal), length-at)
    for c, gain in enumerate([1-pan, 1+pan]):
        bus[at:at+n, c] += signal[:n]*np.sqrt(gain)
        if n < len(signal):
            bus[:len(signal)-n, c] += signal[n:]*np.sqrt(gain)


def noise(t, freq, kind):
    return sosfilt(butter(2, freq, kind, fs=sr, output='sos'), rng.normal(size=len(t)))


def hz(key):
    return 440*2**((key-69)/12)


def tone(beat, key, dur, gain, pan, style):
    t = time(dur)
    f = hz(key)
    phase = tau*f*t
    release = np.clip((dur-t)/(.27 if style == 'pad' else .026), 0, 1)
    if style == 'pad':
        wave = sum(np.sin(phase*d*k)/k**1.6 for d in [.997, 1.003] for k in range(1, 6))
        env = (1-np.exp(-t*5))*np.exp(-t*.7)
    elif style == 'bass':
        wave = np.sin(phase)+.46*np.sin(phase*2)+.23*np.sin(phase*3)+.11*np.sin(phase*5)
        env = (1-np.exp(-t*140))*np.exp(-t*2)
    else:
        # Metallic pluck with a soft pitch scoop and a second resonant string.
        p = phase + 1.45*np.exp(-t*35) + .09*np.sin(tau*5*t)
        wave = np.sin(p+1.7*np.sin(2*p)*np.exp(-t*17))+.35*np.sin(2.007*p)+.15*np.sin(3*p)
        env = (1-np.exp(-t*310))*np.exp(-t*4.6)
    put(echo if style == 'lead' else music, beat, gain*wave*env*release, pan)


# F# minor, Dmaj9, Aadd9, E suspended, with a contrasting final cadence.
changes = [(30,[54,57,61,68]),(26,[50,57,61,64]),(33,[52,57,59,64]),(28,[52,56,59,66])]
hook = [(0,73),(.75,76),(1.5,80),(2.5,78),(3.25,76),
        (4,73),(5,69),(5.75,71),(6.5,73),(7.5,68),
        (8,69),(8.75,73),(9.5,76),(10.5,83),(11,81),
        (12,80),(13.5,76),(14,71),(15,68)]
for bar in range(48):
    b = bar*4
    root, chord = changes[bar%4]
    drop = 8 <= bar < 24 or 32 <= bar < 44
    thin = 24 <= bar < 28 or bar >= 46
    for i, note in enumerate(chord):
        tone(b, note, 2.4, .042, [-.57,.4,-.22,.54][i], 'pad')
    for i in range(8):
        if thin and i%2 or bar%8 == 7 and i > 5:
            continue
        note = chord[[0,2,1,3,2,1,3,2][i]] + (12 if drop else 0)
        tone(b+i*.5, note, .46, .058 if i%2 else .08, (-1)**i*.47, 'lead')
    if bar%4 == 0:
        for when, note in hook:
            if bar in (4,16,28,44) and when > 8:
                continue
            if bar == 24:
                if when%2: continue
                note -= 12
            tone(b+when, note, 1.1, .183, .06, 'lead')
            if drop:
                tone(b+when, note-12, .68, .102, -.13, 'lead')
    for i in range(4):
        beat = b+i
        if not thin:
            tone(beat+.33, root, .32, .32, 0, 'bass')
            if drop:
                tone(beat+.75, root+(12 if i%2 else 0), .122, .18, 0, 'bass')
        if (thin or bar < 4) and i != 0 or bar in (7,31,47) and i >= 2:
            continue
        t = time(.43)
        kick = np.sin(tau*(49*t+3.1*(1-np.exp(-t*46))))*np.exp(-t*11)
        put(drums, beat, .67*kick+.085*noise(t,3700,'highpass')*np.exp(-t*440))
        if i%2 and bar >= 4:
            t = time(.32)
            clap = noise(t,[1050,8200],'bandpass')
            env = sum(np.where(t>gap,np.exp(-np.maximum(0,t-gap)*rate),0)
                      for gap,rate in [(0,150),(.011,145),(.022,25)])
            put(drums, beat+.006, .195*clap*env, -.08)
        t = time(.18)
        put(drums, beat+.5, noise(t,8200,'highpass')*.078*np.exp(-t*28), .31)
        if drop:
            put(drums, beat+.76, noise(t,7600,'highpass')*.048*np.exp(-t*85), -.45)
    if not thin:
        for j,offset in enumerate([.75,1.25,2.75,3.5,3.76] if drop else [1.25,3.5]):
            t = time(.28)
            p = tau*((185 if j%2 else 277)*t+.38*(1-np.exp(-t*56)))
            put(drums,b+offset,.105*(np.sin(p)+.43*np.sin(2.12*p))*np.exp(-t*18),(-1)**j*.37)
    if bar in (7,23,31,43,47):
        t = time(2)
        put(drums,b,noise(t,[2100,9800],'bandpass')*.079*(t/2)**3*np.minimum(1,(2-t)*50))
        for i in range(8):
            t = time(.12)
            put(drums,b+2+i*.25,noise(t,[550,4200],'bandpass')*(i+1)*.018*np.exp(-t*42))
    if bar in (0,8,24,32,44):
        t = time(2.7)
        put(drums,b,noise(t,5500,'highpass')*.099*np.exp(-t*2.6),-.24)

music += echo
for i in range(1,5):
    music += .39**i*np.roll(echo[:, ::-1] if i%2 else echo, i*18000, axis=0)
for delay, level in [(1831,.12),(2843,.085),(5101,.07),(7651,.048)]:
    music += level*np.roll(music[:, ::-1],delay,axis=0)
pulse = np.arange(sr//2)/sr
music.reshape(-1,len(pulse),2)[:] *= (1-.57*np.exp(-pulse*14))[None,:,None]
mix = np.tanh(1.18*(drums+music))
mix *= .86/np.max(np.abs(mix))
path = Path(__file__).resolve().parents[2]/'unity/Assets/_Project/Audio/Resources/BBSounds/marine-drive.ogg'
subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(sr),'-ac','2','-i','pipe:0',
                '-c:a','libvorbis','-q:a','5','-metadata','title=Marine Drive','-metadata',
                'artist=Bombay Blues',str(path)],input=mix.astype('<f4').tobytes(),check=True)
