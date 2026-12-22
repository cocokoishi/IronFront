"""Synthesize IronFront's original looping score and three short interface sounds.

Run from the repository root with NumPy, SciPy and ffmpeg. No sample library,
recording or network service is used. All note offsets are in quarter notes.
"""
import math
from pathlib import Path
import subprocess
import numpy as np
from scipy.signal import butter, sosfilt
from scipy.io.wavfile import write

ROOT=Path("Assets/Audio")
ROOT.mkdir(exist_ok=True)
rng=np.random.default_rng(1945)
SR=32000
bpm=72
beat=60/bpm
# Sixteen bars in D minor, repeated with a quieter counter-melody.
progression=[(38,45,53,57),(36,43,52,57),(34,41,50,57),(33,40,49,55),
             (38,45,53,60),(41,48,57,64),(36,43,55,62),(33,40,49,57),
             (34,41,53,57),(31,38,50,58),(38,45,53,57),(36,43,52,55),
             (34,41,50,53),(33,40,49,55),(38,45,53,57),(33,40,50,57)]
theme=[(0,2,69),(2.5,.5,65),(3,1,64),(4,2,62),(7,1,60),
       (8,2,62),(10,1,65),(11,1,64),(12,3,61),
       (16,1,57),(17,1,62),(18,2,65),(20,3,69),(23,1,67),
       (24,2,64),(26,2,62),(28,2,61),(30,1,57),
       (32,2,58),(34,1,65),(35,2,67),(37,3,65),(40,3,62),(43,1,60),
       (44,2,64),(46,1,67),(48,3,65),(51,1,62),(52,3,61),(56,5,62)]
samples=round(128*beat*SR)
track=np.zeros((samples,2),dtype=np.float32)

def add(start,clip,pan=0):
    offset=int(start*beat*SR)%samples
    stereo=clip[:,None]*np.array([math.sqrt(.5-pan*.5),math.sqrt(.5+pan*.5)],dtype=np.float32)
    first=min(len(stereo),samples-offset)
    track[offset:offset+first]+=stereo[:first]
    if len(stereo)>first:track[:len(stereo)-first]+=stereo[first:]

def note(tick,midi,duration,style,gain,pan):
    hz=440*2**((midi-69)/12)
    t=np.arange(int((duration*beat+1.75)*SR),dtype=np.float32)/SR
    tail=np.maximum(0,t-duration*beat)
    if style=='piano':
        signal=sum(np.sin(t*math.tau*hz*p+.1*p)*k*np.exp(-t*decay)
                   for p,k,decay in [(1,1,.75),(2.01,.36,1.4),(3.005,.17,2.1),(5.01,.08,5)])
        amp=(1-np.exp(-t*190))*np.exp(-tail*3)
    elif style=='bass':
        signal=np.sin(t*math.tau*hz)+.3*np.sin(t*math.tau*hz*2.004)
        amp=(1-np.exp(-t*9))*np.exp(-t*.37-tail*4)
    else:
        signal=np.zeros(len(t),np.float32)
        for offset in [-.0025,0,.0028]:
            phase=math.tau*hz*(1+offset)*t+float(rng.random()*6)+.13*np.sin(math.tau*4.72*t)
            for p,k in ((1,.62),(2,.25),(3,.17),(4,.06),(5,.045)):
                signal+=np.sin(phase*p)*k*.56
        amp=(1-np.exp(-3*t))*np.maximum(0,1-.21*t/(duration*beat))*np.exp(-tail*2.75)
    add(tick,signal*amp*gain,pan)

for bar in range(32):
    start=4*bar; chord=progression[bar%16]
    for i,pitch in enumerate(chord):
        note(start,pitch,3.88,'strings',(.19,.16,.12,.105)[i],(-.3,.38,-.65,.53)[i])
    note(start,chord[0]-12,3.8,'bass',.21,0)
    if 5<=bar<28:
        for beat_i in (0,2,2.75):
            note(start+beat_i,chord[0]+(12 if beat_i>2 else 0),.37,'bass',.17 if beat_i==0 else .105,-.08)
    if 16<=bar<28:
        for j in range(8):
            key=chord[(0,1,2,3,2,1,2,1)[j]]+12
            note(start+j*.5,key,.55,'piano',.057,-.35)
    if 20<=bar<28:
        t=np.arange(int(SR*.54))/SR
        noise=sosfilt(butter(2,(400,3100),btype='bandpass',fs=SR,output='sos'),rng.normal(size=len(t)))
        add(start+3,(noise*.041+np.sin(2*math.pi*(147*t-40*t*t))*.048)*np.exp(-t*15),.2)
    if bar in (0,4,8,12,16,20,24,28):
        t=np.arange(int(SR*2.5))/SR
        add(start,.2*np.sin(math.tau*(46*t+1.7*(1-np.exp(-t*9))))*np.exp(-2.65*t),-.05)
for i,d,p in theme:
    note(i,p,d,'piano',.22,.18)
    note(i+64,p-12,d,'strings',.232,.26)
    if i in (0,8,16,32,40,48,56):note(i+64,p,d,'piano',.125,.08)
dry=track.copy()
for delay,gain in [(.23,.10),(.37,.081),(.48,.055),(.77,.045),(1.01,.04),(1.31,.03)]:
    track+=np.roll(dry[:,::-1],int(delay*SR),axis=0)*gain
track=np.tanh(track*.77)
track*=.88/np.max(np.abs(track))
subprocess.run(['ffmpeg','-loglevel','error','-y','-f','f32le','-ar',str(SR),'-ac','2','-i','pipe:0','-c:a','libvorbis','-q:a','4',str(ROOT/'NightPlatform.ogg')],input=track.astype('<f4').tobytes(),check=True)
for cue,size in [('click',.105),('tick',.088),('wire',.56)]:
    t=np.arange(round(SR*size))/SR
    if cue=='wire':
        audio=sum(.38*np.sin(math.tau*f*t)*np.exp(-15*np.maximum(0,t-o))*(t>o) for f,o in [(698,0),(932,.12),(698,.28)])
    else:
        f=470 if cue=='tick' else 256
        audio=(rng.normal(size=len(t))*.23+np.sin(math.tau*f*t)*.45+np.sin(math.tau*f*1.75*t)*.25)*np.exp(-t*75)
        audio+=np.roll(audio,int(SR*.019))*.31
    write(ROOT/(cue+'.wav'),SR,(np.clip(audio,-1,1)*30000).astype(np.int16))

