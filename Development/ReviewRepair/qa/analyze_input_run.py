"""Summarize actual recorded input-run evidence; never infer a pass from process exit."""
from pathlib import Path
import argparse
import csv
import json
import math

parser = argparse.ArgumentParser()
parser.add_argument('run', type=Path)
args = parser.parse_args()
report = json.loads((args.run / 'campaign-input-report.json').read_text(encoding='utf-8-sig'))
groups = {}
frames = 0
with (args.run / 'frames.csv').open(encoding='utf-8-sig', newline='') as stream:
    for row in csv.DictReader(stream):
        frames += 1
        if row.get('planning') == '1' or row['screen'] != 'Playing':
            continue
        ms = float(row['frame_ms'])
        if math.isfinite(ms) and ms > 0:
            groups.setdefault(row['floor'], []).append(ms)

def percentile(values, ratio):
    values = sorted(values)
    return round(values[min(len(values) - 1, int((len(values) - 1) * ratio))], 3)

shots = [p for p in report.get('screenshots', []) if Path(p).is_file()]
checks = {
    'driver_pass': report.get('status') == 'PASS',
    'sequential_four_floors': report.get('floorTransitions') == [1, 2, 3, 4],
    'all_twelve_stages': len(report.get('stages', [])) == 12 and all(s['result'] == 'PASS' for s in report['stages']),
    'real_weapon_events': report.get('shots', 0) > 0,
    'recorded_earned_cash': len(report.get('cashAwards', [])) > 0,
    'no_runtime_errors': not report.get('errors'),
    'screenshots_exist': bool(shots),
    'frame_trace_exists': frames > 0,
}
summary = {
    'status': 'PASS_REQUIRES_VISUAL_REVIEW' if all(checks.values()) else 'INCOMPLETE_OR_FAILED',
    'checks': checks, 'driver_status': report.get('status'), 'failure': report.get('failure'),
    'current_stage': report.get('stage'), 'frames': frames, 'elapsed_seconds': report.get('elapsed'),
    'screenshots_on_disk': shots,
    'frametimes_ms_excluding_planning_and_menus': {
        floor: {'samples': len(v), 'p50': percentile(v, .5), 'p95': percentile(v, .95), 'p99': percentile(v, .99), 'max': round(max(v), 3)}
        for floor, v in groups.items()
    },
    'performance_limit': 'Input-run diagnostics include QA driver and logging overhead. This is not a clean player performance certification.',
}
(args.run / 'analysis.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
print(json.dumps(summary, indent=2))
raise SystemExit(0 if all(checks.values()) else 1)
