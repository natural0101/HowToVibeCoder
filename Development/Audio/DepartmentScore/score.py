"""Original office music masters. Usage: python score.py <cue> <output folder>."""
import sys
from pathlib import Path
from functools import partial
import floors
import battle
from foley import effects
from studio import write

cues = {'queue': floors.personnel, 'clearing': floors.exchange, 'signature': floors.security}
for name,compose in [('agent',battle.agent),('review',battle.review),
                     ('leviathan',battle.leviathan),('warden',battle.warden)]:
    if name!='agent':
        cues[name] = partial(compose,1)
    for number in [2,3]:
        cues[name+'_p'+str(number)] = partial(compose,number)

if __name__ == '__main__':
    cue = sys.argv[1]
    render = effects[cue] if cue in effects else cues[cue]
    output = Path(sys.argv[2]) / (('' if cue in effects else 'music_')+cue+'.wav')
    if output.exists():
        raise FileExistsError(output)
    write(output,render())
