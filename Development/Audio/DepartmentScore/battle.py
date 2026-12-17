"""Adaptive battle cues. All phase stems start at frame zero with the score."""
from studio import Studio
from floors import melody


def agent(stem):
    # The existing F1 track has its own breakdowns. No competing bass line:
    # phase 2 is the typewriter ratchet, phase 3 adds the steel door and low drums.
    s = Studio(75,120,5151+stem,head=.055,duration=6675840/44100)
    for i in range(s.bars):
        b = 4*i
        sparse = i in (0,1,7,23,31,39,47,63,73,74)
        if stem==2:
            for j,pos in enumerate((0,.75,1.5,2.75,3.5) if not sparse else (0,1.5,3)):
                s.hit('panel',b+pos,.079 if j%2==0 else .075,.43 if j%2 else -.44,.34)
                if i%2==1:
                    s.hit('tick',b+pos+.125,.109,-.37,.28)
            if not sparse:
                for t in (0,1,2.5):
                    s.hit('motor',b+t,.152,.02,.28)
                    s.hit('hat',b+t+.25,.091,.37,.09)
                s.hit('rim',b+2,.16,-.18,.18)
            if i%4==3:
                s.hit('swish',b+3.66,.08,.23,.47)
        else:
            for j,t in enumerate((0,1.5,2.5,3.25) if i%2==0 else (0,.5,1.75,2.5,3.5)):
                s.hit('tom',b+t,.37 if j==0 else .211,.25 if j%2 else -.24,.36)
            s.hit('anvil',b+(2 if i%2 else .75),.219,-.1,.38)
            if not sparse:
                for t in (0,2):
                    s.hit('open',b+t+.5,.154,.22,.21)
                if i%4<2:
                    s.note('brass',41,b,.76,.223,.08,.41)
                    s.note('brass',48,b+1.5,.4,.178,-.24,.39)
                else:
                    for j in range(8):
                        s.hit('snare',b+2+j*.25,.052+.014*j,-.22,.19)
            if i%4==0:
                s.hit('crash',b,.159,.28,.32)
    return s.mix(.089 if stem==2 else .135,1.63)


def review(stem):
    # F2: Performance Review. The call from The Queue becomes a short horn section.
    s = Studio(40 if stem==1 else 8,125,5220+stem,.031)
    chart = [(38,(53,57,60,64)),(38,(53,57,60,64)),(34,(53,56,62,67)),(33,(55,61,65,70)),
             (38,(53,57,60,64)),(41,(53,57,60,67)),(31,(53,59,64,69)),(33,(55,61,65,70))]
    call = [(0,65,.42,.9),(.75,69,.55,.98),(1.5,64,.28,.78),(2,62,.94,1),
            (3.5,57,.44,.68),(4.5,60,.55,.8),(5.5,62,.31,.95),(6,65,.36,.83),(7,69,.61,1)]
    answer = [(0,68,.8,.93),(1.5,65,.74,.92),(2.75,62,.83,.88),
              (4.5,61,.64,.8),(5.25,64,.36,.83),(6,65,.5,.75),(7.5,61,.38,.9)]
    for i in range(s.bars):
        b = 4*i
        group,bar = divmod(i,8)
        root,chord = chart[bar]
        if stem==1:
            stop = group==3 and bar<4
            if (group in (0,2,4) and bar in (0,2)) or (group in (1,3) and bar==0):
                phrase = call if bar==0 else answer
                melody(s,'reed' if group!=3 else 'muted',b,phrase,.293,.13,.34,.15)
                if group in (2,4):
                    melody(s,'saw',b,phrase,.137,-.24,.21,.16,12 if group==2 else -12)
            if bar>=4 and group in (0,1,3):
                for j,t in enumerate([0,.75,1.5,2.5,3]):
                    s.note('wood',chord[(j+bar)%4]+12,b+t,.58,.23,.38,.36,.31)
            for j,t in enumerate([0,1.5,2.75] if i%2==0 else [0,.5,2.5,3.5]):
                s.note('drive' if group in (1,4) else 'bass',root+(12 if j==1 else 0),b+t,
                       .94 if j==0 else .5,.59 if j==0 else .45,wet=.08)
                if not stop:
                    s.hit('kick',b+t,.78 if j==0 else .62,wet=.044,jitter=.001)
            for t in [.5,1.75,3.5] if i%2==0 else [1.5,2.75]:
                s.chord('rhodes',chord,b+t,.38,.169,-.13,.185,.33,.007)
            if not stop:
                for t in (1,3):
                    s.hit('hit',b+t+.014,.413,-.09,.21)
                    s.hit('rim',b+t,.12,.18,.22)
                for j in range(8):
                    s.hit('open' if j==3 else 'hat',b+j*.5,.123 if j%2 else .071,.31,.089)
                if bar%4==3:
                    for j in range(4):
                        s.hit('snare',b+3+j*.25,.12+j*.027,.26,.23)
                if bar==0:
                    s.hit('crash',b,.15,-.38,.42)
                if bar==7:
                    s.hit('swell',b+4-1.6/s.beat,.12,-.17,.41)
        elif stem==2:
            for j,t in enumerate([.25,.75,1.5,2.25,2.75,3.25,3.75]):
                s.note('muted',chord[(j+1)%4]+(12 if j in (0,3) else 0),b+t,.29,.134,.37,.31,.16)
                s.hit('hat',b+t,.077,-.32,.19)
            for j,t in enumerate((0,1.5,3)):
                s.hit('anvil',b+t,.149,.24 if j==1 else -.25,.26)
            for t in (1,3):
                s.hit('clap',b+t+.032,.189,.12,.17)
        else:
            for j,t in enumerate([0,.75,1.5,2,2.75,3.5]):
                s.note('reed',chord[(j+2)%4],b+t,.38,.258,.28,.31)
                s.hit('tom',b+t,.3,-.33,.24)
            s.chord('bow',chord[1:],b+.25,2.81,.105,-.18,.37,.4,.04)
            for j,t in enumerate([0,.5,1.75,2.5]):
                s.hit('snare',b+t,.083+j*.014,.22,.19)
    return s.mix([0,.163,.098,.146][stem],1.28)


def leviathan(stem):
    # F3: Hash Collision. Step-grid bass, displaced half-time hits, no HR swing.
    s = Studio(48 if stem==1 else 8,150,5330+stem)
    bass = [28,28,31,29,28,28,36,35]
    chords = [(52,55,59,66),(52,59,62,67),(50,55,59,66),(53,57,60,67),
              (52,55,59,66),(52,55,59,62),(52,55,60,64),(51,54,59,66)]
    for i in range(s.bars):
        group,bar = divmod(i,8)
        b = 4*i
        root,chord = bass[bar],chords[bar]
        if stem==1:
            sparse = group==3 and bar<4
            straight = group in (2,4)
            if group!=1:
                s.chord('glass',tuple(n-12 for n in chord),b,3.8,.145,-.12,.35,.43)
            if bar in (0,4) and group!=1:
                phrase = [(0,67,.62,.94),(.75,71,.41,.76),(1.5,66,.31,.89),(2,64,.61,.8),
                          (3,59,.76,.9),(4.5,62,.41,.79),(5.5,64,1.37,.9),(7.5,59,.38,.77)]
                melody(s,'glasswire' if sparse else 'drive',b,phrase,.224,.16,.29,.32)
            if bar in (2,3,6,7):
                for j,t in enumerate((0,.75,1.5,1.75,2.5,3.25)):
                    k = chord[(3-j)%4]
                    s.note('signal',k+12,b+t,.41,.149,.27 if j%2 else -.36,.29,.31)
            for j,t in enumerate((0,.75,1.5,2.75,3.5) if i%2==0 else (0,1.25,2.5,3.25)):
                if sparse and j>0:
                    continue
                s.note('rotor',root+(12 if j==2 else 0),b+t,.61 if j else .97,.55,wet=.063,jitter=.001)
            if sparse:
                s.hit('swish',b+.5,.131,.21,.53)
                continue
            for t in ((0,1,2,3) if straight else ((0,1.5,2.5),(0,1.25,3.25))[bar%2]):
                s.hit('carbon',b+t,.904,wet=.029,jitter=.001)
            for t in ((1,3) if straight else (2,)):
                s.hit('clap',b+t+.019,.29,.11,.29)
                s.hit('hit',b+t,.36,-.1,.19)
            for j in range(8):
                if i%2==0 or j!=4:
                    s.hit('open' if j==5 else 'hat',b+j*.5,.13 if j%2 else .072,.31,.13)
            for j in range(4):
                if bar%2==0 or j%2:
                    s.hit('motor',b+j+.25,.173 if group!=1 else .27,-.19,.18)
            if bar==0:
                s.hit('crash',b,.13,-.31,.38)
            if bar%4==3:
                for j in range(6):
                    s.hit('snare',b+3+j/6,.081+j*.018,-.53,.094,.001)
        elif stem==2:
            for j in range(16):
                if j%4==0 or j==11:
                    continue
                n = chord[(j+bar)%4]
                pan = .49 if j%3==0 else -.42
                s.note('signal',n+(12 if j%5==1 else 0),b+j*.25,.19,.132,pan,.35,.21,.0005)
                s.hit('hat',b+j*.25,.118 if j%3==0 else .058,-pan,.13,.001)
            for t in (0,1.5,3):
                s.hit('panel',b+t,.146,.11,.21)
                s.note('rotor',root+12,b+t,.36,.185,-.15,.226,.27)
        else:
            for j,t in enumerate((0,.5,1,1.75,2,3,3.5)):
                s.hit('anvil',b+t,.19 if j%2==0 else .106,-.33 if j%2 else .34,.31)
                s.hit('motor',b+t,.149,-.04,.26)
            phrase = ((0,1.29),(1.5,.4),(2.5,.79),(3.5,.45)) if i%2==0 else ((0,.91),(1.25,.84),(2,1.61))
            for j,(t,h) in enumerate(phrase):
                s.note('glasswire',chord[j]+12,b+t,h,.162,.22,.35,.27)
                s.note('rotor',chord[j]-12,b+t,h,.193,-.22,.25)
            s.hit('open',b+1.5,.16,.26,.28)
    return s.mix([0,.168,.111,.156][stem],1.53)


def warden(stem):
    # F4: Injunction. The security clock becomes a 3+3+2 chase in C minor.
    s = Studio(40 if stem==1 else 8,140,5440+stem)
    roots = [36,35,34,33,32,38,31,31]
    chords = [(48,55,62,63),(47,55,60,63),(46,53,60,62),(45,54,60,63),
              (44,51,55,60),(50,53,56,60),(43,50,53,60),(43,53,56,59)]
    for i in range(s.bars):
        group,bar = divmod(i,8)
        b = i*4
        chord = chords[bar]
        if stem==1:
            light = group==2 and bar<5
            s.chord('bow',chord,b,3.96,.14,-.035,.34,.6,.028)
            s.note('bass',roots[bar],b,1.98,.54,wet=.09)
            if not light:
                for j,t in enumerate((0,1.5,2.5) if i%2==0 else (0,1.5,3,3.5)):
                    s.hit('tom',b+t,.54 if j==0 else .39,.23 if j==0 else -.34,.42)
                    s.hit('low',b+t,.6 if j==0 else .31,wet=.11)
                    s.note('pizz',chord[1],b+t,.47,.29,.08,.23)
                s.hit('anvil',b+2,.16,.25,.41)
                s.hit('hit',b+2.01,.23,-.1,.39)
                if i%2==1:
                    s.hit('snare',b+3.75,.147,-.32,.37)
                if bar==0:
                    s.hit('crash',b,.19,-.37,.5)
            if bar==7:
                s.hit('swell',b+4-1.6/s.beat,.195,-.06,.53)
            for j in range(8):
                s.hit('tick' if j%2==0 else 'rim',b+j*.5,.116 if j%2==0 else .047,
                      .55 if j%2==0 else -.49,.36,.001)
            if bar==0 and group!=3:
                phrase = [(0,63,.54,.88),(.75,67,.56,.95),(1.5,62,.32,.87),(2,60,1.5,.94),
                          (4,59,1.35,.96),(5.5,63,1.1,.93),(7,67,.49,.79)]
                melody(s,'air' if light else 'reed',b,phrase,.297,.12,.43,.21)
            if bar>1 and group!=0:
                for j,t in enumerate((.5,1.5,2.25,3)):
                    s.note('pizz',chord[3-j]+12,b+t,.62,.227,.28,.4,.26)
        elif stem==2:
            for j,t in enumerate((0,.75,1,1.5,2.25,2.75,3,3.5)):
                s.note('bow',chord[(j+1)%4]+12,b+t,.31,.142,.38 if j%2 else -.34,.25)
                s.hit('rim',b+t,.153 if j in (0,3,6) else .067,-.18,.27)
                if j in (0,3,6):
                    s.hit('open',b+t,.138,.3,.14)
            s.hit('swish',b+1.53,.103,.08,.41)
        else:
            for t in (0,1.5,3):
                s.chord('reed',chord[1:],b+t,.85,.155,-.07,.31,.36)
            s.note('drive',roots[bar],b+2,.64,.31,.03,.18)
            for j in range(8):
                s.hit('snare',b+j*.5,.25 if j in (2,6) else .071,.21,.14)
                if j%2==1:
                    s.hit('panel',b+j*.5,.095,-.38,.22)
            if i%2==1:
                s.hit('crash',b,.135,.17,.39)
    return s.mix([0,.163,.126,.159][stem],1.87)
