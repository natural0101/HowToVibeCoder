"""Read-only CPU numeric ray correspondence to fresh root pixels; no rendering."""
from pathlib import Path
import os,ast,json,hashlib,math
import numpy as np
from PIL import Image
O=Path(__file__).parent;D=O/'hero_v6_side_diagnosis';D.mkdir(exist_ok=True)
sha=lambda b:hashlib.sha256(b).hexdigest()
helper=O/'hero_runtime_v5/verify_export.py';tree=ast.parse(helper.read_text());selected=[n for n in tree.body if isinstance(n,(ast.Import,ast.ImportFrom,ast.ClassDef))];exec(compile(ast.Module(body=selected,type_ignores=[]),str(helper),'exec'))
g=Glb(O/'hero_runtime_v6/Models/Hero90s_Unity.glb')
c=json.loads((O/'hero_garment_v17/candidate_neck27/normal_field_coefficients.json').read_text());zs=np.array(c['z']);coefs=np.array(c['coefficients']);slopes=np.array(c['heightSlopes']);center=np.array([0.,.021])
t=ast.parse((O/'hero_garment_v17/finish_neck27.py').read_text());funcs=[n for n in t.body if isinstance(n,ast.FunctionDef) and n.name in ('basis','deriv','field')];exec(compile(ast.Module(body=funcs,type_ignores=[]),'source27-functions','exec'))
triangles=[];normals=[];slots=[];local_indices=[]
for slot,p in enumerate(g.primitives('MODULE_Head')):
 pos=g.a(p['attributes']['POSITION']).astype(float);nor=g.a(p['attributes']['NORMAL']).astype(float);ix=g.a(p['indices']).reshape(-1,3)
 # glTF to Blender/source coordinates, preserving source winding.
 pos=pos[:,[0,2,1]]*np.array([1,-1,1]);nor=nor[:,[0,2,1]]*np.array([1,-1,1])
 triangles.append(pos[ix]);normals.append(nor[ix]);slots.extend([slot]*len(ix));local_indices.extend(range(len(ix)))
tri=np.concatenate(triangles);ns=np.concatenate(normals);slots=np.array(slots);local_indices=np.array(local_indices)
live=Path(os.environ['TEMP'])/'teamon-codex-artifacts/hero-runtime-v1/hero-v6-neck-live01';receipt=json.loads((live/'neck.json').read_text());camera=next(x for x in receipt['rows'] if x.get('kind')=='viewport' and x.get('name')=='neck_original_front' and x.get('when')=='before-render')
a=math.radians(-18);rotation=np.array([[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]])
def to_source(world):
 u=rotation.T@(np.array(world)-np.array([0,-40,0]));return np.array([-u[0],-u[2],u[1]])
cam=to_source(camera['cameraPosition']);target=to_source(camera['target']);forward=target-cam;forward/=np.linalg.norm(forward);right=np.cross(forward,[0,0,1]);right/=np.linalg.norm(right);up=np.cross(right,forward)
e1=tri[:,1]-tri[:,0];e2=tri[:,2]-tri[:,0]
def sample(px,py):
 ray=forward+(2*(px+.5)/1600-1)*math.tan(math.radians(16))*4/3*right+(1-2*(py+.5)/1200)*math.tan(math.radians(16))*up;ray/=np.linalg.norm(ray)
 h=np.cross(np.broadcast_to(ray,e2.shape),e2);det=np.sum(e1*h,1);valid=np.abs(det)>1e-13;inv=np.zeros_like(det);inv[valid]=1/det[valid];s=cam-tri[:,0];u=inv*np.sum(s*h,1);q=np.cross(s,e1);v=inv*np.sum(ray*q,1);distance=inv*np.sum(e2*q,1)
 ok=valid&(u>=-1e-6)&(v>=-1e-6)&(u+v<=1.000001)&(distance>0)
 if not ok.any():return {'pixel':[px,py],'miss':True}
 ix=np.where(ok)[0][np.argmin(distance[ok])];weights=np.array([1-u[ix]-v[ix],u[ix],v[ix]]);p=weights@tri[ix];n=weights@ns[ix];n/=np.linalg.norm(n);analytic=field(p[None])[0];angle=float(np.degrees(np.arccos(np.clip(n@analytic,-1,1))));corners=field(tri[ix]);vertex_delta=np.degrees(np.arccos(np.clip(np.sum(ns[ix]*corners,1),-1,1)))
 return {'pixel':[px,py],'slot':int(slots[ix]),'triangle':int(local_indices[ix]),'sourcePoint':p.tolist(),'trianglePositions':tri[ix].tolist(),'triangleNormals':ns[ix].tolist(),'barycentric':weights.tolist(),'normal':n.tolist(),'fieldNormal':analytic.tolist(),'interpolationFieldErrorDegrees':angle,'cornerFieldErrorDegrees':vertex_delta.tolist()}
rows=[sample(x,y) for y in [560,580,600,620,640] for x in range(1030,1106,2)]
(D/'screen_correspondence.json').write_text(json.dumps({'modelSHA':g.sha,'sourceCamera':cam.tolist(),'sourceTarget':target.tolist(),'assumedStageTranslation':[0,-40,0],'stageYaw':-18,'rows':rows},indent=2))
images={name:np.asarray(Image.open(live/(name+'.png')).convert('RGB')).astype(float)@np.array([.2126,.7152,.0722]) for name in ['neck_gray_original_normals_front','neck_original_front','neck_no_normalmaps_front','neck_unlit_albedo_front']}
correlations=[]
for y in [560,580,600,620,640]:
 rr=[r for r in rows if r['pixel'][1]==y and not r.get('miss') and r['pixel'][0]<=1090];x=np.array([r['pixel'][0] for r in rr]);z=np.array([r['normal'][2] for r in rr]);f=np.array([r['fieldNormal'][2] for r in rr]);uv=(x-x.mean())/x.std()
 def highpass(v):return v-np.polynomial.polynomial.polyval(uv,np.polynomial.polynomial.polyfit(uv,v,3))
 for name,pixels in images.items():
  lum=pixels[y,x];hp=highpass(lum);nz=highpass(z);fz=highpass(f)
  correlations.append({'row':y,'image':name,'pixelRange':[int(x.min()),int(x.max())],'correlationHighpassLuminanceInterpolatedNormalZ':float(np.corrcoef(hp,nz)[0,1]),'correlationHighpassLuminanceContinuousFieldZ':float(np.corrcoef(hp,fz)[0,1]),'highpassPixelLuminanceRange':float(np.ptp(hp)),'maxTriangleInterpolationFieldErrorDegrees':max(r['interpolationFieldErrorDegrees'] for r in rr)})
valid=[r for r in rows if not r.get('miss')]
mask=np.asarray(Image.open(live/'neck_original_front_skin_mask.png').convert('RGB')).astype(int);mask_matches=[]
for r in rows:
 x,y=r['pixel'];rgb=mask[y,x];actual=1 if rgb[1]>100 and rgb[1]>2*rgb[0] and rgb[1]>2*rgb[2] else 0 if rgb[0]>100 and rgb[0]>2*rgb[1] and rgb[0]>2*rgb[2] else -1
 expected=-1 if r.get('miss') else (1 if r['slot']==1 else 0)
 mask_matches.append({'pixel':r['pixel'],'expectedSourceSlot':expected,'actualPixelSlot':actual,'match':actual==expected})
report={'modelSHA':g.sha,'sourceCamera':cam.tolist(),'sourceTarget':target.tolist(),'correlations':correlations,'sampledTriangles':len(set(r['triangle'] for r in valid)),'sourceZRange':[min(r['sourcePoint'][2] for r in valid),max(r['sourcePoint'][2] for r in valid)],'sampledMaterialSlots':sorted(set(r['slot'] for r in valid)),'maxInterpolationErrorDegrees':max(r['interpolationFieldErrorDegrees'] for r in valid),'sourceMapNotLiveTransformReadback':True,'sourceProjectionMatchesActualMasks':sum(x['match'] for x in mask_matches),'sourceProjectionMaskSamples':len(mask_matches),'sourceProjectionMismatches':[x for x in mask_matches if not x['match']],'imageSHA256':{name:sha((live/(name+'.png')).read_bytes()) for name in images},'assetsWritten':False}
(D/'pixel_field_correlation.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
