"""Read-only genuine-parent gates for future root-owned exact release acceptance."""
from pathlib import Path
import json,hashlib
P=Path('C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-continuation-campaign')
PURPOSES={
 'f2_station_denial':('093303','b0840fe4617192e7094cf878e8f41dbbf6b1ba55bf64d4e0c41a5cdf3e2ee1a9'),
 'f3_station_denial':('103329','9d5b1a85c60b4e8e8da1016f753c5ab7204bdaa11511bcf6d60b35538f7c05b1'),
 'f4_station_denial':('120841','1df66fd2a9c7f6a95e3f2970865d3f0370a73618a6f1783de4443c6fd912aff8'),
 'finale_continuous_passage':('124825','958987915dcbd35a705f6e938ada53903d545c7f22ee69f4dde89da86185011c'),
 'lift_panel':('125705','5294867d5433eb878e4353f1bafc39477ff5b81d65651f78261f27745b2d59a1'),
 'already_entered_exit_resume_only':('121658','bc25e3ef2fc79bff8081d67a3acea7c42bb27b55630cd76d5cc5ee64a24483d5'),
}
def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()
def validate(purpose,report_path=None):
 if purpose not in PURPOSES:raise ValueError('Unknown acceptance purpose')
 stamp,expected=PURPOSES[purpose]
 report_path=Path(report_path) if report_path else P/f'20261203_{stamp}/campaign-input-report.json'
 r=json.loads(report_path.read_text(encoding='utf-8-sig'))
 if r.get('status')!='CHECKPOINT_SAVED' or not r.get('resumeStateMatched') or r.get('errors') or not r.get('checkpointPath'):raise ValueError('Requires successful strict-native authored checkpoint')
 cp=Path(r['checkpointPath']);digest=sha(cp)
 if digest!=r.get('checkpointSha256') or digest!=expected:raise ValueError('Wrong, changed or ineligible parent for this purpose')
 s=json.loads(cp.read_bytes());floor=s.get('CurrentFloor');u=s.get('Floor2') if floor==2 else json.loads(s.get('UpperFloorProgress') or '{}');boss=u.get('Boss') or {}
 if u.get('Finished') or s.get('PlayerHp',0)<=0:raise ValueError('Requires living player before floor completion')
 if purpose=='f2_station_denial':
  valid=floor==2 and boss.get('Active') and not boss.get('Defeated') and boss.get('Health',0)>0 and 0<s['PlayerHp']<100 and s.get('CoffeeCharges',0)>0
 elif purpose=='f3_station_denial':
  valid=floor==3 and not boss.get('Active') and not boss.get('Defeated') and u.get('FeedOnline') and u.get('PowerOnline') and u.get('CoolingMask',0)&7==7 and s.get('CoffeeCharges',0)>0
 elif purpose=='f4_station_denial':
  valid=floor==4 and boss.get('Active') and not boss.get('Defeated') and boss.get('Health',0)>0 and u.get('LeaksSealed') and u.get('IdentityVerified') and u.get('LaserMask',0)&7==7 and s.get('CoffeeCharges',0)>0
 elif purpose=='finale_continuous_passage':
  valid=floor==4 and boss.get('Defeated') and not boss.get('Active') and u.get('Verdict')==0 and s.get('StoryBeatsMask',0)&2048==0 and s['PlayerPos']['z']>-20
 elif purpose=='lift_panel':
  valid=floor==2 and boss.get('Defeated') and not boss.get('Active') and u.get('Verdict')==1
 else:
  valid=floor==4 and boss.get('Defeated') and not boss.get('Active') and u.get('Verdict')==1 and s.get('StoryBeatsMask',0)&2048!=0 and s['PlayerPos']['z']<-23.5
 if not valid:raise ValueError('Authored state is unsuitable for requested route')
 return {'purpose':purpose,'report':str(report_path),'report_sha256':sha(report_path),'checkpoint':str(cp),'checkpoint_sha256':digest,'floor':floor,'hp':s['PlayerHp'],'charges':s['CoffeeCharges'],'cash':s['Cash'],'owned_weapons_mask':s['OwnedWeaponsMask'],'position':s['PlayerPos'],'boss_active':boss['Active'],'boss_defeated':boss['Defeated'],'boss_health':boss['Health'],'verdict':u.get('Verdict'),'finished':u['Finished'],'exit_opened':bool(s.get('StoryBeatsMask',0)&2048),'claim_scope':'targeted genuine checkpoint route; not continuous standalone campaign'}
if __name__=='__main__':
 import argparse
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('purpose',choices=PURPOSES);p.add_argument('--report',type=Path);a=p.parse_args();print(json.dumps(validate(a.purpose,a.report),ensure_ascii=True,indent=2))
