"""Pure acceptance contract. No launch, input, registry or save writes."""
import math

ASSEMBLY_SHA = '4592bad6a1954bd246ae97210954dbf33a9f2a323fb2668a06fdc0a9b544c4a6'
EXE_SHA = 'a93ec78b3c8e85f0d24494b2c5d5697b385d3ce31cba8d1481c18262044b8eb5'
PARENT_SHA = '958987915dcbd35a705f6e938ada53903d545c7f22ee69f4dde89da86185011c'
# Historical actual traversed samples, reversed from postboss coffee route,
# then the successful 121658 verdict approach. They are route hints, not new proof.
WAYPOINTS = [(13.664, -3.269), (10.360, -5.616), (7.810, -8.439),
             (7.740, -9.562), (3.080, -14.020), (-2.115, -19.817)]

def require(condition, message):
    if not condition: raise ValueError(message)

def upper(state):
    import json
    return json.loads(state['UpperFloorProgress'])

def delta_angle(target, actual):
    return (target - actual + 180) % 360 - 180

def pose(state):
    p = state['PlayerPos']
    values = (p['x'], p['y'], p['z'], state['PlayerYaw'], state['PlayerPitch'])
    require(all(math.isfinite(v) for v in values), 'Nonfinite authored pose')
    return values

def base(state, parent):
    require(state['CurrentFloor'] == 4 and state['SceneName'] == 'Floor4_Security', 'Wrong floor')
    require(state['OwnedWeaponsMask'] == parent['OwnedWeaponsMask'], 'Inventory drift')
    require(state['PlayerHp'] == parent['PlayerHp'], 'Unexpected damage/knockout')
    require(state['CoffeeCharges'] == parent['CoffeeCharges'], 'Unexpected coffee use')
    require(upper(state)['Boss']['Defeated'] and not upper(state)['Boss']['Active'], 'Wrong boss state')
    pose(state)

def before_exit(state, parent, verdict):
    base(state, parent)
    require(upper(state)['Verdict'] == verdict, 'Wrong verdict')
    require(not upper(state)['Finished'], 'Premature finish')
    require(not state['StoryBeatsMask'] & 2048, 'Exit already open')
    require(state['Cash'] == parent['Cash'] + (1800 if verdict else 0), 'Wrong one-time award')

def final_save(state, parent):
    base(state, parent)
    require(upper(state)['Finished'] and upper(state)['Verdict'] == 1, 'Missing completed verdict')
    require(state['StoryBeatsMask'] & 2048, 'Door did not record opened')
    require(state['Cash'] == parent['Cash'] + 1800, 'Final cash changed')
    x, y, z, _, _ = pose(state)
    require(abs(x) < 1.15 and -27.3 < z < -23.55 and y < 2, 'No authored physical passage pose')

def aim(state, x, y, z):
    px, py, pz, yaw, pitch = pose(state)
    dx, dz = x - px, z - pz
    target_yaw = math.degrees(math.atan2(dx, dz)) % 360
    target_pitch = math.degrees(math.atan2(py + 1.66 - y, math.hypot(dx, dz)))
    return delta_angle(target_yaw, yaw), target_pitch - pitch
