from pathlib import Path
import json,hashlib

def validate_active_f4_parent(report_path):
    report_path=Path(report_path).resolve();report=json.loads(report_path.read_text(encoding='utf-8-sig'))
    if report.get('status')!='CHECKPOINT_SAVED' or not report.get('checkpointPath') or not report.get('checkpointSha256'):
        raise ValueError('F4 healing requires a successful authored checkpoint report')
    checkpoint=Path(report['checkpointPath']).resolve();data=checkpoint.read_bytes();digest=hashlib.sha256(data).hexdigest()
    if digest!=report['checkpointSha256']:raise ValueError('F4 parent report and checkpoint hashes differ')
    if digest!='1df66fd2a9c7f6a95e3f2970865d3f0370a73618a6f1783de4443c6fd912aff8':raise ValueError('Frozen F4 healing requires exact genuine120841 parent')
    saved=json.loads(data);upper=json.loads(saved['UpperFloorProgress']);boss=upper.get('Boss') or {}
    if saved.get('CurrentFloor')!=4:raise ValueError('F4 healing parent is on a different floor')
    if not boss.get('Active') or boss.get('Defeated') or boss.get('Health',0)<=0 or upper.get('Finished'):
        raise ValueError('F4 healing requires an actual active undefeated boss checkpoint')
    if not upper.get('LeaksSealed') or not upper.get('IdentityVerified') or upper.get('LaserMask',0)&7!=7:
        raise ValueError('F4 active boss parent lacks native completed prerequisites')
    if saved.get('CoffeeCharges',0)<1 or saved.get('PlayerHp',0)<=0:
        raise ValueError('F4 healing needs a surviving player and a genuine carried coffee charge')
    return {'parent_report':str(report_path),'parent_checkpoint_sha256':digest,'boss_active':True,'floor':4,'player_hp':saved['PlayerHp'],'coffee_charges':saved['CoffeeCharges'],'position':saved['PlayerPos']}
