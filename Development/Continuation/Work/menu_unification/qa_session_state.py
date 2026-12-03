"""Preserve this game's exact local state around the owned live QA session."""
import pickle
import sys
from pathlib import Path
from smoke_standalone import registry_snapshot, restore_registry, SAVE_FILES, existing_players

SAVE_FILES = [*SAVE_FILES, SAVE_FILES[0].parent / 'character.json']
state_file = Path(__file__).with_name('qa-session-state.pickle')
editor_key = r'Software\Unity\UnityEditor\EntropicStudio\How to Vibe Coder'
if sys.argv[1] == 'snapshot':
    if existing_players():
        raise RuntimeError('A standalone player is using the state')
    if state_file.exists():
        raise RuntimeError('An un-restored QA snapshot already exists')
    state = (registry_snapshot(), registry_snapshot(editor_key),
             {str(p): p.read_bytes() if p.exists() else None for p in SAVE_FILES})
    state_file.write_bytes(pickle.dumps(state))
    print('QA state snapshot saved')
elif sys.argv[1] == 'restore':
    if existing_players():
        raise RuntimeError('A standalone player is using the state')
    prefs, editor_prefs, saves = pickle.loads(state_file.read_bytes())
    restore_registry(prefs)
    restore_registry(editor_prefs, editor_key)
    for path, data in saves.items():
        p = Path(path)
        if data is None:
            p.unlink(missing_ok=True)
        elif not p.exists() or p.read_bytes() != data:
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes(data)
    assert registry_snapshot() == prefs
    assert registry_snapshot(editor_key) == editor_prefs
    assert all((Path(p).read_bytes() if Path(p).exists() else None) == data for p, data in saves.items())
    state_file.rename(state_file.with_suffix('.restored.pickle'))
    print('QA preferences and saves restored exactly')
else:
    raise ValueError('snapshot or restore required')
