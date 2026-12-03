"""Read-only provenance and scene/source audit for root's exact-release phase."""
from pathlib import Path
import hashlib, importlib.util, json, os, sys
from finale_contract import ASSEMBLY_SHA, EXE_SHA, PARENT_SHA, before_exit, WAYPOINTS

HERE = Path(__file__).resolve().parent
WORK = Path('D:/Codex/2026-11-30/x20/work')
REPO = Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
EXE = Path(os.environ['LOCALAPPDATA']) / 'Programs/HowToVibeCoderDevelopment/HowToVibeCoder.exe'

def sha(path): return hashlib.sha256(Path(path).read_bytes()).hexdigest()

def inspect():
    spec = importlib.util.spec_from_file_location('parent_gates', HERE.parent / 'standalone_campaign_gates_134233/parent_gates.py')
    module = importlib.util.module_from_spec(spec); spec.loader.exec_module(module)
    parent = module.validate('finale_continuous_passage')
    if parent['checkpoint_sha256'] != PARENT_SHA: raise ValueError('Parent drift')
    data = json.loads(Path(parent['checkpoint']).read_bytes()); before_exit(data, data, 0)
    managed = EXE.parent / 'HowToVibeCoder_Data/Managed'
    if sha(EXE) != EXE_SHA or sha(managed / 'Assembly-CSharp.dll') != ASSEMBLY_SHA:
        raise ValueError('Exact stable release changed: rebase acceptance deliberately')
    if (managed / 'Unity.Pipeline.dll').exists(): raise ValueError('Unexpected runtime pipeline')
    boot = (EXE.parent / 'HowToVibeCoder_Data/boot.config').read_text()
    if 'player-connection-debug=1' in boot: raise ValueError('Development player')
    paths = ['Assets/Scripts/Runtime/Floor4/Floor4Director.cs',
             'Assets/Scripts/Runtime/Floor4/Floor4Station.cs',
             'Assets/Scripts/Runtime/Narrative/LunEmergencyExitPresentation.cs',
             'Assets/Scripts/Runtime/Core/GameSaveSystem.cs',
             'Assets/Scripts/Runtime/Player/PlayerFPSController.cs',
             'Assets/Scripts/Runtime/UI/GameUIManager.cs',
             'Assets/Scripts/Runtime/UI/FrameBudgetController.cs', 'Assets/Scenes/Floor4_Security.unity']
    return {'status': 'READ_ONLY_PREFLIGHT_PASS', 'exe': str(EXE), 'exe_sha256': EXE_SHA,
            'assembly_sha256': ASSEMBLY_SHA, 'parent': parent, 'source_sha256': {p: sha(REPO / p) for p in paths},
            'route_hints': WAYPOINTS, 'native_focus': 'NOT_TESTED', 'live_route': 'NOT_RUN',
            'frame_cap': 'Current exact release: 60 Playing, 30 menu, 15 unfocused; HTVC_AGENT_REVIEW only caps Editor',
            'scope': 'Targeted F4 postboss-to-finale exact-release route, not full four-floor campaign'}

if __name__ == '__main__': print(json.dumps(inspect(), indent=2))
