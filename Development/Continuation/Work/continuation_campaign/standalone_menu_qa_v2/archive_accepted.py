"""Verify exact player receipts and freeze a scoped source/text-only archive."""
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
from PIL import Image

HERE = Path(__file__).resolve().parent
REPO = Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
DEST = REPO / 'Development/Continuation/Work/continuation_campaign/standalone_menu_qa_v2'
BASE = Path(os.environ['TEMP']) / 'teamon-codex-artifacts/vibecoder-standalone-menu-suite'
RUNS = [('1920x1080', '20261203_143620_36d7bcb8'), ('1280x720', '20261203_143729_35ae6a96')]
EXPECTED_ASSEMBLY = '4592bad6a1954bd246ae97210954dbf33a9f2a323fb2668a06fdc0a9b544c4a6'
NAMES = ['StandaloneMenuReview.cs', 'run_menu_review.py', 'check_candidate.py', 'check_capture_gate.py',
         'check_guards.py', 'README.md', 'checks.json', 'capture-gate-checks.json', 'preservation.json',
         'candidate_P.log', 'archive_accepted.py']
def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def write_json(path, value): path.write_text(json.dumps(value, indent=2, ensure_ascii=False), encoding='utf-8')
route = json.loads((HERE / 'checks.json').read_text())['route']
assert len(route) == len(set(route)) == 25
assert sha(HERE / 'StandaloneMenuReview.cs') == sha(REPO / 'Assets/Scripts/Runtime/QA/StandaloneMenuReview.cs')
assert not DEST.exists(), 'This archive is immutable; choose a sibling for additions'
accepted = []
copies = []
for resolution, stamp in RUNS:
    folder = BASE / stamp
    d = json.loads((folder / 'driver-receipt.json').read_text())
    m = json.loads((folder / 'menu-review.json').read_text())
    assert d['status'] == m['status'] == 'CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING'
    assert d['nativeExitCode'] == 0 and not d.get('forcedTermination', False)
    for key in ['ownedProcessExited', 'payloadUnchanged', 'prefsRestored', 'editorPrefsRestored', 'savesAndCharacterRestored']: assert d[key] is True, key
    assert d['errors'] == d['crashMarkers'] == d['exceptionMarkers'] == []
    assert m['error'] == '' and d['resolution'] == resolution
    assert [row['name'] for row in m['rows']] == route
    assert d['payloadBefore']['HowToVibeCoder_Data/Managed/Assembly-CSharp.dll']['sha256'] == EXPECTED_ASSEMBLY
    assert [row['name'] for row in d['screenshots']] == route
    screen_metadata = {row['name']: row for row in d['screenshots']}
    expected_size = tuple(map(int, resolution.split('x')))
    for row in m['rows']:
        path = Path(row['screenshot'])
        assert path.resolve().parent == folder.resolve()
        assert path.name == row['name'] + '.png'
        assert sha(path) == screen_metadata[row['name']]['sha256']
        assert path.stat().st_size == screen_metadata[row['name']]['bytes']
        with Image.open(path) as im: assert im.size == expected_size; im.verify()
        assert row['captureAttempts'] in (1, 2)
        assert 0 < row['captureWaitSeconds'] <= 5
        assert row['completedFrame'] > row['requestedFrame']
        assert row['captureIdentity'] and (row['width'], row['height']) == expected_size
    log = (folder / 'Player.log').read_text(encoding='utf-8-sig', errors='replace')
    assert '[MenuReview] CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING' in log
    assert '[MenuReview] FAIL' not in log
    accepted.append({'run': stamp, 'resolution': resolution, 'rows': len(m['rows']), 'nativeExitCode': 0,
        'ownedProcessExited': True, 'payloadUnchanged': True, 'exactStateRestored': True,
        'maximumCaptureWaitSeconds': max(r['captureWaitSeconds'] for r in m['rows']),
        'maximumCaptureAttempts': max(r['captureAttempts'] for r in m['rows']),
        'elapsedSeconds': d['elapsedSeconds'], 'driverReceiptSha256': sha(folder / 'driver-receipt.json'),
        'menuReceiptSha256': sha(folder / 'menu-review.json'), 'screenshotsVerified': 25,
        'sourceRuntimeStatusPreserved': m['status']})
    copies.extend((folder / name, Path('receipts') / resolution / name) for name in ['driver-receipt.json', 'menu-review.json', 'Player.log'])

old = BASE / '20261203_142740_0e97b033'
od = json.loads((old / 'driver-receipt.json').read_text())
om = json.loads((old / 'menu-review.json').read_text())
assert od['nativeExitCode'] == 12 and om['status'] == 'FAIL' and len(om['rows']) == 11
late = old / 'playing_fixture.png'
late_delta = (late.stat().st_mtime_ns - (old / 'menu-review.json').stat().st_mtime_ns) / 1e6
assert late_delta > 0
v1_failure = {'status': 'FAIL_PRESERVED', 'run': old.name, 'nativeExitCode': od['nativeExitCode'],
    'completedRows': len(om['rows']), 'error': om['error'],
    'prefsRestored': od['prefsRestored'], 'editorPrefsRestored': od['editorPrefsRestored'],
    'savesAndCharacterRestored': od['savesAndCharacterRestored'],
    'payloadUnchanged': od.get('payloadUnchanged'),
    'payloadUnchangedNote': 'Not recorded by v1 driver after nonzero exit; do not infer true.',
    'latePng': {'name': late.name, 'bytes': late.stat().st_size, 'sha256': sha(late),
                'millisecondsAfterFailReceipt': late_delta,
                'writeUtc': datetime.fromtimestamp(late.stat().st_mtime, timezone.utc).isoformat(),
                'failReceiptWriteUtc': datetime.fromtimestamp((old / 'menu-review.json').stat().st_mtime, timezone.utc).isoformat(),
                'pixelsViewedByWorker': True, 'observedContent': 'Actual Playing state with F1 HUD; no blank frame.'},
    'originalDriverReceiptSha256': sha(old / 'driver-receipt.json'), 'originalMenuReceiptSha256': sha(old / 'menu-review.json'),
    'cause': 'v1 checked asynchronous screenshot completion after0.3seconds/3frames and exited66ms before the fullPNG was written.'}

build_log = HERE.parents[1] / 'live-editor.log'
build_text = build_log.read_text(encoding='utf-8-sig', errors='replace')
build_line = [line for line in build_text.splitlines() if '[WindowsBuildPipeline] BUILD SUCCEEDED:' in line][-1]
assert '50,5s' in build_line or '50.5s' in build_line
build = {'observedBuildSuccessLine': build_line, 'logSha256': sha(build_log),
         'rootReportedOwnedEditorPid': 128848, 'rootReportedNativeExitCode': 0,
         'rootReportedExactOwnerStateRestore': True, 'note': 'Build success observed in log; native exit and restore separately reported by root.'}
summary = {'status': 'EXACT_PLAYER_MENU_CALLBACK_PASS_ROOT_SCOPED_VISUAL_PASS_INSTALLER_OPEN',
    'createdUtc': datetime.now(timezone.utc).isoformat(), 'qaSourceSha256': sha(HERE / 'StandaloneMenuReview.cs'),
    'assemblySha256': EXPECTED_ASSEMBLY, 'runs': accepted, 'build': build,
    'visualAcceptance': {'reviewer': 'root', 'basis': 'Parent acceptance message after personally viewing fresh rendered frames',
        '1080p': 'All-state overview plus key full-size views reviewed.',
        '720p': 'MainMenu, all4settings, bothwardrobe, Pause, all4pause-settings, bothpause-wardrobe, Playing and back-to-main full-size reviewed.',
        'finding': 'Fonts/layout scopedPASS. 720p fine print is small, not missing.',
        'ownerAcceptance': 'Not claimed'},
    'limits': ['Native pointer/keyboard input untested.', 'Playing/Pause entry remains explicit fixture.',
               'Settings value mutation, other gameplay menus and full campaign are not covered.',
               'Installed-player and refreshed installer acceptance remain open. ISCC packaging in progress at archive time.',
               'No broad game/character/scene artistic or performance acceptance inferred.'],
    'historicalReceiptPolicy': 'Original v1FAIL and v2 runtime VISUAL_REVIEW_PENDING statuses preserved; rootvisual acceptance recorded separately.',
    'archivePolicy': 'Source, compile/check JSON, player logs and receipts only; noPNG, saves, registry snapshots, executable/DLL/PDB/RSP or testfixtures.'}

DEST.mkdir(parents=True)
origin = {}
for name in NAMES:
    path = DEST / name; path.write_bytes((HERE / name).read_bytes()); origin[path] = str(HERE / name)
for source, relative in copies:
    path = DEST / relative; path.parent.mkdir(parents=True, exist_ok=True); path.write_bytes(source.read_bytes()); origin[path] = str(source)
for name, data in [('ACCEPTANCE.json', summary), ('V1_FAILURE_METADATA.json', v1_failure)]:
    path = DEST / name; write_json(path, data); origin[path] = 'Generated from verified evidence and explicit root visual acceptance'
text = '''# Scoped exact-player menu acceptance

The exact new player completed25callback/render states at1920x1080 and1280x720. Both native exits were0, process cleanup and unchanged payload verified, and product prefs, Editor prefs, saves and character restored exactly. All50canonicalPNG hashes and dimensions were rechecked; images remain in TEMP only.

Root personally reviewed the fresh screenshots and accepted the scoped fonts/layout. At720p fine print is small, not absent. Original runtime receipts still say VISUAL_REVIEW_PENDING; this separate rootvisual acceptance does not rewrite them. The v1 failed run remains failed; its PNG arrived after the premature check.

This does not prove native mouse/keyboard input, settings value changes, other gameplay menus, full campaign, performance or general artistic readiness. Playing/Pause entry uses declared fixtures. Refreshed installer packaging was in progress; installed-player and installer acceptance remain open.

ACCEPTANCE.json records exact fingerprints, observed build-log evidence, rootreported exit/restore and visual scope separately. V1_FAILURE_METADATA.json retains the failed run without media or user state. Candidate README/checks retain their original pre-live wording as historical preparation receipts.
'''
path = DEST / 'ACCEPTANCE.md'; path.write_text(text, encoding='utf-8'); origin[path] = 'Generated acceptance scope'
path = DEST / '.gitattributes'; path.write_bytes(b'* -text\n**/* -text\n'); origin[path] = 'Generated byte-preservation rules'
files = []
for path in sorted(DEST.rglob('*')):
    if not path.is_file(): continue
    assert path.suffix.lower() not in ['.png','.jpg','.pickle','.dll','.pdb','.rsp','.exe'], path
    data = path.read_bytes(); relative = path.relative_to(REPO).as_posix()
    raw = subprocess.check_output(['git','hash-object','--no-filters','--stdin'],input=data,cwd=REPO)
    filtered = subprocess.check_output(['git','hash-object','--path='+relative,'--stdin'],input=data,cwd=REPO)
    assert raw == filtered, path
    files.append({'path':relative,'sha256':hashlib.sha256(data).hexdigest(),'bytes':len(data),'source':origin[path]})
manifest = {'status':'COMMIT_READY_NOT_STAGED','createdUtc':datetime.now(timezone.utc).isoformat(),
    'files':files,'git_exact_bytes':True,'include_manifest_itself':(DEST/'commit_ready_manifest.json').relative_to(REPO).as_posix(),
    'scope':summary['status'],'mediaOrRecoverySnapshotsArchived':False,'installerAcceptance':'OPEN'}
path = DEST / 'commit_ready_manifest.json'; write_json(path,manifest)
data=path.read_bytes();relative=path.relative_to(REPO).as_posix()
assert subprocess.check_output(['git','hash-object','--no-filters','--stdin'],input=data,cwd=REPO)==subprocess.check_output(['git','hash-object','--path='+relative,'--stdin'],input=data,cwd=REPO)
subprocess.run(['git','-c','core.whitespace=cr-at-eol','diff','--check'],cwd=REPO,check=True,timeout=30)
print(json.dumps({'status':summary['status'],'filesPlusManifest':len(files)+1,'archiveBytes':sum(f['bytes'] for f in files)+len(data),'manifest':str(path),'runs':accepted}))
