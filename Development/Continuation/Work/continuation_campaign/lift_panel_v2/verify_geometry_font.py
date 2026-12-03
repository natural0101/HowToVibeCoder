"""CPU geometric and font proof; no Unity, GPU, Assets or image edits."""
from pathlib import Path
import os,json,hashlib,struct,math
os.environ['OMP_NUM_THREADS']='2';os.environ['OPENBLAS_NUM_THREADS']='2'
import numpy as np
from fontTools.ttLib import TTFont
from fontTools.pens.boundsPen import BoundsPen
B=Path(__file__).parent
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def glb(path):
 raw=path.read_bytes();n=struct.unpack_from('<I',raw,12)[0];g=json.loads(raw[20:20+n]);binary=raw[28+n:]
 def read(i):
  a=g['accessors'][i];v=g['bufferViews'][a['bufferView']];code={5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']];dim={'VEC3':3,'SCALAR':1}[a['type']];fmt='<'+code*dim;stride=v.get('byteStride',struct.calcsize(fmt));start=v.get('byteOffset',0)+a.get('byteOffset',0)
  return np.array([struct.unpack_from(fmt,binary,start+j*stride) for j in range(a['count'])])
 return g,read
tri=[];names=[];model_receipts=[];marquee={}
for name,pos,scale,yaw in [('elevator_cabin_interior',(0,0,0),(1,1.24,1),0),('elevator_cabin_upper_shell',(0,0,0),(1,1,1),0),('elevator_lobby_facade',(0,0,-4.5),(1,1,1),180)]:
 p=R/'Assets/Models/Environment'/f'{name}.glb';g,read=glb(p)
 for node in g['nodes']:
  if 'mesh' not in node:continue
  assert not any(k in node for k in ['translation','rotation','scale','matrix'])
  mesh=g['meshes'][node['mesh']];meshname=node.get('name','mesh')
  for prim in mesh['primitives']:
   verts=read(prim['attributes']['POSITION']);inds=read(prim['indices']).reshape(-1).astype(int)
   # Installed glTFast flips X for handedness conversion; Z and +Z face normals are preserved.
   verts[:,0]*=-1
   if name=='elevator_lobby_facade' and meshname.endswith('_marquee'):
    normals=read(prim['attributes']['NORMAL']);assert np.allclose(normals,[0,0,1])
    marquee={'name':meshname,'bounds_min':verts.min(0).tolist(),'bounds_max':verts.max(0).tolist(),'front_normal':[0,0,1],'indices':len(inds),'source_material':g['materials'][prim['material']]['name'],'replacement_material':'mat_cabin_dark'}
    continue
   verts*=np.array(scale)*np.array([-1,1,-1] if yaw else [1,1,1]);verts+=np.array(pos)
   triangles=verts[inds.reshape(-1,3)];tri.extend(triangles);names.extend([meshname]*len(triangles))
 model_receipts.append({'path':str(p),'sha256':sha(p)})
tri=np.array(tri);a=tri[:,0];e1=tri[:,1]-a;e2=tri[:,2]-a;origin=np.array([0,1.65,-2.05])
def hit(target):
 d=np.array(target)-origin;h=np.cross(d,e2);det=np.einsum('ij,ij->i',e1,h);ok=np.abs(det)>1e-10
 inv=np.divide(1,det,out=np.zeros_like(det),where=ok);s=origin-a;u=np.einsum('ij,ij->i',s,h)*inv;q=np.cross(s,e1);v=np.einsum('j,ij->i',d,q)*inv;t=np.einsum('ij,ij->i',e2,q)*inv
 ok&=(u>=0)&(u<=1)&(v>=0)&(u+v<=1)&(t>0)&(t<1)
 ids=np.flatnonzero(ok)
 if len(ids)==0:return None
 i=ids[np.argmin(t[ids])];return {'mesh':names[i],'point':(origin+d*t[i]).tolist()}
support=[];clear=[]
for x in np.linspace(-.36,.36,9):
 for y in np.linspace(2.56,2.76,7):
  clear.append({'point':[float(x),float(y),-4.374],'occluder':hit((x,y,-4.374))})
  # Look behind the proposed backing along the camera ray, then record first actual surface.
  target=origin+(np.array([x,y,-4.408])-origin)*1.1
  support.append({'backing_point':[float(x),float(y),-4.408],'first_surface':hit(target)})
assert not any(c['occluder'] for c in clear)
assert all(s['first_surface'] and abs(s['first_surface']['point'][2]+4.41)<1e-4 for s in support),{'surface_names':sorted(set(s['first_surface']['mesh'] for s in support if s['first_surface']))}
font_path=R/'Assets/Fonts/Onest-Bold.ttf';font=TTFont(font_path);cmap=font.getBestCmap();glyphs=font.getGlyphSet();upm=font['head'].unitsPerEm
required='0123456789\u2191 ';assert all(ord(c) in cmap for c in required)
metrics={}
for c in required:
 glyph=glyphs[cmap[ord(c)]];pen=BoundsPen(glyphs);glyph.draw(pen)
 metrics[f'U+{ord(c):04X}']={'glyph':cmap[ord(c)],'advance':glyph.width,'bounds':pen.bounds}
world_scale=1.4*.1/upm;pad=9/90*1.4*.1
strings=[]
for text in ['02','03','\u2191  03']+[prefix+f'{n:02}' for prefix in ['', '\u2191  '] for n in range(100)]:
 advance=0;bounds=[]
 for c in text:
  m=metrics[f'U+{ord(c):04X}'];b=m['bounds']
  if b:bounds.append([advance+b[0],b[1],advance+b[2],b[3]])
  advance+=m['advance']
 b=np.array(bounds);xmin=b[:,0].min()*world_scale-advance*world_scale/2-pad;xmax=b[:,2].max()*world_scale-advance*world_scale/2+pad
 height=(b[:,3].max()-b[:,1].min())*world_scale+2*pad
 assert max(abs(xmin),abs(xmax))<.32 and height<.148
 strings.append({'text':text,'padded_x_bounds':[float(xmin),float(xmax)],'padded_height':float(height),'glyph_height_720_estimate':float((height-2*pad)/(4.374-2.05)/math.tan(math.radians(32.5))*360)})
receipt={'status':'CPU_PLACEMENT_AND_FONT_PASS_NOT_VISUAL_ACCEPTANCE','candidate_sha256':sha(B/'CampaignLiftTransition.cs'),'owning_source_sha256':sha(R/'Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs'),'model_sources':model_receipts,'triangle_count':len(tri),'camera_local':origin.tolist(),'geometry_basis':'Actual GLBs, stored runtime transforms, installed glTFast X reflection. Two-sided triangle occlusion; 63 surface samples do not substitute for actual rendering.','panel':{'center':[0,2.66,-4.408],'width':.72,'height':.20,'depth':.032,'support_surface_z':-4.41,'backing_clearance_m':.002,'front_z':-4.376,'display_z':-4.378,'glyph_z':-4.374,'below_ceiling_seam_m':.06,'above_door_top_m_approx':.05,'enclosure_triangles':48},'clear_samples':clear,'support_samples':support,'reused_marquee':marquee,'font':{'path':str(font_path),'sha256':sha(font_path),'units_per_em':upm,'required_glyphs':metrics,'source_font_include_data':True,'registry_key':'Onest-Bold.ttf','sampling_points':90,'padding':9,'atlas':[512,512],'multi_atlas':False,'population':'prewarm required glyphs then Static','release':'instance-owned font/material/atlas/enclosure destroyed in OnDestroy','world_size':1.4,'isOrthographic':False,'alignment':'Midline; actual TMP TextMeshPro.cs vertically centers mesh extents','glyph_metrics_are_estimates':'TrueType outline bounds plus atlas padding; native FontEngine rounding/shader sampling require root readback.','required_states':strings[:3],'maximum_padded_height':max(x['padded_height'] for x in strings),'maximum_padded_half_width':max(max(abs(v) for v in x['padded_x_bounds']) for x in strings)},'no_Assets_changes':True,'live_visual_acceptance':False,'standalone_acceptance':False}
(B/'geometry_font_receipt.json').write_text(json.dumps(receipt,ensure_ascii=True,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'status':receipt['status'],'panel_samples_clear':len(clear),'backing_samples_confirmed':len(support),'marquee_normal':marquee['front_normal'],'font_required_states':strings[:3],'max_padded_height':receipt['font']['maximum_padded_height']},indent=2))
