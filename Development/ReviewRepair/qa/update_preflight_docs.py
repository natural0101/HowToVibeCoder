from pathlib import Path
import json,hashlib,datetime
base=Path(__file__).parent
p=base/'README.md'
s=p.read_text(encoding='utf-8-sig').replace('.csx','.cs')
s=s.replace('creates `launch-full-run.cs`, `status.cs`, `stop.cs`,', 'creates `launch-full-run.cs`, `status.cs`, `stop.cs` (the CLI `--file` accepts `.cs`, not `.csx`),')
s=s.replace('Global limit is two hours.', 'Global wall-clock limit is two hours. Pause and Settings send neutral input and suspend the driver’s coroutine and local deadlines; the operator resumes through the normal game UI. The global wall limit continues during pauses.')
s=s.replace('movement, looking, interaction, weapon selection, fire, reload, jump, coffee and soldering use', 'movement, looking, interaction, weapon selection, fire, reload, jump, coffee and soldering use')
s += '''

## Preflight repairs after GP006 integration

- Launch requires the actual Floor1_Entropic scene, a fresh menu, all four loadable
  campaign scenes and GP006 API/enums for the default flow. Exactly one initial
  Btn_Play callback is allowed; later callbacks are prohibited by the static audit.
- Gameplay mouse fire and movement are gated to Playing outside the lift. Modal
  transitions cannot convert a held Uzi trigger into a UI click. UI click holds are
  bound to the exact screen where the click began.
- Pause/Settings send neutral input and suspend the driver’s own virtual deadline
  clock, without changing Time.timeScale or any game state. Normal game time and
  real wall time are never overwritten. The CSV fire column records injected fire.
- F1 second stair flight reaches its full-height top before turning into the office.
  Every waypoint verifies actual floor height; the driver never repairs the pose.
- F4 staircase entrances and upper galleries use collision/ground-tested grid
  routes. Only the authored stair flight itself uses sequential walking waypoints.
  Automatic combat jumping is suppressed while walking stairs or using cryo valves.
- Hidden boss entrance colliders are waited on rather than treated as unreachable.
  A camera-off employee who hides again is revealed through a real ring-light E
  interaction; moving employees trigger fresh line-of-sight navigation.
- Every lift arrival verifies a new scene handle and the expected canonical scene.

These are static/source checks and offline compilation only. Live route, UI hit
testing, enemy tactics and player survival still require the root-owned full run.
Use the fresh `.cs` scripts. Old `.csx` files are archived under backup_preflight.
'''
p.write_text(s,encoding='utf-8')
for path in base.glob('*.csx'):
    dest=base/'backup_preflight'/path.name
    if not dest.exists():path.rename(dest)
report={
 'created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),
 'status':'STATIC_READY_LIVE_RUN_REQUIRED',
 'source_sha256':hashlib.sha256((base/'FullCampaignInputDriver.cs').read_bytes()).hexdigest(),
 'runtime_changes':False,'unity_launched':False,
 'checks':[
  'Canonical four scene names match scene builders and lift code',
  'Btn_Play, CatalogTab_0, CatalogItem_0/2/3/5, Purchase, CloseShop, DossierOpt1 and finale button names match current GameUIManager',
  'Eyecatch and all eight comic panels advance through Space input; no SetScreen call',
  'F1 net15 + solder90 + Uzi280 + keycard1000 derive purchases from actual catalog',
  'F3 GP006: three fuses, power, valves1/2/0, ExchangeFeed confirmation',
  'F4 GP006: AuditTerminal0/1/2, EvidenceReplay, two BiometricKey, Polygraph, LaserNode0/1/2',
  'F1 authored stairs and F4 staircase/gallery coordinates checked against current builder geometry',
  'Neutral pause input and suspended driver deadlines; no Time assignments',
  'No direct pose/movement/damage/inventory/progression/AI writes; sole guarded initial button exception',
  'Runtime and Editor Roslyn compile PASS',
 ],
 'live_unknowns':['UI pointer hit testing at current window scale','Collision navigation against rebuilt GLB geometry','Combat survival and moving-target tactics','Input pipeline delivery under current Editor/Player focus state'],
}
(base/'preflight_report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(report['status'])
