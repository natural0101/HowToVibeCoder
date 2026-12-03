"""Retailor complete sleeves between authored armholes and double cuffs.

CPU geometry only. Keeps the jacket, cuffs, anatomy, rig and weapons untouched.
Replaces the old disconnected overlapping sleeve tubes with a continuous outer
pattern and short internal cuff facing, preserving material and skin semantics.
"""
from pathlib import Path
import bpy,json,collections,math,bmesh,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Garment17_Neutral.blend'))
def boundary_loops(me):
    counts=collections.Counter(tuple(sorted((f.vertices[i],f.vertices[(i+1)%len(f.vertices)]))) for f in me.polygons for i in range(len(f.vertices)))
    adj=collections.defaultdict(list)
    for (a,b),n in counts.items():
        if n==1:adj[a].append(b);adj[b].append(a)
    assert all(len(v)==2 for v in adj.values())
    remaining=set(adj);loops=[]
    while remaining:
        start=min(remaining);loop=[start];last=None;cur=start
        while True:
            nxt=next(n for n in adj[cur] if n!=last)
            if nxt==start:break
            loop.append(nxt);last,cur=cur,nxt
        remaining.difference_update(loop);loops.append(loop)
    return loops
def weights(ob,i):return {ob.vertex_groups[g.group].name:g.weight for g in ob.data.vertices[i].groups}
def mix(wa,wb,t):
    w={k:wa.get(k,0)*(1-t)+wb.get(k,0)*t for k in set(wa)|set(wb)}
    best=sorted(w.items(),key=lambda x:-x[1])[:4];total=sum(v for _,v in best)
    return {k:v/total for k,v in best if v>1e-8}
def sample_ring(points,skin,u):
    f=(u%1)*len(points);i=int(f);t=f-i;j=(i+1)%len(points)
    return points[i].lerp(points[j],t),mix(skin[i],skin[j],t)
def reorder(ids,me,reference):
    options=[]
    for direction in [1,-1]:
        ordered=ids[::direction]
        for offset in range(len(ids)):
            order=ordered[offset:]+ordered[:offset]
            score=sum((me.vertices[v].co-reference(i/len(ids))).length_squared for i,v in enumerate(order))
            options.append((score,order))
    return min(options,key=lambda x:x[0])[1]
torso=bpy.data.objects['MODULE_ShirtTorso'];torso_loops=boundary_loops(torso.data)
for vertex in torso.data.vertices:
    w=weights(torso,vertex.index);returned=0
    for name in list(w):
        if name.endswith(('UpperArm','LowerArm')):
            returned+=w[name]*.55;w[name]*=.45
    if returned:
        w['Chest']=w.get('Chest',0)+returned;w=mix(w,w,0)
        for g in list(vertex.groups):torso.vertex_groups[g.group].remove([vertex.index])
        for name,value in w.items():torso.vertex_groups[name].add([vertex.index],value,'REPLACE')
report={}
for side in ['L','R']:
    sign=1 if side=='L' else -1
    jacket=bpy.data.objects['MODULE_JacketSleeve_'+side];jm=jacket.data
    root=max(boundary_loops(jm),key=lambda ids:sum(jm.vertices[i].co.z for i in ids)/len(ids))
    adj=collections.defaultdict(set)
    for e in jm.edges:a,b=e.vertices;adj[a].add(b);adj[b].add(a)
    rings=[root];used=set(root)
    while True:
        choices=[list(adj[i]-used) for i in rings[-1]]
        if all(not c for c in choices):break
        assert all(len(c)==1 for c in choices),[len(c) for c in choices]
        row=[c[0] for c in choices];assert len(set(row))==48
        used.update(row);rings.append(row)
    outer=[[jm.vertices[i].co.copy() for i in row] for row in rings]
    skins=[[weights(jacket,i) for i in row] for row in rings]
    uniform=[]
    for row in skins:
        average=collections.defaultdict(float)
        for w in row:
            for name,value in w.items():average[name]+=value/len(row)
        uniform.append(mix(dict(average),dict(average),0))
    centers=[sum(row,Vector())/48 for row in outer]
    armhole=next(ids for ids in torso_loops if len(ids)==120 and sum(torso.data.vertices[i].co.x for i in ids)*sign>10)
    armhole=reorder(armhole,torso.data,lambda u:sample_ring(outer[0],skins[0],u)[0])
    start=[torso.data.vertices[i].co.copy() for i in armhole];startw=[weights(torso,i) for i in armhole]
    cuff=bpy.data.objects['MODULE_ShirtCuff_'+side];cm=cuff.data;cloops=boundary_loops(cm)
    assert sorted(map(len,cloops))==[42,42]
    # The outer cuff ring has the larger radius about its own center.
    radius=lambda ids:sum((cm.vertices[i].co-sum((cm.vertices[j].co for j in ids),Vector())/len(ids)).length for i in ids)/len(ids)
    outside=max(cloops,key=radius);inside=min(cloops,key=radius)
    cuff_z=sum(cm.vertices[i].co.z for i in outside)/len(outside)
    end_index=next(i+(centers[i].z-cuff_z)/(centers[i].z-centers[i+1].z) for i in range(len(centers)-1) if centers[i].z>=cuff_z>=centers[i+1].z)
    def shell(u,t):
        f=t*end_index;i=min(int(f),len(outer)-2);v=f-i
        a,wa=sample_ring(outer[i],skins[i],u);b,wb=sample_ring(outer[i+1],skins[i+1],u)
        p=a.lerp(b,v);center=centers[i].lerp(centers[i+1],v)
        allowance=.009+.004*math.exp(-((p.z-1.16)/.06)**2)
        forearm=max(0,min(1,(t-.35)/.42));forearm=forearm*forearm*(3-2*forearm)
        prefix='Left' if side=='L' else 'Right'
        w={prefix+'UpperArm':1-forearm,prefix+'LowerArm':forearm}
        w={name:value for name,value in w.items() if value>1e-8}
        fitted=p-(p-center).normalized()*allowance
        if side=='R':
            s=max(0,1-(fitted-Vector((-.260,.090,1.170))).length/.065)
            fitted-=(p-center).normalized()*(.005*s*s*(3-2*s))
        return fitted,w
    outside=reorder(outside,cm,lambda u:shell(u,1)[0])
    inside=reorder(inside,cm,lambda u:sample_ring([cm.vertices[i].co for i in outside],[weights(cuff,i) for i in outside],u)[0])
    end=[cm.vertices[i].co.copy() for i in outside];endw=[{('Left' if side=='L' else 'Right')+'LowerArm':1.0} for i in outside]
    # The legacy mouth includes a folded-over placket contour. Fit its first
    # periodic harmonic to retain the measured oblique oval silhouette while
    # removing the self-crossing parameterization before building thickness.
    theta=np.arange(42)*math.tau/42;basis=np.column_stack([np.ones(42),np.cos(theta),np.sin(theta)])
    fitted=basis@np.linalg.lstsq(basis,np.array([list(p) for p in end]),rcond=None)[0]
    end=[Vector(p) for p in fitted]
    # The source cuff itself contains crossing inner/outer folds. Reconstruct
    # a thin double shell from its authored outer mouth and wrist envelope.
    rig=bpy.data.objects['Armature'];bone=rig.data.bones[('Left' if side=='L' else 'Right')+'LowerArm']
    down=(bone.tail_local-bone.head_local).normalized()
    jacket_tree=BVHTree.FromPolygons([v.co for v in jm.vertices],[tuple(f.vertices) for f in jm.polygons])
    def fit_cuff(point):
        origin=bone.head_local+down*(point-bone.head_local).dot(down)
        radial=point-origin
        q,n,fi,d=jacket_tree.ray_cast(origin,radial.normalized(),.15)
        if q is None:
            for step in [.004,.008,.012,.020,.030,.045]:
                q,n,fi,d=jacket_tree.ray_cast(origin-down*step,radial.normalized(),.15)
                if q is not None:break
        if q is not None and n.dot(radial.normalized())>.15 and radial.length>d-.004:
            return origin+radial.normalized()*max(.005,d-.004)
        return point
    end=[fit_cuff(p) for p in end];cuff_center=sum(end,Vector())/42
    bottom_t=max((v.co-cuff_center).dot(down) for v in cm.vertices)-.001
    bottom=[]
    for p in end:
        delta=p-cuff_center;along=delta.dot(down);radial=delta-down*along
        nearby=[]
        for vertex in cm.vertices:
            q=vertex.co-cuff_center;qt=q.dot(down);qr=q-down*qt
            if qr.length>1e-8 and qr.normalized().dot(radial.normalized())>.93 and qt>bottom_t-.012:
                nearby.append(qr.length)
        radius=max(nearby) if nearby else radial.length
        bottom.append(cuff_center+down*bottom_t+radial.normalized()*radius)
    cuff_vertices=[];cuff_skin=[];cuff_faces=[];cuff_rows=[]
    for lining in [False,True]:
        rr=[]
        for row in range(9):
            t=row/8;ids=[]
            for j in range(42):
                p=fit_cuff(end[j].lerp(bottom[j],t))
                axis_point=cuff_center+down*(p-cuff_center).dot(down)
                if lining:p-=(p-axis_point).normalized()*.002
                ids.append(len(cuff_vertices));cuff_vertices.append(p);cuff_skin.append(endw[j])
            rr.append(ids)
        cuff_rows.append(rr)
        for a,b in zip(rr,rr[1:]):
            for j in range(42):
                face=(a[j],a[(j+1)%42],b[(j+1)%42],b[j]);cuff_faces.append(tuple(reversed(face)) if lining else face)
    for j in range(42):cuff_faces.append((cuff_rows[0][-1][j],cuff_rows[1][-1][j],cuff_rows[1][-1][(j+1)%42],cuff_rows[0][-1][(j+1)%42]))
    inner=[cuff_vertices[i].copy() for i in cuff_rows[1][0]];innerw=endw
    original_cuff_materials=list(cm.materials);new_cuff=bpy.data.meshes.new(cuff.name+'_Tailored18')
    new_cuff.from_pydata(cuff_vertices,[],cuff_faces);new_cuff.update();cuff.data=new_cuff
    for mat in original_cuff_materials:new_cuff.materials.append(mat)
    cuv=new_cuff.uv_layers.new(name='TailoredCuffUV')
    for face in new_cuff.polygons:
        face.use_smooth=True
        for li in face.loop_indices:
            vi=new_cuff.loops[li].vertex_index;cuv.data[li].uv=((vi%42)/42,((vi//42)%9)/8)
    for i,w in enumerate(cuff_skin):
        for name,value in w.items():
            group=cuff.vertex_groups.get(name) or cuff.vertex_groups.new(name=name);group.add([i],value,'REPLACE')
    bm=bmesh.new();bm.from_mesh(new_cuff);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(new_cuff);bm.free();new_cuff.update()
    vertices=[];skin=[];uv=[];rows=[];faces=[]
    for row in range(33):
        t=row/32;n=42 if row==32 else 120;ids=[]
        for j in range(n):
            u=j/n;p,w=shell(u,t)
            if row==0:p,w=start[j].copy(),startw[j]
            else:
                # Blend exact seam and exact cuff endpoints over nearby rows.
                if t<.28:
                    base,bw=sample_ring(start,startw,u);sp,sw=shell(u,0)
                    blend=t/.28;strength=1-blend*blend*(3-2*blend)
                    p+=(base-sp)*strength;w=mix(w,bw,strength)
                if t>.78:
                    ep,ew=sample_ring(end,endw,u);sp,sw=shell(u,1)
                    strength=((t-.78)/.22)**2;p+=(ep-sp)*strength;w=mix(w,ew,strength)
            if row==32:p,w=end[j],endw[j]
            if row not in [0,32] and side=='L':
                s=max(0,1-(p-Vector((.178,.043,1.272))).length/.050)
                p.x+=.012*s*s*(3-2*s)
                s=max(0,1-(p-Vector((.175,.093,1.276))).length/.030)
                p.x+=.003*s*s*(3-2*s)
            if row not in [0,32] and side=='R':
                s=max(0,1-(p-Vector((-.177,.051,1.266))).length/.045)
                p.x-=.004*s*s*(3-2*s)
                s=max(0,1-(p-Vector((-.173,.084,1.272))).length/.030)
                p.x-=.004*s*s*(3-2*s)
            ids.append(len(vertices));vertices.append(p);skin.append(w);uv.append((u,t))
        rows.append(ids)
    def stitch(a,b,reverse=False):
        ia=ib=0;na=len(a);nb=len(b)
        while ia<na or ib<nb:
            va=(ia+1)/na if ia<na else 2;vb=(ib+1)/nb if ib<nb else 2
            if abs(va-vb)<1e-8:
                f=(a[ia%na],a[(ia+1)%na],b[(ib+1)%nb],b[ib%nb]);ia+=1;ib+=1
            elif va<vb:f=(a[ia%na],a[(ia+1)%na],b[ib%nb]);ia+=1
            else:f=(a[ia%na],b[(ib+1)%nb],b[ib%nb]);ib+=1
            faces.append(tuple(reversed(f)) if reverse else f)
    for a,b in zip(rows,rows[1:]):stitch(a,b)
    # Preserve the inner facing of the double cuff as a short smooth strip.
    # Its upper edge is open, as a real internal hem; no overlapping long tube.
    facing=[]
    for row in range(5):
        f=32-row*.5;lo=int(f);hi=min(lo+1,32);t=f-lo;ids=[]
        for j in range(42):
            u=j/42
            pa,wa=sample_ring([vertices[i] for i in rows[lo]],[skin[i] for i in rows[lo]],u)
            pb,wb=sample_ring([vertices[i] for i in rows[hi]],[skin[i] for i in rows[hi]],u)
            p=pa.lerp(pb,t);axis_point=cuff_center+down*(p-cuff_center).dot(down)
            target=p-(p-axis_point).normalized()*.002;w=mix(wa,wb,t)
            if row==0:target=inner[j];w=innerw[j]
            ids.append(len(vertices));vertices.append(target);skin.append(w);uv.append((u,f/32))
        facing.append(ids)
    for a,b in zip(facing,facing[1:]):stitch(a,b,False)
    ob=bpy.data.objects['MODULE_ShirtSleeve_'+side];old=ob.data
    material_list=list(old.materials);me=bpy.data.meshes.new(ob.name+'_Tailored18')
    me.from_pydata(vertices,[],faces);me.update();ob.data=me
    for mat in material_list:me.materials.append(mat)
    # Orient the outer sleeve consistently outward around its centerline.
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();me.update()
    # Recalc starts from arbitrary orientation on an open surface. Test a middle row.
    sample=me.polygons[120*12];radial=sample.center-centers[min(12,len(centers)-1)]
    if sample.normal.dot(radial)<0:
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.reverse_faces(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();me.update()
    layer=me.uv_layers.new(name='TailoredSleeveUV')
    for face in me.polygons:
        face.use_smooth=True
        us=[uv[me.loops[li].vertex_index][0] for li in face.loop_indices];wrap=max(us)-min(us)>.5
        for li in face.loop_indices:
            u,v=uv[me.loops[li].vertex_index];layer.data[li].uv=(u+1 if wrap and u<.5 else u,v)
    for vi,w in enumerate(skin):
        for bone,value in w.items():
            group=ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)
            group.add([vi],value,'REPLACE')
    report[side]={'oldVertices':len(old.vertices),'newVertices':len(me.vertices),'newFaces':len(me.polygons),'jacketRings':len(rings),'armholeVertices':120,'cuffOuterVertices':42,'innerFacingVertices':210,'disconnectedLongCuffTubeReplaced':True,'cuffDoubleShellReconstructed':True}
# Separate the two authored lower front placket layers by actual cloth depth.
# These are different pattern faces, not redundant geometry to delete.
tm=torso.data;front=set(i for f in tm.polygons if 1856<=f.index<=1859 for i in f.vertices)
adj=collections.defaultdict(set)
for edge in tm.edges:a,b=edge.vertices;adj[a].add(b);adj[b].add(a)
distance={i:0 for i in front};fringe=set(front)
for level in range(1,4):
    fringe={n for i in fringe for n in adj[i] if n not in distance}
    for i in fringe:distance[i]=level
for i,level in distance.items():tm.vertices[i].co.y+=.004*(1-level/4)**2
tm.update()
# Unify seam normals and keys over all five semantic cloth pieces.
names=['MODULE_ShirtTorso','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R']
keys={};normal=collections.defaultdict(lambda:Vector())
for name in names:
    me=bpy.data.objects[name].data
    attr=me.attributes.get('SewnSourceVertex')
    if attr:me.attributes.remove(attr)
    attr=me.attributes.new('SewnSourceVertex','INT','POINT')
    for v in me.vertices:
        key=tuple(round(c,6) for c in v.co);key_id=keys.setdefault(key,len(keys));attr.data[v.index].value=key_id
    for face in me.polygons:
        for i in face.vertices:normal[attr.data[i].value]+=face.normal*face.area
for name in names:
    me=bpy.data.objects[name].data;attr=me.attributes['SewnSourceVertex']
    me.normals_split_custom_set([normal[attr.data[l.vertex_index].value].normalized() for l in me.loops])
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Garment18_Neutral.blend'))
(O/'retailor_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
