"""Three department themes for How to Vibe Coder. Beat positions start at zero."""
from studio import Studio


def melody(s, voice, offset, phrase, gain, pan, wet, delay, transpose=0):
    for beat, key, duration, level in phrase:
        s.note(voice,key+transpose,offset+beat,duration,gain*level,pan,wet,delay)


def personnel():
    # F2: The Queue. Four-note calling card F A E D, then the visitor's answer.
    s = Studio(48,100,1702,.075)
    # Bass, rootless piano voicing, walking approach and under-the-breath response.
    changes = [
        (38,(53,60,64,69),40,(74,76,77)),   # Dm9
        (31,(53,59,64,69),35,(71,76,74)),   # G13
        (36,(52,59,62,67),35,(71,72,76)),   # Cmaj9
        (33,(55,61,65,70),37,(70,67,65)),   # altered A
        (38,(53,57,60,64),37,(69,72,76)),
        (31,(53,59,62,69),32,(74,77,76)),
        (33,(55,60,64,71),31,(72,71,69)),
        (34,(53,56,62,67),37,(65,68,70)),
        (29,(53,57,64,67),32,(69,72,76)),   # F
        (34,(56,62,67,72),35,(70,74,72)),
        (40,(55,59,62,66),34,(67,71,74)),
        (33,(55,61,66,71),35,(73,76,78)),
        (38,(53,57,60,64),37,(77,76,74)),
        (31,(53,59,64,69),35,(71,69,67)),
        (36,(52,59,62,67),34,(67,71,74)),
        (33,(55,61,65,70),37,(70,69,67))]
    call = [(0,77,.48,.86),(.75,81,.57,1),(1.5,76,.32,.72),(2,74,1.26,.94),
            (4.5,71,.41,.69),(5,74,.32,.71),(5.5,76,1.3,1),(7.5,69,.31,.52)]
    answer = [(0,67,.53,.73),(.75,71,.51,.92),(1.5,74,1,.91),(3,72,.25,.5),
              (3.5,71,.42,.71),(4,70,1.15,.85),(5.5,69,.57,.84),(6.5,65,.63,.94)]
    bridge = [(.5,69,.63,.7),(1.5,72,.32,.83),(2,76,.66,.97),(3,79,.45,.82),
              (3.5,81,.3,.85),(4,80,.92,1),(5,77,.33,.79),(6,74,1.27,.83)]
    return_trip = [(0,76,1.18,.85),(1.5,74,.33,.73),(2,71,.67,.91),(3,67,.46,.76),
                   (4.5,69,.55,.72),(5.5,73,.51,.78),(6.5,76,.54,.88),(7.5,79,.44,.67)]
    for i in range(s.bars):
        group,b = divmod(i,8)
        chart = b + (8 if group in (2,4) else 0)
        if b==7 and group in (1,5):
            chart=15
        root,chord,walk,reply = changes[chart]
        beat = i*4
        thin = group==3 and b<4
        fill = b in (3,7)
        # Displaced rhythm section; alternate ghost bass and octaves.
        points = [(0,0,1.1,1),(1.5,7,.35,.8),(2.25,12,.42,.67)] if i%2==0 else [
                  (0,0,.7,1),(.75,12,.23,.55),(1.5,0,.54,.87),(2.5,7,.44,.72)]
        if thin:
            points = [(0,0,2.4,.74)]
        elif fill:
            points = [(0,0,.95,.94),(1.5,7,.31,.71),(2,12,.32,.82)]
        for t,p,h,g in points:
            s.note('bass',root+p,beat+t,h,.55*g,wet=.045)
        if not thin:
            s.note('bass',walk,beat+(3.25 if fill else 3.5),.44 if fill else .28,.39,wet=.05)
        for t,h,g in ([(0,1.23,.87),(1.5,.4,.71),(2.75,.71,1)] if i%2==0 else
                      [(.5,.53,.8),(1.75,1.21,.97),(3.5,.27,.68)]):
            if thin and t>1:
                continue
            s.chord('rhodes',chord,beat+t+.025,h*(1.3 if group in (0,3) else 1),.138*g,-.15,.265,.36)
        if group in (1,3,5) and b%2==0:
            s.chord('glass',tuple(n-12 for n in chord[:3]),beat,3.8,.087,.11,.44,.55,.1)
        if not thin:
            for t,g in ([(0,1),(1.5,.65),(2.75,.8)] if i%2==0 else [(0,.9),(2,.82),(3.5,.5)]):
                s.hit('kick',beat+t,.66*g,wet=.026,jitter=.001)
            for t in ((1,3) if not fill else (1,2.95)):
                s.hit('rim',beat+t+.032,.219,-.11,.26)
                s.hit('hit',beat+t+.026,.166 if group!=4 else .226,.09,.16)
            if i%2==0 and group!=0:
                s.hit('rim',beat+2.25,.072,-.28,.19)
            for j,g in enumerate([.33,.68,.33,.87,.49,.68,.29,.94]):
                s.hit('open' if j==7 and not fill else 'hat',beat+j*.5,g*.132,.31,.13)
            for t in (.25,1.75,2.25,3.25):
                s.hit('hat',beat+t,.032,-.41,.2)
            if fill:
                for t,g in [(2.5,.09),(3.25,.084),(3.5,.135),(3.75,.067)]:
                    s.hit('snare',beat+t,g,-.19,.25)
            if group in (1,2,4,5):
                s.hit('brush',beat+1.75,.051,-.41,.17)
                for j,t in enumerate([.5,1.25,2.5]):
                    s.note('muted',chord[j+1],beat+t,.24,.126,.52,.25,.19)
        else:
            for t in (.5,1.5,2.5,3.5):
                s.hit('brush',beat+t,.072,-.44,.24)
        if b==0 and group!=3:
            s.hit('crash',beat,.12,.28,.41)
        if b==7:
            s.hit('swell',beat+4-1.6/s.beat,.089,-.33,.29)
        # Leave space for HR announcements. Sparse counterline in the gaps.
        if group in (0,1,3,5) and b in (0,2):
            phrase = call if b==0 else answer
            solo = 'wood' if group in (0,5) else ('rhodes' if group==3 else 'air')
            melody(s,solo,beat,phrase,.33 if solo=='wood' else .2,.13,.36,.25)
            if group==5:
                melody(s,'air',beat,phrase,.135,-.1,.38,.1,-12)
        elif group in (2,4) and b in (0,2):
            phrase = bridge if b==0 else return_trip
            melody(s,'air' if group==2 else 'wood',beat,phrase,.213 if group==2 else .32,.19,.36,.25)
        elif b>=4:
            if b in (4,6) or group in (1,3,4):
                for j,t in enumerate([.75,1.5,2.5] if i%2==0 else [.5,2,2.5]):
                    key = reply[(2-j) if group in (1,4) else j]
                    s.note('wood' if group%2 else 'rhodes',key,beat+t,.72,.205 if group%2 else .16,.23,.39,.26)
            if b==7 and group in (0,2,4):
                for j,t in enumerate([1.5,2.5,3,3.5]):
                    s.note('rhodes',chord[3-j],beat+t,.38,.16,-.24,.32,.17)
    return s.mix(.137,1.43)


def exchange():
    # F3: Clearing House. A moving sixteenth-note window over a half-time break.
    # The first four notes carry the HR call transposed into E minor.
    import numpy as np
    from studio import SR, exp
    s = Studio(64,128,1703)
    changes = [
        (28,(55,59,62,66)),(28,(54,59,64,69)),
        (36,(55,59,62,64)),(36,(52,55,59,62)),
        (31,(54,59,62,69)),(31,(55,59,62,66)),
        (38,(54,57,62,64)),(35,(54,57,62,66)),
        (33,(55,59,64,67)),(33,(55,60,64,69)),
        (36,(52,59,62,67)),(38,(54,57,62,69)),
        (40,(55,59,62,66)),(35,(54,59,62,69)),
        (36,(55,60,64,71)),(35,(54,59,63,69))]
    line = [(0,67,1.33,.84),(1.5,71,1.94,.97),(4,66,1.38,.8),(6,64,1.44,.89),
            (8.75,62,.44,.55),(9.5,64,.91,.72),(10.75,67,.85,.85),(12,71,1.88,.8)]
    echo = [(.5,74,1.12,.8),(2,71,.52,.71),(3,69,1.79,.93),(6.5,67,1.12,.8),
            (8,66,1.33,.87),(9.5,62,1.58,.65),(12,64,2.1,1)]
    cross = [(0,72,1.1,.94),(1.5,71,1.18,.88),(3,67,2.48,.9),(7,69,.75,.73),
             (8,67,1.09,.86),(9.5,64,.69,.66),(11,67,.87,.79),(12,66,2.81,.94)]
    pump = np.ones(s.n,dtype='f')
    drum_grid = []
    for i in range(s.bars):
        group,b = divmod(i,8)
        chart = b+(8 if group in (2,4,5) else 0)
        root,chord = changes[chart]
        beat = i*4
        thin = group==4 or group==7 and b>4
        raised = group in (2,3,5,6)
        # Liquid midrange with long attacks. Only the upper voice changes every bar.
        s.chord('glass',tuple(n-12 for n in chord[:3]),beat,3.8,.181,.1,.51,.51,.06)
        if (group in (0,3,6) and b in (0,4)) or (group in (2,5) and b==0):
            phrase = cross if group in (2,5) else echo if b>0 else line
            melody(s,'glasswire',beat,phrase,.198,-.09,.425,.49)
            if group==6:
                melody(s,'signal',beat,phrase,.136,.19,.3,.34,12)
        # The sequence changes length, register and panning independently.
        cells = ((0,1,3,2,1,0),(2,3,1,0,1),(3,2,0,1,2,1,0))
        pattern = cells[(i//4)%3]
        jumps = (0,3,6,9,12,14) if not raised else (0,3,4,6,8,9,11,12,14,15)
        if thin:
            jumps = (1,5,10,14)
        for j,t in enumerate(jumps):
            n = chord[pattern[(j+i)%len(pattern)]]
            if j%3==0 or group==4:
                n += 12
            g = .102 if not thin else .137
            if b==7 and t>10:
                continue
            s.note('signal',n,beat+t*.25,.45 if t%3==0 else .22,g*(1 if t%3==0 else .57),
                   .44*np.sin(.29*i+.79*j),.34,.33,.0015)
        if thin:
            s.note('bass',root,beat,2.8,.28,wet=.1)
            if group==4:
                s.hit('brush',beat+1,.061,-.49,.4)
                s.hit('tick',beat+2.5,.09,.38,.48)
            continue
        tones = (0,.75,1.5,2.5,3.5) if raised else (0,1.5,2.75)
        for j,t in enumerate(tones):
            s.note('rotor' if group in (3,5) else 'drive' if raised else 'bass',root+(12 if j==2 and b%2 else 0),
                   beat+t,.78 if j==0 else .47,.56 if j==0 else .41,wet=.032,jitter=.001)
        kicks = ((0,1.5,2.75),(0,.75,3),(0,1.75,2.5),(0,1.5,3.5))[i%4]
        if group==5:
            kicks = (0,1,2,3)
        for t in kicks:
            drum_grid.append((beat+t,.83 if t==0 else .75))
            start = round((beat+t)*s.beat*SR)
            length = min(SR//4, s.n-start)
            a = np.arange(length)/SR
            pump[start:start+length] *= 1-.39*exp(-19*a)
        if b==7:
            s.hit('swell',beat+4-1.6/s.beat,.155,.05,.22)
        if b==0:
            s.hit('crash',beat,.125,.32,.5)
        for t in ([1,3] if group in (3,5,6) else [2]):
            s.hit('clap',beat+t+.014,.255,.04,.32)
            s.hit('hit',beat+t,.31,-.14,.11)
        if b%2==1:
            s.hit('rim',beat+3.25,.126,-.47,.38)
            s.hit('rim',beat+3.75,.081,.47,.36)
        for j in range(8):
            s.hit('open' if raised and j in (1,5) else 'hat',beat+j*.5,.135 if j%2 else .061,.2,.1,.001)
        if b in (3,7):
            for j in range(6):
                s.hit('hat',beat+3+j/6,.081+j*.018,-.53,.094,.001)
    s.bus *= pump[:,None]
    for time,gain in drum_grid:
        s.hit('carbon',time,gain,wet=.024,jitter=.0008)
    return s.mix(.14,2.41)


def security():
    # F4: Counter-signature. The badge reader ticks on eighths, strings in 3+3+2.
    s = Studio(40,80,1704)
    bars = [
        (36,(48,55,62,63),(48,55,60,63)),   # Cm9
        (35,(47,55,60,63),(47,55,60,62)),   # Cm over B
        (34,(46,55,60,62),(46,53,55,60)),   # Bb
        (33,(45,54,60,63),(45,51,54,60)),   # A dim
        (32,(44,51,55,60),(44,51,56,60)),   # Ab
        (38,(50,53,56,60),(50,56,60,65)),   # D half dim
        (31,(43,50,53,60),(43,50,55,60)),   # Gsus
        (31,(43,53,56,59),(43,50,56,59)),   # G7b9
        (29,(48,53,56,63),(41,48,53,56)),
        (34,(50,53,56,60),(46,53,56,62)),
        (39,(51,55,58,65),(51,55,58,63)),
        (32,(48,51,55,58),(44,51,55,60)),
        (38,(50,56,60,65),(50,56,60,62)),
        (31,(47,53,56,62),(43,50,56,59)),
        (36,(48,55,60,63),(48,55,62,63)),
        (31,(47,53,56,62),(43,50,53,59))]
    knock = [(.5,63,.48,.8),(1.25,67,.37,.98),(2,62,.42,.8),(2.5,60,.75,1),
             (4,59,1.3,.81),(5.5,67,.65,.76),(6.5,63,1.33,.79)]
    reply = [(0,62,1.22,.93),(1.5,60,1.26,.83),(3.25,58,.51,.77),(4,57,.76,.98),
             (5,60,.56,.63),(5.75,63,.57,.84),(6.5,66,1.56,1)]
    tail = [(.5,67,.82,1),(1.5,63,.47,.77),(2.5,60,1.1,.94),
            (4.5,62,.85,.85),(5.5,65,.4,.7),(6,68,1.22,.83)]
    vow = [(0,72,1.87,.88),(2,68,.67,.68),(3.5,65,.4,.89),(4,62,1.76,.94),
           (6,60,1.03,1),(7.5,62,.47,.76),(8,63,1.71,.89),(10,67,1.4,.8),
           (12,70,1.31,.84),(13.5,67,.55,.77),(14.5,63,1.8,.87)]
    for i in range(s.bars):
        group,b = divmod(i,8)
        chart = b+(8 if group in (2,3) else 0)
        beat = i*4
        root,chord,steps = bars[chart]
        dark = group==3 and b<4
        full = group in (1,2,4)
        s.chord('bow',chord,beat,3.8,.086 if not full else .11,.06,.37,.49,.032)
        if b%2==0 and not dark:
            s.note('bow',root,beat,3.77,.16,-.16,.22)
        if not dark:
            s.note('bass',root,beat,1.88,.41,wet=.11)
            s.note('pizz',root,beat+2.5,.67,.48,-.17,.23)
            if full:
                s.note('bass',root+12,beat+3,.46,.25,wet=.14)
            for j,pos in enumerate((0,.75,1.5,2,2.75,3.5)):
                n = steps[(0,1,2,0,1,3)[j]]
                if b%2==1 and j>2:
                    n = steps[5-j]+12
                s.note('pizz',n,beat+pos,.51,.26 if j in (0,2,5) else .146,
                       -.41 if j%2==0 else .38,.26,.12)
        for j in range(8):
            if b==7 and j>4:
                break
            s.hit('tick' if j%2==0 else 'rim',beat+j*.5,.095 if j%2==0 else .043,
                  -.53 if j%2==0 else .47,.4,.001)
        if full:
            for t in (0,1.75,2.5) if b%2==0 else (0,.75,2.75):
                s.hit('low',beat+t,.49,0,.1)
            s.hit('hit',beat+2.03,.209,.15,.39)
            s.hit('rim',beat+2,.16,-.3,.32)
            for t in (.5,1.5,2.5,3.5):
                s.hit('brush',beat+t,.053,.27,.11)
            if b%2:
                s.hit('snare',beat+3.25,.057,.21,.23)
        if group in (0,1,4) and b in (0,2,4):
            phrase = [knock,reply,tail][b//2]
            melody(s,'rhodes' if group==0 else 'air',beat,phrase,.168,.17,.48,.19)
            if group==4:
                melody(s,'pizz',beat,phrase,.13,-.41,.4,.22,12)
        if b==0 and group in (2,3):
            melody(s,'air' if group==2 else 'rhodes',beat,vow,.175,.1,.51,.26)
        if b in (6,7):
            s.note('brass',root+12,beat,.7,.134,.15,.45)
            s.note('brass',steps[3],beat+1.5,.66,.11,-.15,.45)
            if b==7:
                s.hit('swell',beat+4-1.6/s.beat,.101,.1,.37)
                s.note('pizz',steps[-1]+12,beat+3,.52,.196,.38,.43)
        if b==0 and full:
            s.hit('crash',beat,.092,-.44,.45)
    return s.mix(.135,2.27)
