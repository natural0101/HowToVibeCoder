"""CPU pose/visibility audit, with no rendering or source writes."""
from pathlib import Path
import bpy,json,math,collections
from mathutils import Vector,Matrix,Quaternion
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Garment20_Neutral.blend'))
rig=bpy.data.objects['Armature'];rig.animation_data_clear()
poses=json.loads((O/'pose19_receipt.json').read_text())['boneBasis']
cloth=[bpy.data.objects[n] for n in ['MODULE_ShirtTorso','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R']]
outer=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_') and any(m and m.name.startswith(('Mat_Hero_Blazer','Mat_Hero_Lapel')) for m in o.data.materials)]
visible_modules=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_') and not o.hide_render]
directions=[Vector((math.cos(a),math.sin(a),z)).normalized() for a in [math.tau*i/8 for i in range(8)] for z in [0,.5,-.5]]
samples={}
for ob in cloth:
    rows=[]
    for face in ob.data.polygons:
        p=face.center
        if ob.name=='MODULE_ShirtTorso':eligible=abs(p.x)>.095 and 1.18<p.z<1.475
        else:eligible=True
        if eligible:rows.append(face.index)
    samples[ob.name]=rows
reports=[]
states=[('neutral',0,None)]+[(f'to_shotgun_{i}',i/4,None) for i in range(1,5)]+[
    ('upperarm_left_30',0,('LeftUpperArm','X',30)),('upperarm_right_30',0,('RightUpperArm','X',30)),
    ('elbow_left_90',0,('LeftLowerArm','X',90)),('elbow_right_90',0,('RightLowerArm','X',90))]
for label,amount,extra in states:
    for bone in rig.pose.bones:
        target=Matrix(poses[bone.name]).to_quaternion()
        bone.matrix_basis=Quaternion().slerp(target,amount).to_matrix().to_4x4()
    if extra:
        name,axis,degrees=extra;rig.pose.bones[name].matrix_basis=Quaternion(Vector((1,0,0)),math.radians(degrees)).to_matrix().to_4x4()
    bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();verts=[];polys=[]
    for ob in outer:
        ev=ob.evaluated_get(deps);me=ev.to_mesh();offset=len(verts)
        verts.extend(ev.matrix_world@v.co for v in me.vertices)
        polys.extend(tuple(offset+i for i in p.vertices) for p in me.polygons);ev.to_mesh_clear()
    tree=BVHTree.FromPolygons(verts,polys);verts=[];polys=[]
    for ob in visible_modules:
        ev=ob.evaluated_get(deps);me=ev.to_mesh();offset=len(verts)
        verts.extend(ev.matrix_world@v.co for v in me.vertices)
        polys.extend(tuple(offset+i for i in p.vertices) for p in me.polygons);ev.to_mesh_clear()
    occlusion=BVHTree.FromPolygons(verts,polys);findings=[];tested=0
    for ob in cloth:
        ev=ob.evaluated_get(deps);me=ev.to_mesh()
        for fi in samples[ob.name]:
            face=me.polygons[fi];p=ev.matrix_world@face.center;n=(ev.matrix_world.to_3x3()@face.normal).normalized();tested+=1
            q,normal,_,distance=tree.find_nearest(p);signed=(p-q).dot(normal)
            if signed<.0005 or distance>.045:continue
            visible=[]
            for direction in directions:
                if n.dot(direction)<.1:continue
                start=p+direction*1.5;ray=-direction;hit,hn,_,hd=occlusion.ray_cast(start,ray,1.4995)
                if hit is None:visible.append(list(direction))
            if visible:findings.append({'object':ob.name,'face':fi,'distance':distance,'signed':signed,'point':list(p),'bindCenter':list(ob.data.polygons[fi].center),'directions':visible})
        ev.to_mesh_clear()
    reports.append({'pose':label,'sampledFaces':tested,'exposedFaces':len(findings),'findings':findings})
    print(json.dumps({k:v for k,v in reports[-1].items() if k!='findings'}),flush=True)
(O/'v20_sweep_audit.json').write_text(json.dumps({'status':'PASS' if not any(r['exposedFaces'] for r in reports) else 'EXPOSURES_REQUIRE_REVIEW','scope':'All selected cloth face centers;24view directions; neutral to shotgun and unilateral arm/elbow sweeps. Not pixel acceptance.','poses':reports},indent=2))
