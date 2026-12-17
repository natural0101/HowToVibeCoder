"""Synthesis and mixing for the tower scores. All sounds built from oscillators and noise."""
import os
for var in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ[var] = '1'
from functools import lru_cache
import wave
import numpy as np
from scipy.signal import butter, sosfilt, oaconvolve

SR = 32000
tau = 2*np.pi
sin, exp = np.sin, np.exp


def filt(raw, freq, kind='lowpass', order=2):
    return sosfilt(butter(order, freq, btype=kind, output='sos', fs=SR), raw).astype('f')


def unit(length):
    return np.arange(round(length*SR), dtype='f')/SR


def soften(t, attack=.002, release=.01):
    return np.clip(t/attack, 0, 1)*np.clip((t[-1]-t)/release, 0, 1)


def partials(x, amplitudes, stretch=.00012):
    return sum(a*sin(x*(n+1)*(1+stretch*n*n)) for n, a in enumerate(amplitudes) if a)


@lru_cache(maxsize=720)
def instrument(name, key, length, shade):
    # Stick to a small expressive palette. Positive shade opens the filter.
    hold = length*.01
    rate = 440*2**((key-69)/12)
    is_pad = name in ('glass', 'bow', 'air')
    t = unit(hold + (.36 if is_pad else .10))
    p = tau*rate*t
    rng = np.random.default_rng(907*int(key)+shade)
    attack = .004
    rel = .08
    decay = 1
    if name == 'rhodes':
        tine = 1.22*exp(-4.3*t)*sin(2.001*p) + .31*exp(-13*t)*sin(6.998*p)
        v = sin(p+(1+.21*shade)*tine) + .18*sin(2.002*p) + .1*exp(-7*t)*sin(10.03*p)
        v += .34*sin(.998*p+.46*tine)
        v *= 1+.08*sin(4.65*t*tau)
        decay = .68 + rate/1900
    elif name == 'bass':
        # The finger, then the wood. Pitch settles quickly behind a strong attack.
        p += .75*(1-exp(-38*t)) + .065*sin(5*t*tau)
        v = sin(p) + .42*sin(2*p) + (.17+.09*shade)*sin(3*p)*exp(-6*t)
        v += .23*exp(-11*t)*partials(p, [0,0,0,1,.6,0,.4,.35])
        v += .18*exp(-88*t)*filt(rng.standard_normal(len(t)), 3700)
        v = np.tanh(v*1.35)
        decay = 1.5
        rel = .046
    elif name == 'wood':
        v = sin(p)+.42*sin(4.02*p)*exp(-16*t)+.21*sin(9.9*p)*exp(-31*t)
        v += .11*exp(-90*t)*rng.standard_normal(len(t))
        decay = 5.6
        attack = .001
    elif name in ('pizz', 'muted'):
        q = p+2.6*(1-exp(-12*t))
        v = partials(q,[1,.38,.27,0,.18,.1,.07,0,.045,.02],.00021)
        v += .6*exp(-27*t)*partials(q, [0,.45,.5,.5,.38,.24,.14,.12,.08,.08,.06,.05])
        v += .09*exp(-52*t)*rng.standard_normal(len(t))
        decay = 5.8 if name == 'pizz' else 12.3
        attack = .0014
    elif name == 'bow':
        # Detuned sections with independent bow vibrato and non-identical attacks.
        v = np.zeros_like(t)
        for i in range(-2,3):
            q = p*(1+.0029*i)+i*.79+rate*.00082*sin(tau*(5+.21*i)*t+i)
            v += partials(q,[1,.71,.36,.33,.31,.17,.08,.1,.12,.1,.06,.06,.04,.04,.02],0)
        v *= .34*(.85+.11*sin(1.81*t*tau)+.07*sin(3.13*t*tau))
        v = filt(v, 1200+shade*380)
        attack = min(.19,hold*.28)
        rel = .34
        decay = .15
    elif name == 'glass':
        v = sin(.997*p+.73*sin(2.006*p))+.76*sin(1.003*p-.66*sin(2.01*p))
        v += .12*sin(2*p)+.14*sin(3.01*p+.7*sin(.5*tau*t))
        v *= .68+.21*sin(.72*tau*t)
        attack = .29
        rel = .35
        decay = .13
    elif name == 'air':
        # Breath-driven soft reed, with a small pickup scoop and delayed vibrato.
        p = p - rate*.010*(1-exp(-24*t)) + .20*sin(5.5*tau*t)*np.clip(t*3,0,1)
        v = partials(p,[1,.19,.3,.04,.095,.03,.038],0)
        v += .08*filt(rng.standard_normal(len(t)),[1200,4500],'bandpass')
        v *= 1+.055*sin(4.9*tau*t)
        attack = .052
        decay = .24
        rel = .31
    elif name == 'signal':
        mod = sin(2*p)*exp(-9*t)*(1.12+.34*shade)
        v = sin(p+mod)+.25*sin(2*p+.5*mod)+.21*sin(p*1.003)
        decay = 3.8
    elif name in ('drive','saw'):
        # Open harmonics decay earlier than the low carrier.
        q = p+.1*sin(tau*5*t)
        v = sin(q)+.4*sin(q*2)+.32*sin(q*.996)
        v += exp(-t*(7 if name=='drive' else 2))*partials(q,[0,.1,.45,.27,.25,.19,.15,.13,.11,.08,.07,.07,.04,.03],0)
        v = np.tanh(v*(1.55 if name=='drive' else 1.08))
        decay = 1.55 if name=='drive' else .51
        rel = .062
    elif name == 'reed':
        # Two octaves of close-paired horns; short, irregular valve attacks.
        q = p - rate*.023*(1-exp(-21*t)) + .29*sin(5.2*tau*t)
        a = .22+np.minimum(1,t/.038)*exp(-t*3)
        v = partials(q,[1,.65,.49,.33,.2,.1,.07,.07,.04,.05,.05])
        v += .71*partials(q*1.004-.2,[1,.8,.58,.51,.28,.21,.18,.13])
        v += .7*partials(q*.498-.25,[1,.53,.63,.6,.35,.21,.14,.12,.08,.05])
        v += .15*filt(rng.standard_normal(len(t)),[775,4400],'bandpass')
        v = .83*np.tanh(v*.96)*(.41+.74*a)
        v = filt(v, 2490+shade*380)
        attack = .023
        decay = 1.71
    elif name == 'rotor':
        # Slowing cutter teeth, formants slide past the bass partials.
        q = p + .44*(1-exp(-t*58))
        depth = .5+.5*sin(t*tau*(3.25+shade*.34)+.5)
        metal = sin(6*q + 3.4*sin(2*q+depth)) + .65*sin(9.02*q-1.6*sin(q))
        grit = filt(rng.standard_normal(len(t)),[860,3600],'bandpass')
        tone = partials(q,[1,.39,.27,.11,.08,.05],0)
        v = .62*np.tanh(2.4*tone) + .47*np.tanh((metal+.39*grit)*2.1)*depth
        v += .31*sin(.986*q)*sin(2.01*q) + .3*sin(q)
        attack = .005
        rel = .058
        decay = 1.14
    elif name == 'glasswire':
        # Fluttering high overtone on a lower, gently bending attack.
        q = p*(1+.0008*sin(tau*2.7*t))-.95*(1-exp(-22*t))
        v = .53*sin(q)+.37*sin(q*.996+.35*sin(tau*t*4))
        v += .77*sin(p/2+.63*sin(p*1.003)+.57*sin(1.43*tau*t))
        v += exp(-t*6)*.37*sin(p*2.013+2.46*sin(2*p))
        v = filt(v,2740+shade*200)
        attack = .019
        rel = .096
        decay = .65

    elif name == 'brass':
        q = p-rate*.018*(1-exp(-15*t))
        v = .75*partials(q,[1,.72,.44,.28,.14,.18,.11,.05,.024],0)
        v += .5*partials(q*1.004,[1,.85,.39,.29,.12,.14,.07,.03],0)
        v = filt(v, 1850)
        attack = .029
        decay = 2.44
    else:
        raise ValueError(name)
    return (v*soften(t, attack, rel)*exp(-decay*t)).astype('f')


@lru_cache(maxsize=100)
def drum(name, variation):
    rng = np.random.default_rng(7992+variation)
    t = unit(dict(open=.46,crash=1.8,swell=1.6,kick=.46,low=.51,clap=.41,snare=.42,brush=.43,tom=.57,anvil=.39,hit=.48,carbon=.41).get(name,.21))
    z = rng.standard_normal(len(t)).astype('f')
    pitch = 1+.005*(variation-3)
    p = tau*t*pitch
    attack = .00055
    if name in ('kick','low'):
        v = sin(p*(55 if name=='kick' else 47)+tau*(2.47*(1-exp(-49*t))+.49*(1-exp(-220*t))))
        v = 1.25*np.tanh(1.45*v)*exp(-t*(13 if name=='kick' else 8.8))
        v += .26*filt(z, 5500)*exp(-300*t)
    elif name in ('anvil', 'panel'):
        # Metal desk hit. Ringing modes of a thin sheet mounted on two corners.
        z = filt(z,[380,6700],'bandpass')
        v = .66*z*exp(-49*t)
        root = 158 if name=='anvil' else 361
        for n,r in enumerate([1,1.42,2.29,3.8,5.21,6.37,8.52,10.43]):
            v += sin(p*root*r)*(.69/(1+.24*n))*exp(-t*(18+3.1*n))
    elif name == 'tom':
        v = sin(p*91+9*(1-exp(-44*t)))+.56*sin(p*151+5*(1-exp(-37*t)))
        v = .91*np.tanh(v*1.6)*exp(-9*t)
        v += .41*filt(z,[140,2500],'bandpass')*exp(-75*t)
    elif name == 'motor':
        teeth = np.sign(sin(p*73+2.4*sin(p*13)))
        v = filt(z*teeth,[310,2300],'bandpass') + .51*filt(teeth,770)
        v *= .6*exp(-19*t)*(1+.3*sin(47*p))
    elif name == 'swish':
        v = filt(z,[600,6500],'bandpass')*np.sin(np.pi*t/t[-1])**2

    elif name == 'hit':
        # Slap, wire bed, late room return.
        stick = filt(z,[1200,8600],'bandpass')*exp(-112*t)
        skin = sin(p*182+1.6*(1-exp(-142*t))) + .38*sin(p*263+.41)
        skirt = filt(rng.standard_normal(len(t)),[650,5700],'bandpass')
        v = stick+.85*skin*exp(-25*t)+.96*skirt*exp(-15*t)
        delay = round(.041*SR)
        v[delay:] += .22*filt(v[:-delay],3400)
        v = np.tanh(v*1.23)
    elif name == 'carbon':
        knock = sin(p*67+11*(1-exp(-62*t)))+.35*sin(p*101+3*(1-exp(-47*t)))
        click = filt(z,[940,3800],'bandpass')*exp(-171*t)
        growl = filt(z,[240,1400],'bandpass')*exp(-23*t)
        v = 1.26*np.tanh(knock*1.82)*exp(-14*t)+.91*click+.53*growl

    elif name == 'snare':
        v = (.98*sin(p*183+1.9*(1-exp(-82*t)))+.54*sin(p*339))*exp(-27*t)
        v += (.94*filt(z,[1200,9100],'bandpass')+.58*filt(z,[3300,4900],'bandpass'))*exp(-16*t)
    elif name == 'clap':
        v = filt(z,[780,6400],'bandpass')
        v *= .58*exp(-14*t)+sum(np.where(t>=a,exp(-220*np.maximum(0,t-a)),0) for a in (0,.011,.021,.034))
    elif name == 'rim':
        v = sum(sin(p*h) for h in (470,814,971,1460,2054))*.45*exp(-85*t)
        v += .63*filt(z,[710,7300],'bandpass')*exp(-143*t)
    elif name in ('hat','open','crash','swell'):
        bronze = sum(sin(p*h+1.58*sin(p*h*.81)) for h in (4311,5093,6108,7257,7715,8945))
        v = filt(z*.77+.15*bronze, 5600, 'highpass')
        v *= exp(-t*dict(hat=51,open=12,crash=2.6,swell=2.8)[name])
        if name == 'swell':
            v = v[::-1]
            attack = .24
    elif name == 'brush':
        v = filt(z,[2200,10600],'bandpass')*exp(-9*t)
        attack = .069
    elif name == 'tick':
        v = (.9*sin(p*1520)+.7*sin(p*1843)+.33*sin(p*3709)+filt(z,6300))*exp(-145*t)
    else:
        raise ValueError(name)
    return (v*soften(t,attack)).astype('f')


def room(src, seconds, seed):
    # Circular convolution: all overhanging tails go into the start of the loop.
    t = unit(seconds)
    z = np.random.default_rng(seed).standard_normal(len(t))
    ir = filt(z, [210,6700], 'bandpass') * exp(-6*t/seconds)
    ir *= np.clip((t-.019)*90,0,1)
    ir /= np.sqrt(np.dot(ir, ir))
    ir[round(.031*SR)] += .36
    ir[round(.046*SR)] -= .23
    result = oaconvolve(src, ir)
    result[:len(ir)-1] += result[len(src):]
    return result[:len(src)]


class Studio:
    def __init__(self, bars, bpm, seed, swing=0, head=0, duration=None):
        self.bars = bars
        self.beat = 60/bpm
        self.head = head
        self.swing = swing
        self.rng = np.random.default_rng(seed)
        self.n = round((duration or bars*4*self.beat)*SR)
        self.bus = np.zeros((self.n,2),dtype='f')
        self.aux = np.zeros_like(self.bus)

    def send(self, time, data, gain, pan, wet):
        start = round(time*SR) % self.n
        n = min(len(data),self.n-start)
        for i, g in enumerate((np.sqrt(1-pan),np.sqrt(1+pan))):
            a = data * (g*gain)
            self.bus[start:start+n,i] += a[:n]
            if wet:
                self.aux[start:start+n,i] += a[:n]*wet
            if len(a)>n:
                self.bus[:len(a)-n,i] += a[n:]
                if wet:
                    self.aux[:len(a)-n,i] += a[n:]*wet

    def when(self, beat, jitter):
        off = self.swing if abs(beat%1-.5)<.001 else 0
        return self.head+(beat+off)*self.beat+self.rng.uniform(-jitter,jitter)

    def note(self, name, key, beat, hold, gain, pan=0, wet=.2, delay=0, jitter=.007):
        data = instrument(name, key, max(3,round(hold*self.beat*100)), int(self.rng.integers(3)))
        start = self.when(beat, jitter)
        gain *= self.rng.uniform(.935,1.065)
        self.send(start,data,gain,pan,wet)
        if delay:
            for n in (1,2,3):
                self.send(start+self.beat*.75*n, data, gain*delay**n, (-1)**n*(.53+.25*pan),wet+.08)

    def hit(self, name, beat, gain, pan=0, wet=.08, jitter=.005):
        data = drum(name, int(self.rng.integers(7)))
        self.send(self.when(beat,jitter), data, gain*self.rng.uniform(.93,1.06), pan, wet)

    def chord(self, name, keys, beat, hold, gain, pan=0, wet=.22, spread=.28, roll=.014):
        for i,key in enumerate(keys):
            self.note(name,key,beat+roll*i,hold,gain,pan+spread*(2*i/(len(keys)-1)-1),wet)

    def mix(self, target, plate=1.53):
        for i in range(2):
            self.bus[:,i] += room(self.aux[:,i]+self.aux[:,1-i]*.27,plate,1704+i)
            a = self.bus[:,i]
            a[:] = filt(np.concatenate((a[-SR:],a)),27,'highpass')[SR:]
        self.bus *= target / np.sqrt(np.mean(self.bus**2))
        return .84*np.tanh(self.bus/.84)


def write(path, music):
    assert np.isfinite(music).all() and np.max(np.abs(music)) < 1
    path.parent.mkdir(parents=True,exist_ok=True)
    with wave.open(str(path),'wb') as f:
        f.setparams((1 if music.ndim==1 else 2,2,SR,0,'NONE','not compressed'))
        f.writeframes(np.rint(music*32767).astype('<i2').tobytes())
    print(path.name, round(len(music)/SR,4), 's peak',round(float(np.max(abs(music))),3),
          'rms',round(10*np.log10(np.mean(music**2)),2))
