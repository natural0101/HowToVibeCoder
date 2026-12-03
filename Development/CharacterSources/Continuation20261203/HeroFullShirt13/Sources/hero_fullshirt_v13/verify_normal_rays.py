"""Read exact rejected collar material/face/corner-normal data, no rendering."""
from pathlib import Path
import bpy,json,collections
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;reports={}
for path,key in [(O.parent/'hero_author_suit_v10/Hero_Suit3_Preview.blend','v10'),(O/'Hero_PhysicalCollar_Preview.blend','v13')]:
    bpy.ops.wm.open_mainfile(filepath=str(path));sc=bpy.context.scene;sc.frame_set(1);deps=bpy.context.evaluated_depsgraph_get();cam=bpy.data.objects['Grip_RightFront'];objects=[]
    for ob in sc.objects:
        if ob.type=='MESH' and ob.name in {'MODULE_ShirtInsert','MODULE_ShirtCollar','MODULE_ShirtBody_Sewn','MODULE_ShirtCollar_Fabric'}:
            ev=ob.evaluated_get(deps);me=ev.to_mesh();tree=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]);objects.append((ob,ev,me,tree))
    rows=[]
    for x,y in [(785,165),(845,170),(900,125),(850,210),(760,170),(780,300)]:
        start=cam.matrix_world@Vector(((x/960-.5)*cam.data.ortho_scale,(.5-y/960)*cam.data.ortho_scale,-.01));direction=cam.matrix_world.to_3x3()@Vector((0,0,-1));hits=[]
        for ob,ev,me,tree in objects:
            p,n,fi,dist=tree.ray_cast(start,direction)
            if p is None:continue
            face=me.polygons[fi];rest=ob.data.polygons[fi];cn=[me.corner_normals[i].vector.copy() for i in face.loop_indices];rn=[ob.data.corner_normals[i].vector.copy() for i in rest.loop_indices];mat=ob.data.materials[face.material_index];pr=mat.node_tree.nodes.get('Principled BSDF')
            hits.append({'object':ob.name,'distance':dist,'face':fi,'point':list(p),'faceNormal':list(n),'faceDotRay':n.dot(direction),'cornerNormals':[list(v) for v in cn],'cornerDotFace':[v.dot(n) for v in cn],'cornerDotRay':[v.dot(direction) for v in cn],'restFaceNormal':list(rest.normal),'restCornerDotFace':[v.dot(rest.normal) for v in rn],'material':{'name':mat.name,'backfaceCulling':mat.use_backface_culling,'baseColor':list(pr.inputs['Base Color'].default_value),'normalLinked':pr.inputs['Normal'].is_linked,'nodes':[n.bl_idname for n in mat.node_tree.nodes],'links':[(l.from_node.name,l.from_socket.name,l.to_node.name,l.to_socket.name) for l in mat.node_tree.links]}})
        rows.append({'pixel':[x,y],'hits':sorted(hits,key=lambda h:h['distance'])[:1]})
    for ob,ev,me,tree in objects:ev.to_mesh_clear()
    reports[key]=rows
(O/'collar_verification.json').write_text(json.dumps(reports,indent=2));print(json.dumps(reports))
