"""Numerical proposal only. No mesh/source/payload changes and no rendering."""
from pathlib import Path
import json,ast,numpy as np
D=Path(__file__).parent;O=D.parent
c=json.loads((O/'hero_garment_v17/candidate_neck27/normal_field_coefficients.json').read_text());zs=np.array(c['z']);coefs=np.array(c['coefficients']);slopes=np.array(c['heightSlopes']);center=np.array([0.,.021])
t=ast.parse((O/'hero_garment_v17/finish_neck27.py').read_text());exec(compile(ast.Module(body=[n for n in t.body if isinstance(n,ast.FunctionDef) and n.name in ('basis','deriv','field')],type_ignores=[]),'field27','exec'))
def smooth(x):
 x=np.clip(x,0,1);return x*x*(3-2*x)
def proposal(p,old=None):
 p=np.asarray(p);z=p[:,2];a=np.arctan2(p[:,0],p[:,1]-.021)
 lo=p.copy();hi=p.copy();lo[:,2]=1.455;hi[:,2]=1.515
 t=np.clip((z-1.455)/.060,0,1);n=field(lo)*(1-t[:,None])+field(hi)*t[:,None];n/=np.linalg.norm(n,axis=1)[:,None]
 weight=smooth((np.abs(np.sin(a))-.35)/.30)*smooth((z-1.455)/.011)*smooth((1.515-z)/.020)
 if old is None:old=field(p)
 n=n*weight[:,None]+old*(1-weight[:,None]);return n/np.linalg.norm(n,axis=1)[:,None]
source=json.loads((D/'screen_correspondence.json').read_text());rows=[]
for r in source['rows']:
 if r.get('miss'):continue
 p=np.array(r['trianglePositions']);old=np.array(r['triangleNormals']);w=np.array(r['barycentric']);new=proposal(p,old);n=w@new;n/=np.linalg.norm(n);ideal=proposal(np.array([r['sourcePoint']]))[0]
 err=float(np.degrees(np.arccos(np.clip(n@ideal,-1,1))))
 rows.append({'pixel':r['pixel'],'sourcePoint':r['sourcePoint'],'currentErrorDegrees':r['interpolationFieldErrorDegrees'],'proposedErrorDegrees':err,'oldNormalZ':r['normal'][2],'newNormalZ':float(n[2])})
critical=[r for r in rows if r['pixel'][1] in (580,600,620) and 1040<=r['pixel'][0]<=1090]
report={'status':'NUMERIC_PROPOSAL_NOT_SOURCE_EDIT_NOT_VISUAL_ACCEPTANCE','method':'For lateral neck only, interpolate unit normals between z1.455 and1.515 endpoints; broad smooth angular taper; height fade boundaries1.455/1.466 and1.495/1.515. Exact geometry/UV/weights/materials would remain unchanged. Preserve source27/V6.','criticalSamples':len(critical),'criticalCurrentErrorMaxDegrees':max(r['currentErrorDegrees'] for r in critical),'criticalProposedErrorMaxDegrees':max(r['proposedErrorDegrees'] for r in critical),'criticalCurrentErrorMeanDegrees':float(np.mean([r['currentErrorDegrees'] for r in critical])),'criticalProposedErrorMeanDegrees':float(np.mean([r['proposedErrorDegrees'] for r in critical])),'allRoiCurrentErrorMaxDegrees':max(r['currentErrorDegrees'] for r in rows),'allRoiProposedErrorMaxDegrees':max(r['proposedErrorDegrees'] for r in rows),'rows':rows,'assetsWritten':False,'meshWritten':False}
(D/'proposed_field_numeric.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='rows'},indent=2))
