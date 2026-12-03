from pathlib import Path
import bpy,json,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_SupportGrip_ContactPreview.blend'))
sc=bpy.context.scene;sc.frame_set(1);rig=bpy.data.objects['Armature'];gun=bpy.data.objects['Shotgun_SawedOff_90s'];gi=gun.matrix_world.inverted()
tree=BVHTree.FromPolygons([gun.matrix_world@v.co for v in gun.data.vertices],[tuple(p.vertices) for p in gun.data.polygons])
bones=[]
for b in rig.pose.bones:
    if b.name.startswith('Left'):
        q,n,f,d=tree.find_nearest(b.tail)
        bones.append({'bone':b.name,'head':list(b.head),'tail':list(b.tail),'gunHead':list(gi@b.head),'gunTail':list(gi@b.tail),'boneLength':b.length,'tailSurfaceDistance':d,'nearestTailSurface':list(q),'basisQuaternion':list(b.matrix_basis.to_quaternion()),'basisTranslation':list(b.matrix_basis.translation)})
deps=bpy.context.evaluated_depsgraph_get();hand=bpy.data.objects['MODULE_Hand_L'];ev=hand.evaluated_get(deps);me=ev.to_mesh();groups={}
for group in hand.vertex_groups:
    ids=[v.index for v in hand.data.vertices if any(g.group==group.index and g.weight>.65 for g in v.groups)]
    if not ids:continue
    distances=[]
    for i in ids:
        p=ev.matrix_world@me.vertices[i].co;q,n,fi,d=tree.find_nearest(p);distances.append((d,(p-q).dot(n),i,list(gi@p)))
    ds=sorted(distances)
    groups[group.name]={'vertices':len(ds),'minDistance':ds[0][0],'medianDistance':ds[len(ds)//2][0],'nearest':ds[:3]}
ev.to_mesh_clear()
r={'bones':bones,'gunMatrix':[list(r) for r in gun.matrix_world],'gunLocalBounds':[[min(v.co[k] for v in gun.data.vertices),max(v.co[k] for v in gun.data.vertices)] for k in range(3)],'groups':groups}
(O/'grip_after.json').write_text(json.dumps(r,indent=2));print(json.dumps(r))
