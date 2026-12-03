from pathlib import Path
import bpy,json,os,numpy as np,collections,math
O=Path(__file__).parent;D=O/'candidate_neck26'
bpy.ops.wm.open_mainfile(filepath=str(D/'Hero_Garment26_Neutral.blend'))
head=bpy.data.objects['MODULE_Head'];me=head.data;me.calc_loop_triangles();uv=me.uv_layers.active.data
ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
si=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Seam'))
newim=next(n.image for n in me.materials[si].node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name)
oldname='tex_230007ffff9d_NeckClean.001'
if oldname not in bpy.data.images:
 with bpy.data.libraries.load(str(O/'review_r9/Hero_Garment25_Neutral.blend'),link=False) as (available,selected):selected.images=[oldname]
oldim=bpy.data.images[oldname]
new=np.array(newim.pixels[:]).reshape(1024,1024,4);old=np.array(oldim.pixels[:]).reshape(1024,1024,4);diff=np.abs(new-old).max(2)
untouched=set();affected_overlap=set();far_max=0
for t in me.loop_triangles:
 if t.material_index!=si or min(me.vertices[i].co.z for i in t.vertices)<1.54:continue
 coords=np.array([uv[li].uv[:] for li in t.loops])*1024-.5
 lo=np.maximum(np.floor(coords.min(0)).astype(int),0);hi=np.minimum(np.ceil(coords.max(0)).astype(int),1023)
 if np.any(hi<lo):continue
 x,y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1));q=np.stack((x,y),axis=-1)
 a=coords[1]-coords[0];b=coords[2]-coords[0];v=q-coords[0];den=a[0]*b[1]-b[0]*a[1]
 if abs(den)<1e-10:continue
 s=(v[...,0]*b[1]-b[0]*v[...,1])/den;r=(a[0]*v[...,1]-v[...,0]*a[1])/den
 inside=(s>.02)&(r>.02)&(1-s-r>.02)
 if inside.any():far_max=max(far_max,float(diff[y[inside],x[inside]].max()));affected_overlap.update(zip(y[inside&(diff[y,x]>.002)].tolist(),x[inside&(diff[y,x]>.002)].tolist()))
skin=collections.defaultdict(list)
seam_uv=collections.defaultdict(list)
images={}
for slot in (si,ni):
 im=next(n.image for n in me.materials[slot].node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name)
 images[slot]=np.array(im.pixels[:]).reshape(im.size[1],im.size[0],4)
def sample(slot,q):
 im=images[slot];h,w=im.shape[:2];x=np.clip(q.x*w-.5,0,w-1);y=np.clip(q.y*h-.5,0,h-1);ix=int(x);iy=int(y);fx=x-ix;fy=y-iy
 return (im[iy,ix]*(1-fx)+im[iy,min(ix+1,w-1)]*fx)*(1-fy)+(im[min(iy+1,h-1),ix]*(1-fx)+im[min(iy+1,h-1),min(ix+1,w-1)]*fx)*fy
for p in me.polygons:
 if p.material_index not in (si,ni):continue
 for li in p.loop_indices:
  skin[me.loops[li].vertex_index].append((p.material_index,me.corner_normals[li].vector.copy()))
  seam_uv[me.loops[li].vertex_index].append((p.material_index,uv[li].uv.copy()))
seams=[v for v in skin.values() if len(set(i for i,n in v))>1]
texture_deltas=[float(np.max(np.abs(sample(sa,ua)[:3]-sample(sb,ub)[:3]))) for row in seam_uv.values() if len(set(i for i,u in row))>1 for sa,ua in row for sb,ub in row if sa!=sb]
minimum_dot=min(a.dot(b) for row in seams for _,a in row for _,b in row)
areas=[t.area for t in me.loop_triangles];bad_normals=sum(not math.isfinite(x) for n in me.corner_normals for x in n.vector)
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/hero-neck26-source';out.mkdir(parents=True,exist_ok=True)
for slot,label in ((si,'lower_head'),(ni,'neck')):
 im=next(n.image for n in me.materials[slot].node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name)
 im.filepath_raw=str(out/(label+'.png'));im.file_format='PNG';im.save()
report={'status':'CPU_AUDIT_PASS','neckSharedVertices':len(seams),'seamMinimumNormalDot':minimum_dot,'seamMaxTextureDifference':max(texture_deltas),'seamMeanTextureDifference':float(np.mean(texture_deltas)),'zeroAreaTriangles':sum(a<1e-12 for a in areas),'minimumTriangleArea':min(areas),'invalidNormals':bad_normals,'untouchedFaceInteriorChangedPixels':len(affected_overlap),'untouchedFaceInteriorMaxDiff':far_max,'texturePreviewFolder':str(out)}
(D/'audit.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
assert len(affected_overlap)==0,report
assert minimum_dot>.999 and min(areas)>1e-12 and bad_normals==0,report
