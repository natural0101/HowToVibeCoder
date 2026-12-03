"""Exact clothed self-intersection audit in the nine accepted review poses."""
from pathlib import Path
import bpy,json,math,collections
from mathutils import Matrix,Quaternion,Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r7/Hero_Garment23_Neutral.blend'))
rig=bpy.data.objects['Armature'];rig.animation_data_clear()
poses=json.loads((O/'pose19_receipt.json').read_text())['boneBasis']
code=(O/'verify_self_intersections_v18.py').read_text()
segment=code[code.index('def segment_triangle('):code.index('pairs=[];broad=0')]
exec(segment)
states=[('neutral',0,None)]+[(f'to_shotgun_{i}',i/4,None) for i in range(1,5)]+[
    ('upperarm_left_30',0,('LeftUpperArm',30)),('upperarm_right_30',0,('RightUpperArm',30)),
    ('elbow_left_90',0,('LeftLowerArm',90)),('elbow_right_90',0,('RightLowerArm',90))]
states += [('shotgun_plus45',1,('Chest',45)),('shotgun_minus45',1,('Chest',-45))]
report=[]
names=['MODULE_ShirtTorso','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R','MODULE_JacketBody','MODULE_JacketSleeve_L','MODULE_JacketSleeve_R']
for label,amount,extra in states:
    for bone in rig.pose.bones:bone.matrix_basis=Quaternion().slerp(Matrix(poses[bone.name]).to_quaternion(),amount).to_matrix().to_4x4()
    if extra:rig.pose.bones[extra[0]].matrix_basis=Quaternion(Vector((1,0,0)),math.radians(extra[1])).to_matrix().to_4x4()
    bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
    vertices=[];triangles=[];keys=[];face_ids=[]
    for name in names:
        ob=bpy.data.objects[name];ev=ob.evaluated_get(deps);me=ev.to_mesh();me.calc_loop_triangles();offset=len(vertices)
        vertices.extend(ev.matrix_world@v.co for v in me.vertices)
        keys.extend(tuple(round(c,6) for c in v.co) for v in ob.data.vertices)
        for tri in me.loop_triangles:triangles.append(tuple(offset+i for i in tri.vertices));face_ids.append((name,tri.polygon_index))
        ev.to_mesh_clear()
    tree=BVHTree.FromPolygons(vertices,triangles,all_triangles=True,epsilon=0);pairs=[];broad=0
    for i,j in tree.overlap(tree):
        if i>=j or ('Jacket' in face_ids[i][0])==('Jacket' in face_ids[j][0]):continue
        ia=triangles[i];ib=triangles[j]
        if set(keys[k] for k in ia)&set(keys[k] for k in ib):continue
        broad+=1;aa=[vertices[k] for k in ia];bb=[vertices[k] for k in ib]
        if any(segment_triangle(aa[k],aa[(k+1)%3],*bb) or segment_triangle(bb[k],bb[(k+1)%3],*aa) for k in range(3)):
            pairs.append({'a':face_ids[i],'b':face_ids[j],'center':list(sum(aa+bb,Vector())/6)})
    row={'pose':label,'exactCrossings':len(pairs),'pairs':pairs};report.append(row)
    print(json.dumps({k:v for k,v in row.items() if k!='pairs'}),flush=True)
(O/'v23_jacket_crossings.json').write_text(json.dumps(report,indent=2))
