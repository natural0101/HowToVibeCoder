"""Original 120 BPM office outage cue and mono rack fan. Python 3 + NumPy.
Run from the repo root. Only the two named WAV masters are written.
"""
from pathlib import Path
import wave
import numpy as np

RATE = 32000
TWO_PI = 2 * np.pi

def render(path, data, rms):
    # Saturate transients gently; stay below -2 dBFS even before the game fader.
    data -= data.mean(axis=0)
    data = .78 * np.tanh(data * rms / (.78 * np.sqrt(np.mean(data ** 2))))
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), 'wb') as out:
        out.setparams((data.shape[1], 2, RATE, 0, 'NONE', 'not compressed'))
        out.writeframes(np.rint(32767 * data).astype('<i2').tobytes())

def score():
    # Eight bars. Server relay in 3+3+2, a G pedal and the flat second as the fault.
    mix = np.zeros((16 * RATE, 2))
    rng = np.random.default_rng(126417)
    def stamp(start, sound, pan=0):
        at = (round(start * RATE) + np.arange(len(sound))) % len(mix)
        mix[at] += sound[:,None] * np.sqrt([1 - pan, 1 + pan])
    def note(midi, tick, hold, gain, pan=0, metal=False):
        t = np.arange(round(RATE * hold)) / RATE
        phase = TWO_PI * 440 * 2 ** ((midi - 69) / 12) * t
        if metal:
            raw = np.sin(phase + 1.45 * np.sin(2.01 * phase) * np.exp(-14*t)) + .2 * np.sin(phase*3.012)
        else:
            raw = np.sin(phase) + .36*np.sin(phase*2) + .19*np.sin(phase*3)
        env = np.minimum(1, t/.006) * np.exp(-3.1*t/hold) * np.clip((hold-t)/.032, 0, 1)
        stamp(tick/4, raw*env*gain, pan)
        if metal:
            stamp(tick/4 + .375, raw*env*gain*.21, -pan)
            stamp(tick/4 + .75, raw*env*gain*.075, pan)
    for bar, root in enumerate([31,31,32,31,31,34,32,26]):
        pos = bar*8
        for pulse,level in [(0,1),(3,.78),(6,.84)]:
            note(root,pos+pulse,.65,.56*level)
            note(root+12,pos+pulse+.5,.23,.17*level, .19)
        for pulse in [0,4]:
            t = np.arange(RATE//3)/RATE
            kick = np.sin(TWO_PI*(53*t+2.7*(1-np.exp(-43*t))))
            stamp((pos+pulse)/4, .44*kick*np.exp(-17*t)*np.minimum(1,t/.004))
        for i in [1,2.5,4.5,6.5,7.5]:
            t = np.arange(RATE//16)/RATE
            tick = np.diff(rng.standard_normal(len(t)+1))
            stamp((pos+i)/4, .055*tick*np.exp(-99*t)*np.minimum(1,t/.002),-.39 if i<4 else .35)
        # Intercom call and answer. Leave a full bar of space between calls.
        if bar in (0,2,4,6):
            for i, key in enumerate([67,68,62 if bar<4 else 65]):
                note(key, pos+1+i*1.5,.57,.205,(-.29,.21,-.15)[i],True)
        if bar==7:
            for i,key in enumerate([62,61,60,56]):note(key,pos+4+i,.35,.15,.15,True)
    return mix

def fans():
    # Periodic shaped air noise and two gently beating sets of fan blades.
    rng=np.random.default_rng(1726)
    t=np.arange(RATE*6)/RATE
    hz=np.fft.rfftfreq(len(t), 1/RATE)
    # Broad airflow at the grille. Keep the low motor bed stationary:
    # deep cyclic level modulation reads like a helicopter rather than a rack.
    shape=(1-np.exp(-(hz/130)**2))/(1+(hz/990)**1.56)
    shape+=.14*np.exp(-((hz-1830)/580)**2)
    air=np.fft.irfft(np.fft.rfft(rng.standard_normal(len(t)))*shape)
    air=air/air.std()
    rotor=np.sin(TWO_PI*98*t + .43*np.sin(TWO_PI*t/3))
    rotor+=.34*np.sin(TWO_PI*99.5*t)+.21*np.sin(TWO_PI*196*t)
    blades=np.sin(TWO_PI*686*t+.66*np.sin(TWO_PI*t/2))
    blades+=.35*np.sin(TWO_PI*697*t)+.17*np.sin(TWO_PI*1372*t)
    air*=.78+.035*np.sin(TWO_PI*t/3)+.017*np.cos(TWO_PI*105*t)
    return (air+.47*rotor+.116*blades)[:,None]

if __name__ == '__main__':
    dest = Path('Assets/Resources/Audio')
    render(dest/'Music/music_p1_relay.wav', score(), .165)
    render(dest/'SFX/p1_blades.wav', fans(), .126)
