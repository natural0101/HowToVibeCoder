import sys,importlib.util,json
from pathlib import Path
root=Path(__file__).parents[1]
path,label=sys.argv[sys.argv.index('--')+1:]
path=Path(path).resolve();out=root/'evidence'/label;out.mkdir(parents=True,exist_ok=True)
spec=importlib.util.spec_from_file_location('reference',root/'scripts/audit_reference.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
m.OUT_DIR=str(out)
report=m.inspect_and_render(path.stem,str(path),True)
(out/(path.stem+'_metrics.json')).write_text(json.dumps(report,indent=2),encoding='utf-8')
print('AUDIT_FINISHED',path.stem,label)
