"""Close perspective mono sounds. Synthetic sources only; no recordings or samples."""
from studio import np, tau, sin, exp, SR, unit, filt, soften


def master(v, peak=.77):
    # Early reflections from the counter, back panel and partition.
    for lag,gain in ((.0027,.27),(.0057,-.19),(.012,.14),(.023,-.12),(.036,.084),(.042,.063)):
        n = round(SR*lag)
        v[n:] += gain*v[:-n]
    v = filt(v,45,'highpass')
    v *= peak/np.max(np.abs(v))
    return v


def key(variant):
    rng = np.random.default_rng(411+variant)
    audio = unit(.154)*0
    # Return spring and bottom-out. Third key is a wide thumb bar.
    freq = (579, 664, 327, 940)[variant]
    t = unit(.085)
    for up in (0,1):
        f = freq*(1+.53*up)
        wood = filt(rng.standard_normal(len(t)),[f*.41,f*1.25],'bandpass')
        ping = .57*sin(t*tau*f)+.46*sin(t*tau*2.35*f)+.24*sin(t*tau*4.68*f)
        switch = filt(rng.standard_normal(len(t)),[1400,9850],'bandpass')
        shot = ((2.3*wood+.18*ping)*exp(-133*t)+switch*exp(-318*t))*soften(t,.00044)
        at = round(up*rng.uniform(.042,.065)*SR)
        audio[at:at+len(t)] += shot*(.4 if up else 1)
    return master(audio)


def intake():
    # Rack fans. Circular noise and cycle-accurate hum avoid clicks on the seam.
    rng = np.random.default_rng(451)
    t = unit(10)
    air = filt(rng.standard_normal(len(t)+SR),[65,850],'bandpass')[SR:]
    air += filt(rng.standard_normal(len(t)+SR),[900,3200],'bandpass')[SR:]*.21
    air *= soften(t,.071,.091)
    a = t*tau
    blade = sin(113*a+1.6*sin(.4*a))+.49*sin(226*a+3.2*sin(.4*a))
    blade += .66*sin(117.5*a+2.7*sin(.3*a))+.6*sin(50*a)
    hum = (.37*air+.04*blade+.011*sin(827*a+9*sin(.4*a)))*(1+.09*sin(.3*a))
    return hum*(.61/max(abs(hum)))


def duplex():
    rng = np.random.default_rng(455)
    v = unit(3.47)*0
    t = unit(3.1)
    speed = np.clip(t/.42,0,1)*np.clip((3.1-t)/.41,0,1)
    a = tau*np.cumsum(169*speed+.7*sin(tau*t*4))/SR
    motor = (.5*sin(a)+.21*sin(2*a)+.15*sin(4*a)+.08*sin(8*a))*speed**2
    v[:len(t)] += motor*.20+filt(rng.standard_normal(len(t)),[115,1700],'bandpass')*.46*speed
    for start in (.32,1.49):
        t = unit(1.05)
        n = round(start*SR)
        shush = filt(rng.standard_normal(len(t)),[390,5600],'bandpass')
        v[n:n+len(t)] += (.15+.07*sin(2*tau*t)+.027*sin(17*tau*t))*shush*soften(t,.11,.21)
        for delay,pitch in ((0,131),(.09,240),(.76,397),(.85,166)):
            t2 = unit(.13)
            i = round((delay+start)*SR)
            knock = sin(tau*t2*pitch)+.58*sin(tau*t2*pitch*2.71)
            hiss = filt(rng.standard_normal(len(t2)),[160,6100],'bandpass')
            v[i:i+len(t2)] += (knock*.3+hiss*.64)*exp(-59*t2)*soften(t2,.0012)
        t3 = unit(.21)
        j = round((.78+start)*SR)
        v[j:j+len(t3)] += filt(rng.standard_normal(len(t3)),[1450,6800],'bandpass')*.31*soften(t3,.07,.17)
    return master(v)


def steam():
    rng = np.random.default_rng(452)
    t = unit(3.14)
    z = rng.standard_normal(len(t))
    pressure = .5+.5*np.cos(tau*t*45)
    pump = filt(z,[80,840],'bandpass') + (.12*sin(51*tau*t)+.08*sin(153*tau*t))*pressure
    pump *= soften(t,.14,1.54)
    whistle = sin(825*tau*t+19*sin(.61*tau*t)+2*sin(2.4*tau*t))
    hiss = (.22*filt(z,[1400,9900],'bandpass')+.033*whistle)*soften(t,1.9,.76)
    hiss *= np.clip((t-1.11)/.34,0,1)
    v = pump+hiss
    for shift,f in ((.16,181),(.25,523),(2.76,747),(2.82,338)):
        tt = unit(.19)
        i = round(shift*SR)
        v[i:i+len(tt)] += (.23*sin(tau*f*tt)+.36*filt(rng.standard_normal(len(tt)),[450,5400],'bandpass'))*soften(tt,.0011)*exp(-48*tt)
    return master(v)


def file_tray():
    rng = np.random.default_rng(442)
    v = unit(2.12)*0
    for n,start in enumerate((.1,.19,.56,1.27,1.37,1.48)):
        t = unit(rng.uniform(.19,.42))
        at = round(start*SR)
        # Fibres snap across a page bend. Repeated short impulses with jitter.
        raw = filt(rng.standard_normal(len(t)),[1070,9200],'bandpass')
        body = filt(rng.standard_normal(len(t)),[340,1900],'bandpass')
        bed = .17*raw+.63*body
        for _ in range(79):
            burst = unit(rng.uniform(.004,.023))
            noise = rng.standard_normal(len(burst))
            chip = filt(noise,[rng.uniform(650,2700),7500],'bandpass')*exp(-burst*rng.uniform(200,490))
            pos = int(rng.uniform(0,len(t)-len(burst)))
            bed[pos:pos+len(chip)] += chip*rng.uniform(.38,1.25)
        v[at:at+len(t)] += bed*soften(t,rng.uniform(.013,.18),rng.uniform(.06,.22))
    for start in [1.71,1.78]:
        t = unit(.25)
        at = round(start*SR)
        v[at:at+len(t)] += (4.4*filt(rng.standard_normal(len(t)),[120,460],'bandpass') + .31*sin(tau*t*113))*exp(-35*t)*soften(t,.0013)
    return master(v)


effects = {'key_a': lambda: key(0), 'key_b': lambda: key(1), 'spacebar': lambda: key(2),
           'mouse_edge': lambda: key(3), 'rack_intake': intake, 'duplex': duplex, 'steam': steam, 'file_tray': file_tray}
