"""Portable stdlib-only regression check for the Russian belt friendly-fire text repair."""
from pathlib import Path
import argparse
import json
import re

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--repo', type=Path, default=Path(__file__).resolve().parents[3])
args = parser.parse_args()
source = (args.repo / 'Assets/Scripts/Runtime/Player/WeaponSystem.cs').read_text(encoding='utf-8-sig')
pattern = r'LocalizationDB\.FormatT\("([^"\n]*)", "Comedy friendly-fire on \{0\}!", partner\.DisplayName\)'
matches = re.findall(pattern, source)
assert len(matches) == 1, 'Expected exactly one belt-friendly-fire localization call'
expected = 'Дружественный шлепок по {0}!'
assert matches[0] == expected, 'Russian localization key differs or contains mojibake'
assert matches[0].format('QA') == 'Дружественный шлепок по QA!', 'Russian placeholder formatting changed'
assert 'crack — hand stays high' in source and 'corner — NO twisted' in source, 'Original comment punctuation not restored'
print(json.dumps({
    'status': 'PASS',
    'checks': 4,
    'scope': 'Exact Russian localization key, unique call, placeholder formatting and two restored comments; no native launch or gameplay tests.'
}))
