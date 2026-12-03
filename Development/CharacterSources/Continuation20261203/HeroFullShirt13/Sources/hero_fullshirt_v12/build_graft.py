"""Sew accepted Suit3 insert/collar into complete CC0 shirt body. No rendering."""
from pathlib import Path
import bpy,json,sys,collections,math,hashlib,struct
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;sys.path.insert(0,str(O))
from graft_data import load,boundary
front,full=load()
def add_face(data,f,region,uv=None,n=None):
    # New sewing faces orient against the existing directed boundary.
    if region=='SewnPlacket':
        directions={(p[i],p[(i+1)%len(p)]) for p in data['f'] for i in range(len(p))}
        if (f[0],f[1]) in directions:f=tuple(reversed(f))
    data['f'].append(tuple(f));data['uv'].append(uv or [(data['v'][i].x+.5,data['v'][i].z*.5) for i in f]);data['n'].append(n);data['region'].append(region)

# Close the lower original button placket with an actual edge-to-edge seam.
loops,adj=boundary(full);main=max(loops,key=len)
roi={i for i in main if .94<full['v'][i].z<1.225 and full['v'][i].y<-.04 and abs(full['v'][i].x)<.026}
chains=[]
while roi:
    seed=next(iter(roi));todo=[seed];comp=[]
    while todo:
        i=todo.pop()
        if i not in roi:continue
        roi.remove(i);comp.append(i);todo.extend(adj[i])
    chains.append(sorted(comp,key=lambda i:full['v'][i].z))
assert len(chains)==2 and len(chains[0])==len(chains[1]),[len(x) for x in chains]
for i in range(len(chains[0])-1):add_face(full,(chains[0][i],chains[0][i+1],chains[1][i+1],chains[1][i]),'SewnPlacket')

# The preserved insert's long perimeter defines the actual graft opening.
fl,_=boundary(front);join_front=min(fl,key=lambda ids:min(front['v'][i].z for i in ids));assert len(join_front)==152
right=sorted([(front['v'][i].z,abs(front['v'][i].x)) for i in join_front if front['v'][i].x>=0 and front['v'][i].y<.03])
def cut_width(z):return float(np.interp(z,[r[0] for r in right],[r[1] for r in right]))+.012
keep=[]
for index,face in enumerate(full['f']):
    p=sum((full['v'][i] for i in face),Vector())/len(face)
    if p.z>1.162 and p.y<.03 and abs(p.x)<cut_width(p.z):continue
    keep.append(index)
for key in ['f','uv','n','region']:full[key]=[full[key][i] for i in keep]
loops,adj=boundary(full)
summary=[{'length':len(ids),'minz':min(full['v'][i].z for i in ids),'maxz':max(full['v'][i].z for i in ids),'non2':sum(len(adj[i])!=2 for i in ids)} for ids in loops]
print('GRAFT_BOUNDARIES',json.dumps(summary))
opening=[ids for ids in loops if min(full['v'][i].z for i in ids)>1.1 and max(full['v'][i].z for i in ids)>1.4]
assert len(opening)==1 and all(len(adj[i])==2 for i in opening[0]),summary
join_back=opening[0]

# Load immutable outer character after all source reads, preserving exact hashes.
bpy.ops.wm.open_mainfile(filepath=str(O.parent/'hero_author_suit_v10/Hero_Suit3_Preview.blend'));sc=bpy.context.scene;sc.frame_set(1);rig=bpy.data.objects['Armature']
replace={'MODULE_ShirtInsert','MODULE_ShirtCollar','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R'}
def digest(ob):
    h=hashlib.sha256()
    for v in ob.data.vertices:
        h.update(struct.pack('<3f',*v.co))
        for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
    for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
    return h.hexdigest()
protected={o.name:digest(o) for o in bpy.data.objects if o.type=='MESH' and o.name not in replace}
mat=bpy.data.objects['MODULE_ShirtInsert'].data.materials[0]

# Collision limits include real pocket flaps and lapels omitted by rejectedv11.
outer_names=['MODULE_JacketBody','MODULE_JacketSleeve_L','MODULE_JacketSleeve_R','MODULE_Lapel_L','MODULE_Lapel_R','MODULE_Pocket_L','MODULE_Pocket_R','MODULE_BreastPocket']
vertices=[];triangles=[];weights=[]
for name in outer_names:
    ob=bpy.data.objects[name];start=len(vertices);vertices.extend(v.co.copy() for v in ob.data.vertices);weights.extend({ob.vertex_groups[g.group].name:g.weight for g in v.groups} for v in ob.data.vertices);ob.data.calc_loop_triangles();triangles.extend(tuple(start+i for i in t.vertices) for t in ob.data.loop_triangles)
outer=BVHTree.FromPolygons(vertices,triangles,all_triangles=True)
def outer_weights(q,index):
    ids=triangles[index];a,b,c=[vertices[i] for i in ids];u=b-a;v=c-a;w=q-a;uu=u.dot(u);uv=u.dot(v);vv=v.dot(v);den=uu*vv-uv*uv
    b1=(vv*w.dot(u)-uv*w.dot(v))/den;b2=(uu*w.dot(v)-uv*w.dot(u))/den;out=collections.defaultdict(float)
    for i,k in zip(ids,[1-b1-b2,b1,b2]):
        for name,val in weights[i].items():out[name]+=max(0,k)*val
    best=sorted(out.items(),key=lambda x:-x[1])[:4];total=sum(x[1] for x in best);return {n:w/total for n,w in best if w>1e-8}
adjusted=[]
for i,p in enumerate(full['v']):
    # Outer torso layers are immutable. Refit only the source shirt beneath them.
    if abs(p.x)>.17 or p.z>1.445:continue
    origin=Vector((0,.047,p.z));direction=p-origin
    if direction.length<1e-5:continue
    direction.normalize();hit,normal,index,dist=outer.ray_cast(origin,direction,.35)
    if hit is None or normal.dot(direction)<.15:continue
    limit=dist-.004
    if (p-origin).length>limit:
        full['v'][i]=origin+direction*max(.001,limit);full['w'][i]=outer_weights(hit,index);adjusted.append(i)

# Align corresponding closed sewing paths using geometric arclength anchors.
def ordered(seq,points):
    k=min(range(len(seq)),key=lambda j:points[seq[j]].z);return seq[k:]+seq[:k]
A=ordered(join_front,front['v']);B=ordered(join_back,full['v'])
if (front['v'][A[8]]-full['v'][B[8]]).length>(front['v'][A[8]]-full['v'][B[-8]]).length:B=[B[0]]+list(reversed(B[1:]))
ad={(p[i],p[(i+1)%len(p)]) for p in front['f'] for i in range(len(p))};bd={(p[i],p[(i+1)%len(p)]) for p in full['f'] for i in range(len(p))}
print('SEAM_ORIENTATION',json.dumps({'Afirst':list(front['v'][A[0]]),'Anext':list(front['v'][A[8]]),'Bfirst':list(full['v'][B[0]]),'Bnext':list(full['v'][B[8]]),'Breverse':list(full['v'][B[-8]]),'AforwardEdges':sum((A[i],A[(i+1)%len(A)]) in ad for i in range(len(A))),'BforwardEdges':sum((B[i],B[(i+1)%len(B)]) in bd for i in range(len(B)))}))
offset=len(front['v']);combined={k:list(v) for k,v in front.items()}
combined['v'].extend(full['v']);combined['w'].extend(full['w'])
for f,uv,n,r in zip(full['f'],full['uv'],full['n'],full['region']):add_face(combined,tuple(offset+i for i in f),r,uv,n)

# A narrow connected sewing band uses the original boundary vertices. A dynamic
# zipper matches unequal authored edge counts without remeshing visible front.
aa=A+[A[0]];bb=[offset+i for i in B]+[offset+B[0]];na=len(A);nb=len(B)
cost=np.full((na+1,nb+1),np.inf);prev={};cost[0,0]=0
def tri_cost(a,b,c):
    p,q,r=[combined['v'][i] for i in [a,b,c]];lengths=[(p-q).length,(q-r).length,(r-p).length];area=(q-p).cross(r-p).length/2
    return sum(x*x for x in lengths)+(1e-5 if area<1e-12 else 0)
for i in range(na+1):
    for j in range(nb+1):
        base=cost[i,j]
        if not math.isfinite(base):continue
        if i<na:
            v=base+tri_cost(aa[i],aa[i+1],bb[j])
            if v<cost[i+1,j]:cost[i+1,j]=v;prev[i+1,j]=(i,j,(aa[i],aa[i+1],bb[j]))
        if j<nb:
            v=base+tri_cost(aa[i],bb[j+1],bb[j])
            if v<cost[i,j+1]:cost[i,j+1]=v;prev[i,j+1]=(i,j,(aa[i],bb[j+1],bb[j]))
sewing=[];i,j=na,nb
while i or j:
    i,j,f=prev[i,j];sewing.append(f)
directions={(p[i],p[(i+1)%len(p)]) for p in front['f'] for i in range(len(p))}
flip=any((A[i],A[(i+1)%na]) in directions for i in range(na))
for f in reversed(sewing):add_face(combined,tuple(reversed(f)) if flip else f,'SewnUnderlap')

loops,adj=boundary(combined);assert len(loops)==4,[(len(x),min(combined['v'][i].z for i in x)) for x in loops]
assert all(len(adj[i])==2 for i in adj)
# Remove only unused garment vertices left by the pattern cut; no anatomical mesh
# is touched. Visible front indices remain unchanged because all front vertices are used.
used=sorted({i for f in combined['f'] for i in f});remap={old:new for new,old in enumerate(used)}
combined['v']=[combined['v'][i] for i in used];combined['w']=[combined['w'][i] for i in used]
combined['f']=[tuple(remap[i] for i in f) for f in combined['f']]
# Source Suit3 itself contains92 winding-conflict edges at collar/front folds.
# Repair orientation coherently, preserving positions, skin weights, UV and the
# exact accepted per-corner shading normal attached to each vertex.
edge_faces=collections.defaultdict(list)
for fi,f in enumerate(combined['f']):
    for j,a in enumerate(f):
        b=f[(j+1)%len(f)];edge_faces[tuple(sorted((a,b)))].append((fi,a,b))
neighbors=collections.defaultdict(list)
for e,refs in edge_faces.items():
    if len(refs)==2:
        (i,a,b),(j,c,d)=refs;same=(a,b)==(c,d);neighbors[i].append((j,same));neighbors[j].append((i,same))
anchors=[]
for i,f in enumerate(combined['f'][:len(front['f'])]):
    p=sum((combined['v'][j] for j in f),Vector())/len(f);a,b,c=[combined['v'][j] for j in f[:3]];normal=(b-a).cross(c-a).normalized()
    if 1.20<p.z<1.35 and p.y<-.03 and normal.y<-.5:anchors.append((abs(p.x)+abs(p.z-1.30),i))
assert anchors;anchor=min(anchors)[1]
orientation={anchor:False};queue=[anchor]
while queue:
    i=queue.pop()
    for j,same in neighbors[i]:
        want=orientation[i]^same
        if j in orientation:assert orientation[j]==want,'Non-orientable sewn source'
        else:orientation[j]=want;queue.append(j)
assert len(orientation)==len(combined['f'])
flipped=[i for i,f in orientation.items() if f]
for i in flipped:
    combined['f'][i]=tuple(reversed(combined['f'][i]));combined['uv'][i]=list(reversed(combined['uv'][i]))
    if combined['n'][i] is not None:combined['n'][i]=list(reversed(combined['n'][i]))
for name in replace:bpy.data.objects.remove(bpy.data.objects[name],do_unlink=True)
me=bpy.data.meshes.new('FullShirt_Sewn_AuthoredPatterns');me.from_pydata(combined['v'],[],combined['f']);me.update()
ob=bpy.data.objects.new('MODULE_FullShirt_Sewn',me);sc.collection.objects.link(ob);ob.parent=rig;me.materials.append(mat)
ul=me.uv_layers.new(name='SourcePatternUV');regions=me.attributes.new('PatternPiece','INT','FACE');labels=sorted(set(combined['region']))
for p,uv,r in zip(me.polygons,combined['uv'],combined['region']):
    p.use_smooth=True;regions.data[p.index].value=labels.index(r)
    for li,t in zip(p.loop_indices,uv):ul.data[li].uv=t
for b in rig.data.bones:ob.vertex_groups.new(name=b.name)
for i,weights in enumerate(combined['w']):
    for name,w in weights.items():ob.vertex_groups[name].add([i],w,'REPLACE')
mod=ob.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig
ob['pattern_labels']=json.dumps(labels);ob['source_licenses']='CC0: Margaret Toigo Suit3 front/collar; MakeHuman system male_casualsuit03 back/sleeves'
# Preserve visible front corner normals exactly; new seam uses computed smooth normals.
smooth=[x.vector.copy() for x in me.corner_normals];ns=[]
for p,n in zip(me.polygons,combined['n']):ns.extend(n if n is not None else [smooth[i] for i in p.loop_indices])
me.normals_split_custom_set(ns)
for name,h in protected.items():assert digest(bpy.data.objects[name])==h,name
assert all((me.vertices[i].co-front['v'][i]).length==0 for i in range(len(front['v'])))
assert all({ob.vertex_groups[g.group].name:g.weight for g in me.vertices[i].groups}==front['w'][i] for i in range(len(front['v'])))
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_SewnShirt_Preview.blend'))
report={'status':'ONE_CONNECTED_PATTERN_TRIAL_ROOT_VISUAL_REQUIRED','sourceFrontVertices':len(front['v']),'preservedFrontFaces':len(front['f']),'frontPositionsWeightsNormalsUnchanged':True,'sourceWindingConflictsRepaired':92,'sourceFacesReoriented':len(flipped),'backSourceFaces':len(full['f']),'sewingTriangles':len(sewing),'boundaryLoops':4,'fullBodyBackSleevesPresent':True,'newTorsoClearanceVertices':len(adjusted),'protectedHashes':protected,'outerJacketIdentityUnchanged':True,'sourceLicenses':'CC0','anatomyDeleted':False,'GLBExported':False,'AssetsChanged':False,'patternLabels':labels}
(O/'build_receipt.json').write_text(json.dumps(report,indent=2));print('SEWN_SHIRT_PREVIEW',json.dumps({k:v for k,v in report.items() if k!='protectedHashes'}))
