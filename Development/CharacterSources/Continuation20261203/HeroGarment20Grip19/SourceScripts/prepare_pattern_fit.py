"""Create the source-pattern fitting variant; no Blender, no repository writes."""
from pathlib import Path
O=Path(__file__).parent
code=(O/'fit_candidate.py').read_text(encoding='utf-8')
code=code.replace('import bpy,bmesh,json,collections,hashlib,struct','import bpy,bmesh,json,collections,hashlib,struct,math')
a=code.index('subdivisions={}');b=code.index('surfaces={}',a)
setup=code[a:b].replace('cuts=3','cuts=2').replace('.10<abs(p.x)<.255 and 1.20<p.z<1.425','.10<abs(p.x)<.34 and 1.04<p.z<1.425')
code=code[:a]+setup+code[b:]
a=code.index('seams={}');b=code.index('def sample_weights(',a)
code=code[:a]+'''pattern=json.loads((O/'pattern_seams.json').read_text())
seams={}
for side in ['L','R']:
    sleeve=bpy.data.objects['MODULE_JacketSleeve_'+side]
    counts=collections.Counter(tuple(sorted((p.vertices[i],p.vertices[(i+1)%len(p.vertices)]))) for p in sleeve.data.polygons for i in range(len(p.vertices)))
    edges=[e for e,num in counts.items() if num==1 and all(sleeve.data.vertices[i].co.z>1.20 for i in e)]
    outer=[sleeve.data.vertices[i].co.copy() for i in sorted({i for edge in edges for i in edge})]
    weight_lookup={tuple(v.co):{sleeve.vertex_groups[g.group].name:g.weight for g in v.groups} for v in sleeve.data.vertices}
    inner=[Vector(p) for p in pattern[side]['points'].values()]
    oc=sum(outer,Vector())/len(outer);ic=sum(inner,Vector())/len(inner)
    angle=lambda p,c:math.atan2(p.z-c.z,p.y-c.y)
    outer=sorted(outer,key=lambda p:angle(p,oc));angles=[angle(p,oc) for p in outer]
    mapped=[]
    for p in sorted(inner,key=lambda p:angle(p,ic)):
        value=angle(p,ic)
        for i in range(len(outer)):
            low=angles[i];high=angles[(i+1)%len(outer)]+(math.tau if i==len(outer)-1 else 0)
            v=value+(math.tau if value<angles[0] else 0)
            if low<=v<=high:
                t=(v-low)/(high-low);q=outer[i].lerp(outer[(i+1)%len(outer)],t)
                radial=Vector((0,q.y-oc.y,q.z-oc.z)).normalized()
                q-=radial*(.009+.014*max(0,-radial.z)**2);q.x+=-.004 if side=='L' else .004
                wa=weight_lookup[tuple(outer[i])];wb=weight_lookup[tuple(outer[(i+1)%len(outer)])]
                weights={bone:wa.get(bone,0)*(1-t)+wb.get(bone,0)*t for bone in set(wa)|set(wb)}
                mapped.append((p,q,weights));break
    assert len(mapped)==40
    seams[side]=[(mapped[i][0],mapped[(i+1)%40][0],mapped[i][1],mapped[(i+1)%40][1],mapped[i][2],mapped[(i+1)%40][2]) for i in range(40)]
'''+code[b:]
a=code.index('    candidates=[]');b=code.index('    old_weights=',a)
code=code[:a]+'''    # Map the actual sewn shirt armhole to the same jacket pattern boundary,
    # then smoothly transport neighboring cloth. No medial-axis snapping.
    options=[]
    for a,b,ta,tb,wa,wb in seams['L' if p.x>0 else 'R']:
        t=max(0,min(1,(p-a).dot(b-a)/(b-a).length_squared));joint=a.lerp(b,t)
        weights={bone:wa.get(bone,0)*(1-t)+wb.get(bone,0)*t for bone in set(wa)|set(wb)}
        options.append(((joint-p).length,joint,ta.lerp(tb,t),weights))
    distance,joint,mapped,seam_weights=min(options,key=lambda row:row[0])
    falloff=max(0,min(1,1-distance/.12));falloff=falloff*falloff*(3-2*falloff)
    target=p+(mapped-joint)*falloff
    part_names={part.name for part,_ in linked}
    shared_armhole='MODULE_ShirtTorso' in part_names and any('ShirtSleeve' in n for n in part_names)
    shell_name='MODULE_JacketBody' if 'MODULE_ShirtTorso' in part_names else 'MODULE_JacketSleeve_'+('L' if p.x>0 else 'R')
    candidates=[]
    for name in [shell_name]:
        tree,vs,tris,skin=surfaces[name];q,n,fi,d=tree.find_nearest(target)
        if q is not None:candidates.append((d,name,q,n,fi))
    d,name,q,n,fi=min(candidates,key=lambda x:x[0])
    if d>.065:continue
    signed=(target-q).dot(n)
    # Pose audit isolates two small clearance losses. Reserve smooth inner
    # cloth allowance around those fitted bind-space locations, never moving
    # the outer jacket or breaking the shared sewn boundary.
    allowance=.007
    patches=[('MODULE_ShirtSleeve_R',Vector((-.287,.014,1.162)),.045,.007)]
    for piece,center,radius,depth in patches:
        if piece not in part_names:continue
        strength=max(0,1-(target-center).length/radius)
        allowance+=depth*strength*strength*(3-2*strength)
    if not shared_armhole and signed>=-allowance:target=q-n*allowance
    # Concave lower armhole has two opposing nearby faces. A single nearest
    # normal points through the other wall. Seat this small patch bodyward
    # instead, including globally shared seam copies, with smooth falloff.
    if 'MODULE_ShirtTorso' in part_names:
        strength=max(0,1-(target-Vector((-.158,.065,1.265))).length/.065)
        target.x+=.018*strength*strength*(3-2*strength)
        strength=max(0,1-(target-Vector((.160,.043,1.273))).length/.070)
        target.x-=.012*strength*strength*(3-2*strength)
    if (target-p).length>.08:raise RuntimeError(('Pattern displacement',ob.name,source_id,(target-p).length))
    new_weights=sample_weights(surfaces[name],q,fi)
    strength=max(0,1-distance/.045);strength=strength*strength*(3-2*strength)
    if strength>0:
        mixed={bone:new_weights.get(bone,0)*(1-strength)+seam_weights.get(bone,0)*strength for bone in set(new_weights)|set(seam_weights)}
        best=sorted(mixed.items(),key=lambda x:-x[1])[:4];total=sum(w for _,w in best)
        new_weights={bone:w/total for bone,w in best if w>1e-8}
'''+code[b:]
a=code.index('for name in names:bpy.data.objects[name].data.update()')
code=code[:a]+'''# Fair the fitted sewn pattern as one continuous cloth graph. Nearest-surface
# fitting can collapse adjacent samples onto the same shell point; graph
# relaxation restores a nondegenerate local parameterization without deleting
# any faces. Cuffs, collar attachment and untouched front cloth stay fixed.
import numpy as np
points=np.array([list(refs[i][0][1].co) for i in range(len(refs))],dtype=np.float64)
edges=set()
for cloth_name in names:
    mesh=bpy.data.objects[cloth_name].data;ids=mesh.attributes['SewnSourceVertex'].data
    for edge in mesh.edges:
        ia,ib=[ids[v].value for v in edge.vertices]
        edges.add((ia,ib));edges.add((ib,ia))
edges=np.array(sorted(edges),dtype=np.int32);degree=np.bincount(edges[:,0],minlength=len(points))
mobile=np.zeros(len(points),dtype=bool)
for change in changes:mobile[change['source']]=True
for i,linked in refs.items():
    if any('Cuff' in ob.name for ob,v in linked):mobile[i]=False
for iteration in range(60):
    summed=np.zeros_like(points);np.add.at(summed,edges[:,0],points[edges[:,1]])
    average=summed/np.maximum(1,degree[:,None])
    points[mobile]+=.30*(average[mobile]-points[mobile])
for i,linked in refs.items():
    for ob,v in linked:v.co=points[i]
for change in changes:
    change['after']=points[change['source']].tolist()
    change['distance']=(Vector(change['before'])-Vector(change['after'])).length
'''+code[a:]
(O/'fit_pattern.py').write_text(code,encoding='utf-8')
print('Pattern variant prepared')
